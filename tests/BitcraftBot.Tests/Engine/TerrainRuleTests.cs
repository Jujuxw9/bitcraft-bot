using System.Collections.Concurrent;
using BitcraftBot.Core.Logging;
using BitcraftBot.Engine;
using BitcraftBot.Server.World;

namespace BitcraftBot.Tests.EngineTests;

// 22/12 : règle « terrain plutôt plat » de Julien, branchée dans le vrai bot ; pentes mesurées écrites au journal.
[Collection(DangerMemory.Name)]
public class TerrainRuleTests
{
    private const int Trunk = 250000;

    private static ServerPosition At(double e, double n) => new(e * 3, n * 3);

    private static NearbyResource Tree(ulong id, double e, double n) =>
        new(id, 27, "Mature Spruce Tree", 2, "Tree", At(e, n), 0) { Health = 100, MaxHealth = 100 };

    // Sol à 10 ; bosse de « rise » sur la case de chaque point donné ; eau profonde à l'est de E 140.
    private static Func<int, int, (short, short)?> Hills(params (int E, int N, short Rise)[] hills) => (e, n) =>
        e >= 140 ? ((short)0, (short)9) : ((short)(10 + hills.Where(h => h.E == e && h.N == n).Sum(h => h.Rise)), (short)0);

    private sealed class Skills(EngineHarness h) : ISkills, IDangerSkills
    {
        public ConcurrentQueue<ulong> Cut { get; } = new();

        public List<ServerPosition> Trips { get; } = [];

        public Action? OnArrival { get; set; }

        public Task<SkillResult> EnsureVehiclesOutAsync(CancellationToken token) => Task.FromResult(SkillResult.Ok());

        public Task<SkillResult> TravelToAsync(TravelTarget target, CancellationToken token)
        {
            if (target.Position is not { } p)
            {
                return Task.FromResult(SkillResult.Halted("fin de l'essai"));
            }
            Trips.Add(p);
            h.World.Update(s => s with { Position = p, Destination = p });
            h.World.Cart = h.World.Cart! with { Position = p };
            OnArrival?.Invoke();
            return Task.FromResult(SkillResult.Ok());
        }

        public Task<SkillResult> FirstHitAsync(NearbyResource r, CancellationToken token)
        {
            Cut.Enqueue(r.EntityId);
            return Task.FromResult(SkillResult.Halted("fin de l'essai"));
        }

        public Task<SkillResult> FleeTowardAsync(ServerPosition point, bool sprint, CancellationToken token) => Task.FromResult(SkillResult.Ok());

        public Task<SkillResult> GetUpAsync(CancellationToken token) => Task.FromResult(SkillResult.Ok());

        public Task<SkillResult> SignOutViaMenuAsync(CancellationToken token) => Task.FromResult(SkillResult.Failed("non", false));

        public Task<SkillResult> WalkNearAsync(NearbyResource r, CancellationToken token) => h.Skills.WalkNearAsync(r, token);

        public Task<SkillResult> EatAsync(CancellationToken token) => h.Skills.EatAsync(token);

        public Task WaitAsync(TimeSpan d, CancellationToken token) => h.Skills.WaitAsync(d, token);
    }

    private static async Task<(EngineHarness H, Skills S, StopInfo Stop)> RunAsync(Func<int, int, (short, short)?>? terrain, NearbyResource[] trees,
        Action<EngineHarness, Skills>? setup = null)
    {
        DangerRecovery.ResetMemory();
        var h = new EngineHarness();
        h.World.Terrain = terrain;
        h.World.Snapshot = new PlayerSnapshot { Position = At(100, 100), Destination = At(100, 100), Health = 100, Satiation = 50, Resources = trees };
        h.World.Cart = new(77, At(101, 100), false, 0, 1, 1) { Slots = [new CargoSlot(null, 0, 250)] };
        var s = new Skills(h);
        setup?.Invoke(h, s);
        var runner = new TaskRunner(h.World, s, h.Gate, h.Log);
        Assert.Null(runner.Start(new WoodCycleLoop(2, zoneSettings: new ZoneSettings())));
        await runner.Completion.WaitAsync(TimeSpan.FromSeconds(10));
        return (h, s, runner.Status.LastStop!);
    }

    [Fact]
    public async Task TheSteepTreeIsSkippedAndTheFlatOneIsCut()
    {
        var (h, s, _) = await RunAsync(Hills((102, 100, 7)), [Tree(1, 102, 100), Tree(2, 100, 104)]);
        Assert.Equal([2UL], s.Cut);
        Assert.Contains(h.Log.Lines, l => l.Level == LogLevel.Info && l.Message.Contains("2 arbre(s) à portée : 1 permis, 1 écarté(s) pour la pente"));
        Assert.Contains(h.Log.Lines, l => l.Message.Contains("1 arbre(s) gardé(s), 1 arbre(s) pour la pente, écart 7 (limite 5)"));
    }

