using BitcraftBot.Server;
using BitcraftBot.Server.World;

namespace BitcraftBot.Engine.Deposit;

// Adaptateur prêt à brancher : ce que le dépôt lit, pris dans le lecteur du serveur (lecture seule, déjà abonné :
// inventory_state du joueur et de ses véhicules, bank_state). Le Settlement Stash est un bâtiment de catégorie Bank :
// il est dans bank_state, et l'inventaire personnel de Julien dedans a player_owner = Julien (déjà lu).
public sealed class ServerDepositWorld(ServerReader reader, Func<PlayerSnapshot?> snapshot) : IDepositWorld
{
    public PlayerSnapshot? Snapshot => snapshot();

    public StashSite? Stash =>
        Snapshot is { EntityId: { } me } s ? SettlementStash.Pick(reader.Inventories(), reader.BankPositions(), me, s.Position) : null;

    public InventoryInfo? StashInventory =>
        Snapshot is { EntityId: { } me } ? SettlementStash.InventoryOf(reader.Inventories(), Stash, me) : null;

    public BagLayout? BagPockets => reader.BagPockets();

    public BagLayout? StashPockets => StashInventory is { } i ? reader.PocketsOf(i.EntityId) : null;

    public IReadOnlyList<DepositSource> Sources =>
        Snapshot is { EntityId: { } me } s
            ? SettlementStash.Sources(reader.Inventories(), reader.VehicleInventories(), me, reader.Cart(s.MountedOn)?.EntityId,
                reader.VehicleSpots(), s.Position)
            : [];

    public bool LoadedCartOutOfReach =>
        Snapshot is { } s && SettlementStash.LoadedCartOutOfReach(reader.VehicleInventories(), reader.Cart(s.MountedOn)?.EntityId,
            reader.VehicleSpots(), s.Position);

    public ServerPosition? LoadedCart =>
        Snapshot is { } s && reader.Cart(s.MountedOn)?.EntityId is { } id && reader.VehicleSpots().TryGetValue(id, out var at)
        && reader.VehicleInventories().Any(v => v.Owner == id && v.Stacks.Any(x => x.Quantity > 0)) ? at : null;

    public bool LoadedGoatOutOfReach =>
        Snapshot is { } s && SettlementStash.LoadedCartOutOfReach(reader.VehicleInventories(), VehicleRule.Goat(reader.Deployables(s.MountedOn))?.EntityId,
            reader.VehicleSpots(), s.Position);
}
