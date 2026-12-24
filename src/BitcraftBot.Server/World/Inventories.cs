using System.Text.Json;
using BitcraftBot.Server.Protocol;

namespace BitcraftBot.Server.World;

// Une pile d'objets dans une poche d'inventaire. IsCargo : cargaison (cargo_desc) au lieu d'objet (item_desc).
// 24/12 (hache avant la nuit) : Durability = usure restante de la pile (code serveur : ItemStack.durability, Option<i32>, 4e champ).
// null = l'objet n'a pas d'usure : le serveur ne l'use jamais (reduce_tool_durability ne touche qu'une usure présente).
public sealed record ItemStackInfo(int ItemId, int Quantity, bool IsCargo, int? Durability = null);

// v0.5.7 : une poche avec son volume (code serveur : Pocket.volume) ; Contents null = poche vide.
// Cycle (21/12, dépôt du sac) : Locked = poche verrouillée (code serveur : Pocket.locked).
public sealed record PocketInfo(int Volume, ItemStackInfo? Contents, bool Locked = false)
{
    // Une pile est là, mais n'a pas pu être lue : la case n'est pas vide.
    public bool Unreadable { get; init; }
}

// Cycle (21/12, dépôt du sac) : toutes les poches du sac (inventaire 0 du personnage), vides comprises, dans l'ordre du serveur.
// Code serveur (inventory_state.rs) : poches 0 à CargoIndex - 1 = objets, poches CargoIndex et suivantes = cargo.
public sealed record BagLayout(IReadOnlyList<PocketInfo> Pockets, int CargoIndex)
{
    public int ItemPockets => Math.Clamp(CargoIndex, 0, Pockets.Count);

    public int CargoPockets => Pockets.Count - ItemPockets;
}

// Un inventaire lu sur le serveur (table inventory_state, publique, lecture seule).
// Owner : propriétaire (le personnage pour son sac, le bâtiment pour une banque, 0 pour une banque régionale).
// PlayerOwner : le joueur à qui l'inventaire appartient (banques : un inventaire par joueur).
// PocketCount : nombre de cases (pleines ou vides) ; Stacks ne garde que les cases pleines.
public sealed record InventoryInfo(ulong EntityId, ulong Owner, ulong PlayerOwner, int Index, int CargoIndex, IReadOnlyList<ItemStackInfo> Stacks, int PocketCount = 0)
{
    // Banque régionale : pas de bâtiment propriétaire (code serveur, InventoryState::is_regional_bank).
    public bool IsRegionalBank => Owner == 0 && PlayerOwner != 0;
}

public static class Inventories
{
    // Inventaires du personnage : son sac et sa ceinture (owner = lui), ses coffres de banque (player_owner = lui).
    public static IReadOnlyList<InventoryInfo> Of(TableCache cache, ulong player)
    {
        var result = new List<InventoryInfo>();
        foreach (var row in cache.Rows("inventory_state"))
        {
            var owner = row.U64("owner_entity_id") ?? 0;
            var playerOwner = row.U64("player_owner_entity_id") ?? 0;
            if (owner != player && playerOwner != player)
            {
                continue;
            }
            result.Add(new InventoryInfo(row.U64("entity_id") ?? 0, owner, playerOwner,
                row.I32("inventory_index") ?? 0, row.I32("cargo_index") ?? 0,
                row.Get("pockets") is { } pockets ? ParsePockets(pockets) : [],
                row.Get("pockets") is { ValueKind: JsonValueKind.Array } all ? all.GetArrayLength() : 0));
        }
        return result.OrderBy(i => i.Owner == player ? 0 : 1).ThenBy(i => i.Owner).ThenBy(i => i.Index).ToList();
    }

    // v0.4.41 : stockages des déployables du personnage (chariot, chèvre…) : owner_entity_id = le déployable.
    public static IReadOnlyList<InventoryInfo> OfVehicles(TableCache cache, ulong player)
    {
        var mine = cache.Rows("deployable_state_v2")
            .Where(r => r.U64("owner_id") == player)
            .Select(r => r.U64("entity_id") ?? 0)
            .Where(id => id != 0)
            .ToHashSet();
        if (mine.Count == 0)
        {
            return [];
        }
        var result = new List<InventoryInfo>();
        foreach (var row in cache.Rows("inventory_state"))
        {
            var owner = row.U64("owner_entity_id") ?? 0;
            if (!mine.Contains(owner))
            {
                continue;
            }
            result.Add(new InventoryInfo(row.U64("entity_id") ?? 0, owner, row.U64("player_owner_entity_id") ?? 0,
                row.I32("inventory_index") ?? 0, row.I32("cargo_index") ?? 0,
                row.Get("pockets") is { } pockets ? ParsePockets(pockets) : [],
                row.Get("pockets") is { ValueKind: JsonValueKind.Array } all ? all.GetArrayLength() : 0));
        }
        return result.OrderBy(i => i.Owner).ThenBy(i => i.Index).ToList();
    }

