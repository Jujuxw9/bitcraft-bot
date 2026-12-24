using System.Collections.Concurrent;
using BitcraftBot.Engine;
using BitcraftBot.Perception.Screen;
using BitcraftBot.Server.Aim;
using BitcraftBot.Server.World;

namespace BitcraftBot.Tests.EngineTests;

// E-011 : récolter la pierre avec la boucle du bois. Le bois reste le choix par défaut et ne change pas.
public class EngineStoneTests
{
    private const int Chunk = 2002;
    private static readonly HarvestOptions Stone = new(Kind: HarvestKind.Pierre);

    private static ServerPosition At(double east, double north) => new(east * 3, north * 3);

    private static NearbyResource Rock(ulong id, double east, double north, int resource = 46)
    {
        var rock = WildRocks.Allowed[resource];
        return new(id, resource, rock.Name, rock.Tier, rock.Tag, At(east, north), 0) { Health = 100, MaxHealth = 100 };
    }

    private static NearbyResource Tree(ulong id, double east, double north) =>
        new(id, 27, "Mature Spruce Tree", 2, "Tree", At(east, north), 0) { Health = 100, MaxHealth = 100 };

    private static NearbyResource Planted(ulong id, double east, double north) =>
        new(id, 1012008, "Fully Grown Birch Tree", 2, "Tree", At(east, north), 0) { Health = 100, MaxHealth = 100 };

    private static CartInfo Cart(int used, int total) => new(77, At(101, 100), false, used, total, total - used)
    {
        Slots = Enumerable.Range(0, total).Select(i => i < used ? new CargoSlot(Chunk, 1, 1) : new CargoSlot(null, 0, 1)).ToArray(),
    };

    private static EngineHarness World(int slots, params NearbyResource[] resources)
    {
        var h = new EngineHarness();
        h.World.Snapshot = new PlayerSnapshot
        {
            Position = At(100, 100), Destination = At(100, 100), Health = 100, Satiation = 50, Stamina = 100, MaxStamina = 100,
            Resources = resources,
        };
        h.World.Cart = Cart(0, slots);
        HitGives(h, r => r.EntityId);
        return h;
    }

    // Le coup sur « r » frappe la ressource struck(r) ; elle disparaît 20 s après et un morceau entre dans le chariot.
    private static void HitGives(EngineHarness h, Func<NearbyResource, ulong> struck) => h.Skills.Hit = (r, _) =>
    {
        var id = struck(r);
        h.World.Update(s => s with { Action = new ActionInfo("Extract", 0, 1000, id, null), LastExtract = new ExtractInfo(id, 10) });
        h.Clock.At(TimeSpan.FromSeconds(20), () =>
        {
            if (h.World.Snapshot?.Action?.Target != id)
            {
                return;
            }
            h.World.Update(s => s with { Resources = s.Resources.Where(x => x.EntityId != id).ToList(), Action = null });
            h.World.UpdateCart(c => Cart(c.CargoUsed + 1, c.CargoTotal));
        });
        return Task.FromResult(SkillResult.Ok(id));
    };

    private sealed class MemoryStore : ICheckpointStore
    {
        public TaskCheckpoint? Point;

        public TaskCheckpoint? Load() => Point;

        public void Save(TaskCheckpoint checkpoint) => Point = checkpoint;

        public void Clear() => Point = null;
    }

    // --- Liste blanche ---

    [Fact]
    public void Every_listed_rock_is_wild_has_a_shape_and_is_never_a_tree_target()
    {
        foreach (var id in WildRocks.Allowed.Keys)
        {
            var r = Rock(1, 100, 100, id);
            Assert.True(WildRocks.IsWild(r), r.Name);
            Assert.Null(WildRocks.Refusal(r));
            Assert.NotNull(RockSight.ShapeOf(r.Name));
            Assert.False(ResourceNames.IsTreeTarget(r));
            Assert.Equal(HarvestKind.Pierre, HarvestTargets.KindOf(r));
        }
        Assert.All(WildTrees.Allowed, t => Assert.False(WildRocks.Allowed.ContainsKey(t.Key)));
        Assert.Equal([1, 2, 3, 4], Enumerable.Range(1, 10).Where(WildRocks.HasTier));
    }

