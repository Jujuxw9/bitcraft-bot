using System.Collections.Concurrent;
using BitcraftBot.Engine;
using BitcraftBot.Server.World;

namespace BitcraftBot.Tests.EngineTests;

// v0.5.13 : relance du cycle après panne (règles pures), point de reprise retenu après un arrêt définitif (D4), coupe arrêtée
// avant chaque départ et délai des trajets selon la distance.
[Collection(DangerMemory.Name)]
public class EngineCycleRestartTests
{
    private static readonly DateTimeOffset T0 = new(2026, 12, 21, 22, 0, 0, TimeSpan.Zero);

    private static ServerPosition At(double east, double north) => new(east * 3, north * 3);

    private static StopInfo Stop(StopKind kind, StopCause cause = StopCause.Aucune) =>
        new(kind, "raison", "Cycle complet : bois T2, dépôt à Riverwood", T0) { Cause = cause };

    private static RestartInput Input(StopInfo stop) => new() { Stop = stop, CycleTask = true };

    // --- Classement des arrêts ---

    [Fact]
    public void ServerTroubleFromTheGuardIsRestarted()
    {
        var v = CycleRestart.Classify(Input(Stop(StopKind.ArretSecurite, StopCause.ServeurEnPanne)) with { ServerTrouble = true });
        Assert.Equal(RestartCause.ServeurEnPanne, v.Cause);
    }

    [Fact]
    public void FailedGestureWhileTheReaderIsDownIsAServerTrouble()
    {
        var v = CycleRestart.Classify(Input(Stop(StopKind.Echec)) with { ServerTrouble = true });
        Assert.Equal(RestartCause.ServeurEnPanne, v.Cause);
    }

    // 24/12 (famille « plantage ») : jeu planté = sortie sans raison ni panne du lecteur ; geste « jeu introuvable » durable, écran encore
    // lu il y a moins de 4 s. Avant : arrêt définitif. Maintenant relancé (Steam), sauf arrêt plus fort (F8, Julien, objet perdu…).
    [Fact]
    public void CrashedGameIsRestartedButNotOverAStrongerStop()
    {
        var crash = Input(Stop(StopKind.Echec)) with { GameClosed = true };
        Assert.False(CycleRestart.Classify(crash with { GameClosed = false }).Restart);
        Assert.Equal(RestartCause.JeuFerme, CycleRestart.Classify(crash).Cause);
        Assert.False(CycleRestart.Classify(crash with { JulienActive = true }).Restart);
        Assert.False(CycleRestart.Classify(crash with { Stop = Stop(StopKind.ArretDemande) }).Restart);
        Assert.False(CycleRestart.Classify(crash with { Stop = Stop(StopKind.Echec, StopCause.ObjetPerdu) }).Restart);
        Assert.False(CycleRestart.Classify(crash with { SafetyHalt = true }).Restart);
        Assert.False(CycleRestart.Classify(crash with { Stop = Stop(StopKind.ArretSecurite) }).Restart);
    }

    [Fact]
    public void DisconnectByTheGameIsRestartedOnlyWithItsOwnHalt()
    {
        var disconnect = Input(Stop(StopKind.ArretSecurite)) with { SafetyHalt = true, DisconnectHalt = true };
        Assert.Equal(RestartCause.Deconnexion, CycleRestart.Classify(disconnect).Cause);
        // Autre arrêt de sécurité (souris bougée, voile « Logged in elsewhere », mort) : définitif.
        Assert.False(CycleRestart.Classify(disconnect with { DisconnectHalt = false }).Restart);
    }

    [Fact]
    public void FailedStepWithAnUnknownWindowIsRestarted()
    {
        var v = CycleRestart.Classify(Input(Stop(StopKind.Echec)) with { ScreenBlocked = true });
        Assert.Equal(RestartCause.FenetreInconnue, v.Cause);
    }

    [Theory]
    [InlineData(StopKind.ArretDemande)]
    [InlineData(StopKind.Fin)]
    [InlineData(StopKind.Attaque)]
    [InlineData(StopKind.Erreur)]
    public void F8EndsLimitsDangerAndErrorsAreFinalEvenDuringATrouble(StopKind kind)
    {
        var v = CycleRestart.Classify(Input(Stop(kind, StopCause.ServeurEnPanne)) with { ServerTrouble = true, ScreenBlocked = true });
        Assert.False(v.Restart);
    }

    [Theory]
    [InlineData(StopCause.ObjetPerdu)]
    [InlineData(StopCause.ArbreInterdit)]
    [InlineData(StopCause.Famine)]
    public void LostItemsForbiddenTreeAndFamineAreFinal(StopCause cause)
    {
        foreach (var kind in new[] { StopKind.Echec, StopKind.ArretSecurite })
        {
            var v = CycleRestart.Classify(Input(Stop(kind, cause)) with { ServerTrouble = true, ScreenBlocked = true });
            Assert.False(v.Restart);
        }
    }

