using BitcraftBot.Engine;
using BitcraftBot.Perception.Screen;
using BitcraftBot.Server.Aim;
using BitcraftBot.Server.World;

namespace BitcraftBot.Tests;

// 22/12 : de l'arrivée près d'un arbre à sa chute, avec les règles exactes du jeu (portée du butin, forme sous la souris, clic au sol).
public class AimAndCutEngineTests
{
    private const int W = 1920, H = 1080;
    private static readonly ServerPosition Me = new(300, 300);

    private static GroundMap Flat() => new(
        from x in Enumerable.Range(2, 3)
        from z in Enumerable.Range(2, 3)
        select new TerrainChunk(TerrainChunk.IndexOf(x, z), x, z, 1, new uint[TerrainChunk.Cells], new uint[TerrainChunk.Cells],
            Enumerable.Repeat((short)20, TerrainChunk.Cells).ToArray(), new short[TerrainChunk.Cells]));

    private static GameCamera Camera()
    {
        var (x, z) = WorldGeometry.OfMoving(Me);
        return new GameCamera(new WorldPoint(x, 20, z), 0);
    }

    private static NearbyResource Pine(ulong id, double x, double z) => Res(id, x, z, "Young Pine Tree", 16, 4, "Tree");

    private static NearbyResource Res(ulong id, double x, double z, string name, int resource, int tier, string? tag) =>
        new(id, resource, name, tier, tag, new ServerPosition(x, z), 0)
        {
            Health = 100, Planting = PlantingCheck.Clear, ScreenDistance = new ServerPosition(x, z).ScreenDistanceTo(Me),
        };

    private static TrunkChoice? Choose(ulong wanted, IReadOnlyList<ServerPosition> placed, params NearbyResource[] trees) =>
        TrunkAim.Choose(Camera(), Flat(), trees, wanted, _ => false, TrunkAim.Forbidden(Camera(), Flat(), [], W, H), W, H,
            (x, y) => HoverOutline.IsInterface(x / W, y / H), placed);

    [Theory]
    [InlineData(300, 315, true)]   // 15 rangées au nord
    [InlineData(300, 316, false)]
    [InlineData(315, 300, true)]   // 15 cases à l'est
    [InlineData(316, 300, false)]
    [InlineData(313, 306, false)]  // en biais : 14,3 à vol d'oiseau (4,8 cases de l'écran), mais 16 pas pour le jeu
    [InlineData(312, 306, true)]
    public void LootReachIsCountedInHexSteps(int x, int z, bool reached) =>
        Assert.Equal(reached, LootRange.Reaches(new ServerPosition(300, 300), new ServerPosition(x, z)));

    [Fact]
    public void TreeWhoseLogsWouldFallOnTheGroundIsNotChosen()
    {
        var tree = Pine(1, 300, 300);
        var cart = new ServerPosition(313, 306);
        Assert.True(tree.Position.ScreenDistanceTo(cart) <= TreeChooser.CartRadius);
        Assert.Null(TreeChooser.Choose([tree], 4, Me, cart, new HashSet<ulong>()));
        Assert.NotNull(TreeChooser.Choose([tree], 4, Me, new ServerPosition(312, 306), new HashSet<ulong>()));
    }

    [Fact]
    public void NeighbourMustReachTheSameVehicles()
    {
        ServerPosition cart = new(290, 300), goat = new(310, 300), wanted = new(300, 300);
        Assert.True(LootRange.SameVehicles(wanted, new(302, 300), [cart, goat]));
        // La chèvre l'atteint, pas le chariot.
        Assert.False(LootRange.SameVehicles(wanted, new(308, 300), [cart, goat]));
    }

    // Arbre planté sur la ligne de visée, à plus de 3 cases de l'arbre voulu : il recevrait le coup.
    [Theory]
    [InlineData("Planted Pine Tree", 3011009, 4)]
    [InlineData("Fully Grown Oak Tree", 1012010, 1)]
    [InlineData("Fertile Mature Oak Tree", 999, 1)]
    public void PlantedTreeInFrontOrBehindIsNeverUnderTheMouse(string name, int id, int tier)
    {
        var tree = Pine(1, 300, 310);
        Assert.NotNull(Choose(1, [], tree));
        Assert.Null(Choose(1, [], tree, Res(2, 300, 300.0 - 1, name, id, tier, "Tree")));
        Assert.Null(Choose(1, [], tree, Res(2, 300, 320, name, id, tier, "Tree")));
        // Loin sur le côté : l'arbre voulu reste visable.
        Assert.NotNull(Choose(1, [], tree, Res(2, 318, 310, name, id, tier, "Tree")));
        Assert.True(HarvestWoodLoop.PlantedGuardCases < 10 / 3.0);
    }

    // Une pousse plantée porte l'étiquette Sapling, pas Tree : gardée comme un arbre planté. Une pousse sauvage ne l'est pas.
    [Theory]
    [InlineData("Planted Pine Sapling", 3010009, true)]
    [InlineData("Growing Oak Sapling", 1010008, true)]
    [InlineData("Fertile Pine Tree Sapling", 3990001, true)]
    [InlineData("Oak Sapling", 5, false)]
    public void PlantedSaplingIsGuardedLikeAPlantedTree(string name, int id, bool guarded)
    {
        var tree = Pine(1, 300, 310);
        foreach (var z in new[] { 305, 320 })
        {
            Assert.Equal(guarded, Choose(1, [], tree, Res(2, 300, z, name, id, 4, "Sapling")) is null);
        }
        var near = Res(2, 300, 318, name, id, 4, "Sapling");
        foreach (var kind in Enum.GetValues<HarvestKind>())
        {
            Assert.Equal(guarded, HarvestWoodLoop.NearPlanted([tree, near], tree, kind));
        }
    }

