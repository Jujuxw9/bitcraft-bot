using BitcraftBot.Engine.Deposit;
using BitcraftBot.Input.Actions;
using BitcraftBot.Input.Human;
using BitcraftBot.Perception.Capture;
using BitcraftBot.Perception.Screen;
using BitcraftBot.Server.World;

namespace BitcraftBot.Tests.EngineTests;

// Cycle (21/12) : dépôt du sac au Settlement Stash, Maj + clic pile par pile. Geste du contrôleur (Maj toujours relâchée),
// choix de la poche, preuve du serveur, cases de la fenêtre INVENTORY (calcul et capture de Julien si elle est présente).
public class BagDepositTests
{
    private sealed class Device : IInputDevice
    {
        public readonly List<string> Events = [];
        public (int X, int Y) Cursor = (500, 500);
        public bool FailLeftUp;
        public Action? OnLeftDown;

        public (int X, int Y) CursorPosition() => Cursor;
        public bool IsForeground(IntPtr window) => true;
        public void MoveTo(int x, int y) => Cursor = (x, y);
        public void LeftDown() { Events.Add("left down"); OnLeftDown?.Invoke(); }

        public void LeftUp()
        {
            Events.Add("left up");
            if (FailLeftUp)
            {
                throw new InvalidOperationException("Envoi refusé par Windows (code 5).");
            }
        }

        public void KeyDown(ushort scanCode) => Events.Add($"down {GameKeys.Name(scanCode)}");
        public void KeyUp(ushort scanCode) => Events.Add($"up {GameKeys.Name(scanCode)}");
    }

    private static (ActionController Controller, Device Device) Make()
    {
        var device = new Device();
        var context = new ActionContext { GameWindow = () => new IntPtr(42), GameVisible = () => true };
        var controller = new ActionController(device, context, random: new Random(1), delay: (_, t) => { t.ThrowIfCancellationRequested(); return Task.CompletedTask; });
        return (controller, device);
    }

    private static readonly SafeArea Screen = new(0, 0, 1919, 1079);
    private static readonly SafeArea Cell = new(40, 230, 80, 280);

    [Fact]
    public async Task ShiftClickPressesShiftOnlyAroundTheClickAndReleasesBoth()
    {
        var (controller, device) = Make();
        var r = await controller.ShiftClickAsync("sac", 62, 256, Screen, new HumanMouse(new Random(2)), Cell);
        Assert.True(r.Done, r.Detail);
        Assert.Equal(["down Maj", "left down", "left up", "up Maj"], device.Events);
        Assert.Equal((62, 256), device.Cursor);
        Assert.False(controller.HoldsInput);
    }

    [Fact]
    public async Task ShiftIsReleasedEvenWhenTheButtonReleaseFailsOrTheBotIsHalted()
    {
        var (controller, device) = Make();
        device.FailLeftUp = true;
        var r = await controller.ShiftClickAsync("sac", 62, 256, Screen, new HumanMouse(new Random(2)), Cell);
        Assert.Equal(ActionOutcome.Erreur, r.Outcome);
        Assert.Equal(["down Maj", "left down", "left up", "up Maj"], device.Events);

        (controller, device) = Make();
        device.OnLeftDown = () => controller.Halt("essai");
        r = await controller.ShiftClickAsync("sac", 62, 256, Screen, new HumanMouse(new Random(2)), Cell);
        Assert.Equal(ActionOutcome.Interrompu, r.Outcome);
        Assert.Equal(["down Maj", "left down", "left up", "up Maj"], device.Events);
        Assert.False(controller.HoldsInput);
    }

    [Fact]
    public async Task ShiftClickOutsideTheCellSendsNothing()
    {
        var (controller, device) = Make();
        var r = await controller.ShiftClickAsync("sac", 200, 256, Screen, new HumanMouse(new Random(2)), Cell);
        Assert.Equal(ActionOutcome.Refuse, r.Outcome);
        Assert.Empty(device.Events);
    }

    private const int Wood = 10;
    private const int Bread = 20;
    private const int Trunk = 30;

    private static PocketInfo P(int? item, int quantity = 5, bool cargo = false, bool locked = false) =>
        new(0, item is { } id ? new ItemStackInfo(id, quantity, cargo) : null, locked);

    // 6 cases d'objets + 1 case de cargo.
    private static BagLayout Bag(params PocketInfo[] pockets) => new(pockets, 6);

    [Fact]
    public void PocketPicksTheFirstStackOfTheItemSkippingRefusedLockedAndCargo()
    {
        var bag = Bag(P(Bread), P(Wood, locked: true), P(Wood), P(null), P(Wood, 3), P(Bread), P(Trunk, 1, cargo: true));
        Assert.Equal(2, BagPick.Pocket(bag, Wood, false, new HashSet<int>()));
        Assert.Equal(4, BagPick.Pocket(bag, Wood, false, new HashSet<int> { 2 }));
        Assert.Null(BagPick.Pocket(bag, Wood, false, new HashSet<int> { 2, 4 }));
        Assert.Equal(6, BagPick.Pocket(bag, Trunk, true, new HashSet<int>()));
        Assert.Null(BagPick.Pocket(bag, Trunk, false, new HashSet<int>()));
        Assert.Equal([true, null, true, false, true, true], BagPick.ItemOccupancy(bag));
    }

