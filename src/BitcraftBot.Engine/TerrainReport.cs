using BitcraftBot.Server.World;

namespace BitcraftBot.Engine;

// Pente mesurée autour d'un arbre : écart de hauteur (null : aucune case lue) et eau profonde vue dans le carré regardé.
public readonly record struct GroundMeasure(int? Rise, bool DeepWater)
{
    public bool Read => Rise is not null || DeepWater;
}

// 22/12 : règle « terrain plutôt plat » de Julien, jamais vue en jeu : le journal dit ce qu'elle écarte et les valeurs mesurées,
// pour régler la limite (ZoneSettings.FlatMaxRise) sur de vrais chiffres.
// Total : arbres permis par ailleurs et à portée. Zones : une ligne par carré qui a des arbres écartés, le plus proche d'abord.
public sealed record TerrainReport(int Total, int Flat, int TooSteep, int NearDeepWater, int Unread, int? SmallestRefusedRise, string Summary,
    IReadOnlyList<(ZoneKey Zone, string Text)> Zones)
{
    public const int MaxZoneLines = 12;

    // Des arbres sont connus et le terrain les écarte tous.
    public bool AllRefused => Total > 0 && Flat == 0;

    public static TerrainReport Of(ZoneCircuit zones, IEnumerable<NearbyResource> trees, ServerPosition from)
    {
        var limit = zones.Settings.FlatMaxRise;
        var noun = zones.Kind == HarvestKind.Bois ? "arbre" : HarvestTargets.Noun(zones.Kind);
        var all = trees.DistinctBy(t => t.EntityId).Select(t => (Tree: t, Ground: zones.Measure(t.Position))).ToList();
        var water = all.Where(x => x.Ground.DeepWater).ToList();
        var steep = all.Where(x => !x.Ground.DeepWater && x.Ground.Rise >= limit).ToList();
        var unread = all.Count(x => !x.Ground.Read);
        var flat = all.Count - water.Count - steep.Count;
        var rises = all.Where(x => !x.Ground.DeepWater && x.Ground.Rise is not null).GroupBy(x => x.Ground.Rise!.Value).OrderBy(g => g.Key)
            .Select(g => $"{g.Key}→{g.Count()}");
        var summary = $"{all.Count} {noun}(s) à portée : {flat} permis{(unread > 0 ? $" (dont {unread} au relief pas lu)" : "")}, {steep.Count} écarté(s) pour la pente, "
            + $"{water.Count} près d'une eau profonde ; écart de hauteur mesuré→nombre : {string.Join(", ", rises.DefaultIfEmpty("rien de lu"))} (écarté à partir de {limit})";
        var lines = water.Concat(steep).GroupBy(x => zones.KeyOf(x.Tree.Position)).Select(g =>
        {
            var near = g.OrderBy(x => x.Tree.Position.ScreenDistanceTo(from)).First().Tree.Position;
            var dry = g.Where(x => !x.Ground.DeepWater).Select(x => x.Ground.Rise!.Value).ToList();
            var parts = new List<string>();
            if (dry.Count > 0)
            {
                parts.Add($"{dry.Count} {noun}(s) pour la pente, écart {(dry.Min() == dry.Max() ? $"{dry.Min()}" : $"{dry.Min()} à {dry.Max()}")} (limite {limit})");
            }
            if (g.Count() > dry.Count)
            {
                parts.Add($"{g.Count() - dry.Count} près d'une eau profonde");
            }
            var kept = all.Count(x => zones.KeyOf(x.Tree.Position) == g.Key) - g.Count();
            return (Zone: g.Key, Distance: near.ScreenDistanceTo(from),
                Text: $"zone vers {near.ScreenText} : {(kept == 0 ? "écartée en entier" : $"{kept} {noun}(s) gardé(s)")}, {string.Join(", ", parts)}");
        }).OrderBy(x => x.Distance).Select(x => (x.Zone, x.Text)).ToList();
        return new TerrainReport(all.Count, flat, steep.Count, water.Count, unread, steep.Count > 0 ? steep.Min(x => x.Ground.Rise) : null, summary, lines);
    }
}
