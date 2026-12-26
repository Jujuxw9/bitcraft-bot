using System.Text.Json;
using BitcraftBot.Core.Logging;
using BitcraftBot.Engine;
using BitcraftBot.Server.Protocol;
using BitcraftBot.Server.World;

namespace BitcraftBot.Tests.EngineTests;

// Chantier 7 (danger) : lecture des ennemis, niveaux d'alerte, point de fuite, fuite, mort et « Get Up », déconnexion, 5 morts.
[Collection(DangerMemory.Name)]
public class EngineDangerTests
{
    // Mémoire partagée du module (morts, coins, fuites) remise à neuf pour chaque test.
    public EngineDangerTests() => DangerRecovery.ResetMemory();

    private static readonly ServerPosition Me = new(3000, 3000);

    // Ennemi à « cells » cases à l'est du joueur.
    private static EnemyInfo Jakyl(double cells, bool chasing = false, bool noticed = false, bool aggressive = true, ulong id = 7) =>
        new(id, "Jakyl", new ServerPosition(Me.X + cells * 3, Me.Z)) { ChasingMe = chasing, NoticedMe = noticed, Aggressive = aggressive, AggroCells = 6.7 };

    private static PlayerSnapshot Snap(params EnemyInfo[] enemies) => new()
    {
        Position = Me,
        Destination = Me,
        Health = 100,
        MaxHealth = 100,
        Satiation = 50,
        Stamina = 80,
        NearbyEnemies = enemies,
    };

    private static readonly DateTimeOffset T0 = new(2026, 12, 21, 22, 0, 0, TimeSpan.Zero);

    [Fact]
    public void NothingAroundIsCalm()
    {
        Assert.Equal(DangerLevel.Calme, DangerWatch.Assess(Snap(), T0).Level);
        Assert.Equal(DangerLevel.Calme, DangerWatch.Assess(null, T0).Level);
        Assert.Equal(DangerLevel.Calme, DangerWatch.Assess(Snap(Jakyl(25)), T0).Level);
    }

    [Fact]
    public void LevelsFollowTheSheet()
    {
        Assert.Equal(DangerLevel.Vigilance, DangerWatch.Assess(Snap(Jakyl(12)), T0).Level);
        Assert.Equal(DangerLevel.Vigilance, DangerWatch.Assess(Snap(Jakyl(20, noticed: true)), T0).Level);
        Assert.Equal(DangerLevel.Fuite, DangerWatch.Assess(Snap(Jakyl(8)), T0).Level);
        Assert.Equal(DangerLevel.Fuite, DangerWatch.Assess(Snap(Jakyl(25, chasing: true)), T0).Level);
        // Gibier : jamais de peur, même tout près.
        Assert.Equal(DangerLevel.Calme, DangerWatch.Assess(Snap(Jakyl(2, aggressive: false)), T0).Level);
    }

    [Fact]
    public void DownIsDetectedByHealthOrDeathAction()
    {
        Assert.Equal(DangerLevel.ATerre, DangerWatch.Assess(Snap() with { Health = 0 }, T0).Level);
        Assert.Equal(DangerLevel.ATerre, DangerWatch.Assess(Snap() with { Action = new ActionInfo("Death", 0, 15000, null, null) }, T0).Level);
    }

    [Fact]
    public void HealthDropWithoutHungerIsFlightButHungerIsNot()
    {
        Assert.Equal(DangerLevel.Fuite, DangerWatch.Assess(Snap(Jakyl(12)) with { Health = 90 }, T0, healthBefore: 100).Level);
        Assert.NotEqual(DangerLevel.Fuite, DangerWatch.Assess(Snap(Jakyl(12)) with { Health = 90, Satiation = 0 }, T0, healthBefore: 100).Level);
    }

    [Fact]
    public void InnerLightProtectsFromRangeButNotFromAChase()
    {
        var buff = new ActiveBuffInfo(DangerRules.InnerLightBuff, T0.ToUnixTimeSeconds(), 30);
        Assert.NotEqual(DangerLevel.Fuite, DangerWatch.Assess(Snap(Jakyl(5)) with { Buffs = [buff] }, T0).Level);
        Assert.Equal(DangerLevel.Fuite, DangerWatch.Assess(Snap(Jakyl(5, chasing: true)) with { Buffs = [buff] }, T0).Level);
    }

    [Fact]
    public void GuardsStopTheTaskOnDanger()
    {
        var v = new Guards().Evaluate(new GuardInput { Now = T0, Health = 100, Satiation = 50, Danger = DangerWatch.Assess(Snap(Jakyl(5, chasing: true)), T0) });
        Assert.Equal(GuardAction.Stop, v.Action);
        Assert.Equal(StopKind.Attaque, v.End!.Kind);
        Assert.True(DangerRecovery.Handles(v.End));
        var calm = new Guards().Evaluate(new GuardInput { Now = T0, Health = 100, Satiation = 50, Danger = DangerWatch.Assess(Snap(Jakyl(12)), T0) });
        Assert.Equal(GuardAction.Continue, calm.Action);
    }

    [Fact]
    public void FleePointIsAwayFromTheEnemyAndNeverTowardIt()
    {
        // Ennemi à l'est : on part vers l'ouest.
        var points = FleePlanner.Plan(Me, [Jakyl(6)]);
        Assert.NotEmpty(points);
        Assert.True(points[0].X < Me.X - 20);
        Assert.InRange(Math.Abs(points[0].Z - Me.Z), 0, 0.01);
        foreach (var p in points)
        {
            Assert.True(new ServerPosition(Me.X + 18, Me.Z).DistanceTo(p) >= new ServerPosition(Me.X + 18, Me.Z).DistanceTo(Me));
            Assert.InRange(Me.DistanceTo(p) / 3, DangerRules.MinStrideCells - 0.01, DangerRules.MaxStrideCells + 0.01);
        }
        // Deux ennemis, est et ouest : la fuite part au nord ou au sud.
        var two = FleePlanner.Plan(Me, [Jakyl(6, id: 1), Jakyl(-6, id: 2)]);
        Assert.NotEmpty(two);
        Assert.True(Math.Abs(two[0].Z - Me.Z) > Math.Abs(two[0].X - Me.X));
    }

