using System.Globalization;
using System.Text.Json;
using BitcraftBot.Server.Protocol;

namespace BitcraftBot.Server.World;

// Chantier 7 (danger) : un ennemi autour du personnage, lu sur le serveur (lecture seule, requêtes du jeu lui-même,
// fiche memory/technique/client-profond/09-danger-et-mort.md, section 4).
// Portées en CASES du HUD (le serveur compte en petites cases : 3 petites cases = 1 case).
// Aggressive : portée d'agression > 0, niveau d'attaque > 0 et pas du gibier (sinon le bot aurait peur des oiseaux).
// Description inconnue (enemy_desc pas encore reçue) : traité comme agressif, portées de la fiche 9 (prudence).
public sealed record EnemyInfo(ulong EntityId, string Name, ServerPosition Position)
{
    public bool Aggressive { get; init; } = true;

    // Portée d'agression et de détection, en cases, la plus grande entre le jour et la nuit.
    public double AggroCells { get; init; } = Enemies.DefaultAggroCells;

    public double DetectCells { get; init; } = Enemies.DefaultDetectCells;

    // Plus grande marche qu'il monte ou descend d'une grande case à l'autre. null : espèce pas connue (il passe partout, prudence).
    public int? MaxStep { get; init; }

    // Fin du pas en cours : le serveur garde dans Position le début de ce pas. null : pas lue.
    public ServerPosition? Destination { get; init; }

    // target_state : il m'a remarqué (étape 2 de la fiche 9).
    public bool NoticedMe { get; init; }

    // threat_state : il me poursuit (étape 3) ; Threat > 0 : il a déjà frappé (étape 4).
    public bool ChasingMe { get; init; }

    public double Threat { get; init; }

    // Menace d'un ennemi dont la position n'est pas lue : sa position est celle du joueur, la direction est inconnue.
    public bool PositionUnknown { get; init; }

    // Distance en cases depuis une position.
    public double CellsFrom(ServerPosition at) => Position.DistanceTo(at) / Enemies.SmallCellsPerCell;
}

public static class Enemies
{
    public const double SmallCellsPerCell = 3.0;

    // Valeurs de la fiche 9 (Jakyl, nuit) quand la description n'est pas lue.
    public const double DefaultAggroCells = 6.7;
    public const double DefaultDetectCells = 13.3;

    public const string ThreatTable = "threat_state";
    public const string EnemyTable = "enemy_state";
    public const string DescTable = "enemy_desc";

    // Requêtes : menaces qui me visent, ennemis des morceaux de carte autour (état, position, cible), descriptions.
    public static IReadOnlyList<string> Queries(ulong me, Area area)
    {
        var e = me.ToString(CultureInfo.InvariantCulture);
        var list = new List<string>
        {
            $"SELECT * FROM threat_state WHERE target_entity_id = {e}",
            "SELECT * FROM enemy_desc",
        };
        foreach (var c in area.ChunkIndexes())
        {
            var i = c.ToString(CultureInfo.InvariantCulture);
            list.Add($"SELECT enemy_state.* FROM enemy_state JOIN mobile_entity_state ON enemy_state.entity_id = mobile_entity_state.entity_id WHERE mobile_entity_state.chunk_index = {i}");
            list.Add($"SELECT mobile_entity_state.* FROM mobile_entity_state JOIN enemy_state ON mobile_entity_state.entity_id = enemy_state.entity_id WHERE mobile_entity_state.chunk_index = {i}");
            // Requête du jeu telle quelle (SubscriptionQueries.cs) : cibles de toutes les entités mobiles du morceau.
            list.Add($"SELECT target_state.* FROM target_state JOIN mobile_entity_state ON target_state.entity_id = mobile_entity_state.entity_id WHERE mobile_entity_state.chunk_index = {i}");
        }
        return list;
    }