    [Fact]
    public void JulienLimitsBlocksAndOtherTasksAreFinal()
    {
        var trouble = Input(Stop(StopKind.ArretSecurite, StopCause.ServeurEnPanne));
        Assert.True(CycleRestart.Classify(trouble).Restart);
        Assert.False(CycleRestart.Classify(trouble with { JulienActive = true }).Restart);
        Assert.False(CycleRestart.Classify(trouble with { LimitReached = true }).Restart);
        Assert.False(CycleRestart.Classify(trouble with { BlockHalt = true }).Restart);
        Assert.False(CycleRestart.Classify(trouble with { SafetyHalt = true }).Restart);
        Assert.False(CycleRestart.Classify(trouble with { CycleTask = false }).Restart);
    }

    [Fact]
    public void OtherSafetyStopsAreFinalEvenIfTheServerCoughed()
    {
        // Arrêt de sécurité de la tâche sans cause structurée (coupe pas arrêtée avant le départ…) : définitif.
        Assert.False(CycleRestart.Classify(Input(Stop(StopKind.ArretSecurite)) with { ServerTrouble = true, ScreenBlocked = true }).Restart);
        // Échec ordinaire, écran en jeu, serveur sain : définitif.
        Assert.False(CycleRestart.Classify(Input(Stop(StopKind.Echec))).Restart);
    }

    // --- Délai croissant et plafond ---

    [Fact]
    public void DelayGrowsFrom30SecondsTo5MinutesAndStopsAfterSixInAnHour()
    {
        var b = new RestartBudget();
        var expected = new[] { 30, 60, 120, 240, 300, 300 };
        var now = T0;
        foreach (var seconds in expected)
        {
            Assert.Equal(TimeSpan.FromSeconds(seconds), b.NextDelay(now));
            b.Record(now);
            now += TimeSpan.FromMinutes(1);
        }
        Assert.Null(b.NextDelay(now));
        // Une heure après la première relance, une place se libère.
        Assert.NotNull(b.NextDelay(T0 + TimeSpan.FromHours(1)));
    }

    // 24/12 (Julien, carte de décision) : un seul clic au sol sans le serveur pour arrêter une coupe, si la liaison est ouverte mais
    // muette et l'écran montre le jeu. Jamais liaison fermée, en connexion, écran pas prêt, ni une seconde fois.
    [Fact]
    public void BlindCutStopOnlyWhenLinkIsMuteAndGameOnScreen()
    {
        Assert.True(CycleRestart.MayStopCutBlind(BitcraftBot.Server.ReaderState.Connecte, "serveur muet depuis 40 s", null, false));
        Assert.False(CycleRestart.MayStopCutBlind(BitcraftBot.Server.ReaderState.Connecte, "serveur muet depuis 40 s", null, true));
        Assert.False(CycleRestart.MayStopCutBlind(BitcraftBot.Server.ReaderState.Connecte, "serveur muet depuis 40 s", "fenêtre inconnue", false));
        Assert.False(CycleRestart.MayStopCutBlind(BitcraftBot.Server.ReaderState.Perdu, "lecteur arrêté", null, false));
        Assert.False(CycleRestart.MayStopCutBlind(BitcraftBot.Server.ReaderState.Connexion, "connexion", null, false));
        Assert.False(CycleRestart.MayStopCutBlind(null, "serveur pas connecté", null, false));
        Assert.False(CycleRestart.MayStopCutBlind(BitcraftBot.Server.ReaderState.Connecte, null, null, false));
        // Relecture : sans le serveur, une seule place cliquée (sinon jusqu'à 5 clics, chacun « raté » faute de preuve).
        var me = new BitcraftBot.Server.World.ServerPosition(1000, 1000);
        var tree = new BitcraftBot.Server.World.ServerPosition(1003, 1000);
        Assert.Single(WalkRule.CutStopPlaces(me, tree, blind: true));
        Assert.Equal(WalkRule.AwayFrom(me, tree), WalkRule.CutStopPlaces(me, tree, blind: false));
    }

    // 24/12 (tests corsés, famille serveur, nuit dure 74028) : D-133, une panne du serveur ou une déconnexion se relance TOUJOURS.
    // Le plafond de 6 relances dans l'heure fait alors attendre une place (au moins 5 min) au lieu d'arrêter la nuit ;
    // une fenêtre inconnue garde l'arrêt définitif.
    [Fact]
    public void ServerCauseWaitsForAFreeSlotInsteadOfStopping()
    {
        var b = new RestartBudget();
        for (var i = 0; i < CycleRestart.MaxPerHour; i++)
        {
            b.Record(T0 + TimeSpan.FromMinutes(i));
        }
        var now = T0 + TimeSpan.FromMinutes(10);
        Assert.Null(b.NextDelay(now));
        Assert.Null(b.NextDelay(now, RestartCause.FenetreInconnue));
        Assert.Equal(TimeSpan.FromMinutes(50), b.NextDelay(now, RestartCause.ServeurEnPanne));
        Assert.Equal(TimeSpan.FromMinutes(50), b.NextDelay(now, RestartCause.Deconnexion));
        // Place presque libre : jamais moins que le plus long délai ordinaire.
        Assert.Equal(CycleRestart.MaxDelay, b.NextDelay(T0 + TimeSpan.FromMinutes(59), RestartCause.Deconnexion));
        // Sous le plafond : le délai ordinaire, quelle que soit la cause.
        Assert.Equal(new RestartBudget().NextDelay(now), new RestartBudget().NextDelay(now, RestartCause.ServeurEnPanne));
    }

