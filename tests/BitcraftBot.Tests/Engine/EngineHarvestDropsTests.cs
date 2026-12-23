using BitcraftBot.Engine;
using BitcraftBot.Perception.Screen;
using BitcraftBot.Server.Aim;
using BitcraftBot.Server.Protocol;
using BitcraftBot.Server.World;

namespace BitcraftBot.Tests.EngineTests;

// 23/12 : le jeu fait apparaître de petits objets autour d'un arbre mûr ou d'une roche que l'on frappe. Ce ne sont pas des
// plantations ; tout le reste (arbre fertile ou planté, objet inconnu) reste posé par un joueur, donc interdit.
public class EngineHarvestDropsTests
{
    private const int TreeStash = 955892384;       // Fine Tree Food Stash
    private const int FertileSeed = 27770333;      // Fine Fertile Tree Seed, tombée de l'arbre
    private const int Geode = 745670695;           // Simple Gem Geode
    private const int FertileSapling = 1287145585; // Fertile Pine Tree Sapling, planté par un joueur
    private const int FertileTree = 1572145085;    // Fertile Pine Tree
    private const int Pine = 26, Shale = 46;

    private static readonly ServerPosition At = new(300, 300);

    private static ResourceLabel? Label(int id) => id switch
    {
        Pine => new ResourceLabel("Mature Pine Tree", 4, "Tree", 80_000),
        Shale => new ResourceLabel("Shale Boulder", 2, "Rock Boulder", 3520),
        _ => null,
    };

    // Une ressource en (300, 300) et, si demandé, un objet du serveur à 2 petites cases ; placeable null : ligne sans identifiant.
    private static TableCache Cache(int resource, bool withObject, int? placeable)
    {
        var cache = new TableCache();
        cache.Apply(new TableChange("location_state",
        [
            Row.Parse("{\"entity_id\":1,\"x\":300,\"z\":300}", null),
            Row.Parse("{\"entity_id\":9,\"x\":302,\"z\":300}", null),
        ], []));
        cache.Apply(new TableChange("resource_state", [Row.Parse($"{{\"entity_id\":1,\"resource_id\":{resource},\"direction_index\":0}}", null)], []));
        if (withObject)
        {
            var id = placeable is { } p ? $",\"placeable_id\":{p}" : "";
            cache.Apply(new TableChange("placeable_state", [Row.Parse($"{{\"entity_id\":9,\"owner_entity_id\":5{id},\"direction_index\":0}}", null)], []));
        }
        return cache;
    }

    private static NearbyResource Read(int resource, bool withObject, int? placeable) =>
        SnapshotBuilder.NearbyResources(Cache(resource, withObject, placeable), At, Label, placeablesRead: true).Single() with { Health = 1000 };

    [Theory]
    [InlineData(Pine, TreeStash, true)]
    [InlineData(Pine, FertileSeed, true)]
    [InlineData(Shale, Geode, true)]
    [InlineData(Pine, FertileSapling, false)]
    [InlineData(Pine, FertileTree, false)]
    [InlineData(Pine, 150181629, false)]           // Fertile Mature Pine Tree
    [InlineData(Shale, FertileSapling, false)]
    [InlineData(Pine, 123, false)]                 // objet inconnu
    [InlineData(Pine, null, false)]                // identifiant pas lu
    public void OnlyKnownDropsAreIgnored(int resource, int? placeable, bool allowed)
    {
        var r = Read(resource, true, placeable);
        Assert.Equal(allowed ? PlantingCheck.Clear : PlantingCheck.Near, r.Planting);
        Assert.Equal(allowed, resource == Pine ? WildTrees.IsWild(r) : WildRocks.IsWild(r));

        var cache = Cache(resource, true, placeable);
        var where = new Dictionary<ulong, ServerPosition> { [9] = new(302, 300) };
        Assert.Equal(allowed ? 0 : 1, SnapshotBuilder.PlacedObjects(cache, where).Count);
        Assert.Equal(allowed ? 1 : 0, SnapshotBuilder.DroppedObjects(cache, where).Count);
    }

    // Tous les arbres fertiles ou plantés du jeu 1.1 (étiquettes « Plantable Tree » et « Planted Tree », placeable_desc).
    [Fact]
    public void NoPlantedOrFertileTreeIsEverADrop()
    {
        int[] planted =
        [
            50805079, 150181629, 174734549, 243750549, 304616728, 362814723, 382701298, 420410108, 473470491, 482318351, 575878286, 612720066,
            788251267, 837743727, 849101677, 972791428, 1042146904, 1084751866, 1211010364, 1255657755, 1287145585, 1298672194, 1307862173,
            1387349068, 1478012945, 1490842487, 1513976478, 1572145085, 1595674300, 1648543805, 1698423742, 1740591994, 1765393573, 1770695541,
            1836418191, 1837737654, 1894765384, 1960490731, 1984857029,
        ];
        Assert.Equal(39, planted.Distinct().Count());
        Assert.All(planted, id => Assert.False(HarvestDrops.IsDrop(id)));
        Assert.Equal(61, HarvestDrops.Known.Count);
        // Le seul nom « Fertile » permis est la graine tombée, jamais un arbre ni une pousse.
        Assert.All(HarvestDrops.Known.Values, n => Assert.False(n.Contains("Sapling") || n.EndsWith("Tree")));
        Assert.All(HarvestDrops.Known.Values.Where(n => n.Contains("Fertile")), n => Assert.EndsWith("Fertile Tree Seed", n));
    }

