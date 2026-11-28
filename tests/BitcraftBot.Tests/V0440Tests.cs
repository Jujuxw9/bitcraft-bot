using BitcraftBot.Perception.Screen;
using Xunit;

namespace BitcraftBot.Tests;

// v0.4.40 : recherche de l'arbre à l'écran plus serrée (un tronc de bouleau fait environ 90 pixels de large).
public class V0440Tests
{
    [Fact]
    public void ColumnsAreCloserThanATrunk()
    {
        var points = HoverOutline.Points(0, 1920, 1080);
        var columns = points.Where(p => p.Y == 518).Select(p => p.X).OrderBy(x => x).ToList();
        Assert.True(columns.Count >= 7);
        for (var i = 1; i < columns.Count; i++)
        {
            Assert.True(columns[i] - columns[i - 1] <= 70, $"{columns[i - 1]} → {columns[i]}");
        }
    }

    [Fact]
    public void PointsStayBoundedAndOrdered()
    {
        var points = HoverOutline.Points(20, 1920, 1080);
        Assert.InRange(points.Count, 20, HoverOutline.MaxPoints);
        Assert.Equal((int)Math.Round(HoverOutline.PredictedFraction(20) * 1920), points[0].X);
    }
}
