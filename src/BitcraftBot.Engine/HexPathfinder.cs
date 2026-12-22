using BitcraftBot.Server.World;

namespace BitcraftBot.Engine;

// Chantier 5a (trajets longs, 21/12) : recherche de chemin sur la grille des grandes cases (celles des coordonnées N et E
// du HUD), sur le relief gardé en mémoire. Fonctions pures, sans écran ni clavier.
//
// Grille : code serveur officiel (game/coordinates/hex_coordinates.rs) : coordonnées « décalées » (x, z) des morceaux de
// terrain → coordonnées hexagonales (x − z / 2, z), 6 voisins (±1, 0), (0, ±1), (+1, −1), (−1, +1). En coordonnées
// décalées : rangée paire = voisins du dessus et du dessous en x − 1 et x ; rangée impaire = en x et x + 1.
// Grande case E = x, N = z (à une demi-case près, voir TerrainChunk) : À vérifier en jeu ; le chemin est de toute façon
// contrôlé tronçon par tronçon en ligne droite (PathCheck), et le jeu marche lui-même vers chaque point.
//
// Règles de passage (code serveur, entities/terrain_cell.rs, handlers/player/deployable_move.rs, game/mod.rs) :
// - eau de profondeur ≥ 5 (PLAYER_MIN_SWIM_DEPTH) = nage : interdite (règle de Julien, jamais nager) ;
// - écart de hauteur ≥ 5 entre deux cases voisines = escalade : interdite (règle de Julien, jamais grimper) ;
// - eau peu profonde : permise à pied, coûteuse ; avec le chariot, très coûteuse (le chariot a ses propres limites
//   d'eau, données pathfinding_desc pas lues : À vérifier en jeu) ;
// - case au relief inconnu (morceau jamais vu) : permise mais coûteuse, le chemin est recalculé à chaque tronçon avec
//   le relief lu en route ;
// - cases « bloquées » : là où le bot est resté coincé (bâtiment, arbre, rocher : le relief ne les montre pas).
public sealed record HexPathOptions
{
    public bool WithCart { get; init; }

    public IReadOnlySet<(int E, int N)> Blocked { get; init; } = new HashSet<(int, int)>();

    // Coût ajouté pour entrer dans une case (null : rien).
    public Func<(int E, int N), double>? ExtraCost { get; init; }

    // Le relief inconnu est permis (coûteux). Faux : chemin seulement sur le relief connu.
    public bool AllowUnknown { get; init; } = true;

    // Arrivée acceptée à cette distance (en cases) du but : le but peut être un bâtiment ou une case pas praticable.
    public int GoalTolerance { get; init; } = 2;

    // Plafond de cases explorées (≈ 1 000 cases de trajet de large) : au-delà, « pas de chemin ».
    public int MaxExpanded { get; init; } = 400_000;
}

public sealed record HexPathResult(IReadOnlyList<(int E, int N)> Cells, string? Refusal, int Expanded, int UnknownCells, int ShallowCells)
{
    public bool Found => Refusal is null && Cells.Count > 0;
}

public static class HexPathfinder
{
    public const int ClimbStep = PathCheck.ClimbStep;
    public const int SwimDepth = PathCheck.SwimDepth;

    // Coûts d'un pas (1 = un pas sur la terre ferme et plate).
    public const double ShallowCost = 1.5;
    public const double ShallowCartCost = 8;
    public const double UnknownCost = 2;
    public const double SlopeCost = 0.15;

    // Case d'eau profonde quittée par un personnage qui y est déjà.
    public const double SwimOutCost = 50;

    // Case au bord d'un danger (eau profonde ou marche ≥ 5 à côté) : le contrôle en ligne droite regarde aussi à ± 1 case,
    // le chemin garde donc une case de marge quand il le peut.
    public const double EdgeCost = 3;

    public static bool NearDanger(int e, int n, (short Elevation, short Water) here, Func<int, int, (short Elevation, short Water)?> cell)
    {
        foreach (var (ne, nn) in Neighbors(e, n))
        {
            if (cell(ne, nn) is { } v && (v.Water - v.Elevation >= SwimDepth || Math.Abs(v.Elevation - here.Elevation) >= ClimbStep))
            {
                return true;
            }
        }
        return false;
    }

    // Les 6 voisins d'une grande case (coordonnées décalées, rangées impaires poussées vers l'est).
    public static IEnumerable<(int E, int N)> Neighbors(int e, int n)
    {
        yield return (e + 1, n);
        yield return (e - 1, n);
        var shift = (n & 1) == 0 ? -1 : 0;
        yield return (e + shift, n + 1);
        yield return (e + shift + 1, n + 1);
        yield return (e + shift, n - 1);
        yield return (e + shift + 1, n - 1);
    }

    // Coordonnées hexagonales (axiales) d'une case décalée (division vers le bas, comme le serveur pour z ≥ 0).
    public static (int Q, int R) ToAxial(int e, int n) => (e - (int)Math.Floor(n / 2.0), n);

