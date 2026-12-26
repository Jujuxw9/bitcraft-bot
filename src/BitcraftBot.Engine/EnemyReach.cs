using BitcraftBot.Server.World;

namespace BitcraftBot.Engine;

// 26/12 (Julien) : un ennemi peut-il descendre (ou monter) jusqu'à une case ? Règles du jeu officiel (MobMonitorClient, commit 2b54b02) :
// - une cible sans chemin à pied n'intéresse pas l'ennemi, vérifié toutes les secondes (AIState.cs:99-149) ;
// - pas refusé d'une grande case à sa voisine : écart de hauteur au-delà de sa limite (Enemies.MaxStepOf), eau d'arrivée de plus de
//   2 de profondeur, ou écart du niveau de l'eau de plus de 2 entre deux cases dans l'eau (WorldPathFinder.cs, IsImpassableCliff) ;
// - au contact (≈ 0,5 case entre les centres), il attaque même par-dessus une marche (AIState.cs:126).
// - le chemin n'est cherché que dans un couloir autour de la ligne droite, large d'une demi-distance (WorldPathFinder.cs, IsTileInRange) :
//   un long détour n'existe pas pour lui. Essai du 26/12 : Alpha Jakyl à 8-9 cases sur une butte, détour de 35 pas, jamais lancé.
// Deux questions : MayReachNow (peut-il m'attaquer d'où il est, pour la fuite) et MayReach (peut-il y arriver cette nuit, en errant
// de proche en proche, pour le choix des cases ; sans couloir).
// Toujours du côté de la prudence : vrai si le relief manque, si l'espèce n'est pas connue, si l'ennemi est au bord de deux cases ;
// bâtiments, arbres et lumière, qui l'arrêtent aussi, sont ignorés, comme la limite de 1 000 points de la recherche du jeu.
public sealed class EnemyReach
{
    // Eau : mêmes valeurs pour tous les ennemis agressifs (pathfinding_desc, lu le 26/12).
    public const int MaxWater = 2;
    public const int MaxWaterStep = 2;

    // Le personnage peut être à 2 cases de l'arbre (ou de la case jugée), et le contact passe d'une case à sa voisine.
    public const int AroundSteps = 3;

    // Errance de 16,7 cases autour de sa horde (33,4 au plus d'un bord à l'autre), puis poursuite de 16,7 : jamais plus loin de sa place.
    public const int RangeCells = 52;

    // Au-delà, le relief a pu être lu entre-temps et l'ennemi a pu bouger : calcul refait.
    private const int MovedSteps = 8;
    private static readonly TimeSpan KeepFor = TimeSpan.FromSeconds(30);

    // Couloir du jeu : une demi-distance de chaque côté, distance comptée 3,85 cases au moins ; marge ajoutée ici : un quart et une case.
    private const double CorridorSide = 0.5 * 1.25;
    private const double CorridorMargin = 1;
    private const double CorridorMinDistance = 3.85;
    private const double RowHeight = 0.8660254;

    private sealed record Area((int E, int N) From, int MaxStep, DateTimeOffset At, HashSet<(int E, int N)> Cells);

    private readonly Dictionary<ulong, Area> _areas = [];
    private readonly Lock _lock = new();

    // Pas permis d'une grande case à sa voisine. Relief inconnu = permis (doute).
    public static bool CanStep((short Elevation, short Water)? a, (short Elevation, short Water)? b, int maxStep)
    {
        if (b is not { } to)
        {
            return true;
        }
        if (Depth(to) > MaxWater)
        {
            return false;
        }
        if (a is not { } from)
        {
            return true;
        }
        return Depth(from) > 0 && Depth(to) > 0
            ? Math.Abs(from.Water - to.Water) <= MaxWaterStep
            : Math.Abs(HexPathfinder.Surface(from) - HexPathfinder.Surface(to)) <= maxStep;
    }

    private static int Depth((short Elevation, short Water) c) => Math.Max(0, c.Water - c.Elevation);

    // Faux seulement si c'est sûr : aucune case à AroundSteps pas de « target » n'est joignable par cet ennemi.
    // terrain : appelé seulement si le calcul est à refaire ; null = relief pas lu (donc vrai).
    public bool MayReach(EnemyInfo enemy, ServerPosition target, Func<Func<int, int, (short Elevation, short Water)?>?> terrain, DateTimeOffset now)
    {
        if (Doubtful(enemy) || enemy.CellsFrom(target) > RangeCells - 2 * MovedSteps || AreaOf(enemy, terrain, now) is not { } area)
        {
            return true;
        }
        return TripLegs.CellsWithin(HexPathfinder.CellOf(target.ScreenEast, target.ScreenNorth), AroundSteps).Any(area.Contains);
    }

    // Déjà en chasse ou à l'affût : le jeu lui a trouvé un chemin, quoi que dise le calcul.
    private static bool Doubtful(EnemyInfo e) => e.ChasingMe || e.NoticedMe || e.PositionUnknown || e.MaxStep is null;

