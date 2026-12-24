using System.Text.Json;

namespace BitcraftBot.GameData;

// Une ressource du monde (arbre, roche, plante…), telle que décrite dans resource_desc.json.
// v0.4.54 (P14) : RespawnSeconds = scheduled_respawn_time (chêne et hêtre T1 : 600 s) ; 0 = ne repousse pas sur place.
public sealed record ResourceInfo(int Id, string Name, int Tier, string Tag, int MaxHealth, double RespawnSeconds = 0);

// Ce qu'il faut pour récolter une ressource (extraction_recipe_desc.json).
// ToolType : type d'outil (1 = hache, voir tool_type_desc.json). SkillId : métier (2 = Forestry).
// 24/12 : ToolDurabilityLost = usure ôtée à l'outil par coup (tool_durability_lost ; données 1.1 du 24/12 : 0 pour les 816 recettes).
// v0.4.54 (P6) : RequiredBuffs = bonus à avoir actifs (required_buffs, nouveau côté serveur le 04/12 ; absent des données
// communautaires pour l'instant : liste vide).
public sealed record ExtractionInfo(int ResourceId, double SecondsPerAction, double StaminaPerAction,
    int ToolType, int ToolLevel, int SkillId, int SkillLevel, IReadOnlyList<int>? RequiredBuffs = null, int ToolDurabilityLost = 0);

// v0.4.44 : un outil (tool_desc.json) : objet, type (1 = hache, 4 = pioche…) et niveau.
public sealed record ToolInfo(int ItemId, int ToolType, int Level);

// Version des données téléchargées : commit du dépôt BitCraft_GameData et date de mise à jour.
public sealed record GameDataVersion(string Commit, DateTimeOffset UpdatedAt, DateTimeOffset DownloadedAt);

// Données du jeu lues depuis les fichiers JSON de BitCraft_GameData (D-033).
// Lecture seule de données publiques, sans connexion au serveur du jeu.
public sealed class GameDataStore
{
    // Tables utilisées par le bot (dossier static/ du dépôt).
    public static IReadOnlyList<string> Tables { get; } =
    [
        "resource_desc",
        "extraction_recipe_desc",
        "biome_desc",
        "item_desc",
        "cargo_desc",
        "food_desc",
        "tool_type_desc",
        "skill_desc",
        // Livre des recettes (v0.3.14) : recettes d'artisanat et types d'ateliers (barre de fabrication, onglet Voyageurs).
        "crafting_recipe_desc",
        "building_type_desc",
        // Repas automatique (v0.3.15) : bonus des aliments (« Food Regen »).
        "buff_desc",
        "buff_type_desc",
        // Barre d'action (v0.4.4) : noms et temps de recharge des capacités (sprint, attaques…).
        "ability_custom_desc",
        "combat_action_desc",
        // Onglet Voyageurs (v0.4.11) : tâches de voyageur et noms des voyageurs.
        "traveler_task_desc",
        "npc_desc",
        // Recettes (v0.4.13) : conversions d'objets (ex. remplir un seau), pour réduire les objets sans source connue.
        "item_conversion_recipe_desc",
        // v0.4.44 (Julien, 02/12) : niveau de chaque outil (une hache en Pyrelite, palier 2, est un outil de niveau 3).
        "tool_desc",
    ];

    public required IReadOnlyList<ResourceInfo> Resources { get; init; }
    public required IReadOnlyDictionary<int, ExtractionInfo> Extractions { get; init; }
    public required IReadOnlyList<string> Biomes { get; init; }
    public required IReadOnlyDictionary<int, string> Items { get; init; }
    public required IReadOnlyDictionary<int, string> Cargos { get; init; }
    public required IReadOnlySet<int> FoodItemIds { get; init; }

    // Noms des métiers (skill_desc), pour le tableau de bord (v0.3.17).
    public IReadOnlyDictionary<int, string> Skills { get; init; } = new Dictionary<int, string>();

    // Capacités (v0.4.4) : ability_custom_desc (Sprint, Hewing Strikes…) et combat_action_desc (attaques).
    // Vides si les fichiers ne sont pas encore téléchargés.
    public IReadOnlyDictionary<int, string> CustomAbilities { get; init; } = new Dictionary<int, string>();
    public IReadOnlyDictionary<int, string> CombatActions { get; init; } = new Dictionary<int, string>();

    // v0.4.44 : outils par objet (tool_desc : type et niveau). Vide si le fichier n'est pas encore téléchargé.
    public IReadOnlyDictionary<int, ToolInfo> Tools { get; init; } = new Dictionary<int, ToolInfo>();

