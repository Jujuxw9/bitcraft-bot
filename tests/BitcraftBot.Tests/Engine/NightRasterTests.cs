using BitcraftBot.Core.Overlay;
using BitcraftBot.Engine;
using BitcraftBot.Server.World;

namespace BitcraftBot.Tests.EngineTests;

// 26/12 : carte de l'onglet Nuit peinte hors de l'interface, règle « jamais près d'un planté » rapide, bouton « Lancer », couleurs du jeu.
public class NightRasterTests
{
    private const int W = 400;
    private const int H = 300;
    private static readonly (int E, int N) Home = (100, 101);
    private static readonly HashSet<(int E, int N)> None = [];

    // Sol plat ; falaise à l'est de E 103.
    private static (short, short)? Ground(int e, int n) => e >= 103 ? ((short)30, (short)0) : ((short)10, (short)0);

    // Couleur propre à chaque case : le pixel dit quelle case il montre.
    private static uint ColorOf((int E, int N) c) => 0xFF000000u | (uint)((c.E & 0xFF) << 16 | (c.N & 0xFF) << 8 | 0x40);

    private static (double X, double Y) Center((int E, int N) c)
    {
        var (e, n) = PathCheck.CenterOf(c.E, c.N);
        return (e, n * NightRaster.Row);
    }

    private static uint[] Paint(double cell, IReadOnlySet<(int E, int N)>? chosen = null, IReadOnlyList<NightDot>? dots = null, int threads = 1, int radius = 40, IReadOnlySet<(int E, int N)>? threatened = null)
    {
        var scene = new NightScene(new NightCells(Home, radius, ColorOf, Ground), None, None, threatened ?? None, chosen ?? None, dots ?? []);
        var px = new uint[W * H];
        var (x, y) = Center(Home);
        NightRaster.Render(scene, x, y, cell, 1, px, W, H, threads);
        return px;
    }

    // Pixel d'un point (écart en cases depuis le centre de la case de départ, nord en haut).
    private static uint At(uint[] px, double cell, double dx, double dy) =>
        px[(int)(H / 2.0 - dy * cell) * W + (int)(W / 2.0 + dx * cell)];

    [Theory]
    [InlineData(5)]
    [InlineData(13.7)]
    public void EveryPixelShowsTheCellOfTheGameRounding(double cell)
    {
        var px = Paint(cell, radius: 60);
        var (vx, vy) = Center(Home);
        var wrong = 0;
        for (var j = 0; j < H; j += 3)
        {
            for (var i = 0; i < W; i += 3)
            {
                var c = PathCheck.CellOf(vx + (i + 0.5 - W / 2.0) / cell, (vy - (j + 0.5 - H / 2.0) / cell) / NightRaster.Row);
                // Falaise : trait rouge par-dessus, vérifié ailleurs.
                wrong += c.E is >= 101 and <= 104 || px[j * W + i] == ColorOf(c) ? 0 : 1;
            }
        }
        Assert.Equal(0, wrong);
    }

    [Fact]
    public void NeighborsAreTheOnesOfTheGameAndOppositesMatch()
    {
        foreach (var c in new[] { (E: 100, N: 100), (E: 100, N: 101) })
        {
            var six = Enumerable.Range(0, NightCells.Directions).Select(k => NightCells.Neighbor(c, k)).ToList();
            Assert.Equal(HexPathfinder.Neighbors(c.E, c.N).OrderBy(x => x), six.OrderBy(x => x));
            for (var k = 0; k < 3; k++)
            {
                Assert.Equal(c, NightCells.Neighbor(six[k], k + 3));
            }
        }
    }

    [Fact]
    public void RedLineOnlyWhereTheCartCannotPass()
    {
        var cells = new NightCells(Home, 40, ColorOf, Ground);
        Assert.True(cells.IsRed((102, 101), 0));
        Assert.True(cells.IsRed((103, 101), 3));
        Assert.False(cells.IsRed((101, 101), 0));

        var px = Paint(40);
        Assert.Equal(0xF03C32u, At(px, 40, 2.5, 0) & 0xFFFFFF);
        Assert.NotEqual(0xF03C32u, At(px, 40, 1.5, 0) & 0xFFFFFF);
    }

    [Fact]
    public void OutsideTheReachStaysEmpty()
    {
        var px = Paint(10, radius: 5);
        Assert.Equal(NightRaster.Background, px[0]);
        Assert.NotEqual(NightRaster.Background, At(px, 10, 0, 0));
    }

