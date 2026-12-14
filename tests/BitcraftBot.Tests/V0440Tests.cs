using BitcraftBot.Perception.Screen;
using Xunit;

namespace BitcraftBot.Tests;

// v0.4.40 : recherche de l'arbre à l'écran plus serrée (un tronc de bouleau fait environ 90 pixels de large).
public class V0440Tests
{
    private static string App(string file) => Path.Combine(HudReaderReferenceTests.FindRepoRoot(), "src", "BitcraftBot.App", file);

    // Demande de Julien (29/11, D-091) : onglet CHAT retiré ; ménage du 14/12 : archive du chat retirée aussi.
    [Fact]
    public void ChatTabAndArchiveRemoved()
    {
        var xaml = File.ReadAllText(App("MainWindow.xaml"));
        Assert.DoesNotContain("ChatTabItem", xaml);
        Assert.DoesNotContain("ChatArchiveList", xaml);
        Assert.False(File.Exists(App("MainWindow.ChatArchive.cs")));
        Assert.DoesNotContain("ArchiveChat(", File.ReadAllText(App("MainWindow.Server.cs")));
    }
}
