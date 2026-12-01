using BitcraftBot.Core.Overlay;
using Xunit;

namespace BitcraftBot.Tests;

// Chantier overlay, étape 5 : pages « État » et « Inventaire ».
public class OverlayStep5Tests
{
    [Theory]
    [InlineData(0.0, "░░░░░░░░░░")]
    [InlineData(0.5, "█████░░░░░")]
    [InlineData(1.0, "██████████")]
    [InlineData(2.0, "██████████")]
    [InlineData(-1.0, "░░░░░░░░░░")]
    public void BarIsClamped(double fraction, string expected) => Assert.Equal(expected, OverlayInfo.Bar(fraction));

    [Fact]
    public void GaugeShowsPercentOrDash()
    {
        Assert.Equal("Vie : ████████░░ 80 %", OverlayInfo.Gauge("Vie", 80, 100));
        Assert.Equal("Vie : —", OverlayInfo.Gauge("Vie", null, 100));
        Assert.Equal("Vie : —", OverlayInfo.Gauge("Vie", 10, 0));
    }

    [Theory]
    [InlineData(null, "—")]
    [InlineData(2520, "42 min")]
    [InlineData(12300, "3 h 25")]
    public void DurationIsReadable(int? seconds, string expected) => Assert.Equal(expected, OverlayInfo.Duration(seconds));

    [Fact]
    public void StateLinesListGaugesTaskAndTree()
    {
        var lines = OverlayInfo.StateLines(50, 100, 100, 100, null, null, "Récolte", "Mature Oak Tree", 0.25, 3600);
        Assert.Equal(6, lines.Count);
        Assert.Contains("Vie : █████░░░░░ 50 %", lines[0]);
        Assert.Equal("Faim : —", lines[2]);
        Assert.Equal("Tâche : Récolte", lines[3]);
        Assert.Equal("Arbre : Mature Oak Tree (25 %)", lines[4]);
        Assert.Equal("Temps de jeu : 1 h 00", lines[5]);
    }

    [Fact]
    public void StateLinesWithoutTreeOrTask()
    {
        var lines = OverlayInfo.StateLines(null, null, null, null, null, null, null, null, null, null);
        Assert.Equal(5, lines.Count);
        Assert.Equal("Tâche : aucune", lines[3]);
    }

    [Fact]
    public void InventoryLinesAreEmptyWhenUnknown() =>
        Assert.Empty(OverlayInfo.InventoryLines(false, (1, 2), (0, 0), []));

    [Fact]
    public void InventoryLinesShowFillAndGains()
    {
        var lines = OverlayInfo.InventoryLines(true, (15, 30), (0, 0), ["12 Wood Log"]);
        Assert.Equal("Sac et ceinture : █████░░░░░ 15/30 cases", lines[0]);
        Assert.Equal("Chariot et monture : —", lines[1]);
        Assert.Equal("+ 12 Wood Log", lines[2]);
        Assert.Equal("Derniers objets : aucun", OverlayInfo.InventoryLines(true, (0, 1), (0, 1), [])[2]);
    }

    [Fact]
    public void RecentGainsIgnoreFirstReadAndKeepNewestFirst()
    {
        var g = new RecentGains(2);
        g.Update(new Dictionary<string, int> { ["Bois"] = 5 });
        Assert.Empty(g.Items);
        g.Update(new Dictionary<string, int> { ["Bois"] = 8 });
        g.Update(new Dictionary<string, int> { ["Bois"] = 8, ["Pierre"] = 1 });
        g.Update(new Dictionary<string, int> { ["Bois"] = 9, ["Pierre"] = 1 });
        Assert.Equal(["1 Bois", "1 Pierre"], g.Items);
        g.Update(new Dictionary<string, int> { ["Bois"] = 7 });
        Assert.Equal(2, g.Items.Count);
    }

    [Fact]
    public void RecentGainsResetStartsFresh()
    {
        var g = new RecentGains();
        g.Update(new Dictionary<string, int> { ["Bois"] = 1 });
        g.Reset();
        g.Update(new Dictionary<string, int> { ["Bois"] = 9 });
        Assert.Empty(g.Items);
    }
}
