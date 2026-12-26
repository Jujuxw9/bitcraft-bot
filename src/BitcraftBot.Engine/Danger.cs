using BitcraftBot.Core.Logging;
using BitcraftBot.Server.World;

namespace BitcraftBot.Engine;

// Chantier 7 (danger) : règles de Julien (D-072, D-118, D-119) : toujours fuir ; à terre « Get Up », jamais « Go Home » ;
// arrêt après 5 morts ; fuite ratée = déconnexion par le menu du jeu. Chiffres : fiche client-profond/09-danger-et-mort.md.
public enum DangerLevel
{
    // Rien de dangereux autour.
    Calme,
    // Ennemi agressif à 15 cases ou moins, ou il m'a remarqué : ne plus commencer d'arbre.
    Vigilance,
    // Il me poursuit, ou il est à portée d'agression + 2 cases, ou la vie baisse sans faim : fuir tout de suite.
    Fuite,
    // Personnage à terre (vie à 0 ou action « Death »).
    ATerre,
}

public sealed record DangerAssessment(DangerLevel Level, string Reason, IReadOnlyList<EnemyInfo> Threats)
{
    public static readonly DangerAssessment Calm = new(DangerLevel.Calme, "rien autour", []);

    // Ennemis lus sur le serveur (faux : le moteur ne voit que la vie).
    public bool EnemiesRead { get; init; }

    public bool Protected { get; init; }

    // Ennemi agressif à 15 cases ou moins, ou poursuivant pas localisé (faux : une vie qui baisse vient de la faim ou du climat).
    public bool EnemyNear { get; init; }
}

public static class DangerRules
{
    // Vigilance : ennemi agressif à 15 cases ou moins (fiche 9, section 3).
    public const double VigilanceCells = 15;

    // Fuite : ennemi agressif à sa portée d'agression + 2 cases.
    public const double FleeMarginCells = 2;

    // Arbre refusé si un ennemi agressif est à 15 cases ou moins de l'arbre (nuit, fiche 9).
    public const double TreeSafetyCells = 15;

    // Fin de fuite : plus de menace, aucun ennemi agressif à 14 cases ou moins, vie stable pendant 5 s.
    public const double SafeCells = 14;
    public static readonly TimeSpan SafeStable = TimeSpan.FromSeconds(5);

    // But de chaque pas de fuite : 20 cases de l'ennemi (il abandonne à 16,7 de son point de repos) ; pas de 30 cases au plus
    // (trajets ≤ 30 cases, D-086).
    public const double FleeTargetCells = 20;
    public const double MaxStrideCells = 30;
    public const double MinStrideCells = 8;

    // Fuite ratée : menace encore là après 20 s, ou vie sous 50 % du maximum, ou 90 s de fuite en tout.
    public static readonly TimeSpan ThreatGiveUp = TimeSpan.FromSeconds(20);
    public const double HealthGiveUpRatio = 0.5;
    public static readonly TimeSpan FleeGiveUp = TimeSpan.FromSeconds(90);

    // Relecture du 23/12 : déconnexion par le menu impossible (bouton pas repéré) : le bot continue de fuir au lieu de s'arrêter à
    // côté de l'ennemi, jusqu'à cette durée en tout.
    public static readonly TimeSpan FleeHardStop = TimeSpan.FromMinutes(5);

    // Mort : 15 s à terre avant le voile « Knocked Out » ; on attend jusqu'à 60 s qu'il apparaisse.
    public static readonly TimeSpan DeathVeil = TimeSpan.FromSeconds(15);
    public static readonly TimeSpan DeathVeilMax = TimeSpan.FromSeconds(60);
    public static readonly TimeSpan GetUpProof = TimeSpan.FromSeconds(10);
    public const int MaxDeaths = 5;

    // Reprise de la récolte à 40 cases au moins de l'endroit du danger (PLAN.md, chantier 7), pendant 2 h (repousse des hordes).
    public const double ResumeAwayCells = 40;
    public static readonly TimeSpan ZoneMemory = TimeSpan.FromHours(2);

    // Sprint seulement avec assez d'endurance (il coûte 50).
    public const double SprintStamina = 50;

    // Bonus « Inner Light » (9) : aucun ennemi ne vise le joueur (30 s après « Get Up »).
    public const int InnerLightBuff = 9;

    // Baisse de vie qui compte (arrondis du serveur).
    public const double HealthDropTolerance = 0.5;

    public static readonly TimeSpan Poll = TimeSpan.FromMilliseconds(500);
}

// Regarde le danger à un instant donné, sans rien faire. healthBefore : vie au relevé précédent (pour « vie qui baisse »).
public static class DangerWatch
{
    public static bool IsDown(PlayerSnapshot s) => s.Health is <= 0 || s.Action?.Type == "Death";

    public static bool IsProtected(PlayerSnapshot s, DateTimeOffset now) =>
        s.Buffs?.Any(b => b.BuffId == DangerRules.InnerLightBuff && b.RemainingSeconds(now) != 0) == true;

