using BitcraftBot.Core.Overlay;
using Xunit;

namespace BitcraftBot.Tests;

// Chantier overlay, étape 8 : placement des bulles sans chevauchement avec le menu.
public class OverlayStep8Tests
{
    [Fact]
    public void ToastsAreCenteredWhenMenuIsOnTheLeft()
    {
        var (x, y) = OverlayLayout.ToastOrigin(OverlayPosition.Left, 0, 0, 1920, 1080, 400);
        Assert.Equal(760, x);
        Assert.Equal(Math.Round(1080 * OverlayLayout.ToastTop), y);
    }

    [Fact]
    public void ToastsAreCenteredWhenMenuIsOnTheRight()
    {
        var (x, _) = OverlayLayout.ToastOrigin(OverlayPosition.Right, 0, 0, 1920, 1080, 400);
        Assert.Equal(760, x);
    }

    [Fact]
    public void ToastsMoveToTheRightEdgeWhenMenuIsInTheCenter()
    {
        var (x, _) = OverlayLayout.ToastOrigin(OverlayPosition.Center, 0, 0, 1920, 1080, 400);
        Assert.Equal(1920 - 400 - OverlayLayout.EdgeMargin, x);
    }

    [Fact]
    public void ToastsStayInsideTheGameArea()
    {
        // Zone du jeu décalée (fenêtre non plein écran) et bulles plus larges que la zone.
        var (x, _) = OverlayLayout.ToastOrigin(OverlayPosition.Left, 100, 50, 300, 600, 500);
        Assert.Equal(100, x);
        var (x2, y2) = OverlayLayout.ToastOrigin(OverlayPosition.Center, 100, 50, 800, 600, 200);
        Assert.InRange(x2, 100, 700);
        Assert.Equal(Math.Round(50 + 600 * OverlayLayout.ToastTop), y2);
    }

    [Fact]
    public void ToastsDoNotCoverCenterMenu()
    {
        // Menu au centre en L (largeur 345) : les bulles (400 de large) ne chevauchent plus le panneau.
        var panelWidth = OverlayTheme.PanelWidth(OverlayScale.L);
        var (panelX, _) = OverlayLayout.PanelOrigin(OverlayPosition.Center, 0, 0, 1920, 1080, panelWidth, 600);
        var (toastX, _) = OverlayLayout.ToastOrigin(OverlayPosition.Center, 0, 0, 1920, 1080, 400);
        Assert.True(toastX >= panelX + panelWidth);
    }
}
