using BitcraftBot.Engine;
using BitcraftBot.Server.World;

namespace BitcraftBot.Tests.EngineTests;

// v0.5.9 (E-005) : céder l'arbre qu'un autre joueur coupe (jugé seulement quand le bot ne frappe pas), sac qui déborde.
public class EngineContestBagTests
{
    private const ulong Me = 42;

    private static ServerPosition At(double east, double north) => new(east * 3, north * 3);

    private static NearbyResource Tree(ulong id, double east, double north, int health = 20000) =>
        new(id, 26, "Mature Pine Tree", 4, "Tree", At(east, north), 0) { Health = health, MaxHealth = health };

    private static CartInfo CartWith(ServerPosition at, params CargoSlot[] slots) =>
        new(77, at, false, slots.Count(s => !s.IsEmpty), slots.Length, slots.Count(s => s.Quantity < s.Capacity)) { Slots = slots };

    private static CartInfo AddTrunk(CartInfo c)
    {
        var slots = c.Slots.ToList();
        var i = slots.FindIndex(s => s.IsEmpty);
        if (i >= 0)
        {
            slots[i] = slots[i] with { ItemId = 250000, Quantity = 1 };
        }
        return CartWith(c.Position, slots.ToArray());
    }

    private static EngineHarness World(params NearbyResource[] trees)
    {
        var h = new EngineHarness();
        var me = At(100, 100);
        h.World.Snapshot = new PlayerSnapshot
        {
            EntityId = Me, Position = me, Destination = me, Health = 100, Satiation = 100, MaxSatiation = 100,
            Stamina = 100, MaxStamina = 100, Resources = trees,
        };
        h.World.Cart = CartWith(At(101, 100), new CargoSlot(null, 0, 1), new CargoSlot(null, 0, 1));
        return h;
    }

    private static void SetHealth(EngineHarness h, ulong id, int health) =>
        h.World.Update(s => s with { Resources = s.Resources.Select(r => r.EntityId == id ? r with { Health = health } : r).ToList() });

    private static void Fell(EngineHarness h, ulong id)
    {
        h.World.Update(s => s with { Resources = s.Resources.Where(r => r.EntityId != id).ToList(), Action = null });
        h.World.UpdateCart(AddTrunk);
    }

    // Le bot coupe : un coup de 300 points toutes les 2 s (coups datés) ; « lost » = part des points perdus sans coup lu
    // (coups du bot manqués à la lecture : ×1,21 vu le 19/12).
    private static void Cut(EngineHarness h, ulong id, int health, TimeSpan from, int hits, double unreadShare)
    {
        var hp = (double)health;
        for (var i = 1; i <= hits; i++)
        {
            var at = from + TimeSpan.FromSeconds(2 * i);
            hp -= 300 * (1 + unreadShare);
            var left = (int)Math.Max(1, hp);
            var stamp = at.Ticks;
            h.Clock.At(at, () =>
            {
                h.World.Update(s => s with
                {
                    Action = new ActionInfo("Extract", 0, 1000, id, null),
                    LastExtract = new ExtractInfo(id, 300, stamp),
                    Resources = s.Resources.Select(r => r.EntityId == id ? r with { Health = left } : r).ToList(),
                });
            });
        }
    }

    private sealed class LastPoint : ICheckpointStore
    {
        public TaskCheckpoint? Point;
        public bool CededSaved;

        public TaskCheckpoint? Load() => null;

        public void Save(TaskCheckpoint checkpoint)
        {
            Point = checkpoint;
            CededSaved |= checkpoint.Blacklist.ContainsKey(1) && checkpoint.TreeId is null;
        }

        public void Clear()
        {
        }
    }

