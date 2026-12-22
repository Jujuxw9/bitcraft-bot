using BitcraftBot.Engine;
using BitcraftBot.Engine.Deposit;
using BitcraftBot.GameData;
using BitcraftBot.Perception.Capture;
using BitcraftBot.Perception.Screen;
using BitcraftBot.Server.World;

namespace BitcraftBot.Tests.EngineTests;

// Repas au stash : reprendre des plats cuisinés pendant un dépôt, sans jamais l'arrêter ni vider le sac de sa nourriture.
public class EngineMealRestockTests
{
    private const ulong Me = 7;
    private const int Bark = 50, Fish = 60, Stew = 61, Potion = 62, Berry = 2130002, Gold = 63;

    private static readonly Dictionary<int, FoodInfo> Foods = new()
    {
        [Fish] = new(Fish, "Poisson", 30, 0, 0, [1], true),
        [Stew] = new(Stew, "Ragoût", 50, 0, 0, [1], true),
        [Potion] = new(Potion, "Potion", 0, 50, 0, [9], false),
        [Berry] = new(Berry, "Baie", 10, 0, 0, [], false),
    };

    // Sac de 25 cases et stash de 64 cases ; un clic met au plus 10 plats (une case) dans le sac, comme le jeu.
    private sealed class World : IDepositWorld, IDepositSkills
    {
        public ItemStackInfo?[] Bag { get; } = new ItemStackInfo?[25];
        public ItemStackInfo?[] Stash { get; } = new ItemStackInfo?[64];
        public double? Satiation { get; set; } = 60;
        public Func<MealTake, SkillResult?>? OnTake { get; set; }
        public int Takes, Closes;
        // Pile partie du sac dont l'arrivée au stash n'est lue qu'à la fermeture.
        public bool StashLate { get; set; }
        public bool BagFallsAtClose { get; set; }
        private ItemStackInfo? _late;

        public PlayerSnapshot? Snapshot => new()
        {
            EntityId = Me, Position = new(0, 0), Satiation = Satiation,
            GroundBags = BagFallsAtClose && Closes > 0 ? [new(77, new(0, 0), 1, "N", Me, BagOwner.AMoi, null, null, [])] : [],
        };
        StashSite? IDepositWorld.Stash => new(900, new ServerPosition(1, 0));
        public InventoryInfo? StashInventory => Info(4, Stash);
        public IReadOnlyList<DepositSource> Sources => [new(SourceKind.Sac, Info(1, Bag))];
        public BagLayout? BagPockets => Layout(Bag);
        public BagLayout? StashPockets => Layout(Stash);

        private static InventoryInfo Info(ulong id, ItemStackInfo?[] p) => new(id, Me, 0, 0, p.Length, p.OfType<ItemStackInfo>().ToList());
        private static BagLayout Layout(ItemStackInfo?[] p) => new(p.Select(s => new PocketInfo(6000, s)).ToList(), p.Length);

        public Task<SkillResult> GoToAsync(ServerPosition target, double within, CancellationToken token) => Task.FromResult(SkillResult.Ok());
        public Task<SkillResult> OpenStashAsync(StashSite site, CancellationToken token) => Task.FromResult(SkillResult.Ok());

        public Task<SkillResult> StoreAsync(DepositMove move, CancellationToken token)
        {
            var from = Array.FindIndex(Bag, s => s?.ItemId == move.ItemId);
            if (StashLate)
            {
                _late = Bag[from];
            }
            else
            {
                Stash[Array.FindIndex(Stash, s => s is null)] = Bag[from];
            }
            Bag[from] = null;
            return Task.FromResult(SkillResult.Ok());
        }

        public void Take(int pocket)
        {
            var s = Stash[pocket]!;
            var n = Math.Min(10, s.Quantity);
            Stash[pocket] = s.Quantity > n ? s with { Quantity = s.Quantity - n } : null;
            Bag[Array.FindIndex(Bag, x => x is null)] = s with { Quantity = n };
        }

        public Task<SkillResult> TakeMealAsync(MealTake take, CancellationToken token)
        {
            Takes++;
            if (OnTake?.Invoke(take) is { } forced)
            {
                return Task.FromResult(forced);
            }
            Take(take.StashPocket);
            return Task.FromResult(SkillResult.Ok());
        }

