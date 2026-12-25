using BitcraftBot.Core.Logging;
using BitcraftBot.Server.World;

namespace BitcraftBot.Engine;

// Première tâche (moteur.md, 4) : couper les arbres d'un palier autour du chariot, jusqu'au chariot plein,
// plus d'arbre, trois échecs de suite, F8 ou une garde. Chaque preuve est lue sur l'instantané du serveur,
// jamais sur le seul résultat d'un savoir-faire.
//
// Approche (décision du pilote, 14/12) : la marche par la grande carte est le geste le plus fragile ; le premier coup
// fait marcher le personnage tout seul après M et ne clique jamais sans contour vert (un échec est propre).
// - arbre à DirectHitRange cases au plus : premier coup direct, sans carte ;
// - premier coup direct raté et arbre à plus de ApproachCases cases : UNE marche par la carte, puis un nouveau
//   premier coup ; sinon liste noire et arbre suivant ;
// - arbre plus loin : marche par la carte d'abord. Un trajet refusé ou court alors que l'arbre est à DirectHitRange
//   cases au plus n'est pas un échec : le premier coup est tenté, et c'est lui qui compte s'il rate.
// v0.5.8 (E-001, essai du 18/12) : un premier coup raté (arbre collé, derrière le personnage, sous l'interface) n'envoie plus
// l'arbre en liste noire tout de suite : le bot se replace face à lui par des clics au sol (RepositionAsync), puis
// essaie une seconde fois, depuis cette autre place. La liste noire ne vient qu'après ce second échec.
// v0.5.9 (E-005) : interrupteur de la fenêtre (OPTIONS), éteint par défaut tant que Q-038 n'est pas tranchée.
// StopOnBagFull : un tas d'objets (écorce, sève) au sol arrête la tâche ; éteint : alerte seule.
// RequireCheckpoint (E-006) : tâche lancée seule après une relance du gardien : sans point de reprise valable, pas de récolte.
// E-007 : TargetTrees / StopAt = objectif de la nuit (vide = aucun), PlanB = attendre et réessayer au lieu de s'arrêter.
// FoodBonus (E-008) : bonus de repas lu par la fenêtre au F3 (repos court), pour l'estimation du temps ; null = inconnu.
// BagLowSlots (cycle, 21/12) : fin « sac presque plein » dès que le sac n'a plus que ce nombre de cases d'objets libres (lu sur
// le serveur), entre deux arbres ou pendant une coupe, AVANT que des objets tombent au sol. null = éteint (récolte seule).
public sealed record HarvestOptions(bool StopOnBagFull = false, bool RequireCheckpoint = false, int? TargetTrees = null,
    DateTimeOffset? StopAt = null, bool PlanB = false, bool? FoodBonus = null, int? BagLowSlots = null,
    // v0.5.12 (cycle, Julien 21/12) : arbres que la tâche a le droit de couper (zone plate, hors danger, jamais planté ni fertile).
    // Null = tous les arbres jeunes ou mûrs du palier. Vérifié au choix ET sur l'arbre réellement frappé (lu sur le serveur).
    Func<NearbyResource, bool>? TreeAllowed = null,
    // Cycle (22/12) : arbres à choisir (terrain plutôt plat), en plus de TreeAllowed. Un voisin sauvage du palier touché par erreur
    // dans une pente n'est pas un « arbre interdit » (3 de suite finiraient la nuit) : depuis la v0.5.27 il est laissé (liste noire,
    // retour à l'arbre choisi), comme un voisin hors de portée du chariot.
    Func<NearbyResource, bool>? TreeWanted = null,
    // Cycle (22/12) : arbres ratés gardés d'une récolte à l'autre. Null = récolte seule : 3 échecs de suite arrêtent, comme avant.
    MissMemory? Misses = null,
    // E-011 : bois par défaut ; pierre = liste WildRocks ; cueillette (E-012) = liste WildPlants. Même boucle.
    HarvestKind Kind = HarvestKind.Bois,
    // E-012 (cycle) : aliments crus du sac au lancement (objet → quantité ; null : sac pas lu), et vrai si la tâche est relancée
    // toute seule (panne, gardien) : la quantité du premier départ, sauvée, compte alors, pas celle du sac d'aujourd'hui.
    IReadOnlyDictionary<int, int>? RawFood = null, bool Relaunched = false,
    // 24/12 (essai court) : cycle d'un seul tour : dépôt après WoodCycleLoop.OneTourTrees arbres, retour à la coupe, puis fin.
    bool OneTour = false,
    // 24/12 (essai court, cycle) : heure où partir déposer même chariot pas plein ; vérifié aussi pendant une coupe. Null = aucune.
    DateTimeOffset? DepositBy = null);

// Relecture du 22/12 : trois premiers coups ratés de suite arrêtaient toute la nuit. Dans le cycle, l'arbre raté est écarté
// AsideFor et le bot passe au suivant ; arrêt seulement après MaxInARow échecs de suite, sans un coup réussi entre eux, même
// sur plusieurs zones (visée cassée, neige, fenêtre… : continuer ne servirait à rien).
public sealed class MissMemory
{
    // Sous les 30 min sans action qui font déconnecter le jeu : le cycle peut attendre la fin de ce délai sur place.
    public static readonly TimeSpan AsideFor = TimeSpan.FromMinutes(20);
    public const int MaxInARow = 6;

    public Dictionary<ulong, DateTimeOffset> Aside { get; } = [];

    public List<string> InARow { get; } = [];

    // Simulateur du 24/12 (graine 73001) : six arbres ratés en 2 min 30 finissaient la nuit, alors que la nuit un premier coup rate souvent.
    // Le cycle fait une pause (PauseFor, le temps que la vue change) et recommence, MaxPauses fois au plus sans un coup réussi entre elles.
    // Tests corsés de la v0.5.27 (coupe extrême, 19 nuits sur 20, ex. graine 75016) : deux pauses de 5 min puis l'arrêt pour de bon
    // finissaient la nuit dès qu'une série de contours pas vus durait un peu (nuits à 0 troncs). Pauses de plus en plus longues
    // (5, 5, 10, 15, 15, 15 min : 65 min en tout) : l'arrêt pour de bon ne vient qu'après environ 1 h 15 sans un seul coup qui
    // porte. Relecture : la pause ne fait aucun geste ; 15 min au plus garde une marge sous les 30 min qui font déconnecter le jeu. Un coup qui porte remet tout à zéro (HitLanded).
    private static readonly TimeSpan[] PauseSteps =
        [TimeSpan.FromMinutes(5), TimeSpan.FromMinutes(5), TimeSpan.FromMinutes(10), TimeSpan.FromMinutes(15), TimeSpan.FromMinutes(15), TimeSpan.FromMinutes(15)];
    public static int MaxPauses => PauseSteps.Length;

    // Essai court (devant Julien) : 2 pauses de 5 min au plus, comme avant la PR 114.
    public const int OneTourPauses = 2;

    // Durée de la pause qui suit déjà « done » pauses.
    public static TimeSpan PauseFor(int done) => PauseSteps[Math.Clamp(done, 0, PauseSteps.Length - 1)];

    public int Pauses { get; set; }

    // Dernière ressource abattue par le bot lui-même, telle que lue avant sa chute, et l'heure de sa chute.
    public (NearbyResource Resource, DateTimeOffset At)? LastFelled { get; set; }

    // Le jeu peut montrer encore la récolte sur elle un moment après sa chute. Durée courte : au-delà, elle ne compte plus.
    public static readonly TimeSpan FelledFor = TimeSpan.FromSeconds(60);

    public IEnumerable<NearbyResource> JustFelled(DateTimeOffset now) =>
        LastFelled is { } f && now >= f.At && now - f.At <= FelledFor ? [f.Resource] : [];

    // Arbres encore écartés à cette heure.
    public IReadOnlySet<ulong> Active(DateTimeOffset now) => Aside.Where(a => a.Value > now).Select(a => a.Key).ToHashSet();

    // Fin du premier délai parmi ces arbres (null : aucun ne revient ; un arbre interdit ne revient jamais).
    public DateTimeOffset? NextBack(IEnumerable<ulong> trees, DateTimeOffset now) =>
        trees.Where(Aside.ContainsKey).Select(id => Aside[id]).Where(t => t > now && t != DateTimeOffset.MaxValue)
            .Select(t => (DateTimeOffset?)t).Min();
}

public sealed class HarvestWoodLoop(int tier, HarvestOptions? options = null) : BotTask
{
    private readonly HarvestOptions _options = options ?? new HarvestOptions();

    // E-011 : ce que la tâche récolte. Les mots changent, pas les règles.
    private HarvestKind Kind => _options.Kind;
    private string Noun => HarvestTargets.Noun(Kind);
    private string Cargo => HarvestTargets.Cargo(Kind);

    // v0.5.11 (cycle) : vrai si la tâche a fini parce que le chariot ou le sac est plein (le cycle part alors déposer).
    public bool EndedFull { get; private set; }

    // 25/12 (tests corsés, toutes dur 74016) : troncs tombés au sol parce que le chariot n'atteint plus l'arbre (déplacé ou laissé
    // loin), alors qu'il a encore de la place. Avant, c'était lu « plein » : le cycle partait déposer un chariot à moitié vide. Le
    // cycle ramène alors le chariot près de l'arbre et la coupe reprend (WoodCycleLoop.MaxCartFarInARow).
    public bool EndedCartFar { get; private set; }

    // Raison « chariot trop loin » si les troncs tombés au sol viennent de là : chariot lu, hors de portée de l'arbre (règle du serveur,
    // LootRange), pas plein, chèvre (s'il y en a une) hors de portée aussi ou pleine, et aucun message « inventory is full ». Sinon null.
    public static string? CartFarReason(ServerPosition tree, CartInfo? cart, CartInfo? goat, IReadOnlySet<int> learned, bool inventoryFullSeen, string cargo)
    {
        if (inventoryFullSeen || cart?.Position is not { } at || LootRange.Reaches(tree, at) || CartRule.Room(cart, learned) == CartRoom.Full)
        {
            return null;
        }
        if (goat?.Position is { } g && LootRange.Reaches(tree, g) && CartRule.Room(goat, learned) != CartRoom.Full)
        {
            return null;
        }
        return $"chariot trop loin de l'arbre ({LootRange.Steps(tree, at)} petites cases, portée {LootRange.Tiles}) : {cargo} tombés au sol (tas à ton nom), chariot {string.Join(" + ", cart.Slots.Select(x => $"{x.Quantity}/{x.Capacity}"))}, pas plein";
    }

    // Cycle (21/12) : sac presque plein, lu sur le serveur (BagLowSlots cases d'objets libres ou moins).
    private bool BagLow(PlayerSnapshot? s) => _options.BagLowSlots is { } min && s?.BagFreeSlots is { } free && free <= min;

    // 24/12 (essai court) : heure du dépôt passée (HarvestOptions.DepositBy).
    public const string DepositTimeReason = "essai court : temps de coupe du tour fini, départ au dépôt";

