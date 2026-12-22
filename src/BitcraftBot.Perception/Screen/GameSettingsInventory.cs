using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace BitcraftBot.Perception.Screen;

// Un réglage lu, avec sa valeur lisible et son défaut.
public sealed record GameSettingEntry(
    string Category, string Group, string Key, string Label, GameSettingType Type,
    string Value,          // valeur lisible (oui/non, nombre, nom de l'option) ; le défaut si la clé n'existe pas
    string Default,        // valeur par défaut du jeu, lisible
    bool NeverChanged,     // la clé n'existe pas dans le registre : jamais changé, donc défaut du jeu
    bool IsDefault,        // la valeur est égale au défaut
    bool Unreadable)       // la valeur du registre n'a pas le bon format
{
    public string Name => $"{Group} / {Label}";
    public string Note => Unreadable ? "valeur illisible" : NeverChanged ? "jamais changé, donc défaut du jeu" : IsDefault ? "égal au défaut" : "changé";
}

// Un raccourci du menu « Keybinds » : touche primaire et secondaire (« aucune touche » si vide).
public sealed record GameKeybindEntry(
    string Category, string Action,
    string Primary, string Secondary,               // texte lisible (touches américaines, ou AZERTY si demandé)
    string PrimaryDefault, string SecondaryDefault,
    string PrimaryPath, string SecondaryPath,       // chemins Unity exacts, « + » entre deux touches ; vide = aucune
    bool NeverChanged,                              // aucune clé BindingOverrides_{id} : touches par défaut
    bool IsDefault,
    bool OverridesUnreadable)                       // le JSON des touches changées n'a pas pu être lu
{
    public string Note => OverridesUnreadable ? "réglage des touches illisible, défaut supposé" : NeverChanged ? "jamais changé, donc défaut du jeu" : IsDefault ? "égal au défaut" : "changé";
}

// Un relevé complet des réglages du jeu.
public sealed record GameSettingsReport(
    IReadOnlyList<GameSettingEntry> Settings,
    IReadOnlyList<GameKeybindEntry> Keybinds,
    bool RegistryFound = true);

// Une différence entre deux relevés.
public sealed record GameSettingChange(string Category, string Name, string Before, string After);

// Lecture de TOUS les réglages utilisateur du jeu (Gameplay, Chat, Controls, Keybinds, Graphics, Audio, Map), même inutiles.
// LECTURE SEULE du registre, liste blanche uniquement (GameSettingsCatalog + GameKeybindCatalog) : le jeton, l'e-mail et le
// DiscordToken rangés au même endroit ne sont jamais lus, ni renvoyés, ni journalisés. Rien n'est jamais écrit.
public static class GameSettingsInventory
{
    public const string NoKey = "aucune touche";
    public const string OverridePrefix = GameSettingsCatalog.Prefix + "BindingOverrides_";

    private static readonly Regex HashSuffix = new(@"^(?<base>.*)_h\d+$", RegexOptions.Compiled | RegexOptions.CultureInvariant);

    // Noms (sans suffixe) que le module a le droit de lire : réglages + un nom BindingOverrides_{id} par raccourci.
    public static IReadOnlyList<string> AllowedNames { get; } = GameSettingsCatalog.All.Select(s => s.Key)
        .Concat(GameKeybindCatalog.All.Select(a => OverridePrefix + a.Id)).ToList();

    // Lecture du vrai registre (HKCU\Software\ClockworkLabs\BitCraft), liste blanche seulement.
    public static GameSettingsReport Read(bool azerty = false)
    {
        using var key = Registry.CurrentUser.OpenSubKey(GameSettings.KeyPath);
        if (key is null)
        {
            return new GameSettingsReport(BuildSettings(_ => null), BuildKeybinds(_ => null, azerty), RegistryFound: false);
        }
        // Les noms réels ne servent qu'à retrouver le suffixe « _hNNNN » : seuls ceux de la liste blanche sont gardés.
        var resolved = ResolveNames(key.GetValueNames());
        return Build(name => resolved.TryGetValue(name, out var full) ? GameSettings.Format(key.GetValue(full)) : null, azerty);
    }

    // Même logique, sans le registre (testée sans le jeu). « read » reçoit un nom de la liste blanche, sans suffixe.
    public static GameSettingsReport Build(Func<string, string?> read, bool azerty = false) =>
        new(BuildSettings(read), BuildKeybinds(read, azerty));