    // 24/12 (hache avant la nuit) : usure maximale des objets qui en ont une (item_desc.durability > 0). Données 1.1 du 24/12 : aucun.
    public IReadOnlyDictionary<int, int> ItemDurability { get; init; } = new Dictionary<int, int>();

    // Tâches de voyageur (v0.4.11) : id → objets demandés ; voyageurs : npc_type → nom. Vides si les fichiers manquent.
    public IReadOnlyDictionary<int, TravelerTaskDesc> TravelerTasks { get; init; } = new Dictionary<int, TravelerTaskDesc>();
    public IReadOnlyDictionary<int, string> Travelers { get; init; } = new Dictionary<int, string>();
    public GameDataVersion? Version { get; init; }

    private Dictionary<string, ResourceInfo>? _byName;
    private Dictionary<int, ResourceInfo>? _byId;

    // v0.4.54 (P14) : délai de repousse sur place d'une ressource, en secondes (0 = inconnue ou ne repousse pas).
    public double RespawnSeconds(int resourceId)
    {
        _byId ??= Resources.GroupBy(r => r.Id).ToDictionary(g => g.Key, g => g.First());
        return _byId.TryGetValue(resourceId, out var r) && r.RespawnSeconds > 0 ? r.RespawnSeconds : 0;
    }

    // Bonus exigés par une recette d'extraction ({ buff_id, consume } ; champ absent = aucun).
    private static IReadOnlyList<int> RequiredBuffIds(JsonElement e) =>
        e.TryGetProperty("required_buffs", out var list) && list.ValueKind == JsonValueKind.Array
            ? list.EnumerateArray().Where(b => b.ValueKind == JsonValueKind.Object).Select(b => Int(b, "buff_id")).Where(id => id != 0).ToList()
            : [];

    public ResourceInfo? FindResource(string name)
    {
        _byName ??= Resources.GroupBy(r => r.Name, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase);
        return _byName.GetValueOrDefault(name);
    }

    // Noms à reconnaître sur l'écran : ressources récoltables du monde (plus les noms vus à la main).
    public IReadOnlyList<string> ResourceNames() =>
        Resources.Select(r => r.Name).Concat(KnownNames.Resources).Distinct(StringComparer.OrdinalIgnoreCase).ToList();

    // Lit le dossier. Lève une exception si un fichier manque ou est illisible.
    public static GameDataStore Load(string folder)
    {
        var resources = ReadArray(folder, "resource_desc").Select(e => new ResourceInfo(
            Int(e, "id"), Str(e, "name"), Int(e, "tier"), Str(e, "tag"), Int(e, "max_health"), Dbl(e, "scheduled_respawn_time"))).ToList();

        var extractions = new Dictionary<int, ExtractionInfo>();
        foreach (var e in ReadArray(folder, "extraction_recipe_desc"))
        {
            var resourceId = Int(e, "resource_id");
            if (extractions.ContainsKey(resourceId))
            {
                continue;
            }
            var tool = FirstOf(e, "tool_requirements");
            var skill = FirstOf(e, "level_requirements");
            extractions[resourceId] = new ExtractionInfo(resourceId,
                Dbl(e, "time_requirement"), Dbl(e, "stamina_requirement"),
                tool is { } t ? Int(t, "tool_type") : 0, tool is { } t2 ? Int(t2, "level") : 0,
                skill is { } s ? Int(s, "skill_id") : 0, skill is { } s2 ? Int(s2, "level") : 0, RequiredBuffIds(e),
                Int(e, "tool_durability_lost"));
        }

        var biomes = ReadArray(folder, "biome_desc").Select(e => Str(e, "name")).Where(n => n.Length > 0).ToList();
        var itemRows = ReadArray(folder, "item_desc").GroupBy(e => Int(e, "id")).ToDictionary(g => g.Key, g => g.First());
        var items = itemRows.ToDictionary(p => p.Key, p => Str(p.Value, "name"));
        var durability = itemRows.Select(p => (p.Key, Max: Int(p.Value, "durability"))).Where(x => x.Max > 0).ToDictionary(x => x.Key, x => x.Max);
        var cargos = ReadArray(folder, "cargo_desc").GroupBy(e => Int(e, "id")).ToDictionary(g => g.Key, g => Str(g.First(), "name"));
        var foods = ReadArray(folder, "food_desc").Select(e => Int(e, "item_id")).ToHashSet();

        return new GameDataStore
        {
            Resources = resources,
            Extractions = extractions,
            Biomes = biomes,
            Items = items,
            Cargos = cargos,
            FoodItemIds = foods,
            ItemDurability = durability,
            Skills = ReadArray(folder, "skill_desc").GroupBy(e => Int(e, "id")).ToDictionary(g => g.Key, g => Str(g.First(), "name")),
            CustomAbilities = Optional(folder, "ability_custom_desc", "ability_name"),
            CombatActions = Optional(folder, "combat_action_desc", "name"),
            Tools = File.Exists(Path.Combine(folder, "tool_desc.json"))
                ? ReadArray(folder, "tool_desc").GroupBy(e => Int(e, "item_id"))
                    .ToDictionary(g => g.Key, g => new ToolInfo(g.Key, Int(g.First(), "tool_type"), Int(g.First(), "level")))
                : new Dictionary<int, ToolInfo>(),
            TravelerTasks = TravelerTaskBook.LoadTasks(folder),
            Travelers = TravelerTaskBook.LoadTravelers(folder),
            Version = ReadVersion(folder),
        };
    }

