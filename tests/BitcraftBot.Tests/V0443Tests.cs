using System.Text.Json;
using BitcraftBot.Perception.Capture;
using BitcraftBot.Perception.Screen;
using BitcraftBot.Server.Protocol;
using BitcraftBot.Server.World;
using Xunit;

namespace BitcraftBot.Tests;

// v0.4.43 (Julien, 02/12) : le premier coup ne clique plus sur le premier vert venu. Contours notés sans appuyer,
// comparés aux objets connus du serveur ; jamais du côté du chariot (toujours sorti).
public class V0443Tests
{
    private const int W = 1920;

    [Fact]
    public void OverlappingBoxesAreTheSameObject()
    {
        var a = new OutlineBox(100, 100, 200, 400, 500);
        Assert.True(OutlinePick.SameObject(a, new OutlineBox(110, 120, 205, 390, 600)));
        Assert.False(OutlinePick.SameObject(a, new OutlineBox(300, 100, 400, 400, 500)));
    }

    private static Row Json(object o) => Row.Parse(JsonSerializer.Serialize(o), null);

    [Fact]
    public void DeployedVehiclePositionIsRead()
    {
        var cache = new TableCache();
        cache.Apply(new TableChange("deployable_state_v2",
        [
            Json(new { entity_id = 500, owner_id = 7, claim_entity_id = 0, direction = 0, deployable_description_id = 3, nickname = "", hidden = false, appearance_override_id = 0 }),
            Json(new { entity_id = 501, owner_id = 7, claim_entity_id = 0, direction = 0, deployable_description_id = 4, nickname = "", hidden = true, appearance_override_id = 0 }),
            Json(new { entity_id = 600, owner_id = 8, claim_entity_id = 0, direction = 0, deployable_description_id = 3, nickname = "", hidden = false, appearance_override_id = 0 }),
        ], []));
        cache.Apply(new TableChange("mobile_entity_state",
        [
            Json(new { entity_id = 500, location_x = 30000, location_z = 60000, destination_x = 30000, destination_z = 60000, dimension = 1, is_walking = false }),
            Json(new { entity_id = 501, location_x = 1000, location_z = 1000, destination_x = 1000, destination_z = 1000, dimension = 1, is_walking = false }),
            Json(new { entity_id = 600, location_x = 9000, location_z = 9000, destination_x = 9000, destination_z = 9000, dimension = 1, is_walking = false }),
        ], []));
        var only = Assert.Single(SnapshotBuilder.VehiclePositions(cache, 7));
        Assert.Equal(30, only.X, 6);
        Assert.Equal(60, only.Z, 6);
    }

    [Fact]
    public void VehiclePositionQueryIsReadOnly()
    {
        var queries = Queries.FollowPlayer("ab", 7, null);
        Assert.Contains(queries, q => q.Contains("mobile_entity_state m JOIN deployable_state_v2", StringComparison.Ordinal));
        Assert.All(queries, q => Assert.StartsWith("SELECT", q, StringComparison.Ordinal));
    }
}
