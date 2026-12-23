using BitcraftBot.Server.World;

namespace BitcraftBot.Sim;

// 23/12 : ce que rendent les roches et les plantes T1 et T2, et les petits objets qui apparaissent en frappant. Données du jeu 1.1
// (BitCraft_GameData : resource_desc, extraction_recipe_desc, item_list_desc, placeable_growth_desc). Pas repris : le dernier objet donné à
// la chute (fleurs 1, champignons 5) et les butins rares.
public sealed record SimFacts(int Health, double PerPoint, int Item, bool IsCargo, TimeSpan Regrow);

public static class SimHarvest
{
    private static SimFacts F(int health, double perPoint, int item, bool cargo, int minutes) =>
        new(health, perPoint, item, cargo, TimeSpan.FromMinutes(minutes));

    private static readonly Dictionary<int, SimFacts> Facts = new()
    {
        // Pierre (cargo « Stone Chunk »).
        [40] = F(2_840, 0.01, 2000, true, 10),
        [41] = F(14_200, 0.01, 2000, true, 10),
        [42] = F(15_000, 0.01, 2000, true, 10),
        [43] = F(15_000, 0.01, 2000, true, 10),
        [44] = F(15_000, 0.01, 2000, true, 10),
        [45] = F(30_000, 0.01, 2000, true, 10),
        [46] = F(3_520, 0.0084, 2002, true, 30),
        [48] = F(3_520, 0.0084, 2002, true, 30),
        // Fibres (cargo « Plant Roots »).
        [2] = F(1_100, 0.012, 652981079, true, 10),
        [125] = F(2_000, 0.01008, 192409188, true, 10),
        [127] = F(1_410, 0.01008, 192409188, true, 30),
        // Fleurs, baies, champignons (objets).
        [88] = F(570, 0.05, 1130005, false, 10),
        [89] = F(550, 0.05, 1130005, false, 10),
        [2144918116] = F(550, 0.05, 1130005, false, 10),
        [73] = F(850, 0.08, 1130004, false, 10),
        [74] = F(550, 0.08, 523443621, false, 10),
        [87] = F(950, 0.04202, 2130005, false, 10),
        [94] = F(705, 0.04202, 2130005, false, 30),
        [80] = F(1_500, 0.06723, 2130004, false, 10),
        [79] = F(950, 0.06723, 845762855, false, 180),
    };

    private static readonly HashSet<int> Picked = Facts.Values.Where(f => !f.IsCargo).Select(f => f.Item).ToHashSet();

    public static bool IsPicked(int item) => Picked.Contains(item);

    // Null : bois, ou palier pas repris ici (le simulateur garde alors ses réglages).
    public static SimFacts? Of(SimTree tree) => tree.Kind == HarvestKind.Bois ? null : Facts.GetValueOrDefault(tree.ResourceId);

    // Objet, chance par point de dégât, durée. Les jeunes pins n'en font pas ; les plantes non plus.
    public static IEnumerable<(int Placeable, double Chance, TimeSpan Life)> Drops(SimTree tree)
    {
        var (tree30, rock120) = (TimeSpan.FromSeconds(30), TimeSpan.FromSeconds(120));
        if (tree.Kind == HarvestKind.Bois && tree is { Young: false, Planted: false })
        {
            yield return (955892384, 0.0032249624, tree30);
            yield return (27770333, 0.001289985, tree30);
        }
        else if (tree.Kind == HarvestKind.Pierre)
        {
            yield return (745670695, 0.0000588, rock120);
            yield return (135703562, 0.000504, rock120);
        }
    }
}
