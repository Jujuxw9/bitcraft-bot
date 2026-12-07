using BitcraftBot.Perception.Capture;
using BitcraftBot.Perception.Screen;
using Xunit;

namespace BitcraftBot.Tests;

// v0.4.57 (vérif de la ligne 13 du 07/12) : la goutte bleue de la mini-carte est testée avant le voile.
// Une nuit sombre peut ressembler au voile ; la goutte bleue, elle, disparaît sous le voile.
public class V0457Tests
{
    private const int W = 1920;
    private const int H = 1080;

    private static Frame Uniform(byte r, byte g, byte b)
    {
        var px = new byte[W * H * 4];
        for (var i = 0; i < px.Length; i += 4)
        {
            px[i] = b;
            px[i + 1] = g;
            px[i + 2] = r;
            px[i + 3] = 255;
        }
        return new Frame { Pixels = px, Width = W, Height = H, CapturedAt = DateTime.Now, Source = new ScreenRect(0, 0, W, H) };
    }

    // Goutte bleue du personnage (21, 86, 126) au centre de la mini-carte.
    private static void Marker(Frame f)
    {
        for (var y = MinimapCone.CenterY - 6; y <= MinimapCone.CenterY + 6; y++)
        {
            for (var x = MinimapCone.CenterX - 6; x <= MinimapCone.CenterX + 6; x++)
            {
                var i = (y * W + x) * 4;
                f.Pixels[i] = 126;
                f.Pixels[i + 1] = 86;
                f.Pixels[i + 2] = 21;
            }
        }
    }

    private static void Veil(Frame f)
    {
        var v = ScreenVeil.Color;
        for (var i = 0; i < f.Pixels.Length; i += 4)
        {
            f.Pixels[i] = (byte)Math.Round(0.8 * v.B + 0.2 * f.Pixels[i]);
            f.Pixels[i + 1] = (byte)Math.Round(0.8 * v.G + 0.2 * f.Pixels[i + 1]);
            f.Pixels[i + 2] = (byte)Math.Round(0.8 * v.R + 0.2 * f.Pixels[i + 2]);
        }
    }

    [Fact]
    public void Nuit_sombre_ressemble_au_voile_mais_goutte_bleue_visible()
    {
        // Paysage de nuit bleu-gris sombre : dans la plage du voile, d'où l'ordre des contrôles.
        var night = Uniform(40, 45, 60);
        Marker(night);
        Assert.True(ScreenVeil.IsVeiled(night));
        Assert.True(MinimapCone.PlayerVisible(night));
    }

    [Fact]
    public void Goutte_bleue_plus_reconnue_sous_le_voile()
    {
        var f = Uniform(120, 140, 90);
        Marker(f);
        Assert.True(MinimapCone.PlayerVisible(f));
        Veil(f);
        Assert.True(ScreenVeil.IsVeiled(f));
        Assert.False(MinimapCone.PlayerVisible(f));
    }
}
