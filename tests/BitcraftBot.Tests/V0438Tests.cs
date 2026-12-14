using BitcraftBot.Perception.Screen;
using Xunit;

namespace BitcraftBot.Tests;

// v0.4.38 : premier coup donné par le bot (survol, contour vert du jeu, M, confirmation par le serveur).
public class V0438Tests
{
    private static string Capture(string name) => Path.Combine(HudReaderReferenceTests.FindRepoRoot(), "images", "analyse", name);

    [Fact]
    public void OutlineColour()
    {
        Assert.True(HoverOutline.IsOutlineGreen(10, 195, 70));
        Assert.True(HoverOutline.IsOutlineGreen(40, 195, 85));
        Assert.False(HoverOutline.IsOutlineGreen(100, 175, 80)); // herbe claire
        Assert.False(HoverOutline.IsOutlineGreen(40, 120, 40));  // feuillage sombre
        Assert.False(HoverOutline.IsOutlineGreen(30, 200, 200)); // cyan
    }
}
