using System.Collections.Concurrent;
using BitcraftBot.Engine;
using BitcraftBot.Server.World;

namespace BitcraftBot.Tests.EngineTests;

// 22/12 : troncs laissés au sol par une fuite en pleine coupe, ramassés une fois le danger passé.
public class GroundPickUpTests
{
    private const int Trunk = 250000;
    private const ulong Me = 9;

    private static ServerPosition At(double e, double n) => new(e * 3, n * 3);

    private sealed class Skills(EngineHarness h) : ISkills, IDangerSkills, IPickUpSkills
    {
        public ConcurrentQueue<string> Calls { get; } = new();

        public Func<GroundBag, SkillResult> OnPickUp { get; set; } = _ => SkillResult.Ok();

        public Func<SkillResult> OnTravel { get; set; } = () => SkillResult.Ok();

        public Task<SkillResult> PickUpAsync(GroundBag pile, CancellationToken token)
        {
            Calls.Enqueue("ramasser");
            return Task.FromResult(OnPickUp(pile));
        }

        public Task<SkillResult> TravelToAsync(TravelTarget target, CancellationToken token)
        {
            if (target.Name != "troncs laissés au sol")
            {
                return Task.FromResult(SkillResult.Ok());
            }
            Calls.Enqueue("revenir");
            var r = OnTravel();
            if (r.IsOk)
            {
                Place(h, target.Position!.Value);
            }
            return Task.FromResult(r);
        }

        // La fuite éloigne de 10 cases et le danger passe.
        public Task<SkillResult> FleeTowardAsync(ServerPosition point, bool sprint, CancellationToken token)
        {
            h.World.Update(s => s with { Action = null, NearbyEnemies = [] });
            Place(h, At(110, 100));
            return Task.FromResult(SkillResult.Ok());
        }

        // Après la fuite, le cycle revient ici : l'essai finit là.
        public Task<SkillResult> EnsureVehiclesOutAsync(CancellationToken token)
        {
            Calls.Enqueue("suite");
            return Task.FromResult(h.World.Snapshot!.Position!.Value.ScreenDistanceTo(At(100, 100)) < 0.1 && Calls.Count == 1
                ? SkillResult.Ok() : SkillResult.Halted("fin de l'essai"));
        }

        public Task<SkillResult> GetUpAsync(CancellationToken token) => Task.FromResult(SkillResult.Ok());

        public Task<SkillResult> SignOutViaMenuAsync(CancellationToken token) => Task.FromResult(SkillResult.Failed("non", false));

        public Task<SkillResult> FirstHitAsync(NearbyResource r, CancellationToken token) => h.Skills.FirstHitAsync(r, token);

        public Task<SkillResult> WalkNearAsync(NearbyResource r, CancellationToken token) => h.Skills.WalkNearAsync(r, token);

        public Task<SkillResult> EatAsync(CancellationToken token) => h.Skills.EatAsync(token);

        public Task WaitAsync(TimeSpan d, CancellationToken token) => h.Skills.WaitAsync(d, token);
    }

    private static void Place(EngineHarness h, ServerPosition p) => h.World.Update(s => s with
    {
        Position = p,
        Destination = p,
        GroundBags = s.GroundBags.Select(b => b with { ScreenDistance = b.Position.ScreenDistanceTo(p) }).ToList(),
    });

    private static CartInfo Cart(int quantity, double east = 101) => new(77, At(east, 100), false, 1, 1, 0)
    {
        Slots = [new CargoSlot(quantity > 0 ? Trunk : null, quantity, 250)],
    };

    private static GroundBag Pile(EngineHarness h, ulong owner = Me, double seconds = 300) => new(501, At(100, 101), 1, "", owner,
        owner == Me ? BagOwner.AMoi : owner == 0 ? BagOwner.Libre : BagOwner.AutreJoueur, h.World.Now.AddSeconds(seconds), null,
        [new ItemStackInfo(Trunk, 24, true)]);