    // Contrôles de vraisemblance : refuse des données vides, tronquées ou incohérentes avec ce qu'on a vu à l'écran.
    // Renvoie la liste des problèmes (vide = données acceptées).
    public IReadOnlyList<string> Validate()
    {
        var problems = new List<string>();
        if (Resources.Count < 300)
        {
            problems.Add($"trop peu de ressources ({Resources.Count})");
        }
        // Valeurs vérifiées à l'écran le 2026-11-16 (panneau de cible).
        foreach (var (name, health) in ScreenChecks)
        {
            var resource = FindResource(name);
            if (resource is null)
            {
                problems.Add($"« {name} » absent");
            }
            else if (resource.MaxHealth != health)
            {
                problems.Add($"« {name} » : {resource.MaxHealth} points au lieu de {health} vus à l'écran");
            }
        }
        if (!Biomes.Contains("Safe Meadows"))
        {
            problems.Add("biome « Safe Meadows » absent");
        }
        if (Items.Count < 500)
        {
            problems.Add($"trop peu d'objets ({Items.Count})");
        }
        return problems;
    }

    // Ressources dont la santé maximale a été relevée sur l'écran du jeu.
    public static IReadOnlyList<(string Name, int MaxHealth)> ScreenChecks { get; } =
    [
        ("Mature Oak Tree", 12000),
        ("Young Oak Tree", 3000),
    ];

    public const string VersionFile = "version.json";

    public static GameDataVersion? ReadVersion(string folder)
    {
        var path = Path.Combine(folder, VersionFile);
        if (!File.Exists(path))
        {
            return null;
        }
        try
        {
            return JsonSerializer.Deserialize<GameDataVersion>(File.ReadAllText(path));
        }
        catch (JsonException)
        {
            return null;
        }
    }

    public static void WriteVersion(string folder, GameDataVersion version) =>
        File.WriteAllText(Path.Combine(folder, VersionFile), JsonSerializer.Serialize(version, new JsonSerializerOptions { WriteIndented = true }));

    // Table facultative : id → nom, vide si le fichier manque.
    private static IReadOnlyDictionary<int, string> Optional(string folder, string table, string nameField) =>
        File.Exists(Path.Combine(folder, table + ".json"))
            ? ReadArray(folder, table).GroupBy(e => Int(e, "id")).ToDictionary(g => g.Key, g => Str(g.First(), nameField))
            : new Dictionary<int, string>();

    private static List<JsonElement> ReadArray(string folder, string table)
    {
        using var stream = File.OpenRead(Path.Combine(folder, table + ".json"));
        using var document = JsonDocument.Parse(stream);
        if (document.RootElement.ValueKind != JsonValueKind.Array)
        {
            throw new InvalidDataException($"{table}.json : liste attendue.");
        }
        return document.RootElement.EnumerateArray().Select(e => e.Clone()).ToList();
    }

    private static JsonElement? FirstOf(JsonElement e, string property) =>
        e.TryGetProperty(property, out var array) && array.ValueKind == JsonValueKind.Array && array.GetArrayLength() > 0
            ? array[0]
            : null;

    private static string Str(JsonElement e, string property) =>
        e.TryGetProperty(property, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString()!.Trim() : string.Empty;

    private static int Int(JsonElement e, string property) =>
        e.TryGetProperty(property, out var v) && v.ValueKind == JsonValueKind.Number && v.TryGetInt64(out var n)
            ? (int)Math.Clamp(n, int.MinValue, int.MaxValue)
            : 0;

    private static double Dbl(JsonElement e, string property) =>
        e.TryGetProperty(property, out var v) && v.ValueKind == JsonValueKind.Number ? v.GetDouble() : 0;
}
