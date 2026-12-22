using System.Text.Json;
using BitcraftBot.Server.Protocol;

namespace BitcraftBot.Server.World;

// v0.5.7 (moteur, chantier 3) : le chariot du joueur lu sur le serveur (lecture seule).
// CargoUsed : cases de cargaison occupées ; CargoTotal : toutes les cases de cargaison ;
// CargoFree : cases qui peuvent encore prendre au moins une cargaison (vides, ou pile pas pleine).
// Held : le personnage tire le chariot (mounting_state pointe sur lui).
// Slots (v0.5.7, règle du chariot plein) : chaque case de cargaison, avec ce qu'elle contient et son maximum.
public sealed record CartInfo(ulong EntityId, ServerPosition Position, bool Held, int CargoUsed, int CargoTotal, int CargoFree)
{
    public string CargoText => $"{CargoUsed}/{CargoTotal}";

    public IReadOnlyList<CargoSlot> Slots { get; init; } = [];

    // Aucune pile, objets et cargaison, et toutes les cases lues : le seul cas où le véhicule est prouvé vide.
    public bool ProvenEmpty { get; init; }
}

// Une case de cargaison : objet contenu (null = vide), quantité, et maximum de la case (en cargaisons).
public sealed record CargoSlot(int? ItemId, int Quantity, int Capacity)
{
    public bool IsEmpty => ItemId is null || Quantity <= 0;
}

// Règles lues dans le code serveur officiel (references/BitCraftPublic/BitCraftServer/packages/game/src) :
// - reducer_helpers/deployable_helpers.rs : l'inventaire d'un déployable a storage + stockpile poches ;
//   les storage premières sont pour les objets, les suivantes (à partir de cargo_index = storage) pour la cargaison,
//   chacune de volume cargo_slot_size.
// - entities/inventory_state.rs (is_pocket_cargo, add_partial) : une poche de cargaison est une poche d'indice
//   ≥ cargo_index ; une pile de même cargaison est d'abord complétée, puis une poche vide est prise.
// - entities/pocket.rs (available_space, can_fit_quantity) : place libre = volume de la poche − quantité × volume
//   de la cargaison ; volume ≤ 0 = place illimitée.
// - Données du jeu (donnees-jeu/cargo_desc.json) : toutes les cargaisons, troncs compris, ont un volume de 6000.
//   L'interface du jeu (DeployableInfo.cs) affiche « Cargo Slot Depth » = cargo_slot_size / 6000.
public static class Carts
{
    // Volume d'une cargaison (toutes les lignes de cargo_desc.json). À vérifier si les données du jeu changent.
    public const int CargoVolume = 6000;

    // Maximum d'une case quand le serveur ne donne pas son volume : 250 troncs (dit par le propriétaire, joueur du jeu).
    public const int DefaultSlotCapacity = 250;

    // Maximum d'une case, en cargaisons : volume du serveur si connu, sinon 250.
    public static int SlotCapacity(PocketInfo pocket) =>
        pocket.Volume >= CargoVolume ? pocket.Volume / CargoVolume : DefaultSlotCapacity;

    // Peut-on encore mettre une cargaison (quelle qu'elle soit) dans cette poche ? Ne dit pas si un TRONC y va :
    // une case de pierres ne prend pas de tronc. La règle du chariot plein est dans BitcraftBot.Engine.CartRule.
    public static bool HasRoom(PocketInfo pocket) =>
        pocket.Volume <= 0 || pocket.Volume - (pocket.Contents?.Quantity ?? 0) * CargoVolume >= CargoVolume;

    // Résumé d'un inventaire de déployable : seules les poches d'indice ≥ cargoIndex sont des cases de cargaison.
    public static CartInfo Summarize(ulong entityId, ServerPosition position, bool held, IReadOnlyList<PocketInfo> pockets, int cargoIndex)
    {
        var cargo = pockets.Skip(Math.Max(0, cargoIndex)).ToList();
        return new CartInfo(entityId, position, held,
            cargo.Count(p => p.Contents is not null), cargo.Count, cargo.Count(HasRoom))
        {
            ProvenEmpty = pockets.Count > 0 && pockets.All(p => p.Contents is null && !p.Unreadable),
            Slots = cargo.Select(p => new CargoSlot(p.Contents?.ItemId, p.Contents?.Quantity ?? 0, SlotCapacity(p))).ToList(),
        };
    }

    // Chariot du joueur : déployable à lui, sorti (pas caché), avec une position et au moins une case de cargaison.
    // Plusieurs : le plus proche du personnage. Une chèvre de bât avec des cases de cargaison compterait aussi.
    // null : aucun chariot sorti, ou son inventaire n'est pas lu.
    public static CartInfo? Read(TableCache cache, ulong player, ulong? mountedOn)
    {
        var mine = cache.Rows("deployable_state_v2")
            .Where(r => r.U64("owner_id") == player && r.Bool("hidden") != true)
            .Select(r => r.U64("entity_id") ?? 0)
            .Where(id => id != 0)
            .ToHashSet();
        if (mine.Count == 0)
        {
            return null;
        }
        var positions = new Dictionary<ulong, ServerPosition>();
        ServerPosition? me = null;
        foreach (var row in cache.Rows("mobile_entity_state"))
        {
            if (row.U64("entity_id") is not { } id || row.I64("location_x") is not { } x || row.I64("location_z") is not { } z)
            {
                continue;
            }
            var at = new ServerPosition(x / 1000.0, z / 1000.0);
            if (id == player)
            {
                me = at;
            }
            else if (mine.Contains(id))
            {
                positions[id] = at;
            }
        }
        var carts = new List<CartInfo>();
        foreach (var row in cache.Rows("inventory_state"))
        {
            var owner = row.U64("owner_entity_id") ?? 0;
            if (!positions.TryGetValue(owner, out var at) || row.Get("pockets") is not { ValueKind: JsonValueKind.Array } pockets)
            {
                continue;
            }
            var cart = Summarize(owner, at, mountedOn == owner, Inventories.ParsePocketDetails(pockets), row.I32("cargo_index") ?? 0);
            if (cart.CargoTotal > 0)
            {
                carts.Add(cart);
            }
        }
        return me is { } p ? carts.MinBy(c => c.Position.DistanceTo(p)) : carts.FirstOrDefault();
    }
}
