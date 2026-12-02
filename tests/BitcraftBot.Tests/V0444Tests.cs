using BitcraftBot.Core.Overlay;
using BitcraftBot.GameData;
using BitcraftBot.Perception.Capture;
using BitcraftBot.Perception.Screen;
using BitcraftBot.Server;
using BitcraftBot.Server.World;
using Xunit;

namespace BitcraftBot.Tests;

// v0.4.44 (Julien, 02/12) : ce que les outils permettent de récolter, rayon de 40 cases, mémoire de 30 jours,
// souris seulement vers les arbres devant la caméra, boîte du contour par différence, couleurs des paliers.
public class V0444Tests
{
    private const int PyreliteAxe = 1029227885;
    private const int PyrelitePickaxe = 513104323;

    private static readonly Dictionary<int, ToolInfo> Tools = new()
    {
        [PyreliteAxe] = new ToolInfo(PyreliteAxe, HarvestReach.Axe, 3),
        [PyrelitePickaxe] = new ToolInfo(PyrelitePickaxe, HarvestReach.Pickaxe, 3),
    };

    // Ressource 10 + palier : arbre (hache) ; 20 + palier : roche (pioche) ; 99 : sans outil.
    private static readonly Dictionary<int, ExtractionInfo> Extractions = Enumerable.Range(1, 6)
        .SelectMany(t => new[]
        {
            new ExtractionInfo(10 + t, 1, 1, HarvestReach.Axe, t, 2, 0),
            new ExtractionInfo(20 + t, 1, 1, HarvestReach.Pickaxe, t, 3, 0),
        })
        .Append(new ExtractionInfo(99, 1, 1, 0, 0, 0, 0))
        .ToDictionary(e => e.ResourceId);

    [Fact]
    public void ToolOfLevelThreeHarvestsTierOneToThree()
    {
        var reach = HarvestReach.From([PyreliteAxe, PyrelitePickaxe, 12345], Tools);
        Assert.True(reach.CanHarvest(13, Extractions));
        Assert.False(reach.CanHarvest(14, Extractions));
        Assert.True(reach.CanHarvest(23, Extractions));
        Assert.False(reach.CanHarvest(24, Extractions));
        Assert.True(reach.CanHarvest(99, Extractions));
        Assert.Equal(3, reach.MaxTier(HarvestReach.Axe));
        Assert.Contains("Hache niv. 3 : T1 à T3", reach.Describe());
    }

    [Fact]
    public void WithoutPickaxeNoStoneButUnknownToolsHideNothing()
    {
        var axeOnly = HarvestReach.From([PyreliteAxe], Tools);
        Assert.False(axeOnly.CanHarvest(21, Extractions));
        Assert.Null(axeOnly.MaxTier(HarvestReach.Pickaxe));
        Assert.True(HarvestReach.Unknown.CanHarvest(26, Extractions));
        Assert.False(HarvestReach.From([PyreliteAxe], new Dictionary<int, ToolInfo>()).Known);
    }

    [Fact]
    public void RadiusIsFortyCasesAndMemoryKeepsThirtyDays()
    {
        Assert.Equal(40, ServerReader.ResourceRadius / 3);
        Assert.Equal(TimeSpan.FromDays(30), ResourceMemory.KeepFor);
    }

    [Fact]
    public void PointsGoOnlyTowardTreesInFront()
    {
        KnownObject[] objects =
        [
            new("Mature Spruce Tree", -20, KnownKind.Tree, IsTarget: true, Cases: 6),
            new("Mature Spruce Tree", 150, KnownKind.Tree, Cases: 3),
        ];
        var points = OutlinePick.TreePoints(objects, 1920, 1080);
        Assert.NotEmpty(points);
        var predicted = HoverOutline.PredictedFraction(-20) * 1920;
        var margin = OutlinePick.TreeMargin / HoverOutline.HalfFieldOfView * 0.36 * 1920 + 0.035 * 1920;
        Assert.All(points, p => Assert.InRange(p.X, predicted - margin, predicted + margin));
        // Arbre derrière la caméra seulement : aucun point.
        Assert.Empty(OutlinePick.TreePoints([objects[1]], 1920, 1080));
    }

    [Fact]
    public void PointsAvoidTheCartSide()
    {
        KnownObject[] objects =
        [
            new("Mature Spruce Tree", 0, KnownKind.Tree, IsTarget: true, Cases: 5),
            new("chariot ou monture", 8, KnownKind.Vehicle),
        ];
        var points = OutlinePick.TreePoints(objects, 1920, 1080);
        Assert.All(points, p => Assert.True(Math.Abs(OutlinePick.OffsetAt(p.X / 1920.0) - 8) > OutlinePick.TrapMargin));
    }

    [Fact]
    public void CenterOfTheScreenComesFirst()
    {
        // v0.4.45 (Julien) : le milieu de l'écran d'abord, puis on s'écarte.
        KnownObject[] objects =
        [
            new("Young Spruce Tree", 2, KnownKind.Tree, Cases: 2),
            new("Mature Spruce Tree", -35, KnownKind.Tree, IsTarget: true, Cases: 9),
        ];
        var points = OutlinePick.TreePoints(objects, 1920, 1080);
        var first = points[0];
        Assert.InRange(first.X, 960 - 80, 960 + 80);
        Assert.InRange(first.Y, 1080 * 0.45, 1080 * 0.55);
        double Dist((int X, int Y) p) => Math.Abs(p.X / 1920.0 - 0.5) + Math.Abs(p.Y / 1080.0 - 0.5) * 1.6;
        Assert.True(Dist(points[^1]) >= Dist(first));
    }

    private static Frame Blank(int w, int h) =>
        new() { Pixels = new byte[w * h * 4], Width = w, Height = h, CapturedAt = DateTime.Now, Source = new(0, 0, w, h) };

    private static void Green(Frame f, int x, int y)
    {
        var i = (y * f.Width + x) * 4;
        f.Pixels[i] = 80;
        f.Pixels[i + 1] = 190;
        f.Pixels[i + 2] = 20;
        f.Pixels[i + 3] = 255;
    }

    [Fact]
    public void BoxIgnoresGreenAlreadyThereBeforeHover()
    {
        var before = Blank(400, 400);
        var after = Blank(400, 400);
        // Herbe verte déjà là, loin à gauche.
        Green(before, 120, 100);
        Green(after, 120, 100);
        // Contour apparu au survol.
        for (var y = 200; y <= 260; y += 2)
        {
            Green(after, 300, y);
        }
        Assert.Equal(120, OutlinePick.Box(after)!.MinX);
        var box = OutlinePick.Box(after, before)!;
        Assert.Equal(300, box.MinX);
        Assert.Equal(200, box.MinY);
    }

    [Fact]
    public void TierValuesGetTheirOwnColor()
    {
        Assert.Equal(3, OverlayTheme.TierOf("T3"));
        Assert.Equal(10, OverlayTheme.TierOf("T10"));
        Assert.Null(OverlayTheme.TierOf("oui"));
        Assert.Null(OverlayTheme.TierOf("T11"));
        Assert.NotEqual(OverlayTheme.TierRgb(2), OverlayTheme.TierRgb(3));
    }
}