    // Associe chaque nom de la liste blanche au nom réel (avec « _hNNNN »). Les autres noms sont ignorés.
    public static Dictionary<string, string> ResolveNames(IEnumerable<string> realNames)
    {
        var allowed = new HashSet<string>(AllowedNames, StringComparer.Ordinal);
        var result = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var real in realNames)
        {
            var m = HashSuffix.Match(real);
            var baseName = m.Success ? m.Groups["base"].Value : real;
            if (allowed.Contains(baseName) && !result.ContainsKey(baseName))
            {
                result[baseName] = real;
            }
        }
        return result;
    }

    // ---- Réglages ----

    private static List<GameSettingEntry> BuildSettings(Func<string, string?> read)
    {
        var list = new List<GameSettingEntry>(GameSettingsCatalog.All.Count);
        foreach (var def in GameSettingsCatalog.All)
        {
            var raw = SafeRead(read, def.Key);
            var (defRead, defOk) = Readable(def, def.Default);
            var defText = defOk ? defRead : def.Default; // défaut en texte libre : affiché tel quel
            if (raw is null)
            {
                list.Add(new GameSettingEntry(def.Category, def.Group, def.Key, def.Label, def.Type, defText, defText, true, true, false));
                continue;
            }
            var (text, ok) = Readable(def, raw);
            list.Add(new GameSettingEntry(def.Category, def.Group, def.Key, def.Label, def.Type,
                ok ? text : $"illisible ({raw})", defText, false, ok && text == defText, !ok));
        }
        return list;
    }

    private static string? SafeRead(Func<string, string?> read, string name) => SafeRead(read, name, out _);

    private static string? SafeRead(Func<string, string?> read, string name, out bool failed)
    {
        failed = false;
        try
        {
            return read(name);
        }
        catch (Exception)
        {
            failed = true;
            return null;
        }
    }

    // Valeur lisible d'un réglage. Même règles que le jeu : un booléen est vrai seulement si l'entier vaut 1 (UserPrefBool).
    public static (string Text, bool Ok) Readable(GameSettingDef def, string raw)
    {
        var inv = CultureInfo.InvariantCulture;
        switch (def.Type)
        {
            case GameSettingType.Bool:
                return long.TryParse(raw, NumberStyles.Integer, inv, out var b) ? (b == 1 ? "oui" : "non", true) : (raw, false);
            case GameSettingType.Int:
            case GameSettingType.Volume:
                return long.TryParse(raw, NumberStyles.Integer, inv, out var n) ? (n.ToString(inv), true) : (raw, false);
            case GameSettingType.Float:
                return double.TryParse(raw, NumberStyles.Float, inv, out var f) ? (f.ToString("0.###", inv), true) : (raw, false);
            case GameSettingType.Enum:
                if (!long.TryParse(raw, NumberStyles.Integer, inv, out var e))
                {
                    return (raw, false);
                }
                var options = def.Options ?? [];
                return (e >= 0 && e < options.Length ? options[e] : $"{e} (hors liste)", true);
            case GameSettingType.Resolution:
                return long.TryParse(raw, NumberStyles.Integer, inv, out var r) ? ($"position {r}", true) : (raw, false);
            default:
                return (raw.Length == 0 ? "(vide)" : raw, true);
        }
    }

    // ---- Raccourcis ----

    private static List<GameKeybindEntry> BuildKeybinds(Func<string, string?> read, bool azerty)
    {
        var list = new List<GameKeybindEntry>();
        foreach (var action in GameKeybindCatalog.All)
        {
            var json = SafeRead(read, OverridePrefix + action.Id, out var readFailed);
            var overrides = ParseOverrides(json, out var readable);
            readable &= !readFailed;
            var noOverrides = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (var row in Rows(action))
            {
                var (pPath, pLabel) = Display(action, row.Primary, overrides, azerty);
                var (sPath, sLabel) = row.Secondary < 0 ? ("", NoKey) : Display(action, row.Secondary, overrides, azerty);
                var (pdPath, pdLabel) = Display(action, row.Primary, noOverrides, azerty);
                var (sdPath, sdLabel) = row.Secondary < 0 ? ("", NoKey) : Display(action, row.Secondary, noOverrides, azerty);
                list.Add(new GameKeybindEntry(action.Category, row.Name, pLabel, sLabel, pdLabel, sdLabel, pPath, sPath,
                    NeverChanged: json is null, IsDefault: pPath == pdPath && sPath == sdPath, OverridesUnreadable: !readable));
            }
        }
        return list;
    }

    // Lignes du menu pour une action (KeybindingCategory.SetupKeybindings du jeu) :
    // 1 ligne (primaire = binding 0, secondaire = binding 1 + nombre de parties) ou, au-delà de 3 parties (flèches, déplacement),
    // 1 ligne par partie (haut, gauche, bas, droite).
    public static IReadOnlyList<(string Name, int Primary, int Secondary)> Rows(GameKeyActionDef action)
    {
        var bindings = action.Bindings;
        var bindingCount = bindings.Count(b => b.Kind != 'P');
        if (bindingCount == 0)
        {
            return [];
        }
        var parts = (bindings.Length - bindingCount) / bindingCount;
        if (parts <= 3)
        {
            return [(action.Name, 0, bindingCount > 1 ? 1 + parts : -1)];
        }
        var rows = new List<(string, int, int)>();
        for (var i = 0; i < parts; i++)
        {
            var primary = 1 + i;
            rows.Add(($"{action.Name} {TitleCase(bindings[primary].Part)}", primary, bindingCount > 1 ? 2 + parts + i : -1));
        }
        return rows;
    }

    private static string TitleCase(string s) => s.Length == 0 ? s : char.ToUpperInvariant(s[0]) + s[1..];

    // Chemins et texte des touches d'un binding (ou des parties d'un composite), modificateurs d'abord (InputActionUtils du jeu).
    private static (string Path, string Label) Display(GameKeyActionDef action, int index, IReadOnlyDictionary<string, string> overrides, bool azerty)
    {
        var bindings = action.Bindings;
        var indices = new List<int>();
        if (bindings[index].Kind == 'C')
        {
            for (var i = index + 1; i < bindings.Length && bindings[i].Kind == 'P'; i++)
            {
                indices.Add(i);
            }
        }
        else
        {
            indices.Add(index);
        }
        var paths = new List<string>();
        foreach (var i in indices)
        {
            // Un chemin vide remplace la touche par défaut : touche effacée par le joueur (« Unbind »).
            var path = overrides.TryGetValue(bindings[i].Id, out var over) ? over : bindings[i].DefaultPath;
            if (!string.IsNullOrEmpty(path))
            {
                paths.Add(path);
            }
        }
        if (paths.Count == 0)
        {
            return ("", NoKey);
        }
        var ordered = paths.Select(p => (Path: p, Label: KeyLabel(p, azerty)))
            .OrderByDescending(x => IsModifier(x.Path)).ThenBy(x => x.Label, StringComparer.Ordinal).ToList();
        return (string.Join("+", ordered.Select(x => x.Path)), string.Join("+", ordered.Select(x => x.Label)));
    }

    // JSON de BindingOverrides_{id} (Unity SaveBindingOverridesAsJson) : {"bindings":[{"action":…,"id":…,"path":…}]}.
    // Renvoie id du binding → chemin de remplacement (« » = effacé). Jamais d'exception : JSON illisible = aucun changement.
    public static Dictionary<string, string> ParseOverrides(string? json, out bool readable)
    {
        var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        readable = true;
        if (string.IsNullOrWhiteSpace(json))
        {
            return result;
        }
        try
        {
            using var doc = JsonDocument.Parse(json);
            if (doc.RootElement.ValueKind != JsonValueKind.Object || !TryGet(doc.RootElement, "bindings", out var arr) || arr.ValueKind != JsonValueKind.Array)
            {
                readable = false;
                return result;
            }
            foreach (var item in arr.EnumerateArray())
            {
                if (item.ValueKind != JsonValueKind.Object || !TryGet(item, "id", out var id) || id.ValueKind != JsonValueKind.String)
                {
                    continue;
                }
                if ((TryGet(item, "path", out var path) || TryGet(item, "overridePath", out path)) && path.ValueKind == JsonValueKind.String)
                {
                    result[id.GetString() ?? ""] = path.GetString() ?? "";
                }
            }
        }
        catch (Exception)
        {
            result.Clear();
            readable = false;
        }
        return result;
    }

    private static bool TryGet(JsonElement obj, string name, out JsonElement value)
    {
        foreach (var p in obj.EnumerateObject())
        {
            if (string.Equals(p.Name, name, StringComparison.OrdinalIgnoreCase))
            {
                value = p.Value;
                return true;
            }
        }
        value = default;
        return false;
    }

    private static string Leaf(string path)
    {
        var i = path.LastIndexOf('/');
        return i >= 0 ? path[(i + 1)..] : path;
    }

    private static readonly HashSet<string> Modifiers = new(StringComparer.OrdinalIgnoreCase)
    {
        "shift", "leftShift", "rightShift", "ctrl", "leftCtrl", "rightCtrl", "alt", "leftAlt", "rightAlt",
        "leftMeta", "rightMeta", "leftWindows", "rightWindows", "leftCommand", "rightCommand",
    };

    public static bool IsModifier(string path) => Modifiers.Contains(Leaf(path));

    private static readonly Dictionary<string, string> Symbols = new(StringComparer.OrdinalIgnoreCase)
    {
        ["minus"] = "-", ["equals"] = "=", ["backslash"] = "\\", ["slash"] = "/", ["comma"] = ",", ["period"] = ".",
        ["semicolon"] = ";", ["quote"] = "'", ["backquote"] = "`", ["leftBracket"] = "[", ["rightBracket"] = "]",
    };

    // Position physique d'une lettre sur un clavier américain → touche AZERTY (À vérifier : seules ces 6 sont traitées).
    private static readonly Dictionary<string, string> AzertyLetters = new(StringComparer.OrdinalIgnoreCase)
    {
        ["a"] = "Q", ["q"] = "A", ["z"] = "W", ["w"] = "Z", ["m"] = ",", ["semicolon"] = "M",
    };

    // Texte lisible d'un chemin Unity (« <Keyboard>/shift », « /Keyboard/leftShift », « <Mouse>/leftButton »).
    // Approximatif : le jeu affiche displayName selon la disposition du clavier (À vérifier). Le chemin exact reste dans *Path.
    public static string KeyLabel(string path, bool azerty = false)
    {
        var leaf = Leaf(path);
        if (leaf.Length == 0)
        {
            return NoKey;
        }
        var isKeyboard = path.Contains("Keyboard", StringComparison.OrdinalIgnoreCase);
        if (isKeyboard && azerty && AzertyLetters.TryGetValue(leaf, out var az))
        {
            return az;
        }
        if (leaf.Length == 1)
        {
            return leaf.ToUpperInvariant();
        }
        if (Symbols.TryGetValue(leaf, out var sym))
        {
            return sym;
        }
        // camelCase → mots (leftShift → « Left Shift », pageUp → « Page Up »)
        var words = Regex.Replace(leaf, "(?<=[a-z0-9])(?=[A-Z])", " ");
        return TitleCase(words);
    }

    // ---- Comparaison de deux relevés ----

    public static IReadOnlyList<GameSettingChange> Compare(GameSettingsReport before, GameSettingsReport after)
    {
        var changes = new List<GameSettingChange>();
        var oldSettings = before.Settings.ToDictionary(s => s.Key, StringComparer.Ordinal);
        foreach (var n in after.Settings)
        {
            var old = oldSettings.GetValueOrDefault(n.Key);
            if (old is null)
            {
                changes.Add(new GameSettingChange(n.Category, n.Name, "(absent du relevé)", n.Value));
            }
            else if (old.Value != n.Value)
            {
                changes.Add(new GameSettingChange(n.Category, n.Name, old.Value, n.Value));
            }
        }
        var oldKeys = before.Keybinds.ToDictionary(k => k.Category + "|" + k.Action, StringComparer.Ordinal);
        foreach (var n in after.Keybinds)
        {
            var old = oldKeys.GetValueOrDefault(n.Category + "|" + n.Action);
            if (old is null)
            {
                changes.Add(new GameSettingChange("Keybinds", n.Action, "(absent du relevé)", $"{n.Primary} ; {n.Secondary}"));
                continue;
            }
            if (old.PrimaryPath != n.PrimaryPath)
            {
                changes.Add(new GameSettingChange("Keybinds", $"{n.Action} (primaire)", old.Primary, n.Primary));
            }
            if (old.SecondaryPath != n.SecondaryPath)
            {
                changes.Add(new GameSettingChange("Keybinds", $"{n.Action} (secondaire)", old.Secondary, n.Secondary));
            }
        }
        return changes;
    }

    // Une ligne par réglage et par raccourci, prête pour un journal.
    public static IReadOnlyList<string> Lines(GameSettingsReport report) =>
        report.Settings.Select(s => $"{s.Category} / {s.Name} : {s.Value} (défaut {s.Default}) - {s.Note}")
            .Concat(report.Keybinds.Select(k => $"Keybinds / {k.Category} / {k.Action} : {k.Primary} ; {k.Secondary} (défaut {k.PrimaryDefault} ; {k.SecondaryDefault}) - {k.Note}"))
            .ToList();
}
