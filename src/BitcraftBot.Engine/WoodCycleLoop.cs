using System.Text.Json;
using System.Text.Json.Serialization;
using BitcraftBot.Core.Logging;
using BitcraftBot.Server.World;

namespace BitcraftBot.Engine;

// v0.5.11 : le cycle complet, sans fin dans la limite de 8 h par jour.
// Sortir le chariot et la chèvre, couper (HarvestWoodLoop) jusqu'au chariot ou au sac plein, aller à Riverwood, déposer,
// revenir couper (même zone si elle a encore des arbres, sinon la suivante : ZoneCircuit), recommencer. Plus d'arbre ici :
// zone suivante. Attaqué : fuite et reprise ailleurs (DangerRecovery). Chaque geste est un savoir-faire d'un module (ISkills) ;
// ce fichier ne fait que les enchaîner, prouver chaque étape et s'arrêter proprement avec une raison.
// zoneSettings : réglages des zones (par défaut : autour du stash de Riverwood) ; les tests passent une carte sans base.
public sealed partial class WoodCycleLoop(int tier, HarvestOptions? options = null, ZoneSettings? zoneSettings = null) : BotTask
{
    public const string Cycles = "allers-retours";
    public const string Deposits = "dépôts";
    public const string ZoneMoves = "changements de zone";
    // Début du nom de l'étape d'attente (le bilan du matin ne la compte pas comme du travail).
    public const string RegrowthStep = "Attendre la repousse";
    public const string PauseStep = "Pause avant un nouvel essai";
    // Plus d'arbre debout nulle part : attente (pas du travail pour le bilan du matin).
    public const string TreesWaitStep = "Attendre des arbres";
    // 24/12 : tous les arbres connus sont en pente ou près de l'eau (le panneau dit pourquoi le bot attend). Même début que TreesWaitStep.
    public const string FlatTreesWaitStep = TreesWaitStep + " plats";
    public const string ReliefStep = "Attendre la lecture du relief";

    // Délais maximaux des gestes (anti-blocage E-002) : au-delà, le geste est annulé et l'étape ratée.
    public static readonly TimeSpan VehiclesMax = TimeSpan.FromMinutes(2);
    // Relecture du 22/12 : chariot loin (après une fuite) : aller le chercher et revenir, base et temps par case d'un aller.
    public static readonly TimeSpan FetchBase = TimeSpan.FromMinutes(2);
    public static readonly TimeSpan FetchPerCase = TimeSpan.FromSeconds(4);
    // Au-delà, un trajet ne prend pas le chariot (LongTripSettings.CartReach) : il faut le ramener avant.
    public const double CartReach = 8;
    public static readonly TimeSpan TravelMax = TimeSpan.FromMinutes(30);
    // v0.5.13 : délai d'un trajet selon sa distance : TravelBase + TravelPerCase par case, TravelMax au plus.
    // 27/12 (essai de Julien) : 170 s pour un arbre à 37 cases à vol d'oiseau, mais à 141 pas (falaise) : le trajet était coupé en route.
    // LongTrip tient déjà le temps selon la vraie longueur du chemin et voit une marche figée : ici, seulement un garde-fou large.
    public static readonly TimeSpan TravelBase = TimeSpan.FromMinutes(10);
    public static readonly TimeSpan TravelPerCase = TimeSpan.FromSeconds(6);
    // v0.5.13 : clic au sol qui arrête une coupe encore en cours au moment du départ, puis preuve sur le serveur.
    public static readonly TimeSpan StopCutClickMax = TimeSpan.FromSeconds(15);
    public static readonly TimeSpan StopCutProof = TimeSpan.FromSeconds(10);
    private static readonly TimeSpan StopCutMissed = TimeSpan.FromSeconds(3);
    public static readonly TimeSpan DepositMax = TimeSpan.FromMinutes(10);
    // Attente de repousse : relue toutes les minutes (gardes, F7, F8, limite de 8 h par jour).
    public static readonly TimeSpan WaitPoll = TimeSpan.FromMinutes(1);
    // Un geste raté mais réessayable est refait une fois ; deux échecs de suite arrêtent le cycle.
    public const int Attempts = 2;
    // Garde-fou : tant de zones sans arbre de suite, sans un seul arbre coupé = arrêt (pas d'errance sans fin).
    public const int MaxEmptyZonesInARow = 6;
    // Au-delà de cette distance du point de coupe (relance du gardien en route ou à Riverwood), le bot y retourne d'abord.
    public const double FarFromForest = 20;
    // Zones injoignables de suite avant l'arrêt.
    public const int MaxUnreachableInARow = 3;
    // Tests corsés « trajets » : un ennui SUR PLACE notait la ZONE injoignable, et la nuit finissait en quelques secondes après trois
    // zones. Graine extrême 75005 : chariot pas pris au départ (relief relu en retard, chèvre devant, clic au sol perdu). Graine
    // extrême 75102 : bloqué 5 fois de suite tout près du départ (chemin coupé par un obstacle passager). Ni l'un ni l'autre ne dit
    // rien de la zone : pause, puis même zone, tant de fois au plus de suite (≈ 10 min en tout).
    public static readonly TimeSpan[] LocalTroublePauses = [TimeSpan.FromSeconds(30), TimeSpan.FromSeconds(90), TimeSpan.FromMinutes(3), TimeSpan.FromMinutes(5)];
    // Simulateur 22/12 (relief) : zones « sans chemin » (calculé avant de partir, le personnage n'a pas bougé) : un plateau fermé
    // par des falaises ou de l'eau profonde. Notées comme les autres, elles ne finissent la nuit qu'à partir de ce nombre de
    // suite : d'autres zones peuvent être joignables, et chaque zone notée n'est plus choisie (fin garantie).
    // Relecture : le chemin est aussi recalculé en route. « Sans chemin » après avoir marché compte comme un trajet bloqué (limite
    // de 3), sinon le bot pourrait marcher pour rien vers 20 zones.
    public const int MaxNoPathInARow = 20;
    // Personnage resté sur place, à ce nombre de cases près.
    public const double SamePlace = 1;
    // Trajet vers Riverwood raté (marche figée) : pause, puis nouvel essai, 3 fois au plus.
    // 23/12 : 3 → 6 : chariot plein et passage bloqué un moment (joueur, ennemi, serveur lent), la nuit ne finit plus après 6 min de
    // pauses. 3 min deux fois, puis 10 min : 36 min de pauses en tout. Si aucun essai ne peut même partir, le jeu peut déconnecter
    // (30 min sans action) : la relance s'en occupe.
    public const int TravelRounds = 6;
    // Tests corsés « coupe » (24/12, dur 74003, 74005, 74006) : une repousse en retard fait attendre plus de 30 min sans bouger, et le jeu
    // déconnecte le personnage (inactivité). Pendant une longue attente : un pas (clic au sol à 3 cases, puis retour) toutes les 20 min.
    public static readonly TimeSpan KeepAliveEvery = TimeSpan.FromMinutes(20);
    private DateTimeOffset? _stillSince;
    public static readonly TimeSpan TravelPause = TimeSpan.FromMinutes(3);
    // Graine essai 4116 : dépôt raté parce que le chariot est resté trop loin du stash (passage bloqué) : la nuit ne finit plus là.
    // Pause (3 min deux fois, puis 10 min), puis le chariot est rapproché de nouveau ; CartFarRounds dépôts au plus (56 min de pauses en tout).
    public const int CartFarRounds = 8;
    public static readonly TimeSpan CartFarLongPause = TimeSpan.FromMinutes(10);
    // Simulateur sévère du 23/12 : stash qui ne s'ouvre pas, pile qui ne part pas : deux ratés de suite finissaient la nuit. Pause courte,
    // puis nouveau dépôt, DepositRounds fois au plus (6 essais en tout). Stash plein ou échec sans espoir : fin tout de suite.
    public const int DepositRounds = 3;
    public static readonly TimeSpan DepositPause = TimeSpan.FromMinutes(1);
    // Simulateur 22/12 : chariot pas ramené (marche figée, passage bloqué) : même principe, pause plus courte, 3 fois au plus.
    public const int VehiclesRounds = 3;
    // Simulateur 22/12 : plus aucun arbre connu (forêt vidée par d'autres, coins dangereux) : la nuit ne finit plus là. Nouveau choix de
    // zone toutes les NothingPoll ; fin seulement après NothingMax sans aucun arbre, et plus aucun coin dangereux à attendre.
    public static readonly TimeSpan NothingPoll = TimeSpan.FromMinutes(10);
    public static readonly TimeSpan NothingMax = TimeSpan.FromHours(2);
    public static readonly TimeSpan VehiclesPause = TimeSpan.FromMinutes(1);

    // Cycle (21/12) : départ au dépôt dès que le sac n'a plus que BagLowSlots cases d'objets libres (serveur), avant tout débordement.
    public const int BagLowSlots = 2;
    // 24/12 (essai court, HarvestOptions.OneTour) : un seul tour pour prouver le cycle en jeu : départ au dépôt après ce nombre
    // d'arbres abattus (ou chariot plein avant), dépôt, retour à la coupe, puis fin normale. La nuit normale ne change pas.
    public const int OneTourTrees = 3;
    // Un arbre T4 se coupe en ~50 min : le tour part aussi au dépôt après ce temps de coupe (compté du premier choix d'arbre),
    // même au milieu d'un arbre (comme « sac presque plein »).
    public static readonly TimeSpan OneTourCut = TimeSpan.FromMinutes(10);
    private DateTimeOffset? _tourCutUntil;
    public const string OneTourName = "Essai court (un tour)";
    public const string OneTourDone = "essai court fini : un tour complet (coupe, dépôt à Riverwood, retour à la coupe)";

