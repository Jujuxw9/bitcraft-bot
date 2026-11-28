using BitcraftBot.Input;
using BitcraftBot.Input.Actions;
using BitcraftBot.Perception.Screen;
using Xunit;

namespace BitcraftBot.Tests;

// v0.4.39 : cône de la mini-carte lu en forêt sombre ; petits pas (S, Z, Q, D) tenus un court instant.
public class V0439Tests
{
    private static Task<BitcraftBot.Perception.Capture.Frame> Load(string name) =>
        HudReaderReferenceTests.LoadFrameAsync(Path.Combine(HudReaderReferenceTests.FindRepoRoot(), "images", "analyse", name));

    [Theory]
    [InlineData("20261128_analyse_apres-w_184542.png", 1, 80)]   // cône vers le haut (nord), vu à l'œil
    [InlineData("20261128_analyse_apres-w_184646.png", 310, 60)] // cône vers le nord-ouest, en partie sur une zone noire
    [InlineData("20261128_analyse_apres-w_185044.png", 291, 80)]
    public async Task ConeReadOnDarkForestMinimap(string file, double expected, int minPixels)
    {
        var heading = MinimapCone.Read(await Load(file), out var why, minPixels);
        Assert.True(heading is not null, why);
        Assert.True(CameraHeading.Gap(expected, heading!.Bearing) <= 15, $"{heading.Bearing:0}°");
    }

    private sealed class KeyDevice : IInputDevice
    {
        public List<string> Events { get; } = [];
        public (int X, int Y) CursorPosition() => (960, 540);
        public bool IsForeground(IntPtr window) => true;
        public void MoveTo(int x, int y) { }
        public void LeftDown() { }
        public void LeftUp() { }
        public void KeyDown(ushort scanCode) => Events.Add($"down {scanCode:X2}");
        public void KeyUp(ushort scanCode) => Events.Add($"up {scanCode:X2}");
    }

    [Fact]
    public async Task HoldPressesAndAlwaysReleases()
    {
        var device = new KeyDevice();
        var waits = new List<int>();
        var controller = new ActionController(device, new ActionContext { GameWindow = () => new IntPtr(1), GameVisible = () => true },
            delay: (ms, _) => { waits.Add(ms); return Task.CompletedTask; });
        Assert.True((await controller.HoldAsync("pas", GameKeys.S, 160)).Done);
        Assert.Equal(["down 1F", "up 1F"], device.Events);
        Assert.InRange(waits[0], 160, 190);
    }

    [Fact]
    public async Task HoldRefusesForbiddenKeys()
    {
        var device = new KeyDevice();
        var controller = new ActionController(device, new ActionContext { GameWindow = () => new IntPtr(1), GameVisible = () => true },
            delay: (_, _) => Task.CompletedTask);
        Assert.False((await controller.HoldAsync("chariot", GameKeys.V, 160)).Done);
        Assert.False((await controller.HoldAsync("bateau", GameKeys.B, 160)).Done);
        Assert.Empty(device.Events);
    }
}