    // mayReach (EnemyReach, 26/12) : un ennemi qui ne peut pas venir à pied ne fait pas fuir tant qu'il ne m'a pas remarqué. Il compte
    // toujours pour « vie qui baisse » : si le calcul se trompe, le premier signe d'attaque fait fuir.
    public static DangerAssessment Assess(PlayerSnapshot? s, DateTimeOffset now, double? healthBefore = null,
        Func<EnemyInfo, ServerPosition, bool>? mayReach = null)
    {
        if (s is null)
        {
            return DangerAssessment.Calm;
        }
        if (IsDown(s))
        {
            return new(DangerLevel.ATerre, "personnage à terre", Aggressive(s)) { EnemiesRead = s.NearbyEnemies is not null, EnemyNear = true };
        }
        var read = s.NearbyEnemies is not null;
        var me = s.Position;
        var enemies = s.NearbyEnemies ?? [];
        var near15 = enemies.Any(e => e.ChasingMe || e.Aggressive && (e.PositionUnknown || me is { } q && e.CellsFrom(q) <= DangerRules.VigilanceCells));
        var chasing = enemies.Where(e => e.ChasingMe).ToList();
        if (chasing.Count > 0)
        {
            var first = chasing.OrderBy(e => me is { } p ? e.CellsFrom(p) : 0).First();
            var how = first.Threat > 0 ? "m'a déjà frappé" : "me poursuit";
            return new(DangerLevel.Fuite, $"{first.Name} {how}{Where(first, me)}", chasing) { EnemiesRead = read, EnemyNear = true };
        }
        var protectedNow = IsProtected(s, now);
        if (me is { } at && !protectedNow)
        {
            var close = enemies.Where(e => e.Aggressive && e.CellsFrom(at) <= e.AggroCells + DangerRules.FleeMarginCells
                && mayReach?.Invoke(e, at) != false).ToList();
            if (close.Count > 0)
            {
                var first = close.MinBy(e => e.CellsFrom(at))!;
                return new(DangerLevel.Fuite, $"{first.Name} à portée d'attaque{Where(first, me)}", close) { EnemiesRead = read, EnemyNear = true };
            }
        }
        var hungry = s.Satiation is <= 0;
        // Vie qui baisse : fuite seulement s'il y a un ennemi agressif à 15 cases ou moins, ou si les ennemis ne sont pas lus.
        // Sinon c'est la faim ou le climat (fiche 9 : « manger ou partir, pas fuir »).
        var enemyNear = !read || near15;
        if (healthBefore is { } before && s.Health is { } h && h < before - DangerRules.HealthDropTolerance && !hungry && enemyNear)
        {
            return new(DangerLevel.Fuite, $"vie qui baisse ({before:0} → {h:0}) sans faim", Aggressive(s)) { EnemiesRead = read, EnemyNear = near15 };
        }
        if (me is { } here)
        {
            var near = enemies.Where(e => e.Aggressive && (e.NoticedMe || e.CellsFrom(here) <= DangerRules.VigilanceCells)).ToList();
            if (near.Count > 0)
            {
                var first = near.MinBy(e => e.CellsFrom(here))!;
                var why = first.NoticedMe ? "m'a remarqué" : "est proche";
                return new(DangerLevel.Vigilance, $"{first.Name} {why}{Where(first, me)}", near) { EnemiesRead = read, Protected = protectedNow, EnemyNear = true };
            }
        }
        return DangerAssessment.Calm with { EnemiesRead = read, Protected = protectedNow, EnemyNear = near15 };
    }

    // Pour le choix d'arbre : vrai si aucun ennemi agressif n'est à 15 cases ou moins de l'arbre.
    public static bool TreeIsSafe(PlayerSnapshot? s, ServerPosition tree) =>
        s?.NearbyEnemies is not { } enemies || !enemies.Any(e => e.Aggressive && !e.PositionUnknown && e.CellsFrom(tree) <= DangerRules.TreeSafetyCells);

    private static IReadOnlyList<EnemyInfo> Aggressive(PlayerSnapshot s) =>
        (s.NearbyEnemies ?? []).Where(e => e.Aggressive || e.ChasingMe).ToList();

    private static string Where(EnemyInfo e, ServerPosition? me) =>
        e.PositionUnknown || me is not { } p ? "" : $" à {e.CellsFrom(p):0} cases ({e.Position.ScreenText})";
}

// Point de fuite : à l'opposé des ennemis (poussée pondérée par la proximité), assez loin pour être à 20 cases du plus proche,
// 8 à 30 cases par pas. Sans ennemi localisé : à l'opposé du point de danger connu (fallbackFrom), sinon rien.
// Candidats : la direction idéale, puis ±35°, ±70°, ±105° (si un pas est refusé : eau, falaise, bâtiment).
public static class FleePlanner
{
    private static readonly double[] Turns = [0, 35, -35, 70, -70, 105, -105];

