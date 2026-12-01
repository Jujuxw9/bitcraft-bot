using BitcraftBot.Core.Overlay;
using Xunit;

namespace BitcraftBot.Tests;

// Revue du chantier overlay (étape 9) : cas limites du journal et des bulles.
public class OverlayStep9Tests
{
    [Fact]
    public void JournalGardeLesSixDerniersAvecLePlusRecentEnHaut()
    {
        var journal = new OverlayJournal();
        var now = DateTimeOffset.Now;
        for (var i = 1; i <= 8; i++)
        {
            journal.Add(OverlayEventKind.Info, $"e{i}", now);
        }
        var lines = journal.Lines();
        Assert.Equal(OverlayJournal.Capacity, lines.Count);
        Assert.EndsWith("e8", lines[0]);
        Assert.EndsWith("e3", lines[^1]);
    }

    [Fact]
    public void BullesLimiteesATroisEtEffaceesApresQuatreSecondes()
    {
        var toasts = new OverlayToasts();
        var t0 = DateTimeOffset.Now;
        for (var i = 1; i <= 5; i++)
        {
            toasts.Add(OverlayEventKind.Info, $"b{i}", t0);
        }
        Assert.Equal(3, toasts.Visible(t0).Count);
        Assert.Empty(toasts.Visible(t0 + OverlayToasts.Lifetime));
    }
}