    [Theory]
    [InlineData(46, "Sandstone Boulder", "Rock Boulder", 2)]
    [InlineData(46, "Shale Boulder", "Rock", 2)]
    [InlineData(46, "Shale Boulder", "Rock Boulder", 3)]
    [InlineData(46, "Shale Quarry Rock", "Rock", 2)]
    [InlineData(38, "Flint Pile", "Rock", 1)]
    [InlineData(47, "Shale Outcrop", "Rock Outcrop", 2)]
    [InlineData(652425087, "Volcanic Rock", "Stone", 2)]
    [InlineData(27, "Mature Spruce Tree", "Tree", 2)]
    public void Anything_else_is_refused(int id, string name, string tag, int tier)
    {
        var r = new NearbyResource(1, id, name, tier, tag, At(100, 100), 0);
        Assert.False(WildRocks.IsWild(r));
        Assert.NotNull(WildRocks.Refusal(r));
    }

    [Fact]
    public void Placed_objects_and_unread_base_refuse_a_rock_like_a_tree()
    {
        Assert.False(WildRocks.IsWild(Rock(1, 100, 100) with { Planting = PlantingCheck.Near }));
        var atBase = Rock(1, 100, 100) with { Position = WildTrees.BaseGuardCenter };
        Assert.False(WildRocks.IsWild(atBase));
        Assert.True(WildRocks.IsWild(atBase with { Planting = PlantingCheck.Clear }));
    }

    // --- Récolte ---

    [Fact]
    public void Wood_stays_the_default()
    {
        Assert.Equal(HarvestKind.Bois, new HarvestOptions().Kind);
        Assert.Equal("Récolter du bois T2", new HarvestWoodLoop(2).Name);
        Assert.Equal("Cycle complet : bois T2, dépôt à Riverwood", new WoodCycleLoop(2).Name);
        Assert.Equal("bois", new TaskCheckpoint().Task);
        Assert.Equal(HarvestKind.Bois, new ZoneCircuit().Kind);
    }

    // 24/12 (simulateur, nuit dure) : chariot sans case vide, chargé de troncs pas pleins : la pierre n'y entre pas et tombait au
    // sol au premier coup. Pierre : aucun coup, dépôt d'abord (le bois, lui, coupe un arbre pour voir).
    [Fact]
    public async Task Stone_with_a_cart_of_partial_unknown_slots_deposits_first()
    {
        var h = World(2, Rock(1, 103, 100));
        h.World.Cart = h.World.Cart! with { CargoUsed = 2, CargoFree = 0, Slots = [new CargoSlot(250000, 120, 250), new CargoSlot(250000, 50, 250)] };
        var harvest = new HarvestWoodLoop(2, Stone);
        var stop = await h.RunAsync(harvest);
        Assert.Contains("dépôt d'abord", stop.Reason);
        Assert.Empty(h.Skills.Hits);
        Assert.True(harvest.EndedFull);
    }

    [Fact]
    public async Task Stone_breaks_rocks_only_and_leaves_trees()
    {
        var h = World(5, Rock(1, 103, 100), Tree(2, 100, 101), Rock(3, 98, 100), Rock(4, 100, 102, resource: 50));
        var stop = await h.RunAsync(new HarvestWoodLoop(2, Stone));
        Assert.Equal("Récolter de la pierre T2", stop.TaskName);
        Assert.Equal("plus de roche à portée du chariot", stop.Reason);
        Assert.Equal([1UL, 3UL], h.Skills.Hits.Order());
        Assert.Equal(2, h.Runner.Status.Counters[HarvestWoodLoop.TreesCut]);
    }

    [Fact]
    public async Task Wood_never_takes_a_rock()
    {
        var h = World(5, Rock(1, 101, 101), Tree(2, 100, 103));
        var stop = await h.RunAsync(new HarvestWoodLoop(2));
        Assert.Equal("plus d'arbre à portée du chariot", stop.Reason);
        Assert.Equal([2UL], h.Skills.Hits);
    }

    [Fact]
    public async Task Full_cart_ends_the_stone_harvest()
    {
        var h = World(1, Rock(1, 103, 100), Rock(3, 98, 100));
        var task = new HarvestWoodLoop(2, Stone);
        await h.RunAsync(task);
        Assert.True(task.EndedFull);
        Assert.Single(h.Skills.Hits);
    }