    [Fact]
    public void SimulatedNightWithAnOutageEvery20MinutesIsAlwaysRestarted()
    {
        // Nuit de 10 h, une panne toutes les 20 min : jamais plus de 3 relances dans l'heure, toutes faites.
        var b = new RestartBudget();
        var restarted = 0;
        for (var t = T0; t < T0 + TimeSpan.FromHours(10); t += TimeSpan.FromMinutes(20))
        {
            if (b.NextDelay(t) is { } delay)
            {
                b.Record(t + delay);
                restarted++;
            }
        }
        Assert.Equal(30, restarted);
    }

    [Fact]
    public void BurstOfOutagesEndsTheNightAtTheSeventh()
    {
        var b = new RestartBudget();
        var t = T0;
        var restarted = 0;
        for (var i = 0; i < 7; i++)
        {
            if (b.NextDelay(t) is not { } delay)
            {
                break;
            }
            t += delay;
            b.Record(t);
            restarted++;
        }
        Assert.Equal(CycleRestart.MaxPerHour, restarted);
    }

    // --- Attente de la disparition de la cause ---

    private static readonly RestartWatch AllBack = new() { SignedIn = true, PositionKnown = true };

    [Fact]
    public void CauseIsGoneOnlyWhenServerCharacterAndScreenAreBack()
    {
        Assert.Null(CycleRestart.StillThere(AllBack));
        Assert.NotNull(CycleRestart.StillThere(AllBack with { ServerTrouble = true }));
        Assert.NotNull(CycleRestart.StillThere(AllBack with { SignedIn = false }));
        Assert.NotNull(CycleRestart.StillThere(AllBack with { SignedIn = null }));
        Assert.NotNull(CycleRestart.StillThere(AllBack with { PositionKnown = false }));
        Assert.Contains("fenêtre", CycleRestart.StillThere(AllBack with { ScreenNotReady = "fenêtre du jeu ouverte (inventaire)" }));
        Assert.NotNull(CycleRestart.StillThere(AllBack with { OtherSafetyHalt = true }));
    }

    [Fact]
    public void WaitingGivesUpOnAnotherHaltTheLimitOrAfterTwoHours()
    {
        Assert.Null(CycleRestart.GiveUp(AllBack, T0, T0 + TimeSpan.FromMinutes(90)));
        Assert.NotNull(CycleRestart.GiveUp(AllBack with { OtherSafetyHalt = true }, T0, T0));
        Assert.NotNull(CycleRestart.GiveUp(AllBack with { LimitReached = true }, T0, T0));
        Assert.NotNull(CycleRestart.GiveUp(AllBack, T0, T0 + CycleRestart.MaxWait + TimeSpan.FromSeconds(1)));
    }

    // --- Cause structurée posée par le moteur ---

    [Fact]
    public async Task GuardStopOnServerTroubleCarriesItsCause()
    {
        var h = new EngineHarness();
        h.World.Snapshot = new PlayerSnapshot { Position = At(100, 100), Health = 100 };
        h.World.TroubleAt = _ => "serveur muet";
        var stop = await h.RunAsync(new ScriptTask("Cycle", async ctx =>
        {
            while (true)
            {
                await ctx.CheckGuardsAsync();
            }
        }));
        Assert.Equal(StopKind.ArretSecurite, stop.Kind);
        Assert.Equal(StopCause.ServeurEnPanne, stop.Cause);
    }

    // --- D4 : arrêt définitif = point de reprise retenu, la relance du gardien attend Julien ---

    private sealed class MemoryStore : ICheckpointStore
    {
        public TaskCheckpoint? Point;

        public TaskCheckpoint? Load() => Point;

        public void Save(TaskCheckpoint checkpoint) => Point = checkpoint;

        public void Clear() => Point = null;
    }

    private static TaskCheckpoint CycleCheckpoint(DateTimeOffset savedAt, string? held = null) => new()
    {
        Tier = 2,
        SavedAt = savedAt,
        TaskStartedAt = savedAt,
        Cycle = "{\"ForestX\":300,\"ForestZ\":300,\"Zones\":null}",
        HeldBy = held,
    };

    [Fact]
    public async Task AnyNonNormalStopHoldsTheCheckpointAndANormalEndClearsIt()
    {
        var h = new EngineHarness();
        var store = new MemoryStore { Point = CycleCheckpoint(T0) };
        h.Runner.Checkpoints = store;
        var stop = await h.RunAsync(new ScriptTask("t", ctx =>
        {
            ctx.SaveCheckpoint(store.Point!);
            return Task.FromResult(TaskEnd.Halted("arrêt de sécurité : souris bougée"));
        }));
        Assert.Equal(StopKind.ArretSecurite, stop.Kind);
        Assert.Equal("arrêt de sécurité : souris bougée", store.Point!.HeldBy);

        await h.RunAsync(new ScriptTask("t", ctx =>
        {
            ctx.SaveCheckpoint(store.Point! with { HeldBy = null });
            return Task.FromResult(TaskEnd.Finished("objectif atteint"));
        }));
        Assert.Null(store.Point);
    }