    public static IReadOnlyList<ServerPosition> Plan(ServerPosition me, IReadOnlyList<EnemyInfo> threats, ServerPosition? fallbackFrom = null,
        Func<ServerPosition, bool>? avoid = null, MoveSegment? keepGoing = null, bool anyway = false)
    {
        var located = threats.Where(e => !e.PositionUnknown).ToList();
        double dx = 0, dz = 0;
        foreach (var e in located)
        {
            var ex = me.X - e.Position.X;
            var ez = me.Z - e.Position.Z;
            var len = Math.Sqrt(ex * ex + ez * ez);
            if (len < 0.01)
            {
                continue;
            }
            // Plus il est proche, plus il pousse.
            var weight = 1.0 / Math.Max(1.0, len);
            dx += ex / len * weight;
            dz += ez / len * weight;
        }
        if (Math.Abs(dx) < 1e-9 && Math.Abs(dz) < 1e-9 && located.FirstOrDefault(e => e.Position.DistanceTo(me) > 0.01) is { } first)
        {
            // Ennemis de part et d'autre : partir sur le côté (perpendiculaire au premier).
            (dx, dz) = (-(first.Position.Z - me.Z), first.Position.X - me.X);
        }
        if (Math.Abs(dx) < 1e-9 && Math.Abs(dz) < 1e-9)
        {
            if (fallbackFrom is { } from && from.DistanceTo(me) > 0.01)
            {
                (dx, dz) = (me.X - from.X, me.Z - from.Z);
            }
            else if (keepGoing is { } move && move.From.DistanceTo(move.To) > 0.01)
            {
                // Aucune direction connue : demi-tour par le chemin déjà parcouru (toujours fuir, D-072).
                (dx, dz) = (move.From.X - move.To.X, move.From.Z - move.To.Z);
            }
            else if (anyway)
            {
                (dx, dz) = (0, 1);
            }
            else
            {
                return [];
            }
        }
        var norm = Math.Sqrt(dx * dx + dz * dz);
        (dx, dz) = (dx / norm, dz / norm);
        var nearest = located.Count > 0 ? located.Min(e => e.CellsFrom(me)) : 0;
        var stride = Math.Clamp(DangerRules.FleeTargetCells - nearest + 4, DangerRules.MinStrideCells, DangerRules.MaxStrideCells);
        var small = stride * 3.0; // petites cases du serveur
        var list = new List<ServerPosition>();
        foreach (var turn in Turns)
        {
            var a = turn * Math.PI / 180;
            var rx = dx * Math.Cos(a) - dz * Math.Sin(a);
            var rz = dx * Math.Sin(a) + dz * Math.Cos(a);
            var p = new ServerPosition(me.X + rx * small, me.Z + rz * small);
            // Jamais vers un ennemi : le point doit rester plus loin de chaque ennemi que le joueur l'est maintenant.
            if (located.Any(e => e.Position.DistanceTo(p) < e.Position.DistanceTo(me)))
            {
                continue;
            }
            if (avoid?.Invoke(p) == true)
            {
                continue;
            }
            list.Add(p);
        }
        return list;
    }

    // 24/12 (fil « morts en série », simulateur dangers dur 74088) : personnage dans une poche de relief, toutes les lignes droites de
    // Plan passent par une pente ou de l'eau profonde : aucun clic ne partait et le loup tuait 4 fois sur place (« Get Up », 2 min,
    // re-mort). Repli : les cases où l'on peut aller à pied (mêmes pas que les trajets, relief lu seulement), à MaxPathSteps au plus,
    // jamais à moins de PathKeepOff cases d'un ennemi (sauf
    // en s'en éloignant, quand il est déjà plus près) ; but = la case la plus loin des ennemis. Rend le point le plus loin du chemin
    // qu'on atteint tout droit, à MaxPathClickCells au plus (un clic au sol), ou null (rien de mieux qu'ici, relief pas lu).
    // Essai du 26/12 (v0.5.31, Alpha Jakyl au repos sur une butte) : deux défauts. Les lignes droites, essayées d'abord, menaient à la
    // pointe d'une falaise, puis le chemin en ressortait, sans fin ; et le but « la case la plus loin » changeait à chaque pas. Le but est
    // maintenant la case sûre (FleeTargetCells) la plus proche à pied : chaque pas en rapproche, il ne change donc plus de côté. Sans case
    // sûre à portée : la plus loin, comme avant. Un ennemi qui ne poursuit pas n'est pas réveillé : pas de passage à sa portée d'agression.
    public const int MaxPathSteps = 45;
    public const double PathKeepOff = 3;
    public const double MaxPathClickCells = 10;

    // Marge au-delà de la portée d'agression d'un ennemi qui ne poursuit pas.
    public const double RestingMargin = 1;

