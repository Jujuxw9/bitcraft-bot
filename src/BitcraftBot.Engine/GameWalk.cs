using BitcraftBot.Server.World;

namespace BitcraftBot.Engine;

// 27/12 (essai de Julien, v0.5.33) : le bot n'envoyait que des points joignables en ligne droite, loin de tout bord : au pied d'une
// falaise, 20 clics de 1 à 4 cases en 3 minutes, pour rien. Le jeu cherche pourtant son chemin lui-même (WorldPathFinder.cs, fiche
// client-profond/05-deplacement.md, 2.2) : un clic sur la grande carte suffit, même derrière une falaise, tant que le détour reste
// dans la zone qu'il regarde. Cette classe dit si le jeu trouvera, avec des limites plus serrées que les siennes. Pur, sans écran.
//
// Règles du jeu : zone de 0,5 fois la distance de chaque côté, 0,3 derrière et 0,3 au-delà (distance comptée : 4 cases au moins) ;
// 2 000 petites cases examinées (environ 220 grandes) ; marche de 6 à pied, de 5 avec le chariot ; à pied il nage, le chariot jamais.
public static class GameWalk
{
    public const int StepOnFoot = 6;
    public const int StepWithCart = 5;

    // Plus serré que le jeu : ce qui passe ici passe aussi chez lui.
    private const double Side = 0.45;
    private const double Behind = 0.25;
    private const double MinSpan = 4;
    public const int MaxExpanded = 150;

    // Tronçon le plus long demandé en un clic : le relief est chargé dans le jeu à 64 cases au moins, PathCheck en permet 30.
    public const double MaxLeg = 28;

    // Plus près, la grande carte ne sert pas (icône du joueur).
    public const double MinLeg = WalkRule.GroundCases + 0.1;

    // Chemin que le jeu prendra de « from » à « to » (cases après la première), ou null : pas sûr qu'il arrive, ou il passerait par
    // l'eau profonde, une case de « forbidden » (coin dangereux, virages coupés compris) ou de « blocked » (obstacle appris).
    public static IReadOnlyList<(int E, int N)>? Path((int E, int N) from, (int E, int N) to,
        Func<int, int, (short Elevation, short Water)?> cell, bool withCart, Func<(int E, int N), bool>? forbidden = null,
        Func<(int E, int N), bool>? blocked = null)
    {
        if (from == to)
        {
            return null;
        }
        var (e0, n0) = TripLegs.Center(from);
        var (e1, n1) = TripLegs.Center(to);
        var length = TripLegs.Dist(e0, n0, e1, n1);
        var span = Math.Max(length, MinSpan);
        var (ux, uy) = ((e1 - e0) / length, (n1 - n0) / length);
        bool InZone((int E, int N) c)
        {
            var (e, n) = TripLegs.Center(c);
            var along = (e - e0) * ux + (n - n0) * uy;
            var side = Math.Abs((n - n0) * ux - (e - e0) * uy);
            return side <= Side * span && along >= -Behind * span && along <= length + Behind * span;
        }
        var maxStep = withCart ? StepWithCart : StepOnFoot;
        var open = new PriorityQueue<(int E, int N), double>();
        var cost = new Dictionary<(int E, int N), double> { [from] = 0 };
        var came = new Dictionary<(int E, int N), (int E, int N)>();
        var closed = new HashSet<(int E, int N)>();
        open.Enqueue(from, 0);
        while (open.TryDequeue(out var current, out _))
        {
            if (!closed.Add(current))
            {
                continue;
            }
            if (current == to)
            {
                break;
            }
            if (closed.Count > MaxExpanded || cell(current.E, current.N) is not { } here)
            {
                return null;
            }
            foreach (var next in HexPathfinder.Neighbors(current.E, current.N))
            {
                if (closed.Contains(next) || !InZone(next) || cell(next.E, next.N) is not { } there)
                {
                    continue;
                }
                var deep = Deep(there);
                if (deep && withCart || Math.Abs(HexPathfinder.Surface(there) - HexPathfinder.Surface(here)) > maxStep)
                {
                    continue;
                }
                // Coûts du jeu : sol 0,72, nage 1,18, estimation du reste 1 par pas (il fonce vers le but).
                var g = cost[current] + (deep ? 1.18 : 0.72);
                if (cost.TryGetValue(next, out var old) && old <= g)
                {
                    continue;
                }
                cost[next] = g;
                came[next] = current;
                open.Enqueue(next, g + HexPathfinder.Distance(next, to));
            }
        }
        if (!closed.Contains(to))
        {
            return null;
        }
        var path = new List<(int E, int N)>();
        for (var c = to; c != from; c = came[c])
        {
            path.Add(c);
        }
        path.Reverse();
        if (path.Any(c => blocked?.Invoke(c) == true))
        {
            return null;
        }
        // Le jeu coupe les virages, et à pied même par l'eau profonde : ni le chemin ni un raccourci ne doit toucher ces cases.
        bool Never((int E, int N) c) => forbidden?.Invoke(c) == true || !withCart && cell(c.E, c.N) is { } v && Deep(v);
        return (forbidden is not null || !withCart) && Touches([from, .. path], Never) ? null : path;
    }

    private static bool Touches(List<(int E, int N)> path, Func<(int E, int N), bool> never)
    {
        // Même case vue par beaucoup de raccourcis : jugée une fois.
        var known = new Dictionary<(int E, int N), bool>();
        bool Bad((int E, int N) c) => known.TryGetValue(c, out var bad) ? bad : known[c] = never(c);
        if (path.Skip(1).Any(Bad))
        {
            return true;
        }
        for (var i = 0; i < path.Count; i++)
        {
            var (e, n) = TripLegs.Center(path[i]);
            for (var j = i + 2; j < path.Count; j++)
            {
                var (e2, n2) = TripLegs.Center(path[j]);
                if (TripLegs.LineCells(e, n, e2, n2).Any(Bad))
                {
                    return true;
                }
            }
        }
        return false;
    }

    private static bool Deep((short Elevation, short Water) c) => c.Water - c.Elevation >= PathCheck.SwimDepth;

    // Le point du chemin le plus avancé que le jeu atteindra en un seul clic, au-delà de « after » (point déjà joignable en ligne
    // droite, -1 : aucun). null : aucun.
    public static TripLegs.Leg? Next(IReadOnlyList<(int E, int N)> path, double fromEast, double fromNorth,
        Func<int, int, (short Elevation, short Water)?> cell, bool withCart, int after, Func<(int E, int N), bool>? forbidden = null,
        Func<(int E, int N), bool>? blocked = null)
    {
        var from = HexPathfinder.CellOf(fromEast, fromNorth);
        for (var i = path.Count - 1; i > after; i--)
        {
            var (e, n) = TripLegs.Center(path[i]);
            if (TripLegs.Dist(fromEast, fromNorth, e, n) is < MinLeg or > MaxLeg)
            {
                continue;
            }
            if (Path(from, path[i], cell, withCart, forbidden, blocked) is { } route)
            {
                return new TripLegs.Leg(e, n, i, $"chemin du jeu, {route.Count} pas") { Route = route };
            }
        }
        return null;
    }
}