    // Nombre de pas entre deux cases.
    public static int Distance((int E, int N) a, (int E, int N) b)
    {
        var (aq, ar) = ToAxial(a.E, a.N);
        var (bq, br) = ToAxial(b.E, b.N);
        var dq = aq - bq;
        var dr = ar - br;
        return (Math.Abs(dq) + Math.Abs(dr) + Math.Abs(dq + dr)) / 2;
    }

    // Case du personnage (ou d'un point) : partie entière des coordonnées de l'écran.
    public static (int E, int N) CellOf(double east, double north) => ((int)Math.Floor(east), (int)Math.Floor(north));

    // Hauteur où marche le joueur (serveur : player_surface_elevation).
    public static int Surface((short Elevation, short Water) c) => c.Water - c.Elevation >= SwimDepth ? c.Water : c.Elevation;

    // Pas permis de a vers b ? (null = permis, sinon la raison.)
    public static string? StepRefusal((short Elevation, short Water)? a, (short Elevation, short Water)? b, bool allowUnknown)
    {
        // Depuis ou vers une case inconnue, l'escalade ne peut pas être jugée : le chemin peut être faux, mais chaque tronçon
        // est revérifié en ligne droite (PathCheck) sur le relief lu en route avant d'être marché.
        if (b is not { } to)
        {
            return allowUnknown ? null : "relief inconnu";
        }
        if (to.Water - to.Elevation >= SwimDepth)
        {
            // Personnage déjà dans l'eau : il doit pouvoir en sortir (coûteux : par le bord le plus proche). Jamais y entrer.
            return a is { } wet && wet.Water - wet.Elevation >= SwimDepth ? null : "eau profonde";
        }
        // Départ en eau profonde : hauteur de l'eau (Surface), une berge haute reste une escalade.
        if (a is { } from && (from.Water - from.Elevation >= SwimDepth
            ? to.Elevation - from.Water >= ClimbStep
            : Math.Abs(to.Elevation - from.Elevation) >= ClimbStep))
        {
            return "escalade";
        }
        return null;
    }

    // Chemin le plus sûr et le plus court (A*), de start à une case à GoalTolerance au plus de goal.
    // Les cases rendues vont de la case après start jusqu'à l'arrivée (vide si déjà arrivé).
    public static HexPathResult Find((int E, int N) start, (int E, int N) goal,
        Func<int, int, (short Elevation, short Water)?> cell, HexPathOptions? options = null)
    {
        options ??= new HexPathOptions();
        if (Distance(start, goal) <= options.GoalTolerance)
        {
            return new HexPathResult([], null, 0, 0, 0);
        }
        var open = new PriorityQueue<(int E, int N), double>();
        var cost = new Dictionary<(int, int), double> { [start] = 0 };
        var came = new Dictionary<(int, int), (int, int)>();
        var closed = new HashSet<(int, int)>();
        open.Enqueue(start, Distance(start, goal));
        var expanded = 0;
        (int E, int N)? reached = null;
        while (open.TryDequeue(out var current, out _))
        {
            if (!closed.Add(current))
            {
                continue;
            }
            if (Distance(current, goal) <= options.GoalTolerance)
            {
                reached = current;
                break;
            }
            if (++expanded > options.MaxExpanded)
            {
                return new HexPathResult([], $"pas de chemin trouvé en {options.MaxExpanded} cases explorées (trop loin ou fermé)", expanded, 0, 0);
            }
            var here = cell(current.E, current.N);
            var g = cost[current];
            foreach (var next in Neighbors(current.E, current.N))
            {
                if (closed.Contains(next) || options.Blocked.Contains(next))
                {
                    continue;
                }
                var there = cell(next.E, next.N);
                if (StepRefusal(here, there, options.AllowUnknown) is not null)
                {
                    continue;
                }
                var step = 1.0 + (options.ExtraCost?.Invoke(next) ?? 0);
                if (there is not { } t)
                {
                    step += UnknownCost;
                }
                else
                {
                    if (t.Water - t.Elevation >= SwimDepth)
                    {
                        step += SwimOutCost;
                    }
                    else if (t.Water > t.Elevation)
                    {
                        step += options.WithCart ? ShallowCartCost : ShallowCost;
                    }
                    if (here is { } h)
                    {
                        step += SlopeCost * Math.Abs(t.Elevation - h.Elevation);
                    }
                    if (NearDanger(next.E, next.N, t, cell))
                    {
                        step += EdgeCost;
                    }
                }
                var ng = g + step;
                if (cost.TryGetValue(next, out var old) && old <= ng)
                {
                    continue;
                }
                cost[next] = ng;
                came[next] = current;
                open.Enqueue(next, ng + Distance(next, goal));
            }
        }
        if (reached is not { } end)
        {
            return new HexPathResult([], "pas de chemin sans nage ni escalade (relief connu et cases bloquées)", expanded, 0, 0);
        }
        var path = new List<(int E, int N)>();
        for (var c = end; c != start; c = came[c])
        {
            path.Add(c);
        }
        path.Reverse();
        var unknown = 0;
        var shallow = 0;
        foreach (var c in path)
        {
            if (cell(c.E, c.N) is not { } v)
            {
                unknown++;
            }
            else if (v.Water > v.Elevation)
            {
                shallow++;
            }
        }
        return new HexPathResult(path, null, expanded, unknown, shallow);
    }
}

