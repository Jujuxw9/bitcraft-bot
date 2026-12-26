using System.Collections.Concurrent;
using BitcraftBot.Engine;
using BitcraftBot.Server.World;

namespace BitcraftBot.Tests.EngineTests;

// v0.5.11 (cycle complet) : sortir les véhicules, couper jusqu'au plein, aller à Riverwood, déposer, revenir, recommencer.
[Collection(DangerMemory.Name)]
public partial class WoodCycleLoopTests
{
    private const int Trunk = 250000;
    private const string Go = "aller Riverwood";
    private const string Back = "retour point de coupe";

    private static ServerPosition At(double east, double north) => new(east * 3, north * 3);

    private static readonly ServerPosition Start = At(100, 100);

    // Riverwood, assez près pour que la zone de coupe reste à portée du circuit de zones (150 cases).
    private static readonly ServerPosition DepotSpot = At(150, 150);

    private static NearbyResource Tree(ulong id, double east, double north) =>
        new(id, 27, "Mature Spruce Tree", 2, "Tree", At(east, north), 0) { Health = 100, MaxHealth = 100 };

    // Chariot à une case : vide, ou pleine (un tronc, capacité un).
    private static CartInfo Cart(bool full) => CartAt(At(101, 100), full);

    private static CartInfo CartAt(ServerPosition at, bool full) => new(77, at, false, full ? 1 : 0, 1, full ? 0 : 1)
    {
        Slots = [full ? new CargoSlot(Trunk, 1, 1) : new CargoSlot(null, 0, 1)],
    };

    // Les savoir-faire du harnais, plus les trois du cycle, avec le journal de l'ordre des appels.
    private sealed class CycleSkills(EngineHarness h) : ISkills, IDangerSkills
    {
        public Task<SkillResult> FleeTowardAsync(ServerPosition point, bool sprint, CancellationToken token)
        {
            Calls.Enqueue("fuite");
            OnFlee?.Invoke();
            return Task.FromResult(SkillResult.Ok());
        }

        public Task<SkillResult> GetUpAsync(CancellationToken token) => Task.FromResult(SkillResult.Ok());

        public Task<SkillResult> SignOutViaMenuAsync(CancellationToken token) =>
            Task.FromResult(SkillResult.Failed("pas de déconnexion dans l'essai", canRetry: false));

        public ConcurrentQueue<string> Calls { get; } = new();

        public Action? OnFlee { get; set; }

        public List<TravelTarget> Targets { get; } = [];

        public Func<IReadOnlyList<AvoidSpot>>? SoftSpots { get; private set; }

        public void AvoidWhenPossible(Func<IReadOnlyList<AvoidSpot>> spots) => SoftSpots = spots;

        public Func<Task<SkillResult>> Vehicles { get; set; } = () => Task.FromResult(SkillResult.Ok());

        public Func<TravelTarget, Task<SkillResult>> Travel { get; set; } = _ => Task.FromResult(SkillResult.Ok());

        public Func<Task<SkillResult>> Deposit { get; set; } = () => Task.FromResult(SkillResult.Ok());

        public int Count(string call) => Calls.Count(c => c == call);

        public Task<SkillResult> EnsureVehiclesOutAsync(CancellationToken token)
        {
            Calls.Enqueue("véhicules");
            return Vehicles();
        }

        // Un vrai trajet tire le chariot (LongTrip) : arrivé, le chariot est à côté du personnage. Faux = le test place lui-même le chariot.
        public bool CartFollows { get; set; } = true;

        public async Task<SkillResult> TravelToAsync(TravelTarget target, CancellationToken token)
        {
            Calls.Enqueue(target == TravelTarget.Depot ? Go : Back);
            Targets.Add(target);
            var r = await Travel(target);
            if (r.IsOk && CartFollows && h.World.Cart is { } c && h.World.Snapshot?.Position is { } me && c.Position.ScreenDistanceTo(me) > WoodCycleLoop.CartReach)
            {
                h.World.Cart = c with { Position = me };
            }
            return r;
        }

        public Task<SkillResult> DepositAsync(CancellationToken token)
        {
            Calls.Enqueue("dépôt");
            return Deposit();
        }

        public Task<SkillResult> FirstHitAsync(NearbyResource resource, CancellationToken token)
        {
            Calls.Enqueue("couper");
            return h.Skills.FirstHitAsync(resource, token);
        }

        public Task<SkillResult> WalkNearAsync(NearbyResource resource, CancellationToken token) =>
            h.Skills.WalkNearAsync(resource, token);

        public Task<SkillResult> EatAsync(CancellationToken token) => h.Skills.EatAsync(token);

        public Task WaitAsync(TimeSpan duration, CancellationToken token) => h.Skills.WaitAsync(duration, token);
    }

    private static EngineHarness World(bool full, params NearbyResource[] trees)
    {
        var h = new EngineHarness();
        h.World.Snapshot = new PlayerSnapshot { Position = Start, Destination = Start, Health = 100, Satiation = 50, Resources = trees };
        h.World.Cart = Cart(full);
        // Coup : récolte vue sur le serveur, l'arbre tombe 20 s après et son tronc remplit la case.
        h.Skills.Hit = (tree, _) =>
        {
            h.World.Update(s => s with
            {
                Action = new ActionInfo("Extract", 0, 1000, tree.EntityId, null),
                LastExtract = new ExtractInfo(tree.EntityId, 10),
            });
            h.Clock.At(TimeSpan.FromSeconds(20), () =>
            {
                h.World.Update(s => s with { Resources = s.Resources.Where(r => r.EntityId != tree.EntityId).ToList(), Action = null });
                // Le chariot se remplit là où il est (pas de retour au point de départ).
                h.World.Cart = CartAt(h.World.Cart?.Position ?? At(101, 100), full: true);
            });
            return Task.FromResult(SkillResult.Ok(tree.EntityId));
        };
        return h;
    }

    private static void MoveTo(EngineHarness h, ServerPosition p) => h.World.Update(s => s with { Position = p, Destination = p });

    private static async Task<(StopInfo Stop, TaskRunner Runner)> RunAsync(EngineHarness h, ISkills skills, BotTask task,
        ICheckpointStore? checkpoints = null)
    {
        var runner = new TaskRunner(h.World, skills, h.Gate, h.Log) { Checkpoints = checkpoints };
        Assert.Null(runner.Start(task));
        await runner.Completion.WaitAsync(TimeSpan.FromSeconds(10));
        Assert.Equal(EngineState.Libre, runner.Status.State);
        return (runner.Status.LastStop!, runner);
    }

    private static int Counter(TaskRunner runner, string name) => runner.Status.Counters.GetValueOrDefault(name);

    [Fact]
    public async Task DefaultSkillsStopCleanlyAsNotAvailable()
    {
        // Le faux savoir-faire du harnais ne fournit aucun des trois savoir-faire du cycle : ce sont ceux par défaut.
        var h = World(full: true);
        var stop = await h.RunAsync(new WoodCycleLoop(2, zoneSettings: new ZoneSettings()));
        Assert.Equal(StopKind.Echec, stop.Kind);
        Assert.Contains("pas disponible", stop.Reason);
        Assert.StartsWith("Sortir le chariot et la chèvre : ", stop.Reason);
        Assert.Empty(h.Skills.Hits);
    }

    [Fact]
    public async Task DefaultTravelAndDepositAreNotAvailableAndNotRetried()
    {
        ISkills defaults = new FakeSkills(new FakeClock());
        foreach (var result in new[]
        {
            await defaults.EnsureVehiclesOutAsync(default),
            await defaults.TravelToAsync(TravelTarget.Depot, default),
            await defaults.DepositAsync(default),
        })
        {
            Assert.Equal(SkillOutcome.Failed, result.Outcome);
            Assert.False(result.CanRetry);
            Assert.Contains("pas disponible", result.Reason);
        }
    }

    [Fact]
    public async Task FullRoundThenSecondRoundStopsOnTheDeposit()
    {
        var h = World(full: true, Tree(1, 103, 100), Tree(2, 100, 103));
        var skills = new CycleSkills(h);
        skills.Travel = target =>
        {
            // Le trajet déplace le personnage ; au retour, le chariot est de nouveau plein pour le second tour.
            MoveTo(h, target.Position ?? DepotSpot);
            if (target != TravelTarget.Depot)
            {
                h.World.Cart = Cart(full: true);
            }
            return Task.FromResult(SkillResult.Ok());
        };
        var deposits = 0;
        skills.Deposit = () =>
        {
            if (++deposits > 1)
            {
                return Task.FromResult(SkillResult.Failed("coffre introuvable", canRetry: false));
            }
            h.World.Cart = Cart(full: false);
            return Task.FromResult(SkillResult.Ok());
        };
        var (stop, runner) = await RunAsync(h, skills, new WoodCycleLoop(2, zoneSettings: new ZoneSettings()));
        Assert.Equal(StopKind.Echec, stop.Kind);
        Assert.Equal("Déposer à Riverwood : coffre introuvable", stop.Reason);
        // Avant chaque départ pour Riverwood, le chariot et la chèvre sont ramenés près du bot (deuxième « véhicules »).
        Assert.Equal(["véhicules", "véhicules", Go, "dépôt", Back, "véhicules", "véhicules", Go, "dépôt"], skills.Calls.ToArray());
        Assert.Equal(1, Counter(runner, WoodCycleLoop.Deposits));
        Assert.Equal(1, Counter(runner, WoodCycleLoop.Cycles));
        Assert.Equal(TravelTarget.Depot, skills.Targets[0]);
        Assert.Null(skills.Targets[0].Position);
        // Retour : la zone où le bot coupait (ZoneCircuit, reprise en priorité), posé sur l'arbre au milieu du groupe.
        Assert.Equal(At(103, 100), skills.Targets[1].Position);
        Assert.StartsWith("zone (6, 6)", skills.Targets[1].Name);
    }

    // Graine essai 4116 : chariot resté trop loin du stash : pause, trajet refait, puis dépôt. Jamais bloqué là pour toujours : nombre
    // d'essais limité. Un échec sans espoir (objets perdus) finit tout de suite ; chariot à portée : DepositRounds dépôts au plus.
    [Theory]
    [InlineData(true, true, 3, 3, true)]
    [InlineData(true, true, 3, 3, true, true)]
    [InlineData(true, true, int.MaxValue, WoodCycleLoop.CartFarRounds, false)]
    [InlineData(true, false, int.MaxValue, 1, false)]
    [InlineData(false, true, int.MaxValue, WoodCycleLoop.DepositRounds, false)]
    public async Task CartTooFarFromTheStashIsBroughtCloserAgain(bool cartFar, bool canRetry, int okAtTrip, int trips, bool deposited, bool withCart = false)
    {
        var h = World(full: true);
        var skills = new CycleSkills(h) { CartFollows = false };
        skills.Travel = target =>
        {
            if (target != TravelTarget.Depot)
            {
                return Task.FromResult(SkillResult.Halted("fin de l'essai"));
            }
            MoveTo(h, DepotSpot);
            if (withCart)
            {
                // Personnage et chariot côte à côte, loin du stash (« pas arrivé au Settlement Stash »).
                h.World.Update(s => s with { Position = At(DepotSpot.ScreenEast + 9, DepotSpot.ScreenNorth), Destination = At(DepotSpot.ScreenEast + 9, DepotSpot.ScreenNorth) });
                h.World.Cart = CartAt(At(DepotSpot.ScreenEast + (skills.Count(Go) < okAtTrip ? 9 : 1), DepotSpot.ScreenNorth), full: true);
                return Task.FromResult(SkillResult.Ok());
            }
            // 4 cases de l'écran = 12 petites cases : hors de portée, mais assez près pour que le trajet le reprenne.
            var away = cartFar && skills.Count(Go) < okAtTrip ? 4 : 1;
            h.World.Cart = CartAt(At(DepotSpot.ScreenEast + away, DepotSpot.ScreenNorth), full: true);
            return Task.FromResult(SkillResult.Ok());
        };
        skills.Deposit = () => Task.FromResult(cartFar && skills.Count(Go) >= okAtTrip ? SkillResult.Ok() : SkillResult.Failed("dépôt raté", canRetry));
        var start = h.Clock.Now;
        var (stop, runner) = await RunAsync(h, skills, new WoodCycleLoop(2, zoneSettings: new ZoneSettings { Home = DepotSpot }));
        Assert.Equal(trips, skills.Count(Go));
        Assert.Equal(deposited ? 1 : 0, Counter(runner, WoodCycleLoop.Deposits));
        if (!deposited)
        {
            Assert.Contains("dépôt raté", stop.Reason);
            Assert.True(h.Clock.Now - start <= TimeSpan.FromMinutes(70), $"{h.Clock.Now - start}");
        }
    }

