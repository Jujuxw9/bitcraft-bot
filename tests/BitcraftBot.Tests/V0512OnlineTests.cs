using BitcraftBot.Core.Safety;
using Xunit;

namespace BitcraftBot.Tests;

// v0.5.12 (Julien 21/12) : la limite de 8 h par jour ne compte que le temps où le bot agit.
public class V0512OnlineTests
{
    private static readonly DateTimeOffset Morning = new(2026, 12, 22, 7, 0, 0, TimeZoneInfo.Local.GetUtcOffset(new DateTime(2026, 12, 22, 7, 0, 0)));

    [Fact]
    public void PlayerTimeDoesNotCount()
    {
        var t = new OnlineTime();
        t.Update(Morning.AddHours(3), true, Morning.ToUnixTimeSeconds(), 0);
        Assert.Equal(TimeSpan.FromHours(3), t.Today(Morning.AddHours(3)));
        Assert.Equal(TimeSpan.Zero, t.BotToday(Morning.AddHours(3)));
        Assert.False(t.BotDayIsOver(Morning.AddHours(3)));
    }

    [Fact]
    public void BotRunsAddUpAndStopAtEightHours()
    {
        var t = new OnlineTime();
        for (var m = 0; m <= 8 * 60; m++)
        {
            t.NoteBot(Morning.AddMinutes(m), true);
        }
        Assert.Equal(TimeSpan.FromHours(8), t.BotToday(Morning.AddHours(8)));
        Assert.True(t.BotDayIsOver(Morning.AddHours(8)));
    }

    [Fact]
    public void IdleGapIsNotCounted()
    {
        var t = new OnlineTime();
        t.NoteBot(Morning, true);
        t.NoteBot(Morning.AddMinutes(1), true);
        t.NoteBot(Morning.AddMinutes(30), false);
        t.NoteBot(Morning.AddMinutes(60), true);
        t.NoteBot(Morning.AddMinutes(61), true);
        Assert.Equal(TimeSpan.FromMinutes(2), t.BotToday(Morning.AddMinutes(61)));
    }
}
