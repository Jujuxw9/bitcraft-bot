using BitcraftBot.Input.Actions;
using BitcraftBot.Server.World;
using Xunit;

namespace BitcraftBot.Tests;

// v0.4.36 : zoom de la grande carte à la molette selon la distance (essai du 28/11 : cible à 6 pixels de l'icône du personnage).
public class V0436Tests
{
    [Fact]
    public void JuliensZoomDoesNotFitShortTrips()
    {
        // 28/11, 14:42 : 0,86 case/pixel pour 5 cases = 6 pixels : clic sur l'icône du personnage, destination refusée.
        Assert.False(MapScale.ScaleFits(0.86, 5));
        Assert.True(MapScale.ScaleFits(0.05, 5));
        Assert.False(MapScale.ScaleFits(0.023, 5)); // v0.4.37 : trop zoomée, mesure imprécise
        Assert.True(MapScale.ScaleFits(30 / 180.0, 30));
        Assert.False(MapScale.ScaleFits(0.6, 300)); // visée trop grossière, même loin
    }

    [Fact]
    public void WantedScaleFollowsDistance()
    {
        Assert.Equal(10 / 180.0, MapScale.WantedScale(10), 6);
        Assert.Equal(MapScale.MaxAimCellsPerPixel, MapScale.WantedScale(1000));
        Assert.Equal(MapScale.MinAimCellsPerPixel, MapScale.WantedScale(0.5));
    }

    [Fact]
    public void NotchesUseMeasuredDirection()
    {
        // Un cran vers le haut divise l'échelle par 1,25 (zoom avant) : de 0,86 à 0,028 ≈ 15 crans, borné à 8.
        Assert.Equal(8, MapScale.NotchesFor(0.86, 0.028, 0.8));
        Assert.Equal(3, MapScale.NotchesFor(0.1, 0.0512, 0.8));
        // Si le haut dézoome (×1,25), il faut descendre.
        Assert.Equal(-3, MapScale.NotchesFor(0.1, 0.0512, 1.25));
        Assert.Equal(0, MapScale.NotchesFor(0.1, 0.05, 1.0));
    }

    private sealed class WheelDevice : IInputDevice
    {
        public List<int> Wheels { get; } = [];
        public (int X, int Y) CursorPosition() => (960, 540);
        public bool IsForeground(IntPtr window) => true;
        public void MoveTo(int x, int y) { }
        public void LeftDown() { }
        public void LeftUp() { }
        public void KeyDown(ushort scanCode) { }
        public void KeyUp(ushort scanCode) { }
        public void Wheel(int notches) => Wheels.Add(notches);
    }

    [Fact]
    public async Task ScrollSendsOneNotchAtATime()
    {
        var device = new WheelDevice();
        var controller = new ActionController(device, new ActionContext { GameWindow = () => new IntPtr(1), GameVisible = () => true },
            delay: (_, _) => Task.CompletedTask);
        Assert.True((await controller.ScrollAsync("zoom", 3)).Done);
        Assert.Equal(new[] { 1, 1, 1 }, device.Wheels.ToArray());
        Assert.False((await controller.ScrollAsync("zoom", 0)).Done);
        Assert.False((await controller.ScrollAsync("zoom", 11)).Done);
    }
}
