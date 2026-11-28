using BitcraftBot.Perception.Screen;
using Xunit;

namespace BitcraftBot.Tests;

// v0.4.38 : premier coup donné par le bot (survol, contour vert du jeu, M, confirmation par le serveur).
public class V0438Tests
{
    private static string Capture(string name) => Path.Combine(HudReaderReferenceTests.FindRepoRoot(), "images", "analyse", name);

    [Fact]
    public async Task OutlineSeenOnHoveredTrunkOnly()
    {
        // 22/11 : à 21:02:54 la souris survole le tronc (contour vert) ; à 21:02:46, rien n'est survolé.
        var hovered = HoverOutline.Count(await HudReaderReferenceTests.LoadFrameAsync(Capture("20261122_analyse_capture-bot_210254.png")));
        var plain = HoverOutline.Count(await HudReaderReferenceTests.LoadFrameAsync(Capture("20261122_analyse_capture-bot_210246.png")));
        Assert.True(hovered - plain >= HoverOutline.AppearThreshold * 3, $"{hovered} contre {plain}");
        Assert.True(plain < HoverOutline.AppearThreshold);
    }

    [Fact]
    public async Task BrightMeadowGrassIsNotOutline()
    {
        // 23/11 à 19:33 : prairie très verte, aucun objet survolé.
        var meadow = HoverOutline.Count(await HudReaderReferenceTests.LoadFrameAsync(Capture("20261123_analyse_capture-bot_193332.png")));
        Assert.True(meadow < HoverOutline.AppearThreshold, $"{meadow}");
    }

    [Fact]
    public void OutlineColour()
    {
        Assert.True(HoverOutline.IsOutlineGreen(10, 195, 70));
        Assert.True(HoverOutline.IsOutlineGreen(40, 195, 85));
        Assert.False(HoverOutline.IsOutlineGreen(100, 175, 80)); // herbe claire
        Assert.False(HoverOutline.IsOutlineGreen(40, 120, 40));  // feuillage sombre
        Assert.False(HoverOutline.IsOutlineGreen(30, 200, 200)); // cyan
    }

    [Fact]
    public void BearingAndOffset()
    {
        Assert.Equal(0, HoverOutline.Bearing(0, 5), 6);
        Assert.Equal(90, HoverOutline.Bearing(5, 0), 6);
        Assert.Equal(180, HoverOutline.Bearing(0, -5), 6);
        Assert.Equal(270, HoverOutline.Bearing(-5, 0), 6);
        Assert.Equal(20, HoverOutline.Offset(10, 350), 6);
        Assert.Equal(-20, HoverOutline.Offset(350, 10), 6);
        Assert.Equal(180, Math.Abs(HoverOutline.Offset(180, 0)), 6);
        Assert.True(HoverOutline.InView(40));
        Assert.False(HoverOutline.InView(-90));
    }

    [Fact]
    public void PointsFollowTheTreeSideAndAvoidTheInterface()
    {
        var right = HoverOutline.Points(30, 1920, 1080);
        var left = HoverOutline.Points(-30, 1920, 1080);
        Assert.NotEmpty(right);
        Assert.True(right[0].X > 960);
        Assert.True(left[0].X < 960);
        Assert.True(right.Count <= HoverOutline.MaxPoints);
        foreach (var (x, y) in right.Concat(left).Concat(HoverOutline.Points(0, 1920, 1080)))
        {
            Assert.False(HoverOutline.IsInterface(x / 1920.0, y / 1080.0), $"({x}, {y})");
        }
        var center = HoverOutline.Points(0, 1920, 1080)[0];
        Assert.Equal((960, 518), center);
    }
}
