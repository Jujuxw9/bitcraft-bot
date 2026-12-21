using System.Text.Json;
using BitcraftBot.Engine;
using BitcraftBot.Server.World;

namespace BitcraftBot.Tests.EngineTests;

// Cycle (21/12) : partir au dépôt dès que le sac n'a plus que 2 cases d'objets libres (serveur), avant que des objets tombent.
public class EngineBagLowTests
{
    private const ulong Me = 42;

    private static ServerPosition At(double east, double north) => new(east * 3, north * 3);

    private static NearbyResource Tree(ulong id, double east, double north, int? health = 100) =>
        new(id, 26, "Mature Pine Tree", 4, "Tree", At(east, north), 0) { Health = health, MaxHealth = health };

    private static EngineHarness World(int? bagFree, params NearbyResource[] trees)
    {
        var h = new EngineHarness();
        var me = At(100, 100);
        h.World.Snapshot = new PlayerSnapshot
        {
            EntityId = Me, Position = me, Destination = me, Health = 100, Satiation = 90, MaxSatiation = 100,
            Stamina = 100, MaxStamina = 100, Resources = trees, BagFreeSlots = bagFree, BagSlots = 16,
        };
        h.World.Cart = new CartInfo(77, At(101, 100), false, 0, 2, 2) { Slots = [new CargoSlot(null, 0, 250), new CargoSlot(null, 0, 250)] };
        return h;
    }

    private static (int Free, int Total) Room(string json, int cargoIndex)
    {
        using var doc = JsonDocument.Parse(json);
        return Inventories.BagRoom(doc.RootElement.Clone(), cargoIndex);
    }

    [Fact]
    public void BagRoomCountsEmptyUnlockedItemPocketsOnly()
    {
        var room = Room("""
        [
          [6000, {"some": [1020003, 12, {"Item": []}, {"none": []}]}, false],
          [6000, {"none": []}, false],
          [6000, {"none": []}, true],
          {"volume": 6000, "contents": null, "locked": false},
          [60000, {"none": []}, false]
        ]
        """, cargoIndex: 4);
        // Poche 0 pleine, 1 libre, 2 verrouillée (pas comptée), 3 libre ; 4 = cargo (pas comptée).
        Assert.Equal((2, 3), room);
    }

    [Fact]
    public async Task BagWithTwoFreeSlotsEndsFullBeforeTheNextTree()
    {
        var h = World(2, Tree(1, 102, 100));
        var loop = new HarvestWoodLoop(4, new HarvestOptions(BagLowSlots: 2));
        var stop = await h.RunAsync(loop);
        Assert.Equal(StopKind.Fin, stop.Kind);
        Assert.True(loop.EndedFull);
        Assert.Contains("sac presque plein", stop.Reason);
        Assert.Empty(h.Skills.Hits);
    }

    [Fact]
    public async Task BagFillingDuringTheCutEndsFullWithoutWaitingForTheTree()
    {
        var h = World(5, Tree(1, 102, 100, health: 80000));
        h.Skills.Hit = (tree, _) =>
        {
            h.World.Update(s => s with { Action = new ActionInfo("Extract", 0, 1000, tree.EntityId, null), LastExtract = new ExtractInfo(tree.EntityId, 10) });
            h.Clock.At(TimeSpan.FromSeconds(20), () => h.World.Update(s => s with { BagFreeSlots = 1 }));
            return Task.FromResult(SkillResult.Ok(tree.EntityId));
        };
        var loop = new HarvestWoodLoop(4, new HarvestOptions(BagLowSlots: 2));
        var stop = await h.RunAsync(loop);
        Assert.Equal(StopKind.Fin, stop.Kind);
        Assert.True(loop.EndedFull);
        Assert.Contains("1 case(s) libre(s)", stop.Reason);
    }

    [Fact]
    public async Task WithoutTheOptionOrWithoutReadingNothingChanges()
    {
        // Récolte seule (option éteinte) : 0 case libre ne l'arrête pas.
        var h = World(0, Tree(1, 102, 100));
        h.Skills.Hit = (tree, _) => Task.FromResult(SkillResult.Failed("raté", canRetry: false));
        var loop = new HarvestWoodLoop(4);
        await h.RunAsync(loop);
        Assert.False(loop.EndedFull);
        Assert.NotEmpty(h.Skills.Hits);
        // Sac pas lu (null) : pas de départ au dépôt.
        var h2 = World(null, Tree(1, 102, 100));
        h2.Skills.Hit = (tree, _) => Task.FromResult(SkillResult.Failed("raté", canRetry: false));
        var loop2 = new HarvestWoodLoop(4, new HarvestOptions(BagLowSlots: 2));
        await h2.RunAsync(loop2);
        Assert.False(loop2.EndedFull);
    }

    [Fact]
    public void CycleThresholdIsTwoFreeSlots()
    {
        Assert.True(WoodCycleLoop.BagLow(new PlayerSnapshot { BagFreeSlots = 2 }));
        Assert.False(WoodCycleLoop.BagLow(new PlayerSnapshot { BagFreeSlots = 3 }));
        Assert.False(WoodCycleLoop.BagLow(new PlayerSnapshot()));
    }
}