    // Sac qui déborde = moment de déposer : l'arrêt « sac plein » de la récolte reste allumé (filet si la lecture des cases rate).
    private readonly HarvestOptions _options = options ?? new HarvestOptions();
    // v0.5.12 (Julien 21/12) : anneaux autour du stash de Riverwood, le plus proche d'abord, terrain plat seulement.
    private readonly ZoneCircuit _zones = new(zoneSettings ?? ZoneSettings.AroundRiverwood) { Kind = options?.Kind ?? HarvestKind.Bois };
    // Où est le dépôt (distance du trajet vers Riverwood) : la base des zones, sinon le stash de Riverwood.
    private readonly ServerPosition _depot = (zoneSettings ?? ZoneSettings.AroundRiverwood).Home ?? ZoneSettings.RiverwoodStash;
    private TaskContext? _ctx;

    // E-011 : bois ou pierre ; le point de reprise porte le genre, pour ne jamais mélanger les deux.
    private HarvestKind Kind => _options.Kind;

    // Récolte d'un tour : sac presque plein = départ au dépôt ; seuls les arbres permis par les zones (plat, hors danger,
    // dans le rayon de la base) et par le filtre de l'appelant (arbres sauvages seulement) sont choisis ou acceptés.
    // Plan B éteint : le cycle a sa propre attente, et le plan B viderait les échecs et les arbres écartés à chaque récolte
    // (jamais d'arrêt, arbre interdit oublié).
    private HarvestOptions Harvest => _options with { PlanB = false, StopOnBagFull = true, BagLowSlots = BagLowSlots, TreeAllowed = TreeAllowed, TreeWanted = r => _zones.IsFlat(r.Position), Misses = _misses, StopAt = _stopAt,
        TargetTrees = _options.OneTour ? OneTourTrees : _options.TargetTrees, DepositBy = _options.OneTour ? TourCutUntil() : null };

    // Relecture croisée PR 109-115 (25/12) : la PR 114 a porté les pauses après des ratés à 6 (65 min) pour les nuits seules. L'essai
    // court se fait devant Julien : il garde les 2 pauses de 5 min d'avant, puis s'arrête avec la raison (pas 1 h 15 d'attente).
    private int MaxMissPauses => _options.OneTour ? MissMemory.OneTourPauses : MissMemory.MaxPauses;

    private DateTimeOffset? TourCutUntil() => _tourCutUntil ??= (_ctx?.Now ?? DateTimeOffset.UtcNow) + OneTourCut;

    // Arbres ratés, gardés d'une récolte et d'une zone à l'autre.
    private readonly MissMemory _misses = new();

    private bool TreeAllowed(NearbyResource r)
    {
        if (_options.TreeAllowed?.Invoke(r) == false)
        {
            return false;
        }
        var now = _ctx?.Now.UtcDateTime ?? DateTime.UtcNow;
        // 24/12 : cases de coupe choisies par Julien : rien en dehors (compté « zone interdite » dans le journal de la récolte).
        return !_zones.IsDangerous(r.Position, now) && _zones.InCutArea(r.Position);
    }

    // Arbre permis ET sur un terrain plutôt plat (Julien 21/12) : ce que le bot va chercher.
    // 23/12 : et pas à côté d'un arbre planté : la récolte le refuse (HarvestWoodLoop.Allowed), le bot irait dans la zone pour rien.
    // Le palier d'abord : les autres règles sont chères, et les ressources lues se comptent en milliers.
    private bool TreeWanted(NearbyResource r) => r.Tier == tier && HarvestTargets.IsTarget(Kind, r) && TreeAllowed(r) && _zones.IsFlat(r.Position)
        && _liveGuard.Near(_ctx?.World.Snapshot?.Resources ?? [], r) is null && _memoryGuard.Near(_ctx?.World.Remembered ?? [], r) is null;

    private readonly PlantedGuard _liveGuard = new();
    private readonly PlantedGuard _memoryGuard = new();

    // Aucun arbre connu ne convient (pente, zones vides) : aller lire plus loin au lieu d'attendre. Une repousse attendue dans
    // moins de ScoutWorth est attendue sur place. Ratés en route (après avoir marché) ou de suite sans chemin : limites, puis
    // attente comme avant ; jamais une fin de nuit à cause d'une exploration.
    public static readonly TimeSpan ScoutWorth = TimeSpan.FromMinutes(10);
    public const int MaxScoutFailures = 3;
    public static readonly TimeSpan ScoutRead = TimeSpan.FromSeconds(10);
    public const string Scouts = "endroits explorés";
    // Relecture du 22/12 : attaqué deux fois en explorant (ScoutAgainAfter), on n'explore plus : dix fuites en une heure finiraient la nuit.
    public const int MaxScoutAttacks = 2;
    private readonly List<DateTime> _scoutAttacks = [];
    // Parti explorer : vrai du départ jusqu'au retour à la base ou à l'arrivée dans une zone à couper. Une attaque pendant ce temps
    // compte (à l'arrivée et pendant l'attente aussi), et le bot revient vers la base avant d'attendre, même après une fuite.
    private bool _scouting;
    // Retours vers la base essayés depuis la dernière exploration, MaxHomeTries au plus (une route attaquée ne se refait pas sans fin).
    private int _homeTries;
    private const int MaxHomeTries = 2;

    // Va voir l'endroit « at ». Arrived : arrivé et arbres lus, sinon raté (noté vu, pour ne pas y retourner). Moved : a marché.
    // CartLost : chariot pas ramené, on n'explore plus (attente comme avant).
    private async Task<(bool Arrived, bool Moved, bool CartLost)> ScoutAsync(TaskContext ctx, ServerPosition at,
        string label = "endroit à explorer", string step = "Aller voir plus loin")
    {
        await StopCutBeforeDepartureAsync(ctx, Kind).ConfigureAwait(false);
        if (CartAway(ctx) > CartReach && await VehiclesAsync(ctx, "Ramener le chariot avant d'aller voir plus loin",
            "chariot près du personnage").ConfigureAwait(false) is { } cartEnd)
        {
            ctx.Log(LogLevel.Alerte, $"Cycle : pas d'exploration ({cartEnd.Reason}).");
            return (false, false, true);
        }
        var from = ctx.World.Snapshot?.Position;
        // Retour vers la base : coins contournés si possible seulement (Avoid null), comme pour le dépôt. Un coin qui contient le stash
        // fermait le but : retour impossible, et 30 min d'attente loin de tout (graine réaliste 3033).
        var goal = new TravelTarget(label, at) { Avoid = at == _depot ? null : _zones.ActiveDangers(ctx.Now.UtcDateTime) };
        _scouting = true;
        var end = await StepAsync(ctx, step, t => ctx.Skills.TravelToAsync(goal, t), TravelLimit(ctx, at), $"arrivé ({at.ScreenText})").ConfigureAwait(false);
        _zones.NoteSeen(at, ctx.Now.UtcDateTime);
        var moved = !(from is { } f && ctx.World.Snapshot?.Position is { } now && now.ScreenDistanceTo(f) <= SamePlace);
        if (end is not null)
        {
            ctx.Log(LogLevel.Alerte, $"Cycle : {label} pas atteint ({end.Reason}).");
            SaveState(ctx);
            return (false, moved, false);
        }
        // Une relance repart d'ici, pas de l'ancienne zone.
        Forest = at;
        if (at == _depot)
        {
            (_scouting, _homeTries) = (false, 0);
        }
        else
        {
            ctx.Count(Scouts);
        }
        SaveState(ctx);
        // Le temps que les arbres et le relief d'ici arrivent du serveur.
        var arrived = ctx.Now;
        await ctx.WaitForAsync(() => ctx.Now - arrived >= ScoutRead && ReliefRead(ctx) ? WaitSignal.Done : WaitSignal.Pending, 3 * ScoutRead).ConfigureAwait(false);
        return (true, moved, false);
    }

    // Relief autour du personnage (rayon de la base) pour le test « terrain plat » des zones.
    private void RefreshTerrain(TaskContext ctx)
    {
        if (ctx.World.Snapshot?.Position is { } p)
        {
            _zones.Terrain = ctx.World.TerrainAround(p.ScreenEast, p.ScreenNorth, 160) ?? _zones.Terrain;
            _zones.NoteSeen(p, ctx.Now.UtcDateTime);
            LogTerrain(ctx, p);
        }
    }

    // Simulateur 22/12 (relief lu en retard au départ) : sans relief lu, la règle du terrain plat laisse passer tous les arbres, et le
    // bot coupait au lancement un arbre en pente. Bois : tant que le relief sous le personnage n'est pas lu, attendre (ReliefWait au
    // plus) avant de choisir un arbre. Toujours pas lu ensuite : comme avant (aucun arbre écarté pour la pente), avec une alerte.
    public static readonly TimeSpan ReliefWait = TimeSpan.FromMinutes(3);

    // Pas de lecteur de relief du tout (TerrainAround null) : rien à attendre, comme avant.
    private bool ReliefRead(TaskContext ctx) =>
        ctx.World.Snapshot?.Position is not { } p
        || ctx.World.TerrainAround(p.ScreenEast, p.ScreenNorth, 160) is not { } cell
        || PathCheck.CellOf(p.ScreenEast, p.ScreenNorth) is var c && cell(c.E, c.N) is not null;

    private async Task WaitReliefAsync(TaskContext ctx)
    {
        if (ReliefRead(ctx))
        {
            return;
        }
        ctx.Log(LogLevel.Info, $"Terrain plat : relief pas encore lu autour du personnage : attente ({ReliefWait.TotalMinutes:0} min au plus) avant de choisir un arbre.");
        // Le panneau dit ce qui est attendu (sinon il gardait l'étape d'avant, « Sortir le chariot »).
        ctx.BeginStep($"{ReliefStep} ({ReliefWait.TotalMinutes:0} min au plus)");
        if (await ctx.WaitForAsync(() => ReliefRead(ctx) ? WaitSignal.Done : WaitSignal.Pending, ReliefWait).ConfigureAwait(false))
        {
            ctx.EndStep("relief lu");
            return;
        }
        ctx.FailStep("relief toujours pas lu");
        ctx.Log(LogLevel.Alerte, "Terrain plat : relief toujours pas lu : arbres choisis sans la règle de la pente.");
    }

    private readonly Dictionary<ZoneKey, string> _terrainLogged = [];
    private string? _terrainSummary;
    private TerrainReport? _terrain;

