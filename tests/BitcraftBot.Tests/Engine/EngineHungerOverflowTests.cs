using BitcraftBot.Engine;
using BitcraftBot.Server.World;

namespace BitcraftBot.Tests.EngineTests;

// v0.5.9 (E-004) : faim et famine lues sur le serveur dans le moteur, tas au sol à ton nom, coups datés.
public class EngineHungerOverflowTests
{
    private const ulong Me = 42;

    private static ServerPosition At(double east, double north) => new(east * 3, north * 3);

    private static NearbyResource Tree(ulong id, double east, double north, int? health = 100) =>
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

    private static EngineHarness World(double satiation, params NearbyResource[] trees)
    {
        var h = new EngineHarness();
        var me = At(100, 100);
        h.World.Snapshot = new PlayerSnapshot
        {
            EntityId = Me, Position = me, Destination = me, Health = 100, Satiation = satiation, MaxSatiation = 100,
            Stamina = 100, MaxStamina = 100, Resources = trees,
        };
        h.World.Cart = CartWith(At(101, 100), new CargoSlot(null, 0, 1));
        return h;
    }

    private static void Strike(EngineHarness h, ulong id) =>
        h.World.Update(s => s with { Action = new ActionInfo("Extract", 0, 1000, id, null), LastExtract = new ExtractInfo(id, 10) });

    private static void Fell(EngineHarness h, ulong id)
    {
        h.World.Update(s => s with { Resources = s.Resources.Where(r => r.EntityId != id).ToList(), Action = null });
        h.World.UpdateCart(AddTrunk);
    }

    private static void HitAndFell(EngineHarness h, TimeSpan after) =>
        h.Skills.Hit = (tree, _) =>
        {
            Strike(h, tree.EntityId);
            h.Clock.At(after, () => Fell(h, tree.EntityId));
            return Task.FromResult(SkillResult.Ok(tree.EntityId));
        };

    // Repas réussi : la faim remonte à 100 deux secondes après la demande.
    private static void EatWorks(EngineHarness h) =>
        h.Skills.Eat = _ =>
        {
            h.Clock.At(TimeSpan.FromSeconds(2), () => h.World.Update(s => s with { Satiation = 100 }));
            return Task.FromResult(SkillResult.Ok());
        };

    private static GroundBag Bag(ulong id, ulong owner, params ItemStackInfo[] stacks) =>
        new(id, At(102, 100), 2, "E", owner, BagOwner.AMoi, new DateTimeOffset(2026, 12, 14, 10, 5, 0, TimeSpan.Zero) + TimeSpan.FromSeconds(30), null, stacks);

    private static bool Logged(EngineHarness h, string part) => h.Log.Lines.Any(l => l.Message.Contains(part, StringComparison.Ordinal));

    [Fact]
    public async Task LongT4AtHalfHungerEatsBeforeTheFirstHit()
    {
        // 80 000 points ≈ 80 min de coupe ; faim 50 ≈ 50 min : manger d'abord.
        var h = World(50, Tree(1, 102, 100, health: 80000));
        EatWorks(h);
        var hitAtSatiation = -1.0;
        h.Skills.Hit = (tree, _) =>
        {
            hitAtSatiation = h.World.Snapshot!.Satiation ?? -1;
            Strike(h, tree.EntityId);
            h.Clock.At(TimeSpan.FromSeconds(20), () => Fell(h, tree.EntityId));
            return Task.FromResult(SkillResult.Ok(tree.EntityId));
        };
        var stop = await h.RunAsync(new HarvestWoodLoop(4));
        Assert.Equal(StopKind.Fin, stop.Kind);
        Assert.Equal(1, h.Skills.Eats);
        Assert.Equal(100, hitAtSatiation);
        Assert.Equal(1, h.Runner.Status.Counters[HarvestWoodLoop.Meals]);
        Assert.Contains(h.Statuses, s => s.StepName == "Manger");
    }

    [Fact]
    public async Task EnoughHungerDoesNotEat()
    {
        // 20 000 points ≈ 20 min ; faim 95 ≈ 95 min : rien à faire.
        var h = World(95, Tree(1, 102, 100, health: 20000));
        EatWorks(h);
        HitAndFell(h, TimeSpan.FromSeconds(20));
        await h.RunAsync(new HarvestWoodLoop(4));
        Assert.Equal(0, h.Skills.Eats);
    }

