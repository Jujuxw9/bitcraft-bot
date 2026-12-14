using System.Text.Json;
using BitcraftBot.Engine;
using BitcraftBot.Server.Protocol;
using BitcraftBot.Server.World;

namespace BitcraftBot.Tests.EngineTests;

// Moteur : choix de l'arbre, chariot plein, lecture du chariot sur le serveur.
public class EngineRulesTests
{
    private static ServerPosition At(double east, double north) => new(east * 3, north * 3);

    private static NearbyResource Tree(ulong id, string name, double east, double north, int tier = 2, int? health = 100) =>
        new(id, 1, name, tier, "Tree", At(east, north), 0) { Health = health, MaxHealth = 100 };

    private static readonly HashSet<ulong> None = [];

    [Fact]
    public void MatureBeforeYoungEvenIfFarther()
    {
        var young = Tree(1, "Young Spruce Tree", 101, 100);
        var mature = Tree(2, "Mature Spruce Tree", 104, 100);
        var chosen = TreeChooser.Choose([young, mature], 2, At(100, 100), At(102, 100), None);
        Assert.Equal(2UL, chosen!.EntityId);
        // Sans mûr, le jeune est pris.
        Assert.Equal(1UL, TreeChooser.Choose([young], 2, At(100, 100), At(102, 100), None)!.EntityId);
    }

    [Fact]
    public void SameAgeNearestToPlayer()
    {
        var a = Tree(1, "Mature Spruce Tree", 104, 100);
        var b = Tree(2, "Mature Spruce Tree", 99, 100);
        Assert.Equal(2UL, TreeChooser.Choose([a, b], 2, At(100, 100), At(101, 100), None)!.EntityId);
    }

    [Fact]
    public void OnlyTreesNearTheCart()
    {
        // Arbre tout près du personnage mais à 6 cases du chariot : refusé (le butin n'irait pas au chariot).
        var nearPlayer = Tree(1, "Mature Spruce Tree", 100, 100);
        var nearCart = Tree(2, "Mature Spruce Tree", 109, 102);
        var chosen = TreeChooser.Choose([nearPlayer, nearCart], 2, At(100, 100), At(106, 100), None);
        Assert.Equal(2UL, chosen!.EntityId);
        Assert.Null(TreeChooser.Choose([nearPlayer], 2, At(100, 100), At(106, 100), None));
    }

    [Fact]
    public void BlacklistTierDeadAndForbiddenAreSkipped()
    {
        var cart = At(100, 100);
        var listed = Tree(1, "Mature Spruce Tree", 101, 100);
        var otherTier = Tree(2, "Mature Oak Tree", 101, 101, tier: 3);
        var felled = Tree(3, "Mature Spruce Tree", 99, 100, health: 0);
        var maker = Tree(4, "Mature Maker's Tree", 100, 101);
        var ok = Tree(5, "Young Spruce Tree", 103, 100);
        Assert.Equal(5UL, TreeChooser.Choose([listed, otherTier, felled, maker, ok], 2, cart, cart, new HashSet<ulong> { 1 })!.EntityId);
        Assert.Equal(1UL, TreeChooser.Choose([listed, otherTier, felled, maker, ok], 2, cart, cart, None)!.EntityId);
    }

    [Fact]
    public void NoTreeGivesNull()
    {
        Assert.Null(TreeChooser.Choose([], 2, At(0, 0), At(0, 0), None));
        Assert.Null(TreeChooser.Choose([new NearbyResource(1, 1, "Rough Rock", 2, "Rock", At(0, 0), 0)], 2, At(0, 0), At(0, 0), None));
    }

    private static CartInfo Cart(int used, int total, int free) => new(1, At(0, 0), false, used, total, free);

    [Fact]
    public void CartFullByPockets()
    {
        Assert.True(CartRule.IsFull(Cart(4, 4, 0), false));
        Assert.Contains("4/4", CartRule.Reason(Cart(4, 4, 0), false));
    }

    [Fact]
    public void CartFullByMessage()
    {
        Assert.True(CartRule.IsFull(Cart(1, 4, 3), true));
        Assert.True(CartRule.IsFull(null, true));
        Assert.Contains("inventory is full", CartRule.Reason(Cart(1, 4, 3), true));
    }

