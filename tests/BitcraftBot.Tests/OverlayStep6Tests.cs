using BitcraftBot.Core.Overlay;
using Xunit;

namespace BitcraftBot.Tests;

// Chantier overlay, étape 6 : réglages de l'overlay (taille, position, opacité) dans l'onglet OPTIONS.
public class OverlayStep6Tests
{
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
