using BitcraftBot.Core.Logging;
using BitcraftBot.Engine;
using BitcraftBot.Server;
using BitcraftBot.Server.World;

namespace BitcraftBot.Tests.EngineTests;

// 27/12 (Julien : « que ta carte reflète bien le monde réel ») : vrais arbres lus sur le serveur autour de Riverwood (carte gardée du
// 26/12), case calculée à part d'après le code officiel (small_hex_tile.rs, HexCoordinates.scale), et relecture de la carte.
[Collection(DangerMemory.Name)]
public sealed class RealPositionsTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "bitcraftbot-tests", Guid.NewGuid().ToString("N"));
    private readonly SessionLog _log;

    public RealPositionsTests() => _log = new SessionLog(_root, "0.0.0");

    public void Dispose()
    {
        _log.Dispose();
        if (Directory.Exists(_root))
        {
            Directory.Delete(_root, recursive: true);
        }
    }

    private static NearbyResource Tree(ulong id, double x, double z, PlantingCheck planting = PlantingCheck.Unknown) =>
        new(id, 26, "Mature Pine Tree", 4, "Tree", new ServerPosition(x, z), 0) { Planting = planting };

    // x, z : petite case du serveur ; est, nord : grande case ; n, e : coordonnées affichées par le jeu. Le premier est l'arbre visé
    // par l'essai du 27/12 à 0h05 (« N 9423, E 6813 »), choisi par Julien dans la case (6814, 9424).
    // Du clic à l'arbre : le pixel cliqué au milieu de la case peinte rend la case, la case contient l'arbre, le bot y va.
    [Theory]
    [InlineData(20441, 28271, 6814, 9424, 9423, 6813)]
    [InlineData(20653, 27796, 6884, 9265, 9265, 6884)]
    [InlineData(20481, 28307, 6827, 9436, 9435, 6827)]
    [InlineData(20660, 27895, 6887, 9298, 9298, 6886)]
    [InlineData(20581, 28323, 6860, 9441, 9441, 6860)]
    [InlineData(20498, 28327, 6833, 9442, 9442, 6832)]
    [InlineData(20618, 28229, 6873, 9410, 9409, 6872)]
    [InlineData(20542, 27989, 6848, 9330, 9329, 6847)]
    [InlineData(20657, 27898, 6885, 9299, 9299, 6885)]
    [InlineData(20591, 27898, 6863, 9299, 9299, 6863)]
    [InlineData(20302, 28009, 6767, 9336, 9336, 6767)]
    [InlineData(20605, 27953, 6869, 9318, 9317, 6868)]
    [InlineData(19992, 28228, 6663, 9409, 9409, 6664)]
    [InlineData(20320, 28339, 6773, 9446, 9446, 6773)]
    [InlineData(20143, 28201, 6714, 9400, 9400, 6714)]
    [InlineData(20365, 28229, 6789, 9410, 9409, 6788)]
    [InlineData(20172, 28076, 6724, 9359, 9358, 6724)]
    [InlineData(20560, 28406, 6853, 9469, 9468, 6853)]
    [InlineData(20613, 27801, 6871, 9267, 9267, 6871)]
    [InlineData(20717, 28262, 6905, 9421, 9420, 6905)]
    [InlineData(20494, 28011, 6831, 9337, 9337, 6831)]
    [InlineData(20164, 28055, 6722, 9352, 9351, 6721)]
    [InlineData(20497, 28110, 6832, 9370, 9370, 6832)]
    [InlineData(20275, 28239, 6758, 9413, 9413, 6758)]
    public void RealTreeIsInTheCellShownClickedAndVisited(int x, int z, int est, int nord, int n, int e)
    {
        var at = new ServerPosition(x, z);
        Assert.Equal((est, nord), CutArea.CellOf(at));
        Assert.Equal((n, e), (at.RoundedNorth, at.RoundedEast));

        // Carte peinte autour de l'arbre, seule sa case choisie.
        const int size = 200;
        const double cell = 24;
        var ground = new NightCells((est, nord), 8, _ => 0x203040, (_, _) => ((short)10, (short)0));
        double viewX = est + 0.3, viewY = (nord - 0.4) * NightRaster.Row;
        var plain = new uint[size * size];
        var chosen = new uint[size * size];
        NightRaster.Render(new NightScene(ground, [], [], [], new HashSet<(int, int)>(), []), viewX, viewY, cell, 1, plain, size, size, 1);
        NightRaster.Render(new NightScene(ground, [], [], [], new HashSet<(int, int)> { (est, nord) }, []), viewX, viewY, cell, 1, chosen, size, size, 1);
        var lit = 0;
        for (var i = 0; i < plain.Length; i++)
        {
            // Même calcul que le clic (NightMap.ToWorld puis CellOf).
            double px = viewX + (i % size + 0.5 - size / 2.0) / cell, py = viewY - (i / size + 0.5 - size / 2.0) / cell;
            var clicked = PathCheck.CellOf(px, py / NightRaster.Row);
            Assert.Equal(clicked == (est, nord), plain[i] != chosen[i]);
            lit += plain[i] != chosen[i] ? 1 : 0;
        }
        Assert.InRange(lit, 400, 600);

        // Le bot : seul l'arbre de la case choisie est permis, et c'est là qu'il va.
        var zones = new ZoneCircuit(new ZoneSettings { Home = at, Cells = new HashSet<(int E, int N)> { (est, nord) } }) { Terrain = (_, _) => ((short)10, (short)0) };
        var far = Tree(2, x + 9, z, PlantingCheck.Clear);
        Assert.True(zones.InCutArea(at));
        Assert.False(zones.InCutArea(far.Position));
        var next = zones.Next([Tree(1, x, z, PlantingCheck.Clear), far], 4, new ServerPosition(x - 60, z), new DateTime(2026, 12, 27, 0, 0, 0, DateTimeKind.Utc));
        Assert.True(next.Target is { } goal && goal.ScreenDistanceTo(at) < 0.01, next.ToString());
    }

    [Fact]
    public void ASurveyRemovesFelledTreesAndRefreshesTheOthers()
    {
        var now = new DateTime(2026, 12, 18, 0, 0, 0, DateTimeKind.Utc);
        var memory = new ResourceMemory(() => now);
        memory.Update([Tree(1, 20441, 28271, PlantingCheck.Clear), Tree(2, 20444, 28272), Tree(3, 20900, 28271)], null);
        now = now.AddDays(9);

        var chunk = Area.ChunkIndexOf(new ServerPosition(20441, 28271));
        var (added, gone) = memory.Survey(new SweptResources(new HashSet<ulong> { chunk }, [Tree(1, 20441, 28271), Tree(4, 20445, 28273)]));

        Assert.Equal((1, 1), (added, gone));
        Assert.Equal(now, memory.LastSeen(1));
        Assert.Null(memory.LastSeen(2));
        Assert.Equal(now.AddDays(-9), memory.LastSeen(3));
        Assert.Equal(PlantingCheck.Clear, memory.Update([], null).Single(r => r.EntityId == 1).Planting);
        Assert.Equal(PlantingCheck.Unknown, memory.Update([], null).Single(r => r.EntityId == 4).Planting);
    }

    [Fact]
    public void TheSweepCoversTheWholeMap()
    {
        var stash = ZoneSettings.RiverwoodStash;
        var chunks = SweptResources.ChunksFor(stash, 155);
        Assert.Equal(chunks.Count, chunks.Distinct().Count());
        for (var a = 0; a < 360; a += 5)
        {
            foreach (var r in new[] { 0, 60, 145 })
            {
                Assert.Contains(Area.ChunkIndexOf(new ServerPosition(stash.X + 3 * r * Math.Cos(a), stash.Z + 3 * r * Math.Sin(a))), chunks);
            }
        }
        Assert.InRange(chunks.Count, 60, 130);
    }

    private const string Id = "c200aaaabbbbccccddddeeeeffff00001111222233334444555566667777cc03";

    private static string Applied(params (int Id, int X, int Z)[] trees) => H1ServerTests.Initial(
        H1ServerTests.Table("user_state", H1ServerTests.Rows($$"""{"identity":{"__identity__":"0x{{Id}}"},"entity_id":77,"can_sign_in":true}""")),
        H1ServerTests.Table("mobile_entity_state", H1ServerTests.Rows("""{"entity_id":77,"location_x":20400000,"location_z":28128000,"destination_x":20400000,"destination_z":28128000,"dimension":1}""")),
        H1ServerTests.Table("location_state", H1ServerTests.Rows([.. trees.Select(t => $$"""{"entity_id":{{t.Id}},"chunk_index":1,"x":{{t.X}},"z":{{t.Z}},"dimension":1}""")])),
        H1ServerTests.Table("resource_state", H1ServerTests.Rows([.. trees.Select(t => $$"""{"entity_id":{{t.Id}},"resource_id":26,"direction_index":0}""")])));

    private const string Nothing = """{ "TransactionUpdate": { "status": { "Committed": { "tables": [] } } } }""";

    private ServerReader Following()
    {
        var reader = new ServerReader(_log, _ => null);
        reader.OnMessage($$"""{ "IdentityToken": { "identity": { "__identity__": "0x{{Id}}" }, "token": "x", "connection_id": { "__connection_id__": 1 } } }""");
        reader.OnMessage(Applied());
        reader.OnMessage(Applied());
        Assert.NotNull(reader.ResourceArea);
        return reader;
    }

    // Un pas de la lecture (la zone n'est revérifiée qu'une fois par seconde).
    private static void Step(ServerReader reader)
    {
        Thread.Sleep(1100);
        reader.OnMessage(Nothing);
    }

    [Fact]
    public void FarTreesAreReadAgainButNeverPassForLiveOnes()
    {
        var reader = Following();
        var stash = ZoneSettings.RiverwoodStash;
        Assert.True(reader.StartSweep(stash, 60));
        Assert.False(reader.StartSweep(stash, 60));
        var left = reader.SweepLeft;
        reader.SweepPaused = true;
        Step(reader);
        var normal = reader.FollowQueries(77, reader.ResourceArea).Count;
        reader.SweepPaused = false;
        Step(reader);
        var with = reader.FollowQueries(77, reader.ResourceArea);
        Assert.True(with.Count > normal);

        // Un arbre près du personnage, un autre à 50 cases, dans un morceau relu.
        var far = SweptResources.ChunksFor(stash, 60).First(c => !reader.ResourceArea!.Value.ChunkIndexes().Contains(c));
        var (fx, fz) = ((int)((far - 1) % 1000) * 96 + 5, (int)((far - 1) / 1000) * 96 + 5);
        Assert.Contains(with, q => q.StartsWith("SELECT resource_state") && q.EndsWith($"= {far}"));
        reader.OnMessage(Applied((1, 20410, 28130), (2, fx, fz)));

        Assert.Equal([1UL], reader.Snapshot().Resources.Select(r => r.EntityId));
        var swept = Assert.Single(reader.TakeSwept());
        Assert.Equal([1UL, 2UL], swept.Resources.Select(r => r.EntityId).Order());
        Assert.All(swept.Resources, r => Assert.Equal(PlantingCheck.Unknown, r.Planting));
        Assert.True(reader.SweepLeft < left);

        // Jusqu'au bout, puis lecture normale.
        for (var i = 0; i < 10 && reader.SweepLeft > 0; i++)
        {
            Step(reader);
            reader.OnMessage(Applied((1, 20410, 28130)));
        }
        Assert.Equal(0, reader.SweepLeft);
        Step(reader);
        Assert.Equal(normal, reader.FollowQueries(77, reader.ResourceArea).Count);
    }

    // Relecture : lot accepté puis lot suivant refusé, les arbres du premier sont encore dans le cache et doivent rester cachés.
    [Fact]
    public void ARefusalAfterAGoodBatchStillHidesItsTrees()
    {
        var reader = Following();
        var stash = ZoneSettings.RiverwoodStash;
        Assert.True(reader.StartSweep(stash, 155));
        Step(reader);
        var far = SweptResources.ChunksFor(stash, 155).First(c => !reader.ResourceArea!.Value.ChunkIndexes().Contains(c));
        reader.OnMessage(Applied((1, 20410, 28130), (2, (int)((far - 1) % 1000) * 96 + 5, (int)((far - 1) / 1000) * 96 + 5)));
        Step(reader);
        reader.OnMessage("""{ "SubscriptionError": { "request_id": 3, "error": "trop lourd" } }""");
        Assert.True(reader.SweepRefused);
        Assert.Equal([1UL], reader.Snapshot().Resources.Select(r => r.EntityId));
        reader.OnMessage(Applied((1, 20410, 28130)));
        Assert.Equal([1UL], reader.Snapshot().Resources.Select(r => r.EntityId));
        Assert.Equal(0, reader.SweepLeft);
    }

    [Fact]
    public void ARefusedSweepCostsNothingElse()
    {
        var reader = Following();
        Assert.True(reader.StartSweep(ZoneSettings.RiverwoodStash, 60));
        Step(reader);
        reader.OnMessage("""{ "SubscriptionError": { "request_id": 3, "error": "trop lourd" } }""");
        Assert.True(reader.SweepRefused);
        Assert.Empty(reader.Degraded);
        Assert.NotNull(reader.ResourceArea);
        Assert.False(reader.StartSweep(ZoneSettings.RiverwoodStash, 60));
    }
}