    // Règle absolue : un arbre planté touché en mode pierre arrête tout au premier coup, comme en mode bois.
    [Fact]
    public async Task Planted_tree_hit_in_stone_mode_is_a_final_stop()
    {
        var h = World(5, Rock(1, 98, 100), Planted(9, 104, 100));
        HitGives(h, _ => 9);
        var skills = new GroundSkills(h);
        var runner = new TaskRunner(h.World, skills, h.Gate, h.Log);
        Assert.Null(runner.Start(new HarvestWoodLoop(2, Stone)));
        await runner.Completion.WaitAsync(TimeSpan.FromSeconds(10));
        Assert.Equal(StopCause.ArbreInterdit, runner.Status.LastStop!.Cause);
        Assert.Single(h.Skills.Hits);
        Assert.Equal(1, skills.Clicks);
    }

    // Relecture : chose absente des ressources lues (posée par un joueur ?) frappée : arrêt définitif, en bois comme en pierre.
    [Theory]
    [InlineData(HarvestKind.Bois)]
    [InlineData(HarvestKind.Pierre)]
    public async Task Unknown_thing_hit_is_a_final_stop(HarvestKind kind)
    {
        var h = World(5, Rock(1, 98, 100), Tree(2, 104, 100));
        HitGives(h, _ => 999);
        var runner = new TaskRunner(h.World, new GroundSkills(h), h.Gate, h.Log);
        Assert.Null(runner.Start(new HarvestWoodLoop(2, new HarvestOptions(Kind: kind))));
        await runner.Completion.WaitAsync(TimeSpan.FromSeconds(10));
        Assert.Equal(StopCause.ArbreInterdit, runner.Status.LastStop!.Cause);
        Assert.Single(h.Skills.Hits);
    }

    // Relecture : T4 sans repousse : plus de roche connue = fin tout de suite, pas 2 h d'attente.
    // Même avec une roche gardée en mémoire, trop loin pour y aller.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Tier_4_stone_ends_at_once_when_no_rock_is_left(bool farOneRemembered)
    {
        var h = World(5, Rock(1, 103, 100, resource: 52));
        h.World.Remembered = farOneRemembered ? [Rock(8, 900, 900, resource: 52)] : [];
        var start = h.World.Now;
        var runner = new TaskRunner(h.World, new GroundSkills(h), h.Gate, h.Log);
        Assert.Null(runner.Start(new WoodCycleLoop(4, Stone, new ZoneSettings { MinWorth = 1 })));
        await runner.Completion.WaitAsync(TimeSpan.FromSeconds(10));
        Assert.Contains("aucune roche T4 à portée", runner.Status.LastStop!.Reason);
        Assert.True(h.World.Now - start < TimeSpan.FromMinutes(5));
    }

    [Fact]
    public async Task A_rock_next_to_a_planted_tree_is_never_chosen()
    {
        var h = World(5, Rock(1, 102, 100), Planted(9, 104, 100));
        await h.RunAsync(new HarvestWoodLoop(2, Stone));
        Assert.Empty(h.Skills.Hits);
    }

    // Un arbre sauvage touché en mode pierre : coupe arrêtée, simple échec.
    [Fact]
    public async Task Wild_tree_hit_in_stone_mode_is_stopped_but_not_final()
    {
        var h = World(5, Rock(1, 98, 100), Tree(2, 104, 100));
        HitGives(h, _ => 2);
        var runner = new TaskRunner(h.World, new GroundSkills(h), h.Gate, h.Log);
        Assert.Null(runner.Start(new HarvestWoodLoop(2, Stone)));
        await runner.Completion.WaitAsync(TimeSpan.FromSeconds(10));
        Assert.NotEqual(StopCause.ArbreInterdit, runner.Status.LastStop!.Cause);
        Assert.Contains(h.World.Snapshot!.Resources, r => r.EntityId == 2);
        Assert.Equal(0, runner.Status.Counters.GetValueOrDefault(HarvestWoodLoop.TreesCut));
    }

    // --- Cycle et point de reprise ---