    // Un arbre, un coup reçu pendant la coupe, un tas de 24 troncs qui tombe à ce moment-là.
    private static (EngineHarness H, Skills S) Scene(Func<EngineHarness, GroundBag>? pile = null, short water = 0)
    {
        DangerRecovery.ResetMemory();
        var h = new EngineHarness();
        h.World.Terrain = (_, _) => ((short)10, water);
        h.World.Snapshot = new PlayerSnapshot
        {
            EntityId = Me, Position = At(100, 100), Destination = At(100, 100), Health = 100, MaxHealth = 100, Satiation = 50, NearbyEnemies = [],
            Resources = [new(1, 27, "Mature Spruce Tree", 2, "Tree", At(103, 100), 0) { Health = 100, MaxHealth = 100 }],
        };
        h.World.Cart = Cart(10);
        h.Skills.Hit = (_, _) =>
        {
            var bag = (pile ?? (x => Pile(x)))(h);
            h.World.Update(s => s with { Health = 80, NearbyEnemies = [new EnemyInfo(3, "Loup", At(98, 100)) { ChasingMe = true }], GroundBags = [.. s.GroundBags.Where(b => b.EntityId != bag.EntityId), bag] });
            return Task.FromResult(SkillResult.Failed("attaqué", canRetry: true));
        };
        var skills = new Skills(h);
        skills.OnPickUp = p =>
        {
            h.World.Cart = Cart(10 + 24);
            h.World.Update(s => s with { GroundBags = [] });
            return SkillResult.Ok();
        };
        return (h, skills);
    }

    private static async Task<(string Calls, int Picked, StopInfo Stop)> RunAsync(EngineHarness h, Skills skills, bool enabled = true, int flights = 1, WoodCycleLoop? task = null)
    {
        var runner = new TaskRunner(h.World, skills, h.Gate, h.Log);
        Assert.Null(runner.Start(task ?? new WoodCycleLoop(2, new HarvestOptions(PickUpAfterFlight: enabled), new ZoneSettings())));
        await runner.Completion.WaitAsync(TimeSpan.FromSeconds(10));
        Assert.True(runner.Status.Counters.GetValueOrDefault(DangerRecovery.Flights) == flights, string.Join("\n", h.Log.Lines));
        return (string.Join(",", skills.Calls), runner.Status.Counters.GetValueOrDefault(GroundPickUp.PickedUp), runner.Status.LastStop!);
    }

    [Fact]
    public async Task TrunksLeftByAFlightArePickedUpOnceTheDangerIsOver()
    {
        var (h, s) = Scene();
        var r = await RunAsync(h, s);
        Assert.Equal("suite,revenir,ramasser,suite", r.Calls);
        Assert.Equal(24, r.Picked);
    }

    [Fact]
    public async Task OffByDefault()
    {
        Assert.False(new HarvestOptions().PickUpAfterFlight);
        var (h, s) = Scene();
        Assert.Equal("suite,suite", (await RunAsync(h, s, enabled: false)).Calls);
    }

    [Fact]
    public async Task AFailureNeverEndsTheNight()
    {
        var (h, s) = Scene();
        s.OnTravel = () => SkillResult.Failed("passage bloqué", canRetry: false);
        var r = await RunAsync(h, s);
        Assert.Equal("suite,revenir,suite", r.Calls);
        Assert.Contains("fin de l'essai", r.Stop.Reason);

        (h, s) = Scene();
        s.OnPickUp = _ => SkillResult.Failed("fenêtre pas ouverte", canRetry: true);
        Assert.Equal("suite,revenir,ramasser,suite", (await RunAsync(h, s)).Calls);

        // Tas disparu sans rien dans le chariot : pas compté.
        (h, s) = Scene();
        s.OnPickUp = _ => SkillResult.Ok();
        r = await RunAsync(h, s);
        Assert.Equal("suite,revenir,ramasser,suite", r.Calls);
        Assert.Equal(0, r.Picked);
    }

    [Fact]
    public async Task SomeoneElsesTrunksOrAPileFromBeforeAreNeverTouched()
    {
        var (h, s) = Scene(x => Pile(x, owner: 5));
        Assert.Equal("suite,suite", (await RunAsync(h, s)).Calls);
        (h, s) = Scene(x => Pile(x, owner: 0));
        Assert.Equal("suite,suite", (await RunAsync(h, s)).Calls);
        // Tas d'avant la tâche, lu en retard : sa minuterie finit trop tôt.
        (h, s) = Scene(x => Pile(x, seconds: 200));
        Assert.Equal("suite,suite", (await RunAsync(h, s)).Calls);
        // Tas déjà là au départ.
        (h, s) = Scene();
        h.World.Update(x => x with { GroundBags = [Pile(h)] });
        Assert.Equal("suite,suite", (await RunAsync(h, s)).Calls);
    }