    [Fact]
    public async Task FailedMealBeforeACutDoesNotStopTheTask()
    {
        // Faim 85 : pas assez pour 80 min + marge, mais assez pour ne pas tomber à 0 pendant l'arbre.
        var h = World(85, Tree(1, 102, 100, health: 80000));
        h.Skills.Eat = _ => Task.FromResult(SkillResult.Failed("« Potion » est avant la nourriture dans le sac", canRetry: true));
        HitAndFell(h, TimeSpan.FromSeconds(20));
        var stop = await h.RunAsync(new HarvestWoodLoop(4));
        Assert.Equal(StopKind.Fin, stop.Kind);
        Assert.Single(h.Skills.Hits);
        Assert.True(Logged(h, "Potion"));
    }

    [Fact]
    public async Task HungerThatWouldRunOutDuringTheTreeWithoutFoodStopsBeforeFamine()
    {
        var h = World(50, Tree(1, 102, 100, health: 80000));
        h.Skills.Eat = _ => Task.FromResult(SkillResult.Failed("plus de nourriture dans le sac", canRetry: true) with { Lasting = true });
        HitAndFell(h, TimeSpan.FromSeconds(20));
        var stop = await h.RunAsync(new HarvestWoodLoop(4));
        Assert.Equal(StopKind.Echec, stop.Kind);
        Assert.Contains("repas impossible", stop.Reason);
        Assert.Empty(h.Skills.Hits);
    }

    [Fact]
    public async Task PassingMealPauseDoesNotStopBeforeFamine()
    {
        // Faim qui tomberait à 0 pendant l'arbre, mais le repas automatique est seulement en pause : pas d'arrêt.
        var h = World(50, Tree(1, 102, 100, health: 80000));
        h.Skills.Eat = _ => Task.FromResult(SkillResult.Failed("repas automatique en pause jusqu'à 12:05 (deux échecs)", canRetry: true));
        HitAndFell(h, TimeSpan.FromSeconds(20));
        var stop = await h.RunAsync(new HarvestWoodLoop(4));
        Assert.Equal(StopKind.Fin, stop.Kind);
        Assert.Single(h.Skills.Hits);
    }

    [Fact]
    public async Task LateBagWithUnreadableTimerIsIgnored()
    {
        var h = World(90, Tree(1, 102, 100));
        h.Skills.Hit = (tree, _) =>
        {
            Strike(h, tree.EntityId);
            h.Clock.At(TimeSpan.FromSeconds(10), () => h.World.Update(s => s with
            {
                GroundBags = [new GroundBag(600, At(102, 100), 2, "E", Me, BagOwner.AMoi, null, null, [new ItemStackInfo(250000, 1, IsCargo: true)])],
            }));
            h.Clock.At(TimeSpan.FromSeconds(30), () => Fell(h, tree.EntityId));
            return Task.FromResult(SkillResult.Ok(tree.EntityId));
        };
        var stop = await h.RunAsync(new HarvestWoodLoop(4));
        Assert.DoesNotContain("tombés au sol", stop.Reason);
        Assert.Equal(1, h.Runner.Status.Counters[HarvestWoodLoop.TreesCut]);
    }

    [Fact]
    public async Task FoodTooBigForTheGapIsNotAFailure()
    {
        var h = World(85, Tree(1, 102, 100, health: 80000));
        h.Skills.Eat = _ => Task.FromResult(SkillResult.Failed("« Pain » (+25) dépasserait le manque (15)", canRetry: false));
        HitAndFell(h, TimeSpan.FromSeconds(20));
        var stop = await h.RunAsync(new HarvestWoodLoop(4));
        Assert.Equal(StopKind.Fin, stop.Kind);
        Assert.True(Logged(h, "Pas de repas avant l'arbre"));
        Assert.DoesNotContain(h.Statuses, s => s.StepName == "Manger");
    }

