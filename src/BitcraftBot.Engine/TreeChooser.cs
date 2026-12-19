using BitcraftBot.Server.World;

namespace BitcraftBot.Engine;

// Choix du prochain arbre (moteur.md, 4.2). Fonction pure. Distances en cases de l'écran (ScreenDistanceTo).
public static class TreeChooser
{
    // Le butin ne va dans le chariot que si l'arbre est à 5 cases au plus de lui.
    public const double CartRadius = 5;

    // Arbres à portée directe du premier coup (prouvé en jeu 5 fois sur 5) : pris avant tous les autres.
    public const double NearCases = 4;

    // Arbres du palier, à CartRadius cases au plus du chariot, hors liste noire, pas déjà abattus.
    // Ordre : d'abord ceux à NearCases cases au plus du personnage, ensuite les autres (avec marche) ;
    // dans chaque groupe, mûrs avant jeunes, puis le plus proche du personnage. null = aucun.
    public static NearbyResource? Choose(IEnumerable<NearbyResource> resources, int tier, ServerPosition player,
        ServerPosition cart, IReadOnlySet<ulong> blacklist) =>
        resources
            .Where(r => ResourceNames.IsTreeTarget(r) && r.Tier == tier && r.Health is not <= 0)
            .Where(r => !blacklist.Contains(r.EntityId))
            .Where(r => r.Position.ScreenDistanceTo(cart) <= CartRadius)
            .OrderBy(r => r.Position.ScreenDistanceTo(player) <= NearCases ? 0 : 1)
            .ThenBy(r => r.Age == "Mûr" ? 0 : 1)
            .ThenBy(r => r.Position.ScreenDistanceTo(player))
            .ThenBy(r => r.EntityId)
            .FirstOrDefault();
}

// v0.5.9 (E-005) : choix de l'arbre qui tombe le plus vite (Q-038). Données du jeu : un jeune et un mûr donnent chacun
// 1 tronc à la chute (Young Pine 20 000 points, Mature Pine 80 000) : le plus rentable est celui qui tombe le plus vite.
public static class FastestTree
{
    // Marche : ~3 s par case (à vérifier en jeu) ; au-delà du premier coup direct, la marche par la carte coûte en plus.
    public const double WalkMinutesPerCase = 0.05;
    public const double MapWalkMinutes = 1;
    public const double NotNearMinutes = 0.2;

    // Minutes estimées pour abattre l'arbre depuis la place du personnage (points restants ÷ rythme + marche).
    public static double Minutes(NearbyResource r, ServerPosition player, double cutPointsPerMinute, double directHitRange)
    {
        var d = r.Position.ScreenDistanceTo(player);
        var points = r.Health ?? r.MaxHealth ?? 0;
        return points / Math.Max(1, cutPointsPerMinute) + d * WalkMinutesPerCase
            + (d > TreeChooser.NearCases ? NotNearMinutes : 0) + (d > directHitRange ? MapWalkMinutes : 0);
    }

    public static NearbyResource? Choose(IEnumerable<NearbyResource> resources, int tier, ServerPosition player,
        ServerPosition cart, IReadOnlySet<ulong> blacklist, double cutPointsPerMinute, double directHitRange) =>
        resources
            .Where(r => ResourceNames.IsTreeTarget(r) && r.Tier == tier && r.Health is not <= 0)
            .Where(r => !blacklist.Contains(r.EntityId))
            .Where(r => r.Position.ScreenDistanceTo(cart) <= TreeChooser.CartRadius)
            .OrderBy(r => Minutes(r, player, cutPointsPerMinute, directHitRange))
            .ThenBy(r => r.EntityId)
            .FirstOrDefault();
}