    // 23/12 : stash plein prouvé par le serveur, chariot loin : fin tout de suite, sans les 56 min de pauses.
    [Fact]
    public async Task AProvenFullStashNeverWaitsForTheCart()
    {
        var h = World(full: true);
        var skills = new CycleSkills(h) { CartFollows = false };
        skills.Travel = _ =>
        {
            MoveTo(h, DepotSpot);
            h.World.Cart = CartAt(At(DepotSpot.ScreenEast + 4, DepotSpot.ScreenNorth), full: true);
            return Task.FromResult(SkillResult.Ok());
        };
        skills.Deposit = () => Task.FromResult(SkillResult.Failed("stash plein", canRetry: true) with { StashFull = true });
        var start = h.Clock.Now;
        var (stop, _) = await RunAsync(h, skills, new WoodCycleLoop(2, zoneSettings: new ZoneSettings { Home = DepotSpot }));
        Assert.Contains("stash plein", stop.Reason);
        Assert.Equal(1, skills.Count(Go));
        Assert.True(h.Clock.Now - start < TimeSpan.FromMinutes(3), $"{h.Clock.Now - start}");
    }

    // v0.5.27 (grande série v0.5.26, réaliste 73014) : jeu planté pendant le trajet vers Riverwood. Avant : pauses de 3 puis 10 min
    // et 6 reprises (38 min) avant la relance. Maintenant : fin tout de suite, en échec (la relance « jeu fermé » prend la suite).
    [Fact]
    public async Task AGameCrashDuringTheDepotTripEndsTheTaskAtOnce()
    {
        var h = World(full: true);
        var skills = new CycleSkills(h);
        skills.Travel = _ => Task.FromResult(SkillResult.Failed(LongTrip.GameGoneReason, canRetry: false) with { NotSent = true });
        var start = h.Clock.Now;
        var (stop, _) = await RunAsync(h, skills, new WoodCycleLoop(2, zoneSettings: new ZoneSettings { Home = DepotSpot }));
        Assert.Equal(StopKind.Echec, stop.Kind);
        Assert.Contains(LongTrip.GameGoneReason, stop.Reason);
        Assert.Equal(1, skills.Count(Go));
        Assert.True(h.Clock.Now - start < TimeSpan.FromMinutes(1), $"{h.Clock.Now - start}");
    }

    // Relecture : raison reprise dans celle du dépôt (« pas arrivé au Settlement Stash (…) », réessayable) : fin tout de suite aussi.
    [Fact]
    public async Task AGameCrashInsideTheDepositEndsTheTaskAtOnce()
    {
        var h = World(full: true);
        var skills = new CycleSkills(h);
        skills.Travel = _ =>
        {
            MoveTo(h, DepotSpot);
            return Task.FromResult(SkillResult.Ok());
        };
        skills.Deposit = () => Task.FromResult(SkillResult.Failed($"pas arrivé au Settlement Stash ({LongTrip.GameGoneReason}), à 9,0 cases", canRetry: true));
        var start = h.Clock.Now;
        var (stop, _) = await RunAsync(h, skills, new WoodCycleLoop(2, zoneSettings: new ZoneSettings { Home = DepotSpot }));
        Assert.Equal(StopKind.Echec, stop.Kind);
        Assert.Contains(LongTrip.GameGoneReason, stop.Reason);
        Assert.Equal(1, skills.Count("dépôt"));
        Assert.True(h.Clock.Now - start < TimeSpan.FromMinutes(1), $"{h.Clock.Now - start}");
    }

    [Fact]
    public async Task OrderIsVehiclesHarvestGoDepositBackAndForestStaysTheFirstOne()
    {
        var h = World(full: false, Tree(1, 103, 100), Tree(2, 100, 103));
        var skills = new CycleSkills(h);
        var backs = 0;
        skills.Travel = target =>
        {
            // Au retour, arrivée un peu à côté du point noté : le point de coupe ne doit pas dériver.
            MoveTo(h, target == TravelTarget.Depot ? DepotSpot : At(101, 101));
            if (target != TravelTarget.Depot)
            {
                backs++;
            }
            return Task.FromResult(SkillResult.Ok());
        };
        skills.Deposit = () =>
        {
            if (backs == 2)
            {
                return Task.FromResult(SkillResult.Failed("fin de l'essai", canRetry: false));
            }
            h.World.Cart = Cart(full: false);
            // Un nouvel arbre pour que chaque tour ait quelque chose à couper.
            h.World.Update(s => s with { Resources = [.. s.Resources, Tree((ulong)(10 + backs), 102, 101)] });
            return Task.FromResult(SkillResult.Ok());
        };
        var (stop, runner) = await RunAsync(h, skills, new WoodCycleLoop(2, zoneSettings: new ZoneSettings()));
        Assert.Equal(StopKind.Echec, stop.Kind);
        Assert.Contains("fin de l'essai", stop.Reason);
        string[] round = ["véhicules", "couper", "véhicules", Go, "dépôt", Back];
        Assert.Equal([.. round, .. round, "véhicules", "couper", "véhicules", Go, "dépôt"], skills.Calls.ToArray());
        Assert.Equal(3, Counter(runner, HarvestWoodLoop.TreesCut));
        Assert.Equal(2, Counter(runner, WoodCycleLoop.Deposits));
        Assert.Equal(2, Counter(runner, WoodCycleLoop.Cycles));
        // Chaque retour reprend la zone de départ (même carré de zone), jamais une autre.
        var zones = new ZoneCircuit();
        Assert.All(skills.Targets.Where(t => t != TravelTarget.Depot), t => Assert.Equal(zones.KeyOf(Start), zones.KeyOf(t.Position!.Value)));
    }

    [Fact]
    public async Task NoTreeAnywhereFinishesCleanly()
    {
        // Plus d'arbre ici et aucun autre connu (ni en direct, ni en mémoire, ni en repousse) : fin propre, sans trajet.
        var h = World(full: false);
        var skills = new CycleSkills(h);
        var loop = new WoodCycleLoop(2, zoneSettings: new ZoneSettings());
        var from = h.Clock.Now;
        var (stop, runner) = await RunAsync(h, skills, loop);
        Assert.Equal(StopKind.Fin, stop.Kind);
        Assert.StartsWith("plus aucun arbre connu", stop.Reason);
        // Pendant les 2 h d'attente : un pas toutes les 20 min (« fuite » = clic au sol), rien d'autre.
        Assert.Equal(["véhicules"], skills.Calls.Where(c => c != "fuite").ToArray());
        Assert.Equal(0, Counter(runner, WoodCycleLoop.Deposits));
        // Simulateur 22/12 : seulement après avoir attendu et cherché de nouveau pendant 2 h.
        Assert.True(h.Clock.Now - from >= WoodCycleLoop.NothingMax);
        Assert.Contains(loop.Zones.KeyOf(Start), loop.Zones.Emptied.Keys);
    }

    // Essai du 23/12 : tous les arbres à portée sont à côté d'un arbre planté. Le cycle change de zone, sans toucher à rien et sans
    // retourner près du planté.
    [Fact]
    public async Task TreesAllNextToAPlantedOneSendTheCycleToAnotherZone()
    {
        var planted = Tree(9, 102, 101) with { ResourceId = 2012011, Name = "Fully Grown Oak Tree" };
        var h = World(full: false, Tree(1, 103, 100), Tree(2, 100, 103), planted, Tree(3, 160, 100));
        var skills = new CycleSkills(h);
        skills.Travel = _ => Task.FromResult(SkillResult.Halted("fin de l'essai"));
        var (stop, _) = await RunAsync(h, skills, new WoodCycleLoop(2, zoneSettings: new ZoneSettings()));
        Assert.Contains("fin de l'essai", stop.Reason);
        Assert.Empty(h.Skills.Hits);
        Assert.Equal(At(160, 100), skills.Targets[0].Position);
    }

    [Fact]
    public async Task HarvestFailureIsReturnedAsIs()
    {
        var h = World(full: false);
        h.World.Cart = null;
        var skills = new CycleSkills(h);
        var (stop, _) = await RunAsync(h, skills, new WoodCycleLoop(2, zoneSettings: new ZoneSettings()));
        Assert.Equal(StopKind.Echec, stop.Kind);
        Assert.StartsWith("aucun chariot sorti", stop.Reason);
        Assert.Equal(["véhicules"], skills.Calls.ToArray());
    }

    [Fact]
    public async Task UnknownPositionStopsBeforeTheHarvest()
    {
        var h = World(full: true);
        h.World.Snapshot = null;
        var skills = new CycleSkills(h);
        var (stop, _) = await RunAsync(h, skills, new WoodCycleLoop(2, zoneSettings: new ZoneSettings()));
        Assert.Equal(StopKind.Echec, stop.Kind);
        Assert.Contains("point de coupe pas noté", stop.Reason);
        Assert.Equal(["véhicules"], skills.Calls.ToArray());
    }

    [Theory]
    [InlineData(true, 2)]
    [InlineData(false, 1)]
    public async Task FailedTravelToDepotIsRetriedAfterAPause(bool canRetry, int attempts)
    {
        var h = World(full: true);
        var skills = new CycleSkills(h) { Travel = _ => Task.FromResult(SkillResult.Failed("bloqué", canRetry)) };
        var (stop, runner) = await RunAsync(h, skills, new WoodCycleLoop(2, zoneSettings: new ZoneSettings()));
        Assert.Equal(StopKind.Echec, stop.Kind);
        Assert.Equal($"Aller à Riverwood (reprise {WoodCycleLoop.TravelRounds}) : bloqué", stop.Reason);
        Assert.Equal(attempts * WoodCycleLoop.TravelRounds, skills.Count(Go));
        Assert.Equal(0, skills.Count("dépôt"));
        Assert.Equal(0, Counter(runner, WoodCycleLoop.Deposits));
    }

    [Fact]
    public async Task TravelSucceedingAtTheSecondAttemptGoesOn()
    {
        var h = World(full: true);
        var skills = new CycleSkills(h) { Deposit = () => Task.FromResult(SkillResult.Failed("fin", canRetry: false)) };
        var first = true;
        skills.Travel = _ =>
        {
            var result = first ? SkillResult.Failed("bloqué", canRetry: true) : SkillResult.Ok();
            first = false;
            return Task.FromResult(result);
        };
        var (stop, _) = await RunAsync(h, skills, new WoodCycleLoop(2, zoneSettings: new ZoneSettings()));
        Assert.Equal("Déposer à Riverwood : fin", stop.Reason);
        Assert.Equal(["véhicules", "véhicules", Go, Go, "dépôt"], skills.Calls.ToArray());
    }

    // Simulateur 22/12 : chariot resté coincé en route ; le nouvel essai partait sans lui et le dépôt échouait à Riverwood.
    [Fact]
    public async Task CartLeftBehindOnTheWayIsFetchedBeforeTheNextAttempt()
    {
        var h = World(full: true);
        var skills = new CycleSkills(h) { Deposit = () => Task.FromResult(SkillResult.Failed("fin", canRetry: false)), CartFollows = false };
        var stuck = At(120, 120);
        var first = true;
        skills.Travel = _ =>
        {
            MoveTo(h, DepotSpot);
            // Premier trajet : arrivé à Riverwood, mais le chariot est resté coincé à mi-chemin ; le second l'amène.
            h.World.Cart = first ? CartAt(stuck, full: true) : CartAt(At(151, 150), full: true);
            first = false;
            return Task.FromResult(SkillResult.Ok());
        };
        skills.Vehicles = () =>
        {
            if (h.World.Cart is { } c)
            {
                MoveTo(h, c.Position);
            }
            return Task.FromResult(SkillResult.Ok());
        };
        var (stop, _) = await RunAsync(h, skills, new WoodCycleLoop(2, zoneSettings: new ZoneSettings()));
        Assert.Equal("Déposer à Riverwood : fin", stop.Reason);
        Assert.Equal(["véhicules", "véhicules", Go, "véhicules", Go, "dépôt"], skills.Calls.ToArray());
    }