    // Ce que la règle du terrain écarte, avec les valeurs mesurées. Une ligne seulement quand elle change ; jamais une décision ici.
    private void LogTerrain(TaskContext ctx, ServerPosition me)
    {
        var trees = (ctx.World.Snapshot?.Resources ?? []).Concat(ctx.World.Remembered).Where(r => r.Tier == tier && r.Health is not <= 0
            && HarvestTargets.IsTarget(Kind, r) && TreeAllowed(r) && _zones.InReach(r.Position, me));
        var report = _terrain = TerrainReport.Of(_zones, trees, me);
        if (report.Total == 0 || report.Summary == _terrainSummary)
        {
            return;
        }
        _terrainSummary = report.Summary;
        ctx.Log(report.AllRefused ? LogLevel.Alerte : LogLevel.Info, $"Terrain plat : {report.Summary}.");
        var news = report.Zones.Where(z => _terrainLogged.GetValueOrDefault(z.Zone) != z.Text).ToList();
        foreach (var (zone, text) in news.Take(TerrainReport.MaxZoneLines))
        {
            _terrainLogged[zone] = text;
            ctx.Log(LogLevel.Info, $"Terrain plat : {text}.");
        }
        if (news.Count > TerrainReport.MaxZoneLines)
        {
            ctx.Log(LogLevel.Info, $"Terrain plat : et {news.Count - TerrainReport.MaxZoneLines} autre(s) zone(s) plus loin.");
        }
    }

    // Tous les arbres connus écartés par le terrain : la raison le dit (attente, puis fin de la nuit), au lieu de « aucun arbre connu ».
    private ZoneDecision ExplainTerrain(ZoneDecision d) =>
        d.Kind is ZoneDecisionKind.Nothing or ZoneDecisionKind.Wait && _terrain is { AllRefused: true } t
            ? d with { Reason = $"{d.Reason} ; {t.Total} arbre(s) connu(s), tous écartés par la règle du terrain plat"
                + (t.SmallestRefusedRise is { } rise ? $" (plus petit écart {rise}, limite {_zones.Settings.FlatMaxRise})" : " (eau profonde)") }
            : d;

    // Point de coupe : position au premier départ, puis zone choisie après chaque dépôt ou zone vide.
    public ServerPosition? Forest { get; private set; }

    public ZoneCircuit Zones => _zones;

    public override string Name => Picks is { Count: > 0 } ? $"Arbres choisis ({Picks.Count}) : bois T{tier}, dépôt à Riverwood" : (_options.OneTour ? OneTourName + " : " : "") + $"Cycle complet : {HarvestTargets.Word(Kind)} T{tier}, dépôt à Riverwood";

    public override async Task<TaskEnd> RunAsync(TaskContext ctx)
    {
        _ctx = ctx;
        // v0.5.13 (D4) : relance du gardien : seulement depuis un état du cycle sauvé, récent et pas retenu par un arrêt définitif
        // (F8, objet perdu, arbre interdit, 8 h…). Sinon aucun geste (pas même sortir le chariot) : le bot attend Julien.
        if (_options.RequireCheckpoint && WhyNoGuardianResume(ctx.LoadCheckpoint(), ctx.Now, Kind) is { } refused)
        {
            ctx.Log(LogLevel.Alerte, $"Cycle : relance du gardien refusée : {refused}.");
            return TaskEnd.Failed($"relance du gardien : {refused} ; le bot attend Julien") with { Cause = StopCause.RelanceRefusee };
        }
        _stopAt = _options.StopAt;
        if (Picks is { Count: > 0 } picks)
        {
            return await RunPicksAsync(ctx, picks).ConfigureAwait(false);
        }
        RestoreState(ctx);
        RestoreRun(ctx);
        ctx.Skills.AvoidWhenPossible(() => _zones.ActiveDangers(ctx.Now.UtcDateTime));
        if (Kind == HarvestKind.Cueillette)
        {
            // F3 de Julien : tout ce qui est dans son sac est à lui. Sauvé tout de suite : une relance ne doit pas lire un vieux relevé.
            _rawFood = (_options.Relaunched ? _rawFood : null) ?? _options.RawFood;
            SaveState(ctx);
            ctx.Log(LogLevel.Info, _rawFood is null ? "Cueillette : sac pas lu au départ : aucune baie ni champignon cru du sac ne sera déposé."
                : $"Cueillette : baies et champignons crus déjà dans le sac, à garder : {_rawFood.Values.Sum()}.");
        }
        var emptyInARow = 0;
        var cartFarInARow = 0;
        while (true)
        {
            try
            {
                await ctx.CheckGuardsAsync().ConfigureAwait(false);

                // Dépôt interrompu (panne, danger, relance, F3) : chariot chargé encore garé au stash. Le vider d'abord : le reprendre peut être
                // impossible (chèvre chargée plus près que lui).
                if (AtDepot(ctx) && ctx.World.Cart is { CargoUsed: > 0 })
                {
                    ctx.Log(LogLevel.Info, "Cycle : chariot chargé garé au stash : dépôt d'abord.");
                    if (await DepositRoundAsync(ctx).ConfigureAwait(false) is { } unfinished)
                    {
                        return unfinished;
                    }
                }

                // Relance loin du point de coupe : chariot plein = déposer d'abord ; sinon retourner couper.
                if (Forest is { } f && ctx.World.Snapshot?.Position is { } p && p.ScreenDistanceTo(f) > FarFromForest)
                {
                    ctx.Log(LogLevel.Info, $"Cycle : à {p.ScreenDistanceTo(f):0} cases du point de coupe {f.ScreenText} : "
                        + (NeedsDeposit(ctx) ? "chariot ou sac plein, dépôt d'abord." : "retour à la coupe d'abord."));
                    if (NeedsDeposit(ctx) && await DepositRoundAsync(ctx).ConfigureAwait(false) is { } early)
                    {
                        return early;
                    }
                    if (await GoCutAsync(ctx).ConfigureAwait(false) is { } back)
                    {
                        return back;
                    }
                }

                // Avant les véhicules : sans relief lu, la fenêtre refuse chaque petit pas, et reprendre le chariot en demande.
                await WaitReliefAsync(ctx).ConfigureAwait(false);
                if (await VehiclesAsync(ctx, "Sortir le chariot et la chèvre",
                    "véhicules prêts") is { } vehiclesEnd)
                {
                    return vehiclesEnd;
                }
                Forest ??= ctx.World.Snapshot?.Position;
                if (Forest is null)
                {
                    return TaskEnd.Failed("position du personnage inconnue : point de coupe pas noté");
                }
                SaveState(ctx);

                RefreshTerrain(ctx);
                var harvest = new HarvestWoodLoop(tier, Harvest);
                var end = await harvest.RunAsync(ctx).ConfigureAwait(false);
                // Essai court : les arbres du tour sont abattus (objectif de la récolte) : départ au dépôt comme chariot plein.
                var tourDone = _options.OneTour && end.Kind == StopKind.Fin && !harvest.EndedNoTree
                    && ctx.Counters.GetValueOrDefault(HarvestWoodLoop.TreesCut) >= OneTourTrees;
                if (_options.OneTour && !harvest.EndedFull && !tourDone && harvest.LastCut is not null && ctx.Now >= TourCutUntil())
                {
                    // Plus d'arbre dans le coin après le temps du tour : départ au dépôt quand même (sinon il irait plus loin).
                    tourDone = true;
                }
                // 25/12 (toutes dur 74016) : troncs au sol parce que le chariot, pas plein, n'atteint plus l'arbre : le ramener ici et
                // reprendre la coupe (le point de reprise garde l'arbre entamé), au lieu de partir déposer un chariot à moitié vide.
                // Deux fois de suite au plus, puis départ au dépôt comme avant (le dépôt ramène aussi le chariot).
                if (harvest.EndedCartFar && !tourDone && cartFarInARow < MaxCartFarInARow)
                {
                    cartFarInARow++;
                    // Relecture : sans cela, un point de coupe resté à plus de FarFromForest ferait repartir loin de l'arbre entamé.
                    Forest = harvest.LastCut ?? ctx.World.Snapshot?.Position ?? Forest;
                    ctx.Log(LogLevel.Alerte, $"Cycle : {end.Reason} : je ramène le chariot près de l'arbre et la coupe reprend ({cartFarInARow} sur {MaxCartFarInARow}).");
                    await StopCutBeforeDepartureAsync(ctx, Kind).ConfigureAwait(false);
                    if (await VehiclesAsync(ctx, "Ramener le chariot près de l'arbre", "chariot près du personnage") is { } farEnd)
                    {
                        return farEnd;
                    }
                    // Le point de reprise a noté le chariot là où il était parti : sans mise à jour, la récolte suivante l'écarterait
                    // (« chariot déplacé ») et oublierait l'arbre entamé.
                    if (ctx.LoadCheckpoint() is { } kept && ctx.World.Cart is { Position: var cartNow } && kept.CartEntityId == ctx.World.Cart.EntityId)
                    {
                        ctx.SaveCheckpoint(kept with { CartX = cartNow.X, CartZ = cartNow.Z, SavedAt = ctx.Now });
                    }
                    continue;
                }
                cartFarInARow = 0;
                if (harvest.EndedFull || harvest.EndedCartFar || tourDone)
                {
                    emptyInARow = 0;
                    ctx.Log(LogLevel.Info, $"Cycle : {end.Reason} : départ pour Riverwood.");
                    Forest = harvest.LastCut ?? Forest;
                    // Le point de reprise de cette récolte est fini : sinon la récolte suivante le reprendrait et recompterait
                    // ses arbres et sa liste noire. L'état du cycle (point de coupe, zones) reste sauvé.
                    ctx.ClearCheckpoint();
                    SaveState(ctx);
                    if (await DepositRoundAsync(ctx).ConfigureAwait(false) is { } depositEnd)
                    {
                        return depositEnd;
                    }
                }
                else if (harvest.EndedNoTree)
                {
                    emptyInARow = harvest.LastCut is null ? emptyInARow + 1 : 0;
                    var where = harvest.LastCut ?? Forest.Value;
                    // Arbre raté pendant cette récolte : c'est lui qui est écarté (MissMemory, 20 min), pas toute la zone (2 h).
                    var missed = harvest.Missed;
                    if (harvest.LastCut is null && !missed)
                    {
                        // Arrivé dans la zone choisie sans y trouver d'arbre permis : sinon il y retournerait sans fin.
                        _zones.NoteUnreachable(where, ctx.Now.UtcDateTime);
                    }
                    // Relecture du 22/12 : « plus d'arbre » veut dire à portée du chariot (5 cases), pas dans tout le carré (16) :
                    // s'il en reste, le carré n'est pas noté vide et le chariot s'en rapproche (GoCutAsync).
                    var left = harvest.LastCut is null && !missed ? 0 : TreesLeft(ctx, where, harvest.Skipped);
                    if (left == 0 && !missed)
                    {
                        _zones.NoteEmpty(where, ctx.Now.UtcDateTime, ctx.World.Regrowing, tier);
                    }
                    if (emptyInARow >= MaxEmptyZonesInARow)
                    {
                        // Pas d'arrêt de la nuit : les zones choisissent la suite (attente de la repousse au besoin).
                        ctx.Log(LogLevel.Alerte, $"Cycle : {emptyInARow} zones de suite sans arbre à couper : la suite attend la repousse si besoin.");
                        emptyInARow = 0;
                    }
                    ctx.Log(LogLevel.Info, left == 0 && missed
                        ? $"Cycle : autour de {where.ScreenText}, il ne reste que des arbres ratés, écartés pour un temps : suite ailleurs."
                        : left == 0
                        ? $"Cycle : plus {HarvestTargets.Of(Kind)} autour de {where.ScreenText} : zone notée vide, zone suivante."
                        : $"Cycle : plus {HarvestTargets.Of(Kind)} à portée du chariot, encore {left} dans la zone : le chariot s'en rapproche.");
                    ctx.ClearCheckpoint();
                    SaveState(ctx);
                }
                else if (harvest.EndedMisses && _misses.Pauses < MaxMissPauses)
                {
                    var missPause = MissMemory.PauseFor(_misses.Pauses);
                    _misses.Pauses++;
                    // Relecture PR 88 : les coups sur des arbres pas permis restent comptés après la pause (limite de 3 sur la nuit).
                    _misses.InARow.RemoveAll(f => !f.Contains(HarvestWoodLoop.ForbiddenHit, StringComparison.Ordinal));
                    ctx.Log(LogLevel.Alerte, $"Cycle : {end.Reason} : pause de {missPause.TotalMinutes:0} min ({_misses.Pauses} sur {MaxMissPauses}), puis nouvel essai.");
                    ctx.ClearCheckpoint();
                    SaveState(ctx);
                    await PauseAsync(ctx, $"{PauseStep} de coupe ({missPause.TotalMinutes:0} min)", missPause).ConfigureAwait(false);
                }
                else
                {
                    // Objectif, heure de fin, échec ou arrêt : le cycle s'arrête avec la raison de la récolte.
                    return end;
                }

                if (await GoCutAsync(ctx).ConfigureAwait(false) is { } zoneEnd)
                {
                    return zoneEnd;
                }
                // Essai court : dépôt fait et retour à la coupe : fin, avant le premier arbre du deuxième tour.
                if (_options.OneTour && ctx.Counters.GetValueOrDefault(Deposits) > 0)
                {
                    ctx.Log(LogLevel.Info, $"Cycle : {OneTourDone}.");
                    return TaskEnd.Finished(OneTourDone);
                }
            }
            catch (TaskStoppedException ex) when (DangerRecovery.Handles(ex.End))
            {
                if (_scouting)
                {
                    _scoutAttacks.Add(ctx.Now.UtcDateTime);
                }
                var stop = await DangerRecovery.RecoverAsync(ctx, ex.End, Forest).ConfigureAwait(false);
                var corner = DangerRecovery.TryChangeCorner(stop, ctx.Now);
                if (DangerRecovery.LastOutcome is { ResumeAwayFrom: { } at } outcome)
                {
                    // Coin quitté pour trop de fuites : évité aussi longtemps qu'après une mort.
                    _zones.NoteDanger(at, ctx.Now.UtcDateTime, death: outcome.Died || corner);
                }
                if (corner)
                {
                    ctx.Log(LogLevel.Alerte, $"Cycle : {stop!.Reason} : changement de coin au lieu d'arrêter la nuit.");
                    stop = null;
                    // La vie d'avant la fuite passerait pour une nouvelle attaque dans le nouveau coin.
                    ctx.ResetGuards();
                }
                if (stop is not null)
                {
                    return stop;
                }
                Forest = DangerRecovery.MoveAway(Forest, ctx.World.Snapshot, ctx.Now);
                SaveState(ctx);
            }
        }
    }