    [Theory]
    [InlineData(false, "pas de point de reprise")]
    [InlineData(true, "retenu")]
    public async Task GuardianRelaunchOfTheCycleMakesNoGestureWithoutAFreeCheckpoint(bool present, string expected)
    {
        var (h, skills, store) = CycleWorld();
        store.Point = present ? CycleCheckpoint(h.Clock.Now, held: "arrêt demandé (F8)") : null;
        var stop = await RunCycleAsync(h, skills, store, new HarvestOptions(RequireCheckpoint: true));
        Assert.Equal(StopKind.Echec, stop.Kind);
        Assert.Contains(expected, stop.Reason);
        Assert.Contains("le bot attend Julien", stop.Reason);
        Assert.Empty(skills.Calls);
    }

    [Fact]
    public async Task GuardianRelaunchRefusesAnOldCycleCheckpoint()
    {
        var (h, skills, store) = CycleWorld();
        store.Point = CycleCheckpoint(h.Clock.Now - TimeSpan.FromHours(3));
        var stop = await RunCycleAsync(h, skills, store, new HarvestOptions(RequireCheckpoint: true));
        Assert.Contains("trop vieux", stop.Reason);
        Assert.Empty(skills.Calls);
    }

    [Fact]
    public async Task GuardianRelaunchResumesAFreeCycleCheckpoint()
    {
        var (h, skills, store) = CycleWorld();
        store.Point = CycleCheckpoint(h.Clock.Now - TimeSpan.FromMinutes(5));
        skills.Vehicles = () => Task.FromResult(SkillResult.Failed("fin de l'essai", canRetry: false));
        var stop = await RunCycleAsync(h, skills, store, new HarvestOptions(RequireCheckpoint: true));
        Assert.Equal("Sortir le chariot et la chèvre : fin de l'essai", stop.Reason);
        Assert.Contains("véhicules", skills.Calls);
    }

    [Fact]
    public async Task HarvestResumedByTheGuardianIgnoresAHeldCheckpoint()
    {
        var h = new EngineHarness();
        var store = new MemoryStore();
        h.Runner.Checkpoints = store;
        var me = At(100, 100);
        h.World.Snapshot = new PlayerSnapshot { Position = me, Destination = me, Health = 100, Satiation = 50 };
        h.World.Cart = new CartInfo(77, At(101, 100), false, 0, 1, 1) { Slots = [new CargoSlot(null, 0, 1)] };
        store.Point = new TaskCheckpoint
        {
            Tier = 2, SavedAt = h.Clock.Now, TaskStartedAt = h.Clock.Now, CartEntityId = 77, CartX = 303, CartZ = 300,
            HeldBy = "arrêt demandé (F8)",
        };
        var stop = await h.RunAsync(new HarvestWoodLoop(2, new HarvestOptions(RequireCheckpoint: true)));
        Assert.Equal(StopKind.Echec, stop.Kind);
        Assert.Contains("le bot attend Julien", stop.Reason);
        Assert.True(h.Log.Has(Core.Logging.LogLevel.Alerte, "retenu par un arrêt définitif"));
        Assert.Empty(h.Skills.Hits);
    }

    // --- Coupe arrêtée avant chaque départ ---

    private sealed class CycleSkills(EngineHarness h) : ISkills, IDangerSkills
    {
        public ConcurrentQueue<string> Calls { get; } = new();

        public Func<ServerPosition, Task<SkillResult>> Flee { get; set; } = _ => Task.FromResult(SkillResult.Ok());

        public Func<Task<SkillResult>> Vehicles { get; set; } = () => Task.FromResult(SkillResult.Ok());

        public Func<TravelTarget, Task<SkillResult>> Travel { get; set; } = _ => Task.FromResult(SkillResult.Ok());

        public Task<SkillResult> FleeTowardAsync(ServerPosition point, bool sprint, CancellationToken token)
        {
            Calls.Enqueue("clic au sol");
            return Flee(point);
        }

        public Task<SkillResult> GetUpAsync(CancellationToken token) => Task.FromResult(SkillResult.Ok());

        public Task<SkillResult> SignOutViaMenuAsync(CancellationToken token) => Task.FromResult(SkillResult.Failed("non", canRetry: false));

        public Task<SkillResult> EnsureVehiclesOutAsync(CancellationToken token)
        {
            Calls.Enqueue("véhicules");
            return Vehicles();
        }

        public Task<SkillResult> TravelToAsync(TravelTarget target, CancellationToken token)
        {
            Calls.Enqueue(target == TravelTarget.Depot ? "aller Riverwood" : "aller couper");
            return Travel(target);
        }

        public Task<SkillResult> DepositAsync(CancellationToken token)
        {
            Calls.Enqueue("dépôt");
            return Task.FromResult(SkillResult.Failed("fin de l'essai", canRetry: false));
        }

        public Task<SkillResult> FirstHitAsync(NearbyResource resource, CancellationToken token) => h.Skills.FirstHitAsync(resource, token);

        public Task<SkillResult> WalkNearAsync(NearbyResource resource, CancellationToken token) => h.Skills.WalkNearAsync(resource, token);

        public Task WaitAsync(TimeSpan duration, CancellationToken token) => h.Skills.WaitAsync(duration, token);
    }

    private static (EngineHarness H, CycleSkills Skills, MemoryStore Store) CycleWorld()
    {
        var h = new EngineHarness();
        var me = At(100, 100);
        h.World.Snapshot = new PlayerSnapshot { Position = me, Destination = me, Health = 100, Satiation = 50 };
        h.World.Cart = new CartInfo(77, At(101, 100), false, 1, 1, 0) { Slots = [new CargoSlot(250000, 1, 1)] };
        return (h, new CycleSkills(h), new MemoryStore());
    }

