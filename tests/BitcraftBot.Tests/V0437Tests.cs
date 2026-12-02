using BitcraftBot.Core.Overlay;
using BitcraftBot.Server.World;
using Xunit;

namespace BitcraftBot.Tests;

// v0.4.37 (D-091) : menu de l'overlay commandé par F1 à F8, navigation horizontale ; zoom de la carte borné à 0,05.
public class V0437Tests
{
    [Fact]
    public void F1OpensAndClosesTheMenu()
    {
        var menu = new OverlayMenu();
        Assert.False(menu.Open);
        Assert.Equal(OverlayCommand.None, menu.Press(OverlayKey.F1));
        Assert.True(menu.Open);
        Assert.Equal(["Tâches", "Réglages", "Journal", "Système"], menu.Row());
        menu.Press(OverlayKey.F1);
        Assert.False(menu.Open);
    }

    [Fact]
    public void ClosedMenuIgnoresNavigationKeys()
    {
        var menu = new OverlayMenu();
        Assert.Equal(OverlayCommand.None, menu.Press(OverlayKey.F3));
        Assert.Equal(OverlayCommand.None, menu.Press(OverlayKey.F4));
        Assert.Equal(0, menu.Selected);
        Assert.False(menu.InPage);
    }

    [Fact]
    public void F7AndF8WorkEvenWhenClosed()
    {
        var menu = new OverlayMenu();
        Assert.Equal(OverlayCommand.Pause, menu.Press(OverlayKey.F7));
        Assert.Equal(OverlayCommand.Stop, menu.Press(OverlayKey.F8));
    }

    [Fact]
    public void HorizontalNavigationWrapsAround()
    {
        var menu = new OverlayMenu();
        menu.Press(OverlayKey.F1);
        menu.Press(OverlayKey.F4);
        Assert.Equal(1, menu.Selected);
        menu.Press(OverlayKey.F2);
        menu.Press(OverlayKey.F2);
        Assert.Equal(3, menu.Selected);
        menu.Press(OverlayKey.F4);
        Assert.Equal(0, menu.Selected);
    }

    [Fact]
    public void ConfirmOpensTasksThenLaunchesHarvest()
    {
        var menu = new OverlayMenu();
        menu.Press(OverlayKey.F1);
        Assert.Equal(OverlayCommand.None, menu.Press(OverlayKey.F3));
        Assert.True(menu.InPage);
        Assert.Equal("Menu › Tâches", menu.Breadcrumb);
        Assert.Equal("Récolter du bois : T2", menu.Row()[0]);
        Assert.Equal(OverlayCommand.HarvestWood, menu.Press(OverlayKey.F3));
        menu.Press(OverlayKey.F4);
        Assert.Equal(OverlayCommand.GoToTree, menu.Press(OverlayKey.F3));
    }

    [Fact]
    public void F6CyclesTierOnlyOnTreeTasks()
    {
        var menu = new OverlayMenu(tier: 9);
        menu.Press(OverlayKey.F1);
        menu.Press(OverlayKey.F3);
        menu.Press(OverlayKey.F6);
        Assert.Equal(10, menu.Tier);
        menu.Press(OverlayKey.F6);
        Assert.Equal(1, menu.Tier);
        Assert.Equal("Récolter du bois : T1", menu.Row()[0]);
        // Dans les réglages, F6 ne change rien.
        menu.Press(OverlayKey.F5);
        menu.Press(OverlayKey.F4);
        menu.Press(OverlayKey.F3);
        menu.Press(OverlayKey.F6);
        Assert.Equal(1, menu.Tier);
    }

    [Fact]
    public void BackReturnsToPagesOnTheSamePage()
    {
        var menu = new OverlayMenu();
        menu.Press(OverlayKey.F1);
        PressTo(menu, 1);
        Assert.Equal("Menu › Réglages", menu.Breadcrumb);
        menu.Press(OverlayKey.F5);
        Assert.False(menu.InPage);
        Assert.Equal(1, menu.Selected);
    }

    [Fact]
    public void SettingsShowCurrentValues()
    {
        var menu = new OverlayMenu { AutoEat = true, AutoResume = false, Travel = true };
        menu.Press(OverlayKey.F1);
        PressTo(menu, 1);
        Assert.Equal(["Repas auto : oui", "Reprise des récoltes : non", "Déplacements : oui", "Capacités auto : non", "Taille : L", "Position : Gauche", "Opacité : 88 %"], menu.Row());
        Assert.Equal(OverlayCommand.ToggleAutoResume, PressTo(menu, 1));
    }

    [Fact]
    public void TierIsClamped()
    {
        Assert.Equal(1, new OverlayMenu(tier: 0).Tier);
        Assert.Equal(10, new OverlayMenu(tier: 12).Tier);
    }

    [Fact]
    public void KeyCodesMapToMenuKeys()
    {
        Assert.Equal(OverlayKey.F1, OverlayMenu.FromVirtualKey(0x70));
        Assert.Equal(OverlayKey.F8, OverlayMenu.FromVirtualKey(0x77));
        Assert.Null(OverlayMenu.FromVirtualKey(0x78));
        Assert.True(OverlayMenu.IsMenuScanCode(0x3B, false));
        Assert.True(OverlayMenu.IsMenuScanCode(0x42, false));
        Assert.False(OverlayMenu.IsMenuScanCode(0x43, false)); // F9
        Assert.False(OverlayMenu.IsMenuScanCode(0x3B, true));
        Assert.False(OverlayMenu.IsMenuScanCode(0x32, false)); // touche de la carte
    }

    [Fact]
    public void MapZoomStaysAboveMeasurableScale()
    {
        // Journal du 28/11 : à 0,02 case/pixel, refus « échelles différentes » ; le zoom visé ne descend plus sous 0,05.
        Assert.Equal(MapScale.MinAimCellsPerPixel, MapScale.WantedScale(3));
        Assert.False(MapScale.ScaleFits(0.020, 4));
        Assert.True(MapScale.ScaleFits(0.05, 4));
    }

    [Fact]
    public void F6StopsAtTheHighestTierTheAxeCanCut()
    {
        // v0.4.44 (Julien, 02/12) : hache de niveau 3 : T1 à T3 seulement.
        var menu = new OverlayMenu(tier: 5) { MaxAllowedTier = 3 };
        Assert.Equal(3, menu.Tier);
        menu.Press(OverlayKey.F1);
        menu.Press(OverlayKey.F3);
        menu.Press(OverlayKey.F6);
        Assert.Equal(1, menu.Tier);
        menu.Press(OverlayKey.F6);
        menu.Press(OverlayKey.F6);
        Assert.Equal(3, menu.Tier);
        Assert.Equal(new OverlayRow("", "Récolter du bois", "T3", true), menu.Rows[0]);
    }

    private static OverlayCommand PressTo(OverlayMenu menu, int index)
    {
        while (menu.Selected != index)
        {
            menu.Press(OverlayKey.F4);
        }
        return menu.Press(OverlayKey.F3);
    }
}
