using System.Text.Json;
using BitcraftBot.Server.Aim;
using BitcraftBot.Server.World;

namespace BitcraftBot.Engine;

// 24/12 (Julien) : passage du chariot d'une grande case à sa voisine, d'après le code et les données officiels du jeu.
// deployable_move.rs : eau de la case hors [min_water_depth, max_water_depth] = refus ; deux cases dans l'eau : écart du niveau
// de marche ≤ max_swim_height_delta ; sinon écart ≤ climb_up / climb_down. pathfinding_desc (BitCraft_GameData, lu le 24/12) :
// Cart (I), (II), (III) et Rickshaw : eau 0 à 4, écart dans l'eau 4, marche +5 / -5. Wagon : 2, 3, ±2 ; Trader Cart : 2, 3, ±3
// (pas gérés). Niveau de marche (terrain_cell.rs, player_surface_elevation) : surface de l'eau si nage (profondeur ≥ 5), sinon sol.
public static class CartPass
{
    public const int MaxStep = 5;
    public const int MaxWater = 4;
    public const int MaxWaterStep = 4;

    // null : relief d'une des deux cases pas connu (jamais montré comme passable).
    public static bool? Between((short Elevation, short Water)? a, (short Elevation, short Water)? b)
    {
        if (a is not { } x || b is not { } y)
        {
            return null;
        }
        int dx = Depth(x), dy = Depth(y);
        if (dx > MaxWater || dy > MaxWater)
        {
            return false;
        }
        var step = Math.Abs(Walk(x) - Walk(y));
        return dx > 0 && dy > 0 ? step <= MaxWaterStep : step <= MaxStep;
    }

    private static int Depth((short Elevation, short Water) c) => Math.Max(0, c.Water - c.Elevation);

    private static int Walk((short Elevation, short Water) c) => Depth(c) >= PathCheck.SwimDepth ? c.Water : c.Elevation;
}

// 24/12 (Julien) : cases de coupe choisies sur la carte de l'onglet Nuit. Le bot propose une sélection, Julien la retouche case
// par case ; la nuit, le bot ne coupe que les arbres de ces cases (grandes cases du jeu, celles des coordonnées N et E).
// Aucune case choisie : choix automatique autour de la base, comme avant. Trajets vers le stash et fuite : pas limités.
public sealed class CutArea
{
    private readonly HashSet<(int E, int N)> _cells = [];

    public IReadOnlySet<(int E, int N)> Cells => _cells;

    public int Count => _cells.Count;

    public static (int E, int N) CellOf(ServerPosition p)
    {
        var c = WorldGeometry.CellOfFixed(p);
        return (c.East, c.North);
    }

    public bool Contains(ServerPosition p) => _cells.Contains(CellOf(p));

    public bool Add((int E, int N) cell) => _cells.Add(cell);

    public bool Remove((int E, int N) cell) => _cells.Remove(cell);

    public void Clear() => _cells.Clear();

    public void Set(IEnumerable<(int E, int N)> cells)
    {
        _cells.Clear();
        _cells.UnionWith(cells);
    }

    public string Save() => JsonSerializer.Serialize(new Saved(1, _cells.OrderBy(c => c.N).ThenBy(c => c.E).Select(c => new[] { c.E, c.N }).ToList()));