    private static async Task<StopInfo> RunCycleAsync(EngineHarness h, CycleSkills skills, MemoryStore store, HarvestOptions? options = null)
    {
        var runner = new TaskRunner(h.World, skills, h.Gate, h.Log) { Checkpoints = store };
        Assert.Null(runner.Start(new WoodCycleLoop(2, options, new ZoneSettings())));
        await runner.Completion.WaitAsync(TimeSpan.FromSeconds(10));
        return runner.Status.LastStop!;
    }

    private static async Task<StopInfo> RunStepAsync(EngineHarness h, ISkills skills, HarvestKind kind = HarvestKind.Bois)
    {
        var runner = new TaskRunner(h.World, skills, h.Gate, h.Log);
        Assert.Null(runner.Start(new ScriptTask("départ", async ctx =>
        {
            await WoodCycleLoop.StopCutBeforeDepartureAsync(ctx, kind);
            return TaskEnd.Finished("parti");
        })));
        await runner.Completion.WaitAsync(TimeSpan.FromSeconds(10));
        return runner.Status.LastStop!;
    }

    private static void Cutting(EngineHarness h) =>
        h.World.Update(s => s with
        {
            Action = new ActionInfo("Extract", 0, 1000, 5, null),
            Resources = [new NearbyResource(5, 27, "Mature Spruce Tree", 2, "Tree", At(102, 100), 0)],
        });

    [Fact]
    public async Task NoCutInProgressNoClick()
    {
        var (h, skills, _) = CycleWorld();
        var stop = await RunStepAsync(h, skills);
        Assert.Equal("parti", stop.Reason);
        Assert.Empty(skills.Calls);
    }

    [Fact]
    public async Task CutInProgressIsStoppedByAGroundClickAwayFromTheTreeAndProvedOnTheServer()
    {
        var (h, skills, _) = CycleWorld();
        Cutting(h);
        ServerPosition? clicked = null;
        skills.Flee = p =>
        {
            clicked = p;
            h.Clock.At(TimeSpan.FromSeconds(1), () => h.World.Update(s => s with { Action = null }));
            return Task.FromResult(SkillResult.Ok());
        };
        var stop = await RunStepAsync(h, skills);
        Assert.Equal("parti", stop.Reason);
        Assert.Equal(["clic au sol"], skills.Calls.ToArray());
        // À l'opposé de l'arbre (à l'est du personnage) : vers l'ouest, à 3 cases.
        Assert.True(clicked!.Value.ScreenEast < 100);
        Assert.Equal(3, clicked.Value.ScreenDistanceTo(At(100, 100)), 1);
    }

    // 23/12 : la ressource vient de tomber, le serveur montre encore la récolte un moment : attendre, sans clic. 24/12 : pierre et
    // cueillette seulement ; le bois garde le clic au sol prouvé.
    [Theory]
    [InlineData(HarvestKind.Pierre)]
    [InlineData(HarvestKind.Cueillette)]
    public async Task HarvestOfAFallenResourceEndsByItselfWithoutAClick(HarvestKind kind)
    {
        var (h, skills, _) = CycleWorld();
        Cutting(h);
        h.World.Update(s => s with { Resources = [new NearbyResource(6, 27, "Mature Spruce Tree", 2, "Tree", At(104, 100), 0)] });
        h.Clock.At(TimeSpan.FromSeconds(2), () => h.World.Update(s => s with { Action = null }));
        var stop = await RunStepAsync(h, skills, kind);
        Assert.Equal("parti", stop.Reason);
        Assert.Empty(skills.Calls);
    }

    [Fact]
    public async Task WoodStillClicksWhenTheResourceHasFallen()
    {
        var (h, skills, _) = CycleWorld();
        Cutting(h);
        h.World.Update(s => s with { Resources = [new NearbyResource(6, 27, "Mature Spruce Tree", 2, "Tree", At(104, 100), 0)] });
        h.Clock.At(TimeSpan.FromSeconds(2), () => h.World.Update(s => s with { Action = null }));
        var stop = await RunStepAsync(h, skills);
        Assert.Equal("parti", stop.Reason);
        Assert.Contains("clic au sol", skills.Calls);
    }

    // Le reste ne disparaît pas : même geste et même preuve qu'avant.
    [Theory]
    [InlineData(HarvestKind.Bois)]
    [InlineData(HarvestKind.Pierre)]
    public async Task HarvestOfAFallenResourceThatNeverEndsIsStillASafetyStop(HarvestKind kind)
    {
        var (h, skills, _) = CycleWorld();
        Cutting(h);
        h.World.Update(s => s with { Resources = [new NearbyResource(6, 27, "Mature Spruce Tree", 2, "Tree", At(104, 100), 0)] });
        var stop = await RunStepAsync(h, skills, kind);
        Assert.Equal(StopKind.ArretSecurite, stop.Kind);
        Assert.Contains("clic au sol", skills.Calls);
    }

