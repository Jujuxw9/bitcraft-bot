using BitcraftBot.Perception.Capture;
using BitcraftBot.Perception.Screen;
using Xunit;

namespace BitcraftBot.Tests;

// v0.4.51 (vérif de la ligne 5, D-107) : la tache sous la souris ne peut plus être une miette verte (herbe, feuille
// qui bouge) plus proche de la souris que le contour de l'arbre survolé.
public class V0451Tests
{
    private const int W = 1920;
    private const int H = 1080;
    private static readonly (byte R, byte G, byte B) Green = (0, 164, 23);

    private static Frame Blank()
    {
        var px = new byte[W * H * 4];
        for (var i = 0; i < px.Length; i += 4)
        {
            px[i] = 70;
            px[i + 1] = 70;
            px[i + 2] = 70;
            px[i + 3] = 255;
        }
        return new Frame { Pixels = px, Width = W, Height = H, CapturedAt = DateTime.Now, Source = new ScreenRect(0, 0, W, H) };
    }

    private static Frame Copy(Frame f) =>
        new() { Pixels = (byte[])f.Pixels.Clone(), Width = f.Width, Height = f.Height, CapturedAt = f.CapturedAt, Source = f.Source };

    private static void Fill(Frame f, int x0, int y0, int x1, int y1)
    {
        for (var y = y0; y <= y1; y++)
        {
            for (var x = x0; x <= x1; x++)
            {
                var i = y * f.Stride + x * 4;
                f.Pixels[i] = Green.B;
                f.Pixels[i + 1] = Green.G;
                f.Pixels[i + 2] = Green.R;
            }
        }
    }

    // Contour rectangulaire de 2 px.
    private static void Outline(Frame f, int x0, int y0, int x1, int y1)
    {
        Fill(f, x0, y0, x1, y0 + 1);
        Fill(f, x0, y1 - 1, x1, y1);
        Fill(f, x0, y0, x0 + 1, y1);
        Fill(f, x1 - 1, y0, x1, y1);
    }

    [Fact]
    public void SpeckNextToTheMouseDoesNotHideTheTree()
    {
        var baseline = Blank();
        var look = Copy(baseline);
        Outline(look, 900, 200, 1000, 700);   // arbre : survol sur le tronc, près du bas
        Fill(look, 940, 640, 945, 645);       // miette verte juste à côté de la souris
        var scan = OutlineScan.Analyze(look, baseline);
        Assert.Equal(2, scan.Blobs.Count);
        var near = OutlineScan.Near(scan, 950, 650);
        Assert.NotNull(near);
        Assert.True(near!.Count >= OutlineScan.MinBlobCount);
        Assert.InRange(near.MinX, 898, 902);
    }

    [Fact]
    public void SpeckAloneIsNothing()
    {
        var baseline = Blank();
        var look = Copy(baseline);
        Fill(look, 940, 640, 945, 645);
        var scan = OutlineScan.Analyze(look, baseline);
        Assert.Single(scan.Blobs);
        Assert.Null(OutlineScan.Near(scan, 950, 650));
    }

    [Fact]
    public void BoxThatContainsTheMouseWinsOverACloserCentre()
    {
        var baseline = Blank();
        var look = Copy(baseline);
        Outline(look, 900, 200, 1000, 700);   // grand arbre, la souris est dedans
        Outline(look, 1010, 640, 1050, 680);  // petite tache juste à droite (centre plus proche de la souris)
        var scan = OutlineScan.Analyze(look, baseline);
        var near = OutlineScan.Near(scan, 990, 660);
        Assert.NotNull(near);
        Assert.InRange(near!.MinX, 898, 902);
    }
}
