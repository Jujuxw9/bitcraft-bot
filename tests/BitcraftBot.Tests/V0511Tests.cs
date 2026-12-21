using BitcraftBot.Perception.Screen;
using Xunit;

namespace BitcraftBot.Tests;

// v0.5.11 (essai du 21/12, forêt sombre) : faux bleu des ombres ignoré quand l'arbre est entouré de vert sous la souris.
public class V0511Tests
{
    private static readonly OutlineBox Tree = new(640, 300, 720, 560, 420);

    [Fact]
    public void BlueNoiseIgnoredWhenTreeOutlinedUnderMouse()
    {
        var scan = new OutlineScanResult([Tree], 0, 0, 163);
        Assert.NotNull(OutlineScan.RefusedColor(scan));
        Assert.Null(OutlineScan.RefusedColorAt(scan, 673, 449));
    }

    [Fact]
    public void BlueRefusedWithoutGreenUnderMouse()
    {
        var scan = new OutlineScanResult([], 0, 0, 163);
        Assert.Contains("bleu", OutlineScan.RefusedColorAt(scan, 673, 449));
    }

    [Fact]
    public void BlueRefusedWhenGreenFarFromMouse()
    {
        var scan = new OutlineScanResult([Tree], 0, 0, 163);
        Assert.Contains("bleu", OutlineScan.RefusedColorAt(scan, 1500, 900));
    }

    [Fact]
    public void BlueRefusedWhenBiggerThanGreen()
    {
        var scan = new OutlineScanResult([Tree], 0, 0, 600);
        Assert.Contains("bleu", OutlineScan.RefusedColorAt(scan, 673, 449));
    }

    [Fact]
    public void RedAlwaysRefused()
    {
        var scan = new OutlineScanResult([Tree], 120, 0, 0);
        Assert.Contains("rouge", OutlineScan.RefusedColorAt(scan, 673, 449));
    }

    [Fact]
    public void SmallGreenDoesNotOverrideBlue()
    {
        var scan = new OutlineScanResult([new OutlineBox(660, 430, 690, 470, 150)], 0, 0, 120);
        Assert.Contains("bleu", OutlineScan.RefusedColorAt(scan, 673, 449));
    }
}
