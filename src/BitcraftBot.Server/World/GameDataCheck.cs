using System.Globalization;
using System.Text.Json;
using BitcraftBot.Server.Protocol;

namespace BitcraftBot.Server.World;

// v0.4.58 (P8, D-114) : données du jeu lues sur le serveur (tables *_desc, même source que le jeu),
// comparées à la source communautaire BitCraft_GameData, qui reste en secours.
// Lecture des lignes, choix de la source et comparaison journalisée.
// Branché sur la connexion (ServerReader) : les deux requêtes partent avec le premier abonnement de suivi, sont lues
// une fois puis retirées ; si le serveur refuse l'abonnement, elles sont retirées en premier (données communautaires gardées).
public static class GameDataCheck
{
    public const string ResourceTable = "resource_desc";
    public const string ToolTable = "tool_desc";

    public static readonly IReadOnlyList<string> Tables = [ResourceTable, ToolTable];

    // Requêtes de lecture seule, une par table (pour pouvoir retirer une table refusée sans perdre l'autre).
    // Même texte que le jeu (SubscriptionQueries.StaticDataSubscriptions) : tables lisibles par un client, et requêtes partagées (P15).
    public static IReadOnlyList<string> Queries() => Tables.Select(t => $"SELECT * FROM {t}").ToList();

    // Ressource telle que décrite par resource_desc (champs utiles au bot).
    public sealed record DescResource(int Id, string Name, int Tier, int MaxHealth, double RespawnSeconds);

    // Outil tel que décrit par tool_desc : objet, type d'outil, niveau.
    public sealed record DescTool(int ItemId, int ToolType, int Level);

    public static IReadOnlyList<DescResource> ReadResources(IEnumerable<Row> rows) =>
        rows.Select(r => Int(r, "id") is { } id
                ? new DescResource(id, Str(r, "name"), Int(r, "tier") ?? 0, Int(r, "max_health") ?? 0, Dbl(r, "scheduled_respawn_time"))
                : null)
            .OfType<DescResource>()
            .GroupBy(r => r.Id)
            .Select(g => g.First())
            .ToList();

    public static IReadOnlyList<DescTool> ReadTools(IEnumerable<Row> rows) =>
        rows.Select(r => Int(r, "item_id") is { } id ? new DescTool(id, Int(r, "tool_type") ?? 0, Int(r, "level") ?? 0) : null)
            .OfType<DescTool>()
            .GroupBy(t => t.ItemId)
            .Select(g => g.First())
            .ToList();

    // Serveur d'abord ; source communautaire en secours si le serveur n'a rien donné (table refusée, vide, illisible).
    public static (IReadOnlyList<T> Rows, string Source) Choose<T>(IReadOnlyList<T>? server, IReadOnlyList<T> community) =>
        server is { Count: > 0 } ? (server, "serveur") : (community, "BitCraft_GameData (secours)");

    // Écarts entre le serveur et la source communautaire, en lignes de journal (au plus maxLines, puis un total).
    public static IReadOnlyList<string> CompareResources(IReadOnlyList<DescResource> server, IReadOnlyList<DescResource> community, int maxLines = 20)
    {
        var s = server.ToDictionary(r => r.Id);
        var c = community.ToDictionary(r => r.Id);
        var diffs = new List<string>();
        foreach (var r in server.Where(r => !c.ContainsKey(r.Id)).OrderBy(r => r.Id))
        {
            diffs.Add($"Ressource {r.Id} « {r.Name} » : sur le serveur, absente des données communautaires.");
        }
        foreach (var r in community.Where(r => !s.ContainsKey(r.Id)).OrderBy(r => r.Id))
        {
            diffs.Add($"Ressource {r.Id} « {r.Name} » : dans les données communautaires, absente du serveur.");
        }
        foreach (var r in server.Where(r => c.ContainsKey(r.Id)).OrderBy(r => r.Id))
        {
            var o = c[r.Id];
            var parts = new List<string>();
            if (!string.Equals(r.Name, o.Name, StringComparison.Ordinal)) parts.Add($"nom « {o.Name} » → « {r.Name} »");
            if (r.Tier != o.Tier) parts.Add($"palier {o.Tier} → {r.Tier}");
            if (r.MaxHealth != o.MaxHealth) parts.Add($"PV {o.MaxHealth} → {r.MaxHealth}");
            if (Math.Abs(r.RespawnSeconds - o.RespawnSeconds) > 0.001)
            {
                parts.Add(string.Create(CultureInfo.InvariantCulture, $"repousse {o.RespawnSeconds} s → {r.RespawnSeconds} s"));
            }
            if (parts.Count > 0)
            {
                diffs.Add($"Ressource {r.Id} « {r.Name} » : {string.Join(", ", parts)}.");
            }
        }
        return Summarize("ressources", server.Count, community.Count, diffs, maxLines);
    }

    public static IReadOnlyList<string> CompareTools(IReadOnlyList<DescTool> server, IReadOnlyList<DescTool> community, int maxLines = 20)
    {
        var c = community.ToDictionary(t => t.ItemId);
        var s = server.ToDictionary(t => t.ItemId);
        var diffs = new List<string>();
        foreach (var t in server.OrderBy(t => t.ItemId))
        {
            if (!c.TryGetValue(t.ItemId, out var o))
            {
                diffs.Add($"Outil {t.ItemId} : sur le serveur, absent des données communautaires.");
            }
            else if (o != t)
            {
                diffs.Add($"Outil {t.ItemId} : type {o.ToolType} → {t.ToolType}, niveau {o.Level} → {t.Level}.");
            }
        }
        foreach (var t in community.Where(t => !s.ContainsKey(t.ItemId)).OrderBy(t => t.ItemId))
        {
            diffs.Add($"Outil {t.ItemId} : dans les données communautaires, absent du serveur.");
        }
        return Summarize("outils", server.Count, community.Count, diffs, maxLines);
    }

    private static IReadOnlyList<string> Summarize(string what, int serverCount, int communityCount, List<string> diffs, int maxLines)
    {
        var lines = new List<string>
        {
            diffs.Count == 0
                ? $"Données du jeu ({what}) : serveur {serverCount}, communautaires {communityCount}, aucun écart."
                : $"Données du jeu ({what}) : serveur {serverCount}, communautaires {communityCount}, {diffs.Count} écart(s).",
        };
        lines.AddRange(diffs.Take(maxLines));
        if (diffs.Count > maxLines)
        {
            lines.Add($"… et {diffs.Count - maxLines} autre(s) écart(s).");
        }
        return lines;
    }

    private static int? Int(Row r, string column) =>
        r.Get(column) is { ValueKind: JsonValueKind.Number } v && v.TryGetInt64(out var n) && n is >= int.MinValue and <= int.MaxValue ? (int)n : null;

    private static double Dbl(Row r, string column) =>
        r.Get(column) is { ValueKind: JsonValueKind.Number } v && v.TryGetDouble(out var d) ? d : 0;

    private static string Str(Row r, string column) =>
        r.Get(column) is { ValueKind: JsonValueKind.String } v ? v.GetString() ?? "" : "";
}
