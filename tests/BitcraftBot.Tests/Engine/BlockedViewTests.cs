using BitcraftBot.Perception.Capture;
using BitcraftBot.Perception.Screen;
using BitcraftBot.Server.Aim;
using BitcraftBot.Server.World;
using BitcraftBot.Tests.Replay;
using Xunit;

namespace BitcraftBot.Tests.Engine;

// Essai du 23/12 : premier coup raté parce que le feuillage d'un arbre bouchait la vue.
public class BlockedViewTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 23, 20, 4, 40, TimeSpan.Zero);

    // Images de l'essai (PC de Julien seulement ; ailleurs, rien n'est vérifié).
    [Theory]
    [InlineData("20261223_analyse_premier-coup-depart_210440", true)]
    [InlineData("20261223_analyse_premier-coup-depart_210459", true)]
    [InlineData("20261223_analyse_premier-coup-depart_210432", false)]
    [InlineData("20261223_analyse_premier-coup-depart_210513", false)]
    [InlineData("20261223_analyse_premier-coup-depart_210900", false)]
    [InlineData("20261223_analyse_premier-coup-depart_210916", false)]
    [InlineData("20261221_analyse_points-arbres_211008", false)]
    public async Task RealImagesAreJudgedRight(string name, bool blocked)
    {
        if (ReplayCaptures.Analyse(name) is { } path)
        {
            Assert.Equal(blocked, ViewBlock.IsBlocked(await ReplayCaptures.LoadAsync(path)));
        }
    }

    // Image unie (feuillage de tout près), puis détails dans une partie de l'image.
    private static Frame Scene(Func<int, int, bool> detailed)
    {
        const int w = 1920, h = 1080;
        var px = new byte[w * h * 4];
        for (var y = 0; y < h; y++)
        {
            for (var x = 0; x < w; x++)
            {
                var v = detailed(x, y) && (x / 5 + y / 5) % 2 == 0 ? 60 : 18;
                var i = (y * w + x) * 4;
                (px[i], px[i + 1], px[i + 2], px[i + 3]) = ((byte)v, (byte)(v + 2), (byte)v, 255);
            }
        }
        return new Frame { Pixels = px, Width = w, Height = h, CapturedAt = DateTime.Now, Source = new ScreenRect(0, 0, w, h) };
    }

    [Fact]
    public void FlatFoliageBlocksTheView() => Assert.True(ViewBlock.IsBlocked(Scene((_, y) => y > 640)));

    [Fact]
    public void NormalSceneIsFree() => Assert.False(ViewBlock.IsBlocked(Scene((_, _) => true)));

    // Ciel de nuit ou eau unis en haut, mais personnage visible : vue libre. Et l'inverse.
    [Fact]
    public void BothZonesMustBeFlat()
    {
        Assert.False(ViewBlock.IsBlocked(Scene((_, y) => y > 420)));
        Assert.False(ViewBlock.IsBlocked(Scene((_, y) => y < 420)));
    }

    private static ServerPosition At(double east, double north) => new(east * 3, north * 3);

    private static GameCamera Facing(ServerPosition me, ServerPosition tree)
    {
        var (x, z) = WorldGeometry.OfMoving(me);
        return new GameCamera(new WorldPoint(x, 0, z), WorldGeometry.Bearing((x, z), WorldGeometry.OfFixed(tree)), Driving: true);
    }

    [Fact]
    public void BlindPlaceIsAvoidedThenForgotten()
    {
        var (me, tree) = (At(6803, 9392), At(6804, 9390));
        var views = new BlockedViews();
        Assert.False(views.Blocks(me, tree, true, Now));
        views.Remember(Facing(me, tree), Now);
        Assert.True(views.Blocks(me, tree, true, Now));
        Assert.False(views.Blocks(me, tree, true, Now + BlockedViews.Keep + TimeSpan.FromSeconds(1)));
    }

    // Il reste toujours des places pour voir le même arbre d'un autre côté.
    [Fact]
    public void OtherSidesOfTheTreeStayOpen()
    {
        var (me, tree) = (At(6803, 9392), At(6804, 9390));
        var views = new BlockedViews();
        views.Remember(Facing(me, tree), Now);
        var goals = StepPlanner.Goals(me, tree, null, towing: true);
        var open = goals.Where(g => !views.Blocks(g, tree, true, Now)).ToList();
        Assert.InRange(open.Count, goals.Count / 2, goals.Count - 1);
    }

    // La caméra est derrière le personnage : au sud quand il regarde le nord.
    [Fact]
    public void CameraStandsBehindTheCharacter()
    {
        var (x, z) = new GameCamera(new WorldPoint(100, 0, 200), 0).GroundSpot;
        Assert.Equal(100, x, 6);
        Assert.Equal(200 - 53 * Math.Cos(32 * Math.PI / 180), z, 6);
    }
}
