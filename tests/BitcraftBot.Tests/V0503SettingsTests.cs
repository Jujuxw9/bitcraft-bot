using BitcraftBot.Perception.Screen;

namespace BitcraftBot.Tests;

// v0.5.3 : relevé de tous les réglages du jeu (registre simulé, jamais le vrai registre).
public class V0503SettingsTests
{
    private static GameSettingEntry Setting(GameSettingsReport r, string key) => r.Settings.Single(s => s.Key == key);

    private static GameKeybindEntry Bind(GameSettingsReport r, string action) => r.Keybinds.Single(k => k.Action == action);

    private static GameSettingsReport Report(Dictionary<string, string> values, bool azerty = false) =>
        GameSettingsInventory.Build(n => values.GetValueOrDefault(n), azerty);

    // JSON des touches changées : une entrée par binding {id, path}.
    private static string OverrideJson(params (string Id, string Path)[] items) =>
        "{\"bindings\":[" + string.Join(",", items.Select(i => $"{{\"action\":\"x\",\"id\":\"{i.Id}\",\"path\":\"{i.Path}\",\"interactions\":\"\",\"processors\":\"\"}}")) + "]}";

    private static GameKeyActionDef Action(string name) => GameKeybindCatalog.All.First(a => a.Name == name);

    [Fact]
    public void Chaque_type_est_lu_en_valeur_lisible()
    {
        var r = Report(new()
        {
            ["EarlyAccess:LockMinimap"] = "1",          // booléen
            ["EarlyAccess:MilitaryTime"] = "0",
            ["EarlyAccess:MaxFPS"] = "165",             // entier
            ["EarlyAccess:UIScale"] = "0.75",           // flottant
            ["EarlyAccess:Quality"] = "2",              // énumération
            ["EarlyAccess:ChatTextSize"] = "4",         // énumération à libellés propres
            ["EarlyAccess:MasterVolume"] = "35",        // volume
            ["EarlyAccess:Language"] = "fr",            // texte
            ["EarlyAccess:Resolution"] = "7",           // position dans la liste des résolutions
            ["EarlyAccess:DisplayMode"] = "1",
        });
        Assert.Equal("oui", Setting(r, "EarlyAccess:LockMinimap").Value);
        Assert.Equal("non", Setting(r, "EarlyAccess:MilitaryTime").Value);
        Assert.Equal("165", Setting(r, "EarlyAccess:MaxFPS").Value);
        Assert.Equal("0.75", Setting(r, "EarlyAccess:UIScale").Value);
        Assert.Equal("Ultra", Setting(r, "EarlyAccess:Quality").Value);
        Assert.Equal("Extra Extra Large", Setting(r, "EarlyAccess:ChatTextSize").Value);
        Assert.Equal("35", Setting(r, "EarlyAccess:MasterVolume").Value);
        Assert.Equal("fr", Setting(r, "EarlyAccess:Language").Value);
        Assert.Equal("position 7", Setting(r, "EarlyAccess:Resolution").Value);
        Assert.Equal("Borderless", Setting(r, "EarlyAccess:DisplayMode").Value);
        Assert.All(new[] { "LockMinimap", "MaxFPS", "UIScale", "Quality" }, k => Assert.False(Setting(r, "EarlyAccess:" + k).NeverChanged));
    }

    [Fact]
    public void Enumeration_hors_liste_et_valeur_illisible_ne_plantent_pas()
    {
        var r = Report(new() { ["EarlyAccess:Quality"] = "9", ["EarlyAccess:MaxFPS"] = "abc", ["EarlyAccess:LockMinimap"] = "x" });
        Assert.Equal("9 (hors liste)", Setting(r, "EarlyAccess:Quality").Value);
        Assert.True(Setting(r, "EarlyAccess:MaxFPS").Unreadable);
        Assert.StartsWith("illisible", Setting(r, "EarlyAccess:MaxFPS").Value);
        Assert.True(Setting(r, "EarlyAccess:LockMinimap").Unreadable);
    }

