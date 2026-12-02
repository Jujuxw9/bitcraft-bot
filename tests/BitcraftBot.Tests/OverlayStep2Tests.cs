using BitcraftBot.Core.Overlay;
using Xunit;

namespace BitcraftBot.Tests;

// Chantier overlay, étape 2 : six pages, entrées typées, fil d'Ariane, barre des touches.
public class OverlayStep2Tests
{
    private static OverlayMenu OpenMenu()
    {
        var menu = new OverlayMenu();
        menu.Press(OverlayKey.F1);
        return menu;
    }

    private static void GoToPage(OverlayMenu menu, int index)
    {
        while (menu.Selected != index)
        {
            menu.Press(OverlayKey.F4);
        }
        menu.Press(OverlayKey.F3);
    }

    [Fact]
    public void FourPagesWithIcons()
    {
        // v0.4.44 (Julien, 02/12) : pages État et Inventaire retirées.
        var menu = OpenMenu();
        Assert.Equal(["Tâches", "Réglages", "Journal", "Système"], menu.Pages.Select(p => p.Title));
        Assert.All(menu.RowIcons, i => Assert.False(string.IsNullOrEmpty(i)));
        Assert.Equal(4, menu.RowIcons.Count);
    }

    [Fact]
    public void InfoPageWithoutDataShowsPlaceholder()
    {
        var menu = OpenMenu();
        GoToPage(menu, 2);
        Assert.Equal([OverlayMenu.NoData], menu.Row());
        Assert.Equal(OverlayEntryKind.Info, menu.Pages[2].Entries[0].Kind);
        // F3 sur une information ne lance rien.
        Assert.Equal(OverlayCommand.None, menu.Press(OverlayKey.F3));
    }

    [Fact]
    public void InfoPagesShowGivenLines()
    {
        var menu = OpenMenu();
        menu.SystemLines = ["Version 0.4.44", "Serveur : connecté (lecture seule)"];
        menu.JournalLines = ["09:00 Tâche finie"];
        GoToPage(menu, 3);
        Assert.Equal(["Version 0.4.44", "Serveur : connecté (lecture seule)"], menu.Row());
        Assert.All(menu.Rows, r => Assert.True(r.Wrap));
        menu.Press(OverlayKey.F5);
        GoToPage(menu, 2);
        Assert.Equal(["09:00 Tâche finie"], menu.Row());
    }

    [Fact]
    public void SelectionIsClampedWhenInfoShrinks()
    {
        var menu = OpenMenu();
        menu.SystemLines = ["a", "b", "c"];
        GoToPage(menu, 3);
        menu.Press(OverlayKey.F4);
        menu.Press(OverlayKey.F4);
        Assert.Equal(2, menu.Selected);
        menu.SystemLines = ["a"];
        menu.Press(OverlayKey.F4);
        Assert.Equal(0, menu.Selected);
    }

    [Fact]
    public void ChoiceEntriesReturnTheirCommandOnF6()
    {
        var menu = OpenMenu();
        GoToPage(menu, 1);
        for (var i = 0; i < 4; i++)
        {
            menu.Press(OverlayKey.F4);
        }
        Assert.Equal(OverlayCommand.CycleScale, menu.Press(OverlayKey.F6));
        menu.Press(OverlayKey.F4);
        Assert.Equal(OverlayCommand.CyclePosition, menu.Press(OverlayKey.F6));
        menu.Press(OverlayKey.F4);
        Assert.Equal(OverlayCommand.CycleOpacity, menu.Press(OverlayKey.F3));
    }

    [Fact]
    public void ToggleEntriesAreTyped()
    {
        var menu = OpenMenu();
        var settings = menu.Pages[1].Entries;
        Assert.All(settings.Take(4), e => Assert.Equal(OverlayEntryKind.Toggle, e.Kind));
        Assert.All(settings.Skip(4), e => Assert.Equal(OverlayEntryKind.Choice, e.Kind));
        // F6 ne bascule pas un interrupteur.
        GoToPage(menu, 1);
        Assert.Equal(OverlayCommand.None, menu.Press(OverlayKey.F6));
    }

    [Fact]
    public void KeyHintsFollowTheLevelAndEntry()
    {
        var menu = OpenMenu();
        Assert.Contains(menu.KeyHints, h => h is { Key: "F3", Label: "Ouvrir" });
        Assert.DoesNotContain(menu.KeyHints, h => h.Key == "F6");
        GoToPage(menu, 0);
        Assert.Contains(menu.KeyHints, h => h is { Key: "F6", Label: "Changer" }); // palier
        Assert.Contains(menu.KeyHints, h => h.Key == "F5");
        Assert.Contains(menu.KeyHints, h => h.Key == "F7");
        Assert.Contains(menu.KeyHints, h => h.Key == "F8");
        Assert.StartsWith("F2 ▲", menu.Help);
    }
}

// Cycles des réglages de l'overlay (F6).
public class OverlayStep2SettingsTests
{
    [Fact]
    public void ScaleAndPositionCycle()
    {
        Assert.Equal(OverlayScale.M, OverlayTheme.NextScale(OverlayScale.S));
        Assert.Equal(OverlayScale.S, OverlayTheme.NextScale(OverlayScale.XL));
        Assert.Equal(OverlayPosition.Center, OverlayTheme.NextPosition(OverlayPosition.Left));
        Assert.Equal(OverlayPosition.Left, OverlayTheme.NextPosition(OverlayPosition.Right));
    }

    [Fact]
    public void OpacityCyclesThroughSteps()
    {
        Assert.Equal(0.7, OverlayTheme.NextOpacity(0.6));
        Assert.Equal(1.0, OverlayTheme.NextOpacity(OverlayTheme.DefaultOpacity));
        Assert.Equal(0.6, OverlayTheme.NextOpacity(1.0));
        Assert.Equal("88 %", OverlayTheme.OpacityText(OverlayTheme.DefaultOpacity));
        Assert.Equal("Droite", OverlayTheme.PositionText(OverlayPosition.Right));
    }
}
