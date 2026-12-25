using BitcraftBot.Engine;
using BitcraftBot.Server.World;

namespace BitcraftBot.Tests.EngineTests;

// v0.5.9 (E-007) : contrôle avant départ, objectif de la nuit, plan B.
public class EnginePreflightPlanBTests
{
    private static ServerPosition At(double east, double north) => new(east * 3, north * 3);

    private static NearbyResource Tree(ulong id, double east, double north) =>
        new(id, 27, "Mature Spruce Tree", 2, "Tree", At(east, north), 0) { Health = 100, MaxHealth = 100 };

    private static CartInfo CartWith(ServerPosition at, int cases) =>
        new(77, at, false, 0, cases, cases) { Slots = Enumerable.Range(0, cases).Select(_ => new CargoSlot(null, 0, 1)).ToArray() };

    private static CartInfo AddTrunk(CartInfo c)
    {
        var slots = c.Slots.ToList();
        var i = slots.FindIndex(s => s.IsEmpty);
        if (i >= 0)
        {
            slots[i] = slots[i] with { ItemId = 250000, Quantity = 1 };
        }
        return new CartInfo(c.EntityId, c.Position, false, slots.Count(s => !s.IsEmpty), slots.Count, slots.Count(s => s.IsEmpty)) { Slots = slots.ToArray() };
    }

    private static EngineHarness World(int cases, params NearbyResource[] trees)
    {
        var h = new EngineHarness();
        var me = At(100, 100);
        h.World.Snapshot = new PlayerSnapshot { Position = me, Destination = me, Health = 100, Satiation = 100, Resources = trees };
        h.World.Cart = CartWith(At(101, 100), cases);
        return h;
    }

    private static void HitAndFell(EngineHarness h) =>
        h.Skills.Hit = (tree, _) =>
        {
            h.World.Update(s => s with { Action = new ActionInfo("Extract", 0, 1000, tree.EntityId, null), LastExtract = new ExtractInfo(tree.EntityId, 10) });
            h.Clock.At(TimeSpan.FromSeconds(20), () =>
            {
                h.World.Update(s => s with { Resources = s.Resources.Where(r => r.EntityId != tree.EntityId).ToList(), Action = null });
                h.World.UpdateCart(AddTrunk);
            });
            return Task.FromResult(SkillResult.Ok(tree.EntityId));
        };

    [Fact]
    public void PreflightBlocksWithoutCartAndWarnsOnShortFood()
    {
        var ok = Preflight.Check(new PreflightInput(true, 80, 100, 200, false, true, true));
        Assert.True(ok.CanStart);
        Assert.Empty(ok.Warnings);
        var bad = Preflight.Check(new PreflightInput(false, 20, 100, 30, true, false, false));
        Assert.False(bad.CanStart);
        Assert.Contains(bad.Blocking, b => b.Contains("chariot"));
        Assert.Contains(bad.Warnings, w => w.Contains("réserve de repas"));
        Assert.Contains(bad.Warnings, w => w.Contains("potion"));
        Assert.Contains(bad.Warnings, w => w.Contains("repas automatique coupé"));
        Assert.Contains(bad.Warnings, w => w.Contains("reprise des récoltes coupée"));
        Assert.Contains(bad.Warnings, w => w.Contains("faim basse"));
        // Sac pas lu : pas de calcul de réserve, pas d'avertissement inventé.
        Assert.Empty(Preflight.Check(new PreflightInput(true, 80, 100, null, false, true, true)).Warnings);
        Assert.Equal(TimeSpan.FromMinutes(150), Preflight.Reserve(new PreflightInput(true, 50, 100, 100, false, true, true)));
    }

    [Fact]
    public void StopTimeIsTheNextOccurrenceAcrossMidnight()
    {
        var evening = new DateTimeOffset(2026, 12, 19, 22, 30, 0, TimeSpan.FromHours(1));
        Assert.Equal(new DateTimeOffset(2026, 12, 20, 7, 0, 0, TimeSpan.FromHours(1)), StopTime.Next("07:00", evening));
        Assert.Equal(new DateTimeOffset(2026, 12, 19, 23, 15, 0, TimeSpan.FromHours(1)), StopTime.Next("23h15", evening));
        Assert.Null(StopTime.Next("", evening));
        Assert.Null(StopTime.Next("demain", evening));
    }

    [Fact]
    public async Task TargetTreesEndsBetweenTwoTrees()
    {
        var h = World(5, Tree(1, 103, 100), Tree(2, 100, 103), Tree(3, 98, 100));
        HitAndFell(h);
        var stop = await h.RunAsync(new HarvestWoodLoop(2, new HarvestOptions(TargetTrees: 2)));
        Assert.Equal(StopKind.Fin, stop.Kind);
        Assert.Contains("objectif atteint", stop.Reason);
        Assert.Equal(2, h.Runner.Status.Counters[HarvestWoodLoop.TreesCut]);
    }