    // 24/12 (fil « morts en série ») : poche de relief, falaise (marche de 20) à 3 cases tout autour ; « brèche » ouvre le nord.
    private static Func<int, int, (short Elevation, short Water)?> Pocket(bool breach) => (e, n) =>
    {
        var (x, y) = TripLegs.Center((e, n));
        var dx = x - Me.ScreenEast;
        var dy = y - Me.ScreenNorth;
        var r = Math.Sqrt(dx * dx + dy * dy);
        var wall = r is >= 2.5 and < 3.5 && !(breach && dy > 1.5 && Math.Abs(dx) < 1.5);
        return ((short)(wall ? 20 : 0), (short)0);
    };

    [Fact]
    public void FleeByFootPathLeavesAPocketThroughItsBreach()
    {
        var south = new EnemyInfo(7, "Jakyl", new ServerPosition(Me.X, Me.Z - 6 * 3)) { AggroCells = 6.7 };
        var p = FleePlanner.PathEscape(Me, [south], null, Pocket(breach: true));
        Assert.NotNull(p);
        // Atteint tout droit, sans escalade, et plus loin de l'ennemi qu'ici.
        Assert.Single(WalkRule.DryTargets(Me, [p!.Value], Pocket(breach: true)));
        Assert.True(p.Value.DistanceTo(south.Position) > Me.DistanceTo(south.Position) + 3);
        Assert.True(Me.ScreenDistanceTo(p.Value) <= FleePlanner.MaxPathClickCells + 0.01);
    }

    [Fact]
    public void FleeByFootPathStartsEvenWhenTheEnemyIsBitingMe()
    {
        // Relecture croisée du 24/12 : loup à 1,5 case (il mord). Avant : toutes les cases voisines à moins de 3 cases de lui,
        // aucun chemin, la fuite restait sur place. Maintenant : sortie par la brèche, en s'éloignant à chaque pas.
        var biting = new EnemyInfo(8, "Jakyl", new ServerPosition(Me.X, Me.Z - 1.5 * 3)) { AggroCells = 6.7, ChasingMe = true };
        var p = FleePlanner.PathEscape(Me, [biting], null, Pocket(breach: true));
        Assert.NotNull(p);
        Assert.Single(WalkRule.DryTargets(Me, [p!.Value], Pocket(breach: true)));
        Assert.True(p.Value.ScreenDistanceTo(biting.Position) >= Me.ScreenDistanceTo(biting.Position) + 2);
        Assert.True(p.Value.Z > Me.Z);
    }

    [Fact]
    public void FleeByFootPathStaysInAClosedPocketAndNeedsTerrainAndAnEnemy()
    {
        var east = Jakyl(6);
        // Poche fermée : au plus le fond de la poche, jamais au-delà de la falaise.
        if (FleePlanner.PathEscape(Me, [east], null, Pocket(breach: false)) is { } inside)
        {
            Assert.True(Me.ScreenDistanceTo(inside) < 2.5);
            Assert.True(inside.X < Me.X);
        }
        Assert.Null(FleePlanner.PathEscape(Me, [east], null, (_, _) => null));
        Assert.Null(FleePlanner.PathEscape(Me, [], null, Pocket(breach: true)));
    }

    [Fact]
    public void FleeByFootPathStillWorksJustUnderTheSafeDistance()
    {
        // Relecture PR 136 : à 19,5 cases, la case sûre (20) gagne moins de 2 cases ; le chemin existe quand même.
        var p = FleePlanner.PathEscape(Me, [Jakyl(19.5)], null, (_, _) => ((short)0, (short)0));
        Assert.NotNull(p);
        Assert.True(Jakyl(19.5).CellsFrom(p!.Value) > 19.5);
    }

    [Fact]
    public void FleeWithoutLocatedEnemyUsesTheHint()
    {
        var unknown = new EnemyInfo(9, "ennemi pas localisé", Me) { ChasingMe = true, PositionUnknown = true };
        Assert.Empty(FleePlanner.Plan(Me, [unknown]));
        var tree = new ServerPosition(Me.X, Me.Z + 6);
        var points = FleePlanner.Plan(Me, [unknown], tree);
        Assert.NotEmpty(points);
        Assert.True(points[0].Z < Me.Z);
    }

    [Fact]
    public void DangerZonesKeepTreesAwayForTwoHours()
    {
        var zones = new DangerZones();
        zones.Add(Me, T0, "fuite");
        Assert.False(zones.IsSafe(new ServerPosition(Me.X + 30 * 3, Me.Z), T0));
        Assert.True(zones.IsSafe(new ServerPosition(Me.X + 45 * 3, Me.Z), T0));
        Assert.True(zones.IsSafe(Me, T0 + TimeSpan.FromHours(2.1)));
    }

    [Fact]
    public void TreeNearAnEnemyIsRefused()
    {
        var s = Snap(Jakyl(30));
        Assert.False(DangerWatch.TreeIsSafe(s, new ServerPosition(Me.X + 20 * 3, Me.Z)));
        Assert.True(DangerWatch.TreeIsSafe(s, new ServerPosition(Me.X - 5 * 3, Me.Z)));
        Assert.True(DangerWatch.TreeIsSafe(new PlayerSnapshot(), Me));
    }

    // --- Le module en marche, avec horloge et monde factices. ---

    private sealed class FakeDanger(FakeClock clock) : IDangerSkills
    {
        public List<(ServerPosition Point, bool Sprint)> Flees { get; } = [];
        public int GetUps;
        public int SignOuts;
        public Func<SkillResult> SignOut { get; set; } = () => SkillResult.Ok();
        public Func<ServerPosition, SkillResult> Flee { get; set; } = _ => SkillResult.Ok();
        public Action? OnFlee { get; set; }
        public Func<SkillResult> GetUp { get; set; } = () => SkillResult.Ok();
        public Action? OnGetUp { get; set; }

