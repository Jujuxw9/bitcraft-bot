namespace BitcraftBot.Server.World;

// 23/12 : petits objets que le jeu fait apparaître autour d'un arbre ou d'une roche que l'on frappe (extract.rs, spawned_placeables :
// de 1 à 3 petites cases, 30 s pour un arbre, 120 s pour une roche ; environ 14 % de chances par coup sur un Mature Pine T4). Le serveur
// les range dans placeable_state, comme les arbres plantés et fertiles : le bot les prenait pour une plantation de Julien, et l'arbre en
// cours de coupe devenait interdit (arrêt définitif).
// Liste fermée, par identifiant : données du jeu 1.1 (BitCraftToolBox/BitCraft_GameData, extraction_recipe_desc, placeable_desc, lu le
// 23/12). Aucun ne peut être posé par un joueur (absents de placeable_placement_desc). « Fertile Tree Seed » est la graine tombée de
// l'arbre ; un arbre fertile planté a d'autres identifiants (étiquettes « Plantable Tree » et « Planted Tree »). Tout objet hors de cette
// liste, même inconnu ou illisible, compte comme posé par un joueur.
public static class HarvestDrops
{
    public static readonly IReadOnlyDictionary<int, string> Known = new Dictionary<int, string>
    {
        // Tree Stash
        [955892381] = "Basic Tree Food Stash",
        [955892382] = "Simple Tree Food Stash",
        [955892383] = "Infused Tree Food Stash",
        [955892384] = "Fine Tree Food Stash",
        [955892385] = "Exquisite Tree Food Stash",
        [955892386] = "Peerless Tree Food Stash",
        [955892387] = "Ornate Tree Food Stash",
        [955892388] = "Pristine Tree Food Stash",
        [955892389] = "Magnificent Tree Food Stash",
        [955892390] = "Flawless Tree Food Stash",
        // Tree Seed
        [27770330] = "Basic Fertile Tree Seed",
        [27770331] = "Simple Fertile Tree Seed",
        [27770332] = "Infused Fertile Tree Seed",
        [27770333] = "Fine Fertile Tree Seed",
        [27770334] = "Exquisite Fertile Tree Seed",
        [27770335] = "Peerless Fertile Tree Seed",
        [27770336] = "Ornate Fertile Tree Seed",
        [27770337] = "Pristine Fertile Tree Seed",
        [27770338] = "Magnificent Fertile Tree Seed",
        [27770339] = "Flawless Fertile Tree Seed",
        // Rare Tree Drop
        [780825025] = "Fallen Coconuts",
        // Geode
        [543204533] = "Rough Gem Geode",
        [745670695] = "Simple Gem Geode",
        [137273155] = "Sturdy Gem Geode",
        [307492853] = "Fine Gem Geode",
        [945670970] = "Exquisite Gem Geode",
        [822056761] = "Peerless Gem Geode",
        [683530780] = "Ornate Gem Geode",
        [191385367] = "Pristine Gem Geode",
        [1751226248] = "Magnificent Gem Geode",
        [1318312417] = "Flawless Gem Geode",
        // Magnetic Rock
        [312052764] = "Rough Magnetic Rock Chunk",
        [135703562] = "Simple Magnetic Rock Chunk",
        [1012062624] = "Sturdy Magnetic Rock Chunk",
        [1567548090] = "Fine Magnetic Rock Chunk",
        [216780890] = "Exquisite Magnetic Rock Chunk",
        [466232540] = "Peerless Magnetic Rock Chunk",
        [496823873] = "Ornate Magnetic Rock Chunk",
        [381832014] = "Pristine Magnetic Rock Chunk",
        [1107007590] = "Magnificent Magnetic Rock Chunk",
        [465265409] = "Flawless Magnetic Rock Chunk",
        // Tree Stash laissée quand on ramasse une réserve de la liste (placeable_interaction_desc) : mêmes règles, jamais posable
        [158243731] = "Basic Tree Goods Stash",
        [1317689269] = "Basic Tree Treasure Stash",
        [158243732] = "Simple Tree Goods Stash",
        [1317689270] = "Simple Tree Treasure Stash",
        [158243733] = "Infused Tree Goods Stash",
        [1317689271] = "Infused Tree Treasure Stash",
        [158243734] = "Fine Tree Goods Stash",
        [1317689272] = "Fine Tree Treasure Stash",
        [158243735] = "Exquisite Tree Goods Stash",
        [1317689273] = "Exquisite Tree Treasure Stash",
        [158243736] = "Peerless Tree Goods Stash",
        [1317689274] = "Peerless Tree Treasure Stash",
        [158243737] = "Ornate Tree Goods Stash",
        [1317689275] = "Ornate Tree Treasure Stash",
        [158243738] = "Pristine Tree Goods Stash",
        [1317689276] = "Pristine Tree Treasure Stash",
        [158243739] = "Magnificent Tree Goods Stash",
        [1317689277] = "Magnificent Tree Treasure Stash",
        [158243740] = "Flawless Tree Goods Stash",
        [1317689278] = "Flawless Tree Treasure Stash",
    };

    public static bool IsDrop(int? placeableId) => placeableId is { } id && Known.ContainsKey(id);
}
