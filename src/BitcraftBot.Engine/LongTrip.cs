using BitcraftBot.Core.Logging;
using BitcraftBot.Server.Aim;
using BitcraftBot.Server.World;

namespace BitcraftBot.Engine;

// Chantier 5 (trajets longs, 21/12) : ce que le long trajet demande à l'application. Interface à part (pas dans ISkills ni
// IWorldView) pour ne casser aucun adaptateur ; les membres par défaut disent « pas disponible ».
public interface ITripServices
{
    // Relief gardé (sol, eau) d'une grande case, null si inconnu. Relu avant chaque tronçon (le relief arrive en route).
    // Adaptateur : PathCheck.FromChunks(terrainStore.Around(E, N, rayon)).
    Func<int, int, (short Elevation, short Water)?> Terrain(double east, double north, double radius);

    // Un tronçon : marche jusqu'au point (E, N), ≤ 20 cases, ligne droite déjà vérifiée par PathCheck. Adaptateur :
    // TravelToAsync(e, n, flee: false) de MainWindow.Travel.cs (« Set destination » sur la grande carte, suivi sur le serveur).
    // Ok = arrivé ; Failed = pas arrivé (bloqué, refusé, carte illisible) ; Halted = arrêt de sécurité.
    Task<SkillResult> WalkLegAsync(double east, double north, CancellationToken token);

    // Colonies lues sur le serveur (ServerReader.Claims()) : Riverwood y est cherchée par son nom.
    IReadOnlyList<ClaimInfo> Claims => [];

    // Position de la chèvre du joueur, null si pas sortie ou pas lue (module « chariot et chèvre »).
    ServerPosition? Goat => null;

    // Le Settlement Stash lu sur le serveur, pour garer le chariot à sa portée (null : pas trouvé, chariot lâché à l'arrivée).
    ServerPosition? Stash => null;

    // 24/12 (pannes d'écran du simulateur) : raison pour laquelle l'écran refuse tout geste en ce moment (ScreenGate), null = permis.
    // Le temps passé ainsi n'est ni une « marche figée » ni un blocage : aucun ordre de marche ne pouvait partir.
    string? GesturesRefused() => null;

    // v0.5.27 (grande série v0.5.26, réaliste 73014) : processus du jeu absent (planté, fermé). Un tronçon raté pour cette raison
    // n'est pas un blocage : aucune case marquée, aucune pause, le trajet s'arrête tout de suite pour la relance (D-144).
    bool GameGone() => false;

    // Prendre le chariot en main (Maj + B) / le lâcher : gestes du module « chariot et chèvre », pas recodés ici.
    // Ok seulement si le serveur montre le chariot tiré (prendre) ou posé (lâcher).
    Task<SkillResult> TakeCartAsync(CancellationToken token) =>
        Task.FromResult(SkillResult.Failed("prise du chariot pas disponible", canRetry: false));

    Task<SkillResult> DropCartAsync(CancellationToken token) =>
        Task.FromResult(SkillResult.Failed("lâcher du chariot pas disponible", canRetry: false));
}

// Relecture du 22/12 : comment marcher jusqu'à un point selon sa distance (cases de l'écran). La grande carte refuse un but
// trop près de l'icône du joueur (2 à 3 cases) et un seul trajet par la carte va tout droit, 30 cases au plus.
public enum WalkMeans { SurPlace, ClicAuSol, LongTrajet }

public static class WalkRule
{
    public const double HereCases = 1;
    public const double GroundCases = 3;

    // Tronçon d'un trajet : jusqu'à cette distance, un clic au sol d'abord, la grande carte seulement s'il ne marche pas (essai du
    // 26/12 : 17 s de carte et de zoom pour 4 cases). Reste sous la limite des gardes du clic au sol (StepPlanner.MaxTravel).
    public const double GroundLegCases = 6;

    public static bool GroundLegFirst(double cases) => cases > GroundCases && cases <= GroundLegCases;

    public static WalkMeans For(double cases) =>
        cases < HereCases ? WalkMeans.SurPlace : cases <= GroundCases ? WalkMeans.ClicAuSol : WalkMeans.LongTrajet;

    // Distances des clics au sol essayés, de la plus longue à la plus courte (le but peut être occupé : chariot, bâtiment).
    public static IReadOnlyList<double> GroundSteps(double cases) =>
        new[] { 0, 0.5, 1, 1.5 }.Select(less => cases - less).Where(d => d >= 0.5).ToList();

    // Distances des clics au sol d'une fuite. Un pas coûte 2 actions (W, clic) sur les 20 permises par minute : des pas de 10 cases en
    // demandent 16 environ, des pas de 6 en demanderaient 30 et la fuite s'arrêterait, refusée (relecture du 23/12).
    public static readonly IReadOnlyList<double> FleeSteps = [10, 8, 6, 5, 4, 3];

    // Fuite : pas assez avancé pour préparer le clic suivant (viser prend 2 s environ, 2 à 3 cases en marchant) ? Vrai à 3 cases du
    // but, ou à la moitié d'un pas court.
    public static bool FleeStepSpent(ServerPosition from, ServerPosition goal, ServerPosition now) =>
        now.ScreenDistanceTo(goal) <= Math.Min(FleeAhead, from.ScreenDistanceTo(goal) / 2);

    public const double FleeAhead = 3;

    // Viser pendant que le personnage marche ? Une fuite, oui : le clic suivant part en marchant (avant le 24/12 la visée le refusait
    // toujours, chaque essai coûtait un W et la fuite attendait la fin du pas). Sinon, seulement s'il est arrêté (standing : prouvé
    // par sa position immobile, StandWatch).
    public static bool MayAim(bool? walking, bool standing, bool fleeing) => walking != true || standing || fleeing;

    // Le chemin a-t-il tourné entre la lecture de la direction et le recentrage (W) ? La caméra suivrait alors une autre direction que
    // celle du calcul, et le clic partirait de travers.
    public static bool Turned(MoveSegment? read, MoveSegment? now) =>
        read is { } a && now is { } b && !ReferenceEquals(a, b) && Math.Abs(StepPlanner.Gap(Direction(a), Direction(b))) > TurnedDegrees;

    public const double TurnedDegrees = 10;

    private static double Direction(MoveSegment m) => WorldGeometry.Bearing(WorldGeometry.OfMoving(m.From), WorldGeometry.OfMoving(m.To));

    // Fuite : pas de survol avant le clic, en marchant (l'image bouge, les contours ne prouvent rien) comme à l'arrêt (essai du 26/12 :
    // 2 à 3 s perdues à chaque pas, à côté de l'ennemi). Seulement si le clic gauche ne fait que marcher ; les véhicules restent
    // interdits par leur position.
    public static bool SkipHover(bool fleeing, bool walkOnly) => fleeing && walkOnly;

    // Places à cliquer : sur la ligne du personnage au but, jamais au-delà du but.
    public static IReadOnlyList<ServerPosition> GroundTargets(ServerPosition me, ServerPosition goal, IReadOnlyList<double> distances)
    {
        var far = me.ScreenDistanceTo(goal);
        return distances.Select(d => StepPlanner.Toward(me, goal, Math.Min(d, far))).Distinct().ToList();
    }

    // Clic au sol qui arrête une coupe : à 3 cases, à l'opposé de l'arbre (inconnu : vers l'est), puis de plus en plus de côté si
    // l'eau, un obstacle ou l'interface empêche le premier. Jamais vers l'arbre.
    public static IReadOnlyList<ServerPosition> AwayFrom(ServerPosition me, ServerPosition? tree)
    {
        var dx = tree is { } t ? me.X - t.X : 1;
        var dz = tree is { } t2 ? me.Z - t2.Z : 0;
        var len = Math.Sqrt(dx * dx + dz * dz);
        var angle = len < 0.01 ? 0 : Math.Atan2(dz, dx);
        return new[] { 0, 45, -45, 90, -90 }.Select(turn => angle + turn * Math.PI / 180)
            .Select(a => new ServerPosition(me.X + 3 * GroundCases * Math.Cos(a), me.Z + 3 * GroundCases * Math.Sin(a))).ToList();
    }

    // Places à essayer pour arrêter une coupe. Sans le serveur (liaison muette, CycleRestart.MayStopCutBlind), le personnage ne paraît
    // jamais bouger : chaque place serait « ratée » et la suivante cliquée. Une seule place, donc un seul clic.
    public static IReadOnlyList<ServerPosition> CutStopPlaces(ServerPosition me, ServerPosition? tree, bool blind) =>
        blind ? [AwayFrom(me, tree)[0]] : AwayFrom(me, tree);