    [Fact]
    public async Task Stone_cycle_breaks_deposits_and_comes_back()
    {
        var h = World(1, Rock(1, 103, 100), Rock(2, 100, 103), Tree(3, 100, 101));
        var skills = new GroundSkills(h) { MaxDeposits = 2 };
        var store = new MemoryStore();
        var runner = new TaskRunner(h.World, skills, h.Gate, h.Log) { Checkpoints = store };
        Assert.Null(runner.Start(new WoodCycleLoop(2, Stone, new ZoneSettings { MinWorth = 1 })));
        await runner.Completion.WaitAsync(TimeSpan.FromSeconds(10));
        Assert.Equal("Cycle complet : pierre T2, dépôt à Riverwood", runner.Status.LastStop!.TaskName);
        Assert.Equal(2, skills.Deposits);
        Assert.Equal([1UL, 2UL], h.Skills.Hits.Order());
        Assert.Contains("fin de l'essai", runner.Status.LastStop.Reason);
        Assert.Equal("pierre", store.Point!.Task);
    }

    [Theory]
    [InlineData(HarvestKind.Bois, HarvestKind.Pierre)]
    [InlineData(HarvestKind.Pierre, HarvestKind.Bois)]
    public async Task A_checkpoint_is_never_shared_between_wood_and_stone(HarvestKind saved, HarvestKind asked)
    {
        var h = World(5);
        var state = """{"ForestX":900,"ForestZ":900,"Zones":null}""";
        var old = new TaskCheckpoint
        {
            Task = TaskCheckpoint.TaskOf(saved), Tier = 2, SavedAt = h.World.Now, CartEntityId = 77, CartX = 303, CartZ = 300,
            Counters = new() { [HarvestWoodLoop.TreesCut] = 7 }, Cycle = state,
        };
        Assert.NotNull(CheckpointRule.WhyNot(old, h.World.Now, TaskCheckpoint.TaskOf(asked), 2, h.World.Snapshot, h.World.Cart));
        Assert.NotNull(WoodCycleLoop.WhyNoGuardianResume(old, h.World.Now, asked));
        Assert.Null(WoodCycleLoop.WhyNoGuardianResume(old, h.World.Now, saved));
        var store = new MemoryStore { Point = old };
        var runner = new TaskRunner(h.World, new GroundSkills(h), h.Gate, h.Log) { Checkpoints = store };
        Assert.Null(runner.Start(new WoodCycleLoop(2, new HarvestOptions(Kind: asked), new ZoneSettings())));
        await runner.Completion.WaitAsync(TimeSpan.FromSeconds(10));
        Assert.Equal(0, runner.Status.Counters.GetValueOrDefault(HarvestWoodLoop.TreesCut));
        Assert.DoesNotContain(h.Log.Lines, l => l.Message.StartsWith("Cycle repris", StringComparison.Ordinal));
        Assert.NotEqual(old.Task, store.Point?.Task);
    }

    [Fact]
    public void Zones_count_only_what_is_harvested()
    {
        NearbyResource[] known = [Tree(1, 130, 100), Rock(2, 100, 140)];
        var now = new DateTime(2026, 12, 22, 3, 0, 0, DateTimeKind.Utc);
        var settings = new ZoneSettings { MinWorth = 1 };
        Assert.Equal(At(130, 100), new ZoneCircuit(settings).Next(known, 2, At(100, 100), now).Target);
        var stone = new ZoneCircuit(settings) { Kind = HarvestKind.Pierre }.Next(known, 2, At(100, 100), now);
        Assert.Equal(At(100, 140), stone.Target);
        Assert.Contains("1 roche(s) T2", stone.Reason);
        Assert.Contains("(1 roches)", stone.TravelName);
    }

    [Fact]
    public void Panel_speaks_of_rocks()
    {
        var view = OverlayPanel.Lines(EngineStatus.Idle, DateTimeOffset.UnixEpoch, new PanelContext(1, Kind: HarvestKind.Pierre));
        Assert.Equal("F3 lance : RÉCOLTE SEULE, pierre T1, sans dépôt", view.Lines[1]);
        Assert.StartsWith("Roches 0 cassée ", view.Lines[3]);
    }

    // --- Visée ---

    private const int W = 1920;
    private const int H = 1080;
    private static readonly ServerPosition Me = new(300, 300);

    private static GroundMap Flat() => new(Enumerable.Range(0, 9).Select(i => (X: 2 + i / 3, Z: 2 + i % 3))
        .Select(c => new TerrainChunk(TerrainChunk.IndexOf(c.X, c.Z), c.X, c.Z, 1, new uint[TerrainChunk.Cells], new uint[TerrainChunk.Cells],
            Enumerable.Repeat((short)20, TerrainChunk.Cells).ToArray(), new short[TerrainChunk.Cells])).ToList());

