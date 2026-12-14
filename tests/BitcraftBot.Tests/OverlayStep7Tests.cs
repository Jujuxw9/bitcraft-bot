using BitcraftBot.Core.Overlay;
using Xunit;

namespace BitcraftBot.Tests;

// Chantier overlay, étape 7 : bulles de notification (v0.5.7 : pour les arrêts seulement).
public class OverlayStep7Tests
{
    private static readonly DateTimeOffset T0 = new(2026, 12, 1, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public void ToastsDisappearAfterFourSeconds()
    {
        var toasts = new OverlayToasts();
        toasts.Add(OverlayEventKind.Success, "Fini", T0);
        Assert.Single(toasts.Visible(T0.AddSeconds(3.9)));
        Assert.Empty(toasts.Visible(T0.AddSeconds(4)));
    }

    [Fact]
    public void ToastsKeepThreeAtMostDroppingTheOldest()
    {
        var toasts = new OverlayToasts();
        for (var i = 1; i <= 5; i++)
        {
            toasts.Add(OverlayEventKind.Info, $"bulle {i}", T0.AddMilliseconds(i));
        }
        var visible = toasts.Visible(T0.AddSeconds(1));
        Assert.Equal(["bulle 3", "bulle 4", "bulle 5"], visible.Select(t => t.Text));
    }

    [Fact]
    public void ToastsRefuseSameTextWhileVisibleThenAllowIt()
    {
        var toasts = new OverlayToasts();
        Assert.True(toasts.Add(OverlayEventKind.Alert, "Alerte", T0));
        Assert.False(toasts.Add(OverlayEventKind.Alert, "Alerte", T0.AddSeconds(1)));
        Assert.True(toasts.Add(OverlayEventKind.Alert, "Alerte", T0.AddSeconds(5)));
    }
}
