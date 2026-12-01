using BitcraftBot.Core.Overlay;
using Xunit;

namespace BitcraftBot.Tests;

// Chantier overlay, étape 6 : réglages complets (capacités auto, taille, position, opacité), menu et onglet OPTIONS.
public class OverlayStep6Tests
{
    [Fact]
    public void SettingsPageHasAbilitiesToggle()
    {
        var menu = new OverlayMenu { Abilities = true };
        var settings = menu.Pages.Single(p => p.Title == "Réglages");
        var entry = settings.Entries.Single(e => e.Command == OverlayCommand.ToggleAbilities);
        Assert.Equal("oui", entry.Value);
        Assert.Equal(OverlayEntryKind.Toggle, entry.Kind);
        menu.Abilities = false;
        Assert.Equal("non", menu.Pages.Single(p => p.Title == "Réglages").Entries.Single(e => e.Command == OverlayCommand.ToggleAbilities).Value);
    }

    [Fact]
    public void SettingsPageKeepsAllSixOverlayAndBotSettings()
    {
        var labels = new OverlayMenu().Pages.Single(p => p.Title == "Réglages").Entries.Select(e => e.Label).ToList();
        Assert.Equal(["Repas auto", "Reprise des récoltes", "Déplacements", "Capacités auto", "Taille", "Position", "Opacité"], labels);
    }

    [Fact]
    public void OptionsChoicesMatchMenuTexts()
    {
        Assert.Equal(["S", "M", "L", "XL"], OverlayTheme.ScaleNames);
        Assert.Equal(["Gauche", "Centre", "Droite"], OverlayTheme.PositionNames);
        Assert.Contains(OverlayTheme.OpacityText(OverlayTheme.DefaultOpacity), OverlayTheme.OpacityChoices);
        foreach (var p in Enum.GetValues<OverlayPosition>())
        {
            Assert.Equal(p, OverlayTheme.PositionFromText(OverlayTheme.PositionText(p)));
        }
    }

    [Fact]
    public void OpacityRoundTripsAndSnapsToNearestChoice()
    {
        foreach (var text in OverlayTheme.OpacityChoices)
        {
            Assert.Equal(text, OverlayTheme.OpacityText(OverlayTheme.OpacityFromText(text)));
        }
        Assert.Equal(OverlayTheme.DefaultOpacity, OverlayTheme.NearestOpacity(0.87));
        Assert.Equal(OverlayTheme.DefaultOpacity, OverlayTheme.OpacityFromText("n'importe quoi"));
    }
}