    // Tout écarté : dit tout de suite, aucun arbre coupé, attente, puis fin avec la vraie raison.
    [Fact]
    public async Task EveryTreeRefusedIsSaidAtOnceAndInTheEnd()
    {
        var (h, s, stop) = await RunAsync(Hills((102, 100, 7), (120, 100, 12)), [Tree(1, 102, 100), Tree(2, 120, 100)]);
        Assert.Empty(s.Cut);
        Assert.Empty(s.Trips);
        Assert.Contains(h.Log.Lines, l => l.Level == LogLevel.Alerte && l.Message.Contains("2 arbre(s) à portée : 0 permis"));
        Assert.Equal(StopKind.Fin, stop.Kind);
        Assert.Contains("tous écartés par la règle du terrain plat (plus petit écart 7, limite 5)", stop.Reason);
        // Une ligne par changement, pas une par minute d'attente.
        Assert.Single(h.Log.Lines, l => l.Message.Contains("arbre(s) à portée"));
    }

    [Fact]
    public async Task UnknownReliefCutsAsBeforeAndSaysSo()
    {
        foreach (var terrain in new Func<int, int, (short, short)?>?[] { null, (_, _) => null })
        {
            var (h, s, _) = await RunAsync(terrain, [Tree(1, 102, 100)]);
            Assert.Equal([1UL], s.Cut);
            Assert.Contains(h.Log.Lines, l => l.Message.Contains("1 permis (dont 1 au relief pas lu)"));
        }
    }

    // Simulateur 22/12 : relief pas encore lu au lancement (cases inconnues) : le bot attend le relief avant de choisir, et ne
    // coupe pas l'arbre en pente qu'il aurait pris, sans relief, parce que plus proche.
    [Fact]
    public async Task ReliefReadLateAtStartIsAwaitedBeforeTheFirstTree()
    {
        var (h, s, _) = await RunAsync((_, _) => null, [Tree(1, 102, 100), Tree(2, 100, 104)],
            (h, _) => h.Clock.At(TimeSpan.FromSeconds(40), () => h.World.Terrain = Hills((102, 100, 7))));
        Assert.Equal([2UL], s.Cut);
        Assert.Contains(h.Log.Lines, l => l.Message.Contains("relief pas encore lu autour du personnage : attente"));
        Assert.DoesNotContain(h.Log.Lines, l => l.Message.Contains("relief toujours pas lu"));
    }

    // Relief lu seulement en arrivant : la zone est laissée, sans y retourner sans fin.
    [Fact]
    public async Task ReliefReadOnArrivalSendsTheBotOnOnce()
    {
        var (_, s, _) = await RunAsync((_, _) => null, [Tree(1, 130, 100), Tree(2, 100, 160)],
            (h, k) => k.OnArrival = () => h.World.Terrain = Hills((130, 100, 9)));
        Assert.Equal([At(130, 100), At(100, 160)], s.Trips);
        Assert.Equal([2UL], s.Cut);
    }

    // Voisin sauvage du palier touché par erreur dans une pente : coupe permise, la règle ne joue qu'au choix.
    [Fact]
    public async Task ASteepNeighbourHitByMistakeIsNotAForbiddenCut()
    {
        var (h, s, _) = await RunAsync(null, [Tree(1, 102, 100)]);
        h.World.Update(x => x with { Resources = [Tree(1, 102, 100), Tree(2, 103, 101)] });
        var harvest = new HarvestWoodLoop(2, new HarvestOptions(TreeWanted: r => r.EntityId == 1));
        h.Skills.Hit = (_, _) =>
        {
            h.World.Update(x => x with { Action = new ActionInfo("Extract", 0, 1000, 2, null), LastExtract = new ExtractInfo(2, 10) });
            h.Clock.At(TimeSpan.FromSeconds(20), () => h.World.Update(x => x with { Resources = [], Action = null }));
            return Task.FromResult(SkillResult.Ok(2));
        };
        await h.RunAsync(harvest);
        Assert.Equal([1UL], h.Skills.Hits);
        Assert.DoesNotContain(h.Log.Lines, l => l.Message.Contains("arbre pas permis"));
        Assert.False(harvest.Missed);
    }

    // Pierre et cueillette : pas de règle du terrain (Julien a parlé d'arbres).
    [Fact]
    public void OnlyWoodFollowsTheRule()
    {
        var hill = Hills((100, 100, 9));
        Assert.False(new ZoneCircuit { Terrain = hill }.IsFlat(At(100, 100)));
        Assert.True(new ZoneCircuit { Terrain = hill, Kind = HarvestKind.Pierre }.IsFlat(At(100, 100)));
        Assert.True(new ZoneCircuit { Terrain = hill, Kind = HarvestKind.Cueillette }.IsFlat(At(100, 100)));
    }

    [Fact]
    public void DeepWaterAndLongListsAreReported()
    {
        var zones = new ZoneCircuit { Terrain = Hills() };
        Assert.Equal(new GroundMeasure(0, false), zones.Measure(At(100, 100)));
        Assert.True(zones.Measure(At(139, 100)).DeepWater);
        Assert.False(zones.IsFlat(At(139, 100)));
        var r = TerrainReport.Of(zones, [Tree(1, 139, 100), Tree(1, 139, 100), Tree(2, 100, 100)], At(100, 100));
        Assert.Equal((2, 1, 0, 1), (r.Total, r.Flat, r.TooSteep, r.NearDeepWater));
        Assert.Contains("écartée en entier, 1 près d'une eau profonde", Assert.Single(r.Zones).Text);
        Assert.False(TerrainReport.Of(zones, [], At(100, 100)).AllRefused);
    }
}
