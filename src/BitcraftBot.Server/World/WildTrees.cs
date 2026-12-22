namespace BitcraftBot.Server.World;

// v0.5.11 (Julien 21/12 22h : « faut pas taper des arbres fertiles », règle absolue D-118 « jamais un arbre planté ») :
// SEULE porte pour décider qu'un arbre peut être coupé. Liste blanche : seuls les arbres sauvages de la liste ci-dessous,
// reconnus par leur identifiant de ressource ET leur nom exact. Tout le reste est refusé, y compris un arbre inconnu.
// Source : données du jeu (BitCraftToolBox/BitCraft_GameData, branche cereal/cs, static/resource_desc.json, lu le 21/12).
// Les arbres plantés par un joueur ont d'autres identifiants à tous leurs stades :
//   « Planted … Sapling » (1010008…4010011), « Planted … Tree » (1011008…4011011), « Fully Grown … Tree » (1012008…4012011),
//   « Growing … Sapling » ; les arbres fertiles (graines « Fertile Seed ») sont des objets posés « Plantable Tree »,
//   noms « Fertile … Tree Sapling », « Fertile … Tree », « Fertile Mature … Tree » (BitJita, 21/12), identifiants absents
//   de la liste. Le « Maker's Tree » n'y est pas non plus.
public static class WildTrees
{
    // Identifiant → nom exact (anglais, comme le serveur) des arbres sauvages permis.
    public static readonly IReadOnlyDictionary<int, string> Allowed = new Dictionary<int, string>
    {
        [12] = "Young Beech Tree",
        [13] = "Young Birch Tree",
        [14] = "Young Oak Tree",
        [15] = "Young Spruce Tree",
        [16] = "Young Pine Tree",
        [17] = "Young Maple Tree",
        [19] = "Mature Beech Tree",
        [20] = "Mature Birch Tree",
        [21] = "Mature Oak Tree",
        [25] = "Mature Maple Tree",
        [26] = "Mature Pine Tree",
        [27] = "Mature Spruce Tree",
        [33] = "Mature Cypress Tree",
        [35] = "Mature Baobab Tree",
        [1821415333] = "Mature Sapwood Tree",
    };

    // Mots qui refusent un arbre même si tout le reste concorde (deuxième ceinture).
    // v0.5.14 (relecture) : arbres sauvages que le bot ne coupe pas (hors liste), identifiant et nom exacts (resource_desc).
    // Touchés par erreur : coupe arrêtée et échec ordinaire, PAS l'arrêt définitif réservé aux arbres plantés, fertiles ou inconnus.
    public static readonly IReadOnlyDictionary<int, string> WildSkipped = new Dictionary<int, string>
    {
        [11] = "Dead Tree",
        [18] = "Dendro Tree",
        [23] = "Ancient Oak Tree",
        [24] = "Gnarled Maple Tree",
        [28] = "Large Fallen Tree",
        [29] = "Large Tree Stump",
        [30] = "Stunted Cypress Tree",
        [31] = "Dead Cypress Tree",
        [32] = "Ancient Pine Tree",
        [34] = "Ancient Cypress Tree",
        [36] = "Ancient Baobab Tree",
    };

    // Vrai si la ressource est un arbre sauvage connu (de la liste ou hors liste), jamais planté, fertile ou inconnu.
    public static bool IsKnownWild(NearbyResource? r) =>
        r is not null && (IsWild(r)
            || WildSkipped.TryGetValue(r.ResourceId, out var name) && string.Equals(r.Name, name, StringComparison.Ordinal)
               && !Forbidden.Any(w => r.Name.Contains(w, StringComparison.OrdinalIgnoreCase)));

    private static readonly string[] Forbidden = ["Planted", "Fully Grown", "Fertile", "Sapling", "Growing", "Maker", "Plantable"];

    // Un arbre à PlantingClearCases cases (de l'écran) au plus d'un objet posé est refusé (le clic pourrait tomber dessus).
    public const double PlantingClearCases = 3;

    // Objets posés pas lus : tout arbre à BaseGuardCases cases au plus de la base (stash de Riverwood, N 9376, E 6800)
    // est refusé plutôt que de deviner (Julien plante autour de la base).
    public static readonly ServerPosition BaseGuardCenter = new(6800 * 3, 9376 * 3);
    public const double BaseGuardCases = 60;

    public static PlantingCheck PlantingAround(ServerPosition at, IEnumerable<ServerPosition> placed) =>
        placed.Any(p => p.ScreenDistanceTo(at) <= PlantingClearCases) ? PlantingCheck.Near : PlantingCheck.Clear;

    // Vrai seulement pour un arbre sauvage de la liste : identifiant connu, nom exact de cet identifiant, étiquette « Tree »,
    // aucun mot interdit, aucun objet posé à 3 cases ou moins (ou, objets posés pas lus, pas près de la base).
    // À appeler aussi juste avant chaque premier coup, sur la ressource relue.
    public static bool IsWild(NearbyResource? r) =>
        r is not null
        && r.Planting != PlantingCheck.Near
        && !(r.Planting == PlantingCheck.Unknown && r.Position.ScreenDistanceTo(BaseGuardCenter) <= BaseGuardCases)
        && string.Equals(r.Tag, "Tree", StringComparison.OrdinalIgnoreCase)
        && Allowed.TryGetValue(r.ResourceId, out var name)
        && string.Equals(r.Name, name, StringComparison.Ordinal)
        && !Forbidden.Any(w => r.Name.Contains(w, StringComparison.OrdinalIgnoreCase));

    // Raison du refus, en français, pour le journal (null = permis).
    public static string? Refusal(NearbyResource? r) =>
        r is null ? "aucun arbre"
        : IsWild(r) ? null
        : r.Planting == PlantingCheck.Near ? $"arbre refusé (objet posé, arbre fertile ou plantation, à {PlantingClearCases:0} cases ou moins) : {r.Name}"
        : r.Planting == PlantingCheck.Unknown && r.Position.ScreenDistanceTo(BaseGuardCenter) <= BaseGuardCases
            ? $"arbre refusé (près de la base et objets posés pas lus : on ne devine pas) : {r.Name}"
        : Forbidden.FirstOrDefault(w => r.Name.Contains(w, StringComparison.OrdinalIgnoreCase)) is { } w
            ? $"arbre refusé (« {w} » : planté, fertile ou protégé) : {r.Name}"
        : !Allowed.ContainsKey(r.ResourceId) ? $"arbre refusé (identifiant {r.ResourceId} hors liste des arbres sauvages) : {r.Name}"
        : $"arbre refusé (nom ou étiquette différents des données du jeu) : {r.Name}";

    // Identifiant d'un nom sauvage (0 si inconnu). Pour les tests et le journal.
    public static int IdOf(string name) => Allowed.FirstOrDefault(kv => kv.Value == name).Key;
}

// v0.5.11 : objets posés autour d'un arbre (voir NearbyResource.Planting).
public enum PlantingCheck
{
    // Objets posés pas lus.
    Unknown,
    // Lus, aucun à PlantingClearCases cases ou moins.
    Clear,
    // Un objet posé (arbre fertile, plantation…) tout près : refusé.
    Near,
}
