using BitcraftBot.Core.Overlay;
using Xunit;

namespace BitcraftBot.Tests;

// Chantier overlay du 01/12, étape 1 : charte (couleurs, tailles, réglages).
public class OverlayStep1Tests
{
    [Fact]
    public void ColorsMatchThePlan()
    {
        Assert.Equal("#0B1828", OverlayTheme.Background.ToHex());
        Assert.Equal("#D2B65D", OverlayTheme.Gold.ToHex());
        Assert.Equal("#E9DFC4", OverlayTheme.Text.ToHex());
        Assert.Equal("#81C995", OverlayTheme.Active.ToHex());
        Assert.Equal("#FDD663", OverlayTheme.Waiting.ToHex());
        Assert.Equal("#F28B82", OverlayTheme.Alert.ToHex());
        Assert.Equal("#9AA0A6", OverlayTheme.Off.ToHex());
    }

    [Fact]
    public void ScaleGrowsFromSToXl()
    {
        var f = new[] { OverlayScale.S, OverlayScale.M, OverlayScale.L, OverlayScale.XL }.Select(OverlayTheme.Factor).ToArray();
        Assert.Equal(f.OrderBy(x => x), f);
        Assert.Equal(1.5, OverlayTheme.Factor(OverlayScale.L));
        Assert.True(OverlayTheme.PanelWidth(OverlayScale.XL) > OverlayTheme.PanelWidth(OverlayScale.S));
        Assert.Equal(18, OverlayTheme.FontSize(12, OverlayScale.L));
    }

    [Theory]
    [InlineData("L", OverlayScale.L)]
    [InlineData("xl", OverlayScale.XL)]
    [InlineData("S", OverlayScale.S)]
    [InlineData("n'importe quoi", OverlayScale.L)]
    [InlineData("", OverlayScale.L)]
    [InlineData(null, OverlayScale.L)]
    [InlineData("42", OverlayScale.L)]
    public void ScaleParsingFallsBackToL(string? text, OverlayScale expected) =>
        Assert.Equal(expected, OverlayTheme.ParseScale(text));

    [Theory]
    [InlineData("Right", OverlayPosition.Right)]
    [InlineData("center", OverlayPosition.Center)]
    [InlineData("zzz", OverlayPosition.Left)]
    [InlineData(null, OverlayPosition.Left)]
    public void PositionParsingFallsBackToLeft(string? text, OverlayPosition expected) =>
        Assert.Equal(expected, OverlayTheme.ParsePosition(text));

    [Fact]
    public void OpacityIsClamped()
    {
        Assert.Equal(OverlayTheme.MinOpacity, OverlayTheme.ClampOpacity(0));
        Assert.Equal(OverlayTheme.MaxOpacity, OverlayTheme.ClampOpacity(5));
        Assert.Equal(OverlayTheme.DefaultOpacity, OverlayTheme.ClampOpacity(double.NaN));
        Assert.Equal(224, OverlayTheme.OpacityByte(0.88));
    }
}
