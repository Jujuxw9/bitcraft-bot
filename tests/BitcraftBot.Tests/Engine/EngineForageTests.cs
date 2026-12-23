using BitcraftBot.Engine;
using BitcraftBot.Engine.Deposit;
using BitcraftBot.Perception.Screen;
using BitcraftBot.Server.Aim;
using BitcraftBot.Server.World;

namespace BitcraftBot.Tests.EngineTests;

// E-012 : cueillir les plantes sauvages avec la boucle du bois. Bois et pierre ne changent pas.
public class EngineForageTests
{
    private const int Root = 1130001;
    private static readonly HarvestOptions Forage = new(Kind: HarvestKind.Cueillette);

    private static ServerPosition At(double east, double north) => new(east * 3, north * 3);

    // Fougères par défaut (racines, chariot) ; 87 : pissenlits (fleurs, sac).
    private static NearbyResource Plant(ulong id, double east, double north, int resource = 125)
    {
        var plant = WildPlants.Allowed[resource];
        return new(id, resource, plant.Name, plant.Tier, plant.Tag, At(east, north), 0) { Health = 100, MaxHealth = 100 };
    }

    private static NearbyResource Thing(ulong id, int resource, string name, string tag, double east, double north) =>
        new(id, resource, name, 2, tag, At(east, north), 0) { Health = 100, MaxHealth = 100 };

    private static NearbyResource Tree(ulong id, double east, double north) => Thing(id, 27, "Mature Spruce Tree", "Tree", east, north);

    private static NearbyResource Rock(ulong id, double east, double north) => Thing(id, 46, "Shale Boulder", "Rock Boulder", east, north);

    private static NearbyResource Sapling(ulong id, double east, double north, string name = "Planted Pine Sapling") => Thing(id, 3010009, name, "Sapling", east, north);

    private static CartInfo Cart(int used, int total) => new(77, At(101, 100), false, used, total, total - used)
    {
        Slots = Enumerable.Range(0, total).Select(i => i < used ? new CargoSlot(Root, 1, 1) : new CargoSlot(null, 0, 1)).ToArray(),
    };