    [Fact]
    public async Task TreeLosingPointsDuringOurRestIsCeded()
    {
        var h = World(Tree(1, 102, 100), Tree(2, 100, 102));
        var store = new LastPoint();
        h.Runner.Checkpoints = store;
        var first = true;
        h.Skills.Hit = (tree, _) =>
        {
            if (first && tree.EntityId == 1)
            {
                first = false;
                Cut(h, 1, 20000, TimeSpan.Zero, 10, 0.21);
                // Repos du bot à 20 s (endurance basse, plus d'action) : un autre joueur continue de couper l'arbre 1.
                h.Clock.At(TimeSpan.FromSeconds(21), () => h.World.Update(s => s with { Action = null, Stamina = 10 }));
                // L'endurance remonte 2 min plus tard : le bot attend avant l'arbre suivant.
                h.Clock.At(TimeSpan.FromMinutes(2), () => h.World.Update(s => s with { Stamina = 100 }));
                for (var i = 1; i <= 15; i++)
                {
                    var hp = 15000 - i * 300;
                    h.Clock.At(TimeSpan.FromSeconds(21 + 2 * i), () => SetHealth(h, 1, hp));
                }
                return Task.FromResult(SkillResult.Ok(1));
            }
            h.World.Update(s => s with { Action = new ActionInfo("Extract", 0, 1000, tree.EntityId, null), LastExtract = new ExtractInfo(tree.EntityId, 300, 1) });
            h.Clock.At(TimeSpan.FromSeconds(20), () => Fell(h, tree.EntityId));
            return Task.FromResult(SkillResult.Ok(tree.EntityId));
        };
        var stop = await h.RunAsync(new HarvestWoodLoop(4));
        Assert.Equal(1, h.Runner.Status.Counters[HarvestWoodLoop.Ceded]);
        Assert.False(h.Runner.Status.Counters.ContainsKey(HarvestWoodLoop.Misses));
        Assert.Contains(2UL, h.Skills.Hits);
        Assert.Equal(1, h.Runner.Status.Counters[HarvestWoodLoop.TreesCut]);
        Assert.Contains(h.Log.Lines, l => l.Message.Contains("laissé à un autre joueur", StringComparison.Ordinal));
        Assert.Contains(h.Statuses, s => s.StepName == "Attendre l'endurance");
        // Cession sauvée dans le point de reprise : arbre 1 en liste noire, plus d'arbre en cours.
        Assert.True(store.CededSaved);
        Assert.False(h.Runner.Status.Counters.ContainsKey(HarvestWoodLoop.Misses));
        Assert.NotNull(stop);
    }

    [Fact]
    public async Task LongCutWithUnreadHitsIsNeverCeded()
    {
        // 20 min de coupe avec 21 % de points perdus sans coup lu, et des repos d'endurance sans baisse : jamais cédé.
        var h = World(Tree(1, 102, 100, health: 200000));
        h.Skills.Hit = (tree, _) =>
        {
            var t = TimeSpan.Zero;
            var hp = 200000;
            for (var cycle = 0; cycle < 4; cycle++)
            {
                Cut(h, 1, hp, t, 150, 0.21);
                hp -= (int)(150 * 300 * 1.21);
                t += TimeSpan.FromSeconds(300);
                var restAt = t + TimeSpan.FromSeconds(1);
                h.Clock.At(restAt, () => h.World.Update(s => s with { Action = null, Stamina = 10 }));
                h.Clock.At(restAt + TimeSpan.FromSeconds(30), () => h.World.Update(s => s with { Stamina = 100 }));
                t += TimeSpan.FromSeconds(35);
            }
            h.Clock.At(t + TimeSpan.FromSeconds(1), () => Fell(h, 1));
            return Task.FromResult(SkillResult.Ok(1));
        };
        var stop = await h.RunAsync(new HarvestWoodLoop(4));
        Assert.Equal(StopKind.Fin, stop.Kind);
        Assert.False(h.Runner.Status.Counters.ContainsKey(HarvestWoodLoop.Ceded));
        Assert.Equal(1, h.Runner.Status.Counters[HarvestWoodLoop.TreesCut]);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task BagOverflowStopsOnlyWhenTheSwitchIsOn(bool stopOnBagFull)
    {
        var h = World(Tree(1, 102, 100));
        h.Skills.Hit = (tree, _) =>
        {
            h.World.Update(s => s with { Action = new ActionInfo("Extract", 0, 1000, tree.EntityId, null), LastExtract = new ExtractInfo(tree.EntityId, 300, 1) });
            h.Clock.At(TimeSpan.FromSeconds(10), () => h.World.Update(s => s with
            {
                GroundBags = [new GroundBag(500, At(102, 100), 2, "E", Me, BagOwner.AMoi,
                    new DateTimeOffset(2026, 12, 14, 10, 5, 30, TimeSpan.Zero), null, [new ItemStackInfo(1000, 3, IsCargo: false)])],
            }));
            h.Clock.At(TimeSpan.FromSeconds(30), () => Fell(h, tree.EntityId));
            return Task.FromResult(SkillResult.Ok(tree.EntityId));
        };
        var stop = await h.RunAsync(new HarvestWoodLoop(4, new HarvestOptions(StopOnBagFull: stopOnBagFull)));
        Assert.Equal(StopKind.Fin, stop.Kind);
        if (stopOnBagFull)
        {
            Assert.StartsWith("sac plein", stop.Reason); // v0.5.10 (E-009) : la notification de la fenêtre lit ce début.
            Assert.False(h.Runner.Status.Counters.ContainsKey(HarvestWoodLoop.TreesCut));
        }
        else
        {
            Assert.Equal(1, h.Runner.Status.Counters[HarvestWoodLoop.TreesCut]);
        }
    }
}
