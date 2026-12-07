using BitcraftBot.Perception.Capture;
using BitcraftBot.Perception.Screen;
using Xunit;

namespace BitcraftBot.Tests;

// v0.4.50 (P3, D-106) : premier coup. Taches vertes séparées (arbre survolé + chariot allumé en même temps),
// couleurs officielles du contour (rouge, orange, bleu refusés), fougère reconnue à la taille, bas du tronc visé.
public class V0450Tests
{
    private const int W = 1920;
    private const int H = 1080;

    // Image grise (fond neutre, aucune couleur de contour).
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

    // Couleur officielle, plus ou moins vive (le vert mesuré en jeu est plus vif que la couleur officielle).
    private static (byte R, byte G, byte B) Blend(int r, int g, int b, double k = 1.0) =>
        ((byte)Math.Min(255, Math.Round(r * k)), (byte)Math.Min(255, Math.Round(g * k)), (byte)Math.Min(255, Math.Round(b * k)));

    // Contour rectangulaire de 2 px (comme le jeu) dans la couleur donnée.
    private static void Outline(Frame f, int x0, int y0, int x1, int y1, (byte R, byte G, byte B) c)
    {
        void Set(int x, int y)
        {
            var i = y * f.Stride + x * 4;
            f.Pixels[i] = c.B;
            f.Pixels[i + 1] = c.G;
            f.Pixels[i + 2] = c.R;
        }
        for (var t = 0; t < 2; t++)
        {
            for (var x = x0; x <= x1; x++)
            {
                Set(x, y0 + t);
                Set(x, y1 - t);
            }
            for (var y = y0; y <= y1; y++)
            {
                Set(x0 + t, y);
                Set(x1 - t, y);
            }
        }
    }

    private static readonly (byte, byte, byte) Green = Blend(0, 164, 23);

    [Theory]
    [InlineData(0.9)]
    [InlineData(1.0)]
    [InlineData(1.2)]
    public void OfficialColorsAreRecognised(double k)
    {
        var g = Blend(0, 164, 23, Math.Max(k, 1.0));
        Assert.True(HoverOutline.IsOutlineGreen(g.R, g.G, g.B));
        var r = Blend(147, 16, 16, k);
        Assert.True(OutlineScan.IsOutlineRed(r.R, r.G, r.B));
        Assert.False(HoverOutline.IsOutlineGreen(r.R, r.G, r.B));
        var o = Blend(197, 139, 22, k);
        Assert.True(OutlineScan.IsOutlineOrange(o.R, o.G, o.B));
        Assert.False(OutlineScan.IsOutlineRed(o.R, o.G, o.B));
        var b = Blend(84, 109, 125, k);
        Assert.True(OutlineScan.IsOutlineBlue(b.R, b.G, b.B));
        Assert.False(OutlineScan.IsOutlineRed(b.R, b.G, b.B));
        // Gris neutre et herbe claire : rien.
        Assert.False(OutlineScan.IsOutlineBlue(70, 70, 70));
        Assert.False(OutlineScan.IsOutlineOrange(70, 70, 70));
        Assert.False(HoverOutline.IsOutlineGreen(96, 170, 60));
    }

    [Fact]
    public void TreeAndCartGiveTwoBlobsAndTheOneUnderTheMouseIsKept()
    {
        var baseline = Blank();
        var look = Copy(baseline);
        Outline(look, 900, 300, 1000, 700, Green);   // arbre survolé (milieu de l'écran)
        Outline(look, 400, 600, 520, 700, Green);    // chariot allumé en même temps
        var scan = OutlineScan.Analyze(look, baseline);
        Assert.Equal(2, scan.Blobs.Count);
        var near = OutlineScan.Near(scan, 950, 650);
        Assert.NotNull(near);
        Assert.InRange(near!.MinX, 898, 902);
        Assert.InRange(near.MaxX, 996, 1000);
        Assert.Null(OutlineScan.RefusedColor(scan));
    }

    [Fact]
    public void CartAloneLitIsNotUnderTheMouse()
    {
        var baseline = Blank();
        var look = Copy(baseline);
        Outline(look, 400, 600, 520, 700, Green);
        var scan = OutlineScan.Analyze(look, baseline);
        Assert.Single(scan.Blobs);
        Assert.Null(OutlineScan.Near(scan, 950, 500));
    }

    [Fact]
    public void GreenAlreadyThereBeforeHoverIsIgnored()
    {
        var baseline = Blank();
        Outline(baseline, 400, 600, 520, 700, Green);
        var look = Copy(baseline);
        Assert.Empty(OutlineScan.Analyze(look, baseline).Blobs);
    }