    // v0.5.13 (D4) : raison de refuser une relance du gardien, ou null.
    public static string? WhyNoGuardianResume(TaskCheckpoint? cp, DateTimeOffset now, HarvestKind kind = HarvestKind.Bois)
    {
        if (cp is null)
        {
            return "pas de point de reprise";
        }
        if (cp.HeldBy is { } held)
        {
            return $"point de reprise retenu par un arrêt définitif ({held})";
        }
        if (cp.Cycle is null)
        {
            return "point de reprise sans état du cycle";
        }
        if (IsOneTour(cp.Cycle))
        {
            return "essai court d'un tour : jamais repris par le gardien";
        }
        if (Saved(cp.Cycle)?.Picks == true)
        {
            return "arbres choisis à la main : jamais repris par le gardien";
        }
        if (cp.Task != TaskCheckpoint.TaskOf(kind))
        {
            return $"point de reprise d'une autre récolte ({cp.Task})";
        }
        var age = now - cp.SavedAt;
        return age < TimeSpan.Zero || age > CheckpointRule.MaxAge
            ? $"point de reprise trop vieux ({age.TotalMinutes:0} min, {CheckpointRule.MaxAge.TotalHours:0} h au plus)" : null;
    }

    // v0.5.13 : délai d'un trajet de « cases » cases (inconnu : TravelMax).
    public static TimeSpan TravelLimit(double? cases)
    {
        if (cases is not { } d || double.IsNaN(d) || d < 0)
        {
            return TravelMax;
        }
        var limit = TravelBase + TimeSpan.FromSeconds(TravelPerCase.TotalSeconds * Math.Min(d, 1e6));
        return limit > TravelMax ? TravelMax : limit;
    }

    // Arbres du palier, vivants, permis et pas écartés, lus en direct dans le même carré que « where ».
    private int TreesLeft(TaskContext ctx, ServerPosition where, IReadOnlySet<ulong> skipped) =>
        ctx.World.Snapshot?.Resources.Count(r => _zones.KeyOf(r.Position) == _zones.KeyOf(where) && r.Tier == tier && r.Health is not <= 0
            && !skipped.Contains(r.EntityId) && HarvestTargets.IsTarget(Kind, r) && TreeWanted(r)) ?? 0;

    // Délai pour sortir ou ramener les véhicules, selon la distance du chariot (aller et retour).
    public static TimeSpan VehiclesLimit(double? cartCases)
    {
        // Simulateur 22/12 : même tout près, le délai laisse finir deux trajets (LongTrip : figé 60 s puis case voisine).
        if (cartCases is not { } d || double.IsNaN(d))
        {
            return VehiclesMax;
        }
        var limit = VehiclesMax + 2 * (FetchBase + TimeSpan.FromSeconds(FetchPerCase.TotalSeconds * Math.Min(d, 1e6)));
        return limit > TravelMax ? TravelMax : limit;
    }

    private static TimeSpan VehiclesLimit(TaskContext ctx) => VehiclesLimit(CartAway(ctx));

    // Distance du chariot sorti au personnage (cases de l'écran), null si pas lue.
    private static double? CartAway(TaskContext ctx) =>
        ctx.World.Cart is { } cart && ctx.World.Snapshot?.Position is { } me ? cart.Position.ScreenDistanceTo(me) : null;

    private static TimeSpan TravelLimit(TaskContext ctx, ServerPosition to) =>
        TravelLimit(ctx.World.Snapshot?.Position is { } me ? me.ScreenDistanceTo(to) : null);

    // v0.5.13 : avant chaque départ, une coupe encore en cours (serveur : action « Extract ») est arrêtée par un clic au sol
    // (même geste que l'arrêt d'une coupe interdite), puis prouvée finie sur le serveur. Sinon arrêt de sécurité : partir en
    // laissant couper ferait tomber les troncs au sol, loin du chariot.
    // 24/12 : plusieurs essais avant l'arrêt de sécurité (un clic au sol peut rater : passant, souris, image du jeu).
    // Tests corsés « trajets » (graine extrême 75004) : relief relu en retard, les trois clics étaient refusés dans la même seconde
    // (« nage ou escalade sur le chemin ») et la nuit finissait. Maintenant une pause avant chaque nouvel essai (7 min en tout),
    // le temps que le relief revienne ou que le passant s'en aille ; la coupe continue pendant ce temps (troncs dans le chariot).
    public static readonly TimeSpan[] StopCutPauses = [TimeSpan.FromSeconds(15), TimeSpan.FromSeconds(45), TimeSpan.FromSeconds(120), TimeSpan.FromSeconds(240)];

    public static int StopCutTries => StopCutPauses.Length + 1;

    // 25/12 : chariot trop loin de l'arbre, pas plein : ramené au plus deux fois de suite, ensuite départ au dépôt.
    public const int MaxCartFarInARow = 2;