        public Task<SkillResult> FleeTowardAsync(ServerPosition point, bool sprint, CancellationToken token)
        {
            Flees.Add((point, sprint));
            var r = Flee(point);
            if (r.IsOk)
            {
                OnFlee?.Invoke();
            }
            return Task.FromResult(r);
        }

        public Task<SkillResult> GetUpAsync(CancellationToken token)
        {
            GetUps++;
            var r = GetUp();
            if (r.IsOk)
            {
                OnGetUp?.Invoke();
            }
            return Task.FromResult(r);
        }

        public Task<SkillResult> SignOutViaMenuAsync(CancellationToken token)
        {
            SignOuts++;
            return Task.FromResult(SignOut());
        }

        public async Task WaitAsync(TimeSpan duration, CancellationToken token)
        {
            token.ThrowIfCancellationRequested();
            clock.Advance(duration);
            await Task.Yield();
        }
    }

    private static (FakeWorld World, FakeDanger Skills, DangerHandler Handler, ListLog Log) Make(PlayerSnapshot start, DeathCounter? deaths = null)
    {
        var clock = new FakeClock();
        var world = new FakeWorld(clock) { Snapshot = start };
        var skills = new FakeDanger(clock);
        var log = new ListLog();
        return (world, skills, new DangerHandler(world, skills, log, deaths ?? new DeathCounter(), new DangerZones()), log);
    }

    [Fact]
    public async Task SuccessfulFlightEndsSafeAndRemembersTheZone()
    {
        var (world, skills, handler, _) = Make(Snap(Jakyl(6, chasing: true)));
        // Le premier ordre de fuite suffit : 3 s plus tard le Jakyl abandonne et le joueur est loin.
        skills.OnFlee = () => world.Clock.At(TimeSpan.FromSeconds(3), () => world.Snapshot = Snap() with { Position = new ServerPosition(Me.X - 60, Me.Z) });
        var outcome = await handler.HandleAsync(CancellationToken.None);
        Assert.True(outcome.IsSafe);
        Assert.False(outcome.Died);
        Assert.True(skills.Flees[0].Point.X < Me.X);
        Assert.True(skills.Flees[0].Sprint);
        Assert.Equal(0, skills.SignOuts);
        Assert.False(handler.Zones.IsSafe(Me, world.Now));
    }

    // 26/12 : ennemi sur une butte sans chemin d'après le relief (EnemyReach), mais la vie a baissé : le relief n'est plus cru, on fuit.
    [Fact]
    public async Task AFlightStartedByLostHealthDoesNotTrustTheGround()
    {
        var foe = Jakyl(6) with { MaxStep = 6 };
        var (world, skills, handler, _) = Make(Snap(foe) with { Health = 90 });
        world.Terrain = (e, _) => e >= 1003 ? ((short)20, (short)20) : ((short)0, (short)0);
        Assert.False(EnemyReach.Now(world)(foe, Me));
        skills.OnFlee = () => world.Snapshot = Snap() with { Position = new ServerPosition(Me.X - 60, Me.Z) };
        var outcome = await handler.HandleAsync(CancellationToken.None);
        Assert.True(outcome.IsSafe);
        Assert.NotEmpty(skills.Flees);
    }

    [Fact]
    public async Task ChaseLongerThanTwentySecondsSignsOut()
    {
        var (world, skills, handler, _) = Make(Snap(Jakyl(6, chasing: true)));
        var outcome = await handler.HandleAsync(CancellationToken.None);
        Assert.Equal(DangerResult.Arret, outcome.Result);
        Assert.True(outcome.SignedOut);
        Assert.Equal(1, skills.SignOuts);
        Assert.Contains("poursuivi", outcome.Reason);
    }

    // Relecture du 23/12 : la déconnexion n'est pas faite dans l'application. Le bot s'arrêtait alors à côté de l'ennemi.
    [Fact]
    public async Task ImpossibleSignOutKeepsFleeingUntilSafe()
    {
        var (world, skills, handler, _) = Make(Snap(Jakyl(6, chasing: true)));
        skills.SignOut = () => SkillResult.Failed("bouton pas repéré", canRetry: false);
        world.Clock.At(TimeSpan.FromSeconds(60), () => world.Snapshot = Snap());
        var outcome = await handler.HandleAsync(CancellationToken.None);
        Assert.True(outcome.IsSafe, outcome.Reason);
        Assert.Equal(1, skills.SignOuts);
        Assert.True(skills.Flees.Count > 40);
    }

    [Fact]
    public async Task ImpossibleSignOutStillStopsAfterFiveMinutes()
    {
        var (world, skills, handler, _) = Make(Snap(Jakyl(6, chasing: true)));
        skills.SignOut = () => SkillResult.Failed("bouton pas repéré", canRetry: false);
        var t0 = world.Now;
        var outcome = await handler.HandleAsync(CancellationToken.None);
        Assert.Equal(DangerResult.Arret, outcome.Result);
        Assert.False(outcome.SignedOut);
        Assert.Contains("bouton pas repéré", outcome.Reason);
        Assert.InRange((world.Now - t0).TotalMinutes, 5, 5.2);
    }

    // Serveur en panne pendant la fuite : aucun clic (ils seraient refusés), puis la fuite reprend.
    [Fact]
    public async Task ServerOutageDuringTheFlightClicksNothing()
    {
        var (world, skills, handler, _) = Make(Snap(Jakyl(6, chasing: true)));
        skills.SignOut = () => SkillResult.Failed("bouton pas repéré", canRetry: false);
        string? trouble = "muet";
        world.TroubleAt = _ => trouble;
        world.Clock.At(TimeSpan.FromSeconds(40), () =>
        {
            Assert.Empty(skills.Flees);
            trouble = null;
        });
        world.Clock.At(TimeSpan.FromSeconds(50), () => world.Snapshot = Snap());
        var outcome = await handler.HandleAsync(CancellationToken.None);
        Assert.True(outcome.IsSafe, outcome.Reason);
        Assert.NotEmpty(skills.Flees);
    }

