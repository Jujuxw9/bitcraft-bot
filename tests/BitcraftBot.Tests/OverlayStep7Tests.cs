using BitcraftBot.Core.Overlay;
using Xunit;

namespace BitcraftBot.Tests;

// Chantier overlay, étape 7 : journal des événements et bulles de notification.
public class OverlayStep7Tests
{
    private static readonly DateTimeOffset T0 = new(2026, 12, 1, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public void JournalKeepsSixLatestNewestFirst()
    {
        var journal = new OverlayJournal();
        for (var i = 1; i <= 8; i++)
        {
            journal.Add(OverlayEventKind.Info, $"événement {i}", T0.AddSeconds(i));
        }
        var lines = journal.Lines();
        Assert.Equal(OverlayJournal.Capacity, lines.Count);
        Assert.EndsWith("événement 8", lines[0]);
        Assert.EndsWith("événement 3", lines[^1]);
    }

    [Fact]
    public void JournalIgnoresImmediateRepeatAndEmptyText()
    {
        var journal = new OverlayJournal();
        Assert.True(journal.Add(OverlayEventKind.Success, "Terminé", T0));
        Assert.False(journal.Add(OverlayEventKind.Success, "Terminé", T0.AddSeconds(1)));
        Assert.False(journal.Add(OverlayEventKind.Info, "   ", T0));
        Assert.True(journal.Add(OverlayEventKind.Alert, "Terminé", T0.AddSeconds(2)));
        Assert.Equal(2, journal.Count);
    }

    [Theory]
    [InlineData(OverlayEventKind.Success, "✔")]
    [InlineData(OverlayEventKind.Alert, "✖")]
    [InlineData(OverlayEventKind.Pause, "⏸")]
    [InlineData(OverlayEventKind.Info, "•")]
    public void JournalLineStartsWithTimeAndMark(OverlayEventKind kind, string mark)
    {
        var journal = new OverlayJournal();
        journal.Add(kind, "texte", T0);
        var line = Assert.Single(journal.Lines());
        Assert.Matches(@"^\d\d:\d\d  ", line);
        Assert.EndsWith($"{mark} texte", line);
    }

    [Fact]
    public void JournalFeedsTheMenuPage()
    {
        var journal = new OverlayJournal();
        journal.Add(OverlayEventKind.Info, "Tâche lancée", T0);
        var menu = new OverlayMenu(2) { JournalLines = journal.Lines() };
        var page = menu.Pages.Single(p => p.Title == "Journal");
        Assert.Contains("Tâche lancée", Assert.Single(page.Entries).Label);
    }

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
