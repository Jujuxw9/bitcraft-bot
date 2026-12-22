namespace BitcraftBot.GameData;

// v0.4.44 (Julien, 02/12 : « tout part de l'inventaire ») : ce que les outils de la ceinture permettent de récolter.
// Règle du serveur (static_data/tool.rs) : il faut un outil du bon type de niveau au moins égal à celui de la recette
// d'extraction. Données du jeu : une ressource de palier N demande un outil de niveau N ; une hache en Pyrelite
// (objet de palier 2) est un outil de niveau 3 (tool_desc) : elle coupe le bois T1 à T3.
public sealed class HarvestReach
{
    public const int Axe = 1;
    public const int Pickaxe = 4;
    public const int Machete = 12;

    // Outils pas encore lus : rien n'est filtré.
    public static HarvestReach Unknown { get; } = new(null);

    private readonly IReadOnlyDictionary<int, int>? _levels;
    // v0.4.54 (P6) : niveau de chaque métier (experience_state) et bonus actifs ; null = pas encore lus (pas de filtre).
    private readonly IReadOnlyDictionary<int, int>? _skills;
    private readonly IReadOnlySet<int>? _buffs;

    private HarvestReach(IReadOnlyDictionary<int, int>? levels, IReadOnlyDictionary<int, int>? skills = null, IReadOnlySet<int>? buffs = null)
    {
        _levels = levels;
        _skills = skills;
        _buffs = buffs;
    }

    // v0.4.54 (P6, règle du serveur extract.rs) : en plus de l'outil, il faut le niveau du métier demandé par la recette
    // (Foresterie 20 pour T2, 30 pour T3…) et les bonus exigés (required_buffs). Métiers ou bonus inconnus : pas de filtre.
    public HarvestReach WithPlayer(IReadOnlyDictionary<int, int>? skills, IReadOnlySet<int>? buffs) =>
        _levels is null ? this : new HarvestReach(_levels, skills, buffs);

    public bool SkillsKnown => _skills is not null;

    public bool Known => _levels is not null;

    // Meilleur niveau par type d'outil, d'après les objets de la ceinture.
    public static HarvestReach From(IEnumerable<int> beltItemIds, IReadOnlyDictionary<int, ToolInfo> tools)
    {
        if (tools.Count == 0)
        {
            return Unknown;
        }
        var levels = new Dictionary<int, int>();
        foreach (var id in beltItemIds)
        {
            if (tools.TryGetValue(id, out var tool) && tool.Level > levels.GetValueOrDefault(tool.ToolType))
            {
                levels[tool.ToolType] = tool.Level;
            }
        }
        return new HarvestReach(levels);
    }

    // Niveau de l'outil de ce type (0 = aucun) ; null = outils inconnus.
    public int? Level(int toolType) => _levels?.GetValueOrDefault(toolType);

    // Palier le plus haut récoltable avec ce type d'outil ; null = outils inconnus ou aucun outil de ce type.
    public int? MaxTier(int toolType) => Level(toolType) is { } l and > 0 ? l : null;

    // Vrai si la ressource peut être récoltée avec la ceinture (outils inconnus = oui, pour ne rien cacher par erreur).
    // v0.4.45 (Julien, 02/12 : « tu m'affiches du T4 et du T5 ») : les filons de minerai T4+ n'ont pas de recette
    // d'extraction dans les données du jeu, d'autres n'ont pas d'outil (donjons, obstacles) : pour eux, le palier ne doit
    // pas dépasser le meilleur outil de la ceinture.
    public bool CanHarvest(int resourceId, IReadOnlyDictionary<int, ExtractionInfo> extractions, int? tier = null)
    {
        if (_levels is null)
        {
            return true;
        }
        if (!extractions.TryGetValue(resourceId, out var e) || e.ToolType == 0)
        {
            return tier is not { } t || t <= BestLevel;
        }
        return _levels.GetValueOrDefault(e.ToolType) >= e.ToolLevel && PlayerAllows(e);
    }

    // Niveau du métier et bonus exigés (P6). Métier absent de la liste du serveur = niveau 1 (aucune expérience).
    public bool PlayerAllows(ExtractionInfo e)
    {
        if (_skills is not null && e.SkillId > 0 && e.SkillLevel > 1 && _skills.GetValueOrDefault(e.SkillId, 1) < e.SkillLevel)
        {
            return false;
        }
        return _buffs is null || e.RequiredBuffs is not { Count: > 0 } need || need.All(_buffs.Contains);
    }

    // Palier le plus haut récoltable avec ce type d'outil, en tenant compte du métier (P6, pour les tâches) :
    // le plus haut palier d'une ressource de ce type d'outil que la ceinture et le métier permettent.
    public int? MaxTier(int toolType, IReadOnlyDictionary<int, ExtractionInfo> extractions, IEnumerable<ResourceInfo> resources)
    {
        if (MaxTier(toolType) is not { } byTool || _skills is null)
        {
            return MaxTier(toolType);
        }
        var best = 0;
        foreach (var r in resources)
        {
            if (r.Tier > best && r.Tier <= byTool && extractions.TryGetValue(r.Id, out var e) && e.ToolType == toolType && PlayerAllows(e))
            {
                best = r.Tier;
            }
        }
        return best > 0 ? best : null;
    }

    // Meilleur niveau de tous les outils de la ceinture.
    public int BestLevel => _levels is { Count: > 0 } l ? l.Values.Max() : 0;

    private static readonly Dictionary<int, string> Names = new()
    {
        [1] = "hache",
        [2] = "scie",
        [3] = "ciseau",
        [4] = "pioche",
        [5] = "marteau",
        [6] = "couteau",
        [7] = "arc",
        [8] = "ciseaux",
        [9] = "houe",
        [10] = "canne à pêche",
        [11] = "marmite",
        [12] = "machette",
        [13] = "plume",
        [14] = "maillet",
    };

    // Ex. « hache niv. 3 (T1 à T3) », pour les outils de récolte de la ceinture.
    public IReadOnlyList<string> Describe()
    {
        if (_levels is null)
        {
            return ["Outils : pas encore lus"];
        }
        int[] harvest = [Axe, Pickaxe, 12, 7, 9, 10, 6, 8];
        var lines = harvest.Where(t => _levels.GetValueOrDefault(t) > 0)
            .Select(t => $"{char.ToUpperInvariant(Names[t][0])}{Names[t][1..]} niv. {_levels[t]} : T1 à T{_levels[t]}")
            .ToList();
        return lines.Count == 0 ? ["Aucun outil de récolte dans la ceinture"] : lines;
    }
}