    // Cycle (21/12) : cases d'OBJETS libres du sac (inventaire 0 du personnage) : poches d'indice < cargo_index, vides et pas
    // verrouillées (poche = [volume, contenu, verrou]). null : sac pas lu. Sert à partir au dépôt AVANT que des objets tombent.
    public static (int Free, int Total)? BagRoom(TableCache cache, ulong player)
    {
        var row = cache.Rows("inventory_state").FirstOrDefault(r => r.U64("owner_entity_id") == player && (r.I32("inventory_index") ?? 0) == 0);
        if (row?.Get("pockets") is not { ValueKind: JsonValueKind.Array } pockets)
        {
            return null;
        }
        return BagRoom(pockets, row.I32("cargo_index") ?? pockets.GetArrayLength());
    }

    // Cycle (21/12, dépôt du sac) : poches du sac avec leur rang. null : sac pas lu.
    public static BagLayout? Bag(TableCache cache, ulong player)
    {
        return Layout(cache.Rows("inventory_state").FirstOrDefault(r => r.U64("owner_entity_id") == player && (r.I32("inventory_index") ?? 0) == 0));
    }

    // Poches d'un inventaire (stash…), avec leur rang. null : pas lu.
    public static BagLayout? Layout(TableCache cache, ulong inventory) =>
        Layout(cache.Rows("inventory_state").FirstOrDefault(r => r.U64("entity_id") == inventory));

    private static BagLayout? Layout(Row? row)
    {
        if (row?.Get("pockets") is not { ValueKind: JsonValueKind.Array } pockets)
        {
            return null;
        }
        var details = ParsePocketDetails(pockets);
        return new BagLayout(details, row.I32("cargo_index") ?? details.Count);
    }

    public static (int Free, int Total) BagRoom(JsonElement pockets, int cargoIndex)
    {
        var free = 0;
        var total = 0;
        var i = 0;
        foreach (var pocket in pockets.EnumerateArray())
        {
            if (i++ >= cargoIndex)
            {
                break;
            }
            if (Field(pocket, 2, "locked") is { ValueKind: JsonValueKind.True })
            {
                continue;
            }
            total++;
            var contents = Field(pocket, 1, "contents");
            if (!(contents is { } c && Unwrap(c) is { } st && ParseStack(st) is { Quantity: > 0 }))
            {
                free++;
            }
        }
        return (free, total);
    }

    // Les poches arrivent en JSON, sous forme de tableaux ([volume, contenu, verrou]) ou d'objets ({"volume":…}).
    // Contenu : option SpacetimeDB ({"some": pile} / {"none": []}) ou null. Pile : [item_id, quantité, type, durabilité].
    public static IReadOnlyList<ItemStackInfo> ParsePockets(JsonElement pockets)
    {
        var stacks = new List<ItemStackInfo>();
        if (pockets.ValueKind != JsonValueKind.Array)
        {
            return stacks;
        }
        foreach (var pocket in pockets.EnumerateArray())
        {
            var contents = Field(pocket, 1, "contents");
            if (contents is { } c && Unwrap(c) is { } stack && ParseStack(stack) is { } s && s.Quantity > 0)
            {
                stacks.Add(s);
            }
        }
        return stacks;
    }

    // v0.5.7 (moteur) : toutes les poches, vides comprises, avec leur volume (pour savoir s'il reste de la place).
    public static IReadOnlyList<PocketInfo> ParsePocketDetails(JsonElement pockets)
    {
        var result = new List<PocketInfo>();
        if (pockets.ValueKind != JsonValueKind.Array)
        {
            return result;
        }
        foreach (var pocket in pockets.EnumerateArray())
        {
            var volume = Number(Field(pocket, 0, "volume")) ?? 0;
            var contents = Field(pocket, 1, "contents");
            var raw = contents is { } c ? Unwrap(c) : null;
            var read = raw is { } s ? ParseStack(s) : null;
            result.Add(new PocketInfo(volume, read is { Quantity: > 0 } ? read : null, Field(pocket, 2, "locked") is { ValueKind: JsonValueKind.True })
            {
                Unreadable = contents is null || (raw is not null && read is null),
            });
        }
        return result;
    }