        public Task<SkillResult> CloseAsync(CancellationToken token)
        {
            Closes++;
            if (_late is { } late)
            {
                (_late, Stash[Array.FindIndex(Stash, s => s is null)]) = (null, late);
            }
            return Task.FromResult(SkillResult.Ok());
        }

        public int InBag(int id) => Bag.Where(s => s?.ItemId == id).Sum(s => s!.Quantity);
    }

    private readonly MealRestockState _state = new();

    private Task<SkillResult> Deposit(World w, bool on = true)
    {
        w.Bag[20] = new(Bark, 40, false);
        var clock = DateTimeOffset.UnixEpoch;
        return new DepositProcedure(w, w, new DepositPlanner(Foods.ContainsKey, _ => false), (d, _) => { clock += d; return Task.CompletedTask; },
            () => clock, foods: on ? Foods : null, meals: _state).RunAsync(default);
    }

    [Fact]
    public async Task TakesDishesUntilTheBagHoldsLongEnough()
    {
        var w = new World();
        w.Stash[3] = new(Fish, 200, false);
        Assert.True((await Deposit(w)).IsOk);
        // 60 de faim = 1 h ; un clic = 10 plats = 5 h de plus : 6 h, assez.
        Assert.Equal((1, 10, 1), (w.Takes, w.InBag(Fish), w.Closes));
        Assert.Equal(0, w.InBag(Bark));
    }

    [Fact]
    public async Task OffOrEnoughFoodChangesNothing()
    {
        var w = new World();
        w.Stash[3] = new(Fish, 200, false);
        Assert.True((await Deposit(w, on: false)).IsOk);
        w.Bag[0] = new(Fish, 10, false);
        Assert.True((await Deposit(w)).IsOk);
        Assert.Equal((0, 10), (w.Takes, w.InBag(Fish)));
    }

    // Un raté, une erreur, un clic sans effet : le dépôt réussit, rien ne sort du sac ; au deuxième raté, plus d'essai.
    [Theory]
    [InlineData("raté")]
    [InlineData("définitif")]
    [InlineData("erreur")]
    [InlineData("sans effet")]
    [InlineData("trop long")]
    public async Task AFailureNeverFailsTheDeposit(string how)
    {
        var w = new World();
        w.Bag[0] = new(Fish, 2, false);
        w.Stash[3] = new(Fish, 200, false);
        w.OnTake = _ => how switch
        {
            "raté" => SkillResult.Failed("x", canRetry: true),
            "définitif" => SkillResult.Failed("x", canRetry: false),
            "erreur" => throw new InvalidOperationException("x"),
            "trop long" => throw new OperationCanceledException(),
            _ => SkillResult.Ok(),
        };
        for (var i = 0; i < 4; i++)
        {
            Assert.True((await Deposit(w)).IsOk);
        }
        Assert.Equal((2, 2, 4), (w.Takes, w.InBag(Fish), w.Closes));
        Assert.NotNull(_state.Off);
    }

    [Fact]
    public async Task HaltDuringTheGestureIsNotCountedAsItsFault()
    {
        var w = new World { OnTake = _ => SkillResult.Halted("F8") };
        w.Stash[3] = new(Fish, 200, false);
        await Deposit(w);
        Assert.Equal((0, null), (_state.Failures, _state.Off));
    }

    [Fact]
    public async Task WrongItemStopsTheRestockAtOnce()
    {
        var w = new World();
        w.Stash[2] = new(Gold, 5, false);
        w.Stash[3] = new(Fish, 200, false);
        w.OnTake = t => { w.Take(2); return SkillResult.Ok(); };
        Assert.True((await Deposit(w)).IsOk);
        Assert.True((await Deposit(w)).IsOk);
        Assert.Equal(1, w.Takes);
        Assert.Contains("autre objet", _state.Off);
    }