    public static ServerPosition? PathEscape(ServerPosition me, IReadOnlyList<EnemyInfo> threats, ServerPosition? fallbackFrom,
        Func<int, int, (short Elevation, short Water)?> cell)
    {
        var dangers = threats.Where(e => !e.PositionUnknown).Select(e => e.Position).ToList();
        // Distance à garder de chacun : morsure pour celui qui poursuit, portée d'agression pour celui qui ne m'a pas pris pour cible.
        var keepOff = threats.Where(e => !e.PositionUnknown).Select(e => e.ChasingMe ? PathKeepOff : Math.Max(PathKeepOff, e.AggroCells + RestingMargin)).ToList();
        if (dangers.Count == 0 && fallbackFrom is { } f)
        {
            dangers.Add(f);
            keepOff.Add(PathKeepOff);
        }
        var start = HexPathfinder.CellOf(me.ScreenEast, me.ScreenNorth);
        if (dangers.Count == 0 || cell(start.E, start.N) is null)
        {
            return null;
        }
        double Away((int E, int N) c)
        {
            var (e, n) = TripLegs.Center(c);
            return dangers.Min(d => RealCells(e, n, d.ScreenEast, d.ScreenNorth));
        }
        // Un pas trop près d'un ennemi n'est permis que s'il s'en éloigne.
        bool TooClose((int E, int N) from, (int E, int N) to)
        {
            var (e0, n0) = TripLegs.Center(from);
            var (e1, n1) = TripLegs.Center(to);
            for (var i = 0; i < dangers.Count; i++)
            {
                var after = RealCells(e1, n1, dangers[i].ScreenEast, dangers[i].ScreenNorth);
                if (after < keepOff[i] && after <= RealCells(e0, n0, dangers[i].ScreenEast, dangers[i].ScreenNorth) + 1e-6)
                {
                    return true;
                }
            }
            return false;
        }
        var steps = new Dictionary<(int E, int N), int> { [start] = 0 };
        var queue = new Queue<(int E, int N)>([start]);
        var best = start;
        var bestAway = Away(start);
        while (queue.Count > 0)
        {
            var at = queue.Dequeue();
            if (steps[at] >= MaxPathSteps)
            {
                continue;
            }
            var here = cell(at.E, at.N);
            foreach (var next in HexPathfinder.Neighbors(at.E, at.N))
            {
                if (steps.ContainsKey(next) || HexPathfinder.StepRefusal(here, cell(next.E, next.N), allowUnknown: false) is not null)
                {
                    continue;
                }
                // Relecture croisée du 24/12 : ennemi collé au personnage (il mord), toutes les cases voisines sont à moins de
                // PathKeepOff de lui : le chemin ne partait jamais, justement quand il le faut. Près d'un ennemi, un pas est permis
                // s'il s'en éloigne ; jamais un pas qui s'en rapproche.
                if (TooClose(at, next))
                {
                    continue;
                }
                steps[next] = steps[at] + 1;
                queue.Enqueue(next);
                var away = Away(next);
                if (away > bestAway + 1e-6)
                {
                    best = next;
                    bestAway = away;
                }
                // Parcours en largeur : la première case sûre trouvée est la plus proche à pied.
                if (away >= DangerRules.FleeTargetCells)
                {
                    queue.Clear();
                    break;
                }
            }
        }
        // Gagner au moins 2 cases sur les ennemis, sinon rester n'est pas pire.
        if (best == start || (bestAway < Away(start) + 2 && bestAway < DangerRules.FleeTargetCells))
        {
            return null;
        }
        // Pas qui restent jusqu'au but depuis chaque case parcourue : le clic va sur la case, atteinte tout droit (PathCheck, comme les
        // clics de fuite) à MaxPathClickCells au plus, qui en laisse le moins. Pas seulement une case du chemin : il longe les bords, où
        // la ligne droite est refusée, et la fuite avançait d'une case par clic (essai du 26/12).
        var left = new Dictionary<(int E, int N), int> { [best] = 0 };
        queue = new Queue<(int E, int N)>([best]);
        while (queue.Count > 0)
        {
            var at = queue.Dequeue();
            foreach (var before in HexPathfinder.Neighbors(at.E, at.N))
            {
                if (steps.ContainsKey(before) && !left.ContainsKey(before) && !TooClose(before, at)
                    && HexPathfinder.StepRefusal(cell(before.E, before.N), cell(at.E, at.N), allowUnknown: false) is null)
                {
                    left[before] = left[at] + 1;
                    queue.Enqueue(before);
                }
            }
        }
        if (!left.TryGetValue(start, out var fromHere))
        {
            return null;
        }
        foreach (var (c, _) in left.Where(x => x.Value < fromHere).OrderBy(x => x.Value))
        {
            var (e, n) = TripLegs.Center(c);
            var p = new ServerPosition(e * 3, n * 3);
            // Relecture PR 105 : la ligne droite jusqu'au point ne coupe pas le cercle à garder autour d'un ennemi (le chemin, lui, le contourne).
            if (me.ScreenDistanceTo(p) <= MaxPathClickCells && WalkRule.DryTargets(me, [p], cell).Count == 1
                && dangers.Select((d, k) => (Line: SegmentCells(me, p, d), Keep: keepOff[k], Here: me.DistanceTo(d) / 3))
                    .All(x => x.Line >= x.Keep || x.Line >= x.Here - 1e-6))
            {
                return p;
            }
        }
        return null;
    }

    // Vraies cases du jeu, comme EnemyInfo.CellsFrom (les rangées sont plus serrées que les colonnes) : l'écran comptait 15 % de trop vers le nord.
    private static double RealCells(double e1, double n1, double e2, double n2) => new ServerPosition(e1 * 3, n1 * 3).DistanceTo(new ServerPosition(e2 * 3, n2 * 3)) / 3;

    // Distance en cases du point d au segment a-b.
    private static double SegmentCells(ServerPosition a, ServerPosition b, ServerPosition d)
    {
        var (ax, az, bx, bz) = (a.ScreenEast, a.ScreenNorth, b.ScreenEast, b.ScreenNorth);
        var (vx, vz) = (bx - ax, bz - az);
        var len2 = vx * vx + vz * vz;
        var t = len2 < 1e-12 ? 0 : Math.Clamp(((d.ScreenEast - ax) * vx + (d.ScreenNorth - az) * vz) / len2, 0, 1);
        return RealCells(ax + t * vx, az + t * vz, d.ScreenEast, d.ScreenNorth);
    }
}

// Coins dangereux (idée #20 de Julien) : endroits où le bot a dû fuir ou est mort, évités 2 h pour la récolte.
public sealed class DangerZones
{
    private readonly List<(ServerPosition At, DateTimeOffset Since, string Why)> _zones = [];
    private readonly object _lock = new();

    public void Add(ServerPosition at, DateTimeOffset now, string why)
    {
        lock (_lock)
        {
            _zones.Add((at, now, why));
        }
    }