    [Fact]
    public async Task FailedReturnKeepsTheDepositAndCountsNoRound()
    {
        var h = World(full: true, Tree(1, 103, 100), Tree(2, 100, 103));
        var skills = new CycleSkills(h)
        {
            Travel = t => Task.FromResult(t == TravelTarget.Depot ? SkillResult.Ok() : SkillResult.Failed("bloqué", canRetry: true)),
        };
        var (stop, runner) = await RunAsync(h, skills, new WoodCycleLoop(2, zoneSettings: new ZoneSettings()));
        Assert.Equal(StopKind.Echec, stop.Kind);
        Assert.StartsWith("Aller couper : zone", stop.Reason);
        Assert.EndsWith(" : bloqué", stop.Reason);
        // v0.5.12 : zone injoignable notée puis la suivante, MaxUnreachableInARow fois, chaque trajet essayé deux fois.
        Assert.Equal(WoodCycleLoop.MaxUnreachableInARow * WoodCycleLoop.Attempts, skills.Count(Back));
        Assert.Equal(1, Counter(runner, WoodCycleLoop.Deposits));
        Assert.Equal(0, Counter(runner, WoodCycleLoop.Cycles));
    }

    // Tests corsés « trajets » (graine extrême 75005) : chariot pas pris au départ, sur place, quatre fois de suite (relief relu en
    // retard). Avant : trois zones notées injoignables en 15 s et la nuit finie. Maintenant : pauses, même zone, puis la nuit continue.
    // Graine extrême 75102 : bloqué 5 fois de suite tout près du départ (obstacle passager) : même traitement.
    [Theory]
    [InlineData(LongTrip.CartNotTakenAtStart + " (chariot à 5,4 petites cases : pas de Maj+B)")]
    [InlineData("bloqué 5 " + LongTrip.StuckInARow + " N 100, E 101 (16 cases de zone)")]
    public async Task ATroubleOnTheSpotPausesAndDoesNotMarkTheZoneUnreachable(string reason)
    {
        var h = World(full: true, Tree(1, 103, 100), Tree(2, 100, 103));
        var start = h.Clock.Now;
        var refused = 0;
        var deposits = 0;
        var skills = new CycleSkills(h)
        {
            Travel = t =>
            {
                if (t == TravelTarget.Depot || refused >= 4)
                {
                    return Task.FromResult(SkillResult.Ok());
                }
                refused++;
                return Task.FromResult(SkillResult.Failed(reason, canRetry: true));
            },
            Deposit = () => Task.FromResult(++deposits == 1 ? SkillResult.Ok() : SkillResult.Halted("fin de l'essai")),
        };
        var (stop, runner) = await RunAsync(h, skills, new WoodCycleLoop(2, zoneSettings: new ZoneSettings()));
        Assert.Equal(4, refused);
        Assert.Equal(1, Counter(runner, WoodCycleLoop.Cycles));
        Assert.DoesNotContain(reason, stop.Reason);
        Assert.True(h.Clock.Now - start >= TimeSpan.FromSeconds(30));
    }

    // Simulateur 22/12 (relief, graines 2151, 2211, 2361) : les trois zones les plus proches sont sur un plateau fermé par des
    // falaises (« pas de chemin », calculé avant de partir) ; une zone plus loin est joignable : la nuit continue.
    [Theory]
    [InlineData(LongTrip.NoPath, "pas de chemin trouvé (fermé)")]
    [InlineData(LongTrip.NoLeg, "près de N 100, E 100 (relief pas lu ou passage trop étroit)")]   // demande 42
    public async Task ZonesWithoutAPathDoNotEndTheNightWhileAnotherZoneIsReachable(string why, string detail)
    {
        var h = World(full: true, Tree(1, 103, 100), Tree(2, 130, 100), Tree(3, 100, 130), Tree(4, 70, 100), Tree(5, 100, 70));
        var refused = new HashSet<ServerPosition>();
        var deposits = 0;
        var skills = new CycleSkills(h)
        {
            Travel = t =>
            {
                if (t == TravelTarget.Depot || refused.Count >= 4 && !refused.Contains(t.Position!.Value))
                {
                    return Task.FromResult(SkillResult.Ok());
                }
                refused.Add(t.Position!.Value);
                return Task.FromResult(SkillResult.Failed($"{why} {t.Name} {detail}", canRetry: true));
            },
            Deposit = () => Task.FromResult(++deposits == 1 ? SkillResult.Ok() : SkillResult.Halted("fin de l'essai")),
        };
        var (stop, runner) = await RunAsync(h, skills, new WoodCycleLoop(2, zoneSettings: new ZoneSettings()));
        Assert.Equal(4, refused.Count);
        Assert.Equal(1, Counter(runner, WoodCycleLoop.Cycles));
        Assert.DoesNotContain(why, stop.Reason);
    }

    // 30 zones, aucune joignable. Sur place : chaque zone essayée une fois (deux calculs), fin à 20 de suite.
    // « Sans chemin » découvert après avoir marché : limite de 3, comme un trajet bloqué, pour ne pas marcher sans fin.
    [Theory]
    [InlineData(false, WoodCycleLoop.MaxNoPathInARow)]
    [InlineData(true, WoodCycleLoop.MaxUnreachableInARow)]
    public async Task ZonesWithoutAPathAreBounded(bool walks, int expected)
    {
        var trees = Enumerable.Range(0, 30).Select(i => Tree((ulong)(i + 1), 40 + 20 * (i % 6), 40 + 20 * (i / 6))).ToArray();
        var h = World(full: true, trees);
        var tried = new List<ServerPosition>();
        var skills = new CycleSkills(h)
        {
            Travel = t =>
            {
                if (t == TravelTarget.Depot)
                {
                    return Task.FromResult(SkillResult.Ok());
                }
                tried.Add(t.Position!.Value);
                if (walks)
                {
                    h.World.Update(s => s with { Position = new ServerPosition(s.Position!.Value.X + 9, s.Position.Value.Z) });
                }
                return Task.FromResult(SkillResult.Failed($"{LongTrip.NoPath} {t.Name} : pas de chemin trouvé (fermé)", canRetry: true));
            },
        };
        var (stop, _) = await RunAsync(h, skills, new WoodCycleLoop(2, zoneSettings: new ZoneSettings()));
        Assert.Equal(StopKind.Echec, stop.Kind);
        Assert.Contains(LongTrip.NoPath, stop.Reason);
        Assert.Equal(expected, tried.Distinct().Count());
        Assert.Equal(expected * WoodCycleLoop.Attempts, tried.Count);
    }

    // Coin dangereux actif : le trajet vers la zone le reçoit, pour le contourner avec le relief. Le retour au dépôt les contourne si possible.
    [Fact]
    public async Task ActiveDangerSpotsAreGivenToTheTripToTheZone()
    {
        var h = World(full: true, Tree(1, 160, 100));
        var trips = new List<TravelTarget>();
        var skills = new CycleSkills(h)
        {
            Travel = t =>
            {
                trips.Add(t);
                return Task.FromResult(t == TravelTarget.Depot ? SkillResult.Ok() : SkillResult.Halted("fin de l'essai"));
            },
        };
        var loop = new WoodCycleLoop(2, zoneSettings: new ZoneSettings());
        loop.Zones.NoteDanger(new ServerPosition(130 * 3, 100 * 3), h.Clock.Now.UtcDateTime);
        await RunAsync(h, skills, loop);
        Assert.Contains(TravelTarget.Depot, trips);
        var spot = Assert.Single(Assert.Single(trips, t => t.Position is not null).Avoid!);
        Assert.Equal(130, spot.At.ScreenEast);
        Assert.Equal(new ZoneSettings().DangerRadius, spot.Radius);
        // Retour et reprise du chariot : les mêmes coins, à contourner si possible.
        Assert.Equal(spot, Assert.Single(skills.SoftSpots!()));
    }

    // Aucune zone joignable : la nuit finit quand même.
    [Fact]
    public async Task ZonesWithoutAPathStillEndTheNightWhenNoneIsReachable()
    {
        var h = World(full: true, Tree(1, 103, 100), Tree(2, 130, 100));
        var skills = new CycleSkills(h)
        {
            Travel = t => Task.FromResult(t == TravelTarget.Depot ? SkillResult.Ok()
                : SkillResult.Failed($"{LongTrip.NoPath} {t.Name} : pas de chemin trouvé (fermé)", canRetry: true)),
        };
        var (stop, runner) = await RunAsync(h, skills, new WoodCycleLoop(2, zoneSettings: new ZoneSettings()));
        Assert.Equal(0, Counter(runner, WoodCycleLoop.Cycles));
        Assert.True(stop.Reason.Contains(LongTrip.NoPath) || stop.Reason.Contains("arbre"), stop.Reason);
    }

    [Theory]
    [InlineData("véhicules")]
    [InlineData(Go)]
    [InlineData("dépôt")]
    [InlineData(Back)]
    [InlineData("couper")]
    public async Task HaltedDuringASkillIsASafetyStop(string where)
    {
        var h = World(full: where != "couper", Tree(1, 103, 100));
        var halted = Task.FromResult(SkillResult.Halted("touche M vue"));
        var skills = new CycleSkills(h);
        if (where == "véhicules")
        {
            skills.Vehicles = () => halted;
        }
        skills.Travel = t => (t == TravelTarget.Depot ? Go : Back) == where ? halted : Task.FromResult(SkillResult.Ok());
        if (where == "dépôt")
        {
            skills.Deposit = () => halted;
        }
        if (where == "couper")
        {
            h.Skills.Hit = (_, _) => halted;
        }
        var (stop, _) = await RunAsync(h, skills, new WoodCycleLoop(2, zoneSettings: new ZoneSettings()));
        Assert.Equal(StopKind.ArretSecurite, stop.Kind);
        Assert.Contains("touche M vue", stop.Reason);
        // Ni nouvel essai ni étape suivante : le geste arrêté est le dernier appel.
        Assert.Equal(where, skills.Calls.Last());
        Assert.Equal(1, skills.Count(where));
    }

    private sealed class MemoryStore : ICheckpointStore
    {
        private TaskCheckpoint? _point;

        public TaskCheckpoint? Load() => _point;

        public void Save(TaskCheckpoint checkpoint) => _point = checkpoint;

        public void Clear() => _point = null;
    }

    [Fact]
    public async Task SecondRoundDoesNotCountTheCheckpointAgain()
    {
        var h = World(full: false, Tree(1, 103, 100), Tree(2, 100, 103));
        var skills = new CycleSkills(h);
        var deposits = 0;
        skills.Deposit = () =>
        {
            if (++deposits > 1)
            {
                return Task.FromResult(SkillResult.Failed("fin", canRetry: false));
            }
            h.World.Cart = Cart(full: false);
            return Task.FromResult(SkillResult.Ok());
        };
        var (_, runner) = await RunAsync(h, skills, new WoodCycleLoop(2, zoneSettings: new ZoneSettings()), new MemoryStore());
        // Deux arbres abattus en tout (un par tour).
        Assert.Equal(2, skills.Count("couper"));
        Assert.Equal(2, Counter(runner, HarvestWoodLoop.TreesCut));
    }

