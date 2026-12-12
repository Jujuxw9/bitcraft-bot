using System.Text.Json;
using BitcraftBot.Server.Protocol;

namespace BitcraftBot.Server.World;

// v0.5.0 : heures écrites par le serveur dans les lignes du personnage (millisecondes Unix).
// Seulement des heures posées par le serveur lui-même, jamais celles estimées par le jeu (mobile_entity_state, début d'action).
public static class ServerStamps
{
    public static long? Of(TableChange change, ulong player)
    {
        switch (change.Table)
        {
            case "stamina_state":
                return change.Inserts.Where(r => r.U64("entity_id") == player)
                    .Select(r => Micros(r.Get("last_stamina_decrease_timestamp"))).Max();
            case "ability_state":
                return change.Inserts.Where(r => r.U64("owner_entity_id") == player)
                    .Select(ActionBars.Parse).Select(a => a is { CooldownStartMs: > 0 } ? a.CooldownStartMs : (long?)null).Max();
            default:
                return null;
        }
    }

    // Timestamp de SpacetimeDB : [microsecondes] ou {"__timestamp_micros_since_unix_epoch__": microsecondes} (vus tous les deux).
    public static long? Micros(JsonElement? e)
    {
        var inner = e switch
        {
            { ValueKind: JsonValueKind.Array } a when a.GetArrayLength() == 1 => a[0],
            { ValueKind: JsonValueKind.Object } o when o.TryGetProperty("__timestamp_micros_since_unix_epoch__", out var v) => v,
            { ValueKind: JsonValueKind.Number } n => n,
            _ => (JsonElement?)null,
        };
        return inner is { ValueKind: JsonValueKind.Number } m && m.TryGetInt64(out var micros) && micros > 0 ? micros / 1000 : null;
    }
}