    public IReadOnlyList<(ServerPosition At, DateTimeOffset Since, string Why)> Active(DateTimeOffset now)
    {
        lock (_lock)
        {
            _zones.RemoveAll(z => now - z.Since > DangerRules.ZoneMemory);
            return _zones.ToList();
        }
    }

    // Vrai si le point est à plus de 40 cases de chaque coin dangereux encore actif.
    public bool IsSafe(ServerPosition at, DateTimeOffset now) =>
        Active(now).All(z => z.At.DistanceTo(at) / 3.0 > DangerRules.ResumeAwayCells);
}

// Morts comptées pendant la vie du bot (arrêt à la 5e, D-119).
public sealed class DeathCounter
{
    private readonly List<DateTimeOffset> _deaths = [];

    public int Count => _deaths.Count;

    public IReadOnlyList<DateTimeOffset> Deaths => _deaths;

    public void Add(DateTimeOffset at) => _deaths.Add(at);

    public bool LimitReached => _deaths.Count >= DangerRules.MaxDeaths;
}

// Gestes demandés par le module danger. L'application les branche sur ses gestes existants : clic au sol (« Move To Cursor »,
// comme le replacement E-001), Sprint (touche de la barre), « Get Up » (GetUpChooser de MainWindow.Travel.cs), menu du jeu.
public interface IDangerSkills
{
    // Ordre de marche vers ce point. Rend la main AVANT la fin du pas (WalkRule.FleeStepSpent) : l'ordre suivant part en marchant.
    // Failed réessayable : point pas cliquable (hors de l'écran, interface devant) : le module essaie le candidat suivant.
    Task<SkillResult> FleeTowardAsync(ServerPosition point, bool sprint, CancellationToken token);

    // Même clic au sol, SANS danger (arrêter une coupe, un pas pendant une longue attente) : limite normale de gestes par minute (D-145).
    Task<SkillResult> StepTowardAsync(ServerPosition point, CancellationToken token) => FleeTowardAsync(point, false, token);

    // Clic sur « Get Up » du voile « Knocked Out », JAMAIS « Go Home ». Ok = cliqué.
    Task<SkillResult> GetUpAsync(CancellationToken token);

    // Déconnexion du personnage par le menu du jeu (Échap, puis le bouton de déconnexion), comme un joueur (D-095, D-118).
    Task<SkillResult> SignOutViaMenuAsync(CancellationToken token);

    // Chariot tiré (avec la chèvre) : plus lent, sans sprint. Lâché avant de fuir s'il pourra être repris (VehicleKeeper.LetGoToFleeAsync).
    // Au mieux : un raté n'empêche jamais la fuite.
    Task LetGoCartAsync(CancellationToken token) => Task.CompletedTask;

    // Relevé après une mort : le jeu a fait lâcher le chariot aux pieds du personnage. Le reprendre là, avant de bouger.
    Task RegrabCartAsync(CancellationToken token) => Task.CompletedTask;

    // Attente injectée (immédiate dans les tests).
    Task WaitAsync(TimeSpan duration, CancellationToken token);
}

public enum DangerResult
{
    // Danger passé : reprendre la récolte loin du coin dangereux.
    Sauf,
    // Arrêt du bot : 5 morts, fuite ratée (déconnecté), geste impossible, ou F8.
    Arret,
}

// Fin d'une gestion du danger. ResumeAwayFrom : coin à éviter (reprise à 40 cases au moins). CartLeftAt : le chariot est
// resté là (à aller chercher par le module chariot). SignedOut : le personnage a été déconnecté par le menu.
public sealed record DangerOutcome(DangerResult Result, string Reason)
{
    public ServerPosition? ResumeAwayFrom { get; init; }

    public bool Died { get; init; }

    public bool SignedOut { get; init; }

    public bool IsSafe => Result == DangerResult.Sauf;
}

// Le module danger en marche : fuir, se relever, reprendre. Appelé par la boucle quand DangerWatch dit Fuite ou ATerre
// (ou quand une garde arrête la tâche pour « vie qui baisse »). Rend toujours une fin, avec une raison.
public sealed class DangerHandler(IWorldView world, IDangerSkills skills, IEngineLog log, DeathCounter deaths, DangerZones zones)
{
    public DangerZones Zones => zones;

    public DeathCounter Deaths => deaths;

    private readonly Func<EnemyInfo, ServerPosition, bool> _mayReach = EnemyReach.Now(world);

    // Dernière évaluation (pour l'overlay).
    public DangerAssessment Last { get; private set; } = DangerAssessment.Calm;