    // Seulement après un coup qui a porté dans cette récolte : jamais un départ avec rien de coupé (relance tardive).
    private bool DepositTime(TaskContext ctx) => _landed && _options.DepositBy is { } by && ctx.Now >= by;

    private bool _landed;

    private static string BagLowReason(PlayerSnapshot? s) =>
        $"sac presque plein : {s?.BagFreeSlots} case(s) libre(s) sur {s?.BagSlots} (serveur)";

    // v0.5.11 (changement de zone) : vrai si la tâche a fini faute d'arbre ; position du dernier arbre abattu.
    public bool EndedNoTree { get; private set; }

    public ServerPosition? LastCut { get; private set; }

    // Relecture du 22/12 : arbres écartés par cette récolte (ratés, interdits, cédés) : le cycle ne reste pas pour eux.
    public IReadOnlySet<ulong> Skipped { get; private set; } = new HashSet<ulong>();

    // Vrai si un arbre a été raté pendant cette récolte (pas ceux d'un point de reprise).
    public bool Missed { get; private set; }

    // Vrai si la récolte a fini par des échecs de suite ordinaires (aucun arbre pas permis touché) : le cycle peut faire une pause.
    public bool EndedMisses { get; private set; }

    // Compteurs (les trois premiers sont affichés ; les marches sont au journal).
    public const string TreesCut = "arbres coupés";
    public const string Misses = "coups ratés";
    public const string Neighbours = "voisins pris";
    public const string MapWalks = "marches par la carte";
    public const string Repositions = "replacements";

    // Portée du premier coup calculé (TrunkAim.MaxCases) : preuve d'arrivée d'une marche.
    public const double ApproachCases = TreeChooser.NearCases;
    // Sous cette distance, pas de marche par la carte avant le premier coup (v0.4.41, DirectHitRange de la v0.5.6).
    public const double DirectHitRange = 10;
    // Absence d'un arbre lue seulement si le personnage en est à moins de cette distance (zone lue, HarvestWatch).
    public const double ReadDistance = 10;
    public const int MaxFailuresInARow = 3;
    // Récolte vue sur une entité inconnue pendant ce temps : arrêt (plus court : l'arbre vient peut-être de tomber).
    public static readonly TimeSpan UnknownCutProof = TimeSpan.FromSeconds(3);
    public const string ForbiddenHit = "arbre pas permis";
    public static readonly TimeSpan BlacklistFor = TimeSpan.FromMinutes(10);
    public static readonly TimeSpan ArriveProof = TimeSpan.FromSeconds(10);
    public static readonly TimeSpan HitProof = TimeSpan.FromSeconds(5);
    // Sans aucun coup (santé qui baisse ou nouveau coup lu) pendant ce temps : coupe bloquée.
    public static readonly TimeSpan CutIdle = TimeSpan.FromMinutes(3);
    // Arbre absent de l'instantané pendant ce temps : abattu (une lecture isolée ne suffit pas).
    public static readonly TimeSpan FelledConfirm = TimeSpan.FromSeconds(1);
    // Après la chute : délai laissé au serveur pour montrer le bois dans le chariot.
    public static readonly TimeSpan CartLateUpdate = TimeSpan.FromSeconds(3);

    // v0.5.9 (E-002, anti-blocage) : délai maximal de chaque geste (au-delà : arrêté, échec réessayable).
    public static readonly TimeSpan WalkMax = TimeSpan.FromMinutes(4);
    public static readonly TimeSpan HitMax = TimeSpan.FromSeconds(150);
    public static readonly TimeSpan RepositionMax = TimeSpan.FromSeconds(90);
    // Coupe arrêtée (CutStallWatch) : au plus ce nombre de relances DE SUITE sans aucun coup lu entre elles, puis arbre suivant
    // (un T4 de 75 min passe par ~8 repos : un coup lu remet le compte à zéro). 25/12 : 6 (avant 2, mais le compte repartait à zéro
    // à tort après chaque relance ratée : en fait sans limite). Une relance ratée est un contour pas vu (1 sur 2 à 2 sur 3 dans le
    // simulateur) : 2 ou 4 de suite écartaient trop souvent un arbre à moitié coupé (dur 74003). 6 essais à 5 s d'écart, replacement
    // toutes les deux : environ 2 min au plus, puis arbre suivant.
    public const int MaxRelaunches = 6;
    public const string Relaunches = "relances";
    // v0.5.9 (E-003) : reprises d'un point de reprise (pas sauvé dans le point lui-même), sauvegarde pendant une longue coupe,
    // attente d'un repos d'endurance quand le point repris tombe en plein repos.
    public const string CheckpointResumes = "reprises du point";
    public static readonly TimeSpan CheckpointEvery = TimeSpan.FromMinutes(5);
    // Un repos complet dure ~35 s (19/12) ; large, pour ne jamais frapper pendant un repos (le coup raterait).
    public static readonly TimeSpan ResumeRestWait = TimeSpan.FromMinutes(3);
    // v0.5.9 (E-004) : repas demandé par le moteur.
    public const string Meals = "repas";
    public const string ItemsDropped = "sac plein";
    // v0.5.9 (E-005) : arbres laissés à un autre joueur qui les coupait aussi.
    public const string Ceded = "arbres cédés";
    // v0.5.9 (E-007) : plan B (attendre puis réessayer au lieu de s'arrêter), au plus MaxPlanB fois par tâche.
    public const string PlanBs = "plans B";
    // v0.5.9 (E-008) : nombre d'arbres pris dans l'estimation du temps.
    public const int EstimateTrees = 6;
    public const int MaxPlanB = 3;
    public static readonly TimeSpan PlanBWait = TimeSpan.FromMinutes(10);
    public static readonly TimeSpan PlanBMaxIdle = TimeSpan.FromMinutes(20);
    // Le savoir-faire attend la fin de la série de repas de la fenêtre (plusieurs aliments) : jamais de Maj + E pendant un clic.
    public static readonly TimeSpan EatMax = TimeSpan.FromSeconds(120);
    public static readonly TimeSpan EatProof = TimeSpan.FromSeconds(30);

    public int Tier => tier;

    public override string Name => $"Récolter {HarvestTargets.Some(Kind)} T{tier}";

    public override async Task<TaskEnd> RunAsync(TaskContext ctx)
    {
        _world = ctx.World;
        var blacklist = _options.Misses?.Aside ?? [];
        var failures = _options.Misses?.InARow ?? [];
        var maxFailures = _options.Misses is null ? MaxFailuresInARow : MissMemory.MaxInARow;
        var memory = _options.Misses ?? new MissMemory();
        var asideFor = _options.Misses is null ? BlacklistFor : MissMemory.AsideFor;
        // Cargaisons que le chariot a reçues pendant la tâche (règle du chariot plein, CartRule).
        var learned = new HashSet<int>();
        // Coup donné à un autre arbre que celui visé, depuis le dernier choix d'arbre (voir learnCart).
        var wrongTreeStruck = false;
        var walks = 0;
        // « inventory is full » compte s'il est vu depuis le dernier coup (ou depuis le début de la tâche).
        var lastHit = ctx.Now;
        // v0.5.9 (E-003) : point de reprise. Arbre entamé au point repris (frappé en premier s'il vit encore).
        ulong? resumeId = null;
        var stopAt = _options.StopAt;
        var planBs = 0;
        var hitSincePlanB = false;
        var resumePos = default(ServerPosition);
        string? resumeName = null;
        var resumeWaited = false;
        CartInfo? lastCart = ctx.World.Cart;
        Resume();
        if (_options.RequireCheckpoint && !ctx.CheckpointOwned)
        {
            return TaskEnd.Failed("relance du gardien : pas de point de reprise valable (voir le journal) ; le bot attend Julien")
                with { Cause = StopCause.RelanceRefusee };
        }
        // v0.5.9 (E-004) : faim, rythme de coupe et tas au sol lus sur le serveur.
        var hunger = new HungerMeter();
        var cutRate = HungerRule.DefaultCutPointsPerMinute;
        double? measuredRate = null;
        var measuredPoints = 0.0;
        var measuredMinutes = 0.0;
        // v0.5.9 (E-008) : estimation du temps pour les arbres repérés (au départ, puis après chaque arbre abattu).
        void LogEstimate(string when)
        {
            if (ctx.World.Snapshot is not { Position: { } at } snap || (ctx.World.Cart ?? lastCart) is not { } c)
            {
                return;
            }
            // 23/12 (essai v0.5.22) : mêmes filtres que le choix, sinon l'estimation annonce des arbres que le bot ne prendra jamais.
            var sift = Sift(snap, c.Position, blacklist.Keys.ToHashSet());
            var plan = TreePlan.Next(sift.Kept, tier, at, c.Position, blacklist.Keys.ToHashSet(), EstimateTrees, Kind).ToList();
            // L'arbre déjà en coupe ou celui du point de reprise passe en tête (le bot le prend en premier).
            if ((Ongoing(snap, c.Position, blacklist) ?? ResumedTree(snap)) is { } first)
            {
                plan.RemoveAll(t => t.EntityId == first.EntityId);
                plan.Insert(0, first);
                if (plan.Count > EstimateTrees)
                {
                    plan.RemoveAt(plan.Count - 1);
                }
            }
            ctx.Log(LogLevel.Info, $"Estimation {when} : {CutTimeEstimator.Estimate(plan, at, measuredRate, hunger.PerMinute, tier: tier, foodBonus: _options.FoodBonus ?? true,
                satiation: snap.Satiation, maxSatiation: snap.MaxSatiation).Text(tier, Kind)}{(sift.Refused > 0 ? $" ; {sift.Text(Kind)}" : "")}.");
        }
        var overflow = new OverflowWatch();
        overflow.Baseline(ctx.World.Snapshot, ctx.World.ServerNow);
        var itemsAlerted = false;
        LogEstimate("au départ");

        // « Plein » : message du jeu (sac), ou troncs tombés au sol dans un tas à ton nom (chariot plein, sans message).
        bool FullSeen() => ctx.World.InventoryFullSeen(lastHit) || overflow.Seen(ctx.World.Snapshot).Cargo;

        string FullReason(CartInfo? c) => overflow.Seen(ctx.World.Snapshot).Cargo
            ? $"chariot plein ou trop loin : {Cargo} tombés au sol (tas à ton nom), chariot {c?.CargoText ?? "?"}"
            : CartRule.Reason(c, learned, FullSeen(), ctx.World.Goat is not null);