    // Clic au sol raté : pour la pierre et la cueillette, la coupe finie sur le serveur suffit ; encore en cours, arrêt de sécurité.
    // Bois : inchangé (chariot plein : essais de suite, puis arrêt de sécurité, comme avant).
    [Theory]
    [InlineData(HarvestKind.Pierre, true)]
    [InlineData(HarvestKind.Pierre, false)]
    [InlineData(HarvestKind.Bois, true)]
    public async Task MissedClickIsJudgedByTheServer(HarvestKind kind, bool ends)
    {
        var (h, skills, _) = CycleWorld();
        Cutting(h);
        skills.Flee = _ =>
        {
            if (ends)
            {
                h.Clock.At(TimeSpan.FromSeconds(1), () => h.World.Update(s => s with { Action = null }));
            }
            return Task.FromResult(SkillResult.Failed("nage ou escalade sur le chemin", canRetry: true));
        };
        var stop = await RunStepAsync(h, skills, kind);
        if (ends && kind != HarvestKind.Bois)
        {
            Assert.Equal("parti", stop.Reason);
        }
        else
        {
            Assert.Equal(StopKind.ArretSecurite, stop.Kind);
            Assert.Contains("clic au sol raté", stop.Reason);
        }
    }

    [Fact]
    public async Task CutStillRunningAfterTheClickIsASafetyStop()
    {
        var (h, skills, _) = CycleWorld();
        Cutting(h);
        var stop = await RunStepAsync(h, skills);
        Assert.Equal(StopKind.ArretSecurite, stop.Kind);
        Assert.Contains("coupe pas arrêtée avant le départ", stop.Reason);
        // Classée définitive : jamais de relance après panne.
        Assert.False(CycleRestart.Classify(Input(stop) with { ServerTrouble = true }).Restart);
    }

    // Tests corsés « trajets » (graine extrême 75004) : relief relu en retard, le clic au sol est refusé avant d'être envoyé. Les
    // essais ne partent plus dans la même seconde : avec un relief revenu après 100 s, le départ se fait.
    [Fact]
    public async Task AGroundClickRefusedWhileTheReliefIsUnreadIsRetriedAfterAPause()
    {
        var (h, skills, _) = CycleWorld();
        // Place dans le chariot (sinon aucune pause : voir le test suivant).
        h.World.Cart = h.World.Cart! with { CargoUsed = 0, CargoTotal = 2, CargoFree = 2 };
        Cutting(h);
        var start = h.Clock.Now;
        var clicks = 0;
        skills.Flee = _ =>
        {
            clicks++;
            if (h.Clock.Now - start < TimeSpan.FromSeconds(100))
            {
                return Task.FromResult(SkillResult.Failed("nage ou escalade sur le chemin", canRetry: true));
            }
            h.Clock.At(TimeSpan.FromSeconds(1), () => h.World.Update(s => s with { Action = null }));
            return Task.FromResult(SkillResult.Ok());
        };
        Assert.Equal("parti", (await RunStepAsync(h, skills)).Reason);
        // Un essai raté essaie toutes les places autour (FirstClickAsync) : plusieurs clics par essai, essais bornés par StopCutTries.
        Assert.True(clicks > 1);
        Assert.True(h.Clock.Now - start >= TimeSpan.FromSeconds(100));
    }

    // Relecture PR 87 : chariot plein, aucune pause (la coupe ferait tomber les troncs au sol) : essais de suite, puis arrêt de sécurité.
    [Fact]
    public async Task WithAFullCartTheStopCutRetriesDoNotPause()
    {
        var (h, skills, _) = CycleWorld();
        h.World.Cart = h.World.Cart! with { CargoUsed = 1, CargoFree = 0 };
        Cutting(h);
        var start = h.Clock.Now;
        var clicks = 0;
        skills.Flee = _ =>
        {
            clicks++;
            return Task.FromResult(SkillResult.Failed("nage ou escalade sur le chemin", canRetry: true));
        };
        var stop = await RunStepAsync(h, skills);
        Assert.Equal(StopKind.ArretSecurite, stop.Kind);
        Assert.True(clicks >= WoodCycleLoop.StopCutTries);
        Assert.True(h.Clock.Now - start < TimeSpan.FromSeconds(15));
    }

    // Tests corsés 24/12 (dur 74022) : chariot plein et relief perdu sous le personnage : on attend son retour au lieu de cinq clics
    // refusés dans la même seconde, puis le clic part et la coupe s'arrête.
    [Fact]
    public async Task WithAFullCartTheStopCutWaitsForTheReliefUnderTheCharacter()
    {
        var (h, skills, _) = CycleWorld();
        h.World.Cart = h.World.Cart! with { CargoUsed = 1, CargoFree = 0 };
        Cutting(h);
        var known = false;
        h.World.Terrain = (_, _) => known ? ((short)10, (short)0) : null;
        h.Clock.At(TimeSpan.FromSeconds(40), () => known = true);
        var clicks = 0;
        skills.Flee = _ =>
        {
            clicks++;
            if (!known)
            {
                return Task.FromResult(SkillResult.Failed("nage ou escalade sur le chemin", canRetry: true));
            }
            h.Clock.At(TimeSpan.FromSeconds(1), () => h.World.Update(s => s with { Action = null }));
            return Task.FromResult(SkillResult.Ok());
        };
        Assert.Equal("parti", (await RunStepAsync(h, skills)).Reason);
        Assert.True(clicks < WoodCycleLoop.StopCutTries * 5);
    }