    [Fact]
    public void CartNotFull()
    {
        // Toutes les cases occupées, mais une pile a encore de la place : pas plein.
        Assert.False(CartRule.IsFull(Cart(4, 4, 1), false));
        Assert.False(CartRule.IsFull(Cart(0, 4, 4), false));
        Assert.False(CartRule.IsFull(null, false));
        // Aucune case de cargaison lue : on ne conclut pas.
        Assert.False(CartRule.IsFull(Cart(0, 0, 0), false));
    }

    [Fact]
    public void PocketRoomFollowsServerRule()
    {
        var trunk = new ItemStackInfo(250000, 1, true);
        Assert.True(Carts.HasRoom(new PocketInfo(6000, null)));
        Assert.False(Carts.HasRoom(new PocketInfo(6000, trunk)));
        Assert.True(Carts.HasRoom(new PocketInfo(12000, trunk)));
        Assert.False(Carts.HasRoom(new PocketInfo(12000, trunk with { Quantity = 2 })));
        // Volume nul : place illimitée (pocket.rs, can_fit_quantity).
        Assert.True(Carts.HasRoom(new PocketInfo(0, trunk)));
        // Les poches avant cargo_index sont pour les objets : pas comptées.
        var cart = Carts.Summarize(1, At(0, 0), false,
            [new PocketInfo(6000, null), new PocketInfo(6000, trunk), new PocketInfo(6000, null)], cargoIndex: 1);
        Assert.Equal((1, 2, 1), (cart.CargoUsed, cart.CargoTotal, cart.CargoFree));
    }

    private static Row Json(object o) => Row.Parse(JsonSerializer.Serialize(o), null);

    private static object Pocket(int volume, int? cargoId) => new object[]
    {
        volume,
        cargoId is { } id ? new { some = new object[] { id, 1, new { Cargo = Array.Empty<int>() }, null! } } : new { none = Array.Empty<int>() },
        false,
    };

    private static TableCache CartCache(bool hidden = false, int cargoIndex = 1)
    {
        var cache = new TableCache();
        cache.Apply(new TableChange("deployable_state_v2",
        [
            Json(new { entity_id = 500, owner_id = 7, claim_entity_id = 0, direction = 0, deployable_description_id = 3, nickname = "", hidden, appearance_override_id = 0 }),
            Json(new { entity_id = 600, owner_id = 8, claim_entity_id = 0, direction = 0, deployable_description_id = 3, nickname = "", hidden = false, appearance_override_id = 0 }),
        ], []));
        cache.Apply(new TableChange("mobile_entity_state",
        [
            Json(new { entity_id = 7, location_x = 300000, location_z = 600000, destination_x = 300000, destination_z = 600000, dimension = 1 }),
            Json(new { entity_id = 500, location_x = 306000, location_z = 600000, destination_x = 306000, destination_z = 600000, dimension = 1 }),
            Json(new { entity_id = 600, location_x = 301000, location_z = 600000, destination_x = 301000, destination_z = 600000, dimension = 1 }),
        ], []));
        var pockets = new[] { Pocket(6000, null), Pocket(6000, 250000), Pocket(6000, null) };
        cache.Apply(new TableChange("inventory_state",
        [
            Json(new { entity_id = 1, pockets, inventory_index = 0, cargo_index = cargoIndex, owner_entity_id = 500, player_owner_entity_id = 0 }),
            Json(new { entity_id = 2, pockets, inventory_index = 0, cargo_index = cargoIndex, owner_entity_id = 600, player_owner_entity_id = 0 }),
        ], []));
        return cache;
    }

    [Fact]
    public void CartIsReadFromTheServer()
    {
        var cart = Carts.Read(CartCache(), 7, mountedOn: null);
        Assert.NotNull(cart);
        // Le chariot d'un autre joueur (600), pourtant plus près, n'est pas pris.
        Assert.Equal(500UL, cart.EntityId);
        Assert.Equal(new ServerPosition(306, 600), cart.Position);
        Assert.False(cart.Held);
        Assert.Equal("1/2", cart.CargoText);
        Assert.Equal(1, cart.CargoFree);
        Assert.True(Carts.Read(CartCache(), 7, mountedOn: 500)!.Held);
    }

    [Fact]
    public void HiddenOrCargoLessDeployableIsNoCart()
    {
        Assert.Null(Carts.Read(CartCache(hidden: true), 7, null));
        // Aucune case de cargaison (cargo_index au bout) : ce n'est pas un chariot.
        Assert.Null(Carts.Read(CartCache(cargoIndex: 3), 7, null));
        Assert.Null(Carts.Read(new TableCache(), 7, null));
    }
}