        // Repas demandé au repas automatique de la fenêtre, preuve : faim en hausse sur le serveur. Famine, ou faim qui tomberait
        // à 0 pendant cet arbre (starving), avec un repas impossible : arrêt (rend la fin) ; sinon null, même si le repas a raté
        // (la coupe peut continuer, la raison est au journal). Savoir-faire « pas besoin » (CanRetry faux) : aucun aliment ne
        // rentre dans le manque sans gaspiller : rien à faire, pas d'échec.
        // famine : faim à 0 maintenant (tout échec arrête) ; soon : faim qui tomberait à 0 pendant cet arbre (seul un échec qui
        // dure, Lasting, arrête : une pause passagère du repas automatique laisse essayer de nouveau à l'arbre suivant).
        async Task<TaskEnd?> EatAsync(string why, bool famine, bool soon)
        {
            await ctx.CheckGuardsAsync().ConfigureAwait(false);
            var before = ctx.World.Snapshot?.Satiation ?? 0;
            var eat = await ctx.GestureAsync(t => ctx.Skills.EatAsync(t), EatMax).ConfigureAwait(false);
            if (eat.Outcome == SkillOutcome.Failed && !eat.CanRetry && !famine)
            {
                // Aucun aliment ne rentre dans le manque : pas d'étape (rapport d'essai plus lisible), une ligne au journal.
                ctx.Log(LogLevel.Detail, $"Pas de repas avant l'arbre ({why}) : {eat.Reason}.");
                return null;
            }
            ctx.BeginStep("Manger");
            ctx.Log(LogLevel.Info, $"Repas demandé : {why}.");
            if (eat.Outcome == SkillOutcome.Halted)
            {
                ctx.FailStep(eat.Reason ?? "arrêt de sécurité");
                throw new TaskStoppedException(TaskEnd.Halted(eat.Reason ?? "arrêt de sécurité pendant le repas"));
            }
            var ate = eat.IsOk && await ctx.WaitForAsync(() => ctx.World.Snapshot?.Satiation > before + 0.5 ? WaitSignal.Done : WaitSignal.Pending, EatProof).ConfigureAwait(false);
            if (ate)
            {
                ctx.Count(Meals);
                ctx.EndStep($"faim {before:0} → {ctx.World.Snapshot?.Satiation:0} (serveur)");
                return null;
            }
            var reason = eat.IsOk ? $"faim pas remontée en {EatProof.TotalSeconds:0} s" : eat.Reason ?? "repas impossible";
            ctx.FailStep(reason);
            return famine || soon && eat.Lasting ? HungerRule.FamineEnd(reason) : null;
        }

        // v0.5.9 (E-007) : plan B (interrupteur, éteint par défaut) : au lieu de « plus d'arbre » ou « 3 échecs de suite », attendre
        // PlanBWait (gardes actives), vider liste noire et échecs, puis réessayer ; MaxPlanB fois au plus. Sinon : la fin telle quelle.
        // Relecture du 19/12 : un nouveau plan B seulement si au moins un coup a été donné depuis le précédent (sinon trois attentes
        // de suite feraient 30 min sans action : déconnexion du serveur, à vérifier) ; faim contrôlée avant d'attendre.
        async Task<TaskEnd?> PlanBOr(TaskEnd end)
        {
            if (!_options.PlanB)
            {
                return end;
            }
            if (planBs >= MaxPlanB)
            {
                return end with { Reason = $"{end.Reason} (après {MaxPlanB} plans B)" };
            }
            if (planBs > 0 && !hitSincePlanB)
            {
                return end with { Reason = $"{end.Reason} (aucun coup depuis le plan B n° {planBs})" };
            }
            // Relecture globale du 19/12 : pas d'attente si l'heure de fin tombe pendant l'attente ou si l'objectif est atteint.
            if ((stopAt is { } endAt && ctx.Now + PlanBWait >= endAt)
                || (_options.TargetTrees is { } target && ctx.Counters.GetValueOrDefault(TreesCut) >= target))
            {
                return end;
            }
            if (ctx.Now - lastHit + PlanBWait > PlanBMaxIdle)
            {
                // Relecture du 19/12 : l'attente ferait passer trop de temps sans aucun coup (déconnexion à 30 min, à vérifier).
                return end with { Reason = $"{end.Reason} (pas de plan B : dernier coup il y a {(ctx.Now - lastHit).TotalMinutes:0} min)" };
            }
            planBs++;
            hitSincePlanB = false;
            ctx.Count(PlanBs);
            var (hv, hWhy, hLeft, hCut) = HungerRule.Check(ctx.World.Snapshot, PlanBWait.TotalMinutes * cutRate, hunger.PerMinute, cutRate);
            if (hv is HungerVerdict.MangerAvant or HungerVerdict.Famine
                && await EatAsync(hWhy, hv == HungerVerdict.Famine, hLeft < hCut).ConfigureAwait(false) is { } hungry)
            {
                return hungry;
            }
            await ctx.CheckGuardsAsync().ConfigureAwait(false);
            ctx.BeginStep($"Plan B n° {planBs} : attendre {PlanBWait.TotalMinutes:0} min");
            ctx.Log(LogLevel.Info, $"Plan B n° {planBs} sur {MaxPlanB} au lieu de « {end.Reason} » : attente de {PlanBWait.TotalMinutes:0} min, puis nouvel essai.");
            Save(null);
            await ctx.WaitForAsync(() => WaitSignal.Pending, PlanBWait).ConfigureAwait(false);
            // Relecture croisée PR 116-121 (25/12) : un arbre écarté pour la nuit (objet posé ou planté tout près, coupe interdite) le
            // reste. Avant, le plan B vidait tout : si les objets posés n'étaient pas relus un moment (plantation « inconnue », permise
            // loin de la base), l'arbre écarté pouvait être rechoisi et frappé.
            foreach (var id in blacklist.Where(b => b.Value != DateTimeOffset.MaxValue).Select(b => b.Key).ToList())
            {
                blacklist.Remove(id);
            }
            failures.Clear();
            Save(null);
            ctx.EndStep("liste noire et échecs vidés, nouvel essai");
            return null;
        }

        // Reprend le point sauvé si le serveur confirme que rien n'a changé ; sinon départ normal (le point écarté n'est pas
        // effacé : la nouvelle tâche le remplace à sa première sauvegarde, un F3 sur le mauvais palier ne le perd pas).
        void Resume()
        {
            var countersDone = ctx.CountersRestored;
            ctx.CountersRestored = true;
            if (ctx.LoadCheckpoint() is not { } cp)
            {
                return;
            }
            var at = cp.SavedAt.ToLocalTime().ToString("HH:mm", System.Globalization.CultureInfo.InvariantCulture);
            // v0.5.13 (D4) : point retenu par un arrêt définitif (F8, objet perdu, arbre interdit…) : la relance du gardien attend Julien.
            if (_options.RequireCheckpoint && cp.HeldBy is { } held)
            {
                ctx.Log(LogLevel.Alerte, $"Point de reprise de {at} retenu par un arrêt définitif ({held}) : pas de reprise par le gardien.");
                return;
            }
            if (CheckpointRule.WhyNot(cp, ctx.Now, TaskCheckpoint.TaskOf(Kind), tier, ctx.World.Snapshot, ctx.World.Cart) is { } why)
            {
                ctx.Log(LogLevel.Info, $"Point de reprise de {at} écarté : {why}. Départ normal.");
                return;
            }
            ctx.CheckpointOwned = true;
            foreach (var (name, n) in (cp.Counters ?? []).Where(c => c.Value > 0 && !countersDone))
            {
                ctx.RestoreCount(name, n);
            }
            foreach (var (id, until) in (cp.Blacklist ?? []).Where(b => b.Value > ctx.Now))
            {
                blacklist[id] = until;
            }
            learned.UnionWith(cp.LearnedCargo ?? []);
            // Récolte suivante de la même tâche (après un danger) : ses échecs sont déjà dans la liste gardée par le cycle.
            if (!countersDone)
            {
                failures.AddRange(cp.Failures ?? []);
            }
            (resumeId, resumePos, resumeName) = (cp.TreeId, cp.TreePosition, cp.TreeName);
            // E-007 : heure de fin du premier F3 gardée (une relance après l'heure ne la repousse pas au lendemain), plans B comptés.
            // Heure de fin gardée seulement pour une relance du gardien ; un F3 de Julien prend le réglage du moment.
            if (_options.RequireCheckpoint)
            {
                stopAt = cp.StopAt ?? stopAt;
            }
            planBs = cp.PlanBs;
            hitSincePlanB = cp.HitSincePlanB;
            ctx.Count(CheckpointResumes);
            var cut = cp.Counters?.GetValueOrDefault(TreesCut) ?? 0;
            ctx.Log(LogLevel.Info, $"Reprise du point de {at} : {cut} arbre(s) déjà coupé(s), {blacklist.Count} en liste noire, "
                + (resumeId is null ? "aucun arbre entamé." : $"« {resumeName} » entamé, repris en premier s'il est encore debout."));
        }

        // Sauvé après chaque action terminée : début d'une coupe (current), arbre abattu et compté, arbre en liste noire ;
        // et toutes les CheckpointEvery pendant une longue coupe (heure du point fraîche, pour la limite des 2 h).
        void Save(NearbyResource? current)
        {
            var c = ctx.World.Cart ?? lastCart;
            ctx.SaveCheckpoint(new TaskCheckpoint
            {
                Task = TaskCheckpoint.TaskOf(Kind),
                Tier = tier,
                SavedAt = ctx.Now,
                TaskStartedAt = ctx.TaskSince,
                Counters = ctx.Counters.Where(x => x.Key != CheckpointResumes).ToDictionary(x => x.Key, x => x.Value),
                Blacklist = new Dictionary<ulong, DateTimeOffset>(blacklist),
                LearnedCargo = learned.ToList(),
                Failures = failures.ToList(),
                StopAt = stopAt,
                PlanBs = planBs,
                HitSincePlanB = hitSincePlanB,
                CartEntityId = c?.EntityId,
                CartX = c?.Position.X ?? 0,
                CartZ = c?.Position.Z ?? 0,
                TreeId = current?.EntityId,
                TreeName = current?.Name,
                TreeX = current?.Position.X ?? 0,
                TreeZ = current?.Position.Z ?? 0,
            });
        }

        // Arbre entamé du point de reprise, encore debout, du palier, près du chariot, pas en liste noire (sinon null).
        NearbyResource? ResumedTree(PlayerSnapshot snap)
        {
            if (resumeId is not { } id)
            {
                return null;
            }
            var r = snap.Resources.FirstOrDefault(x => x.EntityId == id);
            return r is not null && r.Health is > 0 && HarvestTargets.IsTarget(Kind, r) && r.Tier == tier && !blacklist.ContainsKey(id)
                && lastCart is { } c && TreeChooser.InCartReach(r.Position, c.Position) ? r : null;
        }

