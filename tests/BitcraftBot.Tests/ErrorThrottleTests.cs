using BitcraftBot.Core.Logging;

namespace BitcraftBot.Tests;

// Filet des fils : une ligne par sorte d'erreur et par minute, les autres comptées.
public class ErrorThrottleTests
{
    private static readonly DateTime T0 = new(2026, 12, 14, 3, 0, 0);

    [Fact]
    public void Premiere_erreur_ecrite_les_suivantes_tues_pendant_une_minute()
    {
        var throttle = new ErrorThrottle();
        Assert.True(throttle.ShouldLog("Capture|InvalidOperationException", T0, out var hidden));
        Assert.Equal(0, hidden);
        for (var i = 1; i <= 5; i++)
        {
            Assert.False(throttle.ShouldLog("Capture|InvalidOperationException", T0.AddSeconds(i * 10), out _));
        }
        Assert.True(throttle.ShouldLog("Capture|InvalidOperationException", T0.AddSeconds(61), out hidden));
        Assert.Equal(5, hidden);
    }

    [Fact]
    public void Deux_sortes_d_erreur_comptees_a_part()
    {
        var throttle = new ErrorThrottle();
        Assert.True(throttle.ShouldLog("Capture|A", T0, out _));
        Assert.True(throttle.ShouldLog("Capture|B", T0, out _));
        Assert.True(throttle.ShouldLog("Écran|A", T0, out _));
        Assert.False(throttle.ShouldLog("Capture|A", T0.AddSeconds(1), out _));
    }
}
