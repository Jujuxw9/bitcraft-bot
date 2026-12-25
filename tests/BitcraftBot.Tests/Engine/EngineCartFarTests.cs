using BitcraftBot.Engine;
using BitcraftBot.Server.World;

namespace BitcraftBot.Tests.EngineTests;

// 25/12 (tests corsés, toutes dur 74016) : troncs tombés au sol parce que le chariot, pas plein, n'atteint plus l'arbre : « trop loin »,
// pas « plein » (sinon le cycle part déposer un chariot à moitié vide).
public class EngineCartFarTests
{
    private const int Log = 7;
    private static readonly IReadOnlySet<int> Learned = new HashSet<int> { Log };
    private static readonly ServerPosition Tree = new(300, 300);

    private static CartInfo Cart(double x, double z, int logs, int capacity = 250) =>
        new(9, new ServerPosition(x, z), false, 1, 2, 1) { Slots = [new CargoSlot(Log, logs, capacity), new CargoSlot(null, 0, capacity)] };

    private static CartInfo FullCart(double x, double z) =>
        new(9, new ServerPosition(x, z), false, 2, 2, 0) { Slots = [new CargoSlot(Log, 250, 250), new CargoSlot(Log, 250, 250)] };

    [Fact]
    public void CartFarWithRoomIsTooFarNotFull()
    {
        var reason = HarvestWoodLoop.CartFarReason(Tree, Cart(360, 300, 176), null, Learned, inventoryFullSeen: false, "troncs");
        Assert.NotNull(reason);
        Assert.Contains("trop loin", reason);
        Assert.Contains("pas plein", reason);
    }

    [Fact]
    public void CartInReachIsNotTooFar()
    {
        Assert.Null(HarvestWoodLoop.CartFarReason(Tree, Cart(302, 301, 176), null, Learned, false, "troncs"));
    }

    [Fact]
    public void FullCartFarAwayStaysFull()
    {
        Assert.Null(HarvestWoodLoop.CartFarReason(Tree, FullCart(360, 300), null, Learned, false, "troncs"));
    }

    [Fact]
    public void GameSaidInventoryFullStaysFull()
    {
        Assert.Null(HarvestWoodLoop.CartFarReason(Tree, Cart(360, 300, 176), null, Learned, inventoryFullSeen: true, "troncs"));
    }

    [Fact]
    public void GoatInReachWithRoomMeansTheDropIsNotTheCartsFault()
    {
        var goat = new CartInfo(10, new ServerPosition(301, 300), false, 0, 2, 2) { Slots = [new CargoSlot(null, 0, 250), new CargoSlot(null, 0, 250)] };
        Assert.Null(HarvestWoodLoop.CartFarReason(Tree, Cart(360, 300, 176), goat, Learned, false, "troncs"));
    }

    [Fact]
    public void FullGoatInReachStillMeansCartTooFar()
    {
        var goat = new CartInfo(10, new ServerPosition(301, 300), false, 2, 2, 0) { Slots = [new CargoSlot(Log, 250, 250), new CargoSlot(Log, 250, 250)] };
        Assert.NotNull(HarvestWoodLoop.CartFarReason(Tree, Cart(360, 300, 176), goat, Learned, false, "troncs"));
    }
}
