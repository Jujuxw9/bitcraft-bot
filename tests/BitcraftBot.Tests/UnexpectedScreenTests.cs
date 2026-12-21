using BitcraftBot.Perception.Capture;
using BitcraftBot.Perception.Screen;

namespace BitcraftBot.Tests;

public class UnexpectedScreenTests
{
    private static readonly DateTime Start = new(2026, 12, 22, 3, 0, 0);

    private static byte[] Print(byte value) => Enumerable.Repeat(value, ScreenCatalog.Columns * ScreenCatalog.Rows * 3).ToArray();

    private static bool Offer(UnexpectedScreenRule rule, int seconds, byte value) =>
        rule.ShouldKeep(Start.AddSeconds(seconds), GameScreen.Inconnu, Print(value));

    [Fact]
    public void UneSeuleImageParEcranVuDeuxFois()
    {
        var rule = new UnexpectedScreenRule();
        Assert.False(Offer(rule, 0, 10));
        Assert.True(Offer(rule, 1, 10));
        Assert.False(Offer(rule, 100, 10));
    }

    [Fact]
    public void AuPlusUneToutesLes30Secondes()
    {
        var rule = new UnexpectedScreenRule();
        Offer(rule, 0, 10);
        Assert.True(Offer(rule, 1, 10));
        Assert.False(Offer(rule, 30, 200));
        Assert.True(Offer(rule, 31, 200));
    }

    [Fact]
    public void LeMemeEcranApresUnRetourEnJeuEstNouveau()
    {
        var rule = new UnexpectedScreenRule();
        Offer(rule, 0, 10);
        Offer(rule, 1, 10);
        rule.BackToNormal();
        Assert.False(Offer(rule, 60, 10));
        Assert.True(Offer(rule, 61, 10));
    }

    [Fact]
    public void QuaranteImagesParLancement()
    {
        var rule = new UnexpectedScreenRule();
        var kept = 0;
        for (var i = 0; i < 200; i++)
        {
            kept += Offer(rule, i * 31, (byte)(i % 2 * 200)) ? 1 : 0;
        }
        Assert.Equal(UnexpectedScreenRule.MaxPerSession, kept);
    }

    [Theory]
    [InlineData(GameScreen.EnJeu, false)]
    [InlineData(GameScreen.Accueil, false)]
    [InlineData(GameScreen.Connexion, false)]
    [InlineData(GameScreen.Chargement, false)]
    [InlineData(GameScreen.Voile, true)]
    [InlineData(GameScreen.Confirmation, true)]
    [InlineData(GameScreen.Inconnu, true)]
    [InlineData(GameScreen.Couvert, true)]
    public void EcransImprevus(GameScreen screen, bool expected) =>
        Assert.Equal(expected, UnexpectedScreenRule.IsUnexpected(new ScreenReading(screen, ""), false, false));

    [Fact]
    public void CarteEtFenetresVouluesParLeBotNeSontPasImprevues()
    {
        Assert.False(UnexpectedScreenRule.IsUnexpected(new ScreenReading(GameScreen.Carte, ""), true, false));
        Assert.False(UnexpectedScreenRule.IsUnexpected(new ScreenReading(GameScreen.Couvert, ""), false, true));
    }

    [Fact]
    public void PlafondEnNombreEtEnTaille()
    {
        (string, long)[] files = [("a", 100), ("b", 100), ("c", 100), ("d", 100)];
        Assert.Equal(["a", "b"], FolderBudget.Excess(files, "d", maxFiles: 2, maxBytes: 1000));
        Assert.Equal(["a", "b", "c"], FolderBudget.Excess(files, "d", maxFiles: 10, maxBytes: 150));
        Assert.Equal(["b"], FolderBudget.Excess(files, "a", maxFiles: 3, maxBytes: 1000));
        Assert.Empty(FolderBudget.Excess(files, "d"));
    }

    [Fact]
    public void LeNettoyageNeToucheQueSonModele()
    {
        var folder = Directory.CreateTempSubdirectory("bcb-plafond").FullName;
        try
        {
            string Add(string name, int age)
            {
                var path = Path.Combine(folder, name);
                File.WriteAllBytes(path, new byte[10]);
                File.SetLastWriteTimeUtc(path, DateTime.UtcNow.AddMinutes(-age));
                return path;
            }
            var other = Add("capture_a_la_main.png", 99);
            var old = Add("20261222_analyse_ecran-inconnu_010000.png", 2);
            var recent = Add("20261222_analyse_ecran-inconnu_020000.png", 1);
            Assert.Equal(1, FolderBudget.Prune(folder, "*_analyse_ecran-inconnu_*.png", recent, maxFiles: 1));
            Assert.False(File.Exists(old));
            Assert.True(File.Exists(recent) && File.Exists(other));
        }
        finally
        {
            Directory.Delete(folder, true);
        }
    }
}