    public async Task<DangerOutcome> HandleAsync(CancellationToken token, ServerPosition? dangerHint = null)
    {
        var start = world.Now;
        var dangerAt = dangerHint ?? world.Snapshot?.Position;
        var died = false;
        DateTimeOffset? threatSince = null;
        DateTimeOffset? calmSince = null;
        double? lastHealth = world.Snapshot?.Health;
        // Vie au début de la fuite : la règle des 50 % ne joue que si la vie baisse PENDANT la fuite (on fuit toujours d'abord).
        var startHealth = world.Snapshot?.Health;
        var fleeOrders = 0;
        var lastOrder = DateTimeOffset.MinValue;
        // Raison de la première déconnexion ratée : elle n'est plus retentée, la fuite continue.
        string? noSignOut = null;
        async Task<DangerOutcome?> GiveUpAsync(string why)
        {
            if (noSignOut is null)
            {
                var end = await SignOutAsync(why, dangerAt, died, token).ConfigureAwait(false);
                if (end.SignedOut)
                {
                    return end;
                }
                noSignOut = end.Reason;
                Write(LogLevel.Alerte, $"{end.Reason}. Le bot ne reste pas sur place : la fuite continue ({DangerRules.FleeHardStop.TotalMinutes:0} min au plus en tout).");
            }
            return world.Now - start > DangerRules.FleeHardStop
                ? new DangerOutcome(DangerResult.Arret, $"{noSignOut} ; danger encore là après {DangerRules.FleeHardStop.TotalMinutes:0} min de fuite") { ResumeAwayFrom = dangerAt, Died = died }
                : null;
        }
        // Relief cru seulement si le danger se voit avec lui. Fuite lancée par la vie qui baisse, mort, coup reçu pendant la fuite : un
        // ennemi me touche peut-être malgré le calcul, il n'est plus cru jusqu'à la fin de cette fuite.
        var first = DangerWatch.Assess(world.Snapshot, world.Now, mayReach: _mayReach);
        var mayReach = first.Level == DangerLevel.Fuite ? _mayReach : null;
        if (mayReach is null)
        {
            first = DangerWatch.Assess(world.Snapshot, world.Now);
        }
        Write(LogLevel.Alerte, $"Danger : {first.Reason}. Fuite.");
        if (first.Level == DangerLevel.Fuite)
        {
            await skills.LetGoCartAsync(token).ConfigureAwait(false);
        }
        while (true)
        {
            token.ThrowIfCancellationRequested();
            var s = world.Snapshot;
            var now = world.Now;
            if (world.Trouble is { Length: > 0 } trouble && now - start > DangerRules.ThreatGiveUp)
            {
                // Plus de lecture fiable pendant un danger : on ne reste pas là sans yeux.
                if (await GiveUpAsync($"serveur illisible pendant le danger ({trouble})").ConfigureAwait(false) is { } blind)
                {
                    return blind;
                }
            }
            if (now - start > DangerRules.FleeGiveUp && !(s is { } x && DangerWatch.IsDown(x))
                && await GiveUpAsync($"danger encore là après {DangerRules.FleeGiveUp.TotalSeconds:0} s").ConfigureAwait(false) is { } late)
            {
                return late;
            }
            if (s?.Health < lastHealth - DangerRules.HealthDropTolerance)
            {
                mayReach = null;
            }
            var a = DangerWatch.Assess(s, now, lastHealth, mayReach);
            Last = a;
            // Serveur pas lu : tout clic serait refusé, et la position est vieille. On attend qu'il revienne.
            if (s is null || !string.IsNullOrEmpty(world.Trouble))
            {
                await skills.WaitAsync(DangerRules.Poll, token).ConfigureAwait(false);
                continue;
            }
            if (a.Level == DangerLevel.ATerre)
            {
                var down = await DownAsync(token).ConfigureAwait(false);
                if (down is not null)
                {
                    return down with { ResumeAwayFrom = dangerAt, Died = true };
                }
                died = true;
                await skills.RegrabCartAsync(token).ConfigureAwait(false);
                threatSince = null;
                calmSince = null;
                lastHealth = world.Snapshot?.Health;
                startHealth = lastHealth;
                start = world.Now;
                continue;
            }
            if (a.Level == DangerLevel.Fuite)
            {
                calmSince = null;
                if (a.Threats.Any(t => t.ChasingMe))
                {
                    threatSince ??= now;
                }
                if (a.Threats.FirstOrDefault(t => !t.PositionUnknown) is { } seen)
                {
                    dangerAt = seen.Position;
                }
                var max = s.MaxHealth is > 0 ? s.MaxHealth.Value : 100;
                // Juste après « Get Up » la vie est à 10 : la règle des 50 % ne joue pas (on fuit d'abord).
                if (!died && s.Health is { } h && h < max * DangerRules.HealthGiveUpRatio
                    && (startHealth is not { } h0 || h < h0 - DangerRules.HealthDropTolerance)
                    && await GiveUpAsync($"vie sous 50 % ({h:0}/{max:0}) pendant la fuite").ConfigureAwait(false) is { } hurt)
                {
                    return hurt;
                }
                if (threatSince is { } ts && now - ts > DangerRules.ThreatGiveUp
                    && await GiveUpAsync($"toujours poursuivi après {DangerRules.ThreatGiveUp.TotalSeconds:0} s de fuite").ConfigureAwait(false) is { } chased)
                {
                    return chased;
                }
                // Un ordre de fuite par seconde au plus, même en marchant : le pas suivant part avant la fin du précédent, sans arrêt
                // entre les deux (un pas fait 6 cases ; arrêté 2 à 3 s à chaque pas, le personnage est rattrapé par un Jakyl).
                if (s.Position is { } me && now - lastOrder >= OrderEvery)
                {
                    lastOrder = now;
                    var ok = await FleeOnceAsync(me, a, dangerAt, s, token).ConfigureAwait(false);
                    if (ok)
                    {
                        fleeOrders++;
                    }
                    else if (fleeOrders == 0 && now - start > TimeSpan.FromSeconds(3)
                        && await GiveUpAsync("aucun point de fuite cliquable").ConfigureAwait(false) is { } stuck)
                    {
                        return stuck;
                    }
                }
            }
            else
            {
                threatSince = null;
                // Calme ou simple vigilance loin : vie stable 5 s et aucun ennemi agressif à 14 cases ou moins.
                // 24/12 (fil « morts en série ») : sauf un ennemi au repos hors de sa portée de détection, qui ne m'a pas remarqué : il ne
                // peut pas lancer de poursuite (fiche 9, 2.1). Avant, un tel ennemi à 13,9 cases, et un autre de l'autre côté, gardaient
                // la fuite ouverte sans point praticable, et les 90 s de fuite arrêtaient la nuit (simulateur, dangers dur 74004 et 74008).
                var close = s.Position is { } p && (s.NearbyEnemies ?? []).Any(e => e.Aggressive && !e.PositionUnknown && e.CellsFrom(p) <= DangerRules.SafeCells
                    && (e.NoticedMe || e.ChasingMe || e.CellsFrom(p) <= e.DetectCells && mayReach?.Invoke(e, p) != false));
                if (close)
                {
                    calmSince = null;
                    if (s.Position is { } me2 && now - lastOrder >= OrderEvery)
                    {
                        lastOrder = now;
                        await FleeOnceAsync(me2, a, dangerAt, s, token).ConfigureAwait(false);
                    }
                }
                else
                {
                    calmSince ??= now;
                    if (now - calmSince.Value >= DangerRules.SafeStable)
                    {
                        if (dangerAt is { } z)
                        {
                            zones.Add(z, now, died ? "mort" : "fuite");
                        }
                        var reason = died ? "relevé (Get Up) et hors de danger" : "fuite réussie, plus de menace";
                        Write(LogLevel.Info, $"Danger passé : {reason}. Reprise à {DangerRules.ResumeAwayCells:0} cases au moins de l'endroit du danger.");
                        return new DangerOutcome(DangerResult.Sauf, reason) { ResumeAwayFrom = dangerAt, Died = died };
                    }
                }
            }
            lastHealth = s.Health ?? lastHealth;
            await skills.WaitAsync(DangerRules.Poll, token).ConfigureAwait(false);
        }
    }

