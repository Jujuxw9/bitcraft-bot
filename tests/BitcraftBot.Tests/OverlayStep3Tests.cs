using BitcraftBot.Core.Overlay;
using Xunit;

namespace BitcraftBot.Tests;

// Chantier overlay, étape 3 : lignes du panneau vertical et placement selon la position choisie.
public class OverlayStep3Tests
{
    private static OverlayMenu OpenMenu()
    {
        var menu = new OverlayMenu();
        menu.Press(OverlayKey.F1);
        return menu;
    }

    [Fact]
    public void LevelOneRowsAreThePagesWithIcons()
    {
        var menu = OpenMenu();
        var rows = menu.Rows;
        Assert.Equal(4, rows.Count);
        Assert.All(rows, r => Assert.NotEmpty(r.Icon));
        Assert.All(rows, r => Assert.Null(r.Value));
        Assert.True(rows[0].Selected);
        Assert.Single(rows, r => r.Selected);
    }

    [Fact]
    public void SelectionFollowsNavigation()
    {
        var menu = OpenMenu();
        menu.Press(OverlayKey.F4);
        menu.Press(OverlayKey.F4);
        Assert.True(menu.Rows[2].Selected);
        menu.Press(OverlayKey.F2);
        Assert.True(menu.Rows[1].Selected);
    }

    [Fact]
    public void SettingsRowsCarryTheirValueOnTheRight()
    {
        var menu = OpenMenu();
        menu.AutoEat = true;
        while (menu.Selected != 1)
        {
            menu.Press(OverlayKey.F4);
        }
        menu.Press(OverlayKey.F3);
        var rows = menu.Rows;
        Assert.Equal("Repas auto", rows[0].Label);
        Assert.Equal("oui", rows[0].Value);
        Assert.Contains(rows, r => r.Label == "Taille" && r.Value == "L");
        Assert.All(rows, r => Assert.Equal("", r.Icon));
    }

    [Fact]
    public void InfoPageWithoutDataShowsNoData()
    {
        var menu = OpenMenu();
        menu.Press(OverlayKey.F4);
        menu.Press(OverlayKey.F4);
        menu.Press(OverlayKey.F3);
        Assert.Equal(OverlayMenu.NoData, Assert.Single(menu.Rows).Label);
    }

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
