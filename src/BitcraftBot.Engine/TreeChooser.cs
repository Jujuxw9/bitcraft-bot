using BitcraftBot.Server.World;

namespace BitcraftBot.Engine;

// Choix du prochain arbre (moteur.md, 4.2). Fonction pure. Distances en cases de l'écran (ScreenDistanceTo).
public static class TreeChooser
{
    // Le butin ne va dans le chariot que si l'arbre est à 5 cases au plus de lui.
    public const double CartRadius = 5;

    // Le butin de cette ressource va-t-il dans ce chariot ? CartRadius, ET la règle exacte du serveur (LootRange) : en biais,
    // 5 cases à vol d'oiseau peuvent dépasser les 15 pas du jeu, et les troncs tombaient alors au sol.
    public static bool InCartReach(ServerPosition resource, ServerPosition cart) =>
        resource.ScreenDistanceTo(cart) <= CartRadius && LootRange.Reaches(resource, cart);

    // Arbres à portée directe du premier coup (prouvé en jeu 5 fois sur 5) : pris avant tous les autres.
    public const double NearCases = 4;

    // Arbres du palier, à CartRadius cases au plus du chariot, hors liste noire, pas déjà abattus.
    // Ordre : d'abord ceux à NearCases cases au plus du personnage, ensuite les autres (avec marche) ;
    // dans chaque groupe, mûrs avant jeunes, puis le plus proche du personnage. null = aucun.
    public static NearbyResource? Choose(IEnumerable<NearbyResource> resources, int tier, ServerPosition player,
        ServerPosition cart, IReadOnlySet<ulong> blacklist, HarvestKind kind = HarvestKind.Bois) =>
        resources
            .Where(r => HarvestTargets.IsTarget(kind, r) && r.Tier == tier && r.Health is not <= 0)
            .Where(r => !blacklist.Contains(r.EntityId))
            .Where(r => InCartReach(r.Position, cart))
            .OrderBy(r => r.Position.ScreenDistanceTo(player) <= NearCases ? 0 : 1)
            .ThenBy(r => r.Age == "Mûr" ? 0 : 1)
            .ThenBy(r => r.Position.ScreenDistanceTo(player))
            .ThenBy(r => r.EntityId)
            .FirstOrDefault();
}


// v0.5.9 (E-008) : les N prochains arbres, dans l'ordre où le bot les prendra (même règle que TreeChooser.Choose, le
// personnage supposé à l'arbre précédent). Pour l'estimation du temps.
public static class TreePlan
{
    public static IReadOnlyList<NearbyResource> Next(IEnumerable<NearbyResource> resources, int tier, ServerPosition player,
        ServerPosition cart, IReadOnlySet<ulong> blacklist, int count, HarvestKind kind = HarvestKind.Bois)
    {
        var list = resources.ToList();
        var taken = new HashSet<ulong>(blacklist);
        var plan = new List<NearbyResource>();
        var at = player;
        while (plan.Count < count && TreeChooser.Choose(list, tier, at, cart, taken, kind) is { } next)
        {
            plan.Add(next);
            taken.Add(next.EntityId);
            at = next.Position;
        }
        return plan;
    }
}
