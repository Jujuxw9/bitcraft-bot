using BitcraftBot.Core.Overlay;
using Xunit;

namespace BitcraftBot.Tests;

// Chantier overlay, étape 4 : pastille d'état (progression, compte des arbres, voyants).
public class OverlayStep4Tests
{
    [Theory]
    [InlineData(50, 100, 0.5)]
    [InlineData(0, 100, 0.0)]
    [InlineData(150, 100, 1.0)]
    [InlineData(-5, 100, 0.0)]
    public void TreeRemainingIsClamped(int health, int max, double expected) =>
        Assert.Equal(expected, OverlayPill.TreeRemaining(health, max));

    [Fact]
    public void TreeRemainingIsNullWhenUnknown()
    {
        Assert.Null(OverlayPill.TreeRemaining(null, 100));
        Assert.Null(OverlayPill.TreeRemaining(10, null));
        Assert.Null(OverlayPill.TreeRemaining(10, 0));
    }

    [Fact]
    public void TreesTextFollowsCount()
    {
        Assert.Null(OverlayPill.TreesText(0));
        Assert.Equal("1 arbre coupé", OverlayPill.TreesText(1));
        Assert.Equal("4 arbres coupés", OverlayPill.TreesText(4));
    }

    [Fact]
    public void TreeCounterCountsEachTreeOnce()
    {
        var c = new TreeCounter();
        Assert.True(c.Add(7));
        Assert.False(c.Add(7));
        Assert.True(c.Add(8));
        Assert.Equal(2, c.Count);
    }

    [Fact]
    public void LevelsFollowStates()
    {
        Assert.Equal(PillLevel.Active, OverlayPill.ServerLevel(true, false));
        Assert.Equal(PillLevel.Waiting, OverlayPill.ServerLevel(false, true));
        Assert.Equal(PillLevel.Off, OverlayPill.ServerLevel(false, false));
        Assert.Equal(PillLevel.Off, OverlayPill.ScreenLevel(false, true));
        Assert.Equal(PillLevel.Waiting, OverlayPill.ScreenLevel(true, false));
        Assert.Equal(PillLevel.Active, OverlayPill.ScreenLevel(true, true));
        Assert.Equal(PillLevel.Active, OverlayPill.MealLevel(true));
        Assert.Equal(PillLevel.Off, OverlayPill.MealLevel(false));
    }

    [Fact]
    public void AlertLinesAreDetected()
    {
        Assert.True(OverlayPill.IsAlertLine("⚠ Bot bloqué : x"));
        Assert.True(OverlayPill.IsAlertLine("✖ Récolte arrêtée"));
        Assert.False(OverlayPill.IsAlertLine("Prêt"));
        Assert.False(OverlayPill.IsAlertLine(null));
    }
}