    private static NearbyResource Near(ulong id, int resource, int x, int z)
    {
        var at = new ServerPosition(x, z);
        return Rock(id, 0, 0, resource) with { Position = at, ScreenDistance = at.ScreenDistanceTo(Me) };
    }

    // Tout autour, à pied et chariot tiré : chaque point tombe DANS la forme de la roche, jamais sur le chariot ni le personnage.
    [Theory]
    [InlineData(40)]
    [InlineData(43)]
    [InlineData(46)]
    [InlineData(48)]
    [InlineData(50)]
    [InlineData(52)]
    public void Points_fall_inside_the_rock_and_never_on_the_cart(int resource)
    {
        var (seen, aimed) = (0, 0);
        var (x0, z0) = WorldGeometry.OfMoving(Me);
        foreach (var cart in new[] { true, false })
        {
            for (var heading = 0; heading < 360; heading += 30)
            {
                var camera = new GameCamera(new WorldPoint(x0, 20, z0), heading, cart);
                var zones = TrunkAim.Forbidden(camera, Flat(), cart ? [Me] : [], W, H);
                for (var dx = -9; dx <= 9; dx += 3)
                {
                    for (var dz = -9; dz <= 9; dz += 3)
                    {
                        var rock = Near(1, resource, 300 + dx, 300 + dz);
                        // Devant le personnage, là où le replacement le met : à 2 cases ou plus.
                        var (rx, rz) = WorldGeometry.OfFixed(rock.Position);
                        var bearing = WorldGeometry.Bearing((x0, z0), (rx, rz));
                        var front = Math.Abs((bearing - heading + 540) % 360 - 180) <= 30 && rock.ScreenDistance is >= 2 and <= 4;
                        var choice = TrunkAim.Choose(camera, Flat(), [rock], 1, WildRocks.IsWild, zones, W, H,
                            (x, y) => HoverOutline.IsInterface(x / W, y / H));
                        seen += front ? 1 : 0;
                        aimed += front && choice is not null ? 1 : 0;
                        if (choice is null)
                        {
                            continue;
                        }
                        var size = RockSight.SizeOnScreen(camera, Flat(), rock, W, H)!.Value;
                        var shape = RockSight.ShapeOf(rock.Name)!;
                        var (ax, az) = TreeSight.Axis(rock, shape.Body);
                        var centre = camera.Project(new WorldPoint(ax, 20 + RockSight.AimHeight(shape), az), W, H)!.Value;
                        foreach (var (x, y) in choice.Points)
                        {
                            Assert.DoesNotContain(zones, z => z.Contains(x, y));
                            Assert.True(Math.Sqrt(Math.Pow(x - centre.X, 2) + Math.Pow(y - centre.Y, 2)) <= size.Radius + 1,
                                $"{rock.Name} : ({x}, {y}) à plus de {size.Radius:0} px du centre ({centre.X:0}, {centre.Y:0})");
                        }
                    }
                }
            }
        }
        Assert.True(seen > 0 && aimed >= seen * 0.9, $"{aimed} roches visées sur {seen} placées devant le personnage");
    }

    [Fact]
    public void Rock_outline_must_match_the_computed_size()
    {
        // Bloc de 50 px de rayon : contour d'environ 100×100, ~157 pixels comptés.
        OutlineBox Box(int size, int count) => new(1000 - size / 2, 500 - size / 2, 1000 + size / 2, 500 + size / 2, count);
        Assert.Null(OutlineScan.WhyNotRock(Box(100, 157), 1000, 500, 50, 50));
        Assert.NotNull(OutlineScan.WhyNotTree(Box(100, 157), 500, 1080));
        // Le plus petit bloc, à 4 cases avec le chariot : ~20 px de rayon, ~59 pixels comptés.
        Assert.Null(OutlineScan.WhyNotRock(Box(40, 59), 1000, 500, 20, 20));
        Assert.Contains("pas dans le contour", OutlineScan.WhyNotRock(Box(100, 157), 1060, 500, 50, 50));
        Assert.Contains("trop petit", OutlineScan.WhyNotRock(Box(30, 157), 1000, 500, 50, 50));
        Assert.Contains("trop petit", OutlineScan.WhyNotRock(Box(100, 40), 1000, 500, 50, 50));
        Assert.Contains("trop grand", OutlineScan.WhyNotRock(Box(400, 900), 1000, 500, 50, 50));
    }