    public static async Task StopCutBeforeDepartureAsync(TaskContext ctx, HarvestKind kind = HarvestKind.Bois)
    {
        // Relecture PR 91 : une seule attente du relief en tout (StopCutReliefWait), pas une par essai : la coupe continue pendant ce temps.
        var reliefLeft = StopCutReliefWait;
        for (var attempt = 1; !await TryStopCutAsync(ctx, kind, last: attempt >= StopCutTries).ConfigureAwait(false); attempt++)
        {
            // Relecture PR 87 : chariot ou sac plein, la coupe qui continue ferait tomber les troncs au sol : pas de pause, essais de suite
            // (comme avant), puis l'arrêt de sécurité.
            if (!RoomToKeepCutting(ctx))
            {
                // Tests corsés 24/12 (dur 74022) : relief perdu un moment (lecteur en retard) ; les cinq clics étaient refusés dans la même
                // seconde et la nuit finissait. Relief pas lu sous le personnage : on attend qu'il revienne (StopCutReliefWait au plus),
                // puis nouvel essai. Les autres refus restent des essais de suite, puis l'arrêt de sécurité.
                if (reliefLeft > TimeSpan.Zero && await WaitReliefUnderMeAsync(ctx, reliefLeft, spent => reliefLeft -= spent).ConfigureAwait(false))
                {
                    ctx.Log(LogLevel.Alerte, $"Cycle : coupe pas arrêtée, relief revenu sous le personnage : nouvel essai ({attempt + 1} sur {StopCutTries}).");
                    continue;
                }
                ctx.Log(LogLevel.Alerte, $"Cycle : coupe pas arrêtée, nouvel essai tout de suite ({attempt + 1} sur {StopCutTries}) : chariot ou sac plein.");
                continue;
            }
            var pause = StopCutPauses[attempt - 1];
            ctx.Log(LogLevel.Alerte, $"Cycle : coupe pas arrêtée, nouvel essai ({attempt + 1} sur {StopCutTries}) dans {pause.TotalSeconds:0} s.");
            await ctx.WaitForAsync(() => ctx.World.Snapshot?.Action?.Type == "Extract" ? WaitSignal.Pending : WaitSignal.Done, pause).ConfigureAwait(false);
        }
    }

    public static readonly TimeSpan StopCutReliefWait = TimeSpan.FromMinutes(4);

    // Vrai : le relief sous le personnage manquait et il est revenu (attendu StopCutReliefWait au plus, fini aussi si la coupe s'arrête
    // seule). Faux : il ne manquait pas (le refus a une autre cause), ou il n'est pas revenu à temps, ou pas de lecteur de relief.
    private static async Task<bool> WaitReliefUnderMeAsync(TaskContext ctx, TimeSpan limit, Action<TimeSpan> spent)
    {
        bool Missing()
        {
            if (ctx.World.Snapshot?.Position is not { } p || ctx.World.TerrainAround(p.ScreenEast, p.ScreenNorth, 10) is not { } cell)
            {
                return false;
            }
            var (e, n) = PathCheck.CellOf(p.ScreenEast, p.ScreenNorth);
            return cell(e, n) is null;
        }
        if (!Missing())
        {
            return false;
        }
        ctx.Log(LogLevel.Info, $"Cycle : relief pas lu sous le personnage, attente de son retour ({limit.TotalSeconds:0} s au plus) avant un nouveau clic au sol.");
        var start = ctx.Now;
        await ctx.WaitForAsync(() => !Missing() || ctx.World.Snapshot?.Action?.Type != "Extract" ? WaitSignal.Done : WaitSignal.Pending,
            limit).ConfigureAwait(false);
        spent(ctx.Now - start);
        return !Missing();
    }

    // Place pour ce que la coupe donne encore : cargaison libre (chariot et chèvre) et sac pas presque plein.
    public static bool RoomToKeepCutting(TaskContext ctx) => CartRule.Together(ctx.World) is { CargoFree: > 0 } && !BagLow(ctx.World.Snapshot);

    // Vrai : plus de coupe en cours. Faux : ratée, à refaire. Dernier essai raté : arrêt de sécurité.
    private static async Task<bool> TryStopCutAsync(TaskContext ctx, HarvestKind kind, bool last)
    {
        if (ctx.World.Snapshot is not { Action.Type: "Extract" } snap)
        {
            return true;
        }
        await ctx.CheckGuardsAsync().ConfigureAwait(false);
        ctx.BeginStep("Arrêter la coupe en cours avant le départ");
        // 23/12 (cueillette simulée, graine 5003) : la ressource vient de tomber et le serveur montre encore sa récolte un court moment. Rien
        // à arrêter : attendre que ce reste disparaisse. Avant, un clic au sol impossible à cet endroit finissait la nuit.
        // 24/12 : pierre et cueillette seulement ; le bois garde sa conduite prouvée.
        if (kind != HarvestKind.Bois && snap.Resources.Count > 0 && snap.Action.Target is { } target && snap.Resources.All(x => x.EntityId != target || x.Health is <= 0)
            && await ctx.WaitForAsync(() => ctx.World.Snapshot?.Action?.Type == "Extract" ? WaitSignal.Pending : WaitSignal.Done, StopCutProof).ConfigureAwait(false))
        {
            ctx.EndStep("ressource déjà tombée, récolte finie d'elle-même (serveur)");
            return true;
        }
        if (ctx.Skills is not IDangerSkills d || snap.Position is not { } p)
        {
            const string why = "coupe en cours au départ, clic au sol impossible (geste absent ou position inconnue)";
            ctx.FailStep(why);
            throw new TaskStoppedException(TaskEnd.Halted($"{why} : arrêt de sécurité"));
        }
        // À 3 cases, à l'opposé de la ressource coupée (inconnue : vers l'est), sinon de côté.
        var cut = snap.Resources.FirstOrDefault(r => r.EntityId == snap.Action.Target)?.Position;
        var r = await WalkRule.FirstClickAsync(WalkRule.AwayFrom(p, cut),
            away => ctx.GestureAsync(t => d.StepTowardAsync(away, t), StopCutClickMax)).ConfigureAwait(false);
        if (r.Outcome == SkillOutcome.Halted)
        {
            ctx.FailStep(r.Reason ?? "arrêt de sécurité");
            throw new TaskStoppedException(TaskEnd.Halted(r.Reason ?? "arrêt de sécurité pendant le clic au sol"));
        }
        // 23/12 : clic raté, mais coupe finie entre-temps : seul le serveur décide (pierre et cueillette ; bois inchangé).
        if ((r.IsOk || kind != HarvestKind.Bois) && await ctx.WaitForAsync(() => ctx.World.Snapshot?.Action?.Type == "Extract" ? WaitSignal.Pending : WaitSignal.Done,
            r.IsOk ? StopCutProof : StopCutMissed).ConfigureAwait(false))
        {
            ctx.EndStep("coupe arrêtée (serveur : plus de récolte en cours)");
            return true;
        }
        var reason = r.IsOk ? $"récolte toujours en cours {StopCutProof.TotalSeconds:0} s après le clic au sol" : $"clic au sol raté ({r.Reason})";
        ctx.FailStep(reason);
        if (!last)
        {
            return false;
        }
        throw new TaskStoppedException(TaskEnd.Halted($"coupe pas arrêtée avant le départ ({reason}) : arrêt de sécurité"));
    }

    // Simulateur 22/12 : chariot resté coincé en route. Le trajet (LongTrip) ne prend le chariot qu'à CartReach cases au plus : un
    // nouvel essai partait sans lui, arrivait seul à Riverwood et le dépôt échouait (fin de nuit). Avant chaque essai, le chariot
    // loin est ramené (même geste que « Reprendre le chariot ») ; arrivé sans lui = échec réessayable (le second essai le ramène).
    private async Task<SkillResult> TravelWithCartAsync(TaskContext ctx, CancellationToken token)
    {
        // Déjà garé au stash : le trajet y va à pied (LongTrip.JoinCartAsync).
        if (!AtDepot(ctx) && CartAway(ctx) is > CartReach and var before)
        {
            ctx.Log(LogLevel.Alerte, $"Cycle : chariot à {before:0} cases avant le trajet vers Riverwood : on va le reprendre.");
            var back = await ctx.Skills.EnsureVehiclesOutAsync(token).ConfigureAwait(false);
            if (!back.IsOk)
            {
                return back;
            }
        }
        var go = await ctx.Skills.TravelToAsync(TravelTarget.Depot, token).ConfigureAwait(false);
        if (go.IsOk && CartAway(ctx) is > CartReach and var far && !GoatFirst(ctx))
        {
            return SkillResult.Failed($"arrivé à Riverwood sans le chariot (resté à {far:0} cases)", canRetry: true);
        }
        return go;
    }

    // Ramener le chariot et la chèvre près du bot (le trajet ne prend le chariot qu'à 8 cases au plus), aller à Riverwood, déposer.
    private async Task<TaskEnd?> DepositRoundAsync(TaskContext ctx)
    {
        await StopCutBeforeDepartureAsync(ctx, Kind).ConfigureAwait(false);
        // Chariot déjà garé au stash : rien à reprendre (AtDepot).
        if (!AtDepot(ctx) && await VehiclesAsync(ctx, "Reprendre le chariot et la chèvre avant le départ",
            "chariot et chèvre près du personnage") is { } vehiclesEnd)
        {
            return vehiclesEnd;
        }
        var hopeless = false;
        async Task<SkillResult> Store(CancellationToken token)
        {
            hopeless = false;
            var r = await ctx.Skills.DepositAsync(token).ConfigureAwait(false);
            // 23/12 : stash plein prouvé (serveur) : même chariot loin, les pauses (jusqu'à 1 h) ne serviraient à rien.
            hopeless = r is { Outcome: SkillOutcome.Failed, CanRetry: false } or { Outcome: SkillOutcome.Failed, StashFull: true };
            return r;
        }
        var missed = 0;
        for (var deposit = 1; ; deposit++)
        {
            if (await GoToDepotAsync(ctx).ConfigureAwait(false) is { } tripEnd)
            {
                return tripEnd;
            }
            var depositEnd = await StepAsync(ctx, deposit == 1 ? "Déposer à Riverwood" : $"Déposer à Riverwood (reprise {deposit})",
                Store, DepositMax, "dépôt prouvé sur le serveur").ConfigureAwait(false);
            if (depositEnd is null)
            {
                break;
            }
            // Stash plein, échec sans espoir (objets perdus) ou essais finis : fin, comme avant.
            if (hopeless || deposit >= CartFarRounds)
            {
                return depositEnd;
            }
            if (!CartOutOfReach(ctx))
            {
                if (++missed >= DepositRounds)
                {
                    return depositEnd;
                }
                ctx.Log(LogLevel.Alerte, $"Cycle : dépôt raté ({depositEnd.Reason}) : pause de {DepositPause.TotalMinutes:0} min, puis nouvel essai.");
                await PauseAsync(ctx, $"{PauseStep} du dépôt ({DepositPause.TotalMinutes:0} min)", DepositPause).ConfigureAwait(false);
                continue;
            }
            // Chariot hors de portée du personnage ou du stash : c'est la cause, un nouvel essai peut réussir.
            var pause = deposit <= 2 ? TravelPause : CartFarLongPause;
            ctx.Log(LogLevel.Alerte, $"Cycle : chariot trop loin du stash pour être vidé : pause de {pause.TotalMinutes:0} min, puis il est rapproché de nouveau.");
            await PauseAsync(ctx, $"{PauseStep} du dépôt ({pause.TotalMinutes:0} min)", pause).ConfigureAwait(false);
        }
        ctx.Count(Deposits);
        // Garde-fou : sac encore presque plein après un dépôt prouvé (nourriture gardée trop nombreuse ?) : sinon le cycle ferait
        // l'aller-retour forêt ↔ Riverwood sans fin.
        if (BagLow(ctx.World.Snapshot))
        {
            return TaskEnd.Failed($"sac encore presque plein après le dépôt ({ctx.World.Snapshot?.BagFreeSlots} case(s) libre(s)) : "
                + "la nourriture et les outils gardés prennent trop de place");
        }
        return null;
    }

