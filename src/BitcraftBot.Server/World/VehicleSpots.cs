using BitcraftBot.Server.Protocol;

namespace BitcraftBot.Server.World;

// Chantier 6 (dépôt) : position de chaque véhicule sorti (non caché) du personnage, par identité du déployable.
// Même lecture que VehiclePositions (deployable_state_v2 + mobile_entity_state), mais avec l'identité, pour savoir si le
// chariot ou la chèvre est à portée (serveur : 10 cases pour déplacer des objets d'un véhicule à soi).
public static class VehicleSpots
{
    public static IReadOnlyDictionary<ulong, ServerPosition> Of(TableCache cache, ulong player)
    {
        var mine = cache.Rows("deployable_state_v2")
            .Where(r => r.U64("owner_id") == player && r.Bool("hidden") != true)
            .Select(r => r.U64("entity_id") ?? 0)
            .Where(id => id != 0)
            .ToHashSet();
        var result = new Dictionary<ulong, ServerPosition>();
        if (mine.Count == 0)
        {
            return result;
        }
        foreach (var row in cache.Rows("mobile_entity_state"))
        {
            if (row.U64("entity_id") is { } id && mine.Contains(id) && row.I64("location_x") is { } x && row.I64("location_z") is { } z)
            {
                result[id] = new ServerPosition(x / 1000.0, z / 1000.0);
            }
        }
        return result;
    }
}
