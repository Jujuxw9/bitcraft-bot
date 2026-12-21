using BitcraftBot.Perception.Screen;
using Xunit;

namespace BitcraftBot.Tests;

// v0.4.39 : cône de la mini-carte lu en forêt sombre (les petits pas tenus sont retirés au ménage du 14/12).
public class V0439Tests
{
    private static Task<BitcraftBot.Perception.Capture.Frame> Load(string name) =>
        HudReaderReferenceTests.LoadFrameAsync(Path.Combine(HudReaderReferenceTests.FindRepoRoot(), "images", "analyse", name));

    // 3 captures hors de Git : test ignoré, avec la raison, quand elles manquent.
    [LocalCaptureTheory("20261128_analyse_apres-w_184542.png", "20261128_analyse_apres-w_184646.png", "20261128_analyse_apres-w_185044.png")]
    [InlineData("20261128_analyse_apres-w_184542.png", 1, 80)]   // cône vers le haut (nord), vu à l'œil
    [InlineData("20261128_analyse_apres-w_184646.png", 310, 60)] // cône vers le nord-ouest, en partie sur une zone noire
    [InlineData("20261128_analyse_apres-w_185044.png", 291, 80)]
    public async Task ConeReadOnDarkForestMinimap(string file, double expected, int minPixels)
    {
        var heading = MinimapCone.Read(await Load(file), out var why, minPixels);
        Assert.True(heading is not null, why);
        Assert.True(CameraHeading.Gap(expected, heading!.Bearing) <= 15, $"{heading.Bearing:0}°");
    }
}