    private static ItemStackInfo? ParseStack(JsonElement stack)
    {
        var id = Number(Field(stack, 0, "item_id"));
        var quantity = Number(Field(stack, 1, "quantity"));
        if (id is null || quantity is null)
        {
            return null;
        }
        var durability = OptionalNumber(Field(stack, 3, "durability"));
        return new ItemStackInfo(id.Value, quantity.Value, IsCargo(Field(stack, 2, "item_type")), durability);
    }

    // Type d'objet : {"Cargo": []}, "Cargo", 1, ou {"1": []} selon le format.
    private static bool IsCargo(JsonElement? type) => type switch
    {
        { ValueKind: JsonValueKind.Object } o => o.EnumerateObject().Any(p => p.Name is "Cargo" or "1"),
        { ValueKind: JsonValueKind.String } s => s.GetString() == "Cargo",
        { ValueKind: JsonValueKind.Number } n => n.TryGetInt32(out var v) && v == 1,
        { ValueKind: JsonValueKind.Array } a => a.GetArrayLength() > 0 && (a[0].ValueKind == JsonValueKind.Number ? a[0].GetInt32() == 1 : a[0].GetString() == "Cargo"),
        _ => false,
    };

    // Option SpacetimeDB : {"some": x} → x ; {"none": …} ou null → rien ; [0, x] (somme en tableau) → x.
    private static JsonElement? Unwrap(JsonElement option)
    {
        switch (option.ValueKind)
        {
            case JsonValueKind.Null or JsonValueKind.Undefined:
                return null;
            case JsonValueKind.Object:
                foreach (var p in option.EnumerateObject())
                {
                    if (p.Name is "some" or "0") return p.Value;
                    if (p.Name is "none" or "1") return null;
                }
                // Pas une option : c'est déjà la pile (forme objet).
                return option.TryGetProperty("item_id", out _) ? option : null;
            case JsonValueKind.Array when option.GetArrayLength() == 2 && option[0].ValueKind == JsonValueKind.Number && option[1].ValueKind != JsonValueKind.Number:
                return option[0].GetInt32() == 0 ? option[1] : null;
            case JsonValueKind.Array:
                return option; // la pile elle-même, en tableau
            default:
                return null;
        }
    }

    // Option<i32> SpacetimeDB : {"some": 500}, {"none": []}, [0, 500] (somme en tableau : 0 = some), [1, []], 500, null.
    public static int? OptionalNumber(JsonElement? option) => option switch
    {
        { ValueKind: JsonValueKind.Number } n => Number(n),
        { ValueKind: JsonValueKind.Object } o when o.TryGetProperty("some", out var v) || o.TryGetProperty("0", out v) => Number(v),
        { ValueKind: JsonValueKind.Array } a when a.GetArrayLength() == 2 && a[0].ValueKind == JsonValueKind.Number =>
            a[0].GetInt32() == 0 ? Number(a[1]) : null,
        _ => null,
    };

    private static JsonElement? Field(JsonElement e, int index, string name) => e.ValueKind switch
    {
        JsonValueKind.Array when e.GetArrayLength() > index => e[index],
        JsonValueKind.Object when e.TryGetProperty(name, out var v) => v,
        _ => null,
    };

    private static int? Number(JsonElement? e) =>
        e is { ValueKind: JsonValueKind.Number } n && n.TryGetInt64(out var v) ? (int)Math.Clamp(v, int.MinValue, int.MaxValue) : null;
}

public static class Banks
{
    // Position des banques de la région (bank_state.coordinates : case hexagonale « axiale » x, z).
    // Conversion en position du serveur (petites cases « décalées ») : x + z / 2 (code serveur, OffsetCoordinates).
    public static IReadOnlyDictionary<ulong, ServerPosition> Positions(TableCache cache)
    {
        var result = new Dictionary<ulong, ServerPosition>();
        foreach (var row in cache.Rows("bank_state"))
        {
            if (row.U64("building_entity_id") is not { } id || row.Get("coordinates") is not { } c)
            {
                continue;
            }
            var x = Coordinate(c, 0, "x");
            var z = Coordinate(c, 1, "z");
            if (x is not null && z is not null)
            {
                result[id] = new ServerPosition(x.Value + z.Value / 2, z.Value);
            }
        }
        return result;
    }

    private static int? Coordinate(JsonElement e, int index, string name)
    {
        var v = e.ValueKind switch
        {
            JsonValueKind.Array when e.GetArrayLength() > index => e[index],
            JsonValueKind.Object when e.TryGetProperty(name, out var p) => p,
            _ => default,
        };
        return v.ValueKind == JsonValueKind.Number && v.TryGetInt32(out var n) ? n : null;
    }
}