        TaskEnd? Fail(NearbyResource tree, string reason)
        {
            ctx.FailStep(reason);
            Missed = true;
            // Jamais raccourcir un écart plus long (arbre écarté pour la nuit).
            if (!blacklist.TryGetValue(tree.EntityId, out var aside) || aside < ctx.Now + asideFor)
            {
                blacklist[tree.EntityId] = ctx.Now + asideFor;
            }
            failures.Add($"« {tree.Name} » : {reason}");
            ctx.Count(Misses);
            ctx.Log(LogLevel.Info, $"« {tree.Name} » en liste noire {asideFor.TotalMinutes:0} min ({failures.Count} échec(s) de suite sur {maxFailures} avant l'arrêt).");
            Save(null);
            // Un arbre sauvage pas permis (autre palier, hors zone) frappé par erreur : 3 de ces coups = arrêt (la visée est fausse).
            // Tests corsés « coupe » (24/12, dur 74007) : avant, UN seul de ces coups ramenait la limite de TOUS les échecs à 3 : un voisin
            // d'un autre palier touché puis deux contours pas vus perdaient la nuit. Les échecs ordinaires gardent leur limite (et la pause).
            // Un arbre planté ou fertile, lui, arrête tout dès le premier coup (StopForbiddenCutAsync).
            var forbiddenHits = failures.Count(f => f.Contains(ForbiddenHit, StringComparison.Ordinal));
            var limit = forbiddenHits >= MaxFailuresInARow ? MaxFailuresInARow : maxFailures;
            EndedMisses = failures.Count >= maxFailures && forbiddenHits < MaxFailuresInARow;
            // 24/12 (PR 100) : une hache ne s'use pas dans le jeu 1.1 (données du jeu) ; son absence est déjà signalée au F3 (AxeWear).
            // L'ancien conseil « regarde la hache » envoyait sur une fausse piste : une série de contours pas vus vient de la visée.
            var tool = forbiddenHits == 0 ? " (si le contour vert n'est plus vu : regarde si la caméra ou le feuillage cache les arbres)" : "";
            return failures.Count >= limit
                ? TaskEnd.Failed($"{limit} échecs de suite : {string.Join(" ; ", failures.TakeLast(MaxFailuresInARow))}{tool}")
                : null;
        }

        // Simulateur sévère du 23/12 (54 arrêts sur 84, ex. graine 74001) : un arbre T4 prend plus d'une heure ; coupe interrompue (chariot
        // plein, danger), les ratés de toute la nuit s'ajoutaient. Un coup du bot qui porte pendant la coupe prouve que la visée marche :
        // les échecs ordinaires repartent à zéro. Un arbre pas permis touché reste compté jusqu'à un arbre abattu (limite stricte de 3).
        void HitLanded()
        {
            _landed = true;
            memory.Pauses = 0;
            if (failures.RemoveAll(f => !f.Contains(ForbiddenHit, StringComparison.Ordinal)) > 0)
            {
                ctx.Log(LogLevel.Detail, "Coup réussi (serveur) : le compte des échecs de suite repart à zéro.");
            }
        }

        double? DistanceTo(NearbyResource tree) => ctx.World.Snapshot?.Position?.ScreenDistanceTo(tree.Position);

        // Marche par la carte vers l'arbre. Near : arrivé à ApproachCases cases et arrêté (serveur) ;
        // Close : pas prouvé, mais arrêté à DirectHitRange cases au plus (le premier coup peut être tenté) ;
        // Far : échec de la marche (Why).
        async Task<(WalkOutcome Outcome, string? Why)> WalkAsync(NearbyResource tree)
        {
            await ctx.CheckGuardsAsync().ConfigureAwait(false);
            ctx.BeginStep($"Approcher « {tree.Name} »");
            walks++;
            ctx.Count(MapWalks);
            ctx.Log(LogLevel.Info, $"Marche par la carte n° {walks} de la tâche, vers « {tree.Name} » ({tree.Position.ScreenText}).");
            var walk = await ctx.GestureAsync(t => ctx.Skills.WalkNearAsync(tree, t), WalkMax).ConfigureAwait(false);
            if (Ends(walk) is { } walkEnd)
            {
                ctx.FailStep(walkEnd.Reason);
                throw new TaskStoppedException(walkEnd);
            }
            if (walk.IsOk && await ctx.WaitForAsync(() => Near(ctx.World.Snapshot, tree) ? WaitSignal.Done : WaitSignal.Pending, ArriveProof).ConfigureAwait(false))
            {
                ctx.EndStep($"à {DistanceTo(tree):0.0} cases de l'arbre, arrêté (serveur)");
                return (WalkOutcome.Near, null);
            }
            var why = walk.IsOk ? $"pas arrivé à {ApproachCases:0} cases de l'arbre, ou pas arrêté (serveur)" : walk.Reason ?? "trajet raté";
            var s = ctx.World.Snapshot;
            if (s?.Walking != true && DistanceTo(tree) is { } d && d <= DirectHitRange)
            {
                ctx.Log(LogLevel.Info, $"Marche : {why} ; arbre à {d:0.0} cases : pas d'échec compté, premier coup tenté directement.");
                return (WalkOutcome.Close, why);
            }
            return (WalkOutcome.Far, why);
        }

        // v0.5.8 : se placer face à l'arbre, à bonne distance. Vrai = placé et arrêté (serveur) ; sinon la raison.
        async Task<(bool Placed, string? Why)> RepositionAsync(NearbyResource tree, ServerPosition cartAt)
        {
            await ctx.CheckGuardsAsync().ConfigureAwait(false);
            ctx.BeginStep($"Se placer face à « {tree.Name} »");
            ctx.Count(Repositions);
            var moved = await ctx.GestureAsync(t => ctx.Skills.RepositionAsync(tree, cartAt, t), RepositionMax).ConfigureAwait(false);
            if (Ends(moved) is { } movedEnd)
            {
                ctx.FailStep(movedEnd.Reason);
                throw new TaskStoppedException(movedEnd);
            }
            // Un replacement raté laisse l'étape ouverte : Fail la ferme avec la raison complète (une seule ligne au journal).
            if (!moved.IsOk)
            {
                return (false, moved.Reason ?? "replacement raté");
            }
            if (!await ctx.WaitForAsync(() => ctx.World.Snapshot?.Walking == true ? WaitSignal.Pending : WaitSignal.Done, ArriveProof).ConfigureAwait(false))
            {
                return (false, "le personnage marche encore après le replacement");
            }
            ctx.EndStep($"à {DistanceTo(tree):0.0} cases de l'arbre, arrêté (serveur)");
            return (true, null);
        }

        // Premier coup, preuve lue sur le serveur. Struck : arbre frappé (lui ou un voisin du palier près du chariot).
        // v0.5.12 : coupe d'un arbre pas permis vue sur le serveur : un clic au sol à 3 cases, à l'opposé de l'arbre, l'interrompt
        // (la marche arrête la récolte). Sans ce geste branché, ou s'il échoue, arrêt de sécurité : jamais laisser couper.
        // final = faux : la coupe est arrêtée mais ce n'est pas une preuve d'arbre interdit (ressources pas encore relues).
        async Task StopForbiddenCutAsync(NearbyResource res, bool final = true)
        {
            ctx.Log(LogLevel.Alerte, $"Coupe interdite vue sur le serveur : « {res.Name} » ({res.Position.ScreenText}) : arrêt de la coupe.");
            blacklist[res.EntityId] = DateTimeOffset.MaxValue;
            var me = ctx.World.Snapshot?.Position;
            if (ctx.Skills is IDangerSkills d && me is { } p)
            {
                var r = await WalkRule.FirstClickAsync(WalkRule.AwayFrom(p, res.Position),
                    away => ctx.GestureAsync(t => d.FleeTowardAsync(away, false, t), TimeSpan.FromSeconds(15))).ConfigureAwait(false);
                if (r.IsOk && await ctx.WaitForAsync(() => ForbiddenCut(ctx.World.Snapshot, Allowed, tier, Kind) is null
                    && !(ctx.World.Snapshot?.Action is { Type: "Extract" } a && a.Target == res.EntityId) ? WaitSignal.Done : WaitSignal.Pending,
                    TimeSpan.FromSeconds(10)).ConfigureAwait(false))
                {
                    ctx.Log(LogLevel.Info, $"Coupe de « {res.Name} » arrêtée (serveur).");
                    // Règle absolue (Julien 21/12) : un arbre planté, fertile ou pas reconnu sauvage touché = arrêt définitif, même
                    // si la coupe s'est arrêtée. Seul un arbre sauvage (autre palier, hors zone) laisse la récolte continuer.
                    // v0.5.14 (relecture) : un arbre sauvage hors liste (Dead Tree, Ancient Pine…) n'est pas un arbre de Julien :
                    // échec ordinaire. Étiquette inconnue (données du jeu périmées) = traité comme un arbre inconnu : arrêt.
                    // E-012, étendu le 22/12 au bois et à la pierre : une pousse plantée touchée est aussi un arrêt définitif.
                    if (final && HarvestTargets.LooksPlanted(res))
                    {
                        throw new TaskStoppedException(TaskEnd.Halted($"plantation touchée : « {res.Name} » ; récolte arrêtée, le bot attend Julien")
                            with { Cause = StopCause.ArbreInterdit });
                    }
                    // Tests corsés « coupe » (24/12) : arbre SAUVAGE refusé seulement parce qu'un objet ou un arbre a été posé à 3 cases
                    // ou moins (planté pendant la coupe, ou lu en retard). Rien de Julien n'a été touché : coupe arrêtée, arbre écarté pour
                    // la nuit, la récolte continue ailleurs (avant : arrêt définitif, nuit perdue).
                    if (final && res.Planting == PlantingCheck.Near && WildTrees.IsKnownWild(res with { Planting = PlantingCheck.Clear }))
                    {
                        ctx.Log(LogLevel.Alerte, $"« {res.Name} » est sauvage mais un objet posé ou planté est à {WildTrees.PlantingClearCases:0} cases ou moins : arbre écarté pour la nuit, la récolte continue ailleurs.");
                        return;
                    }
                    if (final && (res.Tag is null || res.IsTree) && !WildTrees.IsKnownWild(res) && WildTrees.Refusal(res) is { } planted)
                    {
                        throw new TaskStoppedException(TaskEnd.Halted($"arbre interdit touché : {planted} ; coupe arrêtée, le bot attend Julien")
                            with { Cause = StopCause.ArbreInterdit });
                    }
                    return;
                }
            }
            throw new TaskStoppedException(TaskEnd.Halted($"coupe d'un arbre pas permis (« {res.Name} ») pas arrêtée : arrêt de sécurité")
                with { Cause = StopCause.ArbreInterdit });
        }