    // Personnage au stash à pied, chariot pas repris à cause de la chèvre chargée (LongTrip) : le dépôt vide d'abord la chèvre et le sac,
    // puis échoue pour le chariot (DepositProcedure, cartAway), qui est repris à l'essai suivant. Pas plus loin que CartFetchCases :
    // au-delà, le dépôt ne verrait plus le chariot.
    private bool GoatFirst(TaskContext ctx) =>
        ctx.World.Goat is { CargoUsed: > 0 } && ctx.World.Cart is { Held: false } && ctx.World.Snapshot?.Position is { } me
        && me.DistanceTo(_depot) <= Deposit.DepositProcedure.ArrivedTiles && CartAway(ctx) <= Deposit.SettlementStash.CartFetchCases;

    // Chariot lâché à portée du stash : il y reste jusqu'à être vidé.
    private bool AtDepot(TaskContext ctx) => LongTrip.ParkedAt(ctx.World.Cart, _depot);

    // Chariot sorti, hors de portée du personnage ou du stash (petites cases, distance du jeu). Les deux : le personnage peut être
    // resté à côté du chariot, loin du stash.
    private bool CartOutOfReach(TaskContext ctx) =>
        ctx.World.Cart is { } cart && ctx.World.Snapshot?.Position is { } me
        && Math.Max(Deposit.SettlementStash.GameDistance(cart.Position, me), Deposit.SettlementStash.GameDistance(cart.Position, _depot))
            > Deposit.SettlementStash.VehicleReach;

    // Trajet vers Riverwood, chariot en main. Null = arrivé ; sinon la fin de la tâche.
    private async Task<TaskEnd?> GoToDepotAsync(TaskContext ctx)
    {
        // Trajet figé (marche bloquée) : pas de fin de nuit pour un seul échec ; pause, puis nouvel essai, TravelRounds fois au plus.
        for (var round = 1; ; round++)
        {
            await StopCutBeforeDepartureAsync(ctx, Kind).ConfigureAwait(false);
            var goEnd = await StepAsync(ctx, round == 1 ? "Aller à Riverwood" : $"Aller à Riverwood (reprise {round})",
                t => TravelWithCartAsync(ctx, t), TravelLimit(ctx, _depot) + 2 * LongTrip.ParkTime + LongTrip.SidesMax, "arrivé à Riverwood (serveur)").ConfigureAwait(false);
            if (goEnd is null || round >= TravelRounds)
            {
                return goEnd;
            }
            var pause = round <= 2 ? TravelPause : CartFarLongPause;
            ctx.Log(LogLevel.Alerte, $"Cycle : trajet vers Riverwood raté ({goEnd.Reason}) : pause de {pause.TotalMinutes:0} min puis nouvel essai.");
            await PauseAsync(ctx, $"{PauseStep} du trajet ({pause.TotalMinutes:0} min)", pause).ConfigureAwait(false);
        }
    }

    // Sac presque plein (lu sur le serveur).
    public static bool BagLow(PlayerSnapshot? s) => s?.BagFreeSlots is { } free && free <= BagLowSlots;

    // Relance loin de la coupe : faut-il déposer d'abord ?
    private static bool NeedsDeposit(TaskContext ctx) => CartRule.Together(ctx.World) is { CargoFree: <= 0 } || BagLow(ctx.World.Snapshot);

