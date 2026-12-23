using BitcraftBot.Engine;
using BitcraftBot.Perception.Screen;
using BitcraftBot.Server.Aim;
using BitcraftBot.Server.World;

namespace BitcraftBot.Tests.EngineTests;

// 22/12 (premier essai du cycle, « aucune place sur du sol libre à l'écran » près du stash) : où le bot peut cliquer au sol.
public class GroundClickTests
{
    private static readonly ServerPosition Me = new(3 * 112.2, 3 * 112.4);

    private static GroundMap Flat { get; } = new([new TerrainChunk(TerrainChunk.IndexOf(3, 3), 3, 3, TerrainChunk.Overworld,
        new uint[TerrainChunk.Cells], new uint[TerrainChunk.Cells], new short[TerrainChunk.Cells], new short[TerrainChunk.Cells])]);

    private static ServerPosition At(ServerPosition from, double bearing, double cases) =>
        new(from.X + 3 * cases * Math.Sin(bearing * Math.PI / 180), from.Z + 3 * cases * Math.Cos(bearing * Math.PI / 180));

    private static IReadOnlyList<GroundPlace> Places(ServerPosition me, double heading, bool driving, IEnumerable<ServerPosition> targets,
        IEnumerable<ServerPosition>? vehicles = null, IEnumerable<ServerPosition>? resources = null, bool walkOnly = false)
    {
        var (x, z) = WorldGeometry.OfMoving(me);
        return GroundClick.Places(new GameCamera(new WorldPoint(x, 0, z), heading, driving), Flat, vehicles ?? [], resources ?? [], targets,
            1920, 1080, HoverOutline.IsInterface, walkOnly);
    }

    // Fuite tout droit : le grand pas (10 cases) se voit à l'écran, à pied ou chariot tiré.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void TheLongFleeStepIsClickableStraightAhead(bool driving)
    {
        var place = Places(Me, 0, driving, WalkRule.GroundTargets(Me, At(Me, 0, 20), WalkRule.FleeSteps));
        Assert.NotEmpty(place);
        Assert.Equal(10, place[0].Target.ScreenDistanceTo(Me), 1);
    }

    // Vers n'importe quelle direction, de 1 à 6 cases, à pied ou en tirant le chariot : une place se voit tout de suite, ou bien après un
    // petit pas vers le but, qui tourne le personnage et la caméra.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void EveryDirectionIsReachableAfterAtMostOneTurn(bool driving)
    {
        var turns = 0;
        for (var angle = 0; angle < 360; angle += 15)
        {
            // Moins d'une case : le bot ne marche pas (WalkRule.HereCases).
            foreach (var cases in new[] { 1, 1.5, 2, 3, 6 })
            {
                var goal = At(Me, angle, cases);
                var steps = cases > 3 ? WalkRule.FleeSteps : WalkRule.GroundSteps(cases);
                if (Places(Me, 0, driving, WalkRule.GroundTargets(Me, goal, steps)).Count > 0)
                {
                    continue;
                }
                turns++;
                var turn = Places(Me, 0, driving, GroundClick.TurnTargets(Me, goal));
                Assert.True(turn.Count > 0, $"aucun pas pour se tourner vers {angle}°, {cases} cases");
                var there = turn[0].Target;
                if (there.ScreenDistanceTo(goal) < WalkRule.HereCases)
                {
                    continue; // Déjà sur place après le petit pas.
                }
                var heading = WorldGeometry.Bearing(WorldGeometry.OfMoving(Me), WorldGeometry.OfMoving(there));
                Assert.True(Places(there, heading, driving, WalkRule.GroundTargets(there, goal, steps)).Count > 0,
                    $"toujours rien vers {angle}°, {cases} cases, après s'être tourné");
            }
        }
        // Sans le pas pour se tourner, ces marches échouaient toutes.
        Assert.True(turns > 5, $"{turns} demi-tours");
    }

    // Marcher derrière le chariot posé (Maj+B) quand il est dans le dos du personnage.
    [Fact]
    public void TheSideOfACartBehindTheCharacterIsReachable()
    {
        var cart = At(Me, 180, 2.5);
        var goal = VehicleRule.GrabSpots(new VehicleInfo(1, 1, "Cart", VehicleKind.Cart, true, cart, false, null), null, Me)[0];
        var targets = WalkRule.GroundTargets(Me, goal, WalkRule.GroundSteps(Me.ScreenDistanceTo(goal)));
        Assert.DoesNotContain(Places(Me, 0, false, targets, [cart]), p => p.Target.ScreenDistanceTo(goal) < 0.6);
        var there = GroundClick.TurnTargets(Me, goal)[0];
        Assert.NotEmpty(Places(Me, 0, false, [there], [cart]));
        Assert.NotEmpty(Places(there, 180, false, targets, [cart]));
    }

    // Sol couvert de ressources : permis seulement si le clic gauche ne fait que marcher, et les places libres d'abord.
    [Fact]
    public void CrowdedGroundIsUsedOnlyWhenTheLeftClickOnlyWalks()
    {
        ServerPosition far = At(Me, 0, 10), near = At(Me, 20, 8);
        ServerPosition Tree(ServerPosition p) => new(Math.Round(p.X), Math.Ceiling(p.Z) + 3);
        var (nextToFar, nextToNear) = (Tree(far), Tree(near));
        Assert.Empty(Places(Me, 0, false, [far, near], resources: [nextToFar, nextToNear]));
        Assert.Equal(new[] { far, near }, Places(Me, 0, false, [far, near], resources: [nextToFar, nextToNear], walkOnly: true).Select(p => p.Target));
        // La case même d'une ressource : jamais.
        Assert.Empty(Places(Me, 0, false, [far], resources: [new ServerPosition(Math.Round(far.X), Math.Round(far.Z))], walkOnly: true));
        Assert.Equal(new[] { near, far }, Places(Me, 0, false, [far, near], resources: [nextToFar], walkOnly: true).Select(p => p.Target));
    }