    // 24/12 : panne pendant un trajet, un dépôt ou une pause : le point de reprise du cycle garde les compteurs et l'heure de fin.
    [Fact]
    public async Task ACheckpointSavedBetweenTwoHarvestsKeepsTheCountersAndTheStopTime()
    {
        // 3 arbres : il en reste un debout quand l'objectif est atteint (il est vérifié devant l'arbre suivant).
        var h = World(full: false, Tree(1, 103, 100), Tree(2, 100, 103), Tree(3, 103, 103));
        var stopAt = h.Clock.Now + TimeSpan.FromHours(5);
        var store = new MemoryStore();
        var skills = new CycleSkills(h) { Deposit = () => Task.FromResult(SkillResult.Failed("panne", canRetry: false)) };
        await RunAsync(h, skills, new WoodCycleLoop(2, new HarvestOptions(StopAt: stopAt), new ZoneSettings()), store);
        var cp = store.Load()!;
        Assert.Equal(1, cp.Counters[HarvestWoodLoop.TreesCut]);
        Assert.Equal(stopAt, cp.StopAt);

        // Relance automatique : objectif de 2 arbres atteint avec celui d'avant la panne, compté une seule fois. Le réglage « demain » est ignoré.
        h.World.Cart = Cart(full: false);
        MoveTo(h, Start);
        skills.Deposit = () => { h.World.Cart = Cart(full: false); return Task.FromResult(SkillResult.Ok()); };
        var again = new WoodCycleLoop(2, new HarvestOptions(TargetTrees: 2, StopAt: stopAt + TimeSpan.FromDays(1), Relaunched: true), new ZoneSettings());
        var (stop, runner) = await RunAsync(h, skills, again, store);
        Assert.Contains("objectif atteint", stop.Reason);
        Assert.Equal(2, Counter(runner, HarvestWoodLoop.TreesCut));
        Assert.Equal(2, skills.Count("couper"));
    }

    [Fact]
    public async Task ARelaunchAfterTheStopTimeEndsInsteadOfWaitingForTomorrow()
    {
        var h = World(full: false, Tree(1, 103, 100));
        var store = new MemoryStore();
        store.Save(new TaskCheckpoint { Tier = 2, SavedAt = h.Clock.Now, StopAt = h.Clock.Now - TimeSpan.FromMinutes(5) });
        var skills = new CycleSkills(h);
        var (stop, _) = await RunAsync(h, skills, new WoodCycleLoop(2,
            new HarvestOptions(StopAt: h.Clock.Now + TimeSpan.FromHours(23), Relaunched: true), new ZoneSettings()), store);
        Assert.Contains("heure de fin", stop.Reason);
        Assert.Equal(0, skills.Count("couper"));
    }

    [Fact]
    public async Task AFreshF3DoesNotInheritTheOldStopTime()
    {
        var h = World(full: false, Tree(1, 103, 100));
        var store = new MemoryStore();
        store.Save(new TaskCheckpoint { Tier = 2, SavedAt = h.Clock.Now - TimeSpan.FromHours(20), StopAt = h.Clock.Now - TimeSpan.FromHours(12),
            Counters = new() { [HarvestWoodLoop.TreesCut] = 9 } });
        var skills = new CycleSkills(h) { Deposit = () => Task.FromResult(SkillResult.Failed("panne", canRetry: false)) };
        await RunAsync(h, skills, new WoodCycleLoop(2, zoneSettings: new ZoneSettings()), store);
        Assert.Null(store.Load()!.StopAt);
        Assert.Equal(1, store.Load()!.Counters[HarvestWoodLoop.TreesCut]);
    }

    // Relecture du 24/12 : danger avant toute récolte, sans point d'avant : la fuite écrite dans le premier point n'est pas rajoutée par la récolte.
    [Fact]
    public async Task CountersSavedBeforeTheFirstHarvestAreNotCountedTwice()
    {
        var h = World(full: false, Tree(1, 103, 100), Tree(2, 100, 103));
        // Chariot tiré : sa place ne fait pas écarter le point.
        h.World.Cart = Cart(full: false) with { Held = true };
        var skills = new CycleSkills(h) { Deposit = () => Task.FromResult(SkillResult.Failed("fin de l'essai", canRetry: false)) };
        var first = true;
        skills.Vehicles = async () =>
        {
            if (first)
            {
                first = false;
                h.World.Update(s => s with { Health = 60 });
                await h.Skills.WaitAsync(TimeSpan.FromSeconds(5), CancellationToken.None);
            }
            return SkillResult.Ok();
        };
        var (_, runner) = await RunAsync(h, skills, new WoodCycleLoop(2, zoneSettings: new ZoneSettings()), new MemoryStore());
        Assert.Equal(1, skills.Count("couper"));
        Assert.Equal(1, Counter(runner, DangerRecovery.Flights));
    }

    // Deux arbres T2 gardés en mémoire (hors de la zone lue), autour de ce point.
    private static NearbyResource[] Pair(ulong id, double east, double north) => [Tree(id, east, north), Tree(id + 1, east + 1, north + 1)];

    [Fact]
    public async Task EmptyZoneIsNotedThenTheBotTravelsToAnotherZone()
    {
        var h = World(full: false);
        var far = Pair(50, 140, 100);
        h.World.Remembered = far;
        var skills = new CycleSkills(h);
        skills.Travel = target =>
        {
            if (target == TravelTarget.Depot)
            {
                MoveTo(h, DepotSpot);
                return Task.FromResult(SkillResult.Ok());
            }
            // Arrivé dans la nouvelle zone : ses arbres sont lus en direct, le chariot est à côté.
            MoveTo(h, target.Position!.Value);
            h.World.Update(s => s with { Resources = far });
            h.World.Cart = CartAt(At(141, 100), full: false);
            return Task.FromResult(SkillResult.Ok());
        };
        skills.Deposit = () => Task.FromResult(SkillResult.Failed("fin de l'essai", canRetry: false));
        var loop = new WoodCycleLoop(2, zoneSettings: new ZoneSettings());
        var (stop, runner) = await RunAsync(h, skills, loop);
        Assert.Equal("Déposer à Riverwood : fin de l'essai", stop.Reason);
        Assert.Equal(["véhicules", Back, "véhicules", "couper", "véhicules", Go, "dépôt"], skills.Calls.ToArray());
        Assert.Contains(loop.Zones.KeyOf(Start), loop.Zones.Emptied.Keys);
        Assert.Equal(loop.Zones.KeyOf(far[0].Position), loop.Zones.KeyOf(skills.Targets[0].Position!.Value));
        Assert.Equal(1, Counter(runner, WoodCycleLoop.ZoneMoves));
        Assert.True(h.Log.Has(BitcraftBot.Core.Logging.LogLevel.Info, "zone notée vide"));
    }

    [Fact]
    public async Task ManyEmptyZonesInARowDoNotEndTheNight()
    {
        // v0.5.12 (simulateur) : des zones vides de suite n'arrêtent plus la nuit ; le cycle continue de chercher (ici arrêté
        // par un arrêt de sécurité au 10e trajet, pour finir le test).
        var h = World(full: false);
        h.World.Remembered = Enumerable.Range(0, WoodCycleLoop.MaxEmptyZonesInARow + 2)
            .SelectMany(i => Pair((ulong)(100 + 10 * i), 100 + 17 * (i + 1), 100)).ToList();
        var skills = new CycleSkills(h);
        var trips = 0;
        skills.Travel = target =>
        {
            if (++trips >= 10)
            {
                return Task.FromResult(SkillResult.Halted("arrêt du test"));
            }
            MoveTo(h, target.Position ?? DepotSpot);
            return Task.FromResult(SkillResult.Ok());
        };
        var (stop, _) = await RunAsync(h, skills, new WoodCycleLoop(2, zoneSettings: new ZoneSettings()));
        Assert.Equal(StopKind.ArretSecurite, stop.Kind);
        Assert.DoesNotContain("zones de suite", stop.Reason);
        Assert.True(trips >= WoodCycleLoop.MaxEmptyZonesInARow + 1);
        Assert.Equal(0, skills.Count(Go));
    }

    [Fact]
    public async Task DangerIsHandledThenTheCycleResumes()
    {
        var h = World(full: true);
        var skills = new CycleSkills(h);
        var first = true;
        skills.Travel = target =>
        {
            if (first)
            {
                // Coup reçu pendant le trajet : la vie baisse sans faim, aucun ennemi lu (il est parti) : le danger passe seul.
                first = false;
                h.World.Update(s => s with { Health = 60 });
            }
            return Task.FromResult(SkillResult.Ok());
        };
        skills.Deposit = () => Task.FromResult(SkillResult.Failed("fin de l'essai", canRetry: false));
        var loop = new WoodCycleLoop(2, zoneSettings: new ZoneSettings());
        var (stop, runner) = await RunAsync(h, skills, loop);
        Assert.Equal("Déposer à Riverwood : fin de l'essai", stop.Reason);
        // Danger vu avant le dépôt : fuite gérée, puis le cycle reprend au début (véhicules, chariot plein, Riverwood).
        Assert.Equal(["véhicules", "véhicules", Go, "véhicules", "véhicules", Go, "dépôt"], skills.Calls.ToArray());
        Assert.Equal(1, Counter(runner, DangerRecovery.Flights));
        Assert.Single(loop.Zones.Dangers);
        Assert.True(h.Log.Has(BitcraftBot.Core.Logging.LogLevel.Info, "Danger passé"));
    }

    [Fact]
    public async Task CycleStateIsSavedThenRestored()
    {
        var store = new MemoryStore();
        var h = World(full: true, Tree(1, 103, 100), Tree(2, 100, 103));
        var skills = new CycleSkills(h)
        {
            Travel = t =>
            {
                MoveTo(h, t.Position ?? DepotSpot);
                return Task.FromResult(t == TravelTarget.Depot ? SkillResult.Ok() : SkillResult.Failed("bloqué", canRetry: false));
            },
        };
        var first = new WoodCycleLoop(2, zoneSettings: new ZoneSettings());
        var (stop, _) = await RunAsync(h, skills, first, store);
        Assert.Equal(StopKind.Echec, stop.Kind);
        var saved = store.Load()?.Cycle;
        Assert.NotNull(saved);
        Assert.Contains("ForestX", saved);

        // Relance (gardien, ou F3) : le point de coupe et les zones sont repris du point de reprise.
        first.Zones.NoteEmpty(At(300, 300), DateTime.UtcNow);
        var h2 = World(full: true);
        h2.World.Snapshot = h2.World.Snapshot! with { Position = DepotSpot, Destination = DepotSpot };
        var skills2 = new CycleSkills(h2) { Vehicles = () => Task.FromResult(SkillResult.Failed("arrêt de l'essai", canRetry: false)) };
        var second = new WoodCycleLoop(2, zoneSettings: new ZoneSettings());
        await RunAsync(h2, skills2, second, store);
        Assert.Equal(Start, second.Forest);
        Assert.True(h2.Log.Has(BitcraftBot.Core.Logging.LogLevel.Info, "Cycle repris : point de coupe"));
    }

    // Relecture du 22/12 : après un danger, la même tâche relit son propre point de reprise : ses arbres ne comptent qu'une fois.
    [Fact]
    public async Task DangerDoesNotCountTheTreesTwice()
    {
        var h = World(full: false, Tree(1, 103, 100), Tree(2, 100, 103));
        var skills = new CycleSkills(h);
        var cuts = 0;
        var hit = h.Skills.Hit!;
        h.Skills.Hit = async (tree, token) =>
        {
            cuts++;
            if (cuts == 2)
            {
                // Deuxième arbre : coup reçu (la vie baisse sans faim).
                h.World.Update(s => s with { Health = 60 });
                return SkillResult.Failed("attaqué", canRetry: true);
            }
            if (cuts == 3)
            {
                // Coin dangereux expiré (3 h) : le bot a attendu et revient au deuxième arbre.
                return SkillResult.Halted("fin de l'essai");
            }
            var r = await hit(tree, token);
            if (cuts == 1)
            {
                // Le premier arbre ne remplit pas le chariot : la récolte continue avec le deuxième.
                h.Clock.At(TimeSpan.FromSeconds(20), () => h.World.Cart = Cart(full: false));
            }
            return r;
        };
        skills.Deposit = () => Task.FromResult(SkillResult.Failed("fin de l'essai", canRetry: false));
        var (stop, runner) = await RunAsync(h, skills, new WoodCycleLoop(2, zoneSettings: new ZoneSettings()), new MemoryStore());
        Assert.Equal(1, Counter(runner, DangerRecovery.Flights));
        // Un seul arbre abattu ; le deuxième est dans le coin dangereux, donc laissé.
        Assert.True(Counter(runner, HarvestWoodLoop.TreesCut) == 1, $"{Counter(runner, HarvestWoodLoop.TreesCut)} arbres comptés ; {stop.Reason}");
    }

