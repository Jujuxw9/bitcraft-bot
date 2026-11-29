using System.Text.Json;
using BitcraftBot.Perception.Screen;
using BitcraftBot.Server.Protocol;
using BitcraftBot.Server.World;
using Xunit;

namespace BitcraftBot.Tests;

// v0.4.41 (essais du 29/11) : jeunes et mûrs visés (mûrs préférés), recherche sur tout l'écran,
// arbre voisin accepté par le suivi de récolte, chariot et monture comptés dans le bilan des objets.
public class V0441Tests
{
    private static ServerPosition At(double east, double north) => new(east * 3, north * 3);

    private static NearbyResource Tree(ulong id, string name, double east = 100, double north = 200, int tier = 3) =>
        new(id, 1, name, tier, "Tree", At(east, north), 0) { Health = 100, MaxHealth = 100 };

    [Fact]
    public void YoungAndMatureTreesAreTargets()
    {
        Assert.True(ResourceNames.IsTreeTarget(Tree(1, "Young Spruce Tree")));
        Assert.True(ResourceNames.IsTreeTarget(Tree(2, "Mature Spruce Tree")));
        Assert.False(ResourceNames.IsTreeTarget(Tree(3, "Mature Maker's Tree")));
        Assert.False(ResourceNames.IsTreeTarget(Tree(4, "Dead Tree")));
        Assert.False(ResourceNames.IsTreeTarget(Tree(5, "Large Tree Stump")));
    }

    [Fact]
    public void MatureIsPreferredUnlessYoungIsMuchCloser()
    {
        var young = Tree(1, "Young Spruce Tree");
        var mature = Tree(2, "Mature Spruce Tree");
        // Mûr à 5 cases contre jeune à 2 : le mûr passe devant.
        Assert.True(ResourceNames.TreeScore(mature, 5) < ResourceNames.TreeScore(young, 2));
        // Mûr à 12 cases contre jeune à 2 : le jeune passe devant.
        Assert.True(ResourceNames.TreeScore(young, 2) < ResourceNames.TreeScore(mature, 12));
    }

    [Fact]
    public void FullScreenSearchCoversTheGameAreaWithoutInterface()
    {
        var points = HoverOutline.SearchPoints(null, 1920, 1080);
        Assert.InRange(points.Count, 60, HoverOutline.MaxSearchPoints);
        Assert.Equal(points.Count, points.Distinct().Count());
        foreach (var (x, y) in points)
        {
            Assert.False(HoverOutline.IsInterface(x / 1920.0, y / 1080.0), $"({x}, {y})");
        }
        // Du milieu de l'écran (personnage) vers les bords.
        Assert.InRange(points[0].X, 860, 1060);
        Assert.Contains(points, p => p.X < 600);
        Assert.Contains(points, p => p.X > 1320);
    }

    [Fact]
    public void KnownCameraSidePassesFirst()
    {
        var side = HoverOutline.Points(30, 1920, 1080);
        var all = HoverOutline.SearchPoints(30, 1920, 1080);
        Assert.Equal(side, all.Take(side.Count));
        Assert.True(all.Count > side.Count);
    }

    [Fact]
    public void WatchAcceptsNeighbourTreeOfSameTier()
    {
        var t0 = DateTimeOffset.UtcNow;
        var target = Tree(7, "Mature Spruce Tree");
        var neighbour = Tree(8, "Young Spruce Tree", 97);
        var rock = new NearbyResource(9, 2, "Rough Rock", 3, "Rock", At(99, 200), 0);
        var w = new HarvestWatch(7, target.Name, t0) { AcceptOther = r => ResourceNames.IsTreeTarget(r) && r.Tier == 3 };
        HarvestWatchInput In(int s, ulong? action) => new() { Now = t0.AddSeconds(s), Position = At(98, 200), Resources = [target, neighbour, rock], ActionTarget = action };
        Assert.Null(w.Update(In(1, null)));
        Assert.Contains("voisin", w.Update(In(2, 8)));
        Assert.Equal(8UL, w.EntityId);
        Assert.Equal(HarvestWatchState.Recolte, w.State);
        // Un rocher n'est pas accepté : abandon.
        Assert.Contains("autre ressource", w.Update(In(3, 9)));
    }

    [Fact]
    public void WaitingForFirstHitDoesNotAbandonWhenFar()
    {
        var t0 = DateTimeOffset.UtcNow;
        var tree = Tree(7, "Mature Spruce Tree");
        var w = new HarvestWatch(7, tree.Name, t0);
        // Arbre visé à 9 cases sans trajet : le personnage marche seul vers lui.
        Assert.Null(w.Update(new HarvestWatchInput { Now = t0.AddSeconds(1), Position = At(91, 200), Resources = [tree] }));
        Assert.Equal(HarvestWatchState.AttenteClic, w.State);
    }

    private static Row Json(object o) => Row.Parse(JsonSerializer.Serialize(o), null);

    [Fact]
    public void VehicleStoragesAreReadForThePlayer()
    {
        var cache = new TableCache();
        cache.Apply(new TableChange("deployable_state_v2",
        [
            Json(new { entity_id = 500, owner_id = 7, claim_entity_id = 0, direction = 0, deployable_description_id = 3, nickname = "", hidden = false, appearance_override_id = 0 }),
            Json(new { entity_id = 600, owner_id = 8, claim_entity_id = 0, direction = 0, deployable_description_id = 3, nickname = "", hidden = false, appearance_override_id = 0 }),
        ], []));
        var pockets = new object[] { new object[] { 6000, new { some = new object[] { 101, 12, new { Item = Array.Empty<int>() }, null! } }, false } };
        cache.Apply(new TableChange("inventory_state",
        [
            Json(new { entity_id = 1, pockets, inventory_index = 0, cargo_index = 0, owner_entity_id = 500, player_owner_entity_id = 0 }),
            Json(new { entity_id = 2, pockets, inventory_index = 0, cargo_index = 0, owner_entity_id = 600, player_owner_entity_id = 0 }),
            Json(new { entity_id = 3, pockets, inventory_index = 0, cargo_index = 0, owner_entity_id = 7, player_owner_entity_id = 7 }),
        ], []));
        var vehicles = Inventories.OfVehicles(cache, 7);
        var only = Assert.Single(vehicles);
        Assert.Equal(500UL, only.Owner);
        Assert.Equal(12, Assert.Single(only.Stacks).Quantity);
        // Le sac du personnage reste lu à part, sans le chariot.
        Assert.DoesNotContain(Inventories.Of(cache, 7), i => i.Owner == 500);
    }

    [Fact]
    public void VehicleQueriesAreReadOnlyAndCanBeLeftOut()
    {
        var with = Queries.FollowPlayer("ab", 7, null);
        Assert.Contains(with, q => q.Contains("deployable_state_v2", StringComparison.Ordinal));
        Assert.All(with, q => Assert.StartsWith("SELECT", q, StringComparison.Ordinal));
        var without = Queries.FollowPlayer("ab", 7, null, withVehicles: false);
        Assert.DoesNotContain(without, q => q.Contains("deployable_state_v2", StringComparison.Ordinal));
    }
}
