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
    public void TierValuesGetTheirOwnColor()
    {
        Assert.Equal(3, OverlayTheme.TierOf("T3"));
        Assert.Equal(10, OverlayTheme.TierOf("T10"));
        Assert.Null(OverlayTheme.TierOf("oui"));
        Assert.Null(OverlayTheme.TierOf("T11"));
        Assert.NotEqual(OverlayTheme.TierRgb(2), OverlayTheme.TierRgb(3));
    }
}