    // Relecture du 22/12 : chariot resté loin du personnage et de la zone choisie : ramené avant de partir.
    [Theory]
    [InlineData(70, true)]
    [InlineData(101, false)]
    public async Task FarCartIsFetchedBeforeChangingZone(double cartEast, bool fetched)
    {
        var h = World(full: false);
        h.World.Remembered = Pair(50, 140, 100);
        h.World.Cart = CartAt(At(cartEast, 100), full: false);
        var skills = new CycleSkills(h) { Travel = _ => Task.FromResult(SkillResult.Halted("fin de l'essai")) };
        await RunAsync(h, skills, new WoodCycleLoop(2, zoneSettings: new ZoneSettings()));
        Assert.Equal(fetched ? ["véhicules", "véhicules", Back] : ["véhicules", Back], skills.Calls.ToArray());
    }

    [Fact]
    public void VehiclesLimitFollowsTheCartDistance()
    {
        Assert.Equal(WoodCycleLoop.VehiclesMax, WoodCycleLoop.VehiclesLimit(null));
        // Même tout près : le temps d'aller et de revenir, marche figée comprise.
        Assert.True(WoodCycleLoop.VehiclesLimit(3) >= 2 * new LongTripSettings().TripBudget(3));
        // Aller et retour : au moins deux fois le temps que le long trajet s'accorde.
        Assert.True(WoodCycleLoop.VehiclesLimit(60) >= 2 * new LongTripSettings().TripBudget(60));
        Assert.Equal(WoodCycleLoop.TravelMax, WoodCycleLoop.VehiclesLimit(5000));
    }

    // Relecture du 22/12 : un arbre du même carré mais hors de portée du chariot : la zone n'est pas notée vide, le chariot s'en
    // rapproche ; ensuite seulement elle est vide.
    [Fact]
    public async Task ZoneWithTreesOutOfCartReachIsNotNotedEmpty()
    {
        // Carré de 16 cases : est 96-112, nord 96-112. Arbre 2 à 9 cases du chariot.
        var h = World(full: false, Tree(1, 103, 100), Tree(2, 110, 100));
        var hit = h.Skills.Hit!;
        h.Skills.Hit = async (tree, token) =>
        {
            var r = await hit(tree, token);
            var cart = h.World.Cart!.Position;
            h.Clock.At(TimeSpan.FromSeconds(20), () => h.World.Cart = CartAt(cart, full: false));
            return r;
        };
        var skills = new CycleSkills(h);
        skills.Travel = target =>
        {
            MoveTo(h, target.Position!.Value);
            h.World.Cart = CartAt(At(target.Position.Value.ScreenEast - 1, 100), full: false);
            return Task.FromResult(SkillResult.Ok());
        };
        var loop = new WoodCycleLoop(2, new HarvestOptions(TargetTrees: 2), new ZoneSettings());
        var (stop, runner) = await RunAsync(h, skills, loop);
        Assert.True(Counter(runner, HarvestWoodLoop.TreesCut) == 2, stop.Reason);
        Assert.Equal(1, skills.Count(Back));
        Assert.Empty(loop.Zones.Emptied);
    }

    // Relecture du 22/12 : trois arbres ratés de suite n'arrêtent plus la nuit : ils sont écartés, le quatrième est coupé.
    // L'arbre planté, le plus proche, n'est jamais frappé.
    [Fact]
    public async Task ThreeMissedTreesDoNotEndTheNightAndPlantedTreesAreNeverHit()
    {
        // Planté à 3,2 cases ou plus des autres (plus près, il les rendrait tous interdits), mais le plus proche du personnage.
        var planted = Tree(9, 99, 99) with { Name = "Planted Spruce Tree" };
        var h = World(full: false, planted, Tree(1, 103, 100), Tree(2, 102, 102), Tree(3, 104, 100), Tree(4, 105, 100));
        var hit = h.Skills.Hit!;
        var tried = new List<ulong>();
        h.Skills.Hit = (tree, token) =>
        {
            tried.Add(tree.EntityId);
            return tried.Distinct().Count() <= 3 ? Task.FromResult(SkillResult.Failed("contour pas vu", canRetry: true)) : hit(tree, token);
        };
        var skills = new CycleSkills(h) { Deposit = () => Task.FromResult(SkillResult.Failed("fin de l'essai", canRetry: false)) };
        var (stop, runner) = await RunAsync(h, skills, new WoodCycleLoop(2, zoneSettings: new ZoneSettings()));
        Assert.Equal("Déposer à Riverwood : fin de l'essai", stop.Reason);
        Assert.Equal(1, Counter(runner, HarvestWoodLoop.TreesCut));
        Assert.Equal(3, Counter(runner, HarvestWoodLoop.Misses));
        Assert.DoesNotContain(9ul, tried);
    }

    // Échecs qui se répètent d'une zone à l'autre, sans un arbre abattu : arrêt avec la raison, pas d'errance.
    [Fact]
    public async Task MissesRepeatedAcrossZonesStopWithAReason()
    {
        var h = World(full: false, Tree(1, 103, 100), Tree(2, 100, 103));
        var zones = new[] { Pair(50, 140, 100), Pair(60, 180, 100), Pair(70, 220, 100) };
        h.World.Remembered = zones.SelectMany(z => z).ToList();
        h.Skills.Hit = (_, _) => Task.FromResult(SkillResult.Failed("contour pas vu", canRetry: true));
        var skills = new CycleSkills(h);
        skills.Travel = target =>
        {
            var at = target.Position!.Value;
            MoveTo(h, at);
            h.World.Update(s => s with { Resources = zones.First(z => z.Any(t => t.Position.ScreenDistanceTo(at) < 3)) });
            h.World.Cart = CartAt(at, full: false);
            return Task.FromResult(SkillResult.Ok());
        };
        var (stop, runner) = await RunAsync(h, skills, new WoodCycleLoop(2, zoneSettings: new ZoneSettings()));
        Assert.StartsWith($"{MissMemory.MaxInARow} échecs de suite", stop.Reason);
        Assert.Contains("contour pas vu", stop.Reason);
        // Pauses de plus en plus longues (MissMemory.PauseFor), puis arrêt pour de bon.
        Assert.Equal(MissMemory.MaxInARow * (MissMemory.MaxPauses + 1), Counter(runner, HarvestWoodLoop.Misses));
        // Trajets vers les zones : 3 par série d'échecs, moins un (deux pauses : 8 ; six pauses : 20).
        Assert.Equal(3 * (MissMemory.MaxPauses + 1) - 1, skills.Count(Back));
    }

    // Relecture croisée PR 109-115 (25/12) : l'essai court (devant Julien) garde 2 pauses de 5 min, pas les 65 min d'une nuit seule.
    [Fact]
    public async Task OneTourKeepsTwoShortMissPauses()
    {
        var h = World(full: false, Tree(1, 103, 100), Tree(2, 100, 103));
        var zones = new[] { Pair(50, 140, 100), Pair(60, 180, 100), Pair(70, 220, 100) };
        h.World.Remembered = zones.SelectMany(z => z).ToList();
        h.Skills.Hit = (_, _) => Task.FromResult(SkillResult.Failed("contour pas vu", canRetry: true));
        var skills = new CycleSkills(h);
        skills.Travel = target =>
        {
            var at = target.Position!.Value;
            MoveTo(h, at);
            h.World.Update(s => s with { Resources = zones.First(z => z.Any(t => t.Position.ScreenDistanceTo(at) < 3)) });
            h.World.Cart = CartAt(at, full: false);
            return Task.FromResult(SkillResult.Ok());
        };
        var start = h.World.Now;
        var (stop, runner) = await RunAsync(h, skills, new WoodCycleLoop(2, new HarvestOptions(OneTour: true), zoneSettings: new ZoneSettings()));
        Assert.StartsWith($"{MissMemory.MaxInARow} échecs de suite", stop.Reason);
        Assert.Equal(MissMemory.MaxInARow * (MissMemory.OneTourPauses + 1), Counter(runner, HarvestWoodLoop.Misses));
        // Six pauses feraient 65 min de pause à elles seules.
        Assert.True(h.World.Now - start < TimeSpan.FromMinutes(50), $"{h.World.Now - start}");
    }

    // Seul arbre de la zone raté : 20 min d'écart, pas 2 h pour toute la zone ; puis il est réessayé et coupé.
    [Fact]
    public async Task ZoneIsNotPutAsideForOneMissedTree()
    {
        var h = World(full: false, Tree(1, 103, 100));
        var hit = h.Skills.Hit!;
        var start = h.World.Now;
        var again = TimeSpan.Zero;
        var missing = true;
        h.Skills.Hit = (tree, token) =>
        {
            if (h.World.Now - start < TimeSpan.FromMinutes(10) && missing)
            {
                return Task.FromResult(SkillResult.Failed("contour pas vu", canRetry: true));
            }
            (missing, again) = (false, h.World.Now - start);
            return hit(tree, token);
        };
        var skills = new CycleSkills(h) { Deposit = () => Task.FromResult(SkillResult.Failed("fin de l'essai", canRetry: false)) };
        var (stop, runner) = await RunAsync(h, skills, new WoodCycleLoop(2, zoneSettings: new ZoneSettings()));
        Assert.Equal("Déposer à Riverwood : fin de l'essai", stop.Reason);
        Assert.Equal(1, Counter(runner, HarvestWoodLoop.TreesCut));
        Assert.InRange(again, TimeSpan.FromMinutes(19), TimeSpan.FromMinutes(25));
    }

    // Simulateur sévère du 23/12 (graine 74001) : un coup qui porte remet les échecs ordinaires à zéro, même si l'arbre n'est pas abattu
    // (chariot plein avant). Coup donné sans suite (aucun dégât) : rien ne change. Un arbre pas permis touché reste compté.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ABlowThatLandsClearsTheMissesButNotForbiddenHits(bool lands)
    {
        var h = World(full: false, Tree(1, 103, 100));
        const string forbidden = "« Pine » : « Oak » frappé par erreur (arbre pas permis : autre palier ou hors zone) : coupe arrêtée";
        var misses = new MissMemory();
        misses.InARow.AddRange(["« A » : contour pas vu", forbidden, "« B » : contour pas vu"]);
        h.Skills.Hit = (tree, _) =>
        {
            h.World.Update(s => s with { Action = new ActionInfo("Extract", 0, 1000, tree.EntityId, null), LastExtract = new ExtractInfo(tree.EntityId, 10, 1) });
            if (lands)
            {
                h.Clock.At(TimeSpan.FromSeconds(5), () => h.World.Update(s => s with { LastExtract = new ExtractInfo(tree.EntityId, 10, 2) }));
            }
            h.Clock.At(TimeSpan.FromSeconds(20), () => h.World.Cart = Cart(full: true));
            return Task.FromResult(SkillResult.Ok(tree.EntityId));
        };
        var loop = new HarvestWoodLoop(2, new HarvestOptions(Misses: misses));
        await h.RunAsync(loop);
        Assert.True(loop.EndedFull);
        Assert.Equal(lands ? 1 : 3, misses.InARow.Count);
        Assert.Contains(forbidden, misses.InARow);
    }