    [Fact]
    public void CompareTellsMovedUnchangedAndWrongPocket()
    {
        var before = Bag(P(Bread), P(Wood), P(Wood), P(null), P(null), P(null), P(null));
        Assert.Equal(BagClickOutcome.Moved, BagPick.Compare(before, Bag(P(Bread), P(null), P(Wood), P(null), P(null), P(null), P(null)), 1));
        Assert.Equal(BagClickOutcome.Moved, BagPick.Compare(before, Bag(P(Bread), P(Wood, 2), P(Wood), P(null), P(null), P(null), P(null)), 1));
        Assert.Equal(BagClickOutcome.Unchanged, BagPick.Compare(before, before, 1));
        // Le pain est parti à la place du bois : mauvaise case, on s'arrête.
        Assert.Equal(BagClickOutcome.OtherChanged, BagPick.Compare(before, Bag(P(null), P(Wood), P(Wood), P(null), P(null), P(null), P(null)), 1));
    }

    [Fact]
    public void PlannerNeverMovesFoodOrToolsFromTheBag()
    {
        var planner = new DepositPlanner(id => id == Bread, id => id == 99);
        var bag = new InventoryInfo(1, 7, 0, 0, 6, [new(Bread, 4, false), new(99, 1, false), new(Wood, 5, false), new(Trunk, 1, true)]);
        var moves = planner.Plan([new DepositSource(SourceKind.Sac, bag)]);
        Assert.Equal([(Wood, false), (Trunk, true)], moves.Select(m => (m.ItemId, m.IsCargo)));
    }

    private static readonly OpenWindow Inventory = new(WindowKind.Fenetre, new ScreenRect(14, 121, 314, 643), "INVENTORY", Dark: true, Active: true);

    [Fact]
    public void CellsFollowTheFrameAndTheLayoutIsChecked()
    {
        Assert.Equal(new ScreenRect(38, 228, 50, 58), BagGrid.Cell(Inventory, 0, 25));
        Assert.Equal(new ScreenRect(92, 296, 50, 58), BagGrid.Cell(Inventory, 6, 25));
        Assert.Equal(new ScreenRect(254, 500, 50, 58), BagGrid.Cell(Inventory, 24, 25));
        Assert.Null(BagGrid.Cell(Inventory, 25, 25));
        Assert.Equal(new ScreenRect(119, 145, 104, 64), BagGrid.CargoCell(Inventory));
        Assert.Null(BagGrid.CheckLayout(Inventory, 25));
        Assert.Null(BagGrid.CheckLayout(Inventory, 21));
        // Plus de cases que la fenêtre n'en montre : refus (fenêtre plus haute ou défilement : à vérifier en jeu).
        Assert.NotNull(BagGrid.CheckLayout(Inventory, 30));
        Assert.NotNull(BagGrid.CheckLayout(Inventory with { Area = new ScreenRect(14, 121, 368, 643) }, 25));
        Assert.NotNull(BagGrid.CheckLayout(Inventory with { Dark = false }, 25));
        // Ailleurs à l'écran : la grille suit le cadre.
        Assert.Equal(new ScreenRect(124, 307, 50, 58), BagGrid.Cell(Inventory with { Area = new ScreenRect(100, 200, 314, 643) }, 0, 25));
    }

    [Fact]
    public void MismatchesIgnoreLockedPockets()
    {
        Assert.Empty(BagGrid.Mismatches([true, true, false], [true, null, false]));
        Assert.Equal([2], BagGrid.Mismatches([true, true, true], [true, null, false]));
        Assert.Equal([3], BagGrid.Mismatches([true, true, true], [true, true, true, false]));
    }

    [Fact]
    public void StashMustBeTheOnlyTargetBesideTheBag()
    {
        var stash = new OpenWindow(WindowKind.Fenetre, new ScreenRect(458, 290, 908, 490), "SETTLEMENT STASH", Dark: true, Active: true);
        var cart = new OpenWindow(WindowKind.Fenetre, new ScreenRect(1517, 485, 368, 220), "CHATGPT CART (I)", Dark: true);
        Assert.True(StashScreen.BagTargetIsStash([Inventory, stash, cart]));
        Assert.False(StashScreen.BagTargetIsStash([Inventory, stash with { Active = false }, cart]));
        Assert.False(StashScreen.BagTargetIsStash([Inventory, stash, cart with { Active = true }]));
    }