    // Choisit la zone où couper (ZoneCircuit) et y va. Null = arrivé (ou attente finie) ; sinon la fin de la tâche.
    private async Task<TaskEnd?> GoCutAsync(TaskContext ctx)
    {
        var unreachable = 0;
        var noPath = 0;
        var localTroubles = 0;
        DateTime? nothingSince = null;
        var scoutFailures = 0;
        var scoutNoPath = 0;
        var scoutMeal = new WaitMeal();
        while (true)
        {
            await ctx.CheckGuardsAsync().ConfigureAwait(false);
            var snap = ctx.World.Snapshot;
            if (snap?.Position is not { } me)
            {
                return TaskEnd.Failed("position du personnage inconnue : zone de coupe pas choisie");
            }
            RefreshTerrain(ctx);
            var known = snap.Resources.Concat(ctx.World.Remembered).Where(TreeWanted).ToList();
            var d = _zones.Next(known, tier, me, ctx.Now.UtcDateTime, _misses.Active(ctx.Now), lastCut: Forest, regrowing: ctx.World.Regrowing);
            var grown = ctx.World.Regrowing
                .Where(g => g.ReturnsAt > ctx.Now.UtcDateTime && g.Resource.Tier == tier && HarvestTargets.IsTarget(Kind, g.Resource) && TreeWanted(g.Resource))
                .Select(g => (DateTime?)g.ReturnsAt).Min();
            var back = _misses.NextBack(known.Where(r => r.Tier == tier && HarvestTargets.IsTarget(Kind, r)).Select(r => r.EntityId), ctx.Now);
            d = ExplainTerrain(ChooseWait(d, grown, back?.UtcDateTime));
            // E-011 : roches sans repousse sur place (T4). Plus une seule connue à portée : finir maintenant, sans attendre 2 h la
            // remise en jeu d'une zone vide. Une roche ratée, écartée 20 min, reste connue : attendue. Bois : inchangé.
            if (!HarvestTargets.Regrows(Kind, tier) && !(Kind == HarvestKind.Cueillette && grown is not null) && d.Kind == ZoneDecisionKind.Wait && !known.Any(r => r.Tier == tier && HarvestTargets.IsTarget(Kind, r) && _zones.InReach(r.Position, me)))
            {
                d = d with { Kind = ZoneDecisionKind.Nothing, WaitUntil = null, Reason = $"{HarvestTargets.None(Kind)} T{tier} à portée ni repousse prévue" };
            }
            var soon = d.Kind == ZoneDecisionKind.Wait && d.WaitUntil is { } ready && ready - ctx.Now.UtcDateTime <= ScoutWorth;
            // Tests corsés « dangers » (24/12) : relief et coins dangereux (3 h, 6 h après une mort) pouvaient ne laisser AUCUNE zone :
            // des heures d'attente sans couper, et le jeu déconnecte l'inactif. Rouvrir d'abord les vieux coins, puis décider de nouveau.
            if (Kind == HarvestKind.Bois && d.Kind is ZoneDecisionKind.Nothing or ZoneDecisionKind.Wait && !soon && _zones.RetryOldDangers(ctx.Now.UtcDateTime,
                    snap.Resources.Concat(ctx.World.Remembered).Where(r => r.Tier == tier && HarvestTargets.IsTarget(Kind, r)).Select(r => r.Position)) is > 0 and var reopened)
            {
                ctx.Log(LogLevel.Info, $"Cycle : aucune zone prête : {reopened} coin(s) dangereux avec des arbres, noté(s) depuis plus de {_zones.Settings.DangerRetryAfter.TotalMinutes:0} min ({_zones.Settings.DangerRetryAfterDeath.TotalHours:0} h après une mort) rouvert(s) plutôt que d'attendre.");
                continue;
            }
            if (Kind == HarvestKind.Bois && d.Kind is ZoneDecisionKind.Nothing or ZoneDecisionKind.Wait && !soon
                && _scoutAttacks.Count(a => a > ctx.Now.UtcDateTime - _zones.Settings.ScoutAgainAfter) < MaxScoutAttacks
                && scoutFailures < MaxScoutFailures && scoutNoPath < MaxNoPathInARow
                && _zones.ScoutPoint(me, ctx.Now.UtcDateTime) is { } unseen)
            {
                ctx.Log(LogLevel.Info, $"Cycle : {d.Reason} : aller voir plus loin, à {unseen.ScreenDistanceTo(me):0} cases, {unseen.ScreenText}.");
                await scoutMeal.EatIfLowAsync(ctx).ConfigureAwait(false);
                // Avant le départ : une attaque interrompt la suite.
                _homeTries = 0;
                var (there, moved, cartLost) = await ScoutAsync(ctx, unseen).ConfigureAwait(false);
                scoutNoPath = there || moved ? 0 : scoutNoPath + 1;
                scoutFailures = there ? 0 : cartLost ? MaxScoutFailures : scoutFailures + (moved ? 1 : 0);
                continue;
            }
            var fromBase = me.ScreenDistanceTo(_depot);
            if (Kind == HarvestKind.Bois && d.Kind is ZoneDecisionKind.Nothing or ZoneDecisionKind.Wait && !soon && _homeTries < MaxHomeTries
                && _zones.Settings.Home is not null && fromBase > (_scouting ? _zones.Settings.ScoutStep : _zones.Settings.HomeRadiusCases))
            {
                // Simulateur : tout vu sans rien trouver, le bot attendait au bout de la carte, trop loin des zones qui repoussent.
                _homeTries++;
                ctx.Log(LogLevel.Info, "Cycle : rien trouvé plus loin : retour vers la base pour attendre.");
                await ScoutAsync(ctx, _depot, "la base", "Revenir vers la base").ConfigureAwait(false);
                continue;
            }
            if (d.Kind == ZoneDecisionKind.Nothing && Kind == HarvestKind.Bois)
            {
                nothingSince ??= ctx.Now.UtcDateTime;
                d = WaitForTrees(d, ctx.Now.UtcDateTime, nothingSince.Value, _zones.FirstDangerEnd(ctx.Now.UtcDateTime));
            }
            else
            {
                nothingSince = null;
            }
            ctx.Log(LogLevel.Info, $"Cycle : zone de coupe : {d.Reason}");
            switch (d.Kind)
            {
                case ZoneDecisionKind.Nothing:
                    return TaskEnd.Finished($"plus {HarvestTargets.None(Kind)} connu{(Kind == HarvestKind.Bois ? "" : "e")} : {d.Reason}");
                case ZoneDecisionKind.Wait:
                    // Un premier coup noté raté mais parti en retard : jamais une coupe qui continue seule pendant l'attente.
                    await StopCutBeforeDepartureAsync(ctx, Kind).ConfigureAwait(false);
                    var until = d.WaitUntil ?? ctx.Now.UtcDateTime + WaitPoll;
                    ctx.BeginStep($"{(nothingSince is null ? RegrowthStep : _terrain is { AllRefused: true } ? FlatTreesWaitStep : TreesWaitStep)} (jusqu'à {until.ToLocalTime():HH:mm})");
                    var meal = new WaitMeal();
                    var anchor = ctx.World.Snapshot?.Position;
                    // Attentes de suite (repousse, puis de nouveau) : le temps sans bouger court de l'une à l'autre.
                    _stillSince ??= ctx.Now;
                    while (ctx.Now.UtcDateTime < until)
                    {
                        await ctx.CheckGuardsAsync().ConfigureAwait(false);
                        await meal.EatIfLowAsync(ctx).ConfigureAwait(false);
                        if (ctx.Now - _stillSince >= KeepAliveEvery)
                        {
                            await KeepAliveAsync(ctx, anchor).ConfigureAwait(false);
                            _stillSince = ctx.Now;
                        }
                        await WatchedWaitAsync(ctx, WaitPoll).ConfigureAwait(false);
                    }
                    ctx.EndStep("heure de repousse passée");
                    continue;
            }
            _stillSince = null;
            if (!d.ShouldTravel || d.Target is not { } target)
            {
                return TaskEnd.Failed($"zone de coupe sans but : {d.Reason}");
            }
            var name = d.TravelName;
            await StopCutBeforeDepartureAsync(ctx, Kind).ConfigureAwait(false);
            // Relecture du 22/12 : chariot loin du personnage ET de la zone choisie (après une fuite) : le ramener avant de partir,
            // sinon le trajet le laisse sur place et la coupe n'a plus de chariot.
            if (CartAway(ctx) > CartReach && ctx.World.Cart!.Position.ScreenDistanceTo(target) > CartReach
                && await VehiclesAsync(ctx, "Ramener le chariot avant de changer de zone",
                    "chariot près du personnage").ConfigureAwait(false) is { } cartEnd)
            {
                return cartEnd;
            }
            // Position juste avant le trajet (ramener le chariot a pu faire marcher).
            var from = ctx.World.Snapshot?.Position ?? me;
            // Coins dangereux actifs : donnés au trajet, qui les contourne en tenant compte du relief et de l'eau (relecture : aller
            // d'abord à ZoneDecision.Via pouvait viser un lac, et une falaise pouvait ramener le trajet dans le coin).
            var goal = new TravelTarget(name, target) { Avoid = _zones.ActiveDangers(ctx.Now.UtcDateTime) };
            if (await StepAsync(ctx, $"Aller couper : {name}", t => ctx.Skills.TravelToAsync(goal, t), d.Via is null ? TravelLimit(ctx, target) : TravelLimit(d.DistanceCases),
                $"arrivé ({target.ScreenText})") is { } travelEnd)
            {
                var stayed = ctx.World.Snapshot?.Position is { } now && now.ScreenDistanceTo(from) <= SamePlace;
                // Demande 42 : « aucun tronçon vérifiable » sur place compte comme « sans chemin » (limite de 20), pas comme un trajet bloqué.
                // 24/12 : même après un dégagement de quelques cases qui n'a mené nulle part.
                var nearby = ctx.World.Snapshot?.Position is { } end && end.ScreenDistanceTo(from) <= TripLegs.ClearSteps;
                var local = stayed && travelEnd.Reason.Contains(LongTrip.CartNotTakenAtStart, StringComparison.Ordinal)
                    || nearby && travelEnd.Reason.Contains(LongTrip.StuckInARow, StringComparison.Ordinal);
                if (local && localTroubles < LocalTroublePauses.Length)
                {
                    var pause = LocalTroublePauses[localTroubles++];
                    ctx.Log(LogLevel.Alerte, $"Cycle : ennui sur place ({travelEnd.Reason}) : pause de {pause.TotalSeconds:0} s, même zone ensuite.");
                    await ctx.WaitForAsync(() => WaitSignal.Pending, pause).ConfigureAwait(false);
                    continue;
                }
                // Zone injoignable : notée, puis la suivante (3 fois au plus de suite, sinon arrêt avec la raison).
                _zones.NoteUnreachable(target, ctx.Now.UtcDateTime);
                if (stayed && travelEnd.Reason.Contains($": {LongTrip.NoPath} ", StringComparison.Ordinal)
                        || nearby && travelEnd.Reason.Contains($": {LongTrip.NoLeg} ", StringComparison.Ordinal)
                    ? ++noPath >= MaxNoPathInARow
                    : ++unreachable >= MaxUnreachableInARow)
                {
                    return travelEnd;
                }
                ctx.Log(LogLevel.Alerte, $"Cycle : {name} injoignable ({travelEnd.Reason}) : zone suivante.");
                continue;
            }
            if (Forest is { } before && _zones.KeyOf(before) != _zones.KeyOf(target))
            {
                ctx.Count(ZoneMoves);
            }
            (_scouting, _homeTries) = (false, 0);
            Forest = target;
            ctx.Count(Cycles);
            SaveState(ctx);
            ctx.Log(LogLevel.Info, $"Cycle : tour n° {ctx.Counters.GetValueOrDefault(Cycles)} : la coupe reprend à {target.ScreenText}.");
            return null;
        }
    }

    // E-012 : aliments crus que Julien avait dans son sac au départ (null : inconnu).
    private IReadOnlyDictionary<int, int>? _rawFood;

    // Quantité à garder dans le sac au dépôt : celle du départ. Pas connue : tout garder.
    public int RawFoodToKeep(int itemId) => _rawFood is { } food ? food.GetValueOrDefault(itemId) : int.MaxValue;

    // Pause F7 : ce qui est entré dans le sac pendant la pause est compté comme à Julien (dans le doute, garder). Appelé avant la
    // reprise, la tâche ne bouge donc pas. Sac pas lu avant ou après : tout garder.
    public void NotePause(IReadOnlyDictionary<int, int>? before, IReadOnlyDictionary<int, int>? after)
    {
        if (Kind != HarvestKind.Cueillette || _rawFood is not { } food || _ctx is not { } ctx)
        {
            return;
        }
        _rawFood = before is null || after is null ? null
            : food.Keys.Union(after.Keys).ToDictionary(id => id,
                id => food.GetValueOrDefault(id) + Math.Max(0, after.GetValueOrDefault(id) - before.GetValueOrDefault(id)));
        SaveState(ctx);
    }

    // État du cycle dans le point de reprise (relance du gardien en route ou à Riverwood).
    private sealed record State(double? ForestX, double? ForestZ, string? Zones,
        [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] IReadOnlyDictionary<int, int>? RawFood = null,
        int MissPauses = 0,
        // 24/12 : essai court d'un tour : le gardien ne le relance jamais (la case de l'onglet Nuit serait perdue : nuit de 8 h).
        bool OneTour = false,
        // 27/12 : arbres choisis à la main : le gardien ne les reprend jamais (la liste est dans la fenêtre).
        bool Picks = false);

    private static bool IsOneTour(string json) => Saved(json)?.OneTour == true;