    // Bruit bleu loin de la roche : pas compté. Sur la roche : refusé. Sans carré (arbres) : compté partout, comme avant.
    [Fact]
    public void Refused_colours_count_only_on_the_rock()
    {
        var px = new byte[400 * 400 * 4];
        for (var y = 200; y < 240; y++)
        {
            for (var x = 20; x < 60; x++)
            {
                (px[(y * 400 + x) * 4], px[(y * 400 + x) * 4 + 1], px[(y * 400 + x) * 4 + 2]) = (125, 109, 84);
            }
        }
        var frame = new BitcraftBot.Perception.Capture.Frame { Width = 400, Height = 400, Pixels = px, CapturedAt = DateTime.UnixEpoch, Source = default! };
        Assert.True(OutlineScan.Analyze(frame, null).Blue >= OutlineScan.RefusedColorCount);
        Assert.Equal(0, OutlineScan.Analyze(frame, null, new OutlineBox(150, 150, 250, 250, 0)).Blue);
        Assert.True(OutlineScan.Analyze(frame, null, new OutlineBox(10, 190, 80, 250, 0)).Blue >= OutlineScan.RefusedColorCount);
    }

    [Fact]
    public void A_rock_touching_something_else_is_not_hit()
    {
        var rock = Rock(1, 102, 100);
        PlayerSnapshot With(params NearbyResource[] others) => new() { Position = At(100, 100), Resources = [rock, .. others] };
        Assert.Null(RockSight.WhyCrowded(With(), rock));
        Assert.Contains("collé", RockSight.WhyCrowded(With(Tree(2, 102.3, 100)), rock));
        Assert.Null(RockSight.WhyCrowded(With(Rock(2, 102.3, 100)), rock));
        Assert.Null(RockSight.WhyCrowded(With(Tree(2, 104, 100)), rock));
        Assert.Contains("chariot", RockSight.WhyCrowded(With() with { Vehicles = [At(102.3, 100)] }, rock));
        Assert.Contains("plus là", RockSight.WhyCrowded(new PlayerSnapshot { Position = At(100, 100) }, rock));
    }

    // Savoir-faire du cycle : clic au sol qui arrête la récolte, trajets, dépôt qui vide le chariot (arrêt après MaxDeposits).
    private sealed class GroundSkills(EngineHarness h) : ISkills, IDangerSkills
    {
        public int Clicks;
        public int Deposits;

        public int MaxDeposits { get; init; } = 1;

        public Task<SkillResult> FleeTowardAsync(ServerPosition point, bool sprint, CancellationToken token)
        {
            Clicks++;
            h.World.Update(s => s with { Action = null });
            return Task.FromResult(SkillResult.Ok());
        }

        public Task<SkillResult> GetUpAsync(CancellationToken token) => Task.FromResult(SkillResult.Ok());

        public Task<SkillResult> SignOutViaMenuAsync(CancellationToken token) => Task.FromResult(SkillResult.Failed("non", canRetry: false));

        public Task<SkillResult> EnsureVehiclesOutAsync(CancellationToken token) => Task.FromResult(SkillResult.Ok());

        public Task<SkillResult> TravelToAsync(TravelTarget target, CancellationToken token)
        {
            var at = target.Position ?? At(140, 140);
            h.World.Update(s => s with { Position = at, Destination = at });
            h.World.UpdateCart(c => c with { Position = at });
            return Task.FromResult(SkillResult.Ok());
        }

        public Task<SkillResult> DepositAsync(CancellationToken token)
        {
            h.World.UpdateCart(c => Cart(0, c.CargoTotal) with { Position = c.Position });
            return Task.FromResult(++Deposits >= MaxDeposits ? SkillResult.Halted("fin de l'essai") : SkillResult.Ok());
        }

        public Task<SkillResult> FirstHitAsync(NearbyResource resource, CancellationToken token) => h.Skills.FirstHitAsync(resource, token);

        public Task<SkillResult> WalkNearAsync(NearbyResource resource, CancellationToken token) => h.Skills.WalkNearAsync(resource, token);

        public Task WaitAsync(TimeSpan duration, CancellationToken token) => h.Skills.WaitAsync(duration, token);
    }
}