    // Pendant la coupe, un objet apparaît à côté de l'arbre : tombé de l'arbre, la coupe va au bout ; planté ou inconnu, arrêt définitif.
    [Theory]
    [InlineData(TreeStash, true)]
    [InlineData(FertileSeed, true)]
    [InlineData(FertileSapling, false)]
    [InlineData(123, false)]
    public async Task ObjectAppearingDuringTheCut(int placeable, bool goesOn)
    {
        var h = new EngineHarness();
        h.World.Snapshot = new PlayerSnapshot
        {
            Position = At, Destination = At, Health = 100, Satiation = 50, Stamina = 100, MaxStamina = 100, Resources = [Read(Pine, false, null)],
        };
        CartInfo Cart(int used) => new(77, new ServerPosition(303, 300), false, used, 2, 2 - used)
        {
            Slots = Enumerable.Range(0, 2).Select(i => i < used ? new CargoSlot(1004, 1, 1) : new CargoSlot(null, 0, 1)).ToArray(),
        };
        h.World.Cart = Cart(0);
        h.Skills.Hit = (r, _) =>
        {
            h.World.Update(s => s with { Action = new ActionInfo("Extract", 0, 1000, 1, null), LastExtract = new ExtractInfo(1, 10) });
            h.Clock.At(TimeSpan.FromSeconds(5), () => h.World.Update(s => s with { Resources = [Read(Pine, true, placeable)] }));
            h.Clock.At(TimeSpan.FromSeconds(20), () =>
            {
                if (h.World.Snapshot?.Action is not null)
                {
                    h.World.Update(s => s with { Resources = [], Action = null });
                    h.World.UpdateCart(_ => Cart(1));
                }
            });
            return Task.FromResult(SkillResult.Ok(r.EntityId));
        };
        var stop = await h.RunAsync(new HarvestWoodLoop(4));
        Assert.Equal(goesOn ? 1 : 0, h.Runner.Status.Counters.GetValueOrDefault(HarvestWoodLoop.TreesCut));
        if (goesOn)
        {
            Assert.Equal("plus d'arbre à portée du chariot", stop.Reason);
        }
        else
        {
            Assert.NotEqual(StopKind.Fin, stop.Kind);
        }
    }

    // --- Visée : M ramasserait l'objet qui passe devant la ressource. ---

    private const int W = 1920, H = 1080;

    private static TrunkChoice? Aim(params ServerPosition[] dropped) =>
        Aim(new(1, Shale, "Shale Boulder", 2, "Rock Boulder", new ServerPosition(300, 309), 0), dropped);

    private static TrunkChoice? Aim(NearbyResource target, params ServerPosition[] dropped) => Aim(target, [], dropped);

    private static TrunkChoice? Aim(NearbyResource target, NearbyResource[] others, ServerPosition[] dropped)
    {
        var ground = new GroundMap(
            from x in Enumerable.Range(2, 3)
            from z in Enumerable.Range(2, 3)
            select new TerrainChunk(TerrainChunk.IndexOf(x, z), x, z, 1, new uint[TerrainChunk.Cells], new uint[TerrainChunk.Cells],
                Enumerable.Repeat((short)20, TerrainChunk.Cells).ToArray(), new short[TerrainChunk.Cells]));
        var (cx, cz) = WorldGeometry.OfMoving(At);
        var camera = new GameCamera(new WorldPoint(cx, 20, cz), 0);
        var rock = target with { Health = 100, Planting = PlantingCheck.Clear, ScreenDistance = 3 };
        return TrunkAim.Choose(camera, ground, [rock, .. others], 1, _ => false, TrunkAim.Forbidden(camera, ground, [], W, H), W, H,
            (x, y) => HoverOutline.IsInterface(x / W, y / H), [], dropped);
    }

    [Fact]
    public void DropInFrontOfTheRockIsNeverUnderTheMouse()
    {
        Assert.NotNull(Aim());
        Assert.Null(Aim(new ServerPosition(300, 308)));
        Assert.NotNull(Aim(new ServerPosition(300, 312))); // derrière : la roche reçoit M
        Assert.NotNull(Aim(new ServerPosition(306, 309))); // loin sur le côté
    }

    // Cible basse : une ressource sans modèle mesuré (ici un silex) devant elle recevrait M. Un arbre visé n'est pas gêné : inchangé.
    [Fact]
    public void UnmeasuredResourceInFrontHidesALowTargetOnly()
    {
        static NearbyResource Flint(ServerPosition at) => new(2, 38, "Flint Pile", 1, "Rock Boulder", at, 0) { Health = 100 };
        var shale = new NearbyResource(1, Shale, "Shale Boulder", 2, "Rock Boulder", new ServerPosition(300, 309), 0);
        var pine = new NearbyResource(1, Pine, "Mature Pine Tree", 4, "Tree", new ServerPosition(300, 309), 0);
        Assert.Null(Aim(shale, [Flint(new(300, 307))], []));
        Assert.NotNull(Aim(shale, [Flint(new(312, 309))], []));
        Assert.NotNull(Aim(pine, [Flint(new(300, 307))], []));
    }

    // Un tronc dépasse largement de ces objets : la coupe du bois n'est jamais empêchée par eux.
    [Fact]
    public void DropNeverPreventsAimingAtATree()
    {
        var pine = new NearbyResource(1, Pine, "Mature Pine Tree", 4, "Tree", new ServerPosition(300, 309), 0);
        for (var x = 297; x <= 303; x++)
        {
            for (var z = 306; z <= 312; z++)
            {
                Assert.NotNull(Aim(pine, new ServerPosition(x, z)));
            }
        }
    }
}
