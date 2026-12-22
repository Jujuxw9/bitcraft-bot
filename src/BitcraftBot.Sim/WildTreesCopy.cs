using BitcraftBot.Server.World;

namespace BitcraftBot.Sim;

// COPIE de WildTrees (branche claude/zones-base, 142e13a), pour que le simulateur contrôle chaque arbre abattu avec la même liste
// blanche. À supprimer (et remplacer par BitcraftBot.Server.World.WildTrees) quand zones-base sera fusionnée dans la boucle.

// v0.5.11 (Julien 21/12 22h : « faut pas taper des arbres fertiles », règle absolue D-118 « jamais un arbre planté ») :
// SEULE porte pour décider qu'un arbre peut être coupé. Liste blanche : seuls les arbres sauvages de la liste ci-dessous,
// reconnus par leur identifiant de ressource ET leur nom exact. Tout le reste est refusé, y compris un arbre inconnu.
// Source : données du jeu (BitCraftToolBox/BitCraft_GameData, branche cereal/cs, static/resource_desc.json, lu le 21/12).
// Les arbres plantés par un joueur ont d'autres identifiants à tous leurs stades :
//   « Planted … Sapling » (1010008…4010011), « Planted … Tree » (1011008…4011011), « Fully Grown … Tree » (1012008…4012011),
//   « Growing … Sapling » ; les arbres fertiles (graines « Fertile Seed ») sont des objets posés « Plantable Tree »,
//   noms « Fertile … Tree Sapling », « Fertile … Tree », « Fertile Mature … Tree » (BitJita, 21/12), identifiants absents
//   de la liste. Le « Maker's Tree » n'y est pas non plus.
public static class WildTreesCopy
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
    private static readonly string[] Forbidden = ["Planted", "Fully Grown", "Fertile", "Sapling", "Growing", "Maker", "Plantable"];

    // Vrai seulement pour un arbre sauvage de la liste : identifiant connu, nom exact de cet identifiant, étiquette « Tree »,
    // aucun mot interdit. À appeler aussi juste avant chaque premier coup.
    public static bool IsWild(NearbyResource? r) =>
        r is not null
        && string.Equals(r.Tag, "Tree", StringComparison.OrdinalIgnoreCase)
        && Allowed.TryGetValue(r.ResourceId, out var name)
        && string.Equals(r.Name, name, StringComparison.Ordinal)
        && !Forbidden.Any(w => r.Name.Contains(w, StringComparison.OrdinalIgnoreCase));

    // Raison du refus, en français, pour le journal (null = permis).
    public static string? Refusal(NearbyResource? r) =>
        r is null ? "aucun arbre"
        : IsWild(r) ? null
        : Forbidden.FirstOrDefault(w => r.Name.Contains(w, StringComparison.OrdinalIgnoreCase)) is { } w
            ? $"arbre refusé (« {w} » : planté, fertile ou protégé) : {r.Name}"
        : !Allowed.ContainsKey(r.ResourceId) ? $"arbre refusé (identifiant {r.ResourceId} hors liste des arbres sauvages) : {r.Name}"
        : $"arbre refusé (nom ou étiquette différents des données du jeu) : {r.Name}";

    // Identifiant d'un nom sauvage (0 si inconnu). Pour les tests et le journal.
    public static int IdOf(string name) => Allowed.FirstOrDefault(kv => kv.Value == name).Key;
}
