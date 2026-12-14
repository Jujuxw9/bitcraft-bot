using BitcraftBot.Core.Overlay;
using Xunit;

namespace BitcraftBot.Tests;

// Chantier overlay, étape 3 : placement du panneau selon la position choisie (v0.5.7 : panneau du moteur, D-133).
public class OverlayStep3Tests
{
    [Fact]
    public void LeftPanelSitsAtTheLeftEdgeAndIsCenteredInHeight()
    {
        var (x, y) = OverlayLayout.PanelOrigin(OverlayPosition.Left, 0, 0, 1920, 1080, 345, 400);
        Assert.Equal(OverlayLayout.EdgeMargin, x);
        var top = 1080 * OverlayLayout.TopFree;
        var free = OverlayLayout.MaxPanelHeight(1080);
        Assert.Equal(Math.Round(top + (free - 400) / 2), y);
    }

    [Fact]
    public void RightPanelTouchesTheRightMargin()
    {
        var (x, _) = OverlayLayout.PanelOrigin(OverlayPosition.Right, 100, 0, 1920, 1080, 345, 400);
        Assert.Equal(100 + 1920 - 345 - OverlayLayout.EdgeMargin, x);
    }

    [Fact]
    public void CenterPanelIsCenteredInWidth()
    {
        var (x, _) = OverlayLayout.PanelOrigin(OverlayPosition.Center, 0, 0, 2560, 1440, 400, 300);
        Assert.Equal(1080, x);
    }

    [Fact]
    public void TallPanelIsClampedToTheFreeBand()
    {
        var (_, y) = OverlayLayout.PanelOrigin(OverlayPosition.Left, 0, 0, 1920, 1080, 345, 5000);
        Assert.Equal(Math.Round(1080 * OverlayLayout.TopFree), y);
        Assert.True(OverlayLayout.MaxPanelHeight(1080) < 1080);
    }

    [Fact]
    public void PanelWidthGrowsWithScale()
    {
        Assert.True(OverlayTheme.PanelWidth(OverlayScale.XL) > OverlayTheme.PanelWidth(OverlayScale.L));
        Assert.True(OverlayTheme.PanelWidth(OverlayScale.L) > OverlayTheme.PanelWidth(OverlayScale.S));
    }
}
