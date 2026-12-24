using System.Globalization;
using System.Text.Json;
using BitcraftBot.Server.Protocol;

namespace BitcraftBot.Server.World;

// 24/12 (Julien, carte de l'onglet Nuit) : la base autour du stash, pour l'affichage seulement (le moteur ne s'en sert pas).
// Tables publiques du serveur, lecture seule (code du jeu, messages/components.rs et static_data.rs) :
// - claim_tile_state (entity_id, claim_id) : une ligne par petite case de colonie, position dans location_state ;
// - paved_tile_state (entity_id, tile_type_id) : une ligne par petite case pavée (chemins) ;
// - building_state (entity_id, claim_entity_id, building_description_id) : bâtiments et stations d'artisanat ;
// - building_desc et paving_tile_desc (id, name) : noms, lus une fois puis plus redemandés.
// Requêtes par morceau de carte (chunk_index indexé, comme les ressources : un carré de coordonnées seul est refusé).
public sealed record BaseBuilding(ulong EntityId, int DescId, string Name, ServerPosition At, ulong Claim);

public sealed record BaseMapData(IReadOnlyList<(ServerPosition At, ulong Claim)> ClaimTiles, IReadOnlyList<(ServerPosition At, string Name)> Paved,
    IReadOnlyList<BaseBuilding> Buildings)
{
    public static readonly BaseMapData Empty = new([], [], []);
}

public static class BaseMap
{
    public const string ClaimTable = "claim_tile_state";
    public const string PavedTable = "paved_tile_state";
    public const string BuildingTable = "building_state";
    public const string BuildingDescTable = "building_desc";
    public const string PavingDescTable = "paving_tile_desc";

    // Rayon lu autour du stash, en petites cases (40 grandes cases) : la base et ses alentours, 9 à 16 morceaux.
    public const int RadiusSmallCells = 120;

    public static IReadOnlyList<string> Queries(ServerPosition center, bool withNames)
    {
        var list = new List<string>();
        foreach (var c in Area.Around(center.X, center.Z, RadiusSmallCells).ChunkIndexes())
        {
            var i = c.ToString(CultureInfo.InvariantCulture);
            foreach (var table in new[] { ClaimTable, PavedTable, BuildingTable })
            {
                list.Add($"SELECT location_state.* FROM location_state JOIN {table} ON location_state.entity_id = {table}.entity_id WHERE location_state.chunk_index = {i}");
                list.Add($"SELECT {table}.* FROM {table} JOIN location_state ON {table}.entity_id = location_state.entity_id WHERE location_state.chunk_index = {i}");
            }
        }
        if (withNames)
        {
            list.Add($"SELECT * FROM {BuildingDescTable}");
            list.Add($"SELECT * FROM {PavingDescTable}");
        }
        return list;
    }

    // Noms lus (id → nom) ; vide si les tables ne sont pas (encore) reçues.
    public static Dictionary<int, string> Names(IEnumerable<Row> rows)
    {
        var names = new Dictionary<int, string>();
        foreach (var r in rows)
        {
            if (r.I32("id") is { } id && r.Get("name") is { ValueKind: JsonValueKind.String } n && n.GetString() is { Length: > 0 } name)
            {
                names[id] = name;
            }
        }
        return names;
    }

    public static BaseMapData Of(TableCache cache, IReadOnlyDictionary<int, string> buildingNames, IReadOnlyDictionary<int, string> pavingNames)
    {
        var at = new Dictionary<ulong, ServerPosition>();
        foreach (var row in cache.Rows("location_state"))
        {
            if (row.U64("entity_id") is { } e && row.I32("x") is { } x && row.I32("z") is { } z)
            {
                at[e] = new ServerPosition(x, z);
            }
        }
        var claims = cache.Rows(ClaimTable)
            .Select(r => r.U64("entity_id") is { } e && at.TryGetValue(e, out var p) ? (p, r.U64("claim_id") ?? 0) : ((ServerPosition, ulong)?)null)
            .OfType<(ServerPosition, ulong)>().ToList();
        var paved = cache.Rows(PavedTable)
            .Select(r => r.U64("entity_id") is { } e && at.TryGetValue(e, out var p)
                ? (p, r.I32("tile_type_id") is { } t && pavingNames.TryGetValue(t, out var n) ? n : "chemin")
                : ((ServerPosition, string)?)null)
            .OfType<(ServerPosition, string)>().ToList();
        var buildings = cache.Rows(BuildingTable)
            .Select(r => r.U64("entity_id") is { } e && at.TryGetValue(e, out var p)
                ? new BaseBuilding(e, r.I32("building_description_id") ?? 0,
                    r.I32("building_description_id") is { } d && buildingNames.TryGetValue(d, out var n) ? n : "bâtiment", p, r.U64("claim_entity_id") ?? 0)
                : null)
            .OfType<BaseBuilding>().ToList();
        return new BaseMapData(claims, paved, buildings);
    }
}
