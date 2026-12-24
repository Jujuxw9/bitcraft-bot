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

        public Func<ServerPosition, SkillResult>? Refuse { get; set; }

        // Trajet joué par l'essai (null : arrivée tout de suite).
        public Func<ServerPosition, CancellationToken, Task<SkillResult>?>? Walk { get; set; }

        public Task<SkillResult> EnsureVehiclesOutAsync(CancellationToken token) => Task.FromResult(SkillResult.Ok());

        public Task<SkillResult> TravelToAsync(TravelTarget target, CancellationToken token)
        {
            if (target.Position is not { } p)
            {
                return Task.FromResult(SkillResult.Halted("fin de l'essai"));
            }
            if (Refuse is not null)
            {
                return Task.FromResult(Refuse(p));
            }
            // Comme LongTrip : but dans un coin à éviter = pas de chemin.
            if (target.Avoid?.Any(a => a.At.ScreenDistanceTo(p) <= a.Radius) == true)
            {
                return Task.FromResult(SkillResult.Failed($"{LongTrip.NoPath} {target.Name}", canRetry: true));
            }
            if (Walk?.Invoke(p, token) is { } walked)
            {
                return walked;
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
        // L'attente est une étape : le panneau la montre.
        Assert.Contains(h.Log.Lines, l => l.Message.Contains($"« {WoodCycleLoop.ReliefStep} (3 min au plus) »"));
    }

    private static readonly DateTimeOffset T0 = new FakeClock().Now;

    private static readonly ZoneSettings AroundHere = new() { Home = At(100, 100) };

    private static async Task<(EngineHarness H, Skills S, StopInfo Stop, WoodCycleLoop Loop)> ScoutRunAsync(NearbyResource[] trees,
        Action<EngineHarness, Skills>? setup = null, Action<WoodCycleLoop, EngineHarness>? before = null)
    {
        DangerRecovery.ResetMemory();
        var h = new EngineHarness();
        // Bosse de 7 sous l'arbre 1 : refusé pour la pente.
        h.World.Terrain = (e, n) => ((short)(e == 102 && n == 100 ? 17 : 10), (short)0);
        h.World.Snapshot = new PlayerSnapshot { Position = At(100, 100), Destination = At(100, 100), Health = 100, Satiation = 50, Resources = trees };
        h.World.Cart = new(77, At(101, 100), false, 0, 1, 1) { Slots = [new CargoSlot(null, 0, 250)] };
        var s = new Skills(h);
        setup?.Invoke(h, s);
        var loop = new WoodCycleLoop(2, zoneSettings: AroundHere);
        before?.Invoke(loop, h);
        var runner = new TaskRunner(h.World, s, h.Gate, h.Log);
        Assert.Null(runner.Start(loop));
        await runner.Completion.WaitAsync(TimeSpan.FromSeconds(30));
        return (h, s, runner.Status.LastStop!, loop);
    }

    // Seul arbre connu en pente : le bot va voir plus loin et coupe l'arbre plat lu là-bas, au lieu d'attendre.
    [Fact]
    public async Task NoFlatTreeKnownSendsTheBotToLookFurther()
    {
        var (h, s, _, _) = await ScoutRunAsync([Tree(1, 102, 100)], (h, s) => s.OnArrival = () =>
        {
            var p = h.World.Snapshot!.Position!.Value;
            h.World.Update(x => x with { Resources = [Tree(2, p.ScreenEast + 2, p.ScreenNorth)] });
        });
        Assert.Equal([2UL], s.Cut);
        Assert.True(s.Trips[0].ScreenDistanceTo(At(100, 100)) is > 30 and <= 45);
        Assert.Contains(h.Log.Lines, l => l.Message.Contains("aller voir plus loin"));
        Assert.DoesNotContain(h.Log.Lines, l => l.Message.Contains("nouvelle recherche vers"));
    }

    // Rien nulle part : chaque endroit vu une fois toutes les 3 h au plus, jamais à plus de 150 cases de la base ni dans un coin dangereux, puis attente et fin.
    [Fact]
    public async Task ExplorationIsBoundedAndStaysNearTheBase()
    {
        var spot = At(180, 100);
        var times = new List<(ServerPosition At, DateTimeOffset On)>();
        var (_, s, stop, loop) = await ScoutRunAsync([Tree(1, 102, 100)], (h, s) => s.OnArrival = () => times.Add((s.Trips[^1], h.Clock.Now)), before: (l, h) => l.Zones.NoteDanger(spot, h.Clock.Now.UtcDateTime, death: true));
        Assert.Empty(s.Cut);
        Assert.InRange(s.Trips.Distinct().Count(), 30, 60);
        Assert.All(s.Trips, t => Assert.True(t.ScreenDistanceTo(At(100, 100)) <= 150));
        // Coin dangereux évité tant qu'il est actif (6 h).
        Assert.All(times.Where(t => t.On < T0.AddHours(6)), t => Assert.True(t.At.ScreenDistanceTo(spot) > 15));
        Assert.All(times.GroupBy(t => t.At), g => Assert.All(g.Zip(g.Skip(1)), x => Assert.True(x.Second.On - x.First.On >= TimeSpan.FromHours(3))));
        Assert.Equal(StopKind.Fin, stop.Kind);
        // Gardé dans l'état sauvé : une relance ne refait pas le tour.
        var again = new ZoneCircuit(AroundHere);
        Assert.True(again.Load(loop.Zones.Save()));
        Assert.Equal(loop.Zones.ScoutPoint(At(100, 100), T0.UtcDateTime.AddHours(9)),
            again.ScoutPoint(At(100, 100), T0.UtcDateTime.AddHours(9)));
    }

    // Trajets d'exploration ratés : trois après avoir marché, vingt sans chemin ; puis attente comme avant, pas un échec de la nuit.
    [Theory]
    [InlineData(true, WoodCycleLoop.MaxScoutFailures)]
    [InlineData(false, WoodCycleLoop.MaxNoPathInARow)]
    public async Task FailedExplorationFallsBackToWaiting(bool walks, int expected)
    {
        var tried = new HashSet<ServerPosition>();
        var (h, _, stop, _) = await ScoutRunAsync([Tree(1, 102, 100)], (h, s) => s.Refuse = p =>
        {
            tried.Add(p);
            if (walks)
            {
                h.World.Update(x => x with { Position = new ServerPosition(x.Position!.Value.X + 9, x.Position.Value.Z) });
                h.World.Cart = h.World.Cart! with { Position = h.World.Snapshot!.Position!.Value };
            }
            return SkillResult.Failed($"{LongTrip.NoPath} {p.ScreenText} : fermé", canRetry: false);
        });
        Assert.Equal(expected, tried.Count);
        Assert.Equal(StopKind.Fin, stop.Kind);
        Assert.Contains(h.Log.Lines, l => l.Message.Contains("nouvelle recherche vers") || l.Message.Contains("première repousse vers"));
    }

    // Relecture du 22/12 : attaqué à chaque exploration, le bot n'explore plus après deux attaques (dix fuites en une heure finissaient la nuit).
    [Fact]
    public async Task AttacksStopTheExplorationNotTheNight()
    {
        var trips = new List<DateTimeOffset>();
        var (_, _, stop, _) = await ScoutRunAsync([Tree(1, 102, 100)], (h, s) => s.Walk = async (p, token) =>
        {
            if (h.Clock.Now >= T0.AddHours(8))
            {
                return SkillResult.Halted("fin de l'essai");
            }
            trips.Add(h.Clock.Now);
            var me = h.World.Snapshot!.Position!.Value;
            var mid = new ServerPosition((me.X + p.X) / 2, (me.Z + p.Z) / 2);
            h.World.Update(x => x with { Position = mid, Destination = mid, Health = x.Health - 5 });
            h.World.Cart = h.World.Cart! with { Position = mid };
            h.Clock.At(TimeSpan.FromSeconds(20), () => h.World.Update(x => x with { Health = 100 }));
            // Coupé par la garde du moteur, qui voit la vie baisser.
            for (var i = 0; i < 1000; i++)
            {
                h.Clock.Advance(TimeSpan.FromMilliseconds(100));
                await Task.Delay(1, token);
            }
            return SkillResult.Ok();
        });
        Assert.Equal("fin de l'essai", stop.Reason);
        Assert.Equal(WoodCycleLoop.MaxScoutAttacks, trips.Count(t => t < T0.AddHours(3)));
        Assert.InRange(trips.Count, 2, 3 * WoodCycleLoop.MaxScoutAttacks);
    }

    // Deuxième relecture : attaqué juste après chaque arrivée (3 s : pendant la lecture ; 20 s : après), même règle, puis retour vers
    // la base, où l'arbre repoussé de l'autre côté est coupé au premier réveil (2 h : zones notées vides).
    [Theory]
    [InlineData(3)]
    [InlineData(20)]
    public async Task AttacksAfterTheArrivalCountToo(int seconds)
    {
        var far = Tree(9, -20, 100);
        var home = At(100, 100);
        var (h, s, stop, _) = await ScoutRunAsync([Tree(1, 102, 100)], (h, s) =>
        {
            h.World.Regrowing = [(far, T0.UtcDateTime.AddHours(1))];
            s.OnArrival = () =>
            {
                var at = s.Trips[^1];
                if (h.Clock.Now >= T0.AddHours(1) && at.ScreenDistanceTo(far.Position) < 30)
                {
                    h.World.Update(x => x with { Resources = [far] });
                }
                else if (at != home)
                {
                    h.Clock.At(TimeSpan.FromSeconds(seconds), () => h.World.Update(x => x with { Health = x.Health - 5 }));
                    h.Clock.At(TimeSpan.FromSeconds(seconds + 20), () => h.World.Update(x => x with { Health = 100 }));
                }
            };
        });
        Assert.DoesNotContain("fuites", stop.Reason);
        Assert.Contains(home, s.Trips);
        Assert.Equal([9UL], s.Cut);
        Assert.InRange(s.Trips.Count(t => t != home), 2, 6);
        Assert.True(h.Clock.Now <= T0.AddHours(2).AddMinutes(5), $"{h.Clock.Now:HH:mm}");
    }

    // Relecture du 22/12 : retour vers la base raté une fois (ou bot déjà trop loin, tout vu) : le bot n'attend pas au bout de la carte,
    // et l'arbre qui repousse de l'autre côté de la base est coupé dès sa repousse.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task TheBotWaitsNearTheBaseEvenAfterAFailedReturn(bool returnFailsOnce)
    {
        var far = Tree(9, -20, 100);
        var home = At(100, 100);
        var (h, s, _, _) = await ScoutRunAsync([Tree(1, 102, 100)], (h, s) =>
        {
            h.World.Regrowing = [(far, T0.UtcDateTime.AddHours(2.5))];
            var failed = false;
            s.Walk = (p, _) =>
            {
                if (returnFailsOnce && !failed && p == home)
                {
                    failed = true;
                    return Task.FromResult(SkillResult.Failed("marche figée", canRetry: false));
                }
                return null;
            };
            s.OnArrival = () =>
            {
                if (h.Clock.Now >= T0.AddHours(2.5) && s.Trips[^1].ScreenDistanceTo(far.Position) < 30)
                {
                    h.World.Update(x => x with { Resources = [far] });
                }
            };
        }, before: (l, h) =>
        {
            if (returnFailsOnce)
            {
                return;
            }
            for (var i = -4; i <= 4; i++)
            {
                for (var j = -4; j <= 4; j++)
                {
                    l.Zones.NoteSeen(At(100 + 40 * i, 100 + 40 * j), h.Clock.Now.UtcDateTime);
                }
            }
            h.World.Snapshot = h.World.Snapshot! with { Position = At(260, 100), Destination = At(260, 100) };
            h.World.Cart = h.World.Cart! with { Position = At(261, 100) };
        });
        Assert.Contains(home, s.Trips);
        Assert.Equal([9UL], s.Cut);
        Assert.True(h.Clock.Now <= T0.AddHours(2.5).AddMinutes(5), $"{h.Clock.Now:HH:mm}");
    }

    // Graine réaliste 3033 : un loup près du stash met la base dans un coin dangereux. Le bot y revient quand même (il y dépose aussi),
    // au lieu d'attendre au bout de la carte ; les endroits à explorer, eux, restent hors du coin.
    [Fact]
    public async Task TheBotReturnsToABaseInsideADangerSpot()
    {
        var far = Tree(9, -20, 100);
        var home = At(100, 100);
        var wolf = At(108, 104);
        var (h, s, _, _) = await ScoutRunAsync([Tree(1, 102, 100)], (h, s) =>
        {
            h.World.Regrowing = [(far, T0.UtcDateTime.AddHours(2.5))];
            s.OnArrival = () =>
            {
                if (h.Clock.Now >= T0.AddHours(2.5) && s.Trips[^1].ScreenDistanceTo(far.Position) < 30)
                {
                    h.World.Update(x => x with { Resources = [far] });
                }
            };
        }, before: (l, h) => l.Zones.NoteDanger(wolf, h.Clock.Now.UtcDateTime));
        Assert.Contains(home, s.Trips);
        Assert.All(s.Trips.Where(t => t != home), t => Assert.True(t.ScreenDistanceTo(wolf) > 15));
        Assert.Equal([9UL], s.Cut);
        Assert.True(h.Clock.Now <= T0.AddHours(2.5).AddMinutes(5), $"{h.Clock.Now:HH:mm}");
    }

    // Un endroit dans l'eau profonde ou en pente connue n'est pas visé ; un endroit déjà vu non plus, pendant 3 h.
    [Fact]
    public void ScoutPointAvoidsWaterAndSeenPlaces()
    {
        var now = new DateTime(2026, 12, 22, 12, 0, 0, DateTimeKind.Utc);
        var c = new ZoneCircuit(AroundHere) { Terrain = (e, _) => e > 110 ? ((short)0, (short)9) : ((short)10, (short)0) };
        c.NoteSeen(At(100, 100), now);
        for (var i = 0; i < 40 && c.ScoutPoint(At(100, 100), now) is { } p; i++)
        {
            Assert.True(p.ScreenEast <= 110, p.ScreenText);
            Assert.True(p.ScreenDistanceTo(At(100, 100)) > 30);
            c.NoteSeen(p, now);
        }
        Assert.Null(c.ScoutPoint(At(100, 100), now));
        Assert.NotNull(c.ScoutPoint(At(100, 100), now.AddHours(3)));
        Assert.Null(new ZoneCircuit().ScoutPoint(At(100, 100), now));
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

    // Voisin sauvage du palier touché par erreur dans une pente : pas un « arbre interdit » (la nuit ne finit pas), mais depuis la
    // v0.5.27 il est laissé (grande série v0.5.26, coupe extrême 75016 : écart 18 pour une limite de 5) ; le bot revient à son arbre.
    [Fact]
    public async Task ASteepNeighbourHitByMistakeIsLeftNotForbidden()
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
        Assert.All(h.Skills.Hits, id => Assert.Equal(1UL, id));
        // Relecture : l'arbre choisi est refrappé une fois avant tout échec compté.
        Assert.True(h.Skills.Hits.Count >= 2, $"{h.Skills.Hits.Count} coup(s)");
        Assert.Contains(h.Log.Lines, l => l.Message.Contains("sans compter d'échec"));
        Assert.DoesNotContain(h.Log.Lines, l => l.Message.Contains("arbre pas permis"));
        Assert.DoesNotContain(h.Log.Lines, l => l.Message.Contains("Voisin pris"));
        Assert.Contains(h.Log.Lines, l => l.Message.Contains("pente trop forte : laissé"));
    }

    // 24/12 : pierre et cueillette suivent aussi la règle (simulateur, nuit dure : le premier coup sur une roche en pente faisait
    // grimper une marche de 15). Choix réversible, à confirmer par Julien (Q-047).
    [Fact]
    public void EveryHarvestFollowsTheRule()
    {
        var hill = Hills((100, 100, 9));
        Assert.False(new ZoneCircuit { Terrain = hill }.IsFlat(At(100, 100)));
        Assert.False(new ZoneCircuit { Terrain = hill, Kind = HarvestKind.Pierre }.IsFlat(At(100, 100)));
        Assert.False(new ZoneCircuit { Terrain = hill, Kind = HarvestKind.Cueillette }.IsFlat(At(100, 100)));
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