    [Fact]
    public async Task StarvingWithoutFoodStopsBeforeAnyHit()
    {
        var h = World(0, Tree(1, 102, 100));
        h.Skills.Eat = _ => Task.FromResult(SkillResult.Failed("plus de nourriture dans le sac", canRetry: true) with { Lasting = true });
        HitAndFell(h, TimeSpan.FromSeconds(20));
        var stop = await h.RunAsync(new HarvestWoodLoop(4));
        Assert.Equal(StopKind.Echec, stop.Kind);
        Assert.Contains("faim à 0", stop.Reason);
        Assert.Contains("plus de nourriture", stop.Reason);
        Assert.Empty(h.Skills.Hits);
    }

    [Fact]
    public async Task StarvingDuringTheCutEatsThenTheCutGoesOn()
    {
        var h = World(30, Tree(1, 102, 100));
        EatWorks(h);
        h.Skills.Hit = (tree, _) =>
        {
            Strike(h, tree.EntityId);
            h.Clock.At(TimeSpan.FromSeconds(30), () => h.World.Update(s => s with { Satiation = 0 }));
            h.Clock.At(TimeSpan.FromSeconds(60), () => Fell(h, tree.EntityId));
            return Task.FromResult(SkillResult.Ok(tree.EntityId));
        };
        var stop = await h.RunAsync(new HarvestWoodLoop(4));
        Assert.Equal(StopKind.Fin, stop.Kind);
        Assert.Equal(1, h.Skills.Eats);
        Assert.Equal(1, h.Runner.Status.Counters[HarvestWoodLoop.TreesCut]);
    }

    [Fact]
    public async Task StarvingDuringTheCutWithoutFoodStops()
    {
        var h = World(30, Tree(1, 102, 100));
        h.Skills.Hit = (tree, _) =>
        {
            Strike(h, tree.EntityId);
            h.Clock.At(TimeSpan.FromSeconds(30), () => h.World.Update(s => s with { Satiation = 0, Health = 90 }));
            return Task.FromResult(SkillResult.Ok(tree.EntityId));
        };
        var stop = await h.RunAsync(new HarvestWoodLoop(4));
        Assert.Equal(StopKind.Echec, stop.Kind);
        Assert.Contains("faim à 0", stop.Reason);
    }

    [Fact]
    public async Task TrunksFallingToTheGroundMeanCartFull()
    {
        var h = World(90, Tree(1, 102, 100), Tree(2, 100, 102));
        h.World.Cart = CartWith(At(101, 100), new CargoSlot(null, 0, 1), new CargoSlot(null, 0, 1));
        h.Skills.Hit = (tree, _) =>
        {
            Strike(h, tree.EntityId);
            h.Clock.At(TimeSpan.FromSeconds(10), () => h.World.Update(s => s with
            {
                GroundBags = [Bag(500, Me, new ItemStackInfo(250000, 1, IsCargo: true))],
            }));
            return Task.FromResult(SkillResult.Ok(tree.EntityId));
        };
        var stop = await h.RunAsync(new HarvestWoodLoop(4));
        Assert.Equal(StopKind.Fin, stop.Kind);
        Assert.Contains("troncs tombés au sol", stop.Reason);
        Assert.Single(h.Skills.Hits);
    }

    [Fact]
    public async Task OnlyItemsOnTheGroundIsAnAlertNotAStop()
    {
        var h = World(90, Tree(1, 102, 100));
        h.Skills.Hit = (tree, _) =>
        {
            Strike(h, tree.EntityId);
            h.Clock.At(TimeSpan.FromSeconds(10), () => h.World.Update(s => s with { GroundBags = [Bag(500, Me, new ItemStackInfo(1000, 3, IsCargo: false))] }));
            h.Clock.At(TimeSpan.FromSeconds(30), () => Fell(h, tree.EntityId));
            return Task.FromResult(SkillResult.Ok(tree.EntityId));
        };
        var stop = await h.RunAsync(new HarvestWoodLoop(4));
        Assert.Equal(StopKind.Fin, stop.Kind);
        Assert.Equal(1, h.Runner.Status.Counters[HarvestWoodLoop.TreesCut]);
        Assert.Equal(1, h.Runner.Status.Counters[HarvestWoodLoop.ItemsDropped]);
        Assert.True(Logged(h, "Sac plein"));
    }