    // 24/12 : un clic au sol raté ne finit plus la nuit : trois essais.
    [Fact]
    public async Task ACutThatStopsAtTheThirdClickIsFine()
    {
        var (h, skills, _) = CycleWorld();
        Cutting(h);
        var clicks = 0;
        skills.Flee = _ =>
        {
            if (++clicks == WoodCycleLoop.StopCutTries)
            {
                h.Clock.At(TimeSpan.FromSeconds(1), () => h.World.Update(s => s with { Action = null }));
            }
            return Task.FromResult(SkillResult.Ok());
        };
        Assert.Equal("parti", (await RunStepAsync(h, skills)).Reason);
        Assert.Equal(WoodCycleLoop.StopCutTries, clicks);
    }

    [Fact]
    public async Task CutInProgressWithoutTheGroundClickGestureIsASafetyStop()
    {
        var (h, _, _) = CycleWorld();
        Cutting(h);
        var stop = await RunStepAsync(h, h.Skills);
        Assert.Equal(StopKind.ArretSecurite, stop.Kind);
        Assert.Contains("clic au sol impossible", stop.Reason);
    }

    [Fact]
    public async Task DepositRoundStopsTheCutBeforeLeaving()
    {
        var (h, skills, store) = CycleWorld();
        h.World.Update(s => s with { Resources = [] });
        var vehicles = 0;
        skills.Vehicles = () =>
        {
            // Chariot repris avant le départ pour Riverwood : le jeu coupe encore un arbre.
            if (++vehicles == 1)
            {
                Cutting(h);
            }
            return Task.FromResult(SkillResult.Ok());
        };
        skills.Flee = _ =>
        {
            h.World.Update(s => s with { Action = null });
            return Task.FromResult(SkillResult.Ok());
        };
        // Le cycle part loin de son point de coupe avec le chariot plein : dépôt d'abord.
        store.Point = CycleCheckpoint(h.Clock.Now) with { Cycle = "{\"ForestX\":3000,\"ForestZ\":3000,\"Zones\":null}" };
        var stop = await RunCycleAsync(h, skills, store);
        Assert.Equal("Déposer à Riverwood : fin de l'essai", stop.Reason);
        var calls = skills.Calls.ToArray();
        Assert.True(Array.IndexOf(calls, "clic au sol") < Array.IndexOf(calls, "aller Riverwood"), string.Join(", ", calls));
        Assert.Contains("clic au sol", calls);
    }

    // --- Délai des trajets selon la distance ---

    [Fact]
    public void TravelLimitIs10MinutesPlus6SecondsPerCaseUpTo30Minutes()
    {
        Assert.Equal(TimeSpan.FromMinutes(10), WoodCycleLoop.TravelLimit(0));
        Assert.Equal(TimeSpan.FromMinutes(20), WoodCycleLoop.TravelLimit(100));
        Assert.Equal(TimeSpan.FromMinutes(30), WoodCycleLoop.TravelLimit(5000));
        Assert.Equal(TimeSpan.FromMinutes(30), WoodCycleLoop.TravelLimit(null));
    }

    // --- Relecture du 21/12 (D1) : un refus du gardien n'est jamais relancé, même pendant une panne ou un écran pas prêt ---

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public async Task GuardianRefusalDuringAnOutageOrABlockedScreenIsFinal(bool trouble, bool screen)
    {
        var (h, skills, store) = CycleWorld();
        store.Point = CycleCheckpoint(h.Clock.Now, held: "arrêt demandé (F8)");
        var stop = await RunCycleAsync(h, skills, store, new HarvestOptions(RequireCheckpoint: true));
        Assert.Equal(StopCause.RelanceRefusee, stop.Cause);
        var v = CycleRestart.Classify(Input(stop) with { ServerTrouble = trouble, ScreenBlocked = screen });
        Assert.False(v.Restart);
        Assert.Contains("gardien", v.Reason);
        // Le point reste retenu : rien ne le libère.
        Assert.NotNull(store.Point!.HeldBy);
    }

    [Fact]
    public async Task HarvestGuardianRefusalCarriesTheSameCause()
    {
        var h = new EngineHarness();
        h.Runner.Checkpoints = new MemoryStore();
        h.World.Snapshot = new PlayerSnapshot { Position = At(100, 100), Health = 100, Satiation = 50 };
        var stop = await h.RunAsync(new HarvestWoodLoop(2, new HarvestOptions(RequireCheckpoint: true)));
        Assert.Equal(StopCause.RelanceRefusee, stop.Cause);
        Assert.False(CycleRestart.Classify(Input(stop) with { ServerTrouble = true, ScreenBlocked = true }).Restart);
    }

    // --- D2 : seule une déconnexion faite par le jeu, sans arrêt déjà en place, est relançable ---

    [Theory]
    [InlineData(PlayerEventKind.SignedOut, "Inactivity", false, true)]
    [InlineData(PlayerEventKind.SignedOut, "ServerAction", false, true)]
    [InlineData(PlayerEventKind.SignedOut, "Inactivity", true, false)]
    [InlineData(PlayerEventKind.SignedOut, "AdminAction", false, false)]
    [InlineData(PlayerEventKind.SignedOut, "", false, false)]
    [InlineData(PlayerEventKind.Death, "", false, false)]
    [InlineData(PlayerEventKind.ServerTeleport, "Inactivity", false, false)]
    public void DisconnectIsRestartableOnlyFromTheGameWithNoHaltAlready(PlayerEventKind kind, string raw, bool halted, bool expected) =>
        Assert.Equal(expected, CycleRestart.IsRestartableDisconnect(kind, raw, halted));