    // Racines : une case de chariot par plante. Fleurs, baies, champignons : une case de sac par plante.
    private static EngineHarness World(int slots, int bagFree, params NearbyResource[] resources)
    {
        var h = new EngineHarness();
        h.World.Snapshot = new PlayerSnapshot
        {
            Position = At(100, 100), Destination = At(100, 100), Health = 100, Satiation = 50, Stamina = 100, MaxStamina = 100,
            Resources = resources, BagSlots = 24, BagFreeSlots = bagFree,
        };
        h.World.Cart = Cart(0, slots);
        HitGives(h, r => r.EntityId);
        return h;
    }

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
            var bag = WildPlants.GoesToBag(r);
            h.World.Update(s => s with
            {
                Resources = s.Resources.Where(x => x.EntityId != id).ToList(), Action = null, BagFreeSlots = s.BagFreeSlots - (bag ? 1 : 0),
            });
            if (!bag)
            {
                h.World.UpdateCart(c => Cart(c.CargoUsed + 1, c.CargoTotal) with { Position = c.Position });
            }
        });
        return Task.FromResult(SkillResult.Ok(id));
    };

    private static async Task<TaskRunner> Run(EngineHarness h, BotTask task, ICheckpointStore? store = null, Skills? skills = null)
    {
        var runner = new TaskRunner(h.World, skills ?? new Skills(h), h.Gate, h.Log) { Checkpoints = store };
        Assert.Null(runner.Start(task));
        await runner.Completion.WaitAsync(TimeSpan.FromSeconds(10));
        return runner;
    }

    // --- Liste blanche ---

    [Fact]
    public void Every_listed_plant_is_wild_has_a_shape_and_is_never_a_tree_or_a_rock()
    {
        foreach (var id in WildPlants.Allowed.Keys)
        {
            var p = Plant(1, 100, 100, id);
            Assert.True(WildPlants.IsWild(p), p.Name);
            Assert.Null(WildPlants.Refusal(p));
            Assert.NotNull(RockSight.ShapeOf(p.Name));
            Assert.False(ResourceNames.IsTreeTarget(p));
            Assert.False(WildRocks.IsWild(p));
            Assert.False(HarvestTargets.LooksPlanted(p));
            Assert.Equal(HarvestKind.Cueillette, HarvestTargets.KindOf(p));
            Assert.Equal(p.Tag != "Fiber Plant", WildPlants.GoesToBag(p));
        }
        Assert.Equal([1, 2, 3, 4], Enumerable.Range(1, 10).Where(WildPlants.HasTier));
    }

    [Theory]
    [InlineData(125, "Pine Weed", "Fiber Plant", 2)]
    [InlineData(125, "Ferns", "Flower", 2)]
    [InlineData(125, "Ferns", "Fiber Plant", 3)]
    [InlineData(1876238623, "Simple Deep Roots", "Fiber Plant", 2)]
    [InlineData(1395310625, "Subterranean Chanterelle", "Mushroom", 2)]
    [InlineData(353689546, "Giant Bountiful Savory Berry Bush", "Bountiful Berry Bush", 2)]
    [InlineData(715451185, "Blueberry Bush", "Berry", 4)]
    [InlineData(72, "Wild Grains", "Wild Grain", 1)]
    [InlineData(3010009, "Planted Pine Sapling", "Sapling", 2)]
    [InlineData(2109440300, "Planted Comet Berries", "Farmed Crop", 2)]
    public void Anything_else_is_refused(int id, string name, string tag, int tier)
    {
        var r = new NearbyResource(1, id, name, tier, tag, At(100, 100), 0);
        Assert.False(WildPlants.IsWild(r));
        Assert.NotNull(WildPlants.Refusal(r));
    }

    [Fact]
    public void Placed_objects_and_unread_base_refuse_a_plant_like_a_tree()
    {
        Assert.False(WildPlants.IsWild(Plant(1, 100, 100) with { Planting = PlantingCheck.Near }));
        var atBase = Plant(1, 100, 100) with { Position = WildTrees.BaseGuardCenter };
        Assert.False(WildPlants.IsWild(atBase));
        Assert.True(WildPlants.IsWild(atBase with { Planting = PlantingCheck.Clear }));
    }

    // Clic droit « Récolter » : roche ou plante seulement si l'interrupteur (ou la tâche en cours) est du même genre. Sinon, comme avant.
    [Theory]
    [InlineData(HarvestKind.Bois, null, HarvestKind.Bois, HarvestKind.Bois)]
    [InlineData(HarvestKind.Bois, HarvestKind.Bois, HarvestKind.Bois, HarvestKind.Bois)]
    [InlineData(HarvestKind.Pierre, null, HarvestKind.Pierre, HarvestKind.Bois)]
    [InlineData(HarvestKind.Bois, HarvestKind.Pierre, HarvestKind.Pierre, HarvestKind.Bois)]
    [InlineData(HarvestKind.Cueillette, null, HarvestKind.Bois, HarvestKind.Cueillette)]
    [InlineData(HarvestKind.Bois, HarvestKind.Cueillette, HarvestKind.Bois, HarvestKind.Cueillette)]
    [InlineData(HarvestKind.Cueillette, HarvestKind.Pierre, HarvestKind.Pierre, HarvestKind.Cueillette)]
    public void Right_click_follows_the_chosen_harvest(HarvestKind chosen, HarvestKind? running, HarvestKind onRock, HarvestKind onPlant)
    {
        Assert.Equal(onRock, HarvestTargets.AimedKind(Rock(1, 100, 100), chosen, running));
        Assert.Equal(onPlant, HarvestTargets.AimedKind(Plant(1, 100, 100), chosen, running));
        Assert.Equal(HarvestKind.Bois, HarvestTargets.AimedKind(Tree(1, 100, 100), chosen, running));
        Assert.Equal(HarvestKind.Bois, HarvestTargets.AimedKind(Thing(1, 72, "Wild Grains", "Wild Grain", 100, 100), chosen, running));
    }

    // --- Récolte ---

    [Fact]
    public async Task Forage_takes_plants_only()
    {
        var h = World(5, 20, Plant(1, 103, 100), Tree(2, 100, 101), Rock(3, 98, 100), Plant(4, 100, 103, 87), Plant(5, 97, 100, 130));
        var stop = await h.RunAsync(new HarvestWoodLoop(2, Forage));
        Assert.Equal("Récolter des plantes T2", stop.TaskName);
        Assert.Equal("plus de plante à portée du chariot", stop.Reason);
        Assert.Equal([1UL, 4UL], h.Skills.Hits.Order());
        Assert.Equal(2, h.Runner.Status.Counters[HarvestWoodLoop.TreesCut]);
    }

    [Theory]
    [InlineData(HarvestKind.Bois, 2UL)]
    [InlineData(HarvestKind.Pierre, 3UL)]
    public async Task Wood_and_stone_never_take_a_plant(HarvestKind kind, ulong only)
    {
        var h = World(5, 20, Plant(1, 101, 101), Tree(2, 100, 103), Rock(3, 97, 100));
        await h.RunAsync(new HarvestWoodLoop(2, new HarvestOptions(Kind: kind)));
        Assert.Equal([only], h.Skills.Hits);
    }

    // Les fleurs n'entrent jamais dans le chariot : ni arrêt « pas entré », ni chariot cru plein, même sans case vide sûre.
    [Fact]
    public async Task Flowers_do_not_need_to_reach_the_cart()
    {
        var h = World(1, 20, Plant(1, 103, 100, 87), Plant(2, 98, 100, 87));
        h.World.Cart = h.World.Cart! with { Slots = [new CargoSlot(999, 1, 250)], CargoUsed = 1, CargoFree = 0 };
        var task = new HarvestWoodLoop(2, Forage);
        await h.RunAsync(task);
        Assert.False(task.EndedFull);
        Assert.Equal(2, h.Skills.Hits.Count);
    }

    // Racines : la règle du chariot reste celle des troncs.
    [Fact]
    public async Task Roots_fill_the_cart_like_logs()
    {
        var h = World(1, 20, Plant(1, 103, 100), Plant(2, 98, 100));
        var task = new HarvestWoodLoop(2, Forage);
        await h.RunAsync(task);
        Assert.True(task.EndedFull);
        Assert.Single(h.Skills.Hits);
    }

    [Theory]
    [InlineData("Planted Pine Sapling")]
    [InlineData("Growing Oak Sapling")]
    [InlineData("Withering Birch Sapling")]
    public async Task Planted_sapling_hit_while_foraging_is_a_final_stop(string name)
    {
        var h = World(5, 20, Plant(1, 98, 100), Sapling(9, 104, 100, name));
        HitGives(h, _ => 9);
        var runner = await Run(h, new HarvestWoodLoop(2, Forage));
        Assert.Equal(StopCause.ArbreInterdit, runner.Status.LastStop!.Cause);
        Assert.Single(h.Skills.Hits);
    }

    // 22/12 : même arrêt définitif en bois et en pierre (avant : la coupe était arrêtée, puis la récolte continuait).
    [Theory]
    [InlineData(HarvestKind.Bois)]
    [InlineData(HarvestKind.Pierre)]
    public async Task Planted_sapling_hit_while_cutting_or_mining_is_a_final_stop(HarvestKind kind)
    {
        var h = World(5, 20, kind == HarvestKind.Bois ? Tree(1, 98, 100) : Rock(1, 98, 100), Sapling(9, 104, 100));
        HitGives(h, _ => 9);
        var runner = await Run(h, new HarvestWoodLoop(2, Forage with { Kind = kind }));
        Assert.Equal(StopCause.ArbreInterdit, runner.Status.LastStop!.Cause);
        Assert.Contains("plantation touchée", runner.Status.LastStop.Reason);
        Assert.Single(h.Skills.Hits);
    }

    [Theory]
    [InlineData("Planted Pine Sapling", 0)]
    [InlineData("Growing Oak Sapling", 0)]
    [InlineData("Oak Sapling", 1)]
    public async Task A_plant_next_to_a_plantation_is_never_chosen(string name, int hits)
    {
        var h = World(5, 20, Plant(1, 102, 100), Sapling(9, 104, 100, name));
        await h.RunAsync(new HarvestWoodLoop(2, Forage));
        Assert.Equal(hits, h.Skills.Hits.Count);
    }

    // T4 : le Jute ne repousse pas sur place : fin tout de suite. Une Bluebell cueillie repousse : le cycle l'attend.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Tier_4_ends_at_once_unless_a_bluebell_comes_back(bool bluebell)
    {
        var h = World(5, 20, Plant(1, 103, 100, 1917261269));
        var start = h.World.Now;
        var back = start + TimeSpan.FromMinutes(25);
        h.World.Regrowing = bluebell ? [(Plant(8, 100, 103, 92), back.UtcDateTime)] : [];
        h.Clock.At(TimeSpan.FromMinutes(26), () => h.World.Regrowing = []);
        var runner = await Run(h, new WoodCycleLoop(4, Forage, new ZoneSettings { MinWorth = 1 }));
        Assert.Contains("aucune plante T4 à portée", runner.Status.LastStop!.Reason);
        Assert.Equal(bluebell, h.World.Now >= back);
        Assert.True(bluebell || h.World.Now - start < TimeSpan.FromMinutes(5));
    }

    // Récolte seule : avec le réglage posé par la fenêtre, la cueillette finit à 2 cases libres, rien au sol.
    [Fact]
    public async Task Single_harvest_stops_before_the_bag_overflows()
    {
        var h = World(5, 4, Plant(1, 103, 100, 87), Plant(2, 98, 100, 87), Plant(3, 100, 103, 87));
        var task = new HarvestWoodLoop(2, Forage with { BagLowSlots = WoodCycleLoop.BagLowSlots });
        await h.RunAsync(task);
        Assert.True(task.EndedFull);
        Assert.Equal(2, h.Skills.Hits.Count);
    }

    // Sac toujours plein après un dépôt : arrêt avec la raison, pas d'aller-retour sans fin.
    [Fact]
    public async Task Bag_still_full_after_the_deposit_stops_the_cycle()
    {
        var h = World(5, 3, Plant(1, 103, 100, 87), Plant(2, 98, 100, 87));
        var skills = new Skills(h) { MaxDeposits = 9, BagAfter = 2 };
        var runner = await Run(h, new WoodCycleLoop(2, Forage, new ZoneSettings { MinWorth = 1 }), skills: skills);
        Assert.Contains("sac encore presque plein après le dépôt", runner.Status.LastStop!.Reason);
        Assert.Equal(1, skills.Deposits);
    }

    // --- Cycle, dépôt, point de reprise ---

    // Sac presque plein (2 cases libres) : départ au dépôt, chariot vide, puis retour à la cueillette.
    [Fact]
    public async Task Bag_almost_full_goes_to_the_deposit_and_comes_back()
    {
        var h = World(5, 4, Plant(1, 103, 100, 87), Plant(2, 98, 100, 87), Plant(3, 100, 103, 87), Plant(4, 100, 97, 87));
        var skills = new Skills(h) { MaxDeposits = 2 };
        var store = new MemoryStore();
        var runner = await Run(h, new WoodCycleLoop(2, Forage, new ZoneSettings { MinWorth = 1 }), store, skills);
        Assert.Equal("Cycle complet : cueillette T2, dépôt à Riverwood", runner.Status.LastStop!.TaskName);
        Assert.Equal(2, skills.Deposits);
        Assert.Equal(4, h.Skills.Hits.Count);
        Assert.Equal(0, h.World.Cart!.CargoUsed);
        Assert.Equal("cueillette", store.Point!.Task);
        Assert.Equal(HarvestKind.Cueillette, store.Point.HarvestKind);
    }

    [Fact]
    public void Checkpoint_names_are_stable()
    {
        Assert.Equal(["bois", "pierre", "cueillette"], Enum.GetValues<HarvestKind>().Select(TaskCheckpoint.TaskOf));
        Assert.Equal(HarvestKind.Pierre, new TaskCheckpoint { Task = "pierre" }.HarvestKind);
        Assert.Equal(HarvestKind.Bois, new TaskCheckpoint().HarvestKind);
        Assert.Equal(HarvestKind.Bois, new TaskCheckpoint { Task = "autre" }.HarvestKind);
        Assert.DoesNotContain("HarvestKind", System.Text.Json.JsonSerializer.Serialize(new TaskCheckpoint()));
    }

    // --- Nourriture de Julien (règle du 21/12 : toujours gardée) ---

    private const int Berry = 2130004;
    private const int Meal = 2170016;
    private const int Knife = 5;

    private static DepositPlanner Planner(Func<int, int?>? keepOf) => new(id => id is Berry or Meal or Knife, id => id == Knife, keepOf);

    private static DepositSource Source(SourceKind kind, params (int Item, int Quantity)[] stacks) =>
        new(kind, new InventoryInfo(1, 7, 0, 0, 0, stacks.Select(s => new ItemStackInfo(s.Item, s.Quantity, false)).ToList()));

    [Theory]
    [InlineData(new[] { 50, 50, 20 }, 30, 70)]  // 30 au départ : une pile de 50 reste, 70 partent.
    [InlineData(new[] { 30 }, 30, 0)]           // Rien cueilli.
    [InlineData(new[] { 50 }, 30, 0)]           // Pile complétée par la cueillette : elle reste entière (doute = garder).
    [InlineData(new[] { 20, 50 }, 20, 50)]      // La plus grosse d'abord.
    [InlineData(new[] { 10 }, 30, 0)]           // Julien en a mangé : tout reste.
    [InlineData(new[] { 50, 50 }, 0, 100)]
    [InlineData(new[] { 50, 50 }, int.MaxValue, 0)]
    public void Only_the_surplus_leaves_and_never_below_the_start(int[] piles, int keep, int expected)
    {
        var spare = DepositPlanner.Spare(piles, keep);
        Assert.Equal(expected, spare);
        Assert.True(spare == 0 || piles.Sum() - spare >= keep);
    }

    [Fact]
    public void Plan_keeps_the_start_food_the_meals_and_the_tools()
    {
        var bag = Source(SourceKind.Sac, (Berry, 50), (Berry, 50), (Meal, 9), (Knife, 1), (60, 3));
        var plan = Planner(id => WildPlants.IsRawFood(id) ? 30 : null).Plan([bag]);
        Assert.Equal([(Berry, 50, 30), (60, 3, 0)], plan.Select(m => (m.ItemId, m.Quantity, m.Keep)));
        // Bois et pierre (pas de fonction) : toute la nourriture reste, comme avant.
        Assert.Equal([60], Planner(null).Plan([bag]).Select(m => m.ItemId));
        // Véhicules : tout est vidé, comme avant (Julien, 21/12).
        Assert.Equal([(Berry, 40, 0)], Planner(_ => 30).Plan([Source(SourceKind.Chevre, (Berry, 40))]).Select(m => (m.ItemId, m.Quantity, m.Keep)));
    }

    [Fact]
    public void Bag_pocket_picked_never_goes_below_the_start()
    {
        PocketInfo P(int? item, int quantity = 0, bool locked = false) => new(6000, item is { } i ? new ItemStackInfo(i, quantity, false) : null, locked);
        BagLayout Bag(params PocketInfo[] p) => new(p, p.Length);
        var none = new HashSet<int>();
        var bag = Bag(P(Berry, 20), P(Meal, 3), P(Berry, 50), P(null));
        Assert.Equal(2, BagPick.Pocket(bag, Berry, false, none, 20));
        Assert.Equal(0, BagPick.Pocket(bag, Berry, false, none, 50));
        Assert.Null(BagPick.Pocket(bag, Berry, false, none, 51));
        Assert.Null(BagPick.Pocket(bag, Berry, false, none, int.MaxValue));
        Assert.Equal(0, BagPick.Pocket(bag, Berry, false, new HashSet<int> { 2 }, 20));
        Assert.Null(BagPick.Pocket(Bag(P(Berry, 20), P(Berry, 50, locked: true)), Berry, false, none, 60));
        Assert.Equal(0, BagPick.Pocket(bag, Berry, false, none));
        Assert.Equal(70, WildPlants.RawFoodIn(bag)![Berry]);
        Assert.False(WildPlants.RawFoodIn(bag)!.ContainsKey(Meal));
        Assert.Null(WildPlants.RawFoodIn(null));
    }

    // F3 : relevé du sac d'aujourd'hui, même si un vieux point existe. Relance seule : relevé du premier départ. Inconnu : tout garder.
    [Theory]
    [InlineData(false, 30, 80, 80)]
    [InlineData(true, 30, 80, 30)]
    [InlineData(true, null, 80, 80)]
    [InlineData(true, 30, null, 30)]
    [InlineData(false, 30, null, int.MaxValue)]
    [InlineData(true, null, null, int.MaxValue)]
    public async Task Start_food_survives_a_relaunch(bool relaunched, int? saved, int? bagNow, int kept)
    {
        var food = saved is { } s ? $$""","RawFood":{"{{Berry}}":{{s}}}""" : "";
        var h = World(5, 20, Plant(1, 103, 100, 80));
        var store = new MemoryStore
        {
            Point = new TaskCheckpoint { Task = "cueillette", Tier = 2, SavedAt = h.World.Now, Cycle = $$"""{"ForestX":300,"ForestZ":300,"Zones":null{{food}}}""" },
        };
        var options = Forage with { Relaunched = relaunched, RawFood = bagNow is { } n ? new Dictionary<int, int> { [Berry] = n } : null };
        var cycle = new WoodCycleLoop(2, options, new ZoneSettings { MinWorth = 1 });
        // Sac toujours presque plein : le cycle dépose tout de suite, arrêté par le dépôt : le point reste sauvé.
        h.World.Update(x => x with { BagFreeSlots = 1 });
        await Run(h, cycle, store);
        Assert.Equal(kept, cycle.RawFoodToKeep(Berry));
        if (kept != int.MaxValue)
        {
            Assert.Equal(0, cycle.RawFoodToKeep(4130002));
            // Le point sauvé porte ce relevé : une relance de plus le relit.
            var again = new WoodCycleLoop(2, Forage with { Relaunched = true, RawFood = new Dictionary<int, int> { [Berry] = 999 } }, new ZoneSettings { MinWorth = 1 });
            var h2 = World(5, 1, Plant(1, 103, 100, 80));
            await Run(h2, again, new MemoryStore { Point = store.Point });
            Assert.Equal(kept, again.RawFoodToKeep(Berry));
        }
    }

    // Baies prises par Julien pendant une pause F7 : à lui aussi, et sauvé pour une relance. Sac pas lu : tout garder.
    [Fact]
    public async Task Food_added_during_a_pause_is_kept()
    {
        Dictionary<int, int> Bag(int berries) => new() { [Berry] = berries };
        var h = World(5, 1, Plant(1, 103, 100, 80));
        var store = new MemoryStore();
        var cycle = new WoodCycleLoop(2, Forage with { RawFood = Bag(30) }, new ZoneSettings { MinWorth = 1 });
        await Run(h, cycle, store);
        cycle.NotePause(Bag(100), Bag(140));
        Assert.Equal(70, cycle.RawFoodToKeep(Berry));
        Assert.Contains("70", store.Point!.Cycle);
        cycle.NotePause(Bag(140), Bag(90));
        Assert.Equal(70, cycle.RawFoodToKeep(Berry));
        cycle.NotePause(Bag(90), null);
        Assert.Equal(int.MaxValue, cycle.RawFoodToKeep(Berry));
    }

    [Fact]
    public async Task Wood_checkpoint_never_mentions_food()
    {
        var h = World(5, 1, Tree(1, 103, 100));
        var store = new MemoryStore();
        await Run(h, new WoodCycleLoop(2, new HarvestOptions(RawFood: new Dictionary<int, int> { [Berry] = 3 }), new ZoneSettings()), store);
        Assert.NotNull(store.Point?.Cycle);
        Assert.DoesNotContain("RawFood", store.Point!.Cycle);
    }

    [Fact]
    public void Zones_and_panel_speak_of_plants()
    {
        NearbyResource[] known = [Tree(1, 130, 100), Rock(2, 100, 140), Plant(3, 100, 70)];
        var d = new ZoneCircuit(new ZoneSettings { MinWorth = 1 }) { Kind = HarvestKind.Cueillette }
            .Next(known, 2, At(100, 100), new DateTime(2026, 12, 22, 3, 0, 0, DateTimeKind.Utc));
        Assert.Equal(At(100, 70), d.Target);
        Assert.Contains("1 plante(s) T2", d.Reason);
        Assert.Contains("(1 plantes)", d.TravelName);
        var view = OverlayPanel.Lines(EngineStatus.Idle, DateTimeOffset.UnixEpoch, new PanelContext(2, Kind: HarvestKind.Cueillette));
        Assert.Equal("F3 lance : RÉCOLTE SEULE, cueillette T2, sans dépôt", view.Lines[1]);
        Assert.StartsWith("Plantes 0 cueillie ", view.Lines[3]);
    }

    // --- Visée ---

    private const int W = 1920;
    private const int H = 1080;
    private static readonly ServerPosition Me = new(300, 300);

    private static GroundMap Flat() => new(Enumerable.Range(0, 9).Select(i => (X: 2 + i / 3, Z: 2 + i % 3))
        .Select(c => new TerrainChunk(TerrainChunk.IndexOf(c.X, c.Z), c.X, c.Z, 1, new uint[TerrainChunk.Cells], new uint[TerrainChunk.Cells],
            Enumerable.Repeat((short)20, TerrainChunk.Cells).ToArray(), new short[TerrainChunk.Cells])).ToList());

    public static TheoryData<int> AllPlants => new(WildPlants.Allowed.Keys);

    // Devant le personnage, à pied et chariot tiré : une visée existe, et chaque point tombe dans la forme cliquable de la plante.
    [Theory]
    [MemberData(nameof(AllPlants))]
    public void Points_fall_inside_the_plant(int resource)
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
                        var at = new ServerPosition(300 + dx, 300 + dz);
                        var plant = Plant(1, 0, 0, resource) with { Position = at, ScreenDistance = at.ScreenDistanceTo(Me) };
                        var bearing = WorldGeometry.Bearing((x0, z0), WorldGeometry.OfFixed(at));
                        if (Math.Abs((bearing - heading + 540) % 360 - 180) > 30 || plant.ScreenDistance is < 2 or > 4)
                        {
                            continue;
                        }
                        seen++;
                        if (TrunkAim.Choose(camera, Flat(), [plant], 1, WildPlants.IsWild, zones, W, H,
                                (x, y) => HoverOutline.IsInterface(x / W, y / H)) is not { } choice)
                        {
                            continue;
                        }
                        aimed++;
                        var size = RockSight.SizeOnScreen(camera, Flat(), plant, W, H)!.Value;
                        var shape = RockSight.ShapeOf(plant.Name)!;
                        var (ax, az) = TreeSight.Axis(plant, shape.Body);
                        var centre = camera.Project(new WorldPoint(ax, 20 + RockSight.AimHeight(shape), az), W, H)!.Value;
                        Assert.All(choice.Points, p =>
                        {
                            Assert.DoesNotContain(zones, z => z.Contains(p.X, p.Y));
                            Assert.True(Math.Abs(p.X - centre.X) <= size.Radius + 1, $"{plant.Name} : {p} à côté de {centre} (rayon {size.Radius:0})");
                        });
                    }
                }
            }
        }
        Assert.True(seen > 0 && aimed >= seen * 0.9, $"{aimed} plantes visées sur {seen} placées devant le personnage");
    }

    [Fact]
    public void A_plant_touching_something_else_is_not_hit()
    {
        var plant = Plant(1, 102, 100);
        PlayerSnapshot With(params NearbyResource[] others) => new() { Position = At(100, 100), Resources = [plant, .. others] };
        Assert.Null(RockSight.WhyCrowded(With(), plant));
        Assert.Null(RockSight.WhyCrowded(With(Plant(2, 102.3, 100, 87)), plant));
        Assert.Equal("« Shale Boulder » collé à la plante", RockSight.WhyCrowded(With(Rock(2, 102.3, 100)), plant));
        Assert.Contains("collé", RockSight.WhyCrowded(With(Sapling(2, 102.3, 100)), plant));
    }

    private sealed class MemoryStore : ICheckpointStore
    {
        public TaskCheckpoint? Point;

        public TaskCheckpoint? Load() => Point;

        public void Save(TaskCheckpoint checkpoint) => Point = checkpoint;

        public void Clear() => Point = null;
    }

    // Clic au sol qui arrête la récolte, trajets, dépôt qui vide le chariot et le sac (arrêt après MaxDeposits).
    private sealed class Skills(EngineHarness h) : ISkills, IDangerSkills
    {
        public int Deposits;

        public int MaxDeposits { get; init; } = 1;

        public int BagAfter { get; init; } = 4;

        public Task<SkillResult> FleeTowardAsync(ServerPosition point, bool sprint, CancellationToken token)
        {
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
            h.World.Update(s => s with { BagFreeSlots = BagAfter });
            return Task.FromResult(++Deposits >= MaxDeposits ? SkillResult.Halted("fin de l'essai") : SkillResult.Ok());
        }

        public Task<SkillResult> FirstHitAsync(NearbyResource resource, CancellationToken token) => h.Skills.FirstHitAsync(resource, token);

        public Task<SkillResult> WalkNearAsync(NearbyResource resource, CancellationToken token) => h.Skills.WalkNearAsync(resource, token);

        public Task WaitAsync(TimeSpan duration, CancellationToken token) => h.Skills.WaitAsync(duration, token);
    }

    // v0.5.15 (relecture) : roche cassée par un autre joueur pendant le premier coup : pas une « chose inconnue » en pierre.
    [Fact]
    public void BrokenRockIsNotUnknownInStoneMode()
    {
        var rock = Rock(7, 100, 100);
        Assert.True(HarvestWoodLoop.IsFelledWildOrEmpty(7, rock, [rock], HarvestKind.Pierre));
        Assert.False(HarvestWoodLoop.IsFelledWildOrEmpty(7, rock, [rock]));
    }
}
