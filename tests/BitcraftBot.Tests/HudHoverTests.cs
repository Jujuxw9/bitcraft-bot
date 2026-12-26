using BitcraftBot.Input.Actions;
using BitcraftBot.Input.Human;
using BitcraftBot.Perception.Capture;
using BitcraftBot.Perception.Screen;

namespace BitcraftBot.Tests;

// Souris posée sur le HUD (essai du 26/12) : le bot l'écarte au lieu d'attendre 60 s.
public class HudHoverTests
{
    private static readonly ScreenReading Covered = new(GameScreen.Couvert, "HUD caché en partie (mini-carte)");

    [Theory]
    [InlineData(0.91, 0.15, true)] // mini-carte
    [InlineData(0.50, 0.90, true)] // barres du bas
    [InlineData(0.50, 0.50, false)] // monde
    [InlineData(1.20, 0.90, false)] // deuxième écran
    public void OnlyAMouseOverTheHudIsSuspected(double fx, double fy, bool expected) =>
        Assert.Equal(expected, HudHover.MayHideHud(Covered, [], fx, fy));

    [Theory]
    [InlineData(GameScreen.EnJeu)]
    [InlineData(GameScreen.Voile)]
    [InlineData(GameScreen.Confirmation)]
    [InlineData(GameScreen.Inconnu)]
    [InlineData(GameScreen.Connexion)]
    public void OtherScreensNeverMoveTheMouse(GameScreen screen) =>
        Assert.False(HudHover.MayHideHud(new ScreenReading(screen, ""), [], 0.91, 0.15));

    [Fact]
    public void TheRestPlaceIsOutsideTheHud() => Assert.False(HoverOutline.IsInterface(HudHover.RestX, HudHover.RestY));

    private sealed class Device : IInputDevice
    {
        public (int X, int Y) Cursor = (1750, 150);
        public int Clicks, Keys, Moves;
        public int JulienMovesAt = -1;

        public (int X, int Y) CursorPosition() => Moves == JulienMovesAt ? (Cursor.X + 80, Cursor.Y) : Cursor;
        public bool IsForeground(IntPtr window) => true;
        public void MoveTo(int x, int y) => (Cursor, Moves) = ((x, y), Moves + 1);
        public void LeftDown() => Clicks++;
        public void LeftUp() { }
        public void KeyDown(ushort scanCode) => Keys++;
        public void KeyUp(ushort scanCode) { }
    }

    private static ActionController Make(Device device) => new(device,
        new ActionContext { GameWindow = () => new IntPtr(42), GameVisible = () => true, ScreenNotReady = () => "jeu couvert" },
        random: new Random(1), delay: (_, _) => Task.CompletedTask);

    private static readonly SafeArea Area = new(0, 0, 1919, 1079);

    [Fact]
    public async Task TheMouseLeavesTheHudWithoutAnyClickEvenWhenTheScreenIsRefused()
    {
        var device = new Device();
        var controller = Make(device);
        Assert.True((await controller.MoveOffHudAsync("essai", 691, 388, Area, new HumanMouse(new Random(1)))).Done);
        Assert.InRange(device.Cursor.X, 681, 701);
        Assert.InRange(device.Cursor.Y, 378, 398);
        Assert.Equal((0, 0), (device.Clicks, device.Keys));
        Assert.Equal(ActionOutcome.Refuse, (await controller.MoveAsync("autre", 500, 500, Area, new HumanMouse(new Random(1)))).Outcome);
    }

    [Fact]
    public async Task AMouseHeldByJulienOnlyCancelsTheMove()
    {
        var device = new Device { JulienMovesAt = 3 };
        var controller = Make(device);
        Assert.Equal(ActionOutcome.Interrompu, (await controller.MoveOffHudAsync("essai", 691, 388, Area, new HumanMouse(new Random(1)))).Outcome);
        Assert.False(controller.IsHalted);
    }

    [Theory]
    [InlineData("BitCraft n'est pas la fenêtre active", false)]
    [InlineData("une action est déjà en cours", true)]
    [InlineData("déjà 20 actions dans la minute", true)]
    public void OnlyTheBotsOwnWaitsStaySilent(string why, bool own) => Assert.Equal(own, ActionReadiness.IsOwn(why));
}