    // Un ordre de fuite par seconde au plus.
    private static readonly TimeSpan OrderEvery = TimeSpan.FromSeconds(1);
    private static readonly TimeSpan CandidatesFor = TimeSpan.FromSeconds(5);
    private const double MovedCells = 0.3;

    // Angle à essayer au prochain ordre, et position au premier ordre donné d'ici.
    private int _nextAngle;
    private ServerPosition? _orderedFrom;

    private async Task<bool> FleeOnceAsync(ServerPosition me, DangerAssessment a, ServerPosition? dangerAt, PlayerSnapshot s, CancellationToken token)
    {
        // Point de danger = ma position (ennemi pas localisé) : pas une direction ; on part dans le sens du dernier pas.
        var from = dangerAt is { } d && d.DistanceTo(me) > 0.01 ? d : (ServerPosition?)null;
        var points = FleePlanner.Plan(me, a.Threats, from, keepGoing: s.LastMove, anyway: true);
        // Chemin à pied (relecture PR 105) : s'écarter de TOUS les ennemis agressifs localisés, pas seulement de ceux qui menacent.
        IReadOnlyList<EnemyInfo> around = [.. a.Threats.Concat((s.NearbyEnemies ?? []).Where(e => e.Aggressive && !e.PositionUnknown)).DistinctBy(e => e.EntityId)];
        // Chariot tiré : pas de sprint (il ne marche qu'à pied), la touche userait la limite d'actions.
        var sprint = s.Stamina is >= DangerRules.SprintStamina && world.Cart is not { Held: true };
        var asked = world.Now;
        // Pas bougé depuis l'ordre d'avant (mur, bâtiment : le relief ne les montre pas) : l'angle suivant, pas toujours les mêmes.
        if (_orderedFrom is not { } last || last.ScreenDistanceTo(me) > MovedCells)
        {
            _nextAngle = 0;
            _orderedFrom = me;
        }
        // 26/12 : ennemi qui ne me poursuit pas : le chemin à pied d'abord (il connaît les falaises et l'eau, l'ennemi ne bouge guère).
        // Poursuivi : tout droit à l'opposé d'abord (l'ennemi bouge, la case sûre la plus proche changerait de côté) ; un chemin déjà
        // pris (poche de relief) est suivi quelques secondes au lieu d'alterner avec les lignes droites.
        var pathFirst = !a.Threats.Any(t => t.ChasingMe) || world.Now < _pathUntil;
        if (pathFirst && await PathStepAsync(me, around, from, sprint, token).ConfigureAwait(false))
        {
            return true;
        }
        if (points.Count == 0)
        {
            // Ennemis tout autour : aucune ligne droite ; reste le chemin à pied.
            if (!pathFirst && await PathStepAsync(me, around, from, sprint, token, keep: true).ConfigureAwait(false))
            {
                return true;
            }
            Write(LogLevel.Alerte, "Danger : aucun point de fuite possible.");
            return false;
        }
        for (var i = 0; i < points.Count; i++)
        {
            // Essais trop longs : ces points partent d'une vieille position, on refait l'état des lieux.
            if (world.Now - asked > CandidatesFor)
            {
                break;
            }
            var p = points[_nextAngle++ % points.Count];
            var r = await skills.FleeTowardAsync(p, sprint, token).ConfigureAwait(false);
            if (r.IsOk)
            {
                Write(LogLevel.Info, $"Fuite vers {p.ScreenText} ({me.DistanceTo(p) / 3:0} cases){(sprint ? ", sprint" : "")}.");
                return true;
            }
            if (r.Outcome == SkillOutcome.Halted)
            {
                throw new OperationCanceledException($"fuite arrêtée : {r.Reason}");
            }
        }
        // Aucune ligne droite praticable (poche de relief) : par le chemin à pied, même si le premier pas ne s'éloigne pas tout de suite.
        return !pathFirst && await PathStepAsync(me, around, from, sprint, token, keep: true).ConfigureAwait(false);
    }

