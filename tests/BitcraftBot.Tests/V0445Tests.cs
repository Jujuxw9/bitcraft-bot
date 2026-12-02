using System.Text.Json;
using BitcraftBot.GameData;
using BitcraftBot.Perception.Screen;
using BitcraftBot.Server.Protocol;
using BitcraftBot.Server.World;
using Xunit;

namespace BitcraftBot.Tests;

// v0.4.45 (Julien, 02/12) : marché de la région, filons T4+ cachés selon le meilleur outil, recherche du centre vers
// les bords, capacités hors du blocage du bot.
public class V0445Tests
{
    private static Row Json(object o) => Row.Parse(JsonSerializer.Serialize(o), null);

    [Fact]
    public void MarketOrdersAreReadFromBothTables()
    {
        var cache = new TableCache();
        cache.Apply(new TableChange("sell_order_state",
        [
            Json(new { entity_id = 1, owner_entity_id = 9, claim_entity_id = 50, item_id = 1001, item_type = 0, price_threshold = 3, quantity = 1361, timestamp = 0, stored_coins = 0 }),
            Json(new { entity_id = 2, owner_entity_id = 9, claim_entity_id = 50, item_id = 1002, item_type = 0, price_threshold = 3, quantity = 0, timestamp = 0, stored_coins = 0 }),
        ], []));
        cache.Apply(new TableChange("buy_order_state",
        [
            Json(new { entity_id = 3, owner_entity_id = 8, claim_entity_id = 51, item_id = 2000, item_type = 1, price_threshold = 120, quantity = 5, timestamp = 0, stored_coins = 600 }),
        ], []));
        var orders = Market.Read(cache);
        Assert.Equal(2, orders.Count);
        var sell = Assert.Single(orders, o => o.IsSell);
        Assert.Equal(1361, sell.Quantity);
        Assert.False(sell.IsCargo);
        var buy = Assert.Single(orders, o => !o.IsSell);
        Assert.True(buy.IsCargo);
        Assert.Equal(120, buy.Price);
    }

    [Fact]
    public void MarketQueriesAreReadOnlyAndCanBeLeftOut()
    {
        Assert.All(Market.Queries(), q => Assert.StartsWith("SELECT", q, StringComparison.Ordinal));
        Assert.Contains(Queries.FollowPlayer("ab", 7, null), q => q.Contains("sell_order_state", StringComparison.Ordinal));
        Assert.DoesNotContain(Queries.FollowPlayer("ab", 7, null, withMarket: false), q => q.Contains("order_state", StringComparison.Ordinal));
    }

    [Fact]
    public void ResourcesWithoutRecipeAreHiddenAboveTheBestTool()
    {
        var tools = new Dictionary<int, ToolInfo> { [1] = new(1, HarvestReach.Pickaxe, 3) };
        var reach = HarvestReach.From([1], tools);
        var none = new Dictionary<int, ExtractionInfo>();
        Assert.True(reach.CanHarvest(500, none, tier: 3));
        Assert.False(reach.CanHarvest(500, none, tier: 4));
        Assert.True(reach.CanHarvest(500, none));
        var noTool = new Dictionary<int, ExtractionInfo> { [501] = new(501, 1, 1, 0, 0, 0, 0) };
        Assert.False(reach.CanHarvest(501, noTool, tier: 5));
    }

    [Fact]
    public void SearchStartsInTheMiddleOfTheScreen()
    {
        KnownObject[] objects = [new("Mature Spruce Tree", 0, KnownKind.Tree, IsTarget: true, Cases: 5)];
        var first = OutlinePick.TreePoints(objects, 1920, 1080)[0];
        Assert.InRange(first.X, 900, 1020);
        Assert.InRange(first.Y, 480, 600);
    }
}