    // Mur derrière le personnage : essais longs (3 s) et ratés, ou riposte du jeu sans avancer ; les autres angles viennent quand même.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ABlockedDirectionIsNotRetriedForever(bool retaliates)
    {
        var (world, skills, handler, _) = Make(Snap(Jakyl(6, chasing: true)));
        skills.Flee = _ =>
        {
            world.Clock.Advance(TimeSpan.FromSeconds(3));
            if (skills.Flees.Count == 4)
            {
                world.Snapshot = Snap() with { Position = new ServerPosition(Me.X - 60, Me.Z) };
                return SkillResult.Ok();
            }
            return retaliates ? SkillResult.Ok() : SkillResult.Failed("le personnage n'a pas bougé", canRetry: true);
        };
        var outcome = await handler.HandleAsync(CancellationToken.None);
        Assert.True(outcome.IsSafe, outcome.Reason);
        Assert.Equal(4, skills.Flees.Select(f => f.Point).Distinct().Count());
    }

    // Le pas suivant est demandé pendant que le personnage marche encore : pas d'arrêt entre deux pas.
    [Fact]
    public async Task NextStepIsOrderedWhileStillWalking()
    {
        var (world, skills, handler, _) = Make(Snap(Jakyl(6, chasing: true)) with { Destination = new ServerPosition(Me.X - 18, Me.Z) });
        world.Clock.At(TimeSpan.FromSeconds(5), () => world.Snapshot = Snap());
        var outcome = await handler.HandleAsync(CancellationToken.None);
        Assert.True(outcome.IsSafe, outcome.Reason);
        Assert.InRange(skills.Flees.Count, 4, 6);
    }

    [Theory]
    [InlineData(6, 0, false)]
    [InlineData(6, 2.5, false)]
    [InlineData(6, 3.1, true)]
    [InlineData(3, 0, false)]
    [InlineData(3, 1.6, true)]
    public void FleeStepIsSpentThreeCasesBeforeItsEnd(double step, double walked, bool spent) =>
        Assert.Equal(spent, WalkRule.FleeStepSpent(Me, new ServerPosition(Me.X + step * 3, Me.Z), new ServerPosition(Me.X + walked * 3, Me.Z)));

    // Relecture du 24/12 : la marche rend la main avant la fin du pas (FleeStepSpent), donc « en marche » ; la visée refusait alors
    // chaque clic suivant. Une fuite vise en marchant ; une marche ordinaire attend l'arrêt (premier pas raté de l'essai du 24/12).
    [Fact]
    public void TheNextFleeStepIsAimedWhileWalking()
    {
        var goal = new ServerPosition(Me.X + 30, Me.Z);
        var s = new PlayerSnapshot { Position = new ServerPosition(Me.X + 22, Me.Z), Destination = new ServerPosition(Me.X + 25, Me.Z) };
        Assert.True(WalkRule.FleeStepSpent(Me, goal, s.Position!.Value));
        Assert.True(s.Walking);
        Assert.True(WalkRule.MayAim(s.Walking, standing: false, fleeing: true));
        Assert.False(WalkRule.MayAim(s.Walking, standing: false, fleeing: false));
        Assert.True(WalkRule.MayAim(s.Walking, standing: true, fleeing: false));
        Assert.True(WalkRule.MayAim(false, standing: false, fleeing: false));
    }

    // Le chemin tourne entre la lecture de la direction et W : la visée est refaite.
    [Fact]
    public void ATurnDuringTheAimIsSeen()
    {
        ServerPosition a = new(100, 100), b = new(104, 100);
        var read = new MoveSegment(a, b);
        Assert.False(WalkRule.Turned(read, read));
        Assert.False(WalkRule.Turned(read, new MoveSegment(b, new ServerPosition(108, 100))));
        Assert.True(WalkRule.Turned(read, new MoveSegment(b, new ServerPosition(107, 103))));
        Assert.True(WalkRule.Turned(read, new MoveSegment(b, a)));
        Assert.False(WalkRule.Turned(null, read));
    }

    // Le survol n'est sauté que pour une fuite, si le clic gauche ne fait que marcher.
    [Theory]
    [InlineData(true, true, true)]
    [InlineData(false, true, false)]
    [InlineData(true, false, false)]
    public void HoverIsSkippedOnlyWhenFleeing(bool fleeing, bool walkOnly, bool skipped) =>
        Assert.Equal(skipped, WalkRule.SkipHover(fleeing, walkOnly));

    // Essai du 26/12 (v0.5.31) : plateau de Riverwood (relief lu ce soir-là), Alpha Jakyl au repos sur la butte à l'est, falaise et eau à
    // l'ouest. Le bot tournait 68 s à la pointe. Maintenant : chaque pas rapproche de la même case sûre, en peu de clics.
    [Theory]
    [InlineData(6804, 9391)]
    [InlineData(6805, 9390)]
    [InlineData(6800, 9394)]
    [InlineData(6800, 9392)]
    public void FleeFromTheRestingJakylOfRiverwoodDoesNotGoRoundInCircles(double east, double north)
    {
        var cell = Riverwood();
        var jakyl = new EnemyInfo(1, "Alpha Jakyl", new ServerPosition(6813 * 3, 9394 * 3)) { AggroCells = 6.7 };
        var me = new ServerPosition(east * 3, north * 3);
        var seen = new List<ServerPosition> { me };
        for (var clicks = 0; jakyl.CellsFrom(me) <= DangerRules.SafeCells && clicks < 8; clicks++)
        {
            var next = FleePlanner.PathEscape(me, [jakyl], null, cell);
            Assert.NotNull(next);
            me = next!.Value;
            Assert.True(jakyl.CellsFrom(me) > jakyl.AggroCells + 0.5);
            Assert.DoesNotContain(seen, p => p.ScreenDistanceTo(me) < 0.5);
            seen.Add(me);
        }
        Assert.True(jakyl.CellsFrom(me) > DangerRules.SafeCells, string.Join(" -> ", seen.Select(p => p.ScreenText)));
        Assert.True(seen.Count <= 6);
    }

