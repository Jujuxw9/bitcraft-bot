using BitcraftBot.Engine;
using BitcraftBot.Engine.Deposit;
using BitcraftBot.Input.Actions;
using BitcraftBot.Perception.Capture;
using BitcraftBot.Perception.Screen;
using BitcraftBot.Server.World;

namespace BitcraftBot.Tests.EngineTests;

// v0.5.11 (assemblage du cycle dans l'application) : règles pures des branchements (touches de véhicule, chariot vu par le
// moteur, abonnement, ordre du dépôt, fenêtres du stash, porte de l'écran pendant le dépôt).
public class CycleAssemblyTests
{
    private sealed class Device : IInputDevice
    {
        public readonly List<string> Events = [];

        public (int X, int Y) CursorPosition() => (0, 0);
        public bool IsForeground(IntPtr window) => true;
        public void MoveTo(int x, int y) { }
        public void LeftDown() => Events.Add("left down");
        public void LeftUp() => Events.Add("left up");
        public void KeyDown(ushort scanCode) => Events.Add($"down 0x{scanCode:X2}");
        public void KeyUp(ushort scanCode) => Events.Add($"up 0x{scanCode:X2}");
    }

    private static (ActionController Controller, Device Device) Make(Func<ushort, string?>? keyRefused = null)
    {
        var device = new Device();
        var context = new ActionContext { GameWindow = () => new IntPtr(42), GameVisible = () => true, KeyRefused = keyRefused ?? (_ => null) };
        var controller = new ActionController(device, context, random: new Random(1), delay: (_, t) => { t.ThrowIfCancellationRequested(); return Task.CompletedTask; });
        return (controller, device);
    }

    [Fact]
    public async Task OnlyShiftVAndShiftBAreSentForTheCartAndVAndBStayForbiddenOtherwise()
    {
        var (controller, device) = Make();
        Assert.True((await controller.PressVehicleChordAsync("chariot", VehicleChord.DeployCart)).Done);
        Assert.True((await controller.PressVehicleChordAsync("chariot", VehicleChord.ToggleCart)).Done);
        Assert.Equal(["down 0x2A", "down 0x2F", "up 0x2F", "up 0x2A", "down 0x2A", "down 0x30", "up 0x30", "up 0x2A"], device.Events);
        device.Events.Clear();
        // Le chemin ordinaire refuse toujours V, B, « - » et « = ».
        foreach (var keys in new[] { new[] { GameKeys.Shift, GameKeys.V }, [GameKeys.Shift, GameKeys.B], [GameKeys.V], [GameKeys.B], [(ushort)0x0C], [(ushort)0x0D] })
        {
            Assert.Equal(ActionOutcome.Refuse, (await controller.PressAsync("essai", keys)).Outcome);
        }
        Assert.Equal(ActionOutcome.Refuse, (await controller.PressVehicleChordAsync("inconnue", (VehicleChord)99)).Outcome);
        Assert.Empty(device.Events);
        Assert.DoesNotContain(GameKeys.V, GameKeys.Allowed.Keys);
        Assert.DoesNotContain(GameKeys.B, GameKeys.Allowed.Keys);
    }

    [Fact]
    public async Task GoatKeyZeroIsRefusedOnTheOrdinaryPathWhenItsSlotHoldsAMountAndAllowedByItsOwnPath()
    {
        // La case 10 (touche 0) contient la chèvre : le chemin ordinaire la refuse (case de véhicule), le geste de la chèvre
        // passe (l'application a vérifié sur le serveur que c'est bien la chèvre).
        var (controller, device) = Make(k => k == GameKeys.ActionBarKeys[9] ? "la case 10 contient un véhicule ou une monture" : null);
        Assert.Equal(ActionOutcome.Refuse, (await controller.PressAsync("ordinaire", GameKeys.ActionBarKeys[9])).Outcome);
        Assert.Empty(device.Events);
        Assert.True((await controller.PressVehicleChordAsync("chèvre", VehicleChord.GoatSlotZero)).Done);
        Assert.Equal(["down 0x0B", "up 0x0B"], device.Events);
    }

    private static CartInfo Cargo(ulong id) => new(id, new ServerPosition(30, 30), false, 0, 1, 1);

    [Fact]
    public void WorldCartPrefersTheDeployedCartAndNeverTheGoat()
    {
        var cart = new VehicleInfo(1, 10, "", VehicleKind.Cart, true, new ServerPosition(3, 3), false, false) { Cargo = Cargo(1) };
        var goat = new VehicleInfo(2, 20, "", VehicleKind.Goat, true, new ServerPosition(6, 6), false, true) { Cargo = Cargo(2) };
        Assert.Equal(1UL, VehicleRule.WorldCart([cart, goat], Cargo(2))!.EntityId);
        // Chariot rangé (ligne gardée, position effacée) : jamais pris pour un chariot sorti ; l'ancienne lecture prenait la chèvre.
        var stored = cart with { Deployed = false, Position = null };
        Assert.Null(VehicleRule.WorldCart([stored, goat], Cargo(2)));
        // Module sans lecture : l'ancienne lecture reste.
        Assert.Equal(5UL, VehicleRule.WorldCart([], Cargo(5))!.EntityId);
    }

    [Fact]
    public void KeeperCartCargoIgnoresAStoredCart()
    {
        var stored = new VehicleInfo(1, 10, "", VehicleKind.Cart, false, null, false, false) { Cargo = Cargo(1) };
        var view = new View([stored]);
        var keeper = new VehicleKeeper(view, new NoSkills(), () => null, (_, _) => Task.CompletedTask, () => DateTimeOffset.UtcNow, (_, _) => { });
        Assert.Null(keeper.CartCargo);
    }