    // Après un repos, M ne repart jamais sur une plantation, même frappée d'abord par Julien.
    [Theory]
    [InlineData("Planted Pine Sapling", 3010009, "Sapling", false)]
    [InlineData("Planted Pine Tree", 3011009, "Tree", false)]
    [InlineData("Fertile Pine Tree Sapling", 3990001, "Sapling", false)]
    [InlineData("ressource n° 5", 5, null, false)]
    [InlineData("Young Pine Tree", 16, "Tree", true)]
    [InlineData("Oak Sapling", 8, "Sapling", true)]
    public void ResumeNeverPressesOnAPlantation(string name, int id, string? tag, bool pressed)
    {
        var t0 = new DateTimeOffset(2026, 12, 22, 0, 0, 0, TimeSpan.Zero);
        var click = new ClickPoint(900, 500, t0.AddSeconds(-1), Me, 0);
        ResumeInput In(double seconds, bool cutting, double stamina) => new()
        {
            Now = t0.AddSeconds(seconds), Enabled = true, Action = cutting ? new ActionInfo("Extract", 0, 1000, 2, null) : null,
            Position = Me, Stamina = stamina, MaxStamina = 98, Resources = [Res(2, 300, 303, name, id, 4, tag)], LastClick = click,
        };
        var resume = new HarvestResume();
        resume.Update(In(0, true, 50));
        resume.Update(In(1, false, 2));
        Assert.Equal(pressed, resume.Update(In(60, false, 97)).Step == ResumeStep.Interact);
    }

    // Chèvre restée sur le point de reprise : annonce, attente, 3 relances au plus, puis plus rien ; une vieille attente est oubliée.
    [Fact]
    public void VehicleStayingOnTheResumePointIsRetriedThreeTimesAtMost()
    {
        var v = new VehicleOnPoint();
        var t = new DateTimeOffset(2026, 12, 22, 0, 0, 0, TimeSpan.Zero);
        var steps = Enumerable.Range(0, 300).Select(s => v.See(1, t.AddSeconds(s))).ToList();
        Assert.Equal(VehicleOnPointStep.Annoncer, steps[0]);
        Assert.Equal(VehicleOnPointStep.Attendre, steps[29]);
        Assert.Equal(VehicleOnPointStep.Relancer, steps[30]);
        Assert.Equal(3, steps.Count(s => s == VehicleOnPointStep.Relancer));
        Assert.Single(steps, VehicleOnPointStep.Abandonner);
        v.Clear();
        Assert.Equal(VehicleOnPointStep.Annoncer, v.See(1, t.AddSeconds(301)));
        Assert.Equal(VehicleOnPointStep.Annoncer, v.See(1, t.AddSeconds(400)));
    }

    [Fact]
    public void PlacedObjectOrUnknownResourceIsNeverUnderTheMouse()
    {
        var tree = Pine(1, 300, 310);
        Assert.Null(Choose(1, [new ServerPosition(300, 320)], tree));
        Assert.Null(Choose(1, [], tree, Res(2, 300, 320, "ressource n° 5", 5, 0, null)));
    }

    // Arbre sauvage sans modèle mesuré : il cache ce qui est derrière lui, pas ce qui est devant.
    [Fact]
    public void WildTreeWithoutMeasuredShapeHidesWhatIsBehind()
    {
        var tree = Pine(1, 300, 310);
        Assert.Null(Choose(1, [], tree, Res(2, 300, 305, "Dead Tree", 11, 1, "Tree")));
        Assert.NotNull(Choose(1, [], tree, Res(2, 300, 320, "Dead Tree", 11, 1, "Tree")));
    }

    [Fact]
    public void NeighbourNextToAPlantedTreeIsRefused()
    {
        var tree = Pine(1, 300, 310);
        var planted = Res(2, 300, 318, "Planted Pine Tree", 3011009, 4, "Tree");
        Assert.True(HarvestWoodLoop.NearPlanted([tree, planted], tree, HarvestKind.Bois));
        Assert.False(HarvestWoodLoop.NearPlanted([tree, planted with { Position = new(300, 330) }], tree, HarvestKind.Bois));
    }

    // Clic gauche : le sol dégagé d'abord, le sol couvert ensuite, jamais une case prise.
    [Fact]
    public void GroundClickPrefersFreeGroundButNeverGivesUpInAForest()
    {
        ServerPosition target = new(300, 300);
        Assert.Equal(GroundSpot.Libre, GroundClick.Judge(target, false, []));
        Assert.Equal(GroundSpot.Encombree, GroundClick.Judge(target, true, [new(300, 306)]));
        Assert.Equal(GroundSpot.Occupee, GroundClick.Judge(target, true, [new(301, 301)]));
        Assert.Equal([2, 4, 3], GroundClick.Order([(1, GroundSpot.Occupee), (3, GroundSpot.Encombree), (2, GroundSpot.Libre), (4, GroundSpot.Libre)], 4));
        Assert.Equal([3], GroundClick.Order([(1, GroundSpot.Occupee), (3, GroundSpot.Encombree)], 4));
    }
}