    // Hauteurs des lignes N 9412 à N 9372, à partir de E 6780 (« ~ » : eau profonde).
    private static Func<int, int, (short Elevation, short Water)?> Riverwood()
    {
        var rows = File.ReadAllLines(Path.Combine(AppContext.BaseDirectory, "Engine", "riverwood-26-12.txt"))
            .ToDictionary(l => int.Parse(l.Split(':')[0]), l => l.Split(':')[1].Split(' ', StringSplitOptions.RemoveEmptyEntries));
        return (e, n) => rows.TryGetValue(n, out var r) && e >= 6780 && e - 6780 < r.Length
            ? r[e - 6780] == "~" ? ((short)100, (short)120) : (short.Parse(r[e - 6780]), (short)0)
            : null;
    }

    [Theory]
    [InlineData(3, false)]
    [InlineData(4, true)]
    [InlineData(6, true)]
    [InlineData(7, false)]
    public void ShortLegsTryTheGroundClickBeforeTheMap(double cases, bool ground) => Assert.Equal(ground, WalkRule.GroundLegFirst(cases));

    // Le serveur ne donne que le début du pas en cours : la place vraie se calcule avec sa durée.
    [Fact]
    public void PositionDuringAStepIsComputedFromItsDuration()
    {
        var at = DateTimeOffset.FromUnixTimeMilliseconds(1_000_000);
        var s = new PlayerSnapshot
        {
            Position = new ServerPosition(100, 200),
            Destination = new ServerPosition(104, 198),
            Action = new ActionInfo("PlayerMove", at.ToUnixTimeMilliseconds(), 1000, null, null),
        };
        Assert.Equal(new ServerPosition(102, 199), s.PositionAt(at.AddMilliseconds(500)));
        Assert.Equal(s.Destination, s.PositionAt(at.AddSeconds(3)));
        Assert.Equal(s.Position, s.PositionAt(at.AddSeconds(-1)));
        // Autre action, durée pas lue ou arrêté : la position lue.
        Assert.Equal(s.Position, (s with { Action = s.Action! with { Type = "Extract" } }).PositionAt(at.AddMilliseconds(500)));
        Assert.Equal(s.Position, (s with { Action = s.Action! with { DurationMs = 0 } }).PositionAt(at.AddMilliseconds(500)));
        Assert.Equal(s.Position, (s with { Destination = s.Position }).PositionAt(at.AddMilliseconds(500)));
    }

    [Fact]
    public async Task HealthFallingUnderHalfDuringTheFlightSignsOut()
    {
        var (world, skills, handler, _) = Make(Snap(Jakyl(4, chasing: true)) with { Health = 60 });
        skills.OnFlee = () => world.Clock.At(TimeSpan.FromSeconds(1), () => world.Snapshot = Snap(Jakyl(4, chasing: true)) with { Health = 40 });
        var outcome = await handler.HandleAsync(CancellationToken.None);
        Assert.True(outcome.SignedOut);
        Assert.Contains("50 %", outcome.Reason);
        Assert.Equal(1, skills.SignOuts);
    }

    [Fact]
    public async Task LowHealthAtTheStartStillFleesFirst()
    {
        // Vie déjà basse (38) mais qui ne baisse plus : on fuit, pas de déconnexion tout de suite (simulateur, 21/12).
        var (world, skills, handler, _) = Make(Snap(Jakyl(6, chasing: true)) with { Health = 38 });
        skills.OnFlee = () => world.Clock.At(TimeSpan.FromSeconds(3), () => world.Snapshot = Snap() with { Health = 38 });
        var outcome = await handler.HandleAsync(CancellationToken.None);
        Assert.True(outcome.IsSafe);
        Assert.NotEmpty(skills.Flees);
        Assert.Equal(0, skills.SignOuts);
    }

    [Fact]
    public async Task BlockedFlightTriesOtherDirections()
    {
        var (world, skills, handler, _) = Make(Snap(Jakyl(6, chasing: true)));
        var calls = 0;
        skills.Flee = _ => ++calls <= 2 ? SkillResult.Failed("point hors de l'écran", canRetry: true) : SkillResult.Ok();
        skills.OnFlee = () => world.Clock.At(TimeSpan.FromSeconds(2), () => world.Snapshot = Snap());
        var outcome = await handler.HandleAsync(CancellationToken.None);
        Assert.True(outcome.IsSafe);
        Assert.True(skills.Flees.Count >= 3);
    }

    [Fact]
    public async Task DeathGetsUpNeverGoHomeThenFlees()
    {
        var down = Snap(Jakyl(3)) with { Health = 0, Action = new ActionInfo("Death", 0, 15000, null, null) };
        var (world, skills, handler, _) = Make(down);
        // Get Up : vie 10, Inner Light 30 s, l'ennemi est parti plus loin.
        skills.OnGetUp = () => world.Snapshot = Snap(Jakyl(40)) with
        {
            Health = 10,
            Buffs = [new ActiveBuffInfo(DangerRules.InnerLightBuff, world.Now.ToUnixTimeSeconds(), 30)],
        };
        var outcome = await handler.HandleAsync(CancellationToken.None);
        Assert.True(outcome.IsSafe);
        Assert.True(outcome.Died);
        Assert.Equal(1, skills.GetUps);
        Assert.Equal(1, handler.Deaths.Count);
        Assert.Equal(0, skills.SignOuts);
    }

    [Fact]
    public async Task FifthDeathStopsTheBot()
    {
        var deaths = new DeathCounter();
        for (var i = 0; i < 4; i++)
        {
            deaths.Add(T0);
        }
        var (_, skills, handler, _) = Make(Snap() with { Health = 0 }, deaths);
        var outcome = await handler.HandleAsync(CancellationToken.None);
        Assert.Equal(DangerResult.Arret, outcome.Result);
        Assert.Contains("5 morts", outcome.Reason);
        Assert.Equal(0, skills.GetUps);
    }

