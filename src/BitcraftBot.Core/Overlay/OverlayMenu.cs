namespace BitcraftBot.Core.Overlay;

// v0.4.37 (D-091) : menu de l'overlay, commandé depuis le jeu par les touches F1 à F8.
// Chantier overlay du 01/12 (étape 2) : navigation verticale (F2 monte, F4 descend), six pages, entrées typées.
// F1 afficher / masquer · F2 précédent · F3 valider · F4 suivant · F5 retour · F6 changer la valeur (palier, taille…)
// F7 pause / reprise · F8 arrêt propre de l'action en cours.
// Ce modèle ne fait rien lui-même : il dit quelle commande lancer (OverlayCommand), la fenêtre du bot l'exécute.
public enum OverlayKey
{
    F1 = 1, F2, F3, F4, F5, F6, F7, F8,
}

public enum OverlayCommand
{
    None,
    HarvestWood,
    GoToTree,
    ToggleAutoEat,
    ToggleAutoResume,
    ToggleTravel,
    ToggleAbilities,
    CycleScale,
    CyclePosition,
    CycleOpacity,
    Pause,
    Stop,
}

// Genre d'une ligne : action (F3 lance), interrupteur (F3 bascule), choix à valeurs (F6 change), information (rien à faire).
public enum OverlayEntryKind
{
    Action,
    Toggle,
    Choice,
    Info,
}

public sealed record OverlayEntry(string Label, OverlayCommand Command, bool HasTier = false, string? Value = null,
    OverlayEntryKind Kind = OverlayEntryKind.Action);

public sealed record OverlayPage(string Title, IReadOnlyList<OverlayEntry> Entries, string Icon = "");

// Ligne affichée dans le panneau vertical : icône (niveau 1), texte, valeur à droite, sélection.
// v0.4.44 : Wrap = ligne d'information affichée en entier sur plusieurs lignes (Journal, Système), jamais coupée par « … ».
public sealed record OverlayRow(string Icon, string Label, string? Value, bool Selected, bool Wrap = false);

// Pastille de la barre des touches (ex. « F2 » + « ▲ »).
public sealed record KeyHint(string Key, string Label);

public sealed class OverlayMenu
{
    public const int MinTier = 1;
    public const int MaxTier = 10;
    public const string NoData = "Aucune donnée";

    private int _page;
    private int _selected;
    private bool _inPage;

    public OverlayMenu(int tier = 2)
    {
        Tier = Math.Clamp(tier, MinTier, MaxTier);
    }

    public bool Open { get; private set; }

    // v0.4.44 (Julien, 02/12) : palier le plus haut que la hache de la ceinture permet de couper (outil de niveau N = T1 à TN).
    // F6 ne propose pas plus haut. null = outils pas encore lus : tous les paliers.
    public int? MaxAllowedTier
    {
        get => _maxAllowed;
        set
        {
            _maxAllowed = value is { } v ? Math.Clamp(v, MinTier, MaxTier) : null;
            if (_maxAllowed is { } m && Tier > m)
            {
                Tier = m;
            }
        }
    }

    private int? _maxAllowed;

    // Palier visé par les tâches de bois (T2 par défaut : Julien farme le T2).
    public int Tier { get; private set; }

    // Réglages affichés (valeurs données par la fenêtre du bot).
    public bool AutoEat { get; set; }
    public bool AutoResume { get; set; }
    public bool Travel { get; set; }
    public bool Abilities { get; set; }

    // Réglages de l'overlay lui-même, en clair (« L », « Gauche », « 88 % »).
    public string ScaleText { get; set; } = "L";
    public string PositionText { get; set; } = "Gauche";
    public string OpacityText { get; set; } = "88 %";

    // Lignes des pages d'information, remplies par la fenêtre du bot (vide : « Aucune donnée »).
    public IReadOnlyList<string> JournalLines { get; set; } = [];
    public IReadOnlyList<string> SystemLines { get; set; } = [];

    public bool InPage => _inPage;

    public IReadOnlyList<OverlayPage> Pages =>
    [
        new("Tâches",
        [
            new("Récolter du bois", OverlayCommand.HarvestWood, HasTier: true, Value: $"T{Tier}"),
            new("Aller à l'arbre le plus proche", OverlayCommand.GoToTree, HasTier: true, Value: $"T{Tier}"),
        ], OverlayTheme.IconTasks),
        new("Réglages",
        [
            new("Repas auto", OverlayCommand.ToggleAutoEat, Value: AutoEat ? "oui" : "non", Kind: OverlayEntryKind.Toggle),
            new("Reprise des récoltes", OverlayCommand.ToggleAutoResume, Value: AutoResume ? "oui" : "non", Kind: OverlayEntryKind.Toggle),
            new("Déplacements", OverlayCommand.ToggleTravel, Value: Travel ? "oui" : "non", Kind: OverlayEntryKind.Toggle),
            new("Capacités auto", OverlayCommand.ToggleAbilities, Value: Abilities ? "oui" : "non", Kind: OverlayEntryKind.Toggle),
            new("Taille", OverlayCommand.CycleScale, Value: ScaleText, Kind: OverlayEntryKind.Choice),
            new("Position", OverlayCommand.CyclePosition, Value: PositionText, Kind: OverlayEntryKind.Choice),
            new("Opacité", OverlayCommand.CycleOpacity, Value: OpacityText, Kind: OverlayEntryKind.Choice),
        ], OverlayTheme.IconSettings),
        new("Journal", InfoEntries(JournalLines), OverlayTheme.IconJournal),
        new("Système", InfoEntries(SystemLines), OverlayTheme.IconSystem),
    ];