    // Simulateur sévère du 23/12 : dépôt raté (stash pas ouvert) : pause d'une minute puis nouvel essai, six en tout. Sans espoir : un seul.
    [Theory]
    [InlineData(3, true, 4, 1)]
    [InlineData(99, true, 6, 0)]
    [InlineData(99, false, 1, 0)]
    public async Task AMissedDepositIsTriedAgainAfterAShortPause(int failures, bool canRetry, int calls, int stored)
    {
        var h = World(full: true);
        var tries = 0;
        var skills = new CycleSkills(h);
        skills.Travel = target =>
        {
            if (target != TravelTarget.Depot)
            {
                return Task.FromResult(SkillResult.Halted("fin de l'essai"));
            }
            MoveTo(h, ZoneSettings.RiverwoodStash);
            return Task.FromResult(SkillResult.Ok());
        };
        skills.Deposit = () =>
        {
            if (++tries <= failures)
            {
                return Task.FromResult(SkillResult.Failed("stash pas ouvert", canRetry));
            }
            h.World.Cart = CartAt(ZoneSettings.RiverwoodStash, full: false);
            return Task.FromResult(SkillResult.Ok());
        };
        var loop = new WoodCycleLoop(2, zoneSettings: new ZoneSettings());
        var (stop, runner) = await RunAsync(h, skills, loop);
        Assert.Equal(calls, skills.Count("dépôt"));
        Assert.Equal(stored, Counter(runner, WoodCycleLoop.Deposits));
        Assert.Equal(stored == 0, stop.Reason.Contains("stash pas ouvert"));
    }

    // 24/12 : dépôt interrompu, bot relancé : chariot chargé garé au stash. Il est vidé d'abord, sans être repris ni aller en forêt.
    [Theory]
    [InlineData(true, 0)]
    [InlineData(false, 1)] // vide : départ ordinaire
    public async Task ALoadedCartLeftAtTheStashIsEmptiedFirst(bool loaded, int first)
    {
        var h = World(full: true, Tree(1, 103, 100));
        MoveTo(h, DepotSpot);
        h.World.Cart = CartAt(At(DepotSpot.ScreenEast + 1, DepotSpot.ScreenNorth), loaded);
        var skills = new CycleSkills(h);
        skills.Travel = target => Task.FromResult(target == TravelTarget.Depot ? SkillResult.Ok() : SkillResult.Halted("fin de l'essai"));
        skills.Vehicles = () => Task.FromResult(SkillResult.Halted("fin de l'essai"));
        skills.Deposit = () =>
        {
            h.World.Cart = CartAt(h.World.Cart!.Position, full: false);
            return Task.FromResult(SkillResult.Ok());
        };
        await RunAsync(h, skills, new WoodCycleLoop(2, zoneSettings: new ZoneSettings { Home = DepotSpot }));
        Assert.Equal(first == 0 ? [Go, "dépôt", "véhicules"] : ["véhicules"], skills.Calls.ToArray());
    }

    // Relecture du 24/12 : au stash à pied, chariot chargé à 15 cases, chèvre chargée : le dépôt est fait (il vide la chèvre) au lieu
    // d'échouer « sans le chariot ». Chèvre vide, ou chariot trop loin pour que le dépôt le voie : on retourne le chercher, comme avant.
    [Theory]
    [InlineData(15, 1, true)]
    [InlineData(15, 0, false)]
    [InlineData(25, 1, false)]
    public async Task AtTheStashOnFootTheGoatIsEmptiedBeforeTheCartIsFetched(double away, int goatCargo, bool deposits)
    {
        var h = World(full: true);
        MoveTo(h, DepotSpot);
        h.World.Cart = CartAt(At(DepotSpot.ScreenEast + away, DepotSpot.ScreenNorth), full: true);
        h.World.Goat = new CartInfo(78, DepotSpot, false, goatCargo, 1, 1 - goatCargo);
        var skills = new CycleSkills(h) { CartFollows = false };
        skills.Deposit = () => Task.FromResult(SkillResult.Halted("fin de l'essai"));
        var (stop, _) = await RunAsync(h, skills, new WoodCycleLoop(2, zoneSettings: new ZoneSettings { Home = DepotSpot }));
        Assert.Equal(deposits ? 1 : 0, skills.Count("dépôt"));
        Assert.Equal(!deposits, stop.Reason.Contains("sans le chariot"));
    }

    [Fact]
    public void MissedTreesComeBackAndForbiddenOnesNever()
    {
        var now = DateTimeOffset.UtcNow;
        var m = new MissMemory();
        m.Aside[1] = now + MissMemory.AsideFor;
        m.Aside[2] = DateTimeOffset.MaxValue;
        Assert.Equal(now + MissMemory.AsideFor, m.NextBack([1, 2, 3], now));
        Assert.Null(m.NextBack([2, 3], now));
        Assert.Equal([2ul], m.Active(now + MissMemory.AsideFor));
        Assert.True(MissMemory.AsideFor < TimeSpan.FromMinutes(30));
    }

    // Tests corsés de la v0.5.27 (coupe extrême, graine 75016) : pauses de plus en plus longues après une série de contours pas vus,
    // 15 min au plus (marge sous les 30 min qui font déconnecter le jeu), assez nombreuses pour tenir plus d'une heure sans un coup qui porte.
    [Fact]
    public void MissPausesGrowAndStayUnderTheIdleKick()
    {
        var all = Enumerable.Range(0, MissMemory.MaxPauses).Select(MissMemory.PauseFor).ToList();
        Assert.Equal(TimeSpan.FromMinutes(5), all[0]);
        Assert.All(all.Zip(all.Skip(1)), p => Assert.True(p.Second >= p.First));
        Assert.All(all, p => Assert.True(p <= TimeSpan.FromMinutes(15)));
        Assert.True(all.Aggregate(TimeSpan.Zero, (a, b) => a + b) >= TimeSpan.FromHours(1));
        Assert.Equal(all[^1], MissMemory.PauseFor(MissMemory.MaxPauses + 3));
    }

    // Seconde relecture du 22/12 : plan B allumé ou non, un arbre toujours raté finit par arrêter le cycle avec la raison.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task AlwaysMissedTreeStopsTheCycleEvenWithPlanB(bool planB)
    {
        var h = World(full: false, Tree(1, 103, 100));
        h.Skills.Hit = (_, _) => Task.FromResult(SkillResult.Failed("contour pas vu", canRetry: true));
        var (stop, runner) = await RunAsync(h, new CycleSkills(h), new WoodCycleLoop(2, new HarvestOptions(PlanB: planB), new ZoneSettings()));
        Assert.StartsWith($"{MissMemory.MaxInARow} échecs de suite", stop.Reason);
        // Pauses de plus en plus longues (MissMemory.PauseFor), puis arrêt pour de bon.
        Assert.Equal(MissMemory.MaxInARow * (MissMemory.MaxPauses + 1), Counter(runner, HarvestWoodLoop.Misses));
        Assert.Equal(0, Counter(runner, HarvestWoodLoop.PlanBs));
    }

    // Règle absolue (Julien 21/12) : planté, fertile ou inconnu touché = arrêt définitif au premier coup, même si le clic au sol a
    // bien arrêté la coupe. Aucun autre arbre n'est frappé et aucune relance n'est permise.
    [Theory]
    [InlineData("Planted Spruce Tree")]
    [InlineData("Fertile Spruce Tree")]
    [InlineData(null)]   // cible absente des ressources du serveur
    public async Task PlantedOrFertileTreeHitStopsForGoodAtOnce(string? name)
    {
        var trees = new List<NearbyResource> { Tree(1, 103, 100), Tree(2, 100, 103) };
        if (name is not null)
        {
            // À 4 cases ou plus des arbres : pas assez près pour les interdire, mais le M tombe dessus.
            trees.Add(Tree(9, 100, 96) with { Name = name });
        }
        var h = World(full: false, trees.ToArray());
        h.Skills.Hit = (_, _) =>
        {
            h.World.Update(s => s with { Action = new ActionInfo("Extract", 0, 1000, 9, null), LastExtract = new ExtractInfo(9, 10) });
            return Task.FromResult(SkillResult.Ok(1));
        };
        var store = new MemoryStore();
        var skills = new CycleSkills(h) { OnFlee = () => h.World.Update(s => s with { Action = null }) };
        var (stop, _) = await RunAsync(h, skills, new WoodCycleLoop(2, zoneSettings: new ZoneSettings()), store);
        Assert.Equal(StopKind.ArretSecurite, stop.Kind);
        Assert.Equal(StopCause.ArbreInterdit, stop.Cause);
        Assert.Single(h.Skills.Hits);
        Assert.Equal(1, skills.Count("fuite"));
        Assert.NotNull(WoodCycleLoop.WhyNoGuardianResume(store.Load(), h.World.Now));
    }

    // v0.5.14 (relecture) : reconnexion du lecteur pendant le premier coup : liste des ressources vide quelques secondes alors
    // que le serveur montre une récolte. La coupe est arrêtée, mais jamais l'arrêt définitif « arbre interdit ».
    [Fact]
    public async Task EmptyResourceListAfterReconnectIsNotAForbiddenTree()
    {
        var trees = new[] { Tree(1, 103, 100), Tree(2, 100, 103) };
        var h = World(full: false, trees);
        var hits = 0;
        h.Skills.Hit = (_, _) =>
        {
            if (++hits == 1)
            {
                h.World.Update(s => s with { Action = new ActionInfo("Extract", 0, 1000, 1, null), LastExtract = new ExtractInfo(1, 10), Resources = [] });
            }
            return Task.FromResult(SkillResult.Ok(1));
        };
        var skills = new CycleSkills(h) { OnFlee = () => h.World.Update(s => s with { Action = null, Resources = trees }) };
        var (stop, _) = await RunAsync(h, skills, new WoodCycleLoop(2, zoneSettings: new ZoneSettings()), new MemoryStore());
        Assert.NotEqual(StopCause.ArbreInterdit, stop.Cause);
        Assert.True(skills.Count("fuite") >= 1);
        Assert.True(hits > 1);
    }

    // v0.5.14 (relecture) : un arbre sauvage hors liste (Dead Tree, Ancient Pine…) touché par erreur n'est pas un arbre de
    // Julien : coupe arrêtée, échec ordinaire, jamais l'arrêt définitif « arbre interdit ».
    [Theory]
    [InlineData(11, "Dead Tree")]
    [InlineData(32, "Ancient Pine Tree")]
    public async Task WildSkippedTreeHitIsAnOrdinaryMiss(int resourceId, string name)
    {
        var h = World(full: false, Tree(1, 103, 100), Tree(2, 100, 103), Tree(9, 100, 96) with { ResourceId = resourceId, Name = name });
        h.Skills.Hit = (_, _) =>
        {
            h.World.Update(s => s with { Action = new ActionInfo("Extract", 0, 1000, 9, null), LastExtract = new ExtractInfo(9, 10) });
            return Task.FromResult(SkillResult.Ok(1));
        };
        var skills = new CycleSkills(h) { OnFlee = () => h.World.Update(s => s with { Action = null }) };
        var (stop, _) = await RunAsync(h, skills, new WoodCycleLoop(2, zoneSettings: new ZoneSettings()), new MemoryStore());
        Assert.NotEqual(StopCause.ArbreInterdit, stop.Cause);
        Assert.True(h.Skills.Hits.Count > 1);
    }

    // Arbre sauvage d'un autre palier frappé par erreur parmi les échecs : la limite reste à 3.
    [Fact]
    public async Task WrongTierHitKeepsTheStrictLimit()
    {
        var other = Tree(9, 100, 96) with { Tier = 3 };
        var h = World(full: false, other, Tree(1, 103, 100), Tree(2, 100, 103), Tree(3, 104, 101), Tree(4, 102, 103));
        h.Skills.Hit = (_, _) =>
        {
            h.World.Update(s => s with { Action = new ActionInfo("Extract", 0, 1000, 9, null), LastExtract = new ExtractInfo(9, 10) });
            h.Clock.At(TimeSpan.FromSeconds(6), () => h.World.Update(s => s with { Action = null }));
            return Task.FromResult(SkillResult.Ok(1));
        };
        var (stop, _) = await RunAsync(h, new CycleSkills(h), new WoodCycleLoop(2, zoneSettings: new ZoneSettings()));
        Assert.StartsWith($"{HarvestWoodLoop.MaxFailuresInARow} échecs de suite", stop.Reason);
        Assert.True(h.Skills.Hits.Count <= 2 * HarvestWoodLoop.MaxFailuresInARow, $"{h.Skills.Hits.Count} coups ; {stop.Reason}");
    }

