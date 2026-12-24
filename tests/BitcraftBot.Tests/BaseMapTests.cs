using BitcraftBot.Server.Protocol;
using BitcraftBot.Server.World;

namespace BitcraftBot.Tests;

// 24/12 : carte de la base de l'onglet Nuit (colonie, chemins pavés, bâtiments), lecture seule.
public class BaseMapTests
{
    [Fact]
    public void ReadsClaimTilesPavingAndBuildingsWithNames()
    {
        var cache = new TableCache();
        cache.Apply(new TableChange("location_state",
        [
            Row.Parse("{\"entity_id\":1,\"chunk_index\":1,\"x\":300,\"z\":600,\"dimension\":1}", null),
            Row.Parse("{\"entity_id\":2,\"chunk_index\":1,\"x\":301,\"z\":600,\"dimension\":1}", null),
            Row.Parse("{\"entity_id\":3,\"chunk_index\":1,\"x\":310,\"z\":605,\"dimension\":1}", null),
        ], []));
        cache.Apply(new TableChange(BaseMap.ClaimTable, [Row.Parse("{\"entity_id\":1,\"claim_id\":9}", null)], []));
        cache.Apply(new TableChange(BaseMap.PavedTable, [Row.Parse("{\"entity_id\":2,\"tile_type_id\":4,\"related_entity_id\":0}", null)], []));
        cache.Apply(new TableChange(BaseMap.BuildingTable,
            [Row.Parse("{\"entity_id\":3,\"claim_entity_id\":9,\"direction_index\":0,\"building_description_id\":77,\"constructed_by_player_entity_id\":5}", null)], []));
        var names = BaseMap.Names([Row.Parse("{\"id\":77,\"name\":\"Forestry Station\"}", null), Row.Parse("{\"id\":78,\"name\":\"\"}", null)]);

        var map = BaseMap.Of(cache, names, new Dictionary<int, string>());

        Assert.Equal([(new ServerPosition(300, 600), 9UL)], map.ClaimTiles);
        Assert.Equal([(new ServerPosition(301, 600), "chemin")], map.Paved);
        var b = Assert.Single(map.Buildings);
        Assert.Equal("Forestry Station", b.Name);
        Assert.Equal(new ServerPosition(310, 605), b.At);
        Assert.Single(names);
    }

    [Fact]
    public void QueriesGoByChunkAndAskNamesOnlyWhenWanted()
    {
        var center = new ServerPosition(6800 * 3, 9376 * 3);
        var with = BaseMap.Queries(center, withNames: true);
        var without = BaseMap.Queries(center, withNames: false);
        Assert.Equal(with.Count - 2, without.Count);
        Assert.All(without, q => Assert.Contains("chunk_index =", q));
        Assert.Contains($"SELECT * FROM {BaseMap.BuildingDescTable}", with);
        Assert.InRange(without.Count / 6, 9, 16);
    }
}
