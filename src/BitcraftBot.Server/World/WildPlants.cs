namespace BitcraftBot.Server.World;

// E-012 : SEULE porte pour décider qu'une plante peut être cueillie. Liste blanche, comme WildTrees et WildRocks : identifiant, nom,
// étiquette et palier exacts (données du jeu 1.1, resource_desc.json, lu le 22/12). Aucune de ces plantes ne peut être posée par un
// joueur : resource_placement_recipe_desc ne connaît que les pousses d'arbres, et les cultures sont des objets posés, pas des ressources.
// Seulement les plantes dont la forme cliquable a été mesurée (RockSight). Refusé : tout le reste (« Bountiful », racines
// profondes, plantes de caverne, céréales sauvages, plantes de saison, inconnu).
public static class WildPlants
{
    // InBag : la récolte est faite d'objets (sac, chèvre) ; faux : des racines, de taille cargo, qui vont au chariot comme un tronc.
    public sealed record Plant(string Name, string Tag, int Tier, bool InBag);

    public static readonly IReadOnlyDictionary<int, Plant> Allowed = new Dictionary<int, Plant>
    {
        // Plantes à fibres : racines (cargo).
        [2] = new("Bush", "Fiber Plant", 1, false),
        [125] = new("Ferns", "Fiber Plant", 2, false),
        [127] = new("Pine Weed", "Fiber Plant", 2, false),
        [130] = new("Ghost Succulent", "Fiber Plant", 3, false),
        [1917261269] = new("Jute", "Fiber Plant", 4, false),
        // Fleurs.
        [88] = new("Daisies", "Flower", 1, true),
        [89] = new("Lavender", "Flower", 1, true),
        [2144918116] = new("Daisy", "Flower", 1, true),
        [87] = new("Dandelions", "Flower", 2, true),
        [94] = new("Peppermint", "Flower", 2, true),
        [93] = new("Aloe", "Flower", 3, true),
        [95] = new("Snowdrop Flowers", "Flower", 3, true),
        [96] = new("Marigold", "Flower", 3, true),
        [97] = new("Thyme", "Flower", 3, true),
        [92] = new("Bluebell", "Flower", 4, true),
        [100] = new("Rosemary", "Flower", 4, true),
        // Baies.
        [73] = new("Strawberry Bush", "Berry", 1, true),
        [80] = new("Honeyberry Bush", "Berry", 2, true),
        [78] = new("Juniper Berry Bush", "Berry", 3, true),
        // Champignons.
        [74] = new("Button Mushrooms", "Mushroom", 1, true),
        [79] = new("Chanterelles", "Mushroom", 2, true),
        [1072537375] = new("Russala", "Mushroom", 3, true),
        [532077242] = new("Indigo Milk Cap", "Mushroom", 4, true),
    };

    // Baies et champignons crus T1 à T4 (item_desc) : des aliments pour le jeu. Ceux que le bot a cueillis sont une récolte à ranger,
    // sinon le sac ne se viderait jamais ; ceux que Julien avait au départ restent dans son sac (règle du 21/12).
    private static readonly HashSet<int> RawFood = [1130002, 1130004, 2130002, 2130004, 3130002, 3130004, 4130002, 4130004];

    public static bool IsRawFood(int itemId) => RawFood.Contains(itemId);

    // Quantité de chaque aliment cru dans le sac (null : sac pas lu). Relevée au départ : tout cela est à Julien.
    public static IReadOnlyDictionary<int, int>? RawFoodIn(BagLayout? bag) =>
        bag?.Pockets.Select(p => p.Contents).OfType<ItemStackInfo>().Where(s => !s.IsCargo && IsRawFood(s.ItemId))
            .GroupBy(s => s.ItemId).ToDictionary(g => g.Key, g => g.Sum(s => s.Quantity));

    public static bool HasTier(int tier) => Allowed.Values.Any(p => p.Tier == tier);

    // Récolte attendue dans le sac ou la chèvre : ne rien voir entrer dans le chariot est normal.
    public static bool GoesToBag(NearbyResource r) => Allowed.TryGetValue(r.ResourceId, out var p) && p.InBag;

    // Vrai seulement pour une plante de la liste, avec les mêmes gardes que les arbres et les roches (objet posé, base pas lue).
    public static bool IsWild(NearbyResource? r) =>
        r is not null
        && r.Planting != PlantingCheck.Near
        && !NearUnreadBase(r)
        && Allowed.TryGetValue(r.ResourceId, out var plant)
        && string.Equals(r.Name, plant.Name, StringComparison.Ordinal)
        && string.Equals(r.Tag, plant.Tag, StringComparison.Ordinal)
        && r.Tier == plant.Tier;

    // Raison du refus, en français, pour le journal (null = permis).
    public static string? Refusal(NearbyResource? r) =>
        r is null ? "aucune plante"
        : IsWild(r) ? null
        : r.Planting == PlantingCheck.Near ? $"plante refusée (objet posé à {WildTrees.PlantingClearCases:0} cases ou moins) : {r.Name}"
        : NearUnreadBase(r) ? $"plante refusée (près de la base et objets posés pas lus : on ne devine pas) : {r.Name}"
        : !Allowed.ContainsKey(r.ResourceId) ? $"plante refusée (identifiant {r.ResourceId} hors liste des plantes sauvages) : {r.Name}"
        : $"plante refusée (nom, étiquette ou palier différents des données du jeu) : {r.Name}";

    private static bool NearUnreadBase(NearbyResource r) =>
        r.Planting == PlantingCheck.Unknown && r.Position.ScreenDistanceTo(WildTrees.BaseGuardCenter) <= WildTrees.BaseGuardCases;
}