    // Faux seulement si c'est sûr : d'où il est, aucun chemin dans le couloir du jeu jusqu'à la case de « me » ou une voisine.
    public static bool MayReachNow(EnemyInfo enemy, ServerPosition me, Func<int, int, (short Elevation, short Water)?>? cell)
    {
        if (Doubtful(enemy) || cell is null)
        {
            return true;
        }
        // En marche : il est quelque part entre le début et la fin de son pas ; les deux bouts comptent.
        if (enemy.Destination is { } to && to != enemy.Position && MayReachNow(enemy with { Position = to, Destination = null }, me, cell))
        {
            return true;
        }
        var (ax, ay) = (enemy.Position.ScreenEast, enemy.Position.ScreenNorth * RowHeight);
        var (dx, dy) = (me.ScreenEast - ax, me.ScreenNorth * RowHeight - ay);
        var length2 = dx * dx + dy * dy;
        var width = CorridorSide * Math.Max(CorridorMinDistance, Math.Sqrt(length2)) + CorridorMargin;
        bool InCorridor((int E, int N) c)
        {
            var (e, n) = PathCheck.CenterOf(c.E, c.N);
            var (px, py) = (e - ax, n * RowHeight - ay);
            var t = length2 < 1e-9 ? 0 : Math.Clamp((px * dx + py * dy) / length2, 0, 1);
            var (ox, oy) = (px - t * dx, py - t * dy);
            return ox * ox + oy * oy <= width * width;
        }
        var goals = TripLegs.CellsWithin(HexPathfinder.CellOf(me.ScreenEast, me.ScreenNorth), 1).ToHashSet();
        return Flood(Seeds(enemy.Position), enemy.MaxStep!.Value, cell, InCorridor).Overlaps(goals);
    }

    public static Func<EnemyInfo, ServerPosition, bool> Now(IWorldView world) => (e, me) =>
        MayReachNow(e, me, world.TerrainAround(e.Position.ScreenEast, e.Position.ScreenNorth, RangeCells));

    public Func<EnemyInfo, ServerPosition, bool> In(IWorldView world) => (e, target) =>
        MayReach(e, target, () => world.TerrainAround(e.Position.ScreenEast, e.Position.ScreenNorth, RangeCells + 4), world.Now);

    // Pour la carte : cases à « radius » cases au plus de l'ennemi où il peut venir (mêmes règles que la sélection proposée).
    public HashSet<(int E, int N)> Threatened(EnemyInfo enemy, double radius, Func<int, int, (short Elevation, short Water)?>? terrain, DateTimeOffset now) =>
        TripLegs.CellsWithin(HexPathfinder.CellOf(enemy.Position.ScreenEast, enemy.Position.ScreenNorth), (int)Math.Ceiling(radius * 1.2) + 1)
            .Where(c =>
            {
                var (e, n) = PathCheck.CenterOf(c.E, c.N);
                var at = new ServerPosition(e * 3, n * 3);
                return at.ScreenDistanceTo(enemy.Position) <= radius && MayReach(enemy, at, () => terrain, now);
            }).ToHashSet();

    private HashSet<(int E, int N)>? AreaOf(EnemyInfo enemy, Func<Func<int, int, (short Elevation, short Water)?>?> terrain, DateTimeOffset now)
    {
        var seeds = Seeds(enemy.Position);
        var maxStep = enemy.MaxStep!.Value;
        lock (_lock)
        {
            if (_areas.TryGetValue(enemy.EntityId, out var known) && known.MaxStep == maxStep && now >= known.At && now - known.At < KeepFor
                && HexPathfinder.Distance(known.From, seeds[0]) <= MovedSteps && seeds.All(known.Cells.Contains))
            {
                return known.Cells;
            }
            if (terrain() is not { } cell)
            {
                return null;
            }
            foreach (var old in _areas.Where(a => now - a.Value.At >= KeepFor).Select(a => a.Key).ToList())
            {
                _areas.Remove(old);
            }
            var area = Flood(seeds, maxStep, cell, c => HexPathfinder.Distance(seeds[0], c) <= RangeCells);
            _areas[enemy.EntityId] = new Area(seeds[0], maxStep, now, area);
            return area;
        }
    }

    // Case de l'ennemi, puis celles à moins de 0,4 case de lui : au bord, il peut être sur l'une ou l'autre.
    private static List<(int E, int N)> Seeds(ServerPosition p)
    {
        var list = new List<(int E, int N)> { HexPathfinder.CellOf(p.ScreenEast, p.ScreenNorth) };
        for (var k = 0; k < 12; k++)
        {
            var c = HexPathfinder.CellOf(p.ScreenEast + 0.4 * Math.Cos(k * Math.PI / 6), p.ScreenNorth + 0.4 * Math.Sin(k * Math.PI / 6));
            if (!list.Contains(c))
            {
                list.Add(c);
            }
        }
        return list;
    }

    private static HashSet<(int E, int N)> Flood(List<(int E, int N)> seeds, int maxStep, Func<int, int, (short Elevation, short Water)?> cell,
        Func<(int E, int N), bool> within)
    {
        var seen = new HashSet<(int E, int N)>(seeds);
        var queue = new Queue<(int E, int N)>(seeds);
        while (queue.TryDequeue(out var c))
        {
            var here = cell(c.E, c.N);
            foreach (var n in HexPathfinder.Neighbors(c.E, c.N))
            {
                if (!seen.Contains(n) && within(n) && CanStep(here, cell(n.E, n.N), maxStep))
                {
                    seen.Add(n);
                    queue.Enqueue(n);
                }
            }
        }
        return seen;
    }
}