        // v0.5.27 (relecture) : le dernier coup est tombé sur un voisin laissé (pente, hors de portée du chariot) : l'arbre choisi n'y
        // est pour rien, il est refrappé une fois avant de compter un échec.
        var neighbourLeft = false;
        // 25/12 (règle de Julien : jamais un arbre planté ou fertile ; simulateur, coupe dur 74005) : un objet posé ou planté à
        // PlantingClearCases cases ou moins de l'arbre visé, vu juste avant le coup (ou après un coup refusé pour cela) : arbre écarté
        // pour la nuit, sans compter d'échec, et le bot change d'arbre. Vrai après un HitAsync qui l'a vu.
        var plantedNear = false;
        // Arbre relu sur le serveur maintenant : encore sauvage, mais un objet posé ou planté est apparu tout près.
        bool PlantedNearNow(NearbyResource tree) =>
            ctx.World.Snapshot?.Resources.FirstOrDefault(x => x.EntityId == tree.EntityId) is { Planting: PlantingCheck.Near } live
            && HarvestTargets.Refusal(Kind, live with { Planting = PlantingCheck.Clear }) is null;
        (NearbyResource? Struck, string? Why) AsidePlanted(NearbyResource tree, string when)
        {
            plantedNear = true;
            blacklist[tree.EntityId] = DateTimeOffset.MaxValue;
            Save(null);
            ctx.Log(LogLevel.Alerte, $"« {tree.Name} » : un objet posé ou planté est apparu à {WildTrees.PlantingClearCases:0} cases ou moins ({when}) : pas de coup, arbre écarté pour la nuit, le bot change d'arbre.");
            return (null, $"« {tree.Name} » écarté pour la nuit : objet posé ou planté à {WildTrees.PlantingClearCases:0} cases ou moins ({when})");
        }
        async Task<(NearbyResource? Struck, string? Why)> HitAsync(NearbyResource tree, ServerPosition cartAt, string step = "Frapper")
        {
            neighbourLeft = false;
            plantedNear = false;
            await ctx.CheckGuardsAsync().ConfigureAwait(false);
            ctx.BeginStep($"{step} « {tree.Name} »");
            if (PlantedNearNow(tree))
            {
                return AsidePlanted(tree, "avant le coup");
            }
            var before = ctx.World.Snapshot?.LastExtract;
            var seenBefore = ctx.World.Snapshot?.Resources ?? [];
            var hitAt = ctx.Now;
            var hit = await ctx.GestureAsync(t => ctx.Skills.FirstHitAsync(tree, t), HitMax).ConfigureAwait(false);
            if (Ends(hit) is { } hitEnd)
            {
                ctx.FailStep(hitEnd.Reason);
                throw new TaskStoppedException(hitEnd);
            }
            NearbyResource? struck = null;
            if (hit.IsOk)
            {
                await ctx.WaitForAsync(() => (struck = Struck(ctx.World.Snapshot, before)) is null ? WaitSignal.Pending : WaitSignal.Done, HitProof).ConfigureAwait(false);
            }
            if (struck is null && ForbiddenCut(ctx.World.Snapshot, Allowed, tier, Kind) is { } forbidden)
            {
                await StopForbiddenCutAsync(forbidden).ConfigureAwait(false);
                wrongTreeStruck = true;
                return (null, $"« {forbidden.Name} » frappé par erreur ({ForbiddenHit} : autre palier ou hors zone) : coupe arrêtée");
            }
            if (struck is null && ctx.World.Snapshot?.Action is { Type: "Extract", Target: { } unknown }
                && ctx.World.Snapshot.Resources.All(r => r.EntityId != unknown))
            {
                // v0.5.14 (relecture) : le compte des 3 s ne tourne que sur une liste de ressources relue (lecteur sain, liste non vide).
                // Après une reconnexion du lecteur, la liste est vide un moment : la coupe est arrêtée, sans arrêt définitif.
                bool Loaded(PlayerSnapshot s) => s.Resources.Count > 0 && string.IsNullOrEmpty(ctx.World.Trouble);
                var proven = await WaitUnknownAsync(unknown).ConfigureAwait(false);
                // Simulateur 22/12 : arbre sauvage lu juste avant le coup et tombé depuis (autre joueur) : le jeu montre encore la récolte un
                // moment. Ou bien la dernière ressource abattue par le bot, déjà partie de la liste avant ce coup (22/12, cueillette : 4 nuits
                // sur 50 finies ainsi). Dans les deux cas, cet identifiant exact, reconnu sauvage quand il était lu. Ce n'est pas une chose inconnue. Cible 0 = donnée vide. Coupe arrêtée, sans arrêt définitif.
                if (proven == true && IsFelledWildOrEmpty(unknown, tree, seenBefore.Concat(memory.JustFelled(ctx.Now)), Kind))
                {
                    await StopForbiddenCutAsync(tree with { EntityId = unknown, Name = "arbre tombé ou cible vide" }, final: false).ConfigureAwait(false);
                    return (null, "arbre tombé pendant le premier coup : coupe arrêtée");
                }
                if (proven is not null)
                {
                    // Le serveur montre une récolte sur une chose absente des ressources relues (un arbre posé par un joueur n'y est
                    // pas) : on ne devine pas.
                    await StopForbiddenCutAsync(tree with { EntityId = unknown, ResourceId = 0, Name = "chose inconnue", Tag = null }, final: proven.Value).ConfigureAwait(false);
                    if (!proven.Value)
                    {
                        return (null, "ressources du serveur pas encore relues (reconnexion ?) : coupe arrêtée par prudence");
                    }
                }

                // Null = la récolte inconnue a cessé (ou la cible est apparue) ; vrai = inconnue 3 s sur une liste relue ;
                // faux = liste pas relue (3 s de suite, ou 15 s sans preuve) : coupe arrêtée, sans arrêt définitif.
                async Task<bool?> WaitUnknownAsync(ulong id)
                {
                    var loadedSince = (DateTimeOffset?)null;
                    var start = ctx.Now;
                    bool? result = false;
                    await ctx.WaitForAsync(() =>
                    {
                        if (ctx.World.Snapshot is not { Action: { Type: "Extract", Target: { } t } } s || t != id || s.Resources.Any(r => r.EntityId == t))
                        {
                            result = null;
                            return WaitSignal.Done;
                        }
                        if (Loaded(s))
                        {
                            loadedSince ??= ctx.Now;
                            if (ctx.Now - loadedSince.Value >= UnknownCutProof)
                            {
                                result = true;
                                return WaitSignal.Done;
                            }
                        }
                        else
                        {
                            loadedSince = null;
                            if (ctx.Now - start >= UnknownCutProof)
                            {
                                result = false;
                                return WaitSignal.Done;
                            }
                        }
                        return WaitSignal.Pending;
                    }, TimeSpan.FromSeconds(15)).ConfigureAwait(false);
                    return result;
                }
            }
            if (struck is null && PlantedNearNow(tree))
            {
                // Le geste a refusé M pour cela (MainWindow.FirstHit relit la cible juste avant M).
                return AsidePlanted(tree, "pendant la visée");
            }
            if (struck is null)
            {
                return (null, hit.IsOk ? $"le serveur ne montre aucune récolte sur {HarvestTargets.One(Kind)} T{tier}" : hit.Reason ?? "premier coup raté");
            }
            if (hit.HitEntityId is { } said && said != struck.EntityId)
            {
                ctx.Log(LogLevel.Detail, $"Le premier coup annonçait l'entité {said}, le serveur montre « {struck.Name} » : le serveur fait foi.");
            }
            lastHit = hitAt;
            hitSincePlanB = true;
            if (struck.EntityId != tree.EntityId)
            {
                var fromCart = struck.Position.ScreenDistanceTo(cartAt);
                if (!TreeChooser.InCartReach(struck.Position, cartAt))
                {
                    // Le bois de cet arbre n'irait pas dans le chariot (dépôt près de l'arbre, extract.rs).
                    blacklist[struck.EntityId] = ctx.Now + BlacklistFor;
                    Save(null);
                    neighbourLeft = true;
                    return (null, $"voisin « {struck.Name} » frappé à {fromCart:0.0} cases du chariot : son bois n'irait pas au chariot");
                }
                if (_options.TreeWanted?.Invoke(struck) == false)
                {
                    // v0.5.27 (grande série v0.5.26 : coupe extrême 75016, écart 18 pour une limite de 5, confirmée par Julien le
                    // 24/12) : un voisin frappé par erreur sur une pente est laissé, comme au choix ; le bot revient à son arbre.
                    blacklist[struck.EntityId] = ctx.Now + BlacklistFor;
                    Save(null);
                    neighbourLeft = true;
                    return (null, $"voisin « {struck.Name} » frappé par erreur sur une pente trop forte : laissé");
                }
                ctx.Count(Neighbours);
                ctx.Log(LogLevel.Info, $"Voisin pris : « {struck.Name} » ({struck.Position.ScreenText}) frappé au lieu de « {tree.Name} », même palier : accepté.");
            }
            ctx.EndStep($"récolte de « {struck.Name} » vue sur le serveur");
            return (struck, null);
        }

