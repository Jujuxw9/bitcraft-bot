using BitcraftBot.Perception.Capture;
using BitcraftBot.Perception.Hud;
using BitcraftBot.Perception.Ocr;
using BitcraftBot.Perception.Screen;

namespace BitcraftBot.Tests;

// Essai du 24/12 : la grande carte zoomée (23 % de gris) n'était plus reconnue, tous les gestes étaient refusés et le cycle s'arrêtait.
public class WorldMapMarksTests
{
    // Carte dessinée avec les couleurs mesurées : terrain vert et neige partout, éléments fixes à leur place.
    private static Frame Map(bool panel = true, bool cross = true, bool bar = true, double veil = 0)
    {
        const int w = 1920, h = 1080;
        var pixels = new byte[w * h * 4];
        void Fill(int x0, int y0, int x1, int y1, (int R, int G, int B) c)
        {
            for (var y = y0; y < y1; y++)
            {
                for (var x = x0; x < x1; x++)
                {
                    var i = (y * w + x) * 4;
                    byte Mix(int value, int dark) => (byte)(value * (1 - veil) + dark * veil);
                    (pixels[i], pixels[i + 1], pixels[i + 2], pixels[i + 3]) = (Mix(c.B, 34), Mix(c.G, 27), Mix(c.R, 29), 255);
                }
            }
        }
        Fill(0, 0, w, h, (84, 88, 72));
        Fill(400, 0, 940, 440, (175, 175, 173));
        if (panel)
        {
            Fill(1603, 396, 1904, 446, (21, 86, 126));
            Fill(1603, 446, 1904, 890, (30, 28, 34));
        }
        if (bar)
        {
            Fill(593, 996, 1335, 1048, (34, 33, 37));
        }
        if (cross)
        {
            for (var d = 0; d < 28; d++)
            {
                Fill(1874 - (28 - d), 46 - d, 1874 + (28 - d), 46 + d + 1, (212, 203, 178));
            }
        }
        return new Frame { Pixels = pixels, Width = w, Height = h, CapturedAt = DateTime.UnixEpoch, Source = new ScreenRect(0, 0, w, h) };
    }

    [Fact]
    public void AZoomedMapIsRecognisedByItsFixedParts()
    {
        var map = Map();
        Assert.True(GameWindows.IsWorldMap(map));
        Assert.Equal(WindowKind.Carte, Assert.Single(GameWindows.Detect(map)).Kind);
        Assert.False(ScreenVeil.IsVeiled(map));
    }

    // Un seul élément manque : ce n'est pas la carte (une fenêtre du jeu a aussi un bandeau bleu).
    [Theory]
    [InlineData(false, true, true)]
    [InlineData(true, false, true)]
    [InlineData(true, true, false)]
    [InlineData(false, false, false)]
    public void AllThreePartsAreNeeded(bool panel, bool cross, bool bar) =>
        Assert.False(GameWindows.IsWorldMap(Map(panel, cross, bar)));

    [Fact]
    public void AMapUnderTheVeilIsNotAnOpenMap() => Assert.False(WorldMapMarks.Seen(Map(veil: 0.8)));

    // Les deux vraies images de l'essai, avant et après le zoom.
    [LocalCaptureTheory("20261224_analyse_apres-w_005947.png", "20261224_analyse_ecran-inconnu_005956.png")]
    [InlineData("20261224_analyse_apres-w_005947.png")]
    [InlineData("20261224_analyse_ecran-inconnu_005956.png")]
    public async Task TheRealMapsAreRecognised(string file)
    {
        var frame = await FrameLoader.LoadAsync(Path.Combine(HudReaderReferenceTests.FindRepoRoot(), "images", "analyse", file));
        Assert.True(WorldMapMarks.Seen(frame));
        if (OcrReader.TryCreate() is { } ocr)
        {
            Assert.Equal(GameScreen.Carte, (await new GameScreenClassifier(ocr).ClassifyAsync(frame)).Screen);
        }
    }
}