    // Texte illisible ou d'un autre format : ignoré (false), la sélection reste telle quelle.
    public bool Load(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return false;
        }
        try
        {
            var s = JsonSerializer.Deserialize<Saved>(json);
            if (s is null || s.Version != 1 || s.Cells is null)
            {
                return false;
            }
            Set(s.Cells.Where(c => c is { Length: 2 }).Select(c => (c[0], c[1])));
            return true;
        }
        catch (JsonException)
        {
            return false;
        }
    }

    private sealed record Saved(int Version, List<int[]>? Cells);

    // Cases où le chariot peut aller depuis « from » sans quitter le relief connu, à radius cases au plus de « center ».
    public static HashSet<(int E, int N)> CartReachable(ServerPosition from, ServerPosition center, double radius,
        Func<int, int, (short Elevation, short Water)?> terrain)
    {
        var start = PathCheck.CellOf(from.ScreenEast, from.ScreenNorth);
        var seen = new HashSet<(int E, int N)>();
        if (terrain(start.E, start.N) is null)
        {
            return seen;
        }
        var queue = new Queue<(int E, int N)>();
        seen.Add(start);
        queue.Enqueue(start);
        while (queue.Count > 0)
        {
            var c = queue.Dequeue();
            foreach (var n in HexPathfinder.Neighbors(c.E, c.N))
            {
                if (seen.Contains(n) || Far(n) || CartPass.Between(terrain(c.E, c.N), terrain(n.E, n.N)) != true)
                {
                    continue;
                }
                seen.Add(n);
                queue.Enqueue(n);
            }
        }
        return seen;

        bool Far((int E, int N) c)
        {
            var (e, n) = PathCheck.CenterOf(c.E, c.N);
            return Math.Sqrt((e - center.ScreenEast) * (e - center.ScreenEast) + (n - center.ScreenNorth) * (n - center.ScreenNorth)) > radius;
        }
    }

    // Sélection proposée : cases des arbres que le bot couperait (palier, sauvages, loin d'un planté, terrain plat, hors coin
    // dangereux et loin d'un ennemi vu), où le chariot arrive depuis la base (la case de l'arbre ou une voisine). Les arbres près
    // de la base pas encore vérifiés sur place sont proposés : la nuit, le bot ne les coupe qu'après lecture en direct.
    public static HashSet<(int E, int N)> Propose(IEnumerable<NearbyResource> resources, int tier, ZoneCircuit zones,
        IReadOnlySet<(int E, int N)> reachable, IEnumerable<ServerPosition> enemies, DateTime nowUtc)
    {
        var foes = enemies.ToList();
        return Propose(resources, tier, zones, reachable, p => foes.Any(f => f.ScreenDistanceTo(p) <= zones.Settings.DangerRadius), nowUtc);
    }

    // 26/12 (Julien) : un ennemi que le relief empêche de venir n'écarte plus l'arbre (EnemyReach ; dans le doute, il l'écarte).
    public static HashSet<(int E, int N)> Propose(IEnumerable<NearbyResource> resources, int tier, ZoneCircuit zones,
        IReadOnlySet<(int E, int N)> reachable, IEnumerable<EnemyInfo> enemies, EnemyReach reach,
        Func<int, int, (short Elevation, short Water)?>? terrain, DateTimeOffset now)
    {
        var foes = enemies.Where(e => e.Aggressive).ToList();
        return Propose(resources, tier, zones, reachable, p => foes.Any(f => f.Position.ScreenDistanceTo(p) <= zones.Settings.DangerRadius
            && reach.MayReach(f, p, () => terrain, now)), now.UtcDateTime);
    }

    private static HashSet<(int E, int N)> Propose(IEnumerable<NearbyResource> resources, int tier, ZoneCircuit zones,
        IReadOnlySet<(int E, int N)> reachable, Func<ServerPosition, bool> threatened, DateTime nowUtc)
    {
        var all = resources.DistinctBy(r => r.EntityId).ToList();
        var guard = new PlantedGuard();
        var cells = new HashSet<(int E, int N)>();
        foreach (var r in all)
        {
            if (Judge(r, all, tier, zones, guard, nowUtc) is not (TreeVerdict.Kept or TreeVerdict.CheckOnSite)
                || threatened(r.Position))
            {
                continue;
            }
            var c = CellOf(r.Position);
            if (reachable.Contains(c) || HexPathfinder.Neighbors(c.E, c.N).Any(reachable.Contains))
            {
                cells.Add(c);
            }
        }
        return cells;
    }

    // Ce que le bot ferait de cet arbre (null : pas un arbre vivant du palier).
    public static TreeVerdict? Judge(NearbyResource r, IReadOnlyList<NearbyResource> all, int tier, ZoneCircuit zones, PlantedGuard guard, DateTime nowUtc)
    {
        if (!r.IsTree || r.Tier != tier || r.Health is <= 0)
        {
            return null;
        }
        // Près de la base, objets posés pas lus (ressource gardée en mémoire) : refusé tant que le bot n'est pas venu voir. Sur place,
        // la lecture en direct tranche. Montré à part (ni coupable ni écarté), seulement si les autres règles le garderaient.
        var onSite = false;
        if (!HarvestTargets.IsTarget(zones.Kind, r))
        {
            if (r.Planting != PlantingCheck.Unknown || !HarvestTargets.IsTarget(zones.Kind, r with { Planting = PlantingCheck.Clear }))
            {
                return TreeVerdict.NotWild;
            }
            onSite = true;
        }
        if (guard.Near(all, r) is not null)
        {
            return TreeVerdict.NearPlanted;
        }
        if (zones.IsDangerous(r.Position, nowUtc))
        {
            return TreeVerdict.Dangerous;
        }
        var m = zones.Measure(r.Position);
        return m.DeepWater ? TreeVerdict.DeepWater
            : m.Rise >= zones.Settings.FlatMaxRise ? TreeVerdict.Steep
            : onSite ? TreeVerdict.CheckOnSite
            : !m.Read ? TreeVerdict.KeptUnread
            : TreeVerdict.Kept;
    }
}