        while (true)
        {
            // 1. Contrôles.
            await ctx.CheckGuardsAsync().ConfigureAwait(false);
            ctx.BeginStep("Contrôles");
            var snap = ctx.World.Snapshot;
            if (snap?.Position is not { } me)
            {
                ctx.FailStep("position du personnage inconnue");
                return TaskEnd.Failed("position du personnage inconnue");
            }
            var cart = ctx.World.Cart;
            lastCart = cart ?? lastCart;
            if (cart is null)
            {
                ctx.FailStep("aucun chariot sorti");
                return TaskEnd.Failed("aucun chariot sorti : sors le chariot près des arbres");
            }
            var fullSeen = FullSeen();
            // Chariot et chèvre ensemble : on ne part que quand les deux sont pleins (D-139).
            var hold = CartRule.Together(ctx.World);
            if (CartRule.IsFull(hold, learned, fullSeen))
            {
                ctx.EndStep(FullReason(hold));
                EndedFull = true;
                return TaskEnd.Finished(FullReason(hold));
            }
            if (BagLow(snap))
            {
                ctx.EndStep(BagLowReason(snap));
                EndedFull = true;
                return TaskEnd.Finished(BagLowReason(snap));
            }
            if (DepositTime(ctx))
            {
                ctx.EndStep(DepositTimeReason);
                EndedFull = true;
                return TaskEnd.Finished(DepositTimeReason);
            }
            hunger.Note(ctx.Now, snap.Satiation);
            var room = CartRule.Room(hold, learned);
            // 24/12 (pierre simulée, nuit dure) : chariot sans case vide, chargé d'une autre récolte (troncs de la veille) : la pierre ou
            // les racines n'y entrent pas et tombaient au sol au premier coup. Pierre : dépôt d'abord. Bois et cueillette (fleurs et baies vont au sac) : inchangés.
            if (room == CartRoom.Unsure && Kind == HarvestKind.Pierre)
            {
                var why = $"chariot {cart.CargoText} sans case vide, peut-être chargé d'une autre récolte : dépôt d'abord";
                ctx.EndStep(why);
                EndedFull = true;
                return TaskEnd.Finished(why);
            }
            if (room == CartRoom.Unsure)
            {
                ctx.Log(LogLevel.Info, $"Chariot {cart.CargoText} : aucune case vide, cargaison du bois pas encore connue : un arbre pour voir s'il y a de la place.");
            }
            // v0.5.9 (E-007) : objectif de la nuit, vérifié entre deux arbres seulement (jamais au milieu d'une coupe).
            if (_options.TargetTrees is { } target && ctx.Counters.GetValueOrDefault(TreesCut) >= target)
            {
                ctx.EndStep($"objectif atteint : {target} {Noun}s");
                return TaskEnd.Finished($"objectif atteint : {ctx.Counters.GetValueOrDefault(TreesCut)} {Noun}s {HarvestTargets.Done(Kind)}s (objectif {target})");
            }
            if (stopAt is { } endAt && ctx.Now >= endAt)
            {
                ctx.EndStep("heure de fin atteinte");
                return TaskEnd.Finished($"heure de fin atteinte ({endAt.ToLocalTime():HH:mm})");
            }
            ctx.EndStep($"position {me.ScreenText}, chariot {cart.CargoText} à {cart.Position.ScreenDistanceTo(me):0.0} cases");

            // 2. Choisir (ou suivre une coupe déjà en cours sur un arbre du palier près du chariot).
            await ctx.CheckGuardsAsync().ConfigureAwait(false);
            ctx.BeginStep($"Choisir {HarvestTargets.One(Kind)}");
            var now = ctx.Now;
            foreach (var expired in blacklist.Where(b => b.Value <= now).Select(b => b.Key).ToList())
            {
                blacklist.Remove(expired);
            }
            var cartAtHit = cart;
            // 24/12 (tests corsés, dur 74017) : un coup sur un autre arbre (frappé par erreur) donne SA cargaison au chariot. Comptée
            // comme « reçue » pendant la coupe de l'arbre voulu, elle était apprise : sa case (1 tronc d'un autre bois) passait pour
            // une place libre, le bot ne partait pas et la case du bon bois débordait au sol. Le point de départ de l'apprentissage
            // est donc relu après un tel coup.
            var learnCart = cart;
            var learnGoat = ctx.World.Goat;
            wrongTreeStruck = false;
            // Relecture du 24/12 : aussi après une relance de coupe qui a d'abord touché un autre arbre.
            void RelearnAfterWrongTree()
            {
                if (wrongTreeStruck)
                {
                    learnCart = ctx.World.Cart ?? learnCart;
                    learnGoat = ctx.World.Goat ?? learnGoat;
                    wrongTreeStruck = false;
                }
            }
            NearbyResource? struck;
            // E-008 : coupe mesurable pour le rythme (pas une coupe suivie déjà en cours, ni l'arbre d'un point de reprise).
            var measurable = true;
            if (Ongoing(ctx.World.Snapshot, cart.Position, blacklist) is { } ongoing)
            {
                ctx.EndStep($"coupe de « {ongoing.Name} » ({ongoing.Position.ScreenText}) déjà en cours : suivie, pas de nouveau coup");
                resumeId = null;
                struck = ongoing;
                lastHit = ctx.Now;
                measurable = false;
            }
            else
            {
                var resumed = ResumedTree(snap);
                // v0.5.16 (relecture) : un arbre repris d'un point de reprise repasse par la règle du terrain plat.
                // 23/12 (simulateur, graine 74014) : et par les règles de l'arbre permis : après une fuite, l'arbre entamé est souvent dans
                // le coin dangereux ; repris quand même, il était ensuite compté « frappé par erreur ».
                if (resumed is not null && (_options.TreeWanted?.Invoke(resumed) == false || !Allowed(resumed)))
                {
                    resumed = null;
                }
                if (resumed is not null && !resumeWaited && snap.Stamina is not null && !CutStallWatch.IsFull(snap))
                {
                    // Point repris pendant un repos d'endurance : la coupe peut reprendre seule. Attendre (ResumeRestWait au
                    // plus) qu'elle reprenne ou que l'endurance soit pleine, puis revoir l'étape (Ongoing la suivra).
                    resumeWaited = true;
                    ctx.EndStep($"« {resumed.Name} » entamé, endurance pas pleine : attente de {ResumeRestWait.TotalSeconds:0} s au plus");
                    await ctx.WaitForAsync(() => Ongoing(ctx.World.Snapshot, cart.Position, blacklist) is not null
                        || ctx.World.Snapshot is { } w && CutStallWatch.IsFull(w) ? WaitSignal.Done : WaitSignal.Pending, ResumeRestWait).ConfigureAwait(false);
                    continue;
                }
                if (resumeId is { } rid)
                {
                    resumeId = null;
                    var gone = resumed is null && snap.Resources.All(x => x.EntityId != rid) && me.ScreenDistanceTo(resumePos) <= ReadDistance;
                    ctx.Log(LogLevel.Info, resumed is not null
                        ? $"Reprise : « {resumed.Name} » entamé, frappé en premier."
                        : gone
                            ? $"Reprise : « {resumeName} » n'est plus là : abattu pendant l'arrêt, pas compté."
                            : $"Reprise : « {resumeName} » pas repris (hors de la zone lue, en liste noire, loin du chariot, en pente ou dans un coin dangereux) : choix normal.");
                    // Simulateur 22/12 (relief, graine 2342) : l'arbre entamé du point de reprise est tombé pendant l'arrêt, et le jeu montre
                    // encore sa récolte quand le premier coup suivant rate. C'est l'arbre du bot, pas une chose inconnue : noté comme
                    // « dernier abattu », avec son nom de la liste des arbres sauvages (sinon rien n'est accepté, comme avant).
                    if (gone && Kind == HarvestKind.Bois && resumeName is not null && WildTrees.IdOf(resumeName) is var wildId and > 0)
                    {
                        memory.LastFelled = (new NearbyResource(rid, wildId, resumeName, tier, "Tree", resumePos, 0), ctx.Now);
                    }
                }
                measurable = resumed is null;
                var skip = blacklist.Keys.ToHashSet();
                var sift = resumed is null ? Sift(snap, cart.Position, skip) : null;
                var tree = resumed ?? TreeChooser.Choose(sift!.Kept, tier, me, cart.Position, skip, Kind);
                if (tree is null)
                {
                    ctx.EndStep($"{HarvestTargets.None(Kind)} trouvé{(Kind == HarvestKind.Bois ? "" : "e")} ({sift!.Text(Kind)})");
                    if (await PlanBOr(TaskEnd.Finished($"plus {HarvestTargets.Of(Kind)} à portée du chariot")).ConfigureAwait(false) is { } noTree)
                    {
                        EndedNoTree = noTree.Kind == StopKind.Fin;
                        Skipped = blacklist.Keys.ToHashSet();
                        return noTree;
                    }
                    continue;
                }
                ctx.EndStep($"« {tree.Name} » ({tree.Position.ScreenText}) à {tree.Position.ScreenDistanceTo(me):0.0} cases, "
                    + $"{tree.Position.ScreenDistanceTo(cart.Position):0.0} du chariot");

                // v0.5.9 (E-004) : la faim doit tenir toute la coupe de cet arbre ; sinon, manger d'abord (famine : arrêt si impossible).
                // Faim qui tomberait à 0 pendant cet arbre et repas impossible : arrêt AVANT la famine (relecture du 19/12).
                var (verdict, hungerWhy, leftMin, cutMin) = HungerRule.Check(ctx.World.Snapshot, tree.Health, hunger.PerMinute, cutRate);
                if (verdict is HungerVerdict.MangerAvant or HungerVerdict.Famine
                    && await EatAsync(hungerWhy, verdict == HungerVerdict.Famine, leftMin < cutMin).ConfigureAwait(false) is { } hungerEnd)
                {
                    return hungerEnd;
                }

                // 3. Approcher : par la carte seulement si l'arbre est loin.
                var walked = false;
                if (tree.Position.ScreenDistanceTo(me) > DirectHitRange)
                {
                    walked = true;
                    var (outcome, why) = await WalkAsync(tree).ConfigureAwait(false);
                    if (outcome == WalkOutcome.Far)
                    {
                        if (Fail(tree, why!) is { } end && await PlanBOr(end).ConfigureAwait(false) is { } stopEnd)
                        {
                            return stopEnd;
                        }
                        continue;
                    }
                }

                // 4. Frapper.
                var (hitTree, hitWhy) = await HitAsync(tree, cart.Position).ConfigureAwait(false);
                if (hitTree is null && neighbourLeft && !plantedNear)
                {
                    // Le nouveau coup sur l'arbre choisi remplace la coupe du voisin dans le jeu.
                    ctx.FailStep(hitWhy!);
                    ctx.Log(LogLevel.Info, $"{hitWhy} : nouveau coup sur « {tree.Name} » (une fois), sans compter d'échec.");
                    (hitTree, hitWhy) = await HitAsync(tree, cart.Position).ConfigureAwait(false);
                }
                if (hitTree is null && !plantedNear && !walked && DistanceTo(tree) is { } d && d > ApproachCases)
                {
                    // Premier coup direct raté sur un arbre pas tout près : une seule marche, puis un nouvel essai.
                    ctx.FailStep(hitWhy!);
                    ctx.Log(LogLevel.Info, $"Premier coup direct raté ({hitWhy}) ; arbre à {d:0.0} cases : une marche par la carte, puis un nouvel essai.");
                    var (outcome, walkWhy) = await WalkAsync(tree).ConfigureAwait(false);
                    if (outcome == WalkOutcome.Near)
                    {
                        (hitTree, hitWhy) = await HitAsync(tree, cart.Position).ConfigureAwait(false);
                    }
                    else
                    {
                        hitWhy = $"{hitWhy} (puis marche : {walkWhy})";
                    }
                }
                if (hitTree is null && !plantedNear && ctx.World.Snapshot is { } afterMiss && afterMiss.Action?.Type != "Extract"
                    && afterMiss.Resources.Any(r => r.EntityId == tree.EntityId && r.Health is not <= 0))
                {
                    // v0.5.8 : second essai depuis une autre place, face à l'arbre, avant toute liste noire.
                    ctx.FailStep(hitWhy!);
                    ctx.Log(LogLevel.Info, $"Premier coup raté sur « {tree.Name} » ({hitWhy}) : le bot se replace face à lui, puis un second essai.");
                    var (placed, placeWhy) = await RepositionAsync(tree, cart.Position).ConfigureAwait(false);
                    if (placed)
                    {
                        var (second, secondWhy) = await HitAsync(tree, cart.Position).ConfigureAwait(false);
                        (hitTree, hitWhy) = (second, second is null ? $"{hitWhy} ; second essai après replacement : {secondWhy}" : null);
                    }
                    else
                    {
                        hitWhy = $"{hitWhy} ; replacement : {placeWhy}";
                    }
                }
                if (hitTree is null && plantedNear)
                {
                    ctx.FailStep(hitWhy!);
                    continue;
                }
                if (hitTree is null)
                {
                    if (Fail(tree, hitWhy!) is { } end && await PlanBOr(end).ConfigureAwait(false) is { } stopEnd)
                    {
                        return stopEnd;
                    }
                    continue;
                }
                struck = hitTree;
                RelearnAfterWrongTree();
            }

            // 5. Couper. v0.5.9 (E-002) : une coupe arrêtée (CutStallWatch : endurance pleine, aucune récolte, aucun coup depuis
            // 45 s) est relancée par un nouveau premier coup, MaxRelaunches fois au plus par arbre ; le filet des CutIdle reste.
            var cutting = struck;
            Save(cutting);
            var lastSave = ctx.Now;
            var cutStart = ctx.Now;
            var cutFrom = cutting.Health;
            var starvingCut = false;
            var contestedCut = false;
            var bagStop = false;
            var bagLow = false;
            string? lowReason = null;
            var gained = false;
            var full = false;
            var relaunches = 0;
            // 25/12 : relance ratée : la coupe suivante est jugée arrêtée après CutStallWatch.QuickGrace (pas 45 s).
            var quickWatch = false;
            // Relances refusées sans aucun geste parce que la reprise de la fenêtre (ou un autre premier coup) appuie sur M à ce moment :
            // pas comptées comme relances ratées, 3 fois au plus de suite (relecture du 25/12).
            var busyRefusals = 0;
            var stallGrace = CutStallWatch.StallGrace;
            var felled = false;
            var stalled = false;
            // Arbre sauvage devenu voisin d'un objet posé ou planté : coupe arrêtée, arbre écarté pour la nuit (pas un échec).
            var setAside = false;
            void Learn()
            {
                var got = CartRule.Gained(learnCart, ctx.World.Cart).Union(CartRule.Gained(learnGoat, ctx.World.Goat)).ToList();
                if (got.Count > 0)
                {
                    gained = true;
                    foreach (var id in got.Where(learned.Add))
                    {
                        ctx.Log(LogLevel.Info, $"Le chariot reçoit la cargaison n° {id} : apprise (place = case vide ou case de cette cargaison pas pleine).");
                    }
                }
            }
            while (true)
            {
                (felled, stalled, var progressed) = await CutAsync(cutting, quickWatch).ConfigureAwait(false);
                quickWatch = false;
                if (progressed)
                {
                    relaunches = 0;
                    busyRefusals = 0;
                }
                if (contestedCut || bagStop || bagLow || setAside)
                {
                    break;
                }
                if (starvingCut)
                {
                    // Famine pendant la coupe : manger (la reprise relance la coupe ensuite), sinon arrêt avant le K.O.
                    starvingCut = false;
                    ctx.FailStep("famine pendant la coupe");
                    if (await EatAsync("faim à 0 pendant la coupe", famine: true, soon: true).ConfigureAwait(false) is { } starvedEnd)
                    {
                        return starvedEnd;
                    }
                    continue;
                }
                if (full || felled || !stalled || relaunches >= MaxRelaunches)
                {
                    break;
                }
                relaunches++;
                ctx.Count(Relaunches);
                ctx.FailStep(CutStallWatch.Reason(ctx.World.Snapshot, stallGrace));
                ctx.Log(LogLevel.Info, $"Coupe de « {cutting.Name} » arrêtée : relance n° {relaunches} sur {MaxRelaunches} (nouveau premier coup).");
                var (again, againWhy) = await HitAsync(cutting, cartAtHit.Position, "Relancer la coupe de").ConfigureAwait(false);
                if (again is null && plantedNear)
                {
                    // Pas d'échec : la fin de la boucle ferme l'étape et écarte l'arbre pour la nuit (comme une plantation vue en coupant).
                    setAside = true;
                    break;
                }
                if (again is null)
                {
                    // Relance ratée : la coupe reste suivie (la reprise automatique peut encore la relancer). 25/12 : la suivante part
                    // après QuickGrace, pas après 45 s ; MaxRelaunches borne toujours les relances sans aucun coup lu.
                    ctx.FailStep(againWhy!);
                    quickWatch = true;
                    if (againWhy!.Contains(" en cours", StringComparison.Ordinal) && busyRefusals < 3)
                    {
                        busyRefusals++;
                        relaunches--;
                        continue;
                    }
                    if (relaunches % 2 == 0 && relaunches < MaxRelaunches && ctx.World.Snapshot is { } missed && missed.Action?.Type != "Extract")
                    {
                        // Comme au premier coup (v0.5.8) : toutes les deux relances ratées de la même place, la suivante part d'une autre,
                        // face à l'arbre (simulateur, dur 74003 : 4 contours pas vus de suite au même endroit, arbre à moitié coupé écarté).
                        ctx.Log(LogLevel.Info, $"{relaunches} relances ratées sur « {cutting.Name} » : le bot se replace face à lui avant la suivante.");
                        var (placed, placeWhy) = await RepositionAsync(cutting, cartAtHit.Position).ConfigureAwait(false);
                        if (!placed)
                        {
                            // L'étape du replacement reste ouverte quand il rate : la fermer ici (une ligne au journal).
                            ctx.FailStep($"replacement : {placeWhy} ; relance depuis la même place");
                        }
                    }
                    continue;
                }
                if (again.EntityId != cutting.EntityId)
                {
                    // Voisin frappé à la relance : le rythme de coupe se mesure sur lui, depuis maintenant.
                    (cutStart, cutFrom) = (ctx.Now, again.Health);
                }
                RelearnAfterWrongTree();
                cutting = again;
                Save(cutting);
            }

            // Attend la chute de l'arbre. Felled : abattu ; Stalled : coupe arrêtée (CutStallWatch) ; ni l'un ni l'autre :
            // CutIdle sans aucun coup, ou chariot plein (full).
            async Task<(bool Felled, bool Stalled, bool Progressed)> CutAsync(NearbyResource cutting, bool quick)
            {
                ctx.BeginStep($"Couper « {cutting.Name} »");
                // 25/12 : santé lue maintenant. Avant, après une relance ratée, la santé de l'arbre au moment de son choix (souvent une
                // heure plus tôt) passait pour un coup : le compte des relances repartait à zéro à chaque fois (relances sans fin, 45 s
                // perdues chacune ; simulateur, dur 74005 : 5 de suite).
                var lastHealth = ctx.World.Snapshot?.Resources.FirstOrDefault(x => x.EntityId == cutting.EntityId)?.Health ?? cutting.Health;
                var lastExtract = ctx.World.Snapshot?.LastExtract;
                DateTimeOffset? absentSince = null;
                var watch = new CutStallWatch(ctx.Now, quick);
                // Santé lue maintenant (pas celle du choix) : les coups donnés avant ne passent pas pour ceux d'un autre.
                var contest = new ContestWatch(ctx.World.Snapshot?.Resources.FirstOrDefault(x => x.EntityId == cutting.EntityId)?.Health ?? cutting.Health,
                    ctx.World.Snapshot?.LastExtract);
                var stall = false;
                var progressed = false;
                NearbyResource? forbiddenSeen = null;
                var done = await ctx.WaitForAsync(() =>
                {
                    if (ForbiddenCut(ctx.World.Snapshot, Allowed, tier, Kind) is { } f)
                    {
                        forbiddenSeen = f;
                        return WaitSignal.Done;
                    }
                    var signal = CutSignal();
                    if (signal == WaitSignal.Progress)
                    {
                        watch.Progress(ctx.Now);
                        progressed = true;
                        if (ctx.Now - lastSave >= CheckpointEvery)
                        {
                            lastSave = ctx.Now;
                            Save(cutting);
                        }
                    }
                    else if (signal == WaitSignal.Pending && ctx.World.Snapshot is { } snap
                        && watch.Stalled(ctx.Now, snap, snap.Resources.Any(r => r.EntityId == cutting.EntityId && r.Health is not <= 0)))
                    {
                        stall = true;
                        stallGrace = watch.Grace;
                        return WaitSignal.Done;
                    }
                    return signal;
                }, CutIdle).ConfigureAwait(false);
                if (forbiddenSeen is { } bad)
                {
                    await StopForbiddenCutAsync(bad).ConfigureAwait(false);
                    // Revenu sans arrêt définitif : seul cas, un arbre sauvage refusé pour un objet posé tout près (écarté pour la nuit).
                    setAside = bad.EntityId == cutting.EntityId;
                    return (false, false, progressed);
                }
                return (done && !stall && !full && !starvingCut && !contestedCut && !bagStop && !bagLow, stall, progressed);


                WaitSignal CutSignal()
                {
                    Learn();
                    var s = ctx.World.Snapshot;
                    hunger.Note(ctx.Now, s?.Satiation);
                    if (!itemsAlerted && overflow.Seen(s).Items)
                    {
                        itemsAlerted = true;
                        ctx.Count(ItemsDropped);
                        if (_options.StopOnBagFull)
                        {
                            ctx.Log(LogLevel.Alerte, "Sac plein : des objets (écorce, sève…) tombent au sol dans un tas à ton nom. Arrêt propre de la récolte : vide le sac puis F3.");
                            bagStop = true;
                            return WaitSignal.Done;
                        }
                        ctx.Log(LogLevel.Alerte, "Sac plein : des objets (écorce, sève…) tombent au sol dans un tas à ton nom. La coupe continue (les troncs vont au chariot).");
                    }
                    var r = s?.Resources.FirstOrDefault(x => x.EntityId == cutting.EntityId);
                    // Arbre tombé d'abord : il est compté, même si son dernier tronc a rempli le chariot.
                    if (r?.Health is <= 0)
                    {
                        return WaitSignal.Done;
                    }
                    // Absence lue seulement près de l'arbre (zone lue), et confirmée pendant FelledConfirm.
                    if (s is not null && r is null && s.Position is { } p && p.ScreenDistanceTo(cutting.Position) <= ReadDistance)
                    {
                        absentSince ??= ctx.Now;
                        // Chute en cours de confirmation : le chariot plein attend (l'arbre est compté d'abord).
                        return ctx.Now - absentSince >= FelledConfirm ? WaitSignal.Done : WaitSignal.Pending;
                    }
                    else
                    {
                        absentSince = null;
                    }
                    // v0.5.9 (E-004) : famine : la garde « attaqué » ignore la vie qui baisse à faim 0 ; le moteur s'en charge.
                    if (s?.Satiation is <= 0)
                    {
                        starvingCut = true;
                        return WaitSignal.Done;
                    }
                    // v0.5.9 (E-005) : un autre joueur coupe le même arbre : le laisser.
                    if (r is not null && contest.Note(ctx.Now, r.Health, s?.LastExtract, cutting.EntityId, s?.Action?.Type == "Extract"))
                    {
                        contestedCut = true;
                        return WaitSignal.Done;
                    }
                    if (CartRule.IsFull(CartRule.Together(ctx.World), learned, FullSeen()))
                    {
                        full = true;
                        return WaitSignal.Done;
                    }
                    // Cycle : sac presque plein pendant la coupe : partir déposer avant que des objets tombent au sol.
                    // Essai court : l'heure du dépôt est passée : même départ.
                    if (BagLow(s) || DepositTime(ctx))
                    {
                        bagLow = true;
                        lowReason = BagLow(s) ? BagLowReason(s) : DepositTimeReason;
                        return WaitSignal.Done;
                    }
                    if (s is null || r is null)
                    {
                        return WaitSignal.Pending;
                    }
                    var progress = false;
                    if (r.Health is { } h && (lastHealth is not { } lh || h < lh))
                    {
                        progress = lastHealth is not null;
                        lastHealth = h;
                    }
                    if (s.LastExtract is { } x && x.Target == cutting.EntityId && !Equals(x, lastExtract))
                    {
                        progress = true;
                        HitLanded();
                    }
                    lastExtract = s.LastExtract;
                    return progress ? WaitSignal.Progress : WaitSignal.Pending;
                }
            }
            if (full && overflow.Seen(ctx.World.Snapshot).Cargo
                && CartFarReason(cutting.Position, ctx.World.Cart, ctx.World.Goat, learned, ctx.World.InventoryFullSeen(lastHit), Cargo) is { } far)
            {
                ctx.EndStep(far);
                EndedCartFar = true;
                return TaskEnd.Finished(far);
            }
            if (full)
            {
                var reason = FullReason(CartRule.Together(ctx.World));
                ctx.EndStep(reason);
                EndedFull = true;
                return TaskEnd.Finished(reason);
            }
            if (bagLow)
            {
                var low = lowReason ?? BagLowReason(ctx.World.Snapshot);
                ctx.EndStep(low);
                EndedFull = true;
                return TaskEnd.Finished(low);
            }
            if (bagStop)
            {
                ctx.EndStep("sac plein");
                EndedFull = true;
                return TaskEnd.Finished("sac plein : objets tombés au sol (interrupteur « Arrêter si le sac déborde » allumé)");
            }
            if (contestedCut)
            {
                // Pas un échec : l'arbre est laissé à l'autre joueur, le bot passe au suivant.
                ctx.EndStep($"« {cutting.Name} » cédé : {ContestWatch.Reason}");
                blacklist[cutting.EntityId] = ctx.Now + BlacklistFor;
                ctx.Count(Ceded);
                ctx.Log(LogLevel.Info, $"« {cutting.Name} » laissé à un autre joueur, en liste noire {BlacklistFor.TotalMinutes:0} min.");
                Save(null);
                // Cédé en plein repos d'endurance : attendre l'endurance (ResumeRestWait au plus) avant l'arbre suivant, sinon
                // son premier coup serait refusé (relecture du 19/12).
                if (ctx.World.Snapshot is { Stamina: not null } rest && !CutStallWatch.IsFull(rest))
                {
                    ctx.BeginStep("Attendre l'endurance");
                    var full2 = await ctx.WaitForAsync(() => ctx.World.Snapshot is { } w && CutStallWatch.IsFull(w) ? WaitSignal.Done : WaitSignal.Pending,
                        ResumeRestWait).ConfigureAwait(false);
                    if (full2)
                    {
                        ctx.EndStep("endurance pleine (serveur)");
                    }
                    else
                    {
                        ctx.FailStep($"endurance pas pleine en {ResumeRestWait.TotalMinutes:0} min : arbre suivant quand même");
                    }
                }
                continue;
            }
            if (setAside)
            {
                // Relecture PR 88 : pas de Fail ici, il ramenait la liste noire à 20 min et notait une fausse raison.
                ctx.FailStep($"« {cutting.Name} » écarté pour la nuit : objet posé ou planté à {WildTrees.PlantingClearCases:0} cases ou moins");
                Save(null);
                continue;
            }
            if (!felled)
            {
                var why = stalled
                    ? $"{CutStallWatch.Reason(ctx.World.Snapshot, stallGrace)} ; {MaxRelaunches} relances sans reprise"
                    : $"coupe bloquée : aucun coup en {CutIdle.TotalMinutes:0} min";
                if (Fail(cutting, why) is { } end && await PlanBOr(end).ConfigureAwait(false) is { } stopEnd)
                {
                    return stopEnd;
                }
                continue;
            }
            ctx.EndStep($"« {cutting.Name} » abattu (plus dans l'instantané, ou santé à 0)");

            // 6. Compter. Le bois doit être entré dans le chariot : sinon il part au sol.
            ctx.Count(TreesCut);
            LastCut = cutting.Position;
            memory.LastFelled = (cutting, ctx.Now);
            failures.Clear();
            memory.Pauses = 0;
            Save(null);
            // v0.5.9 (E-004) : rythme de coupe mesuré (points par minute), pour prévoir la faim du prochain arbre.
            if (measurable && cutFrom is > 0 && ctx.Now - cutStart >= TimeSpan.FromMinutes(1))
            {
                // Cumul sur les arbres mesurés (somme des points ÷ somme des durées), plus stable qu'un seul arbre.
                measuredPoints += cutFrom.Value;
                measuredMinutes += (ctx.Now - cutStart).TotalMinutes;
                cutRate = Math.Clamp(measuredPoints / measuredMinutes, 50, 100_000);
                measuredRate = cutRate;
            }
            LogEstimate("pour la suite");
            // E-012 : fleurs, baies et champignons sont des objets : ils vont au sac ou à la chèvre, rien n'entre dans le chariot.
            // Sac presque plein (BagLow) et objets au sol (OverflowWatch) sont surveillés pendant la récolte, comme pour l'écorce.
            if (Kind == HarvestKind.Cueillette && WildPlants.GoesToBag(cutting))
            {
                continue;
            }
            if (!gained)
            {
                await ctx.WaitForAsync(() =>
                {
                    Learn();
                    return gained ? WaitSignal.Done : WaitSignal.Pending;
                }, CartLateUpdate).ConfigureAwait(false);
            }
            if (!gained)
            {
                if (room == CartRoom.Unsure && learned.Count == 0)
                {
                    EndedFull = true;
                    return TaskEnd.Finished($"chariot plein ({ctx.World.Cart?.CargoText} cases occupées, aucune vide, et le bois de l'arbre abattu n'y est pas entré)");
                }
                // v0.5.11 (simulateur de nuit) : faux arrêt sur un arbre déjà entamé (son bois était déjà parti). Conclure seulement
                // sur une preuve : chariot sans case libre = plein (le cycle part déposer) ; troncs (cargo) à moi au sol = perte, arrêt.
                // L'écorce ou la sève tombées du sac ne comptent pas ici (simulateur, 21/12).
                if (CartRule.Together(ctx.World) is { CargoFree: <= 0 })
                {
                    EndedFull = true;
                    return TaskEnd.Finished($"chariot plein ({ctx.World.Cart?.CargoText} cases occupées) : le bois de « {cutting.Name} » n'y est pas entré");
                }
                // Seuls les troncs tombés depuis le lancement comptent : un tas d'un tour précédent n'est pas une perte de cette coupe.
                if (overflow.CargoAddedSinceBaseline(ctx.World.Snapshot))
                {
                    return TaskEnd.Failed($"le bois de « {cutting.Name} » n'est pas entré dans le chariot et des troncs sont au sol (chariot trop loin ?) : arrêt pour ne pas les perdre")
                        with { Cause = StopCause.ObjetPerdu };
                }
                ctx.Log(LogLevel.Info, $"Bois de « {cutting.Name} » pas vu entrer dans le chariot, mais chariot pas plein et rien au sol (arbre entamé avant ?) : on continue.");
            }
        }
    }

    private enum WalkOutcome
    {
        Near,
        Close,
        Far,
    }

    // Halted → arrêt de la tâche ; raté sans nouvel essai possible → arrêt ; sinon null.
    private static TaskEnd? Ends(SkillResult r) => r.Outcome switch
    {
        SkillOutcome.Halted => TaskEnd.Halted(r.Reason ?? "arrêt de sécurité pendant le geste"),
        SkillOutcome.Failed when !r.CanRetry => TaskEnd.Failed(r.Reason ?? "geste impossible"),
        _ => null,
    };

    private static bool Near(PlayerSnapshot? s, NearbyResource tree) =>
        s?.Position is { } p && p.ScreenDistanceTo(tree.Position) <= ApproachCases && s.Walking != true;

    // Coupe déjà en cours (lancée par le joueur ou une tâche d'avant) sur un arbre du palier près du chariot.
    private NearbyResource? Ongoing(PlayerSnapshot? s, ServerPosition cart, IReadOnlyDictionary<ulong, DateTimeOffset> blacklist)
    {
        if (s?.Action is not { Type: "Extract" } action || (action.Target ?? s.LastExtract?.Target) is not { } target)
        {
            return null;
        }
        return s.Resources.FirstOrDefault(r => r.EntityId == target) is { } res
            && HarvestTargets.IsTarget(Kind, res) && res.Tier == tier && res.Health is not <= 0
            && !blacklist.ContainsKey(res.EntityId) && TreeChooser.InCartReach(res.Position, cart) ? res : null;
    }

    // Arbre du palier que le serveur montre frappé : récolte en cours, ou nouveau coup depuis « before ».
    private NearbyResource? Struck(PlayerSnapshot? s, ExtractInfo? before)
    {
        if (s is null)
        {
            return null;
        }
        var target = s.Action?.Type == "Extract" ? s.Action.Target ?? s.LastExtract?.Target : null;
        if (target is null && s.LastExtract is { } last && !Equals(last, before))
        {
            target = last.Target;
        }
        return target is { } t && s.Resources.FirstOrDefault(r => r.EntityId == t) is { } res
            && HarvestTargets.IsTarget(Kind, res) && res.Tier == tier && Allowed(res) ? res : null;
    }

    private IWorldView? _world;

    // v0.5.12 (relecture) : le M vise un tronc à l'écran ; un arbre planté ou fertile (ressource pas sauvage) à 3 cases ou moins
    // pourrait le recevoir à sa place. Un tel voisinage rend l'arbre interdit.
    public const double PlantedGuardCases = 3;

    private readonly PlantedGuard _guard = new();

    private bool Allowed(NearbyResource r) =>
        _options.TreeAllowed?.Invoke(r) != false
        && _guard.Near(_world?.Snapshot?.Resources ?? [], r) is null;

    // Ce que le choix de l'arbre garde et écarte. Essai v0.5.22 : les règles chères passaient sur toutes les ressources lues (des
    // milliers), 11 s par choix ; elles ne passent plus que sur les arbres du palier à portée du chariot. Même résultat.
    private TreeSift Sift(PlayerSnapshot snap, ServerPosition cart, IReadOnlySet<ulong> skip) =>
        TreeSift.Of(snap.Resources, tier, cart, skip, Kind, _options.TreeAllowed, _options.TreeWanted, _guard);

    // Même règle pour le premier coup de la fenêtre, quand il prend un voisin à la place de l'arbre voulu.
    public static bool NearPlanted(IEnumerable<NearbyResource> resources, NearbyResource r, HarvestKind kind) =>
        resources.Any(o => PlantedGuard.Blocks(o, r));

    // v0.5.12 (Julien 21/12 : « surtout pas couper mes arbres plantés ») : le serveur montre une récolte en cours sur une ressource
    // que la tâche n'a pas le droit de couper (M tombé sur un voisin planté, fertile, hors palier…). Null = rien de tel.
    // Cible absente des ressources relues : était-ce un arbre sauvage connu (tombé depuis), ou une donnée vide ? Tout le reste
    // (arbre posé par un joueur, chose jamais lue) reste inconnu : arrêt définitif.
    public static bool IsFelledWildOrEmpty(ulong target, NearbyResource aimed, IEnumerable<NearbyResource> seenBefore,
        HarvestKind kind = HarvestKind.Bois) =>
        target == 0 || seenBefore.Append(aimed).Any(r => r.EntityId == target && (WildTrees.IsKnownWild(r) || kind != HarvestKind.Bois && HarvestTargets.IsTarget(kind, r)));

    public static NearbyResource? ForbiddenCut(PlayerSnapshot? s, Func<NearbyResource, bool> allowed, int tier,
        HarvestKind kind = HarvestKind.Bois)
    {
        if (s?.Action is not { Type: "Extract", Target: { } t })
        {
            return null;
        }
        var res = s.Resources.FirstOrDefault(r => r.EntityId == t);
        return res is null ? null : HarvestTargets.IsTarget(kind, res) && res.Tier == tier && allowed(res) ? null : res;
    }
}
