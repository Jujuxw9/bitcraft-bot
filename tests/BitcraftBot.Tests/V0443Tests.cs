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

    // Contour dont le centre est à l'écart donné (degrés) avec la caméra.
    private static OutlineCandidate At(double offset, int width = 80, int height = 300)
    {
        var cx = (int)Math.Round(HoverOutline.PredictedFraction(offset) * W);
        return new OutlineCandidate(cx, 500, new OutlineBox(cx - width / 2, 300, cx + width / 2, 300 + height, 900));
    }

    [Fact]
    public void ContourOnTheCartSideIsRefusedEvenWithATreeNearby()
    {
        KnownObject[] objects =
        [
            new("Mature Spruce Tree", 10, KnownKind.Tree, IsTarget: true),
            new("chariot ou monture", 14, KnownKind.Vehicle),
        ];
        var (best, reasons) = OutlinePick.Choose([At(12)], W, objects);
        Assert.Null(best);
        Assert.Contains(reasons, r => r.Contains("chariot", StringComparison.Ordinal));
    }

    [Fact]
    public void ContourAwayFromTheCartOnTheTreeIsChosen()
    {
        KnownObject[] objects =
        [
            new("Mature Spruce Tree", -20, KnownKind.Tree, IsTarget: true),
            new("chariot ou monture", 25, KnownKind.Vehicle),
        ];
        var (best, _) = OutlinePick.Choose([At(25), At(-18)], W, objects);
        Assert.NotNull(best);
        Assert.Equal(At(-18).HoverX, best!.HoverX);
    }

    [Fact]
    public void ContourCloserToAnotherObjectOrFarFromAnyTreeIsRefused()
    {
        KnownObject[] objects =
        [
            new("Mature Spruce Tree", -30, KnownKind.Tree, IsTarget: true),
            new("Rough Rock", 5, KnownKind.Other),
        ];
        // Près du rocher : refusé ; loin de tout arbre (cuisine inconnue du serveur) : refusé.
        Assert.Null(OutlinePick.Choose([At(3)], W, objects).Best);
        Assert.Null(OutlinePick.Choose([At(30)], W, [objects[0]]).Best);
    }

    [Fact]
    public void TargetTreeIsPreferredOverANeighbour()
    {
        KnownObject[] objects =
        [
            new("Young Spruce Tree", 0, KnownKind.Tree),
            new("Mature Spruce Tree", 20, KnownKind.Tree, IsTarget: true),
        ];
        var (best, _) = OutlinePick.Choose([At(1), At(19)], W, objects);
        Assert.Equal(At(19).HoverX, best!.HoverX);
    }

    [Fact]
    public void OffsetAtIsTheInverseOfThePrediction()
    {
        foreach (var o in new[] { -40.0, -10, 0, 15, 44 })
        {
            Assert.Equal(o, OutlinePick.OffsetAt(HoverOutline.PredictedFraction(o)), 6);
        }
    }

    [Fact]
    public void OverlappingBoxesAreTheSameObject()
    {
        var a = new OutlineBox(100, 100, 200, 400, 500);
        Assert.True(OutlinePick.SameObject(a, new OutlineBox(110, 120, 205, 390, 600)));
        Assert.False(OutlinePick.SameObject(a, new OutlineBox(300, 100, 400, 400, 500)));
    }

    [Fact]
    public void BoxSurroundsTheGreenOutline()
    {
        const int width = 400, height = 400;
        var pixels = new byte[width * height * 4];
        for (var y = 100; y <= 250; y++)
        {
            foreach (var x in new[] { 180, 181, 240, 241 })
            {
                var i = (y * width + x) * 4;
                pixels[i] = 80; // bleu
                pixels[i + 1] = 190; // vert
                pixels[i + 2] = 20; // rouge
                pixels[i + 3] = 255;
            }
        }
        var frame = new Frame { Pixels = pixels, Width = width, Height = height, CapturedAt = DateTime.Now, Source = new(0, 0, width, height) };
        var box = OutlinePick.Box(frame);
        Assert.NotNull(box);
        Assert.InRange(box!.MinX, 178, 182);
        Assert.InRange(box.MaxX, 238, 242);
        Assert.InRange(box.MinY, 98, 102);
        Assert.InRange(box.MaxY, 248, 252);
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