    // Essaie ces places dans l'ordre : la première cliquée suffit ; un arrêt de sécurité passe tout de suite.
    public static async Task<SkillResult> FirstClickAsync(IReadOnlyList<ServerPosition> points, Func<ServerPosition, Task<SkillResult>> click)
    {
        var last = SkillResult.Failed("aucune place où cliquer", canRetry: true);
        foreach (var p in points)
        {
            last = await click(p).ConfigureAwait(true);
            if (last.Outcome != SkillOutcome.Failed)
            {
                break;
            }
        }
        return last;
    }

    // Simulateur 22/12 : seules les places où l'on va tout droit sans nager ni grimper (PathCheck.CheckGround) ; relief pas lu = aucune.
    // La fuite essaie alors les distances plus courtes, puis l'angle suivant (DangerHandler).
    public static IReadOnlyList<ServerPosition> DryTargets(ServerPosition me, IEnumerable<ServerPosition> targets,
        Func<int, int, (short Elevation, short Water)?> cell) =>
        targets.Where(t => PathCheck.CheckGround(me.ScreenEast, me.ScreenNorth, t.ScreenEast, t.ScreenNorth, cell).Allowed).ToList();

    // 24/12 (tests corsés, dur 74006 : loup à 22:00, relief lu à 22:02 ; même chose quand le relief est relu en retard) : sans
    // relief sous le personnage, DryTargets ne rend aucune place et la fuite n'avait lieu nulle part : le loup tuait sur place.
    // Fuite seulement : relief pas lu SOUS LE PERSONNAGE = places gardées telles quelles (fuite à l'aveugle, le jeu arrête la
    // marche devant un obstacle ; mieux que rester sous les coups). Relief lu : la règle habituelle, aucun changement.
    public static IReadOnlyList<ServerPosition> FleeTargets(ServerPosition me, IReadOnlyList<ServerPosition> targets,
        Func<int, int, (short Elevation, short Water)?>? cell, out bool blind)
    {
        var (e, n) = PathCheck.CellOf(me.ScreenEast, me.ScreenNorth);
        blind = cell is null || cell(e, n) is null;
        return blind ? targets : DryTargets(me, targets, cell!);
    }

    // Dernier contrôle avant le clic. La caméra suit le personnage : s'il a marché depuis la visée (aimedFrom), le même pixel montre
    // une place décalée d'autant. Rend cette place réelle si on peut y aller au sec et si aucune ressource n'est à une case, sinon null.
    public static ServerPosition? RealTarget(ServerPosition aimedFrom, ServerPosition now, ServerPosition target,
        Func<int, int, (short Elevation, short Water)?> cell, IEnumerable<ServerPosition> resources, bool blind = false)
    {
        var real = new ServerPosition(target.X + now.X - aimedFrom.X, target.Z + now.Z - aimedFrom.Z);
        var moved = now.ScreenDistanceTo(aimedFrom) > MovedWhileAiming;
        // Fuite à l'aveugle (FleeTargets) : pas de relief à contrôler, seulement les ressources.
        return (blind || DryTargets(now, [target, real], cell).Count == 2) && !(moved && resources.Any(r => r.ScreenDistanceTo(real) <= 1)) ? real : null;
    }

    public const double MovedWhileAiming = 0.3;

    // La fenêtre fuit elle-même quand la vie baisse pendant une coupe (récolte seule). Jamais pendant le cycle complet : le
    // moteur y fuit déjà, et deux fuites se gênent. Jamais non plus quand c'est la faim qui blesse.
    public static bool WindowFlees(bool attacked, double? satiation, bool cycleRunning) =>
        attacked && !cycleRunning && satiation is not <= 0;
}

// Relecture du 22/12 : tour de geste. Un geste annulé par le moteur (danger, délai) peut finir après coup : le suivant attend
// qu'il rende la main, Max au plus. Sinon sa fin passait pour un arrêt de sécurité et la fuite n'avait pas lieu.
public static class GestureTurn
{
    public static readonly TimeSpan Max = TimeSpan.FromSeconds(5);
    public static readonly TimeSpan Poll = TimeSpan.FromMilliseconds(100);

    // Vrai = la place est libre. Annulé : exception.
    public static async Task<bool> WaitAsync(Func<bool> busy, Func<TimeSpan, CancellationToken, Task> wait, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        for (var waited = TimeSpan.Zero; busy(); waited += Poll)
        {
            if (waited >= Max)
            {
                return false;
            }
            await wait(Poll, token).ConfigureAwait(true);
        }
        return true;
    }
}

// Un trajet : but en coordonnées de l'écran (E, N), nom pour le journal, chariot tiré et chèvre attendus ou pas.
public sealed record LongTripRequest(double East, double North, string Label, bool WithCart = false, bool WithGoat = false)
{
    // Arrivée plus près que ArrivalCells (garer le chariot) ; deux blocages de suite suffisent alors à abandonner.
    public double? Arrival { get; init; }

    // Heure limite, tronçon en cours compris (null : TripBudget).
    public DateTimeOffset? Until { get; init; }

    // Coins dangereux à contourner (TravelTarget.Avoid).
    public IReadOnlyList<AvoidSpot>? Avoid { get; init; }
}

public sealed record LongTripSettings
{
    // Arrivée : à 3 cases du but (le jeu s'arrête à la case libre la plus proche d'un bâtiment).
    public double ArrivalCells { get; init; } = 3;

    public double MaxLeg { get; init; } = TripLegs.DefaultMaxLeg;

    // Tronçons ratés d'affilée (moins de 2 cases gagnées) avant l'arrêt.
    public int MaxStuckInARow { get; init; } = 5;

    public double MinProgress { get; init; } = 2;

    // Tronçons ratés en tout sur un trajet avant l'arrêt (enfermé, coin sans issue).
    public int MaxStucksTotal { get; init; } = 15;

    // Trajet refusé au-delà (mauvaise destination, mauvais repère).
    public double MaxTripCells { get; init; } = 1500;

    // Cases bloquées autour d'un point de blocage (rayon, en pas).
    public int BlockRadius { get; init; } = 1;

    // Chèvre « à la traîne » au-delà de cette distance ; temps laissé pour qu'elle revienne.
    public double GoatMaxLag { get; init; } = 12;

    public TimeSpan GoatCatchUp { get; init; } = TimeSpan.FromSeconds(20);

    // Temps laissé au relief pour arriver après un tronçon non vérifié raté.
    public TimeSpan TerrainWait { get; init; } = TimeSpan.FromSeconds(3);

    // Dégagements par trajet (premier tronçon hors du chemin quand aucun point du chemin n'est joignable).
    public int MaxClears { get; init; } = 6;

    // Pause après un tronçon dont le geste n'est pas parti (le personnage finit sa marche, l'écran revient).
    public TimeSpan NotSentWait { get; init; } = TimeSpan.FromSeconds(1);

    public TimeSpan Poll { get; init; } = TimeSpan.FromMilliseconds(250);

    // Marche figée (simulateur 21/12 : 30 min sur place, la coupe continuait, 218 troncs au sol) : position du serveur
    // immobile (moins de StillMove case) pendant StillLimit après un départ ou en route → départ par une case voisine
    // (NudgeStill chacun, 2 essais au plus), puis échec clair.
    public TimeSpan StillLimit { get; init; } = TimeSpan.FromSeconds(60);

    public TimeSpan NudgeStill { get; init; } = TimeSpan.FromSeconds(20);

    // Départs par une case voisine permis sur un trajet (au-delà : échec, pour ne pas refaire « figé 60 s » en boucle).
    public int MaxNudges { get; init; } = 2;

    public double StillMove { get; init; } = 0.5;

    // Délai d'un tronçon : 20 s + 3 s par case ; temps total : 2 min + 4 s par case à vol d'oiseau.
    public TimeSpan LegTimeout(double cells) => TimeSpan.FromSeconds(20 + 3 * cells);

    // Borné sous les 30 min du cycle (WoodCycleLoop.TravelMax) pour que la raison « trajet trop long » soit dite.
    public TimeSpan MaxTripTime { get; init; } = TimeSpan.FromMinutes(28);

    public TimeSpan TripBudget(double cells) => TimeSpan.FromSeconds(Math.Min(120 + 4 * cells, MaxTripTime.TotalSeconds));

    // Chariot pris seulement s'il est à moins de cette distance du personnage (en cases de l'écran).
    public double CartReach { get; init; } = 8;

    // Attentes du relief d'affilée (aucun tronçon vérifiable) avant l'arrêt.
    public int MaxTerrainWaits { get; init; } = 10;

    // Nom de la colonie de dépôt (D-136, Julien 21/12) et position de secours réglée à la main (E, N), si pas lue.
    public string DepotName { get; init; } = "Riverwood";

    public (double East, double North)? DepotFallback { get; init; }
}