    [Theory]
    [InlineData(147, 16, 16, "rouge")]
    [InlineData(197, 139, 22, "orange")]
    [InlineData(84, 109, 125, "bleu")]
    public void RedOrangeOrBlueOutlineIsRefused(int r, int g, int b, string word)
    {
        var baseline = Blank();
        var look = Copy(baseline);
        Outline(look, 900, 300, 1000, 700, Blend(r, g, b));
        var scan = OutlineScan.Analyze(look, baseline);
        Assert.Empty(scan.Blobs);
        Assert.Contains(word, OutlineScan.RefusedColor(scan), StringComparison.Ordinal);
    }

    [Fact]
    public void SmallBlobIsRefusedAsFern()
    {
        // Fougère : tache d'environ 1/8 d'un tronc.
        var baseline = Blank();
        var look = Copy(baseline);
        Outline(look, 940, 560, 980, 600, Green);
        var scan = OutlineScan.Analyze(look, baseline);
        var blob = OutlineScan.Near(scan, 960, 580);
        Assert.NotNull(blob);
        Assert.True(blob!.Count < OutlineScan.MinBlobCount);
        KnownObject[] objects = [new("Mature Spruce Tree", 0, KnownKind.Tree, IsTarget: true, Cases: 5)];
        var (best, reasons) = OutlinePick.Choose([new OutlineCandidate(960, 580, blob)], W, objects);
        Assert.Null(best);
        Assert.Contains(reasons, r => r.Contains("trop petite", StringComparison.Ordinal));
    }

    [Fact]
    public void FernCloserThanTheTreeNeedsATreeSizedBlob()
    {
        var at = (int)Math.Round(HoverOutline.PredictedFraction(0) * W);
        KnownObject[] objects =
        [
            new("Mature Spruce Tree", 2, KnownKind.Tree, IsTarget: true, Cases: 6),
            new("Fern", -3, KnownKind.Small, Cases: 2),
        ];
        var medium = new OutlineCandidate(at, 500, new OutlineBox(at - 30, 400, at + 30, 600, 300));
        var (best, reasons) = OutlinePick.Choose([medium], W, objects);
        Assert.Null(best);
        Assert.Contains(reasons, r => r.Contains("Fern", StringComparison.Ordinal));
        var big = new OutlineCandidate(at, 500, new OutlineBox(at - 50, 300, at + 50, 700, 1200));
        Assert.NotNull(OutlinePick.Choose([big], W, objects).Best);
        // Fougère plus loin que l'arbre : la tache moyenne suffit.
        KnownObject[] farFern = [objects[0], new("Fern", -3, KnownKind.Small, Cases: 12)];
        Assert.NotNull(OutlinePick.Choose([medium], W, farFern).Best);
    }

    [Fact]
    public void SmallResourcesDoNotDecideTheDirection()
    {
        // Une fougère plus près en angle que l'arbre ne fait pas refuser un grand contour (règle de v0.4.44).
        var at = (int)Math.Round(HoverOutline.PredictedFraction(0) * W);
        KnownObject[] objects =
        [
            new("Mature Spruce Tree", 8, KnownKind.Tree, IsTarget: true, Cases: 6),
            new("Fern", 0, KnownKind.Small, Cases: 9),
        ];
        var big = new OutlineCandidate(at, 500, new OutlineBox(at - 50, 300, at + 50, 700, 1200));
        Assert.NotNull(OutlinePick.Choose([big], W, objects).Best);
    }

    [Fact]
    public void TrunkPointIsLowOnTheBlobButNeverOnTheInterface()
    {
        var c = new OutlineCandidate(950, 400, new OutlineBox(900, 300, 1000, 700, 1200));
        var (x, y) = OutlineScan.TrunkPoint(c, W, H);
        Assert.Equal(950, x);
        Assert.InRange(y, 640, 660);
        // Tache qui descend dans la barre du bas : limité à 72 % de la hauteur.
        var low = new OutlineCandidate(950, 600, new OutlineBox(900, 500, 1000, 900, 1200));
        Assert.True(OutlineScan.TrunkPoint(low, W, H).Y <= (int)(H * 0.72));
        // Jamais plus haut que le point qui a allumé le contour.
        var high = new OutlineCandidate(950, 690, new OutlineBox(900, 300, 1000, 700, 1200));
        Assert.Equal(690, OutlineScan.TrunkPoint(high, W, H).Y);
    }
}