public enum TreeVerdict { Kept, KeptUnread, CheckOnSite, NotWild, NearPlanted, Dangerous, DeepWater, Steep }

// Décompte avant la nuit : arbres du palier dans les cases choisies, ceux que le bot peut couper, ceux qu'il écarte et pourquoi.
// D'après ce que le bot a déjà lu (direct + ressources gardées en mémoire). Le chemin est vérifié au trajet.
public sealed record CutAreaCount(int Tier, int Cells, int Total, int Kept, int Unread, int NotWild, int NearPlanted, int Steep,
    int DeepWater, int Dangerous, int CheckOnSite = 0)
{
    public int Refused => Total - Kept - CheckOnSite;

    public static CutAreaCount Of(CutArea area, IEnumerable<NearbyResource> resources, int tier, ZoneCircuit zones, DateTime nowUtc)
    {
        var all = resources.DistinctBy(r => r.EntityId).ToList();
        var guard = new PlantedGuard();
        var v = all.Where(r => area.Contains(r.Position)).Select(r => CutArea.Judge(r, all, tier, zones, guard, nowUtc)).OfType<TreeVerdict>().ToList();
        int N(TreeVerdict k) => v.Count(x => x == k);
        return new CutAreaCount(tier, area.Count, v.Count, N(TreeVerdict.Kept) + N(TreeVerdict.KeptUnread), N(TreeVerdict.KeptUnread),
            N(TreeVerdict.NotWild), N(TreeVerdict.NearPlanted), N(TreeVerdict.Steep), N(TreeVerdict.DeepWater), N(TreeVerdict.Dangerous),
            N(TreeVerdict.CheckOnSite));
    }

    // Raisons des arbres écartés, avec leur nombre (vide : aucun).
    public string Why
    {
        get
        {
            var why = new List<string>();
            void Say(int n, string what)
            {
                if (n > 0)
                {
                    why.Add($"{n} {what}");
                }
            }
            Say(Steep, "pente");
            Say(NearPlanted, "près d'un planté");
            Say(NotWild, "plantés ou pas sauvages");
            Say(DeepWater, "eau profonde");
            Say(Dangerous, "coin dangereux");
            return string.Join(", ", why);
        }
    }

    public string Text
    {
        get
        {
            if (Cells == 0)
            {
                return "Aucune case choisie : le bot choisit ses coins tout seul autour du stash.";
            }
            if (Total == 0)
            {
                return $"{Cells} case(s) choisie(s), aucun arbre T{Tier} connu dedans.";
            }
            return $"{Cells} case(s) : {Kept} arbre(s) T{Tier} coupable(s), {Refused} écarté(s){(Why.Length > 0 ? $" ({Why})" : "")}"
                + (CheckOnSite > 0 ? $" ; {CheckOnSite} près de la base, à vérifier sur place (objets posés pas encore lus)" : "")
                + (Unread > 0 ? $" ; {Unread} au relief pas encore lu" : "") + ".";
        }
    }
}