    private static List<OverlayEntry> InfoEntries(IReadOnlyList<string> lines) =>
        lines.Count == 0
            ? [new(NoData, OverlayCommand.None, Kind: OverlayEntryKind.Info)]
            : lines.Select(l => new OverlayEntry(l, OverlayCommand.None, Kind: OverlayEntryKind.Info)).ToList();

    public int PageIndex => _page;

    public int Selected => _selected;

    // Ce qui est montré en liste : les pages (niveau 1) ou les entrées de la page ouverte (niveau 2).
    public IReadOnlyList<string> Row()
    {
        var pages = Pages;
        if (!_inPage)
        {
            return pages.Select(p => p.Title).ToList();
        }
        return pages[_page].Entries.Select(e => e.Value is null ? e.Label : $"{e.Label} : {e.Value}").ToList();
    }

    // Lignes du panneau vertical (étape 3) : une par page au niveau 1, une par entrée au niveau 2.
    public IReadOnlyList<OverlayRow> Rows
    {
        get
        {
            var pages = Pages;
            var selected = Math.Clamp(_selected, 0, Math.Max(0, (_inPage ? pages[_page].Entries.Count : pages.Count) - 1));
            if (!_inPage)
            {
                return pages.Select((p, i) => new OverlayRow(p.Icon, p.Title, null, i == selected)).ToList();
            }
            return pages[_page].Entries.Select((e, i) => new OverlayRow("", e.Label, e.Value, i == selected, e.Kind == OverlayEntryKind.Info)).ToList();
        }
    }

    // Icône de chaque ligne du niveau 1 (une par page) ; vide au niveau 2.
    public IReadOnlyList<string> RowIcons => _inPage ? [] : Pages.Select(p => p.Icon).ToList();

    // Fil d'Ariane : « Menu » ou « Menu › Tâches ».
    public string Breadcrumb => _inPage ? $"Menu › {Pages[_page].Title}" : "Menu";

    // Rend la commande à exécuter (None si la touche ne fait que naviguer).
    public OverlayCommand Press(OverlayKey key)
    {
        // F7 et F8 marchent toujours, menu ouvert ou non.
        if (key == OverlayKey.F7)
        {
            return OverlayCommand.Pause;
        }
        if (key == OverlayKey.F8)
        {
            return OverlayCommand.Stop;
        }
        if (key == OverlayKey.F1)
        {
            Open = !Open;
            return OverlayCommand.None;
        }
        if (!Open)
        {
            return OverlayCommand.None;
        }
        // Les pages d'information changent de longueur : la ligne choisie est ramenée dans la liste.
        var count = Row().Count;
        _selected = Math.Clamp(_selected, 0, count - 1);
        switch (key)
        {
            case OverlayKey.F2:
                _selected = (_selected - 1 + count) % count;
                return OverlayCommand.None;
            case OverlayKey.F4:
                _selected = (_selected + 1) % count;
                return OverlayCommand.None;
            case OverlayKey.F5:
                if (_inPage)
                {
                    _inPage = false;
                    _selected = _page;
                }
                return OverlayCommand.None;
            case OverlayKey.F6:
                if (_inPage)
                {
                    var entry = Pages[_page].Entries[_selected];
                    if (entry.HasTier)
                    {
                        var top = _maxAllowed ?? MaxTier;
                        Tier = Tier >= top ? MinTier : Tier + 1;
                    }
                    else if (entry.Kind == OverlayEntryKind.Choice)
                    {
                        return entry.Command;
                    }
                }
                return OverlayCommand.None;
            case OverlayKey.F3:
                if (!_inPage)
                {
                    _page = _selected;
                    _inPage = true;
                    _selected = 0;
                    return OverlayCommand.None;
                }
                return Pages[_page].Entries[_selected].Command;
            default:
                return OverlayCommand.None;
        }
    }

    // Referme le menu (après le lancement d'une tâche : l'écran du jeu reste dégagé).
    public void Close() => Open = false;

    // Barre des touches (pastilles), selon le niveau et la ligne choisie.
    public IReadOnlyList<KeyHint> KeyHints
    {
        get
        {
            var hints = new List<KeyHint> { new("F2", "▲"), new("F4", "▼") };
            if (!_inPage)
            {
                hints.Add(new("F3", "Ouvrir"));
                hints.Add(new("F1", "Masquer"));
            }
            else
            {
                hints.Add(new("F3", "OK"));
                hints.Add(new("F5", "Retour"));
                var entries = Pages[_page].Entries;
                var current = entries[Math.Clamp(_selected, 0, entries.Count - 1)];
                if (current.HasTier || current.Kind == OverlayEntryKind.Choice)
                {
                    hints.Add(new("F6", "Changer"));
                }
            }
            hints.Add(new("F7", "Pause"));
            hints.Add(new("F8", "Stop"));
            return hints;
        }
    }

    // Rappel des touches en une ligne (la vue en pastilles utilise KeyHints).
    public string Help => string.Join("  ", KeyHints.Select(h => $"{h.Key} {h.Label}"));

    // Touche virtuelle Windows → touche du menu (VK_F1 = 0x70 … VK_F8 = 0x77).
    public static OverlayKey? FromVirtualKey(int vk) => vk is >= 0x70 and <= 0x77 ? (OverlayKey)(vk - 0x70 + 1) : null;

    // Scancode (écoute du clavier) des touches F1 à F8 : 0x3B à 0x42, non étendues.
    public static bool IsMenuScanCode(int scanCode, bool extended) => !extended && scanCode is >= 0x3B and <= 0x42;
}