    private sealed class View(IReadOnlyList<VehicleInfo> vehicles) : IVehicleView
    {
        public IReadOnlyList<VehicleInfo> Vehicles => vehicles;

        public bool? FillVehicleFirst => null;
    }

    private sealed class NoSkills : IVehicleSkills;

    [Fact]
    public void SubscriptionReadsTheDeployablesWithTheVehiclesOnly()
    {
        Assert.Contains(Queries.FollowPlayer("ab", 7, null), q => q.Contains("deployable_collectible_state", StringComparison.Ordinal));
        Assert.Contains(Queries.FollowPlayer("ab", 7, null), q => q.Contains("player_settings_state", StringComparison.Ordinal));
        Assert.DoesNotContain(Queries.FollowPlayer("ab", 7, null, withVehicles: false), q => q.Contains("deployable_collectible_state", StringComparison.Ordinal));
        Assert.All(Queries.FollowPlayer("ab", 7, null), q => Assert.StartsWith("SELECT", q, StringComparison.Ordinal));
    }

    [Fact]
    public void DepositEmptiesTheVehiclesBeforeTheBagAndKeepsTheBagFood()
    {
        const int Fish = 1001, Log = 2002, Bark = 3003;
        var bag = new DepositSource(SourceKind.Sac, new InventoryInfo(1, 9, 9, 0, 0, [new(Fish, 30, false), new(Bark, 12, false)]));
        var cart = new DepositSource(SourceKind.Chariot, new InventoryInfo(2, 8, 9, 0, 0, [new(Log, 1, true), new(Fish, 2, false)]));
        var plan = new DepositPlanner(id => id == Fish, _ => false).Plan([bag, cart]);
        Assert.Equal([SourceKind.Chariot, SourceKind.Chariot, SourceKind.Sac], plan.Select(m => m.Source.Kind));
        // Nourriture du chariot rangée (Julien, 21/12) ; nourriture du sac gardée.
        Assert.Contains(plan, m => m.Source.Kind == SourceKind.Chariot && m.ItemId == Fish);
        Assert.DoesNotContain(plan, m => m.Source.Kind == SourceKind.Sac && m.ItemId == Fish);
    }

    private static OpenWindow Window(string title) => new(WindowKind.Fenetre, new ScreenRect(10, 100, 400, 300), title);

    [Theory]
    [InlineData("SETTLEMENT STASH", true, false, false)]
    [InlineData("SETTLEMENT  STASH", true, false, false)]
    [InlineData("CHATGPT CART (I)", false, true, false)]
    [InlineData("INVENTORY", false, false, false)]
    [InlineData("MY GOAT", false, false, true)]
    public void DepositWindowsAreRecognisedByTheirTitle(string title, bool stash, bool cart, bool goat)
    {
        Assert.Equal(stash, StashScreen.IsStash(title));
        Assert.Equal(cart, StashScreen.IsCart(title));
        Assert.Equal(goat, StashScreen.IsGoat(title));
        Assert.True(StashScreen.IsDepositWindow(Window(title)));
    }

    [Fact]
    public void UnreadOrOtherWindowsAreNeverDepositWindows()
    {
        Assert.False(StashScreen.IsDepositWindow(Window("")));
        Assert.False(StashScreen.IsDepositWindow(Window("CRAFTING STATION")));
        Assert.False(StashScreen.IsDepositWindow(new OpenWindow(WindowKind.Carte, new ScreenRect(0, 0, 1920, 1080), "STASH")));
        Assert.Null(StashScreen.Single([Window("CHATGPT CART (I)"), Window("OTHER CART")], StashScreen.IsCart));
    }

    [Fact]
    public void TransferButtonIsTheLowestTransferLineAndTheLabelIsRead()
    {
        var lines = new[] { ("TRANSFER", new ScreenRect(10, 500, 80, 20)), ("SORT", new ScreenRect(10, 600, 40, 20)), ("TRANS FER", new ScreenRect(100, 600, 80, 20)) };
        Assert.Equal(new ScreenRect(100, 600, 80, 20), StashScreen.Transfer(lines));
        Assert.Null(StashScreen.Transfer([("SORT", new ScreenRect(0, 0, 1, 1))]));
        Assert.True(StashScreen.IsBuildingLabel("Settlement Stash"));
        Assert.True(StashScreen.IsBuildingLabel("Settlement  stash."));
        Assert.False(StashScreen.IsBuildingLabel("Settlement Bank"));
    }

    private static GateInput Gate(params OpenWindow[] windows) => new()
    {
        Reading = new ScreenReading(GameScreen.EnJeu, "essai"),
        ReadingAge = TimeSpan.Zero,
        Windows = windows,
    };

    [Fact]
    public void ScreenGateLetsOnlyTheAllowedDepositWindowsThrough()
    {
        var stash = Window("SETTLEMENT STASH");
        var other = Window("CRAFTING STATION");
        Assert.NotNull(ScreenGate.WhyNot(Gate(stash)));
        Assert.Null(ScreenGate.WhyNot(Gate(stash) with { WindowAllowed = StashScreen.IsDepositWindow }));
        Assert.NotNull(ScreenGate.WhyNot(Gate(stash, other) with { WindowAllowed = StashScreen.IsDepositWindow }));
    }
}
