namespace BitcraftBot.Perception.Screen;

// v0.5.3 (Julien, 13/12 : « il faut contextualiser le lancement ») : ce que le bot attend des réglages du jeu.
// Règle pure : une phrase par problème, rien si tout va bien.
public static class GameSettingsNeeds
{
    // Touches envoyées par le bot (chemins Unity, position physique américaine : « ; » = M, « z » = W, « m » = « , » en AZERTY).
    private static readonly (string Action, string Path, string Key, string Use)[] Keys =
    [
        ("Interact", "semicolon", "M", "frapper un arbre"),
        ("Reset Camera", "z", "W", "remettre la caméra"),
        ("Map", "m", ",", "ouvrir la carte pour un trajet"),
        ("Quick Eat (First Food)", "shift+e", "Maj + E", "manger"),
        ("Quick Deploy/Store", "shift+v", "Maj + V", "sortir le chariot"),
        ("Quick Board", "shift+b", "Maj + B", "prendre et lâcher le chariot"),
        .. Enumerable.Range(0, 10).Select(i => ($"Action Bar {i}", $"{i}", $"{i}", "lancer une capacité")),
    ];

    // Réglages de neige encore allumés (jeu 1.1). Jamais touchés = allumés : c'est le défaut du jeu.
    // « Seasonal weather effects » sur Disabled coupe toute la neige, quoi que disent les deux autres (GlobalSnowStartup.cs du jeu).
    // Registre introuvable : rien n'est lu, donc rien n'est affirmé.
    public static IReadOnlyList<string> SnowOn(GameSettingsReport report)
    {
        GameSettingEntry? Find(string key) => report.Settings.FirstOrDefault(s => s.Key == GameSettingsCatalog.Prefix + key);
        if (!report.RegistryFound || Find("SeasonalWeatherEffects") is not { } weather || weather.Value == "Disabled")
        {
            return [];
        }
        return new[] { weather, Find("FallingSnow"), Find("SnowOnResources") }
            .OfType<GameSettingEntry>().Where(s => s.Value != "non").Select(s => s.Label).ToList();
    }

    public static IReadOnlyList<string> Problems(GameSettingsReport report)
    {
        var problems = new List<string>();
        foreach (var (action, path, key, use) in Keys)
        {
            var found = report.Keybinds.FirstOrDefault(k => k.Action == action);
            if (found is null || Same(found.PrimaryPath, path) || Same(found.SecondaryPath, path))
            {
                continue;
            }
            problems.Add($"raccourci « {action} » : {found.Primary} dans le jeu, {key} attendu par le bot ({use})");
        }
        if (report.Settings.FirstOrDefault(s => s.Label == "Retaliate when attacked") is { Value: "oui" })
        {
            problems.Add("« Retaliate when attacked » est coché : le personnage se bat au lieu de fuir");
        }
        // Dépôt au stash : le client n'ouvre la fenêtre du chariot et de la chèvre avec celle du sac que si ce réglage est coché.
        if (report.Settings.FirstOrDefault(s => s.Key == GameSettingsCatalog.Prefix + "AutoOpenStoragesInRange") is { Value: "non" })
        {
            problems.Add("« Open nearby deploy storage » est décoché : au stash, les fenêtres du chariot et de la chèvre ne s'ouvriront pas, rien n'en sortira");
        }
        return problems;
    }

    // Le bouton gauche seul lance « Move To Cursor » (et « Move On Map » sur la carte), et aucun autre raccourci : le clic ne peut que marcher
    // (PlayerActionController.cs du jeu). Registre ou touches illisibles : faux.
    public static bool LeftClickOnlyWalks(GameSettingsReport report)
    {
        static bool Left(GameKeybindEntry k) => Same(k.PrimaryPath, "leftbutton") || Same(k.SecondaryPath, "leftbutton");
        return report.RegistryFound && report.Keybinds.All(k => !k.OverridesUnreadable)
            && report.Keybinds.Any(k => k.Action == "Move To Cursor" && Left(k))
            && report.Keybinds.All(k => k.Action is "Move To Cursor" or "Move On Map" || !Left(k));
    }

    // « <Keyboard>/shift+<Keyboard>/e » et « /Keyboard/leftShift+/Keyboard/e » = « shift+e ».
    private static bool Same(string path, string wanted) =>
        string.Join('+', path.Split('+', StringSplitOptions.RemoveEmptyEntries).Select(p => p[(p.LastIndexOf('/') + 1)..].ToLowerInvariant())
            .Select(k => k.EndsWith("shift", StringComparison.Ordinal) ? "shift" : k)) == wanted;
}