    [Fact]
    public void Cle_absente_donne_le_defaut_du_jeu()
    {
        var r = Report([]);
        var grass = Setting(r, "EarlyAccess:GrassDensity");
        Assert.True(grass.NeverChanged);
        Assert.True(grass.IsDefault);
        Assert.Equal("30", grass.Value);
        Assert.Equal("jamais changé, donc défaut du jeu", grass.Note);
        Assert.Equal("oui", Setting(r, "EarlyAccess:CameraObjectCollision").Value);
        Assert.Equal("0.66", Setting(r, "EarlyAccess:ShadowSoftness").Value);
        Assert.Equal("40", Setting(r, "EarlyAccess:EnemyVolume").Value);
        Assert.All(r.Settings, s => Assert.True(s.NeverChanged));
    }

    [Fact]
    public void Valeur_changee_est_signalee_changee()
    {
        var r = Report(new() { ["EarlyAccess:GrassDensity"] = "0", ["EarlyAccess:RetaliateWhenAttacked"] = "1" });
        Assert.False(Setting(r, "EarlyAccess:GrassDensity").IsDefault);
        Assert.Equal("changé", Setting(r, "EarlyAccess:GrassDensity").Note);
        Assert.True(Setting(r, "EarlyAccess:RetaliateWhenAttacked").IsDefault);
    }

    [Fact]
    public void Raccourci_par_defaut()
    {
        var r = Report([]);
        var inv = Bind(r, "Inventory");
        Assert.Equal("I", inv.Primary);
        Assert.Equal(GameSettingsInventory.NoKey, inv.Secondary);
        Assert.True(inv.NeverChanged);
        Assert.True(inv.IsDefault);
        Assert.Equal("Shift+Enter", Bind(r, "Chat (Expanded)").Primary);
        Assert.Equal("<Keyboard>/shift+<Keyboard>/enter", Bind(r, "Chat (Expanded)").PrimaryPath);
        Assert.Equal("Left Button", Bind(r, "Move To Cursor").Primary);
    }

    [Fact]
    public void Raccourci_remplace_primaire_et_secondaire()
    {
        var inv = Action("Inventory");
        var json = OverrideJson((inv.Bindings[3].Id, "<Keyboard>/k"), (inv.Bindings[7].Id, "<Keyboard>/f2"));
        var r = Report(new() { [GameSettingsInventory.OverridePrefix + inv.Id] = json });
        var e = Bind(r, "Inventory");
        Assert.Equal("K", e.Primary);
        Assert.Equal("F2", e.Secondary);
        Assert.Equal("I", e.PrimaryDefault);
        Assert.False(e.NeverChanged);
        Assert.False(e.IsDefault);
    }

    [Fact]
    public void Raccourci_avec_modificateur_remplace_modificateur_en_premier()
    {
        var inv = Action("Inventory");
        // Le jeu range le chemin réel du contrôle (« /Keyboard/leftShift »). Touche posée dans modifier1 et button.
        var json = OverrideJson((inv.Bindings[1].Id, "/Keyboard/leftShift"), (inv.Bindings[3].Id, "/Keyboard/k"));
        var e = Bind(Report(new() { [GameSettingsInventory.OverridePrefix + inv.Id] = json }), "Inventory");
        Assert.Equal("Left Shift+K", e.Primary);
    }

    [Fact]
    public void Raccourci_efface_par_le_joueur_donne_aucune_touche()
    {
        var inv = Action("Inventory");
        var json = OverrideJson((inv.Bindings[3].Id, ""));
        var e = Bind(Report(new() { [GameSettingsInventory.OverridePrefix + inv.Id] = json }), "Inventory");
        Assert.Equal(GameSettingsInventory.NoKey, e.Primary);
        Assert.Equal("", e.PrimaryPath);
        Assert.Equal("I", e.PrimaryDefault);
        Assert.False(e.IsDefault);
    }

    [Fact]
    public void Raccourci_efface_dans_un_composite_a_deux_touches()
    {
        var chat = Action("Chat (Expanded)");
        // Efface la touche Maj : il reste Entrée seule.
        var json = OverrideJson((chat.Bindings[1].Id, ""));
        var e = Bind(Report(new() { [GameSettingsInventory.OverridePrefix + chat.Id] = json }), "Chat (Expanded)");
        Assert.Equal("Enter", e.Primary);
    }

    [Fact]
    public void Action_sans_aucune_touche_par_defaut()
    {
        var e = Bind(Report([]), "Toggle Action Bar");
        Assert.Equal(GameSettingsInventory.NoKey, e.Primary);
        Assert.Equal(GameSettingsInventory.NoKey, e.Secondary);
        Assert.True(e.IsDefault);
        Assert.Equal(GameSettingsInventory.NoKey, Bind(Report([]), "Interact").Primary);
    }