    [Fact]
    public async Task StopAtNeverCutsATreeInHalf()
    {
        // Heure de fin dans 10 s : l'arbre en cours (20 s) est fini, puis la tâche s'arrête.
        var h = World(5, Tree(1, 103, 100), Tree(2, 100, 103));
        HitAndFell(h);
        var stop = await h.RunAsync(new HarvestWoodLoop(2, new HarvestOptions(StopAt: h.Clock.Now + TimeSpan.FromSeconds(10))));
        Assert.Contains("heure de fin atteinte", stop.Reason);
        Assert.Equal(1, h.Runner.Status.Counters[HarvestWoodLoop.TreesCut]);
    }

    [Fact]
    public async Task PlanBWaitsThenRetriesAfterThreeFailures()
    {
        var h = World(5, Tree(1, 103, 100), Tree(2, 100, 103), Tree(3, 98, 100));
        var calls = 0;
        h.Skills.Hit = (tree, _) =>
        {
            if (++calls <= 3)
            {
                return Task.FromResult(SkillResult.Failed("aucun contour vert", canRetry: true));
            }
            h.World.Update(s => s with { Action = new ActionInfo("Extract", 0, 1000, tree.EntityId, null), LastExtract = new ExtractInfo(tree.EntityId, 10) });
            h.Clock.At(TimeSpan.FromSeconds(20), () =>
            {
                h.World.Update(s => s with { Resources = s.Resources.Where(r => r.EntityId != tree.EntityId).ToList(), Action = null });
                h.World.UpdateCart(AddTrunk);
            });
            return Task.FromResult(SkillResult.Ok(tree.EntityId));
        };
        var start = h.Clock.Now;
        var stop = await h.RunAsync(new HarvestWoodLoop(2, new HarvestOptions(PlanB: true)));
        Assert.Equal(StopKind.Fin, stop.Kind);
        // Plan B n° 1 après les 3 échecs ; les 3 arbres tombent ; plan B n° 2 (zone vide, des coups depuis le n° 1) ;
        // pas de n° 3 : aucun coup depuis le n° 2 (jamais 30 min sans action).
        Assert.Equal(2, h.Runner.Status.Counters[HarvestWoodLoop.PlanBs]);
        Assert.Equal(3, h.Runner.Status.Counters[HarvestWoodLoop.TreesCut]);
        Assert.Contains("aucun coup depuis le plan B n° 2", stop.Reason);
        Assert.True(h.Clock.Now - start >= HarvestWoodLoop.PlanBWait);
    }

    // Relecture croisée PR 116-121 (25/12) : un arbre écarté pour la nuit (plantation apparue pendant la visée) n'est pas rendu par le
    // plan B, même si les objets posés ne sont plus relus ensuite (plantation « inconnue », permise loin de la base).
    [Fact]
    public async Task PlanBKeepsATreeSetAsideForTheNight()
    {
        var h = World(5, Tree(1, 101, 101), Tree(2, 103, 100), Tree(3, 100, 103), Tree(4, 98, 100));
        var hits = new List<ulong>();
        void Planting(ulong id, PlantingCheck p) =>
            h.World.Update(s => s with { Resources = s.Resources.Select(r => r.EntityId == id ? r with { Planting = p } : r).ToList() });
        h.Skills.Hit = (tree, _) =>
        {
            hits.Add(tree.EntityId);
            if (tree.EntityId == 1)
            {
                Planting(1, PlantingCheck.Near);
                return Task.FromResult(SkillResult.Failed("« Mature Spruce Tree » n'est plus permis ou plus là juste avant M", canRetry: true));
            }
            if (h.Runner.Status.Counters.GetValueOrDefault(HarvestWoodLoop.PlanBs) == 0)
            {
                return Task.FromResult(SkillResult.Failed("aucun contour vert", canRetry: true));
            }
            h.World.Update(s => s with { Action = new ActionInfo("Extract", 0, 1000, tree.EntityId, null), LastExtract = new ExtractInfo(tree.EntityId, 10) });
            h.Clock.At(TimeSpan.FromSeconds(20), () =>
            {
                h.World.Update(s => s with { Resources = s.Resources.Where(r => r.EntityId != tree.EntityId).ToList(), Action = null });
                h.World.UpdateCart(AddTrunk);
            });
            return Task.FromResult(SkillResult.Ok(tree.EntityId));
        };
        h.Skills.Reposition = (tree, _, _) =>
        {
            // Pendant le plan B, les objets posés ne sont plus relus : la plantation redevient « inconnue ».
            if (h.Runner.Status.Counters.GetValueOrDefault(HarvestWoodLoop.PlanBs) > 0)
            {
                Planting(1, PlantingCheck.Unknown);
            }
            return Task.FromResult(SkillResult.Ok());
        };
        h.Clock.At(HarvestWoodLoop.PlanBWait, () => Planting(1, PlantingCheck.Unknown));
        var stop = await h.RunAsync(new HarvestWoodLoop(2, new HarvestOptions(PlanB: true)));
        Assert.Equal(StopKind.Fin, stop.Kind);
        Assert.True(h.Runner.Status.Counters[HarvestWoodLoop.PlanBs] >= 1);
        Assert.Equal(3, h.Runner.Status.Counters[HarvestWoodLoop.TreesCut]);
        Assert.Equal(1, hits.Count(id => id == 1));
    }