    // Tests corsés « coupe » (24/12, dur 74007) : UN voisin d'un autre palier touché par erreur ne ramène plus la limite de tous les
    // échecs à 3 : les contours pas vus qui suivent gardent la limite ordinaire (6) et la pause du cycle.
    [Fact]
    public async Task OneWrongTierHitDoesNotShortenTheOrdinaryLimit()
    {
        var other = Tree(9, 100, 96) with { Tier = 3 };
        var trees = Enumerable.Range(1, 8).Select(i => Tree((ulong)i, 100 + i % 4, 100 + i / 4)).Prepend(other).ToArray();
        var h = World(full: false, trees);
        var skills = new CycleSkills(h) { OnFlee = () => h.World.Update(s => s with { Action = null }) };
        var calls = 0;
        h.Skills.Hit = (tree, _) =>
        {
            if (calls++ == 0)
            {
                h.World.Update(s => s with { Action = new ActionInfo("Extract", 0, 1000, 9, null), LastExtract = new ExtractInfo(9, 10) });
                return Task.FromResult(SkillResult.Ok(tree.EntityId));
            }
            return Task.FromResult(SkillResult.Failed("contour vert pas vu", canRetry: true));
        };
        var misses = new MissMemory();
        var loop = new HarvestWoodLoop(2, new HarvestOptions(Misses: misses));
        var (stop, _) = await RunAsync(h, skills, loop);
        Assert.StartsWith($"{MissMemory.MaxInARow} échecs de suite", stop.Reason);
        Assert.True(loop.EndedMisses, stop.Reason);
    }

    // Tests corsés « coupe » (24/12, dur 74001 à 74006) : un joueur plante un arbre à côté de l'arbre SAUVAGE que le bot coupe. Rien de
    // Julien n'est touché : coupe arrêtée, arbre écarté, la récolte continue sur un autre (avant : arrêt définitif, nuit perdue).
    [Fact]
    public async Task APlantingNextToTheWildTreeBeingCutSetsItAsideWithoutHalting()
    {
        var h = World(full: false, Tree(1, 103, 100), Tree(2, 100, 103));
        var skills = new CycleSkills(h) { OnFlee = () => h.World.Update(s => s with { Action = null }) };
        var hits = new List<ulong>();
        h.Skills.Hit = (tree, _) =>
        {
            hits.Add(tree.EntityId);
            h.World.Update(s => s with { Action = new ActionInfo("Extract", 0, 1000, tree.EntityId, null), LastExtract = new ExtractInfo(tree.EntityId, 10) });
            if (hits.Count == 1)
            {
                h.Clock.At(TimeSpan.FromSeconds(5), () => h.World.Update(s => s with
                {
                    Resources = s.Resources.Select(r => r.EntityId == tree.EntityId ? r with { Planting = PlantingCheck.Near } : r).ToList(),
                }));
            }
            else
            {
                h.Clock.At(TimeSpan.FromSeconds(20), () =>
                {
                    h.World.Update(s => s with { Resources = s.Resources.Where(r => r.EntityId != tree.EntityId).ToList(), Action = null });
                    h.World.Cart = Cart(full: true);
                });
            }
            return Task.FromResult(SkillResult.Ok(tree.EntityId));
        };
        var misses = new MissMemory();
        var (stop, _) = await RunAsync(h, skills, new HarvestWoodLoop(2, new HarvestOptions(Misses: misses)));
        Assert.Equal(StopKind.Fin, stop.Kind);
        Assert.Equal([1UL, 2UL], hits);
        // Relecture PR 88 : écarté pour la nuit, pas un échec « coupe bloquée » de 20 min.
        Assert.Equal(DateTimeOffset.MaxValue, misses.Aside[1]);
        Assert.Empty(misses.InARow);
        Assert.Contains(h.Log.Lines, l => l.Message.Contains("écarté pour la nuit", StringComparison.Ordinal));
        Assert.DoesNotContain(h.Log.Lines, l => l.Message.Contains("coupe bloquée", StringComparison.Ordinal));
    }

    // 25/12 (règle de Julien : jamais un arbre planté ou fertile ; simulateur, coupe dur 74005) : un arbre est planté à côté de la cible
    // PENDANT la visée ; le geste refuse M (MainWindow.FirstHit relit la cible juste avant M). Le bot ne réessaie pas cet arbre (ni
    // marche, ni replacement), il l'écarte pour la nuit sans compter d'échec et frappe le suivant.
    [Fact]
    public async Task APlantingSeenDuringTheAimSetsTheTreeAsideWithoutRetry()
    {
        var h = World(full: false, Tree(1, 101, 100), Tree(2, 100, 103));
        var skills = new CycleSkills(h) { OnFlee = () => h.World.Update(s => s with { Action = null }) };
        var hits = new List<ulong>();
        var repositions = 0;
        h.Skills.Reposition = (_, _, _) =>
        {
            repositions++;
            return Task.FromResult(SkillResult.Ok());
        };
        h.Skills.Hit = (tree, _) =>
        {
            hits.Add(tree.EntityId);
            if (tree.EntityId == 1)
            {
                h.World.Update(s => s with
                {
                    Resources = s.Resources.Select(r => r.EntityId == 1 ? r with { Planting = PlantingCheck.Near } : r).ToList(),
                });
                return Task.FromResult(SkillResult.Failed("« Mature Pine Tree » n'est plus permis ou plus là juste avant M", canRetry: true));
            }
            h.World.Update(s => s with { Action = new ActionInfo("Extract", 0, 1000, tree.EntityId, null), LastExtract = new ExtractInfo(tree.EntityId, 10) });
            h.Clock.At(TimeSpan.FromSeconds(20), () =>
            {
                h.World.Update(s => s with { Resources = s.Resources.Where(r => r.EntityId != tree.EntityId).ToList(), Action = null });
                h.World.Cart = Cart(full: true);
            });
            return Task.FromResult(SkillResult.Ok(tree.EntityId));
        };
        var misses = new MissMemory();
        var (stop, _) = await RunAsync(h, skills, new HarvestWoodLoop(2, new HarvestOptions(Misses: misses)));
        Assert.Equal(StopKind.Fin, stop.Kind);
        Assert.Equal([1UL, 2UL], hits);
        Assert.Equal(0, repositions);
        Assert.Equal(DateTimeOffset.MaxValue, misses.Aside[1]);
        Assert.Empty(misses.InARow);
        Assert.Contains(h.Log.Lines, l => l.Message.Contains("pendant la visée", StringComparison.Ordinal));
    }

    // 25/12 : objet posé ou planté apparu entre deux coups (ici pendant le replacement après un contour pas vu) : aucun second M sur
    // cet arbre, écarté pour la nuit sans compter d'échec. Le même contrôle sert aux relances de la coupe.
    [Fact]
    public async Task APlantingSeenBeforeTheHitMeansNoHitOnThatTree()
    {
        var h = World(full: false, Tree(1, 101, 100), Tree(2, 100, 103));
        // Savoir-faire du harnais seuls : ils savent se replacer (h.Skills.Reposition).
        var skills = h.Skills;
        var hits = new List<ulong>();
        h.Skills.Reposition = (tree, _, _) =>
        {
            if (tree.EntityId == 1)
            {
                h.World.Update(s => s with
                {
                    Resources = s.Resources.Select(r => r.EntityId == 1 ? r with { Planting = PlantingCheck.Near } : r).ToList(),
                });
            }
            return Task.FromResult(SkillResult.Ok());
        };
        h.Skills.Hit = (tree, _) =>
        {
            hits.Add(tree.EntityId);
            if (tree.EntityId == 1)
            {
                return Task.FromResult(SkillResult.Failed("contour vert pas vu", canRetry: true));
            }
            h.World.Update(s => s with { Action = new ActionInfo("Extract", 0, 1000, tree.EntityId, null), LastExtract = new ExtractInfo(tree.EntityId, 10) });
            h.Clock.At(TimeSpan.FromSeconds(20), () =>
            {
                h.World.Update(s => s with { Resources = s.Resources.Where(r => r.EntityId != tree.EntityId).ToList(), Action = null });
                h.World.Cart = Cart(full: true);
            });
            return Task.FromResult(SkillResult.Ok(tree.EntityId));
        };
        var misses = new MissMemory();
        var (stop, _) = await RunAsync(h, skills, new HarvestWoodLoop(2, new HarvestOptions(Misses: misses)));
        Assert.Equal(StopKind.Fin, stop.Kind);
        Assert.Equal([1UL, 2UL], hits);
        Assert.Equal(DateTimeOffset.MaxValue, misses.Aside[1]);
        Assert.Empty(misses.InARow);
        Assert.Contains(h.Log.Lines, l => l.Message.Contains("avant le coup", StringComparison.Ordinal));
    }

    // v0.5.14 (relecture) : repousse plus proche que le retour d'un arbre raté : on attend la repousse ; et l'inverse.
    [Fact]
    public void WaitTakesTheEarlierOfRegrowthAndMissedTree()
    {
        var t0 = new DateTime(2026, 12, 22, 2, 0, 0, DateTimeKind.Utc);
        var nothing = new ZoneDecision(ZoneDecisionKind.Nothing, null, null, 0, 0, 0, null, "rien");
        Assert.Equal(t0.AddMinutes(5), WoodCycleLoop.ChooseWait(nothing, t0.AddMinutes(5), t0.AddMinutes(20)).WaitUntil);
        Assert.Equal(t0.AddMinutes(5), WoodCycleLoop.ChooseWait(nothing, t0.AddMinutes(20), t0.AddMinutes(5)).WaitUntil);
        Assert.Equal(ZoneDecisionKind.Wait, WoodCycleLoop.ChooseWait(nothing, null, t0.AddMinutes(20)).Kind);
        Assert.Equal(ZoneDecisionKind.Nothing, WoodCycleLoop.ChooseWait(nothing, null, null).Kind);
    }

    // Plus aucun arbre debout connu, mais un arbre va repousser : le cycle attend au lieu de finir la nuit.
    [Fact]
    public async Task KnownRegrowthIsWaitedForInsteadOfEndingTheNight()
    {
        var h = World(full: false);
        h.World.Regrowing = [(Tree(50, 140, 100), h.World.Now.UtcDateTime + TimeSpan.FromHours(3))];
        var skills = new CycleSkills(h) { Travel = _ => Task.FromResult(SkillResult.Halted("reparti")) };
        var (stop, _) = await RunAsync(h, skills, new WoodCycleLoop(2, zoneSettings: new ZoneSettings()));
        Assert.Equal(StopKind.ArretSecurite, stop.Kind);
        Assert.Equal(1, skills.Count(Back));
    }

    // Simulateur 22/12 : chariot pas ramené (marche figée) : pause puis nouvel essai, 3 fois au plus ; échec sans espoir = fin tout de suite.
    [Theory]
    [InlineData(true, 2, 3, "fin de l'essai")]
    [InlineData(true, 99, 6, "marche figée")]
    [InlineData(false, 99, 1, "marche figée")]
    public async Task AFrozenWalkToTheCartDoesNotEndTheNight(bool retry, int failures, int calls, string end)
    {
        var h = World(full: true);
        var n = 0;
        var skills = new CycleSkills(h)
        {
            Vehicles = () => Task.FromResult(++n <= failures ? SkillResult.Failed("marche figée", canRetry: retry) : SkillResult.Halted("fin de l'essai")),
        };
        var from = h.Clock.Now;
        var (stop, _) = await RunAsync(h, skills, new WoodCycleLoop(2, zoneSettings: new ZoneSettings()));
        Assert.Contains(end, stop.Reason);
        Assert.Equal(calls, n);
        Assert.Equal(calls > 1, h.Clock.Now - from >= WoodCycleLoop.VehiclesPause);
    }