    [Fact]
    public async Task NotInWaterNotWithoutRoomNotFarFromTheCartNotNearAnEnemy()
    {
        var (h, s) = Scene(water: 11);
        Assert.Equal("suite,suite", (await RunAsync(h, s)).Calls);

        // Relief pas lu : dit tel quel au journal, et le tas est laissé.
        (h, s) = Scene();
        h.World.Terrain = null;
        Assert.Equal("suite,suite", (await RunAsync(h, s)).Calls);
        Assert.Contains(h.Log.Lines, l => l.Message.Contains("relief pas lu"));

        foreach (var cart in new[] { Cart(230), Cart(10, east: 106) })
        {
            (h, s) = Scene();
            h.World.Cart = cart;
            Assert.Equal("suite,suite", (await RunAsync(h, s)).Calls);
        }

        // Coupe encore en cours, ou vie basse, à l'arrivée : rien n'est ramassé.
        foreach (var change in new Func<PlayerSnapshot, PlayerSnapshot>[]
        {
            x => x with { Action = new ActionInfo("Extract", 0, 1000, 1, null) },
            x => x with { Health = 40 },
        })
        {
            (h, s) = Scene();
            s.OnTravel = () =>
            {
                h.World.Update(change);
                return SkillResult.Ok();
            };
            Assert.Equal("suite,revenir,suite", (await RunAsync(h, s)).Calls);
        }

        // Ennemi revenu près du tas pendant le retour : rien n'est ramassé.
        (h, s) = Scene();
        s.OnTravel = () =>
        {
            h.World.Update(x => x with { NearbyEnemies = [new EnemyInfo(3, "Loup", At(100, 119))] });
            return SkillResult.Ok();
        };
        Assert.Equal("suite,revenir,suite", (await RunAsync(h, s)).Calls);
    }

    // Attaqué de nouveau pendant le retour : fuite, et pas de second essai pour ce tas.
    [Fact]
    public async Task ASecondAttackMeansTheTrunksAreLeft()
    {
        var (h, s) = Scene();
        s.OnTravel = () =>
        {
            h.World.Update(x => x with { NearbyEnemies = [new EnemyInfo(3, "Loup", At(99, 101)) { ChasingMe = true }] });
            return SkillResult.Ok();
        };
        Assert.Equal("suite,revenir,suite", (await RunAsync(h, s, flights: 2)).Calls);
    }

    // Pause F7 pendant la tâche : Julien a pu poser des troncs lui-même.
    [Fact]
    public async Task TrunksOnTheGroundAfterAPauseMayBeJuliens()
    {
        var (h, s) = Scene();
        var task = new WoodCycleLoop(2, new HarvestOptions(PickUpAfterFlight: true), new ZoneSettings());
        h.Skills.Hit += (_, _) =>
        {
            h.World.Update(x => x with { Health = 80, NearbyEnemies = [new EnemyInfo(3, "Loup", At(98, 100)) { ChasingMe = true }], GroundBags = [Pile(h)] });
            task.NotePause(null, null);
            return Task.FromResult(SkillResult.Failed("attaqué", canRetry: true));
        };
        Assert.Equal("suite,suite", (await RunAsync(h, s, task: task)).Calls);
    }

    [Fact]
    public async Task TooLateIsTooLate()
    {
        var (h, s) = Scene();
        s.OnTravel = () =>
        {
            h.World.Update(x => x with { GroundBags = x.GroundBags.Select(b => b with { PublicAt = h.World.Now.AddSeconds(10) }).ToList() });
            return SkillResult.Ok();
        };
        Assert.Equal("suite,revenir,suite", (await RunAsync(h, s)).Calls);
    }

    [Fact]
    public void EveryTrunkMustFit()
    {
        var pile = new GroundBag(1, At(0, 0), 0, "", Me, BagOwner.AMoi, null, null, [new ItemStackInfo(Trunk, 24, true), new ItemStackInfo(8, 5, true)]);
        CartInfo With(params CargoSlot[] slots) => new(1, At(0, 0), false, 0, 0, 0) { Slots = slots };
        Assert.True(GroundPickUp.Fits(With(new CargoSlot(Trunk, 226, 250), new CargoSlot(null, 0, 250)), pile));
        Assert.False(GroundPickUp.Fits(With(new CargoSlot(Trunk, 227, 250), new CargoSlot(null, 0, 250)), pile));
        Assert.False(GroundPickUp.Fits(With(new CargoSlot(Trunk, 0, 250)), pile));
    }
}
