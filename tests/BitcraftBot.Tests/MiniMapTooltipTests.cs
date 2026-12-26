using BitcraftBot.Perception.Capture;
using BitcraftBot.Perception.Hud;
using BitcraftBot.Perception.Screen;

namespace BitcraftBot.Tests;

// Essai du 26/12 (v0.5.30) : souris posée sur la mini-carte, bulle « Open Map » affichée. Le jeu était cru couvert par une fenêtre,
// aucune touche ne partait et les deux F3 ne faisaient rien.
public class MiniMapTooltipTests
{
    // Tout blanc (tous les repères vus), sauf un rectangle sombre.
    private static Frame Covered(int x0, int y0, int x1, int y1)
    {
        const int w = 1920, h = 1080;
        var pixels = new byte[w * h * 4];
        Array.Fill(pixels, (byte)255);
        for (var y = y0; y < y1; y++)
        {
            for (var x = x0; x < x1; x++)
            {
                var i = (y * w + x) * 4;
                (pixels[i], pixels[i + 1], pixels[i + 2]) = (30, 27, 29);
            }
        }
        return new Frame { Pixels = pixels, Width = w, Height = h, CapturedAt = DateTime.UnixEpoch, Source = new ScreenRect(0, 0, w, h) };
    }

    // Place de la bulle mesurée sur les deux images de l'essai.
    [Fact]
    public void TheOpenMapTooltipDoesNotHideTheGame() => Assert.Equal(HudSight.Present, HudMarks.Read(Covered(1735, 10, 1838, 50)).State);

    // Une vraie fenêtre posée sur les boutons de la mini-carte bloque toujours.
    [Fact]
    public void AWindowOverTheMiniMapButtonsStillBlocks() => Assert.Equal(HudSight.PartlyHidden, HudMarks.Read(Covered(1600, 10, 1900, 400)).State);

    [LocalCaptureTheory("20261226_analyse_ecran-inconnu_210708.png", "20261226_analyse_ecran-inconnu_210738.png")]
    [InlineData("20261226_analyse_ecran-inconnu_210708.png")]
    [InlineData("20261226_analyse_ecran-inconnu_210738.png")]
    public async Task TheRealImagesOfTheTrialAreInGame(string file)
    {
        var frame = await FrameLoader.LoadAsync(Path.Combine(HudReaderReferenceTests.FindRepoRoot(), "images", "analyse", file));
        Assert.Equal(HudSight.Present, HudMarks.Read(frame).State);
        Assert.Empty(GameWindows.Detect(frame));
    }
}