    // Se tourner vers l'arbre ou le stash : possible aussi en tirant le chariot, qui cache le sol juste devant le personnage.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void FacingStepIsVisibleEvenWithTheCartHeld(bool driving) =>
        Assert.NotEmpty(Places(Me, 0, driving, StepPlanner.FaceSteps.Select(d => At(Me, 0, d)), driving ? [Me] : []));

    // Règle de Julien : jamais la souris sur le chariot, même si le clic ne ferait que marcher.
    [Fact]
    public void TheCartStaysForbidden()
    {
        var cart = At(Me, 0, 2);
        Assert.Empty(Places(Me, 0, false, [cart], [cart], walkOnly: true));
    }

    // La chèvre arrivée sous la souris pendant les survols : pas de clic.
    [Fact]
    public void AVehicleThatWalkedUnderTheMouseIsSeen()
    {
        var target = At(Me, 0, 4);
        var place = Places(Me, 0, false, [target])[0];
        var (x, z) = WorldGeometry.OfMoving(Me);
        var camera = new GameCamera(new WorldPoint(x, 0, z), 0);
        bool On(ServerPosition now, ServerPosition goat) => GroundClick.OnVehicle(camera, Flat, Me, now, [goat], 1920, 1080, place.X, place.Y);
        Assert.False(On(Me, At(Me, 90, 4)));
        Assert.True(On(Me, target));
        // Au bord du chariot : permis sur du sol dégagé, refusé si la place montre un contour (marge).
        var beside = At(Me, 8, 4.1);
        Assert.False(On(Me, beside));
        Assert.True(GroundClick.OnVehicle(camera, Flat, Me, Me, [beside], 1920, 1080, place.X, place.Y, GroundClick.CoveredMargin));
        var ahead = At(Me, 0, 1);
        Assert.True(On(ahead, At(ahead, 0, 4)));
    }

    [Fact]
    public void LeftClickOnlyWalksIsReadFromTheKeybinds()
    {
        static GameKeyActionDef Action(string name) => GameKeybindCatalog.All.First(a => a.Name == name);
        static GameSettingsReport Report(string? action = null, int binding = 0, string path = "") => GameSettingsInventory.Build(
            n => action is not null && n == GameSettingsInventory.OverridePrefix + Action(action).Id
                ? $"{{\"bindings\":[{{\"action\":\"x\",\"id\":\"{Action(action).Bindings[binding].Id}\",\"path\":\"{path}\"}}]}}" : null, true);

        Assert.True(GameSettingsNeeds.LeftClickOnlyWalks(Report()));
        Assert.False(GameSettingsNeeds.LeftClickOnlyWalks(Report("Move To Cursor", 3, "<Mouse>/rightButton")));
        Assert.False(GameSettingsNeeds.LeftClickOnlyWalks(Report("Target + Move + Interact", 3, "<Mouse>/leftButton")));
        Assert.False(GameSettingsNeeds.LeftClickOnlyWalks(Report("Interact", 7, "<Mouse>/leftButton")));
        Assert.False(GameSettingsNeeds.LeftClickOnlyWalks(Report("Target", 3, "<Mouse>/leftButton")));
        // Une seule clé illisible : on ne sait plus ce que fait le clic gauche.
        Assert.False(GameSettingsNeeds.LeftClickOnlyWalks(GameSettingsInventory.Build(
            n => n == GameSettingsInventory.OverridePrefix + Action("Interact").Id ? throw new IOException() : null, true)));
        Assert.False(GameSettingsNeeds.LeftClickOnlyWalks(Report() with { RegistryFound = false }));
    }

    // La case lue est celle du jeu (arrondi hexagonal) : elle est la même que pour la visée, et son centre retombe sur elle.
    [Fact]
    public void ReliefIsReadInTheGameCell()
    {
        Assert.Equal((100, 100), PathCheck.CellOf(100, 100));
        Assert.Equal((100, 100), PathCheck.CellOf(99.7, 99.8));   // partie entière : (99, 99)
        Assert.Equal((100, 101), PathCheck.CellOf(100.5, 101));
        Assert.Equal((100, 101), PathCheck.CellOf(100.4, 100.8)); // partie entière : (100, 100)
        for (var e = 90; e < 110; e++)
        {
            for (var n = 90; n < 110; n++)
            {
                var (ce, cn) = PathCheck.CenterOf(e, n);
                Assert.Equal((e, n), PathCheck.CellOf(ce, cn));
                Assert.All(HexPathfinder.Neighbors(e, n), v =>
                {
                    var (ve, vn) = PathCheck.CenterOf(v.E, v.N);
                    Assert.Equal(15 * 2 / Math.Sqrt(3), Math.Sqrt(Math.Pow((ve - ce) * 3 * WorldGeometry.CellX, 2) + Math.Pow((vn - cn) * 15, 2)), 6);
                });
            }
        }
        // Falaise sur la seule case (100, 101) : une ligne qui la traverse est refusée.
        Assert.False(PathCheck.CheckGround(100.5, 99.8, 100.5, 101, (e, n) => (e, n) == (100, 101) ? ((short)9, (short)0) : ((short)0, (short)0)).Allowed);
    }
}