    // Case dessinée : fond de fenêtre, bordure grise, dégradé gris (vide) ou carré coloré (plein).
    private static Frame Synthetic(bool icon)
    {
        var frame = new Frame { Pixels = new byte[200 * 100 * 4], Width = 200, Height = 100, CapturedAt = DateTime.Now, Source = new ScreenRect(0, 0, 200, 100) };
        for (var y = 0; y < 100; y++)
        {
            for (var x = 0; x < 200; x++)
            {
                var (r, g, b) = (46, 43, 59);
                if (x is >= 10 and < 60 && y is >= 10 and < 68)
                {
                    var t = (y - 10) / 58.0;
                    (r, g, b) = ((int)(49 + 50 * t), (int)(46 + 52 * t), (int)(61 + 43 * t));
                    if (icon && x is >= 22 and < 48 && y is >= 22 and < 56)
                    {
                        (r, g, b) = (150, 90, 40);
                    }
                }
                var i = (y * 200 + x) * 4;
                frame.Pixels[i] = (byte)b;
                frame.Pixels[i + 1] = (byte)g;
                frame.Pixels[i + 2] = (byte)r;
                frame.Pixels[i + 3] = 255;
            }
        }
        return frame;
    }

    [Fact]
    public void OccupiedMeansAnIconInTheCell()
    {
        var cell = new ScreenRect(10, 10, 50, 58);
        Assert.False(BagGrid.IsOccupied(Synthetic(false), cell));
        Assert.True(BagGrid.IsOccupied(Synthetic(true), cell));
    }

    // Capture de Julien du 21/12 (stash ouvert), hors de Git : variable BITCRAFT_CAPTURE_STASH, sinon le dossier des captures
    // du dépôt (ReplayCaptures.Depot : BITCRAFT_CAPTURES_DEPOT ou images/analyse/depot, ignoré par Git).
    // Absente : test non applicable. 1919 × 1079 : complétée d'un pixel pour faire 1920 × 1080.
    [Fact]
    public async Task RealCaptureShowsTheFiveFirstCellsFullAndTheRestEmpty()
    {
        var path = Environment.GetEnvironmentVariable("BITCRAFT_CAPTURE_STASH") is { Length: > 0 } env
            ? env
            : BitcraftBot.Tests.Replay.ReplayCaptures.Depot("4-fenetre-stash-ouverte") ?? "";
        if (!File.Exists(path))
        {
            return;
        }
        var frame = Pad(await HudReaderReferenceTests.LoadFrameAsync(path), 1920, 1080);
        var windows = WindowFrames.Detect(frame);
        var inventory = Assert.Single(windows, w => w.Area.X < 100 && w.SizeMatches);
        Assert.Equal((14, 121, 314), (inventory.Area.X, inventory.Area.Y, inventory.Area.Width));
        Assert.InRange(inventory.Area.Height, 641, 645);
        Assert.True(inventory.Active);
        Assert.Null(BagGrid.CheckLayout(inventory, 25));
        var full = BagGrid.Occupancy(frame, inventory, 25);
        Assert.Equal(Enumerable.Range(0, 25).Select(i => i < 5), full);
        Assert.False(BagGrid.IsOccupied(frame, BagGrid.CargoCell(inventory)));
        // Le stash (au centre) est jaune, le chariot (à droite) gris.
        Assert.Contains(windows, w => w.Area.X is > 400 and < 500 && w.Active);
        Assert.Contains(windows, w => w.Area.X > 1400 && !w.Active);
    }

    private static Frame Pad(Frame f, int width, int height)
    {
        if (f.Width == width && f.Height == height)
        {
            return f;
        }
        var pixels = new byte[width * height * 4];
        for (var y = 0; y < Math.Min(height, f.Height); y++)
        {
            Array.Copy(f.Pixels, y * f.Stride, pixels, y * width * 4, Math.Min(width, f.Width) * 4);
        }
        return new Frame { Pixels = pixels, Width = width, Height = height, CapturedAt = f.CapturedAt, Source = new ScreenRect(0, 0, width, height) };
    }

    // v0.5.16 (relecture) : repas au stash : le sac posé sur le stash empêche le clic ; côte à côte, le clic est permis.
    [Fact]
    public void MealClickIsRefusedWhenAWindowTouchesTheStash()
    {
        var stash = new OpenWindow(WindowKind.Fenetre, new ScreenRect(458, 290, 908, 490), "SETTLEMENT STASH", Dark: true, Active: true);
        var bagOver = new OpenWindow(WindowKind.Fenetre, new ScreenRect(600, 400, 314, 650), "INVENTORY", Dark: true);
        var bagAside = new OpenWindow(WindowKind.Fenetre, new ScreenRect(14, 121, 314, 650), "INVENTORY", Dark: true);
        Assert.Contains("INVENTORY", StashScreen.MealClickRefusal(stash, [stash, bagOver]));
        Assert.Null(StashScreen.MealClickRefusal(stash, [stash, bagAside]));
    }
}