    private static State? Saved(string json)
    {
        try
        {
            return JsonSerializer.Deserialize<State>(json);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static Dictionary<string, int> CountersOf(TaskContext ctx) =>
        ctx.Counters.Where(x => x.Key != HarvestWoodLoop.CheckpointResumes).ToDictionary(x => x.Key, x => x.Value);

    private void SaveState(TaskContext ctx)
    {
        ctx.CycleState = JsonSerializer.Serialize(new State(Forest?.X, Forest?.Z, _zones.Save(), _rawFood, _misses.Pauses, _options.OneTour, Picks is { Count: > 0 }));
        if (ctx.LoadCheckpoint() is { } cp && cp.Task == TaskCheckpoint.TaskOf(Kind))
        {
            // v0.5.13 : la tâche tourne : le point n'est plus retenu par l'arrêt d'avant.
            // Compteurs d'un vieux point pas encore repris (F3) : gardés pour la récolte, sauf s'ils sont trop vieux pour elle.
            ctx.SaveCheckpoint(cp with
            {
                HeldBy = null,
                StopAt = _stopAt,
                Counters = ctx.CountersRestored ? CountersOf(ctx) : ctx.Now - cp.SavedAt > CheckpointRule.MaxAge ? [] : cp.Counters,
            });
        }
        else
        {
            // 24/12 : compteurs et heure de fin compris : une panne pendant un trajet, un dépôt ou une pause ne les perd plus (RestoreState).
            // Aucun point d'avant à reprendre : la récolte ne doit pas rajouter ceux-ci (comptés deux fois).
            ctx.CountersRestored = true;
            ctx.SaveCheckpoint(new TaskCheckpoint
            {
                Task = TaskCheckpoint.TaskOf(Kind),
                Tier = tier,
                SavedAt = ctx.Now,
                TaskStartedAt = ctx.TaskSince,
                Counters = CountersOf(ctx),
                StopAt = _stopAt,
            });
        }
    }

    // Heure de fin de la tâche : celle du premier départ, même après une relance automatique (le réglage du moment dirait « demain »).
    private DateTimeOffset? _stopAt;

    // Relance automatique (panne, gardien) : la nuit continue. Compteurs repris une seule fois, ici ; la récolte ne les ajoute plus.
    // Un F3 de Julien commence une nouvelle tâche : la récolte garde sa propre règle (HarvestWoodLoop, Resume).
    private void RestoreRun(TaskContext ctx)
    {
        if (!_options.Relaunched || ctx.LoadCheckpoint() is not { } cp || cp.Task != TaskCheckpoint.TaskOf(Kind) || cp.Tier != tier)
        {
            return;
        }
        _stopAt = cp.StopAt ?? _stopAt;
        ctx.CountersRestored = true;
        foreach (var (name, n) in (cp.Counters ?? []).Where(c => c.Value > 0))
        {
            ctx.RestoreCount(name, n);
        }
    }

    private void RestoreState(TaskContext ctx)
    {
        if (ctx.LoadCheckpoint() is not { Cycle: { } json } cp)
        {
            return;
        }
        if (cp.Task != TaskCheckpoint.TaskOf(Kind))
        {
            // Zones vidées et point de coupe d'une autre récolte : ils ne disent rien de celle-ci.
            ctx.Log(LogLevel.Info, $"État du cycle d'une autre récolte ({cp.Task}) : ignoré, départ normal.");
            return;
        }
        try
        {
            if (JsonSerializer.Deserialize<State>(json) is { } s)
            {
                if (s.ForestX is { } x && s.ForestZ is { } z)
                {
                    Forest = new ServerPosition(x, z);
                }
                _zones.Load(s.Zones);
                _rawFood = s.RawFood;
                _misses.Pauses = _options.Relaunched ? s.MissPauses : 0;
                ctx.CycleState = json;
                ctx.Log(LogLevel.Info, $"Cycle repris : point de coupe {Forest?.ScreenText ?? "inconnu"}.");
            }
        }
        catch (JsonException ex)
        {
            ctx.Log(LogLevel.Alerte, $"État du cycle illisible, ignoré : {ex.Message}");
        }
    }

    // Rien de connu : attendre et regarder de nouveau, ou finir (trop longtemps sans aucun arbre).
    public static ZoneDecision WaitForTrees(ZoneDecision d, DateTime nowUtc, DateTime nothingSince, DateTime? dangerEnd)
    {
        if (nowUtc - nothingSince >= NothingMax && dangerEnd is null)
        {
            return d;
        }
        var until = nowUtc + NothingPoll;
        if (dangerEnd is { } end && end < until)
        {
            until = end;
        }
        return d with { Kind = ZoneDecisionKind.Wait, WaitUntil = until, Reason = $"{d.Reason} : nouvelle recherche vers {until.ToLocalTime():HH:mm}" };
    }

    // v0.5.14 (relecture) : plus rien de prêt. Repousse connue (grown) et retour du premier arbre raté (missBack) : attendre le
    // plus tôt des deux (avant, les arbres ratés passaient devant une repousse plus proche : jusqu'à 20 min de retard).
    // Un pas pendant une longue attente : à 3 cases du point d'attente, puis retour vers lui. Clic au sol seulement (jamais un coup) ;
    // raté (eau, falaise, interface) : rien de grave, l'attente continue.
    private static async Task KeepAliveAsync(TaskContext ctx, ServerPosition? anchor)
    {
        if (ctx.Skills is not IDangerSkills d || ctx.World.Snapshot?.Position is not { } me)
        {
            return;
        }
        var points = anchor is { } a && me.ScreenDistanceTo(a) > SamePlace
            ? new[] { a }.Concat(WalkRule.AwayFrom(me, null)).ToList()
            : WalkRule.AwayFrom(me, null);
        var r = await WalkRule.FirstClickAsync(points, p => ctx.GestureAsync(t => d.StepTowardAsync(p, t), StopCutClickMax)).ConfigureAwait(false);
        if (r.Outcome == SkillOutcome.Halted)
        {
            throw new TaskStoppedException(TaskEnd.Halted(r.Reason ?? "arrêt de sécurité pendant l'attente"));
        }
        ctx.Log(LogLevel.Detail, r.IsOk ? "Attente longue : un pas pour ne pas être déconnecté (inactivité)." : $"Attente longue : pas raté ({r.Reason}), l'attente continue.");
    }

    public static ZoneDecision ChooseWait(ZoneDecision d, DateTime? grown, DateTime? missBack)
    {
        if (d.Kind == ZoneDecisionKind.Nothing && grown is { } g)
        {
            d = d with { Kind = ZoneDecisionKind.Wait, WaitUntil = g, Reason = $"plus d'arbre debout : première repousse vers {g.ToLocalTime():HH:mm}" };
        }
        if (d.Kind is ZoneDecisionKind.Nothing or ZoneDecisionKind.Wait && missBack is { } back
            && (d.WaitUntil is not { } regrow || back < regrow))
        {
            d = d with { Kind = ZoneDecisionKind.Wait, WaitUntil = back, Reason = $"seulement des arbres ratés, écartés jusqu'à {back.ToLocalTime():HH:mm}" };
        }
        return d;
    }

    // Chariot et chèvre près du personnage : une marche figée ou un passage bloqué ne finit pas la nuit ; pause, puis nouvel essai,
    // VehiclesRounds fois au plus. Un échec sans espoir (pas réessayable) ou un arrêt de sécurité finit tout de suite.
    // Null = réussi ; sinon la fin de la tâche.
    private static async Task<TaskEnd?> VehiclesAsync(TaskContext ctx, string name, string proof)
    {
        var hopeless = false;
        async Task<SkillResult> Gesture(CancellationToken token)
        {
            hopeless = false;
            var r = await ctx.Skills.EnsureVehiclesOutAsync(token).ConfigureAwait(false);
            hopeless = r is { Outcome: SkillOutcome.Failed, CanRetry: false };
            return r;
        }
        for (var round = 1; ; round++)
        {
            var end = await StepAsync(ctx, round == 1 ? name : $"{name} (reprise {round})", Gesture, VehiclesLimit(ctx), proof).ConfigureAwait(false);
            if (end is null || hopeless || round >= VehiclesRounds)
            {
                return end;
            }
            ctx.Log(LogLevel.Alerte, $"Cycle : {end.Reason} : pause de {VehiclesPause.TotalMinutes:0} min puis nouvel essai.");
            await PauseAsync(ctx, $"Pause avant un nouvel essai pour le chariot ({VehiclesPause.TotalMinutes:0} min)", VehiclesPause).ConfigureAwait(false);
        }
    }

    // Attente qui regarde les gardes à chaque Guards.Poll (règle de TaskContext). Avant le 24/12, les attentes du cycle ne les
    // regardaient que toutes les minutes (repousse) ou 30 s (pause) : un ennemi arrivé pendant l'attente tuait le personnage avant
    // d'être vu (tests corsés « dangers », graine 74003 : 3 morts pendant « Attendre la repousse »).
    internal static async Task WatchedWaitAsync(TaskContext ctx, TimeSpan duration)
    {
        var until = ctx.Now + duration;
        while (ctx.Now < until)
        {
            await ctx.CheckGuardsAsync().ConfigureAwait(false);
            var left = until - ctx.Now;
            await ctx.Skills.WaitAsync(left < Guards.Poll ? left : Guards.Poll, ctx.Token).ConfigureAwait(false);
        }
    }

    // Attente surveillée (gardes, F7, F8).
    private static async Task PauseAsync(TaskContext ctx, string name, TimeSpan duration)
    {
        // Jamais une coupe qui continue seule pendant la pause (troncs au sol).
        await StopCutBeforeDepartureAsync(ctx).ConfigureAwait(false);
        ctx.BeginStep(name);
        var until = ctx.Now + duration;
        var meal = new WaitMeal();
        while (ctx.Now < until)
        {
            await ctx.CheckGuardsAsync().ConfigureAwait(false);
            await meal.EatIfLowAsync(ctx).ConfigureAwait(false);
            await WatchedWaitAsync(ctx, TimeSpan.FromSeconds(30)).ConfigureAwait(false);
        }
        ctx.EndStep("pause finie");
    }

    // Une étape du cycle : le geste (deux essais s'il est réessayable). Null = réussie ; sinon la fin de la tâche.
    private static async Task<TaskEnd?> StepAsync(TaskContext ctx, string name, Func<CancellationToken, Task<SkillResult>> gesture,
        TimeSpan max, string proof)
    {
        SkillResult? last = null;
        for (var attempt = 1; attempt <= Attempts; attempt++)
        {
            await ctx.CheckGuardsAsync().ConfigureAwait(false);
            ctx.BeginStep(attempt == 1 ? name : $"{name} (essai {attempt})");
            last = await ctx.GestureAsync(gesture, max).ConfigureAwait(false);
            if (last.IsOk)
            {
                ctx.EndStep(proof);
                return null;
            }
            var reason = last.Reason ?? "raison inconnue";
            ctx.FailStep(reason);
            if (last.Outcome == SkillOutcome.Halted)
            {
                throw new TaskStoppedException(TaskEnd.Halted(reason));
            }
            // v0.5.27 (grande série v0.5.26, réaliste 73014) : jeu planté pendant un trajet. Ni pause, ni zone notée injoignable :
            // la tâche finit tout de suite, la relance par Steam (CycleRestart, cause « jeu fermé ») fait le reste.
            // Contains : raison parfois reprise dans une autre (dépôt : « pas arrivé au Settlement Stash (…) »).
            if (reason.Contains(LongTrip.GameGoneReason, StringComparison.Ordinal))
            {
                throw new TaskStoppedException(TaskEnd.Failed($"{name} : {reason}"));
            }
            if (!last.CanRetry)
            {
                break;
            }
        }
        return TaskEnd.Failed($"{name} : {last?.Reason ?? "raison inconnue"}");
    }
}
