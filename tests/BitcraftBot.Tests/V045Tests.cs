using BitcraftBot.Input.Actions;
using BitcraftBot.Perception.Capture;
using BitcraftBot.Perception.Screen;
using BitcraftBot.Server.World;

namespace BitcraftBot.Tests;

// v0.4.5 : chat ouvert reconnu à l'écran.
public class V045Tests
{
    private static readonly string ChatFolder = Path.Combine(HudReaderReferenceTests.FindRepoRoot(), "images", "reference-ui", "chat");

    // Découpe 520 × 80 (prise en (0, 940) d'une capture 1920 × 1080) remise à sa place sur une image noire.
    private static async Task<Frame> ChatFrameAsync(string name)
    {
        var crop = await HudReaderReferenceTests.LoadFrameAsync(Path.Combine(ChatFolder, name));
        var pixels = new byte[1920 * 1080 * 4];
        for (var y = 0; y < crop.Height; y++)
        {
            Array.Copy(crop.Pixels, y * crop.Stride, pixels, ((940 + y) * 1920) * 4, crop.Stride);
        }
        return new Frame { Pixels = pixels, Width = 1920, Height = 1080, CapturedAt = DateTime.Now, Source = new ScreenRect(0, 0, 1920, 1080) };
    }

    [Fact]
    public async Task Chat_ouvert_reconnu_sur_la_capture_du_23_11()
    {
        var frame = await ChatFrameAsync("ouvert-region_001.png");
        Assert.True(ChatInput.IsOpen(frame), $"score {ChatInput.Score(frame):0.00}");
    }

    [Theory]
    [InlineData("ferme-messages_001.png")]
    [InlineData("ferme-sans-message_001.png")]
    public async Task Chat_ferme_reconnu(string name)
    {
        var frame = await ChatFrameAsync(name);
        Assert.False(ChatInput.IsOpen(frame), $"score {ChatInput.Score(frame):0.00}");
    }

    // Aucune capture de référence (jeu, fenêtres, écrans) n'a le chat ouvert.
    public static IEnumerable<object[]> FullCaptures() =>
        Directory.GetFiles(Path.Combine(HudReaderReferenceTests.FindRepoRoot(), "images", "reference-ui"), "*.png", SearchOption.AllDirectories)
            .Where(f => !f.Contains(Path.DirectorySeparatorChar + "chat" + Path.DirectorySeparatorChar))
            .Order().Select(f => new object[] { Path.GetRelativePath(HudReaderReferenceTests.FindRepoRoot(), f) });

    [Theory]
    [MemberData(nameof(FullCaptures))]
    public async Task Pas_de_chat_ouvert_sur_les_autres_captures(string relative)
    {
        var frame = await HudReaderReferenceTests.LoadFrameAsync(Path.Combine(HudReaderReferenceTests.FindRepoRoot(), relative));
        if (frame.Width != 1920 || frame.Height != 1080)
        {
            return; // découpes (coordonnées, jauge…) : pas une image entière
        }
        Assert.False(ChatInput.IsOpen(frame), $"score {ChatInput.Score(frame):0.00}");
    }

    [Fact]
    public void Chat_lu_une_requete_par_canal_et_messages_recents_seulement()
    {
        var queries = ChatMessages.RecentQueries(1_795_000_000);
        Assert.Equal(4, queries.Count);
        Assert.Contains("SELECT * FROM chat_message_state WHERE channel_id = 3 AND timestamp > 1795000000", queries);
    }

    [Theory]
    [InlineData("fr/Bob", "fr", "Bob")]
    [InlineData("Bob", "", "Bob")]
    [InlineData("en/A/B", "en", "A/B")]
    public void Pseudo_separe_de_la_langue(string raw, string lang, string name) =>
        Assert.Equal((lang, name), ChatMessages.SplitUsername(raw));

    // v0.5.2 (D-118) : le bot n'écrit plus dans le chat. Entrée et Échap ne font partie d'aucune liste permise.
    [Fact]
    public void Entree_et_Echap_jamais_permises()
    {
        Assert.False(GameKeys.Allowed.ContainsKey(GameKeys.Enter));
        Assert.False(GameKeys.Allowed.ContainsKey(GameKeys.Escape));
    }
}