// Chantier 5b : découpe du chemin en tronçons pour la marche du jeu (« Set destination » sur la grande carte, ≤ 30 cases).
// Chaque tronçon est le point le plus loin du chemin, à maxLeg cases au plus, que PathCheck accepte en ligne droite
// (la même vérification que le trajet de la fenêtre : elle ne refusera donc pas le tronçon).
public static class TripLegs
{
    // Longueur d'un tronçon : sous le plafond de 30 cases de PathCheck, et dans les ~21 cases de relief lu en direct
    // autour du personnage (TerrainChunk.ChunksAround).
    public const double DefaultMaxLeg = 20;

    public sealed record Leg(double East, double North, int PathIndex, string Detail);

    // Point visé : centre de la case.
    public static (double East, double North) Center((int E, int N) c) => (c.E + 0.5, c.N + 0.5);

    public static Leg? Next(IReadOnlyList<(int E, int N)> path, double fromEast, double fromNorth,
        Func<int, int, (short Elevation, short Water)?> cell, double maxLeg = DefaultMaxLeg, IReadOnlySet<(int E, int N)>? blocked = null)
    {
        if (path.Count == 0)
        {
            return null;
        }
        // Dernier point du chemin à portée de tronçon.
        var last = -1;
        for (var i = 0; i < path.Count; i++)
        {
            var (e, n) = Center(path[i]);
            if (Dist(fromEast, fromNorth, e, n) > maxLeg)
            {
                break;
            }
            last = i;
        }
        for (var i = last; i >= 0; i--)
        {
            var (e, n) = Center(path[i]);
            if (Dist(fromEast, fromNorth, e, n) < 1)
            {
                break;
            }
            if (blocked is { Count: > 0 } && LineCells(fromEast, fromNorth, e, n).Any(blocked.Contains))
            {
                continue;
            }
            var check = PathCheck.Check(fromEast, fromNorth, e, n, cell, maxLeg + 1);
            if (check.Allowed)
            {
                return new Leg(e, n, i, check.Detail);
            }
        }
        // Simulateur 22/12 : au bord d'une eau profonde ou d'une marche, la marge d'une case refuse tout. Pas court (3 cases au plus,
        // clic au sol) qui ne s'approche pas du danger ; la fenêtre accepte le même (PathCheck.CheckLeg).
        for (var i = last; i >= 0; i--)
        {
            var (e, n) = Center(path[i]);
            if (Dist(fromEast, fromNorth, e, n) is < 1 or > PathCheck.ShortLeg || blocked is { Count: > 0 } && LineCells(fromEast, fromNorth, e, n).Any(blocked.Contains))
            {
                continue;
            }
            var check = PathCheck.CheckLeg(fromEast, fromNorth, e, n, cell, maxLeg + 1);
            if (check.Allowed)
            {
                return new Leg(e, n, i, check.Detail);
            }
        }
        // Aucun point vérifiable en ligne droite (relief pas encore lu, virage serré) : pas de tronçon. La fenêtre referait le
        // même contrôle et refuserait ; la tâche attend le relief puis recalcule (relecture du 21/12).
        return null;
    }

    // Cases traversées par la ligne droite (pas de 0,25 case), dans l'ordre, sans la case de départ.
    public static IEnumerable<(int E, int N)> LineCells(double fromEast, double fromNorth, double toEast, double toNorth)
    {
        var start = HexPathfinder.CellOf(fromEast, fromNorth);
        var last = start;
        var steps = Math.Max(1, (int)Math.Ceiling(Dist(fromEast, fromNorth, toEast, toNorth) / 0.25));
        for (var i = 1; i <= steps; i++)
        {
            var t = i / (double)steps;
            var c = HexPathfinder.CellOf(fromEast + (toEast - fromEast) * t, fromNorth + (toNorth - fromNorth) * t);
            if (c != last && c != start)
            {
                yield return c;
            }
            last = c;
        }
    }

    public static double Dist(double e1, double n1, double e2, double n2) => Math.Sqrt((e1 - e2) * (e1 - e2) + (n1 - n2) * (n1 - n2));
}

// Où aller : la colonie (claim) lue sur le serveur, par son nom (« Riverwood »), sinon une position réglée à la main.
public static class TripDestinations
{
    public static ClaimInfo? FindClaim(IEnumerable<ClaimInfo> claims, string name) =>
        claims.FirstOrDefault(c => c.Position is not null && string.Equals(c.Name.Trim(), name.Trim(), StringComparison.OrdinalIgnoreCase))
        ?? claims.FirstOrDefault(c => c.Position is not null && c.Name.Contains(name.Trim(), StringComparison.OrdinalIgnoreCase));

    // Coordonnées de l'écran (E, N) de la colonie, null si pas lue.
    public static (double East, double North)? ClaimCenter(IEnumerable<ClaimInfo> claims, string name) =>
        FindClaim(claims, name)?.Position is { } p ? (p.ScreenEast, p.ScreenNorth) : null;
}