    // Écarté = anneau vide, coupable = plein cerclé de blanc : la forme le dit, la couleur reste celle du palier.
    [Fact]
    public void ShapeTellsWhatTheBotWillDo()
    {
        var (x, y) = Center(Home);
        uint[] With(NightDotShape s) => Paint(40, dots: [new NightDot((float)x, (float)y, 0.25f, 0x4C8DFF, s)]);

        Assert.Equal(0x4C8DFFu, At(With(NightDotShape.Cuttable), 40, 0, 0) & 0xFFFFFF);
        Assert.Equal(ColorOf(Home), At(With(NightDotShape.Refused), 40, 0, 0));
        Assert.Equal(0x4C8DFFu, At(With(NightDotShape.Refused), 40, 0.21, 0) & 0xFFFFFF);
        var rim = At(With(NightDotShape.Cuttable), 40, 0.275, 0);
        Assert.True((rim & 0xFF) > 200 && (rim >> 16 & 0xFF) > 200);
    }

    [Fact]
    public void ChosenCellIsLighterAndThreadsChangeNothing()
    {
        var chosen = new HashSet<(int E, int N)> { Home };
        var (x, y) = Center((101, 101));
        NightDot[] dots = [new((float)x, (float)y, 0.25f, 0x4C8DFF, NightDotShape.Cuttable)];
        var one = Paint(40, chosen, dots);
        Assert.True((At(one, 40, 0, 0) & 0xFF) > 0x60);
        Assert.Equal(one, Paint(40, chosen, dots, threads: 4));
    }

    [Fact]
    public void CellsAnEnemyCanReachAreRedder()
    {
        var px = Paint(40, threatened: new HashSet<(int E, int N)> { Home });
        Assert.True((At(px, 40, 0, 0) >> 16 & 0xFF) > (ColorOf(Home) >> 16 & 0xFF) + 20);
        Assert.Equal(ColorOf((101, 101)), At(px, 40, 1, 0));
    }

    // Même réponse que la comparaison de tout avec tout, l'ancienne façon.
    [Fact]
    public void FastPlantedGuardAnswersLikeTheFullComparison()
    {
        var random = new Random(26);
        var all = Enumerable.Range(1, 1500).Select(i => new NearbyResource((ulong)i, 27, random.Next(4) == 0 ? "Fertile Pine Tree" : "Mature Spruce Tree", 2, "Tree",
            new ServerPosition(random.Next(-90, 90), random.Next(-90, 90)), 0) { Health = 100, Planting = PlantingCheck.Clear }).ToList();
        var guard = new PlantedGuard();
        var found = 0;
        foreach (var r in all)
        {
            var slow = all.Where(o => PlantedGuard.Blocks(o, r)).MinBy(o => o.Position.ScreenDistanceTo(r.Position));
            Assert.Equal(slow?.EntityId, guard.Near(all, r)?.EntityId);
            found += slow is null ? 0 : 1;
        }
        Assert.InRange(found, 1, all.Count);
    }

    private static CutAreaCount Count(int cells, int total, int kept, int notWild = 0, int check = 0) =>
        new(4, cells, total, kept, 0, notWild, 0, 0, 0, 0, check);

    [Fact]
    public void LaunchNeedsCellsWithATreeTheBotMayCut()
    {
        Assert.Null(NightLaunch.WhyNot(Count(3, 4, 1, 3), HarvestKind.Bois));
        Assert.Null(NightLaunch.WhyNot(Count(3, 1, 0, check: 1), HarvestKind.Bois));
        Assert.Contains("pas encore lus", NightLaunch.WhyNot(null, HarvestKind.Bois));
        Assert.Contains("aucune case choisie", NightLaunch.WhyNot(Count(0, 0, 0), HarvestKind.Bois));
        Assert.Contains("aucun arbre T4 connu", NightLaunch.WhyNot(Count(3, 0, 0), HarvestKind.Bois));
        Assert.Contains("2 plantés ou pas sauvages", NightLaunch.WhyNot(Count(3, 2, 0, 2), HarvestKind.Bois));
        Assert.NotNull(NightLaunch.WhyNot(Count(3, 4, 1), HarvestKind.Pierre));
    }

    // Julien, 26/12 : T1 gris, T3 vert, T4 bleu, comme dans son inventaire.
    [Fact]
    public void TierColorsAreTheOnesOfTheGame()
    {
        var (t1, t3, t4) = (OverlayTheme.TierRgb(1), OverlayTheme.TierRgb(3), OverlayTheme.TierRgb(4));
        Assert.InRange(Math.Max(t1.R, Math.Max(t1.G, t1.B)) - Math.Min(t1.R, Math.Min(t1.G, t1.B)), 0, 20);
        Assert.True(t3.G > t3.R && t3.G > t3.B);
        Assert.True(t4.B > t4.R && t4.B > t4.G);
        Assert.Equal(10, Enumerable.Range(1, 10).Select(OverlayTheme.TierRgb).Distinct().Count());
    }
}