    [Fact]
    public void Action_a_plusieurs_lignes_deplacement_et_camera()
    {
        var r = Report([]);
        Assert.Equal(4, r.Keybinds.Count(k => new[] { "Move Up", "Move Left", "Move Down", "Move Right" }.Contains(k.Action)));
        Assert.Equal("Up Arrow", Bind(r, "Camera Rotate Up").Primary);
        Assert.Equal("W", Bind(r, "Camera Rotate Up").Secondary);
        Assert.Equal("Right Arrow", Bind(r, "Camera Rotate Right").Primary);
        Assert.Equal(GameSettingsInventory.NoKey, Bind(r, "Move Up").Primary);
    }

    [Fact]
    public void Disposition_azerty_optionnelle()
    {
        Assert.Equal("Z", Bind(Report([]), "Reset Camera").Primary);
        Assert.Equal("W", Bind(Report([], azerty: true), "Reset Camera").Primary);
        Assert.Equal("Z", GameSettingsInventory.KeyLabel("<Keyboard>/z"));
        Assert.Equal(",", GameSettingsInventory.KeyLabel("<Keyboard>/m", azerty: true));
        Assert.Equal("Left Button", GameSettingsInventory.KeyLabel("<Mouse>/leftButton", azerty: true));
    }

    [Fact]
    public void Json_illisible_ne_plante_pas()
    {
        var inv = Action("Inventory");
        foreach (var bad in new[] { "pas du json {", "[1,2,3]", "{\"bindings\":42}", "{\"bindings\":[null,{\"id\":5}]}", "   ", "" })
        {
            var r = Report(new() { [GameSettingsInventory.OverridePrefix + inv.Id] = bad });
            var e = Bind(r, "Inventory");
            Assert.Equal("I", e.Primary);
            Assert.Equal(58, GameKeybindCatalog.All.Count);
        }
        Assert.True(Bind(Report(new() { [GameSettingsInventory.OverridePrefix + inv.Id] = "pas du json {" }), "Inventory").OverridesUnreadable);
        Assert.False(Bind(Report(new() { [GameSettingsInventory.OverridePrefix + inv.Id] = "{\"bindings\":[]}" }), "Inventory").OverridesUnreadable);
    }

    [Fact]
    public void Lecture_qui_plante_est_traitee_comme_cle_absente()
    {
        var r = GameSettingsInventory.Build(_ => throw new InvalidOperationException("registre fermé"));
        Assert.All(r.Settings, s => Assert.True(s.NeverChanged));
        Assert.All(r.Keybinds, k => Assert.True(k.IsDefault));
    }

    [Fact]
    public void Comparaison_de_deux_releves()
    {
        var inv = Action("Inventory");
        var before = Report(new() { ["EarlyAccess:GrassDensity"] = "100", ["EarlyAccess:MaxFPS"] = "60" });
        var after = Report(new()
        {
            ["EarlyAccess:GrassDensity"] = "0",
            ["EarlyAccess:MaxFPS"] = "60",
            ["EarlyAccess:LockMinimap"] = "1",
            [GameSettingsInventory.OverridePrefix + inv.Id] = OverrideJson((inv.Bindings[3].Id, "<Keyboard>/k")),
        });
        var changes = GameSettingsInventory.Compare(before, after);
        var grass = Assert.Single(changes, c => c.Name.EndsWith("Grass density"));
        Assert.Equal("100", grass.Before);
        Assert.Equal("0", grass.After);
        var map = Assert.Single(changes, c => c.Name.EndsWith("Lock minimap"));
        Assert.Equal("non", map.Before);   // défaut du jeu, pas encore changé
        Assert.Equal("oui", map.After);
        var key = Assert.Single(changes, c => c.Category == "Keybinds");
        Assert.Equal("Inventory (primaire)", key.Name);
        Assert.Equal("I", key.Before);
        Assert.Equal("K", key.After);
        Assert.DoesNotContain(changes, c => c.Name.EndsWith("Max FPS"));
        Assert.Empty(GameSettingsInventory.Compare(after, after));
    }