    // --- Reconnexion après une déconnexion : clics du démarrage seulement, jamais après un voile ---

    [Fact]
    public void ReentryOnlyOnAKnownStartupScreenOnceWhateverTheCause()
    {
        Assert.True(CycleRestart.ShouldReenter(RestartCause.Deconnexion, true, false, false, true, false));
        // Simulateur 22/12 : panne du serveur ou fenêtre, puis jeu renvoyé à l'accueil pendant l'attente : on rentre aussi.
        Assert.True(CycleRestart.ShouldReenter(RestartCause.ServeurEnPanne, true, false, false, true, false));
        Assert.True(CycleRestart.ShouldReenter(RestartCause.FenetreInconnue, true, false, false, true, false));
        Assert.False(CycleRestart.ShouldReenter(RestartCause.ServeurEnPanne, false, false, false, true, false));
        Assert.False(CycleRestart.ShouldReenter(RestartCause.Deconnexion, false, false, false, true, false));
        Assert.False(CycleRestart.ShouldReenter(RestartCause.Deconnexion, true, true, false, true, false));
        Assert.False(CycleRestart.ShouldReenter(RestartCause.Deconnexion, true, false, true, true, false));
        Assert.False(CycleRestart.ShouldReenter(RestartCause.Deconnexion, true, false, false, false, false));
        Assert.False(CycleRestart.ShouldReenter(RestartCause.Deconnexion, true, false, false, true, true));
    }

    [Fact]
    public void AVeilSeenSinceTheStopEndsTheWait()
    {
        Assert.Contains("voile", CycleRestart.GiveUp(AllBack with { VeilSeen = true }, T0, T0));
    }

    // 23/12 : la panne du serveur ne compte pas dans les 2 h, avec un plafond de 6 h.
    [Theory]
    [InlineData(3, 2.5, false)]
    [InlineData(5, 2.5, true)]
    [InlineData(5.9, 5.9, false)]
    [InlineData(6.1, 6.1, true)]
    public void ServerOutageDoesNotCountInTheWait(double hours, double troubleUntil, bool gaveUp) =>
        Assert.Equal(gaveUp, CycleRestart.GiveUp(AllBack, T0, T0.AddHours(hours), T0.AddHours(troubleUntil)) is not null);

    [Fact]
    public void EnteringTheGameIsTriedSixTimesWithPausesOfTwentyMinutesAtMost()
    {
        Assert.True(CycleRestart.MayTryReentry(0, null, T0));
        Assert.False(CycleRestart.MayTryReentry(1, T0, T0.AddMinutes(9)));
        Assert.True(CycleRestart.MayTryReentry(1, T0, T0.AddMinutes(10)));
        Assert.False(CycleRestart.MayTryReentry(2, T0, T0.AddMinutes(19)));
        Assert.True(CycleRestart.MayTryReentry(2, T0, T0.AddMinutes(20)));
        // v0.5.24 : la pause ne grandit plus après 20 min ; 6 essais au plus (graines dures 74005, 74013).
        Assert.False(CycleRestart.MayTryReentry(3, T0, T0.AddMinutes(19)));
        Assert.True(CycleRestart.MayTryReentry(3, T0, T0.AddMinutes(20)));
        Assert.True(CycleRestart.MayTryReentry(5, T0, T0.AddMinutes(20)));
        Assert.False(CycleRestart.MayTryReentry(6, T0, T0.AddHours(1)));
    }

    // Six essais espacés tiennent avant l'abandon des 2 h : le dernier part à 1 h 30.
    [Fact]
    public void AllEntryTriesFitBeforeTheTwoHourGiveUp()
    {
        var (done, last, now) = (0, (DateTimeOffset?)null, T0);
        while (now < T0.AddHours(2))
        {
            if (CycleRestart.MayTryReentry(done, last, now))
            {
                (done, last) = (done + 1, now);
            }
            now = now.AddMinutes(1);
        }
        Assert.Equal(CycleRestart.MaxReentries, done);
        Assert.Equal(T0.AddMinutes(90), last);
    }

    // Simulateur 22/12 : une panne du serveur finit en déconnexion : l'arrêt de LA déconnexion est levé, aucun autre.
    [Theory]
    [InlineData(true, "serveur : déconnecté pour inactivité", "serveur : déconnecté pour inactivité", true)]
    [InlineData(false, "serveur : déconnecté pour inactivité", "serveur : déconnecté pour inactivité", false)]
    [InlineData(true, "souris bougée pendant un geste du bot", "serveur : déconnecté pour inactivité", false)]
    [InlineData(true, "serveur : personnage mort", null, false)]
    [InlineData(true, null, null, false)]
    [InlineData(false, "pause (F7)", "serveur : déconnecté pour inactivité", false)]
    public void OnlyTheDisconnectHaltMayBeLifted(bool safety, string? halt, string? disconnect, bool expected) =>
        Assert.Equal(expected, CycleRestart.MayLiftHalt(safety, halt, disconnect));
}