    [Fact]
    public async Task PlanBWithoutAnyHitIsNotRepeated()
    {
        var h = World(5, Tree(1, 103, 100));
        h.Skills.Hit = (_, _) => Task.FromResult(SkillResult.Failed("aucun contour vert", canRetry: true));
        var stop = await h.RunAsync(new HarvestWoodLoop(2, new HarvestOptions(PlanB: true)));
        Assert.Equal(StopKind.Fin, stop.Kind);
        Assert.Contains("plus d'arbre", stop.Reason);
        Assert.Contains("aucun coup depuis le plan B n° 1", stop.Reason);
        Assert.Equal(1, h.Runner.Status.Counters[HarvestWoodLoop.PlanBs]);
    }

    [Fact]
    public async Task NoPlanBAfterTooLongWithoutAnyHit()
    {
        // 3 coupes bloquées (3 min chacune) avant le plan B : l'attente ferait plus de 20 min sans coup.
        var h = World(5, new NearbyResource(1, 27, "Mature Spruce Tree", 2, "Tree", At(103, 100), 0) { Health = 100, MaxHealth = 100 });
        h.Skills.Hit = (_, _) => Task.FromResult(SkillResult.Failed("aucun contour vert", canRetry: true));
        h.Clock.Advance(TimeSpan.Zero);
        var task = new HarvestWoodLoop(2, new HarvestOptions(PlanB: true));
        // Le premier essai rate tout de suite ; on simule 15 min passées depuis le départ avant la fin « plus d'arbre ».
        h.Skills.Reposition = (_, _, _) =>
        {
            h.Clock.Advance(TimeSpan.FromMinutes(15));
            return Task.FromResult(SkillResult.Failed("pas de place", canRetry: true));
        };
        var stop = await h.RunAsync(task);
        Assert.Contains("pas de plan B : dernier coup il y a", stop.Reason);
        Assert.False(h.Runner.Status.Counters.ContainsKey(HarvestWoodLoop.PlanBs));
    }

    [Fact]
    public async Task NoPlanBWhenTheStopTimeFallsDuringTheWait()
    {
        var h = World(5, Tree(1, 103, 100));
        h.Skills.Hit = (_, _) => Task.FromResult(SkillResult.Failed("aucun contour vert", canRetry: true));
        var stop = await h.RunAsync(new HarvestWoodLoop(2, new HarvestOptions(PlanB: true, StopAt: h.Clock.Now + TimeSpan.FromMinutes(5))));
        Assert.Contains("plus d'arbre", stop.Reason);
        Assert.False(h.Runner.Status.Counters.ContainsKey(HarvestWoodLoop.PlanBs));
    }

    [Fact]
    public void SessionClockCarriesTimeAlreadyDoneAcrossAGuardianRelaunch()
    {
        var clock = new TestClock();
        var safety = new BitcraftBot.Core.Safety.SafetyMonitor(new BitcraftBot.Core.Safety.SafetyOptions(), clock);
        safety.Start(TimeSpan.FromMinutes(90));
        Assert.Equal(TimeSpan.FromMinutes(90), safety.Elapsed);
        safety.Start();
        Assert.Equal(TimeSpan.Zero, safety.Elapsed);
    }

    private sealed class TestClock : BitcraftBot.Core.Time.IClock
    {
        public DateTime Now { get; } = new(2026, 12, 20, 2, 0, 0);
    }

    [Fact]
    public async Task NoPlanBWithoutTheSwitchOrOnSafetyStop()
    {
        var h = World(5, Tree(1, 103, 100));
        var stop = await h.RunAsync(new HarvestWoodLoop(2));
        Assert.Contains("plus d'arbre", stop.Reason);
        var h2 = World(5, Tree(1, 103, 100));
        h2.Skills.Hit = (_, _) => Task.FromResult(SkillResult.Halted("F8 : arrêt des gestes"));
        var safety = await h2.RunAsync(new HarvestWoodLoop(2, new HarvestOptions(PlanB: true)));
        Assert.Equal(StopKind.ArretSecurite, safety.Kind);
        Assert.False(h2.Runner.Status.Counters.ContainsKey(HarvestWoodLoop.PlanBs));
    }
}