    [Fact]
    public void Liste_blanche_sans_jeton_ni_email()
    {
        var names = GameSettingsInventory.AllowedNames;
        Assert.NotEmpty(names);
        foreach (var bad in new[] { "Token", "Email", "AuthToken", "Discord" })
        {
            Assert.DoesNotContain(names, n => n.Contains(bad, StringComparison.OrdinalIgnoreCase));
        }
        Assert.DoesNotContain(GameSettingsCatalog.All, s => s.Key.Contains("Token", StringComparison.OrdinalIgnoreCase)
            || s.Key.Contains("Email", StringComparison.OrdinalIgnoreCase) || s.Key.Contains("AuthToken", StringComparison.OrdinalIgnoreCase)
            || s.Label.Contains("Token", StringComparison.OrdinalIgnoreCase));
        // Noms uniques : pas de réglage listé deux fois.
        Assert.Equal(names.Count, names.Distinct().Count());
    }

    [Fact]
    public void Seuls_les_noms_de_la_liste_blanche_sont_lus_et_les_secrets_ignores()
    {
        // Faux noms du registre : suffixes Unity, un jeton et un e-mail (le nom du jeton contient l'e-mail).
        var real = new[]
        {
            "EarlyAccess:LockMinimap_h1234567",
            "EarlyAccess:DiscordToken_h99",
            "EarlyAccess:https://exemple.test:julien@exemple.test:AuthToken_h42",
            "EarlyAccess:Email_h77",
            "Screenmanager Resolution Width_h182942802",
            "EarlyAccess:BindingOverrides_" + Action("Inventory").Id + "_h555",
            "EarlyAccess:LockMinimap_hABC", // suffixe qui n'est pas un nombre : ignoré
        };
        var resolved = GameSettingsInventory.ResolveNames(real);
        Assert.Equal(3, resolved.Count);
        Assert.Equal("EarlyAccess:LockMinimap_h1234567", resolved["EarlyAccess:LockMinimap"]);
        Assert.Equal("Screenmanager Resolution Width_h182942802", resolved["Screenmanager Resolution Width"]);
        Assert.DoesNotContain(resolved.Keys.Concat(resolved.Values), n => n.Contains("Token", StringComparison.OrdinalIgnoreCase) || n.Contains("Email", StringComparison.OrdinalIgnoreCase) || n.Contains('@'));
    }

    [Fact]
    public void Le_module_ne_demande_que_des_noms_de_la_liste_blanche()
    {
        var asked = new List<string>();
        GameSettingsInventory.Build(n => { asked.Add(n); return null; });
        var allowed = GameSettingsInventory.AllowedNames.ToHashSet();
        Assert.NotEmpty(asked);
        Assert.All(asked, n => Assert.Contains(n, allowed));
    }

    [Fact]
    public void Catalogues_complets_et_coherents()
    {
        var cats = GameSettingsCatalog.All.GroupBy(s => s.Category).ToDictionary(g => g.Key, g => g.Count());
        foreach (var c in new[] { "Gameplay", "Chat", "Controls", "Graphics", "Audio", "Map" })
        {
            Assert.True(cats.ContainsKey(c), c);
        }
        Assert.Equal(58, GameKeybindCatalog.All.Count);
        Assert.Equal(7, GameKeybindCatalog.All.Select(a => a.Category).Distinct().Count());
        // Identifiants d'actions et de bindings uniques (sinon un remplacement toucherait deux touches).
        var ids = GameKeybindCatalog.All.SelectMany(a => a.Bindings.Select(b => b.Id)).ToList();
        Assert.Equal(ids.Count, ids.Distinct().Count());
        Assert.All(GameKeybindCatalog.All, a => Assert.True(Guid.TryParse(a.Id, out _)));
        // Chaque option d'énumération a un défaut dans la liste.
        Assert.All(GameSettingsCatalog.All.Where(s => s.Type == GameSettingType.Enum), s =>
        {
            Assert.NotNull(s.Options);
            Assert.InRange(int.Parse(s.Default), 0, s.Options!.Length - 1);
        });
    }

    [Fact]
    public void Lignes_de_journal_sans_secret()
    {
        var lines = GameSettingsInventory.Lines(Report(new() { ["EarlyAccess:Language"] = "fr" }));
        Assert.Contains(lines, l => l.Contains("Language : fr"));
        Assert.Equal(GameSettingsCatalog.All.Count + GameSettingsInventory.Build(_ => null).Keybinds.Count, lines.Count);
        Assert.DoesNotContain(lines, l => l.Contains("Token", StringComparison.OrdinalIgnoreCase) || l.Contains('@'));
    }
}