    // Ennemis connus autour, avec leurs menaces sur moi. null : tables des ennemis pas lues (abonnement absent ou refusé).
    public static IReadOnlyList<EnemyInfo>? Read(TableCache cache, ulong me)
    {
        var states = cache.Rows(EnemyTable).ToList();
        var threats = cache.Rows(ThreatTable).Where(r => r.U64("target_entity_id") == me).ToList();
        if (states.Count == 0 && threats.Count == 0 && !cache.Rows(DescTable).Any())
        {
            return null;
        }
        var descs = Descriptions(cache);
        var positions = new Dictionary<ulong, ServerPosition>();
        var destinations = new Dictionary<ulong, ServerPosition>();
        foreach (var row in cache.Rows("mobile_entity_state"))
        {
            if (row.U64("entity_id") is { } id && row.I64("location_x") is { } x && row.I64("location_z") is { } z)
            {
                positions[id] = new ServerPosition(x / 1000.0, z / 1000.0);
                if (row.I64("destination_x") is { } dx && row.I64("destination_z") is { } dz)
                {
                    destinations[id] = new ServerPosition(dx / 1000.0, dz / 1000.0);
                }
            }
        }
        var noticed = cache.Rows("target_state").Where(r => r.U64("target_entity_id") == me).Select(r => r.U64("entity_id") ?? 0).ToHashSet();
        var threatBy = new Dictionary<ulong, double>();
        foreach (var t in threats)
        {
            if (t.U64("owner_entity_id") is { } owner)
            {
                threatBy[owner] = Math.Max(threatBy.GetValueOrDefault(owner), t.F64("threat") ?? 0);
            }
        }
        var list = new List<EnemyInfo>();
        var seen = new HashSet<ulong>();
        foreach (var row in states)
        {
            if (row.U64("entity_id") is not { } id || !positions.TryGetValue(id, out var at) || !seen.Add(id))
            {
                continue;
            }
            var (index, name) = TypeOf(row.Get("enemy_type"));
            var desc = Find(descs, index, name);
            list.Add(new EnemyInfo(id, desc?.Name ?? name ?? $"ennemi {index}", at)
            {
                Aggressive = desc?.Aggressive ?? GuessAggressive(index, name),
                AggroCells = desc?.AggroCells ?? DefaultAggroCells,
                DetectCells = desc?.DetectCells ?? DefaultDetectCells,
                Destination = destinations.TryGetValue(id, out var to) ? to : null,
                MaxStep = desc is null ? null : MaxStepOf(desc.PathfindingId),
                NoticedMe = noticed.Contains(id),
                ChasingMe = threatBy.ContainsKey(id),
                Threat = threatBy.GetValueOrDefault(id),
            });
        }
        // Menace d'un ennemi dont la position n'est pas lue (hors des morceaux suivis) : gardée, sans position connue,
        // à la position du joueur s'il est connu (le moteur la traite comme « tout près, direction inconnue »).
        foreach (var (owner, threat) in threatBy)
        {
            if (!seen.Contains(owner))
            {
                var at = positions.TryGetValue(owner, out var p) ? p : positions.GetValueOrDefault(me);
                list.Add(new EnemyInfo(owner, "ennemi pas localisé", at) { ChasingMe = true, Threat = threat, PositionUnknown = !positions.ContainsKey(owner) });
            }
        }
        return list;
    }

    // Description pas lue : gibier et mannequin (EnemyType 1 à 16, 42, 44 à 53 du code serveur) jamais agressifs ; le reste l'est.
    public static bool GuessAggressive(int? index, string? name)
    {
        if (index is { } i)
        {
            return !(i is >= 0 and <= 16 or 42 or >= 44 and <= 53);
        }
        if (name is null)
        {
            return true;
        }
        string[] game = ["Dummy", "Bird", "Goat", "Deer", "Elk", "Boar", "Ox", "Cervus", "Scrofa", "Distracted"];
        return !game.Any(g => name.Contains(g, StringComparison.OrdinalIgnoreCase));
    }

    public sealed record Desc(int Index, string Name, bool Aggressive, double AggroCells, double DetectCells, int? PathfindingId = null);

    // enemy_desc.pathfinding_id → marche franchie (pathfinding_desc, BitCraft_GameData, lu le 26/12) : au sol 6, volants 20.
    // 601358492 (Terratoad) : 1 dans les données, compté 6 comme les autres (prudence). Numéro inconnu : null.
    // Écrit en dur exprès : une requête de plus refusée par le serveur retirerait toute la lecture des ennemis.
    public static int? MaxStepOf(int? pathfindingId) => pathfindingId switch
    {
        769231106 or 601358492 => 6,
        690229665 => 20,
        _ => null,
    };

    public static IReadOnlyList<Desc> Descriptions(TableCache cache) =>
        cache.Rows(DescTable).Select(r =>
        {
            // Nombres lus en flottant : acceptés qu'ils arrivent en entier (20) ou en flottant (20.0).
            var aggro = Math.Max(r.F64("daytime_aggro_range") ?? 0, r.F64("nighttime_aggro_range") ?? 0);
            var detect = Math.Max(r.F64("daytime_detect_range") ?? 0, r.F64("nighttime_detect_range") ?? 0);
            var aggressive = aggro > 0 && (r.F64("attack_level") ?? 0) > 0 && r.Bool("huntable") != true;
            var name = r.Get("name") is { ValueKind: JsonValueKind.String } n ? n.GetString() ?? "" : "";
            return new Desc(TypeOf(r.Get("enemy_type")).Index ?? -1, name, aggressive, aggro / SmallCellsPerCell, detect / SmallCellsPerCell, (int?)r.I64("pathfinding_id"));
        }).ToList();

    private static Desc? Find(IReadOnlyList<Desc> descs, int? index, string? name)
    {
        if (index is { } i && descs.FirstOrDefault(d => d.Index == i) is { } byIndex)
        {
            return byIndex;
        }
        if (name is null)
        {
            return null;
        }
        var key = Squash(name);
        return descs.FirstOrDefault(d => Squash(d.Name) == key);
    }

    private static string Squash(string s) => new(s.Where(char.IsLetterOrDigit).Select(char.ToLowerInvariant).ToArray());

    // Énumération du serveur : [index, []], un nombre, {"Nom": []} ou "Nom".
    public static (int? Index, string? Name) TypeOf(JsonElement? e) => e switch
    {
        { ValueKind: JsonValueKind.Array } a when a.GetArrayLength() > 0 && a[0].ValueKind == JsonValueKind.Number && a[0].TryGetInt32(out var i) => (i, null),
        { ValueKind: JsonValueKind.Number } n when n.TryGetInt32(out var k) => (k, null),
        { ValueKind: JsonValueKind.Object } o => (null, o.EnumerateObject().Select(p => p.Name).FirstOrDefault()),
        { ValueKind: JsonValueKind.String } s => (null, s.GetString()),
        _ => (null, null),
    };
}