    // Un pas du chemin à pied le plus sûr (FleePlanner.PathEscape) : vrai = un pas est parti. keep : les lignes droites
    // viennent d'échouer, le chemin est gardé PathKeep, puis elles sont réessayées (jamais prolongé par ses propres pas).
    private static readonly TimeSpan PathKeep = TimeSpan.FromSeconds(8);
    private DateTimeOffset _pathUntil = DateTimeOffset.MinValue;


    private async Task<bool> PathStepAsync(ServerPosition me, IReadOnlyList<EnemyInfo> enemies, ServerPosition? from, bool sprint, CancellationToken token, bool keep = false)
    {
        if (world.TerrainAround(me.ScreenEast, me.ScreenNorth, 60) is not { } cell || FleePlanner.PathEscape(me, enemies, from, cell) is not { } step)
        {
            _pathUntil = DateTimeOffset.MinValue;
            return false;
        }
        var r = await skills.FleeTowardAsync(step, sprint, token).ConfigureAwait(false);
        if (r.Outcome == SkillOutcome.Halted)
        {
            throw new OperationCanceledException($"fuite arrêtée : {r.Reason}");
        }
        if (!r.IsOk)
        {
            _pathUntil = DateTimeOffset.MinValue;
            return false;
        }
        if (keep)
        {
            _pathUntil = world.Now + PathKeep;
        }
        Write(LogLevel.Info, $"Fuite par le chemin à pied vers {step.ScreenText} ({me.DistanceTo(step) / 3:0} cases){(sprint ? ", sprint" : "")}.");
        return true;
    }

    // À terre : compter la mort, arrêt à la 5e ; sinon attendre le voile, « Get Up », preuve sur le serveur (vie > 0).
    // Rend null si relevé, sinon la fin (arrêt).
    private async Task<DangerOutcome?> DownAsync(CancellationToken token)
    {
        var since = world.Now;
        deaths.Add(since);
        Write(LogLevel.Alerte, $"Personnage à terre (mort {deaths.Count}/{DangerRules.MaxDeaths}).");
        if (deaths.LimitReached)
        {
            return new DangerOutcome(DangerResult.Arret, $"{DangerRules.MaxDeaths} morts : arrêt du bot (règle de Julien). Personnage laissé à terre.");
        }
        await skills.WaitAsync(DangerRules.DeathVeil, token).ConfigureAwait(false);
        while (true)
        {
            var r = await skills.GetUpAsync(token).ConfigureAwait(false);
            if (r.IsOk && await WaitUpAsync(token).ConfigureAwait(false))
            {
                Write(LogLevel.Info, $"Relevé sur place (Get Up), vie {world.Snapshot?.Health:0}.");
                return null;
            }
            if (r.Outcome == SkillOutcome.Halted)
            {
                return new DangerOutcome(DangerResult.Arret, $"« Get Up » arrêté : {r.Reason}");
            }
            // Simulateur 22/12 : serveur en retard, la preuve arrive après GetUpProof ; « Get Up » n'est alors plus à l'écran. Le
            // serveur montre le personnage debout : il est relevé.
            if (world.Snapshot is { } up && !DangerWatch.IsDown(up))
            {
                Write(LogLevel.Info, $"Relevé (vu sur le serveur après coup), vie {up.Health:0}.");
                return null;
            }
            if (world.Now - since > DangerRules.DeathVeilMax)
            {
                return new DangerOutcome(DangerResult.Arret, $"« Get Up » impossible ({r.Reason ?? "pas de preuve sur le serveur"}) : relevez le personnage vous-même (Get Up, pas Go Home).");
            }
            await skills.WaitAsync(TimeSpan.FromSeconds(2), token).ConfigureAwait(false);
        }
    }

    private async Task<bool> WaitUpAsync(CancellationToken token)
    {
        var until = world.Now + DangerRules.GetUpProof;
        while (world.Now < until)
        {
            if (world.Snapshot is { } s && !DangerWatch.IsDown(s))
            {
                return true;
            }
            await skills.WaitAsync(DangerRules.Poll, token).ConfigureAwait(false);
        }
        return false;
    }

    private async Task<DangerOutcome> SignOutAsync(string why, ServerPosition? dangerAt, bool died, CancellationToken token)
    {
        Write(LogLevel.Alerte, $"Fuite ratée : {why}. Déconnexion par le menu du jeu.");
        if (dangerAt is { } z)
        {
            zones.Add(z, world.Now, "fuite ratée");
        }
        var r = await skills.SignOutViaMenuAsync(token).ConfigureAwait(false);
        var how = r.IsOk ? "personnage déconnecté par le menu" : $"déconnexion par le menu impossible ({r.Reason})";
        return new DangerOutcome(DangerResult.Arret, $"fuite ratée ({why}) : {how}") { SignedOut = r.IsOk, ResumeAwayFrom = dangerAt, Died = died };
    }

    private void Write(LogLevel level, string message) => log.Write(level, message);
}