// Le long trajet, sans écran : par tronçons de ≤ 20 cases, chemin hexagonal recalculé à chaque tronçon sur le relief lu en
// route, cases d'un blocage évitées ensuite. Jamais de nage ni d'escalade. Chariot tiré vérifié sur le serveur, chèvre
// attendue si elle traîne. Utilisé par le savoir-faire ISkills.TravelToAsync (cycle complet) et par LongTripTask.
// Les gardes (pause, attaque, F8) sont celles du geste appelant : son jeton annule le trajet.
public sealed class LongTrip(IWorldView world, ITripServices services, Func<TimeSpan, CancellationToken, Task> wait,
    Action<LogLevel, string> log, LongTripSettings? settings = null)
{
    // Début de la raison d'un trajet refusé avant de partir : aucun chemin sans nage ni escalade sur le relief connu.
    public const string NoPath = "pas de chemin vers";
    // Demande 42 : aucun passage sûr en ligne droite (relief pas lu ou passage trop étroit), le personnage n'a pas avancé.
    public const string NoLeg = "aucun tronçon vérifiable vers";

    // Chariot pas pris avant de partir (le personnage n'a pas bougé) : rien à voir avec le but du trajet.
    public const string CartNotTakenAtStart = "chariot pas tiré au départ";

    // v0.5.27 : raison d'un trajet arrêté parce que le jeu n'est plus là (planté). Le cycle finit alors tout de suite (relance D-144).
    public const string GameGoneReason = "jeu introuvable (fermé pendant le trajet)";

    // Début de la raison d'un trajet arrêté par des blocages de suite au même endroit.
    public const string StuckInARow = "fois de suite près de";

    private readonly LongTripSettings _s = settings ?? new LongTripSettings();
    private readonly HashSet<(int E, int N)> _blocked = [];

    // Attentes du relief avant d'oublier les cases bloquées.
    private const int ForgetBlockedAfter = 3;

    // Temps cumulé des tronçons sans aucun mouvement du personnage (remis à zéro dès qu'il bouge).
    private TimeSpan _stillFor;

    // Temps du dernier tronçon passé avec l'écran qui refuse les gestes (LegAsync), et sur tout le trajet.
    private TimeSpan _refusedInLeg;
    private TimeSpan _refusedOnTrip;

    // Dernier tronçon jamais parti parce que l'écran refusait les gestes (même refusé tout de suite, sans temps écoulé).
    private bool _screenInLeg;
    public static readonly TimeSpan MaxScreenRefusal = TimeSpan.FromMinutes(10);

    // Cases où la marche a vraiment buté (sans la marge autour) : un tronçon ne doit pas les traverser en ligne droite.
    private readonly HashSet<(int E, int N)> _hits = [];

    // Appelé avant chaque tronçon (LongTripTask : gardes du moteur). null = rien (le geste appelant surveille déjà).
    public Func<CancellationToken, Task>? BetweenLegs { get; init; }

    // Coins à contourner si possible par un trajet sans Avoid (ISkills.AvoidWhenPossible). null = aucun.
    public Func<IReadOnlyList<AvoidSpot>>? AvoidWhenPossible { get; set; }

    public int Legs { get; private set; }

    public int Stucks { get; private set; }

    public int Replans { get; private set; }

    // Cases bloquées apprises : gardées d'un trajet à l'autre tant que l'objet vit (aller et retour).
    public IReadOnlySet<(int E, int N)> Blocked => _blocked;

    // Le savoir-faire du cycle : but nommé, position null = la colonie de dépôt (Riverwood) lue sur le serveur.
    // Le chariot est pris au départ s'il est sorti, et lâché à l'arrivée ; la chèvre doit suivre si elle est sortie.
    public async Task<SkillResult> TravelToAsync(TravelTarget target, CancellationToken token)
    {
        var center = TripDestinations.ClaimCenter(services.Claims, _s.DepotName) ?? _s.DepotFallback;
        (double East, double North)? goal = target.Position is { } p ? (p.ScreenEast, p.ScreenNorth) : center;
        // Chariot déjà lâché à portée du stash (dépôt raté, interrompu ou relancé) : il reste là. Le reprendre est inutile, et impossible
        // quand la chèvre chargée est plus près que lui (Maj+B la monterait) : la nuit finissait là, chariot plein devant le stash.
        if (target.ParkAtStash && (target.Position ?? services.Stash) is { } depot && ParkedAt(world.Cart, depot)
            && (center is not { } c || TripLegs.Dist(c.East, c.North, depot.ScreenEast, depot.ScreenNorth) <= ParkMaxCells)
            && await JoinCartAsync(depot, token).ConfigureAwait(false) is { } joined)
        {
            return joined;
        }
        if (goal is not { } g)
        {
            return SkillResult.Failed($"position de {target.Name} inconnue (colonie « {_s.DepotName} » pas lue sur le serveur)", canRetry: true);
        }
        var withCart = world.Cart is { } cart && Position() is { } me
            && TripLegs.Dist(me.East, me.North, cart.Position.ScreenEast, cart.Position.ScreenNorth) <= _s.CartReach;
        if (world.Cart is not null && !withCart)
        {
            log(LogLevel.Alerte, $"Trajet : chariot sorti mais à plus de {_s.CartReach:0} cases : laissé sur place.");
        }
        var withGoat = services.Goat is not null;
        var result = await RunAsync(new LongTripRequest(g.East, g.North, target.Name, withCart, withGoat) { Avoid = target.Avoid, Arrival = target.Arrival }, token).ConfigureAwait(false);
        if (result.Reason == GameGoneReason)
        {
            return result;
        }
        // Centre de la colonie bloqué ou entouré de bâtiments : le vrai but est le stash, essayé directement.
        if (result.Outcome == SkillOutcome.Failed && target is { ParkAtStash: true, Position: null } && services.Stash is { } direct && Position() is { } at
            && TripLegs.Dist(g.East, g.North, direct.ScreenEast, direct.ScreenNorth) is > 1 and <= ParkMaxCells
            && TripLegs.Dist(at.East, at.North, direct.ScreenEast, direct.ScreenNorth) <= ParkMaxCells)
        {
            log(LogLevel.Alerte, $"Trajet : centre de {target.Name} pas atteint ({result.Reason}) : essai droit vers le stash.");
            result = await RunAsync(new LongTripRequest(direct.ScreenEast, direct.ScreenNorth, "Settlement Stash", withCart, withGoat) { Avoid = target.Avoid }, token).ConfigureAwait(false);
        }
        // Chariot lâché près du stash mais trop loin pour le vider, et impossible à reprendre (chèvre chargée plus près que lui) : aller au
        // stash à pied. La chèvre et le sac y sont vidés ; vide, elle ne gêne plus et le chariot est rapproché à l'essai suivant.
        if (result.Outcome == SkillOutcome.Failed && target.ParkAtStash && withCart && withGoat && world.Cart is { Held: false } left
            && (target.Position ?? services.Stash) is { } onFoot && left.Position.ScreenDistanceTo(onFoot) <= Deposit.SettlementStash.CartFetchCases)
        {
            log(LogLevel.Alerte, $"Trajet : chariot pas repris ({result.Reason}) : au stash à pied, pour vider d'abord la chèvre et le sac.");
            return await RunAsync(new LongTripRequest(onFoot.ScreenEast, onFoot.ScreenNorth, "Settlement Stash, à pied", false, withGoat), token).ConfigureAwait(false);
        }
        // Avec la chèvre, le chariot reste tiré pendant la coupe : lâché à côté d'elle chargée, Maj+B la monterait. Lâché au stash seulement.
        if (result.IsOk && withCart && world.Cart is { Held: true } && (target.ParkAtStash || !withGoat))
        {
            return await ParkAsync(target.ParkAtStash ? target.Position ?? services.Stash : null, withGoat, token).ConfigureAwait(false) ?? result;
        }
        return result;
    }

    // Simulateur du 22/12 (graines dur 3012, réaliste 3033) : le trajet s'arrête à 3 cases du but, le chariot est derrière ; au stash, sa
    // fenêtre ne sert plus au-delà de 10 petites cases. Distance vérifiée AVANT de lâcher : trop loin, le chariot est tiré plus près.
    // Vérifiée encore après : trop loin, il est repris une fois. Passage bloqué (graine essai 4116) : essai par les autres côtés du
    // stash, une seule fois chacun. Pas mieux possible : lâché là, le dépôt jugera (et le cycle réessaiera).
    // null = fini ; sinon l'arrêt de sécurité.
    public const double ParkReach = Deposit.SettlementStash.VehicleReach - 2;

    public static readonly TimeSpan ParkTime = TimeSpan.FromSeconds(60);

    // Autres côtés du stash : à cette distance de son centre (cases de l'écran), à ces angles du côté bloqué ; temps donné à tous
    // ensemble, puis au retour à la place d'avant ; SidesMax = le tout, prise et lâcher du chariot compris.
    private const double SideCells = 2;
    private static readonly double[] SideAngles = [Math.PI / 2, -Math.PI / 2, Math.PI];
    public static readonly TimeSpan SideTime = TimeSpan.FromSeconds(90);
    public static readonly TimeSpan SidesMax = TimeSpan.FromSeconds(210);

    // Stash plus loin que cela (cases de l'écran) : ce n'est pas celui de la colonie d'arrivée.
    public const double ParkMaxCells = 150;

    private async Task<SkillResult?> ParkAsync(ServerPosition? stash, bool withGoat, CancellationToken token)
    {
        if (stash is { } far && Position() is { } me && TripLegs.Dist(me.East, me.North, far.ScreenEast, far.ScreenNorth) > ParkMaxCells)
        {
            log(LogLevel.Alerte, "Trajet : le stash lu est loin de l'arrivée ; chariot lâché ici.");
            stash = null;
        }
        // Temps donné au rapprochement : le trajet est déjà réussi, il ne doit pas être annulé par son propre délai, chariot en main.
        var until = world.Now + ParkTime + TimeSpan.FromSeconds(stash is { } p && Position() is { } at ? 3 * TripLegs.Dist(at.East, at.North, p.ScreenEast, p.ScreenNorth) : 0);
        var blocked = false;
        double Away() => stash is { } s && world.Cart is { } c ? Deposit.SettlementStash.GameDistance(c.Position, s) : 0;
        for (var round = 1; ; round++)
        {
            foreach (var arrival in new[] { 2.0, 1.0 })
            {
                if (blocked || Away() <= ParkReach)
                {
                    break;
                }
                log(LogLevel.Info, $"Trajet : chariot à {Away():0.0} petites cases du stash ({ParkReach:0} au plus) : tiré plus près.");
                var closer = await RunAsync(new LongTripRequest(stash!.Value.ScreenEast, stash.Value.ScreenNorth, "Settlement Stash", true, withGoat) { Arrival = arrival, Until = until }, token).ConfigureAwait(false);
                if (closer.Outcome == SkillOutcome.Halted)
                {
                    return closer;
                }
                if (!closer.IsOk)
                {
                    log(LogLevel.Alerte, $"Trajet : chariot pas rapproché davantage ({closer.Reason}).");
                    blocked = true;
                }
            }
            var (halt, held) = await DropAsync(token).ConfigureAwait(false);
            if (halt is not null || held)
            {
                return halt;
            }
            if (Away() <= Deposit.SettlementStash.VehicleReach)
            {
                return null;
            }
            log(LogLevel.Alerte, $"Trajet : chariot lâché à {Away():0.0} petites cases du stash, trop loin pour le vider{(round == 1 && !blocked ? " : repris" : "")}.");
            if (blocked && stash is { } s)
            {
                return await SidesAsync(s, Away, withGoat, token).ConfigureAwait(false);
            }
            if (round == 2 || world.Now >= until)
            {
                return null;
            }
        }
    }

    // Chariot lâché : Halt = arrêt de sécurité ; Held = pas lâché (dit au journal).
    private async Task<(SkillResult? Halt, bool Held)> DropAsync(CancellationToken token)
    {
        if (world.Cart is not { Held: true })
        {
            return (null, false);
        }
        var drop = await services.DropCartAsync(token).ConfigureAwait(false);
        if (drop.Outcome == SkillOutcome.Halted)
        {
            return (drop, true);
        }
        if (!drop.IsOk)
        {
            log(LogLevel.Alerte, $"Trajet : arrivé, mais chariot pas lâché ({drop.Reason}).");
        }
        return (null, !drop.IsOk);
    }

    // Chariot lâché hors de portée, passage bloqué : il est repris et tiré vers les autres côtés du stash. Jamais plus loin à la fin
    // qu'au début : sinon retour à la place de départ. null = fini (chariot lâché) ; sinon l'arrêt de sécurité.
    private async Task<SkillResult?> SidesAsync(ServerPosition s, Func<double> away, bool withGoat, CancellationToken token)
    {
        if (Position() is not { } spot)
        {
            return null;
        }
        var before = away();
        var until = world.Now + SideTime;
        var from = Math.Atan2(spot.North - s.ScreenNorth, spot.East - s.ScreenEast);
        async Task<SkillResult?> Pull(double east, double north, string label, DateTimeOffset end)
        {
            var r = await RunAsync(new LongTripRequest(east, north, label, true, withGoat) { Arrival = 1.0, Until = end }, token).ConfigureAwait(false);
            if (!r.IsOk && r.Outcome != SkillOutcome.Halted)
            {
                log(LogLevel.Alerte, $"Trajet : {label} pas atteint ({r.Reason}).");
            }
            return r.Outcome == SkillOutcome.Halted ? r : null;
        }
        foreach (var angle in SideAngles)
        {
            if (away() <= ParkReach || world.Now >= until)
            {
                break;
            }
            log(LogLevel.Info, $"Trajet : chariot à {away():0.0} petites cases du stash : essai par un autre côté.");
            if (await Pull(s.ScreenEast + SideCells * Math.Cos(from + angle), s.ScreenNorth + SideCells * Math.Sin(from + angle),
                "un autre côté du Settlement Stash", until).ConfigureAwait(false) is { } halted)
            {
                return halted;
            }
        }
        if (away() > before + 0.5)
        {
            log(LogLevel.Info, $"Trajet : aucun autre côté ne passe, chariot plus loin ({away():0.0} petites cases) : retour à la place d'avant.");
            if (await Pull(spot.East, spot.North, "la place d'avant", world.Now + SideTime).ConfigureAwait(false) is { } halted)
            {
                return halted;
            }
        }
        var (halt, _) = await DropAsync(token).ConfigureAwait(false);
        log(away() <= Deposit.SettlementStash.VehicleReach ? LogLevel.Info : LogLevel.Alerte, $"Trajet : chariot finalement à {away():0.0} petites cases du stash.");
        return halt;
    }

    // Chariot sorti, lâché, et assez près du stash pour y être vidé.
    public static bool ParkedAt(CartInfo? cart, ServerPosition stash) =>
        cart is { Held: false } c && Deposit.SettlementStash.GameDistance(c.Position, stash) <= Deposit.SettlementStash.VehicleReach;

    // Le personnage est à portée du chariot et du stash : le dépôt peut commencer d'ici.
    public static bool ReadyToDeposit(CartInfo cart, ServerPosition stash, ServerPosition me) =>
        Deposit.SettlementStash.GameDistance(cart.Position, me) <= Deposit.SettlementStash.VehicleReach && me.DistanceTo(stash) <= Deposit.DepositProcedure.ArrivedTiles;

    // Places à pied près du chariot garé, à côté de lui (sa case est prise) et du côté du stash où il est (petites cases du serveur) :
    // en s'y arrêtant à JoinArrival case près, le personnage est à portée des deux.
    private const double JoinRadius = 7;
    private const double JoinSide = 3;
    public const double JoinArrival = 1.2;

    public static IReadOnlyList<ServerPosition> JoinSpots(ServerPosition cart, ServerPosition stash)
    {
        var (dx, dz) = (cart.X - stash.X, cart.Z - stash.Z);
        var r = Math.Sqrt(dx * dx + dz * dz);
        var (ux, uz) = r < 0.01 ? (1.0, 0.0) : (dx / r, dz / r);
        var along = Math.Min(r, JoinRadius);
        return [.. new[] { JoinSide, -JoinSide }.Select(side => new ServerPosition(stash.X + ux * along - uz * side, stash.Z + uz * along + ux * side))];
    }

    // Rejoindre à pied le chariot garé près du stash. null : pas possible, trajet ordinaire (chariot repris).
    private async Task<SkillResult?> JoinCartAsync(ServerPosition stash, CancellationToken token)
    {
        if (world.Cart is not { } cart || world.Snapshot?.Position is not { } me)
        {
            return null;
        }
        if (ReadyToDeposit(cart, stash, me))
        {
            log(LogLevel.Info, "Trajet : déjà au stash, chariot garé à portée : il reste là.");
            return SkillResult.Ok();
        }
        log(LogLevel.Info, "Trajet : chariot déjà garé à portée du stash : rejoint à pied, sans le reprendre.");
        foreach (var spot in JoinSpots(cart.Position, stash))
        {
            var walk = await RunAsync(new LongTripRequest(spot.ScreenEast, spot.ScreenNorth, "le chariot garé au stash", false, services.Goat is not null) { Arrival = JoinArrival }, token).ConfigureAwait(false);
            if (walk.Outcome == SkillOutcome.Halted)
            {
                return walk;
            }
            // Positions relues : « arrivé au plus près » peut être hors de portée.
            if (world.Cart is { } there && world.Snapshot?.Position is { } now && ReadyToDeposit(there, stash, now))
            {
                return SkillResult.Ok();
            }
            log(LogLevel.Alerte, $"Trajet : chariot garé pas rejoint ({walk.Reason ?? "arrivé, mais pas à portée du chariot et du stash"}).");
        }
        return null;
    }

    // Marge ajoutée au rayon d'un coin dangereux ; au moins une case même si le départ ou le but est tout près du coin.
    public const double AvoidMargin = 3;
    private const double AvoidEdge = 0.75;
    // Coût d'une case du coin où se trouve le bot : il en sort par le plus court.
    private const double AvoidExitCost = 20;

    // Relecture du 22/12 : le chemin contourne lui-même les coins dangereux, comme l'eau profonde (jamais y entrer ; chemin et
    // tronçons en ligne droite), pour qu'une falaise ou un lac ne le ramène pas dedans. Départ dans un coin (le bot vient d'y être
    // attaqué) : il sort d'abord par le plus court, en tenant compte du vrai relief, sans aller vers le centre ; une fois dehors,
    // il n'y rentre plus.
    private sealed class Avoidance
    {
        private readonly List<(double East, double North, double Radius)> _closed = [];
        private readonly List<(double East, double North, double Radius)> _leaving = [];

        public Avoidance(LongTripRequest request, (double East, double North) here)
        {
            foreach (var a in request.Avoid ?? [])
            {
                var (e, n) = (a.At.ScreenEast, a.At.ScreenNorth);
                var start = TripLegs.Dist(here.East, here.North, e, n);
                var full = Math.Max(a.Radius + AvoidEdge, Math.Min(a.Radius + AvoidMargin, TripLegs.Dist(request.East, request.North, e, n) - 2));
                if (start > a.Radius)
                {
                    _closed.Add((e, n, Math.Max(a.Radius + AvoidEdge, Math.Min(full, start - 2))));
                    continue;
                }
                _closed.Add((e, n, start - 2));
                _leaving.Add((e, n, full));
            }
        }

        public bool Leaving => _leaving.Count > 0;

        private static bool In(List<(double East, double North, double Radius)> spots, (int E, int N) c) =>
            TripLegs.Center(c) is var (e, n) && spots.Any(a => TripLegs.Dist(e, n, a.East, a.North) <= a.Radius);

        // Case de départ : toujours le vrai relief.
        public Func<int, int, (short Elevation, short Water)?> Cells(Func<int, int, (short Elevation, short Water)?> cell, (int E, int N) from) =>
            _closed.Count == 0 ? cell : (e, n) => (e, n) != from && In(_closed, (e, n)) ? ((short)0, (short)1000) : cell(e, n);

        public bool Closed((int E, int N) c) => In(_closed, c);

        public Func<(int E, int N), double>? Cost => Leaving ? c => In(_leaving, c) ? AvoidExitCost : 0 : null;

        // Dans un coin : seulement le début du chemin, jusqu'à la première case dehors (sinon la ligne droite couperait dans le coin).
        public IReadOnlyList<(int E, int N)> Exit(IReadOnlyList<(int E, int N)> path)
        {
            var i = Leaving ? path.ToList().FindIndex(c => !In(_leaving, c)) : -1;
            return i < 0 ? path : path.Take(i + 1).ToList();
        }
    }

    // Contournement souple (retour au stash, reprise du chariot) : une case d'un coin coûte SoftCost pas de plus, sans être fermée.
    // Le chemin fait donc un détour raisonnable (130 pas au plus pour un coin entier), et passe au plus court sinon : chariot, stash
    // ou seul passage dans le coin. Jamais un refus.
    private const double SoftCost = 4;

    private static Func<(int E, int N), double>? SoftCosts(IReadOnlyList<AvoidSpot> spots) =>
        spots.Count == 0 ? null : c => InSpot(spots, c) ? SoftCost : 0;

    private static bool InSpot(IReadOnlyList<AvoidSpot> spots, (int E, int N) c) =>
        spots.Any(a => TripLegs.Dist(TripLegs.Center(c).East, TripLegs.Center(c).North, a.At.ScreenEast, a.At.ScreenNorth) <= a.Radius + AvoidMargin);

    // Tronçon qui ne coupe pas dans un coin que le chemin contourne : seulement le début du chemin hors des coins, coins fermés.
    // Le chemin y entre tout de suite, ou rien de vérifiable ainsi : null, et le tronçon normal est pris.
    private TripLegs.Leg? SoftLeg(IReadOnlyList<AvoidSpot> spots, IReadOnlyList<(int E, int N)> path, (double East, double North) here,
        (int E, int N) from, Func<int, int, (short Elevation, short Water)?> cell)
    {
        if (spots.Count == 0)
        {
            return null;
        }
        if (InSpot(spots, from))
        {
            // Dans un coin : jusqu'à la première case dehors.
            var exit = path.ToList().FindIndex(c => !InSpot(spots, c));
            return exit < 0 ? null : TripLegs.Next(path.Take(exit + 1).ToList(), here.East, here.North, cell, _s.MaxLeg, _hits);
        }
        var clear = path.TakeWhile(c => c == from || !InSpot(spots, c)).ToList();
        return TripLegs.Next(clear, here.East, here.North, (e, n) => (e, n) != from && InSpot(spots, (e, n)) ? ((short)0, (short)1000) : cell(e, n),
            _s.MaxLeg, _hits);
    }

    private const double OkProgress = 0.5;

    public async Task<SkillResult> RunAsync(LongTripRequest request, CancellationToken token)
    {
        if (Position() is not { } start)
        {
            return SkillResult.Failed("position du personnage inconnue (serveur pas lu)", canRetry: true);
        }
        var total = TripLegs.Dist(start.East, start.North, request.East, request.North);
        if (total > _s.MaxTripCells)
        {
            return SkillResult.Failed($"but trop loin ({total:0} cases, {_s.MaxTripCells:0} au plus) : destination à vérifier", canRetry: false);
        }
        log(LogLevel.Info, $"Trajet vers {request.Label} (N {request.North:0}, E {request.East:0}) : {total:0} cases à vol d'oiseau" +
            $"{(request.WithCart ? ", avec le chariot" : "")}{(request.WithGoat ? ", avec la chèvre" : "")}.");
        if (await CheckConvoyAsync(request, true, token).ConfigureAwait(false) is { } notReady)
        {
            return notReady;
        }
        if (Cutting())
        {
            log(LogLevel.Info, "Trajet : coupe en cours au départ ; le premier pas doit l'arrêter (contrôlé après le départ).");
        }
        _stillFor = TimeSpan.Zero;
        _refusedOnTrip = TimeSpan.Zero;
        var departed = false;
        var nudges = 0;
        var deadline = request.Until ?? world.Now + _s.TripBudget(total);
        var limit = deadline - world.Now;
        var stuckInARow = 0;
        var stucksBefore = Stucks;
        var terrainWaits = 0;
        // Relecture du 22/12 : le détour a mené dans un endroit sans tronçon possible : fin du trajet sans contourner.
        var softOff = false;
        // 24/12 : cases déjà prises pour un dégagement (jamais deux fois la même : pas d'aller et retour) ; tronçons jamais partis.
        var cleared = new HashSet<(int E, int N)>();
        var notSent = new HashSet<(int E, int N)>();
        while (true)
        {
            token.ThrowIfCancellationRequested();
            // Relecture : en tête de boucle, avant les attentes du relief (jeu fermé : rien à attendre).
            if (services.GameGone())
            {
                return GameGoneResult();
            }
            if (BetweenLegs is { } check)
            {
                await check(token).ConfigureAwait(false);
            }
            if (Position() is not { } here)
            {
                return SkillResult.Failed("position du personnage perdue en route", canRetry: true);
            }
            var left = TripLegs.Dist(here.East, here.North, request.East, request.North);
            if (left <= (request.Arrival ?? _s.ArrivalCells))
            {
                log(LogLevel.Info, $"Trajet : arrivé à {request.Label} ({left:0.0} case du but, {Legs} tronçon(s), {Stucks} blocage(s)).");
                return SkillResult.Ok();
            }
            // 24/12 : le temps où l'écran refusait les gestes (10 min au plus) ne compte pas dans le budget du trajet ; une heure limite
            // donnée par l'appelant (request.Until) reste ferme.
            if (world.Now > deadline + (request.Until is null ? _refusedOnTrip : TimeSpan.Zero))
            {
                return SkillResult.Failed($"trajet trop long (plus de {limit.TotalMinutes:0} min), {left:0} cases restantes", canRetry: true);
            }

            var from = HexPathfinder.CellOf(here.East, here.North);
            var avoid = new Avoidance(request, here);
            var cell = avoid.Cells(services.Terrain(here.East, here.North, Math.Min(left + 40, _s.MaxTripCells + 40)), from);
            var to = HexPathfinder.CellOf(request.East, request.North);
            var soft = request.Avoid is null && !softOff ? AvoidWhenPossible?.Invoke() ?? [] : [];
            var options = new HexPathOptions
            {
                WithCart = request.WithCart,
                Blocked = _blocked,
                ExtraCost = avoid.Cost ?? SoftCosts(soft),
                // 1 pas : la case visée est alors à moins de ArrivalCells du but, position dans la case comprise.
                GoalTolerance = 1,
            };
            var path = HexPathfinder.Find(from, to, cell, options);
            if (!path.Found && path.Refusal is not null && soft.Count > 0)
            {
                // Le détour élargit la recherche, qui a une limite : sans lui, le chemin d'avant.
                soft = [];
                options = options with { ExtraCost = null };
                path = HexPathfinder.Find(from, to, cell, options);
            }
            if (!path.Found && path.Refusal is null)
            {
                // À 1 pas de la case du but mais à plus de ArrivalCells (rare : position au bord de la case) : arrivé au plus près.
                log(LogLevel.Info, $"Trajet : à côté de la case du but ({left:0.0} cases), arrivé au plus près.");
                return SkillResult.Ok();
            }
            while (!path.Found && _blocked.Count > 0)
            {
                log(LogLevel.Info, $"Trajet : {path.Refusal} ; {Forget()}, nouvel essai.");
                path = HexPathfinder.Find(from, to, cell, options);
            }
            if (!path.Found)
            {
                return SkillResult.Failed($"{NoPath} {request.Label} : {path.Refusal}", canRetry: true);
            }
            if (Legs + Stucks > 0)
            {
                Replans++;
            }
            else if (request.Until is null && _s.TripBudget(path.Cells.Count) is var needed && needed > limit)
            {
                // 27/12 : un arbre à 37 cases peut demander 138 pas (falaise à contourner) : le temps suit le chemin, pas le vol d'oiseau.
                deadline += needed - limit;
                limit = needed;
            }
            var next = SoftLeg(soft, path.Cells, here, from, cell) ?? TripLegs.Next(avoid.Exit(path.Cells), here.East, here.North, cell, _s.MaxLeg, _hits);
            // 27/12 : le jeu trouve lui-même son chemin : le point le plus avancé qu'il atteint en un clic sur la grande carte remplace
            // la ligne droite dès qu'il va plus loin sur le chemin (sortie d'un coin dangereux, garage précis du chariot, deux
            // ratés de suite : ligne droite seulement, comme avant).
            if (!avoid.Leaving && !InSpot(soft, from) && request.Arrival is null && stuckInARow < 2)
            {
                var raw = services.Terrain(here.East, here.North, GameWalk.MaxLeg * 2);
                Func<(int E, int N), bool>? danger = request.Avoid is null && soft.Count == 0 ? null : c => avoid.Closed(c) || InSpot(soft, c);
                next = GameWalk.Next(path.Cells, here.East, here.North, raw, request.WithCart, next?.PathIndex ?? -1, danger, _hits.Contains) ?? next;
            }
            if (next is null && soft.Count > 0)
            {
                softOff = true;
                continue;
            }
            if (next is null)
            {
                // Aucun point du chemin joignable en ligne droite. Relief pas lu autour : on attend qu'il arrive, sans compter de blocage.
                // Relief déjà lu (essai du 24/12 : 30 s d'attente pour rien) : attendre ne change rien, autre premier tronçon tout de suite.
                var missing = TripLegs.Missing(path.Cells, here.East, here.North, cell, _s.MaxLeg);
                if (terrainWaits == 0)
                {
                    log(LogLevel.Info, $"Trajet : aucun point du chemin ({path.Cells.Count} pas) joignable en ligne droite : " +
                        $"{TripLegs.WhyNone(path.Cells, here.East, here.North, cell, _s.MaxLeg, _hits)}.");
                    log(LogLevel.Detail, $"Trajet : relief lu autour ({TripLegs.Heights(here.East, here.North, cell)}).");
                }
                if (missing > 0 && terrainWaits < _s.MaxTerrainWaits)
                {
                    terrainWaits++;
                    if (terrainWaits != ForgetBlockedAfter || !ForgetBlocked())
                    {
                        log(LogLevel.Detail, $"Trajet : aucun tronçon vérifiable en ligne droite, attente du relief ({terrainWaits}/{_s.MaxTerrainWaits}).");
                        await wait(_s.TerrainWait, token).ConfigureAwait(false);
                    }
                    continue;
                }
                next = cleared.Count < _s.MaxClears ? TripLegs.Clear(to, here.East, here.North, cell, options, _s.MaxLeg, _hits, cleared) : null;
                if (next is null)
                {
                    if (ForgetBlocked())
                    {
                        continue;
                    }
                    return SkillResult.Failed($"{NoLeg} {request.Label} près de N {here.North:0}, E {here.East:0} " +
                        $"({(missing > 0 ? "relief pas lu" : "relief lu, passage trop étroit")})", canRetry: true);
                }
                cleared.Add(HexPathfinder.CellOf(next.East, next.North));
                // Sorti de l'endroit sans tronçon : les coins dangereux sont de nouveau contournés (relecture du 24/12).
                softOff = false;
                log(LogLevel.Info, $"Trajet : dégagement par N {next.North:0}, E {next.East:0}, d'où le chemin est joignable.");
            }
            terrainWaits = 0;
            var legLength = TripLegs.Dist(here.East, here.North, next.East, next.North);
            var legSteps = Math.Max(legLength, next.Route?.Count ?? 0);
            log(LogLevel.Info, $"Tronçon {Legs + Stucks + 1} vers {request.Label} : N {next.North:0}, E {next.East:0} ({legLength:0} cases, {left:0} restantes ; {(next.Route is { } route ? $"un clic, le jeu fait le détour en {route.Count} pas ; " : "")}" +
                $"chemin {path.Cells.Count} pas, {path.UnknownCells} au relief inconnu, {path.ShallowCells} en eau peu profonde).");
            var legStart = world.Now;
            var (result, moved) = await LegAsync(next.East, next.North, request.Until is { } end && end - world.Now < _s.LegTimeout(legSteps) ? end - world.Now : _s.LegTimeout(legSteps), _s.StillLimit, token).ConfigureAwait(false);
            if (result.Outcome == SkillOutcome.Halted)
            {
                return result;
            }
            if (services.GameGone())
            {
                return GameGoneResult();
            }
            if (Position() is not { } after)
            {
                return SkillResult.Failed("position du personnage perdue en route", canRetry: true);
            }
            var screenOnly = !moved && result.NotSent && (_refusedInLeg > TimeSpan.Zero || _screenInLeg);
            _refusedOnTrip += _refusedInLeg;
            _stillFor = moved ? TimeSpan.Zero : _stillFor + (world.Now - legStart - _refusedInLeg is var still && still > TimeSpan.Zero ? still : TimeSpan.Zero);
            if (moved && !departed)
            {
                departed = true;
                if (Cutting())
                {
                    // Le déplacement interrompt la récolte dans le jeu : une coupe encore lue est une lecture en retard ou
                    // une anomalie, notée au journal (le trajet continue, le personnage avance).
                    log(LogLevel.Alerte, "Trajet : le personnage bouge mais le serveur montre encore une coupe en cours.");
                }
            }
            if (_stillFor >= _s.StillLimit)
            {
                // Marche figée : départ par une case voisine, sinon échec clair (et la coupe ne doit pas continuer sur place).
                log(LogLevel.Alerte, $"Trajet : personnage immobile depuis {_stillFor.TotalSeconds:0} s (N {after.North:0}, E {after.East:0}) ; départ par une case voisine.");
                var nudge = ++nudges > _s.MaxNudges
                    ? SkillResult.Failed($"déjà {_s.MaxNudges} départ(s) par une case voisine sur ce trajet", canRetry: false)
                    : await NudgeAsync(after, cell, token).ConfigureAwait(false);
                if (nudge is { Outcome: SkillOutcome.Halted })
                {
                    return nudge;
                }
                if (nudge is not null)
                {
                    var cut = Cutting() ? " ; le serveur montre la coupe encore en cours (départ jamais pris)" : "";
                    return SkillResult.Failed($"marche figée : le personnage ne bouge plus depuis {_stillFor.TotalSeconds:0} s près de N {after.North:0}, E {after.East:0} ({nudge.Reason}){cut}", canRetry: true);
                }
                _stillFor = TimeSpan.Zero;
                departed = true;
                continue;
            }
            var gained = left - TripLegs.Dist(after.East, after.North, request.East, request.North);
            // Avancée vers le point du tronçon (un détour peut ne pas rapprocher du but) : un tronçon « Ok » sans avancée
            // compte comme un blocage (la fenêtre dit Ok quand elle s'arrête à 3 cases de la cible).
            var legGain = legLength - TripLegs.Dist(after.East, after.North, next.East, next.North);
            // 27/12 (essai de Julien) : clic au sol raccourci, marche réussie de 0,7 case sur 1,3 : c'est une avancée, pas un obstacle.
            if (legGain >= Math.Min(result.Outcome == SkillOutcome.Ok ? OkProgress : _s.MinProgress, legLength / 2))
            {
                stuckInARow = 0;
                Legs++;
            }
            else if (screenOnly && _refusedOnTrip < MaxScreenRefusal)
            {
                // 24/12 : tronçon jamais parti parce que l'écran refusait les gestes : ni blocage, ni case en cause ; on attend l'écran.
                log(LogLevel.Info, $"Trajet : tronçon pas parti, l'écran refuse les gestes ({result.Reason}) ; nouvel essai.");
            }
            else
            {
                stuckInARow++;
                Stucks++;
                // Seules les cases au relief connu sont marquées : sur du relief inconnu, il manquait peut-être seulement le relief.
                // Geste jamais parti (24/12 : le personnage marchait encore) : aucune case n'est en cause ; la deuxième fois au même
                // endroit, comme un blocage, pour essayer ailleurs.
                // Marche dite réussie sans avancer : pareil (27/12 : 17 cases marquées à tort en 3 essais, demi-tour devant la falaise).
                var free = (result.NotSent || result.Outcome == SkillOutcome.Ok) && notSent.Add(HexPathfinder.CellOf(next.East, next.North));
                var newly = free ? 0 : MarkBlocked(after, next, cell);
                log(LogLevel.Alerte, $"Trajet : tronçon raté ({result.Reason ?? "pas arrivé"}), {gained:0.0} case gagnée, {newly} case(s) marquée(s) bloquée(s) ; chemin recalculé.");
                if (Stucks - stucksBefore >= _s.MaxStucksTotal)
                {
                    return SkillResult.Failed($"bloqué {_s.MaxStucksTotal} fois sur ce trajet, dernière fois près de N {after.North:0}, E {after.East:0} ({left:0} cases de {request.Label})", canRetry: true);
                }
                if (stuckInARow >= (request.Arrival is null ? _s.MaxStuckInARow : 2))
                {
                    return SkillResult.Failed($"bloqué {stuckInARow} {StuckInARow} N {after.North:0}, E {after.East:0} ({left:0} cases de {request.Label})", canRetry: true);
                }
            }
            if (result.NotSent)
            {
                await wait(_s.NotSentWait, token).ConfigureAwait(false);
                if (screenOnly)
                {
                    // Attente comptée dans le temps d'écran : un écran qui refuse tout de suite épuise aussi les 10 min.
                    _refusedOnTrip += _s.NotSentWait;
                }
            }
            if (await CheckConvoyAsync(request, false, token).ConfigureAwait(false) is { } lost)
            {
                return lost;
            }
        }
    }

    // Cases apprises oubliées : l'obstacle a pu partir, sinon il sera réappris (simulateur 22/12 : elles pouvaient fermer chaque ligne
    // droite tout autour du personnage). Faux : rien à oublier.
    private bool ForgetBlocked()
    {
        if (_hits.Count == 0)
        {
            return false;
        }
        log(LogLevel.Info, $"Trajet : {Forget()}, aucun tronçon possible sinon.");
        return true;
    }

    // Tests corsés 24/12 (dur 74021, 74035) : tout oublier faisait rebuter, au passage suivant, contre les mêmes obstacles (jusqu'à 70
    // fois la nuit au même endroit). D'abord seules les bordures sont oubliées (cases voisines marquées par prudence, qui pouvaient
    // fermer un passage étroit) : les cases où la marche a vraiment buté restent connues. Tout n'est oublié que si cela ne suffit pas.
    private string Forget()
    {
        var edges = _blocked.Count(c => !_hits.Contains(c));
        if (edges > 0)
        {
            _blocked.RemoveWhere(c => !_hits.Contains(c));
            return $"{edges} case(s) bloquée(s) en bordure oubliée(s), {_blocked.Count} gardée(s)";
        }
        var all = _blocked.Count;
        _blocked.Clear();
        _hits.Clear();
        return $"{all} case(s) bloquée(s) oubliée(s)";
    }

    // Un tronçon avec son délai : au-delà, son jeton est annulé et il compte comme raté. Moved : le personnage a bougé
    // d'au moins StillMove case pendant le tronçon. Immobile pendant stillLimit : la marche est annulée (marche figée).
    private async Task<(SkillResult Result, bool Moved)> LegAsync(double east, double north, TimeSpan timeout, TimeSpan stillLimit, CancellationToken token)
    {
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(token);
        var started = world.Now;
        var limit = started + timeout;
        var origin = Position();
        var moved = false;
        var frozen = false;
        var timedOut = false;
        // Immobile compté seulement quand l'écran permet les gestes (24/12).
        var stillSince = started;
        _refusedInLeg = TimeSpan.Zero;
        _screenInLeg = false;
        var lastPoll = started;
        // Origine relue si la position n'était pas lue au départ du tronçon (sinon tout tronçon serait « figé »).
        bool Moved() => moved |= (origin ??= Position()) is { } o && Position() is { } p && TripLegs.Dist(o.East, o.North, p.East, p.North) >= _s.StillMove;
        // 24/12 (test intermittent de la v0.5.25) : l'écran lu au départ et à la fin du tronçon, pas seulement entre deux relectures.
        // Un geste refusé tout de suite (avant la première relecture) ne laissait aucun temps « refusé » : le tronçon passait pour
        // un blocage, et ses secondes pour une marche figée.
        var refusedAtStart = services.GesturesRefused() is not null;
        var walking = services.WalkLegAsync(east, north, cts.Token);
        while (!walking.IsCompleted)
        {
            // Jeton annulé : on annule la marche et on sort (sinon la boucle tournerait à vide, relecture du 21/12).
            if (token.IsCancellationRequested || world.Now > limit)
            {
                timedOut = true;
                cts.Cancel();
                break;
            }
            if (services.GesturesRefused() is not null && _refusedOnTrip + _refusedInLeg < MaxScreenRefusal)
            {
                _refusedInLeg += world.Now - lastPoll;
                stillSince = world.Now;
                limit += world.Now - lastPoll;
            }
            lastPoll = world.Now;
            // Jeu planté en pleine marche : le personnage s'arrête, inutile d'attendre la marche figée ou le délai du tronçon.
            if (services.GameGone())
            {
                cts.Cancel();
                break;
            }
            if (!Moved() && world.Now - stillSince >= stillLimit)
            {
                frozen = true;
                cts.Cancel();
                break;
            }
            try
            {
                await Task.WhenAny(walking, wait(_s.Poll, token)).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                break;
            }
        }
        SkillResult result;
        try
        {
            result = await walking.ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (!token.IsCancellationRequested)
        {
            result = frozen
                ? SkillResult.Failed($"immobile depuis {stillLimit.TotalSeconds:0} s : marche annulée", canRetry: true)
                // Pas bougé du tout : le geste n'est jamais parti (limite de gestes par minute, carte lente), aucune case n'est en cause.
                : SkillResult.Failed($"tronçon trop long (plus de {timeout.TotalSeconds:0} s)", canRetry: true) with { NotSent = !Moved() };
        }
        // Geste jamais parti, personnage immobile, écran qui refusait au départ ou à la fin : tout le tronçon est du temps d'écran
        // (dans la limite de MaxScreenRefusal sur le trajet), quel que soit le moment des relectures.
        var room = MaxScreenRefusal - _refusedOnTrip;
        // Tronçon arrêté par son délai : le geste a pu partir (mur), seul le temps relu comme refusé compte (relecture PR 97).
        if (result.NotSent && !Moved() && !frozen && !timedOut && room > TimeSpan.Zero
            && (refusedAtStart || _refusedInLeg > TimeSpan.Zero || services.GesturesRefused() is not null))
        {
            _screenInLeg = true;
            var whole = world.Now - started;
            _refusedInLeg = whole < room ? whole : room;
        }
        return (result, Moved());
    }

    // Trajet arrêté parce que le jeu n'est plus là : échec durable, rien n'est parti (CycleRestart : cause « jeu fermé »).
    private SkillResult GameGoneResult()
    {
        log(LogLevel.Alerte, "Trajet : jeu fermé (planté ?) pendant le trajet ; arrêt du trajet sans marquer de case, relance du jeu.");
        return SkillResult.Failed(GameGoneReason, canRetry: false) with { NotSent = true };
    }

    // Départ par une case voisine (à 2 pas, relief connu, ligne droite permise, pas bloquée) : 2 essais.
    // null = il a bougé ; Halted = arrêt de sécurité ; Failed = rien ne bouge.
    private async Task<SkillResult?> NudgeAsync((double East, double North) at, Func<int, int, (short Elevation, short Water)?> cell, CancellationToken token)
    {
        var here = HexPathfinder.CellOf(at.East, at.North);
        var candidates = HexPathfinder.Neighbors(here.E, here.N)
            .SelectMany(c => HexPathfinder.Neighbors(c.E, c.N))
            .Distinct()
            .Where(c => HexPathfinder.Distance(here, c) == 2 && !_blocked.Contains(c) && !_hits.Contains(c) && cell(c.E, c.N) is not null)
            .Select(c => TripLegs.Center(c))
            .Where(c => PathCheck.CheckLeg(at.East, at.North, c.East, c.North, cell).Allowed)
            .Take(2)
            .ToList();
        if (candidates.Count == 0)
        {
            log(LogLevel.Alerte, "Trajet : aucune case voisine praticable pour repartir.");
            return SkillResult.Failed("aucune case voisine praticable", canRetry: false);
        }
        foreach (var (e, n) in candidates)
        {
            token.ThrowIfCancellationRequested();
            log(LogLevel.Info, $"Trajet : départ par la case voisine N {n:0}, E {e:0}.");
            var (result, moved) = await LegAsync(e, n, _s.NudgeStill + TimeSpan.FromSeconds(10), _s.NudgeStill, token).ConfigureAwait(false);
            if (result.Outcome == SkillOutcome.Halted)
            {
                return result;
            }
            if (moved)
            {
                log(LogLevel.Info, "Trajet : reparti par la case voisine.");
                return null;
            }
        }
        return SkillResult.Failed("immobile même par une case voisine", canRetry: false);
    }

    // Le serveur montre-t-il une récolte en cours ?
    private bool Cutting() => world.Snapshot?.Action?.Type == "Extract";

    // Chariot tiré et chèvre près du joueur ? null = oui ; sinon le résultat d'échec.
    private async Task<SkillResult?> CheckConvoyAsync(LongTripRequest request, bool before, CancellationToken token)
    {
        var when = before ? "au départ" : "en route";
        if (request.WithCart && world.Cart is not { Held: true })
        {
            var what = world.Cart is null ? "aucun chariot sorti" : "chariot pas tiré";
            log(before ? LogLevel.Info : LogLevel.Alerte, $"Trajet : {what} {when} ; prise du chariot.");
            var take = world.Cart is null ? SkillResult.Failed("aucun chariot sorti", canRetry: false) : await services.TakeCartAsync(token).ConfigureAwait(false);
            if (take.Outcome == SkillOutcome.Halted)
            {
                return take;
            }
            if (!take.IsOk || world.Cart is not { Held: true })
            {
                return SkillResult.Failed($"{what} {when} ({take.Reason ?? "toujours pas tiré"})", canRetry: true);
            }
        }
        if (request.WithGoat)
        {
            if (services.Goat is null)
            {
                return SkillResult.Failed(before ? "chèvre pas sortie au départ" : "chèvre perdue en route (plus lue sur le serveur)", canRetry: true);
            }
            var catchUp = world.Now + _s.GoatCatchUp;
            if (GoatLag() <= _s.GoatMaxLag)
            {
                _goatLagged = 0;
            }
            else if (_goatLagged >= GoatWaits)
            {
                return null;
            }
            else
            {
                log(LogLevel.Info, $"Trajet : chèvre à {GoatLag():0} cases, on l'attend ({_s.GoatCatchUp.TotalSeconds:0} s au plus).");
                while (GoatLag() > _s.GoatMaxLag)
                {
                    if (world.Now >= catchUp)
                    {
                        // Attendue pour rien plusieurs fois de suite (coincée derrière un obstacle) : le chariot rentre sans elle. Avant,
                        // chaque trajet échouait et la nuit finissait, chariot plein. Revenue tout près, elle est attendue de nouveau.
                        if (++_goatLagged >= GoatWaits)
                        {
                            log(LogLevel.Alerte, $"Trajet : chèvre à la traîne ({GoatLag():0} cases), {GoatWaits} attentes pour rien : le trajet continue sans l'attendre.");
                            return null;
                        }
                        return SkillResult.Failed($"chèvre à la traîne ({GoatLag():0} cases) : elle ne suit plus", canRetry: true);
                    }
                    await wait(TimeSpan.FromSeconds(1), token).ConfigureAwait(false);
                }
            }
        }
        return null;
    }

    // Attentes de la chèvre ratées de suite avant de continuer sans l'attendre.
    public const int GoatWaits = 2;

    private int _goatLagged;

    private double GoatLag() =>
        services.Goat is { } g && Position() is { } q ? TripLegs.Dist(q.East, q.North, g.ScreenEast, g.ScreenNorth) : double.MaxValue;

    // Marque bloquées les 2 cases juste devant le personnage sur la ligne du tronçon (là où la marche a buté) et leurs
    // voisines, jamais la case du joueur.
    private int MarkBlocked((double East, double North) at, TripLegs.Leg leg, Func<int, int, (short Elevation, short Water)?> cell)
    {
        var here = HexPathfinder.CellOf(at.East, at.North);
        var added = 0;
        // Chemin du jeu : l'obstacle est après la case du chemin la plus proche, pas sur la ligne droite.
        var line = leg.Route is { Count: > 0 } route
            ? route.Skip(route.Select((c, i) => (Steps: HexPathfinder.Distance(c, here), i)).Min().i).SkipWhile(c => c == here)
            : TripLegs.LineCells(at.East, at.North, leg.East, leg.North);
        foreach (var ahead in line.Take(2))
        {
            if (cell(ahead.E, ahead.N) is null || ahead == here)
            {
                continue;
            }
            _hits.Add(ahead);
            foreach (var c in Around(ahead, _s.BlockRadius))
            {
                if (c != here && _blocked.Add(c))
                {
                    added++;
                }
            }
        }
        return added;
    }

    private static HashSet<(int E, int N)> Around((int E, int N) c, int radius)
    {
        var seen = new HashSet<(int E, int N)> { c };
        var ring = new List<(int E, int N)> { c };
        for (var r = 0; r < radius; r++)
        {
            ring = ring.SelectMany(x => HexPathfinder.Neighbors(x.E, x.N)).Where(seen.Add).ToList();
        }
        return seen;
    }

    private (double East, double North)? Position() =>
        world.Snapshot?.Position is { } p ? (p.ScreenEast, p.ScreenNorth) : null;
}

// Tâche « Aller à … » seule (essai d'un trajet, hors du cycle) : gardes du moteur avant chaque tronçon (pause, attaque,
// F8 par le jeton) ; pendant un tronçon, la marche de la fenêtre surveille elle-même la vie (TravelGuard).
public sealed class LongTripTask(TravelTarget target, ITripServices services, LongTripSettings? settings = null) : BotTask
{
    public override string Name => $"Aller à {target.Name}";

    public LongTrip? Trip { get; private set; }

    public override async Task<TaskEnd> RunAsync(TaskContext context)
    {
        await context.CheckGuardsAsync().ConfigureAwait(false);
        Trip = new LongTrip(context.World, services, context.Skills.WaitAsync, context.Log, settings)
        {
            BetweenLegs = _ => context.CheckGuardsAsync(),
        };
        context.BeginStep($"Aller à {target.Name}");
        var result = await Trip.TravelToAsync(target, context.Token).ConfigureAwait(false);
        context.Count("tronçons faits", Trip.Legs);
        context.Count("blocages", Trip.Stucks);
        if (result.IsOk)
        {
            context.EndStep($"arrivé ({Trip.Legs} tronçon(s), {Trip.Stucks} blocage(s))");
            return TaskEnd.Finished($"arrivé à {target.Name}");
        }
        context.FailStep(result.Reason ?? "pas arrivé");
        return result.Outcome == SkillOutcome.Halted ? TaskEnd.Halted(result.Reason ?? "arrêt de sécurité") : TaskEnd.Failed(result.Reason ?? "pas arrivé");
    }
}

// Mode d'emploi pour l'assemblage (fil du PC) :
//   - Pause F7 : dans un geste, les gardes ne l'appliquent pas. Donner BetweenLegs = attendre tant que la pause est demandée
//     (et lever si F8) ; le jeton du geste doit aussi arrêter la marche de la fenêtre (_travelStop = true).
//   - Garder UN objet LongTrip pour toute la session (il retient les cases bloquées entre l'aller et le retour) :
//       _trip = new LongTrip(worldView, tripServices, (d, t) => Task.Delay(d, t), (lvl, msg) => engineLog.Write(lvl, msg));
//   - ISkills.TravelToAsync(target, token) => _trip.TravelToAsync(target, token).
//   - tripServices : Terrain = (e, n, r) => PathCheck.FromChunks(_terrainStore.Around(e, n, r)) ;
//     WalkLegAsync = TravelToAsync(e, n, flee: false) de la fenêtre (vrai → Ok, faux → Failed réessayable), sur le fil de l'interface ;
//     Claims = _serverReader.Claims() (lecture des colonies : option « extras » des requêtes) ;
//     Goat, TakeCartAsync, DropCartAsync = module « chariot et chèvre ».