    // Serveur en retard ou sac tombé : même verdict, repas au stash allumé ou éteint.
    [Theory]
    [InlineData(true, false)]
    [InlineData(false, false)]
    [InlineData(true, true)]
    [InlineData(false, true)]
    public async Task SameVerdictOnOrOff(bool on, bool bagFalls)
    {
        var w = new World { StashLate = !bagFalls, BagFallsAtClose = bagFalls };
        w.Stash[3] = new(Fish, 200, false);
        var r = await Deposit(w, on);
        Assert.False(r.IsOk);
        Assert.Contains(bagFalls ? "sac(s) au sol" : "dépôt partiel", r.Reason);
        Assert.Equal(!bagFalls, r.CanRetry);
    }

    // Un plat mangé pendant la reprise n'est pas une perte du dépôt, même si ce plat venait d'être rangé.
    [Fact]
    public async Task AMealEatenMeanwhileIsNotALoss()
    {
        var w = new World();
        w.Stash[3] = new(Fish, 200, false);
        w.OnTake = t =>
        {
            w.Take(t.StashPocket);
            var i = Array.FindIndex(w.Bag, s => s?.ItemId == Fish);
            w.Bag[i] = w.Bag[i]! with { Quantity = 9 };
            return SkillResult.Ok();
        };
        Assert.True((await Deposit(w)).IsOk);
    }

    private static BagLayout Layout(int size, params (int At, int Item, int Quantity)[] items)
    {
        var p = Enumerable.Range(0, size).Select(_ => new PocketInfo(6000, null)).ToArray();
        foreach (var (at, item, quantity) in items)
        {
            p[at] = new(6000, new(item, quantity, false));
        }
        return new(p, size);
    }

    [Fact]
    public void OnlyCookedDishesAndTheOneAlreadyInTheBagFirst()
    {
        var stash = Layout(64, (0, Potion, 50), (1, Berry, 500), (2, Stew, 5), (3, Fish, 200));
        Assert.Equal(2, MealRestock.Next(60, Layout(25), stash, Foods, true).Take!.StashPocket);
        Assert.Equal(3, MealRestock.Next(60, Layout(25, (0, Fish, 1)), stash, Foods, true).Take!.StashPocket);
        Assert.Null(MealRestock.Next(60, Layout(25), Layout(64, (0, Potion, 50), (1, Berry, 500)), Foods, true).Take);
    }

    [Fact]
    public void NothingWithoutRoomOrWithoutReading()
    {
        var stash = Layout(64, (3, Fish, 200));
        var almostFull = Layout(25, Enumerable.Range(0, 20).Select(i => (i, Bark, 50)).ToArray());
        Assert.Null(MealRestock.Next(60, almostFull, stash, Foods, true).Take);
        Assert.Null(MealRestock.Next(null, Layout(25), stash, Foods, true).Take);
        Assert.Null(MealRestock.Next(60, null, stash, Foods, true).Take);
        Assert.Null(MealRestock.Next(60, Layout(25), null, Foods, true).Take);
    }

    [Fact]
    public void StashCellsAndTargetWindows()
    {
        // Cadre du stash relevé sur la capture de Julien du 21/12.
        var stash = new OpenWindow(WindowKind.Fenetre, new ScreenRect(458, 293, 908, 478), "SETTLEMENT STASH", Dark: true, Active: true);
        var bag = new OpenWindow(WindowKind.Fenetre, new ScreenRect(14, 121, 314, 642), "INVENTORY", Dark: true, Active: true);
        var cart = new OpenWindow(WindowKind.Fenetre, new ScreenRect(1517, 488, 368, 206), "CART (I)", Dark: true, Active: false);
        Assert.Null(StashGrid.CheckLayout(stash, 64));
        Assert.NotNull(StashGrid.CheckLayout(stash, 32));
        Assert.Equal(new ScreenRect(482, 317, 50, 58), StashGrid.Cell(stash, 0));
        Assert.Equal(new ScreenRect(482 + 2 * 54, 317 + 2 * 68, 50, 58), StashGrid.Cell(stash, 34));
        Assert.True(StashScreen.StashTargetIsBag([bag, stash, cart]));
        Assert.False(StashScreen.StashTargetIsBag([bag with { Active = false }, stash, cart with { Active = true }]));
        Assert.False(StashScreen.StashTargetIsBag([bag with { Active = false }, stash, cart]));
        Assert.False(StashScreen.StashTargetIsBag([bag, stash, cart with { Active = true }]));
    }
}