    [Fact]
    public async Task BagsAlreadyThereOrOfSomeoneElseDoNotCount()
    {
        var h = World(90, Tree(1, 102, 100));
        h.World.Update(s => s with { GroundBags = [Bag(500, Me, new ItemStackInfo(250000, 2, IsCargo: true))] });
        h.Skills.Hit = (tree, _) =>
        {
            Strike(h, tree.EntityId);
            h.Clock.At(TimeSpan.FromSeconds(10), () => h.World.Update(s => s with
            {
                GroundBags = [Bag(500, Me, new ItemStackInfo(250000, 2, IsCargo: true)), Bag(501, 7, new ItemStackInfo(250000, 5, IsCargo: true))],
            }));
            h.Clock.At(TimeSpan.FromSeconds(30), () => Fell(h, tree.EntityId));
            return Task.FromResult(SkillResult.Ok(tree.EntityId));
        };
        var stop = await h.RunAsync(new HarvestWoodLoop(4));
        Assert.DoesNotContain("tombés au sol", stop.Reason);
        Assert.Equal(1, h.Runner.Status.Counters[HarvestWoodLoop.TreesCut]);
    }

    [Fact]
    public async Task IdenticalHitsWithNewTimestampsAreProgress()
    {
        // Points de l'arbre pas lus : seuls les coups prouvent le progrès. Mêmes dégâts à chaque coup, heure différente.
        var h = World(90, Tree(1, 102, 100, health: null));
        h.Skills.Hit = (tree, _) =>
        {
            h.World.Update(s => s with { Action = new ActionInfo("Extract", 0, 1000, tree.EntityId, null), LastExtract = new ExtractInfo(tree.EntityId, 10, 1) });
            for (var i = 1; i <= 10; i++)
            {
                var at = 1 + i * 30_000_000L;
                h.Clock.At(TimeSpan.FromSeconds(30 * i), () => h.World.Update(s => s with { LastExtract = new ExtractInfo(tree.EntityId, 10, at) }));
            }
            h.Clock.At(TimeSpan.FromMinutes(5) + TimeSpan.FromSeconds(10), () => Fell(h, tree.EntityId));
            return Task.FromResult(SkillResult.Ok(tree.EntityId));
        };
        var stop = await h.RunAsync(new HarvestWoodLoop(4));
        Assert.Equal(StopKind.Fin, stop.Kind);
        Assert.Equal(1, h.Runner.Status.Counters[HarvestWoodLoop.TreesCut]);
        Assert.False(h.Runner.Status.Counters.ContainsKey(HarvestWoodLoop.Misses));
    }

    [Fact]
    public void HungerRuleAndMeter()
    {
        var s = new PlayerSnapshot { Satiation = 50 };
        Assert.Equal(HungerVerdict.MangerAvant, HungerRule.Check(s, 80000, 1, 1000).Verdict);
        Assert.Equal(HungerVerdict.Assez, HungerRule.Check(s, 20000, 1, 1000).Verdict);
        Assert.Equal(HungerVerdict.Famine, HungerRule.Check(s with { Satiation = 0 }, 100, 1, 1000).Verdict);
        Assert.Equal(HungerVerdict.Inconnue, HungerRule.Check(new PlayerSnapshot(), 100, 1, 1000).Verdict);

        var t0 = new DateTimeOffset(2026, 12, 19, 12, 0, 0, TimeSpan.Zero);
        var m = new HungerMeter();
        m.Note(t0, 80);
        m.Note(t0 + TimeSpan.FromMinutes(4), 72);
        Assert.Equal(1, m.PerMinute);
        m.Note(t0 + TimeSpan.FromMinutes(5), 70);
        Assert.Equal(2, m.PerMinute, 3);
        // Repas : la mesure repart, la dernière valeur reste.
        m.Note(t0 + TimeSpan.FromMinutes(6), 100);
        Assert.Equal(2, m.PerMinute, 3);
        // Valeur folle (faim qui chute de 60 en 5 min) : ignorée.
        m.Note(t0 + TimeSpan.FromMinutes(11), 40);
        Assert.Equal(2, m.PerMinute, 3);
    }
}
