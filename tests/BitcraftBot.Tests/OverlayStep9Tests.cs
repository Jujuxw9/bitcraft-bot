using BitcraftBot.Core.Overlay;
using Xunit;

namespace BitcraftBot.Tests;

// Revue du chantier overlay (étape 9) : cas limites des bulles.
public class OverlayStep9Tests
{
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
