using System.Text.Json;
using BitcraftBot.Server.World;

namespace BitcraftBot.Engine;

// 27/12 (Julien) : « cet arbre-là, puis celui-là, puis celui-là ». Un arbre précis choisi sur la carte, dans l'ordre des clics.
public sealed record TreePick(ulong EntityId, double X, double Z, string Name, int Tier)
{
    [System.Text.Json.Serialization.JsonIgnore]
    public ServerPosition At => new(X, Z);

    public static TreePick Of(NearbyResource r) => new(r.EntityId, r.Position.X, r.Position.Z, r.Name, r.Tier ?? 0);
}

// Liste ordonnée des arbres choisis. Un arbre coupé (ou plus là) en sort ; les autres y restent. Pur, sans fichier.
public sealed class PickedTrees
{
    private List<TreePick> _list = [];

    public IReadOnlyList<TreePick> List => _list;

    public int Count => _list.Count;

    public bool Contains(ulong id) => _list.Any(p => p.EntityId == id);

    // Clic sur une grande case : l'arbre suivant de la case pas encore choisi ; tous déjà choisis : la case est vidée.
    // Rend l'arbre ajouté, ou null (retirés, ou rien à choisir).
    public TreePick? Click(IReadOnlyList<TreePick> inCell)
    {
        if (inCell.FirstOrDefault(t => !Contains(t.EntityId)) is { } next)
        {
            _list = [.. _list, next];
            return next;
        }
        _list = _list.Where(p => inCell.All(t => t.EntityId != p.EntityId)).ToList();
        return null;
    }

    public bool Remove(ulong id)
    {
        var before = _list.Count;
        _list = _list.Where(p => p.EntityId != id).ToList();
        return _list.Count != before;
    }

    public void Clear() => _list = [];

    public string Save() => JsonSerializer.Serialize(_list);

    // Faux : illisible (la liste devient vide).
    public bool Load(string json)
    {
        try
        {
            _list = (JsonSerializer.Deserialize<List<TreePick>>(json) ?? []).Where(p => p is { EntityId: > 0 }).DistinctBy(p => p.EntityId).ToList();
            return true;
        }
        catch (JsonException)
        {
            _list = [];
            return false;
        }
    }
}

// Règles pour un arbre choisi à la main. Pente et eau à côté sont permises (c'est Julien qui décide) ; jamais un arbre planté, fertile
// ou collé à un arbre planté, jamais un coin dangereux, jamais un arbre où le chariot n'arrive pas.
public static class PickRule
{
    // Le chariot doit s'arrêter à cette distance de l'arbre au plus (cases), à peu près à la même hauteur : il reste à portée de coupe.
    public const double StopCases = 2;
    public const int StopRise = 6;

    // null : l'arbre peut être choisi.
    public static string? WhyNot(TreeVerdict? verdict) => verdict switch
    {
        null => "cet arbre n'est pas du palier choisi, ou il est déjà coupé",
        TreeVerdict.NotWild => "arbre planté ou pas sauvage, jamais touché",
        TreeVerdict.NearPlanted => $"à {HarvestWoodLoop.PlantedGuardCases:0} cases ou moins d'un arbre planté : le coup pourrait partir dessus",
        TreeVerdict.Dangerous => "coin dangereux pour le moment",
        _ => null,
    };

    // Où amener le chariot pour cet arbre : la case joignable la plus proche de lui. Null : le chariot n'y arrive pas.
    // reachable : cases où le chariot va depuis le départ (CutArea.CartReachable).
    public static (int E, int N)? Stop(ServerPosition tree, IReadOnlySet<(int E, int N)> reachable, Func<int, int, (short Elevation, short Water)?> terrain)
    {
        var cell = CutArea.CellOf(tree);
        var ground = terrain(cell.E, cell.N);
        return TripLegs.CellsWithin(cell, (int)StopCases)
            .Where(c => reachable.Contains(c) && (ground is not { } g || terrain(c.E, c.N) is { } t && Math.Abs(HexPathfinder.Surface(t) - HexPathfinder.Surface(g)) <= StopRise))
            .OrderBy(c => HexPathfinder.Distance(c, cell))
            .Select(c => ((int E, int N)?)c).FirstOrDefault();
    }
}
