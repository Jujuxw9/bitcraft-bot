using BitcraftBot.Server.World;

namespace BitcraftBot.Engine;

// Choix du prochain arbre (moteur.md, 4.2). Fonction pure. Distances en cases de l'écran (ScreenDistanceTo).
public static class TreeChooser
{
    // Le butin ne va dans le chariot que si l'arbre est à 5 cases au plus de lui.
    public const double CartRadius = 5;

    // Arbres du palier, mûrs d'abord puis jeunes, à CartRadius cases au plus du chariot, hors liste noire,
    // pas déjà abattus ; à âge égal, le plus proche du personnage. null = aucun.
    public static NearbyResource? Choose(IEnumerable<NearbyResource> resources, int tier, ServerPosition player,
        ServerPosition cart, IReadOnlySet<ulong> blacklist) =>
        resources
            .Where(r => ResourceNames.IsTreeTarget(r) && r.Tier == tier && r.Health is not <= 0)
            .Where(r => !blacklist.Contains(r.EntityId))
            .Where(r => r.Position.ScreenDistanceTo(cart) <= CartRadius)
            .OrderBy(r => r.Age == "Mûr" ? 0 : 1)
            .ThenBy(r => r.Position.ScreenDistanceTo(player))
            .ThenBy(r => r.EntityId)
            .FirstOrDefault();
}