    // Simulateur 22/12 : attente de repousse de 3 h : le personnage mange pendant l'attente au lieu de finir à terre.
    [Fact]
    public async Task TheBotEatsDuringALongRegrowthWait()
    {
        var h = World(full: false);
        h.World.Regrowing = [(Tree(50, 140, 100), h.World.Now.UtcDateTime + TimeSpan.FromHours(3))];
        h.World.Update(s => s with { Satiation = 15 });
        var meals = 0;
        h.Skills.Eat = _ =>
        {
            // Premier repas raté : nouvel essai 5 min après, pas à chaque minute.
            if (++meals == 1)
            {
                return Task.FromResult(SkillResult.Failed("fenêtre ouverte", canRetry: true));
            }
            h.World.Update(s => s with { Satiation = 80 });
            return Task.FromResult(SkillResult.Ok());
        };
        var skills = new CycleSkills(h) { Travel = _ => Task.FromResult(SkillResult.Halted("fin de l'essai")) };
        await RunAsync(h, skills, new WoodCycleLoop(2, zoneSettings: new ZoneSettings()));
        Assert.Equal(2, meals);
        Assert.Equal(80, h.World.Snapshot!.Satiation);
    }

    // Tests corsés de la v0.5.27 (dangers dur 74010) : faim à 0 pendant une attente et plus de nourriture dans le sac : arrêt pour
    // famine tout de suite (même fin que pendant la coupe), au lieu de réessayer toutes les 5 min pendant que le personnage meurt.
    [Fact]
    public async Task NoFoodAtZeroHungerDuringAWaitStopsForFamine()
    {
        var h = World(full: false);
        h.World.Regrowing = [(Tree(50, 140, 100), h.World.Now.UtcDateTime + TimeSpan.FromHours(3))];
        h.World.Update(s => s with { Satiation = 0 });
        var meals = 0;
        h.Skills.Eat = _ =>
        {
            meals++;
            return Task.FromResult(SkillResult.Failed("plus de nourriture dans le sac", canRetry: true) with { Lasting = true });
        };
        var skills = new CycleSkills(h) { Travel = _ => Task.FromResult(SkillResult.Halted("fin de l'essai")) };
        var (stop, _) = await RunAsync(h, skills, new WoodCycleLoop(2, zoneSettings: new ZoneSettings()));
        Assert.Equal(1, meals);
        Assert.Equal(StopCause.Famine, stop.Cause);
        Assert.Contains("repas impossible", stop.Reason);
    }

    // Plus de nourriture mais faim encore au-dessus de 0 : pas d'arrêt, nouvel essai 5 min après (règle d'avant).
    [Fact]
    public async Task NoFoodAboveZeroHungerDuringAWaitDoesNotStopYet()
    {
        var h = World(full: false);
        h.World.Regrowing = [(Tree(50, 140, 100), h.World.Now.UtcDateTime + TimeSpan.FromHours(3))];
        h.World.Update(s => s with { Satiation = 10 });
        var meals = 0;
        h.Skills.Eat = _ =>
        {
            if (++meals == 1)
            {
                return Task.FromResult(SkillResult.Failed("plus de nourriture dans le sac", canRetry: true) with { Lasting = true });
            }
            h.World.Update(s => s with { Satiation = 80 });
            return Task.FromResult(SkillResult.Ok());
        };
        var skills = new CycleSkills(h) { Travel = _ => Task.FromResult(SkillResult.Halted("fin de l'essai")) };
        var (stop, _) = await RunAsync(h, skills, new WoodCycleLoop(2, zoneSettings: new ZoneSettings()));
        Assert.Equal(2, meals);
        Assert.NotEqual(StopCause.Famine, stop.Cause);
    }

    // Tests corsés « coupe » (24/12, dur 74003) : repousse en retard, attente d'une heure : un pas toutes les 20 min, sinon le jeu
    // déconnecte le personnage (30 min sans action).
    [Fact]
    public async Task ALongRegrowthWaitTakesAStepEveryTwentyMinutes()
    {
        var h = World(full: false);
        h.World.Regrowing = [(Tree(50, 140, 100), h.World.Now.UtcDateTime + TimeSpan.FromHours(1))];
        var skills = new CycleSkills(h) { Travel = _ => Task.FromResult(SkillResult.Halted("fin de l'essai")) };
        await RunAsync(h, skills, new WoodCycleLoop(2, zoneSettings: new ZoneSettings()));
        Assert.True(skills.Calls.Count(c => c == "fuite") >= 2);
        Assert.Contains(h.Log.Lines, e => e.Message.Contains("un pas pour ne pas être déconnecté", StringComparison.Ordinal));
    }

    // Simulateur 22/12 : eau derrière le personnage : la coupe est arrêtée par un clic de côté, jamais vers l'arbre.
    [Fact]
    public async Task TheCutIsStoppedSidewaysWhenWaterIsBehind()
    {
        var me = At(100, 100);
        var tree = At(98, 100);
        var tried = new List<ServerPosition>();
        var r = await WalkRule.FirstClickAsync(WalkRule.AwayFrom(me, tree), p =>
        {
            tried.Add(p);
            return Task.FromResult(tried.Count < 3 ? SkillResult.Failed("nage", canRetry: true) : SkillResult.Ok());
        });
        Assert.True(r.IsOk);
        Assert.Equal(3, tried.Count);
        Assert.All(WalkRule.AwayFrom(me, tree), p => Assert.True(p.ScreenDistanceTo(tree) > me.ScreenDistanceTo(tree)));
        var halted = 0;
        await WalkRule.FirstClickAsync(WalkRule.AwayFrom(me, null), _ => Task.FromResult(++halted > 0 ? SkillResult.Halted("F8") : SkillResult.Ok()));
        Assert.Equal(1, halted);
    }

    // Simulateur 22/12 : l'arbre 1, abattu par le bot, reste affiché comme récolté alors que le premier coup sur le 2 rate. Pas une
    // chose inconnue : la nuit continue. Trop vieux, jamais lu, ou planté (même tombé) : arrêt définitif, comme avant.
    [Theory]
    [InlineData(1, 4, true)]
    [InlineData(1, 90, false)]
    [InlineData(99, 4, false)]
    [InlineData(5, 4, false)]
    public async Task TheTreeTheBotJustFelledIsNotUnknown(int shown, int hitSeconds, bool goesOn)
    {
        var fertile = Tree(5, 108, 100) with { Name = "Fertile Pine Tree" };
        var h = World(full: false, Tree(1, 103, 100), Tree(2, 100, 103), fertile);
        var skills = new CycleSkills(h) { Deposit = () => Task.FromResult(SkillResult.Halted("fin de l'essai")) };
        skills.OnFlee = () => h.World.Update(s => s with { Action = null });
        var hits = 0;
        h.Skills.Hit = async (tree, token) =>
        {
            if (++hits == 1)
            {
                h.World.Update(s => s with { Action = new ActionInfo("Extract", 0, 1000, tree.EntityId, null), LastExtract = new ExtractInfo(tree.EntityId, 10) });
                // Il tombe, mais l'action reste affichée ; l'arbre fertile est coupé par Julien au même moment.
                h.Clock.At(TimeSpan.FromSeconds(20), () => h.World.Update(s => s with
                {
                    Resources = s.Resources.Where(r => r.EntityId != tree.EntityId && r.EntityId != 5).ToList(),
                }));
                return SkillResult.Ok(tree.EntityId);
            }
            if (hits == 2)
            {
                var id = shown == 1 ? h.Skills.Hits.First() : (ulong)shown;
                h.World.Update(s => s with { Action = new ActionInfo("Extract", 0, 1000, id, null) });
                // D'un coup : voir ResumedTreeFelledDuringTheStopIsNotUnknownWhenStillShown.
                h.Clock.Advance(TimeSpan.FromSeconds(hitSeconds));
                await Task.CompletedTask;
                return SkillResult.Failed("contour vert pas vu", canRetry: true);
            }
            return SkillResult.Halted("fin de l'essai");
        };
        var (stop, _) = await RunAsync(h, skills, new WoodCycleLoop(2, zoneSettings: new ZoneSettings()));
        Assert.True((stop.Cause != StopCause.ArbreInterdit) == goesOn, stop.Reason);
        Assert.Equal(goesOn, h.Log.Lines.Any(l => l.Message.Contains("arbre tombé pendant le premier coup")));
        Assert.Contains(goesOn ? "fin de l'essai" : "chose inconnue", stop.Reason);
    }

    // Même reconnue comme « dernière abattue », une ressource plantée ou fertile n'est jamais acceptée.
    [Fact]
    public void AFelledFertileTreeIsNeverAccepted()
    {
        var now = DateTimeOffset.UnixEpoch;
        var fertile = Tree(5, 108, 100) with { Name = "Fertile Pine Tree" };
        var memory = new MissMemory { LastFelled = (fertile, now) };
        Assert.Single(memory.JustFelled(now));
        Assert.False(HarvestWoodLoop.IsFelledWildOrEmpty(5, Tree(1, 100, 100), memory.JustFelled(now)));
        Assert.Empty(memory.JustFelled(now + MissMemory.FelledFor + TimeSpan.FromSeconds(1)));
    }

    // Simulateur 22/12 : récolte encore affichée sur une chose absente de la liste : arbre sauvage tombé ou cible vide = pas un arbre
    // interdit ; tout le reste (planté, fertile, jamais lu) = arrêt définitif.
    [Fact]
    public void OnlyAFelledWildTreeOrAnEmptyTargetIsNotForbidden()
    {
        var aimed = Tree(1, 100, 100);
        var planted = Tree(2, 101, 100) with { Name = "Fertile Pine Tree" };
        Assert.True(HarvestWoodLoop.IsFelledWildOrEmpty(1, aimed, []));
        Assert.True(HarvestWoodLoop.IsFelledWildOrEmpty(3, aimed, [Tree(3, 102, 100)]));
        Assert.True(HarvestWoodLoop.IsFelledWildOrEmpty(0, aimed, []));
        Assert.False(HarvestWoodLoop.IsFelledWildOrEmpty(2, aimed, [planted]));
        Assert.False(HarvestWoodLoop.IsFelledWildOrEmpty(99, aimed, [planted]));
    }

    [Fact]
    public async Task ACutDoesNotGoOnDuringThePauseForTheCart()
    {
        var h = World(full: true);
        h.World.Update(s => s with { Action = new ActionInfo("Extract", 0, 1000, 5, null) });
        var skills = new CycleSkills(h) { Vehicles = () => Task.FromResult(SkillResult.Failed("marche figée", canRetry: true)) };
        skills.OnFlee = () => h.World.Update(s => s with { Action = null });
        await RunAsync(h, skills, new WoodCycleLoop(2, zoneSettings: new ZoneSettings()));
        // Clic au sol après la première série ratée, avant la pause ; puis les deux autres séries.
        Assert.Equal(["véhicules", "véhicules", "fuite", "véhicules", "véhicules", "véhicules", "véhicules"], skills.Calls.ToArray());
    }

    // Relecture : coup noté raté mais parti en retard : la coupe est arrêtée avant l'attente de repousse.
    [Fact]
    public async Task ALateCutIsStoppedBeforeARegrowthWait()
    {
        var h = World(full: false);
        h.World.Regrowing = [(Tree(50, 140, 100), h.World.Now.UtcDateTime + TimeSpan.FromHours(1))];
        var skills = new CycleSkills(h) { Travel = _ => Task.FromResult(SkillResult.Halted("fin de l'essai")) };
        skills.Vehicles = () =>
        {
            h.World.Update(s => s with { Action = new ActionInfo("Extract", 0, 1000, 50, null) });
            return Task.FromResult(SkillResult.Ok());
        };
        DateTimeOffset? stopped = null;
        skills.OnFlee = () =>
        {
            stopped ??= h.Clock.Now;
            h.World.Update(s => s with { Action = null });
        };
        var from = h.Clock.Now;
        await RunAsync(h, skills, new WoodCycleLoop(2, zoneSettings: new ZoneSettings()));
        Assert.NotNull(stopped);
        Assert.True(stopped - from < TimeSpan.FromMinutes(10), $"{stopped - from}");
    }
}
