namespace BitcraftBot.Core.Overlay;

// v0.4.37 (D-091) : menu de l'overlay, commandé depuis le jeu par les touches F1 à F8.
// Navigation horizontale (les touches F sont en ligne sur le clavier) :
// F1 afficher / masquer · F2 précédent · F3 valider · F4 suivant · F5 retour · F6 changer la valeur (palier)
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
    Pause,
    Stop,
}

public sealed record OverlayEntry(string Label, OverlayCommand Command, bool HasTier = false, string? Value = null);

public sealed record OverlayPage(string Title, IReadOnlyList<OverlayEntry> Entries);

public sealed class OverlayMenu
{
    public const int MinTier = 1;
    public const int MaxTier = 5;

    private int _page;
    private int _selected;
    private bool _inPage;

    public OverlayMenu(int tier = 2)
    {
        Tier = Math.Clamp(tier, MinTier, MaxTier);
    }

    public bool Open { get; private set; }

    // Palier visé par les tâches de bois (T2 par défaut : Julien farme le T2).
    public int Tier { get; private set; }

    // Réglages affichés (valeurs données par la fenêtre du bot).
    public bool AutoEat { get; set; }
    public bool AutoResume { get; set; }
    public bool Travel { get; set; }

    public bool InPage => _inPage;

    public IReadOnlyList<OverlayPage> Pages =>
    [
        new("Tâches",
        [
            new($"Récolter du bois · T{Tier}", OverlayCommand.HarvestWood, HasTier: true),
            new($"Aller à l'arbre T{Tier} le plus proche", OverlayCommand.GoToTree, HasTier: true),
        ]),
        new("Réglages",
        [
            new("Repas auto", OverlayCommand.ToggleAutoEat, Value: AutoEat ? "oui" : "non"),
            new("Reprise des récoltes", OverlayCommand.ToggleAutoResume, Value: AutoResume ? "oui" : "non"),
            new("Déplacements", OverlayCommand.ToggleTravel, Value: Travel ? "oui" : "non"),
        ]),
    ];

    public int PageIndex => _page;

    public int Selected => _selected;

    // Ce qui est montré en ligne : les pages (niveau 1) ou les entrées de la page ouverte (niveau 2).
    public IReadOnlyList<string> Row()
    {
        var pages = Pages;
        if (!_inPage)
        {
            return pages.Select(p => p.Title).ToList();
        }
        return pages[_page].Entries.Select(e => e.Value is null ? e.Label : $"{e.Label} : {e.Value}").ToList();
    }

    public string Breadcrumb => _inPage ? Pages[_page].Title : "Menu";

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
        var count = Row().Count;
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
                if (_inPage && Pages[_page].Entries[_selected].HasTier)
                {
                    Tier = Tier >= MaxTier ? MinTier : Tier + 1;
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

    // Rappel des touches, selon le niveau.
    public string Help => _inPage
        ? "F2 ◄  F4 ►  F3 valider  F5 retour  F6 palier  F7 pause  F8 stop"
        : "F2 ◄  F4 ►  F3 ouvrir  F1 masquer  F7 pause  F8 stop";

    // Touche virtuelle Windows → touche du menu (VK_F1 = 0x70 … VK_F8 = 0x77).
    public static OverlayKey? FromVirtualKey(int vk) => vk is >= 0x70 and <= 0x77 ? (OverlayKey)(vk - 0x70 + 1) : null;

    // Scancode (écoute du clavier) des touches F1 à F8 : 0x3B à 0x42, non étendues.
    public static bool IsMenuScanCode(int scanCode, bool extended) => !extended && scanCode is >= 0x3B and <= 0x42;
}