    [Fact]
    public async Task GetUpNeverProvedStopsWithAMessage()
    {
        var (_, skills, handler, _) = Make(Snap() with { Health = 0 });
        skills.GetUp = () => SkillResult.Failed("« Get Up » pas reconnu", canRetry: true);
        var outcome = await handler.HandleAsync(CancellationToken.None);
        Assert.Equal(DangerResult.Arret, outcome.Result);
        Assert.Contains("Go Home", outcome.Reason);
        Assert.True(skills.GetUps >= 2);
    }

    [Fact]
    public async Task CancelStopsTheFlight()
    {
        var (_, _, handler, _) = Make(Snap(Jakyl(6, chasing: true)));
        using var cts = new CancellationTokenSource();
        cts.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => handler.HandleAsync(cts.Token));
    }

    // --- Lecture du serveur (tables JSON comme le serveur les envoie). ---

    [Fact]
    public void EnemiesAreReadFromServerTables()
    {
        var cache = new TableCache();
        const ulong me = 100;
        Insert(cache, "mobile_entity_state", new { entity_id = me, location_x = 3_000_000, location_z = 3_000_000 });
        Insert(cache, "mobile_entity_state", new { entity_id = 7UL, location_x = 3_018_000, location_z = 3_000_000 });
        Insert(cache, "mobile_entity_state", new { entity_id = 8UL, location_x = 3_006_000, location_z = 3_000_000 });
        Insert(cache, "enemy_state", new { entity_id = 7UL, enemy_type = new object[] { 17, Array.Empty<object>() } });
        Insert(cache, "enemy_state", new { entity_id = 8UL, enemy_type = new object[] { 2, Array.Empty<object>() } });
        Insert(cache, "enemy_desc", new { enemy_type = 17, name = "Jakyl", daytime_aggro_range = 15, nighttime_aggro_range = 20, daytime_detect_range = 30, nighttime_detect_range = 40, attack_level = 5, huntable = false });
        Insert(cache, "threat_state", new { entity_id = 50UL, owner_entity_id = 7UL, target_entity_id = me, threat = 0.0 });
        Insert(cache, "target_state", new { entity_id = 7UL, target_entity_id = me });
        var list = Enemies.Read(cache, me)!;
        var jakyl = list.Single(e => e.EntityId == 7);
        Assert.True(jakyl.Aggressive);
        Assert.True(jakyl.ChasingMe);
        Assert.True(jakyl.NoticedMe);
        Assert.Equal(20 / 3.0, jakyl.AggroCells, 3);
        Assert.Equal(6, jakyl.CellsFrom(new ServerPosition(3000, 3000)), 3);
        // Oiseau (type 2) sans description : gibier, pas agressif.
        Assert.False(list.Single(e => e.EntityId == 8).Aggressive);
    }

    [Fact]
    public void NoEnemyTablesMeansNotRead()
    {
        Assert.Null(Enemies.Read(new TableCache(), 1));
    }

    [Fact]
    public void QueriesAskOnlyForReading()
    {
        var q = Enemies.Queries(100, Area.Around(3000, 3000, 30));
        Assert.All(q, s => Assert.StartsWith("SELECT", s));
        Assert.Contains(q, s => s.Contains("threat_state WHERE target_entity_id = 100"));
    }

    [Fact]
    public void ClimateDropWithEnemiesReadIsNotFlight()
    {
        // Ennemis lus, aucun agressif proche : vie qui baisse = froid ou chaleur, pas une fuite.
        Assert.Equal(DangerLevel.Calme, DangerWatch.Assess(Snap(Jakyl(40)) with { Health = 90 }, T0, healthBefore: 100).Level);
        // Ennemis pas lus : prudence, on fuit.
        Assert.Equal(DangerLevel.Fuite, DangerWatch.Assess(Snap() with { Health = 90, NearbyEnemies = null }, T0, healthBefore: 100).Level);
    }

    [Fact]
    public async Task UnlocatedChaserStillFlees()
    {
        var unknown = new EnemyInfo(9, "ennemi pas localisé", Me) { ChasingMe = true, PositionUnknown = true };
        var (world, skills, handler, _) = Make(Snap(unknown) with { LastMove = new MoveSegment(new ServerPosition(Me.X - 6, Me.Z), Me) });
        skills.OnFlee = () => world.Clock.At(TimeSpan.FromSeconds(2), () => world.Snapshot = Snap());
        var outcome = await handler.HandleAsync(CancellationToken.None);
        Assert.True(outcome.IsSafe);
        Assert.NotEmpty(skills.Flees);
        // Demi-tour : le dernier pas venait de l'ouest, la fuite repart vers l'ouest.
        Assert.True(skills.Flees[0].Point.X < Me.X);
        Assert.Equal(0, skills.SignOuts);
    }

    [Fact]
    public async Task EnemyThatNeverLeavesEndsInSignOutNotForever()
    {
        // Agressif immobile à 12 cases (hors portée d'attaque), points de fuite tous refusés : pas de boucle sans fin.
        var (_, skills, handler, _) = Make(Snap(Jakyl(12)));
        skills.Flee = _ => SkillResult.Failed("hors de l'écran", canRetry: true);
        var outcome = await handler.HandleAsync(CancellationToken.None);
        Assert.True(outcome.SignedOut);
    }

    [Fact]
    public async Task NullSnapshotEndsInSignOutNotForever()
    {
        var (world, skills, handler, _) = Make(Snap());
        world.Snapshot = null;
        var outcome = await handler.HandleAsync(CancellationToken.None);
        Assert.Equal(DangerResult.Arret, outcome.Result);
        Assert.Equal(1, skills.SignOuts);
    }

    [Fact]
    public void DescriptionsAreFoundWhateverTheEnumAndNumberFormat()
    {
        var cache = new TableCache();
        const ulong me = 100;
        Insert(cache, "mobile_entity_state", new { entity_id = me, location_x = 3_000_000, location_z = 3_000_000 });
        Insert(cache, "mobile_entity_state", new { entity_id = 8UL, location_x = 3_006_000, location_z = 3_000_000 });
        Insert(cache, "enemy_state", new { entity_id = 8UL, enemy_type = new object[] { 99, Array.Empty<object>() } });
        Insert(cache, "enemy_desc", new { enemy_type = new object[] { 99, Array.Empty<object>() }, name = "Nouveau", daytime_aggro_range = 15.0, nighttime_aggro_range = 18.0, daytime_detect_range = 30.0, nighttime_detect_range = 40.0, attack_level = 5.0, huntable = false });
        var e = Enemies.Read(cache, me)!.Single();
        Assert.Equal("Nouveau", e.Name);
        Assert.True(e.Aggressive);
        Assert.Equal(6, e.AggroCells, 3);
    }

    [Fact]
    public void GuardsIgnoreClimateDropWhenEnemiesAreRead()
    {
        var g = new Guards();
        GuardInput At(double s, double h, PlayerSnapshot snap) => new() { Now = T0.AddSeconds(s), Health = h, Satiation = 50, Danger = DangerWatch.Assess(snap, T0) };
        Assert.Equal(GuardAction.Continue, g.Evaluate(At(0, 100, Snap(Jakyl(40)))).Action);
        Assert.Equal(GuardAction.Continue, g.Evaluate(At(1, 90, Snap(Jakyl(40)))).Action);
        // Un ennemi à 12 cases : la baisse suivante est une attaque.
        var v = g.Evaluate(At(2, 80, Snap(Jakyl(12))));
        Assert.Equal(GuardAction.Stop, v.Action);
        Assert.Equal(StopKind.Attaque, v.End!.Kind);
        // Ennemis pas lus : prudence, comme avant.
        var g2 = new Guards();
        g2.Evaluate(At(0, 100, Snap() with { NearbyEnemies = null }));
        Assert.Equal(GuardAction.Stop, g2.Evaluate(At(1, 90, Snap() with { NearbyEnemies = null })).Action);
    }

    // --- Abri après une fuite (DangerRecovery), dans le vrai moteur de tâches. ---

    private sealed class BothSkills(FakeClock clock) : ISkills, IDangerSkills
    {
        public List<ServerPosition> Flees { get; } = [];
        public Action? OnFlee { get; set; }
        public int SignOuts;

        public Task<SkillResult> WalkNearAsync(NearbyResource resource, CancellationToken token) => Task.FromResult(SkillResult.Ok());
        public Task<SkillResult> FirstHitAsync(NearbyResource resource, CancellationToken token) => Task.FromResult(SkillResult.Ok());

        public Task<SkillResult> FleeTowardAsync(ServerPosition point, bool sprint, CancellationToken token)
        {
            Flees.Add(point);
            OnFlee?.Invoke();
            return Task.FromResult(SkillResult.Ok());
        }

        public Task<SkillResult> GetUpAsync(CancellationToken token) => Task.FromResult(SkillResult.Ok());

        public Task<SkillResult> SignOutViaMenuAsync(CancellationToken token)
        {
            SignOuts++;
            return Task.FromResult(SkillResult.Ok());
        }

        public async Task WaitAsync(TimeSpan duration, CancellationToken token)
        {
            token.ThrowIfCancellationRequested();
            clock.Advance(duration);
            await Task.Yield();
        }
    }

    private static async Task<(TaskEnd? End, TimeSpan Took, ListLog Log, BothSkills Skills)> RecoverWith(Action<FakeWorld, BothSkills> script, PlayerSnapshot start)
    {
        DangerRecovery.ResetMemory();
        var clock = new FakeClock();
        var world = new FakeWorld(clock) { Snapshot = start };
        var skills = new BothSkills(clock);
        var log = new ListLog();
        var runner = new TaskRunner(world, skills, new FakeGate(), log);
        script(world, skills);
        TaskEnd? result = null;
        var t0 = clock.Now;
        TimeSpan took = default;
        Assert.Null(runner.Start(new ScriptTask("danger", async ctx =>
        {
            result = await DangerRecovery.RecoverAsync(ctx, new TaskEnd(StopKind.Attaque, "danger"), Me);
            took = ctx.Now - t0;
            return TaskEnd.Finished("fini");
        })));
        await runner.Completion.WaitAsync(TimeSpan.FromSeconds(10));
        return (result, took, log, skills);
    }

    [Fact]
    public async Task AfterAFlightTheBotWaitsUntilTheCartIsClear()
    {
        var far = new ServerPosition(Me.X - 75, Me.Z);
        // Après la fuite : loin (25 cases), mais l'ennemi reste 4 min près du point de retour, puis s'en va.
        var (end, took, log, skills) = await RecoverWith((world, sk) => sk.OnFlee = () => world.Clock.At(TimeSpan.FromSeconds(3), () =>
        {
            world.Snapshot = Snap(Jakyl(3)) with { Position = far };
            world.Clock.At(TimeSpan.FromMinutes(4), () => world.Snapshot = Snap() with { Position = far });
        }), Snap(Jakyl(6, chasing: true)));
        Assert.Null(end);
        Assert.InRange(took.TotalMinutes, 4, 5);
        Assert.True(log.Has(LogLevel.Info, "Attente à l'abri"));
        Assert.Equal(0, skills.SignOuts);
    }

    [Fact]
    public async Task ShelterGivesUpAfterFifteenMinutesWithoutStopping()
    {
        var far = new ServerPosition(Me.X - 75, Me.Z);
        var (end, took, log, _) = await RecoverWith((world, sk) => sk.OnFlee = () =>
            world.Clock.At(TimeSpan.FromSeconds(3), () => world.Snapshot = Snap(Jakyl(3)) with { Position = far }), Snap(Jakyl(6, chasing: true)));
        Assert.Null(end);
        Assert.InRange(took.TotalMinutes, 15, 16);
        Assert.True(log.Has(LogLevel.Alerte, "reprise quand même"));
    }

    // Corsés toutes dur 74016 (v0.5.29) : liaison du serveur coupée pendant l'abri, ennemi « encore là » dans un instantané
    // figé : le bot restait 15 min aveugle à l'abri. Après 20 s de panne, l'abri rend la main aux gardes (panne puis relance).
    [Fact]
    public async Task ShelterHandsOverToTheServerOutageAfterTwentySeconds()
    {
        var far = new ServerPosition(Me.X - 75, Me.Z);
        var (end, took, log, _) = await RecoverWith((world, sk) =>
        {
            var cut = world.Clock.Now.AddMinutes(2);
            world.TroubleAt = t => t >= cut ? "lecteur arrêté : liaison terminée" : null;
            sk.OnFlee = () => world.Clock.At(TimeSpan.FromSeconds(3), () => world.Snapshot = Snap(Jakyl(3)) with { Position = far });
        }, Snap(Jakyl(6, chasing: true)));
        Assert.Null(end);
        Assert.InRange(took.TotalMinutes, 2.3, 2.5);
        Assert.True(log.Has(LogLevel.Info, "Attente à l'abri arrêtée : serveur en panne"));
        Assert.False(log.Has(LogLevel.Alerte, "reprise quand même"));
    }

    [Fact]
    public async Task AShortServerHiccupDoesNotEndTheShelter()
    {
        var far = new ServerPosition(Me.X - 75, Me.Z);
        var (end, took, log, _) = await RecoverWith((world, sk) =>
        {
            var cut = world.Clock.Now.AddMinutes(2);
            world.TroubleAt = t => t >= cut && t < cut.AddSeconds(10) ? "lecture du serveur en retard" : null;
            sk.OnFlee = () => world.Clock.At(TimeSpan.FromSeconds(3), () => world.Snapshot = Snap(Jakyl(3)) with { Position = far });
        }, Snap(Jakyl(6, chasing: true)));
        Assert.Null(end);
        Assert.InRange(took.TotalMinutes, 15, 16);
        Assert.False(log.Has(LogLevel.Info, "Attente à l'abri arrêtée"));
    }

    [Fact]
    public async Task ShelterWaitsForHealthToComeBack()
    {
        var far = new ServerPosition(Me.X - 75, Me.Z);
        var (end, took, _, _) = await RecoverWith((world, sk) => sk.OnFlee = () => world.Clock.At(TimeSpan.FromSeconds(3), () =>
        {
            world.Snapshot = Snap() with { Position = far, Health = 30 };
            world.Clock.At(TimeSpan.FromMinutes(2), () => world.Snapshot = Snap() with { Position = far, Health = 60 });
        }), Snap(Jakyl(6, chasing: true)) with { Health = 30 });
        Assert.Null(end);
        Assert.InRange(took.TotalMinutes, 2, 3);
    }

    [Fact]
    public async Task TenFlightsInAnHourStopButSpreadFlightsDoNot()
    {
        DangerRecovery.ResetMemory();
        var clock = new FakeClock();
        var world = new FakeWorld(clock) { Snapshot = Snap(Jakyl(6, chasing: true)) };
        var skills = new BothSkills(clock);
        skills.OnFlee = () => clock.At(TimeSpan.FromSeconds(2), () => world.Snapshot = Snap());
        var runner = new TaskRunner(world, skills, new FakeGate(), new ListLog());
        var ends = new List<TaskEnd?>();
        Assert.Null(runner.Start(new ScriptTask("danger", async ctx =>
        {
            for (var i = 0; i < 12; i++)
            {
                world.Snapshot = Snap(Jakyl(6, chasing: true));
                ends.Add(await DangerRecovery.RecoverAsync(ctx, new TaskEnd(StopKind.Attaque, "danger"), Me));
                // 10 min entre deux attaques : jamais 10 en une heure.
                await ctx.Skills.WaitAsync(TimeSpan.FromMinutes(10), ctx.Token);
            }
            for (var i = 0; i < 10; i++)
            {
                world.Snapshot = Snap(Jakyl(6, chasing: true));
                ends.Add(await DangerRecovery.RecoverAsync(ctx, new TaskEnd(StopKind.Attaque, "danger"), Me));
            }
            return TaskEnd.Finished("fini");
        })));
        await runner.Completion.WaitAsync(TimeSpan.FromSeconds(10));
        Assert.All(ends.Take(12), Assert.Null);
        Assert.NotNull(ends[^1]);
        Assert.Contains("moins d'une heure", ends[^1]!.Reason);
    }

    private static void Insert(TableCache cache, string table, object row) =>
        cache.Apply(new TableChange(table, [Row.Parse(JsonSerializer.Serialize(row), null)], []));

    // Simulateur 22/12 : « Get Up » a marché, mais le serveur en retard le montre après le délai de preuve ; le bouton n'est plus là.
    [Fact]
    public async Task GetUpProvedLateByTheServerIsNotAFailure()
    {
        var (world, skills, handler, _) = Make(Snap() with { Health = 0 });
        skills.GetUp = () =>
        {
            if (skills.GetUps == 1)
            {
                return SkillResult.Ok();
            }
            world.Snapshot = Snap() with { Health = 10 };
            return SkillResult.Failed("pas à terre", canRetry: false);
        };
        var outcome = await handler.HandleAsync(CancellationToken.None);
        Assert.True(outcome.IsSafe, outcome.Reason);
        Assert.Equal(2, skills.GetUps);
    }

    // Simulateur 22/12 : premier angle refusé (eau) : la fuite prend l'angle suivant.
    [Fact]
    public async Task ARefusedFleeAngleGivesTheNextOne()
    {
        var (world, skills, handler, _) = Make(Snap(Jakyl(6, chasing: true)));
        ServerPosition? refused = null;
        skills.Flee = p => (refused ??= p) == p ? SkillResult.Failed("nage ou escalade sur le chemin", canRetry: true) : SkillResult.Ok();
        skills.OnFlee = () => world.Snapshot = Snap();
        var outcome = await handler.HandleAsync(CancellationToken.None);
        Assert.True(outcome.IsSafe, outcome.Reason);
        Assert.True(skills.Flees.Count >= 2);
        Assert.NotEqual(skills.Flees[0].Point, skills.Flees[1].Point);
    }
}
