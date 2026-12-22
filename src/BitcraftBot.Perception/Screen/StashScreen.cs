using BitcraftBot.Perception.Capture;

namespace BitcraftBot.Perception.Screen;

// v0.5.11 (dépôt au Settlement Stash, captures de Julien du 21/12, gardées hors de Git) : règles pures pour reconnaître les
// fenêtres du dépôt par leur TITRE (jamais par des pixels figés : les captures n'ont pas toutes la même taille, et la fenêtre
// du chariot change de place).
// - « SETTLEMENT STASH » : la fenêtre du stash (au centre) ; grille d'objets, rangées de cargo « 0/10000 », SORT et TRANSFER.
// - « INVENTORY » : le sac (à gauche).
// - « <surnom> CART (I) » : le chariot (souvent à droite) ; la chèvre : titre avec « GOAT » (À VÉRIFIER en jeu).
// - Étiquette au survol du bâtiment : « Settlement Stash » (texte clair), contour vert.
public static class StashScreen
{
    public const string BuildingLabel = "Settlement Stash";

    public static bool IsStash(string? title) => Has(title, "STASH");

    public static bool IsInventory(string? title) => Has(title, "INVENTORY");

    public static bool IsCart(string? title) => Has(title, "CART");

    // À vérifier en jeu : titre exact de la fenêtre de la chèvre.
    public static bool IsGoat(string? title) => Has(title, "GOAT");

    // Fenêtres que le dépôt a le droit d'avoir ouvertes. Titre pas lu : non (la porte de l'écran reste fermée).
    public static bool IsDepositWindow(OpenWindow w) =>
        w.Kind == WindowKind.Fenetre && (IsStash(w.Title) || IsInventory(w.Title) || IsCart(w.Title) || IsGoat(w.Title));

    // Cycle (21/12, dépôt du sac) : Maj + clic depuis le sac va vers l'inventaire visé (cadre jaune). Sur la capture du 21/12,
    // sac et stash ont le cadre jaune, le chariot le cadre gris. Le stash doit donc être jaune, et ni le chariot ni la chèvre
    // (sinon la pile pourrait aller chez eux : À VÉRIFIER en jeu).
    public static bool BagTargetIsStash(IEnumerable<OpenWindow> windows)
    {
        var list = windows.ToList();
        return Single(list, IsStash) is { Active: true }
            && !list.Any(w => w.Kind == WindowKind.Fenetre && w.Active && (IsCart(w.Title) || IsGoat(w.Title)));
    }

    // Repas au stash (22/12) : un clic dans le stash va vers l'autre inventaire actif. Il faut donc le sac ET le stash en jaune, et
    // aucune autre fenêtre du dépôt.
    public static bool StashTargetIsBag(IEnumerable<OpenWindow> windows)
    {
        var list = windows.ToList();
        return BagTargetIsStash(list) && Single(list, IsInventory) is { Active: true };
    }

    // Étiquette du bâtiment lue près de la souris (lecture de texte, tolérante aux espaces et à la casse).
    public static bool IsBuildingLabel(string? text) => Squash(text).Contains("SETTLEMENTSTASH", StringComparison.Ordinal);

    // Bouton « TRANSFER » parmi les lignes lues dans une fenêtre : le plus bas (les boutons sont en bas de la fenêtre).
    public static ScreenRect? Transfer(IEnumerable<(string Text, ScreenRect Box)> lines) =>
        lines.Where(l => Squash(l.Text).Contains("TRANSFER", StringComparison.Ordinal))
            .OrderByDescending(l => l.Box.Y)
            .Select(l => (ScreenRect?)l.Box)
            .FirstOrDefault();

    // Ligne du titre du stash parmi les lignes lues dans le bandeau.
    public static ScreenRect? Title(IEnumerable<(string Text, ScreenRect Box)> lines) => Title(lines, IsStash);

    public static ScreenRect? Title(IEnumerable<(string Text, ScreenRect Box)> lines, Func<string?, bool> rule) =>
        lines.Where(l => rule(l.Text)).Select(l => (ScreenRect?)l.Box).FirstOrDefault();

    // Une seule fenêtre qui répond à la règle, sinon null (zéro ou plusieurs : on ne devine pas).
    public static OpenWindow? Single(IEnumerable<OpenWindow> windows, Func<string?, bool> rule)
    {
        var found = windows.Where(w => w.Kind == WindowKind.Fenetre && rule(w.Title)).ToList();
        return found.Count == 1 ? found[0] : null;
    }

    private static bool Has(string? title, string word) => Squash(title).Contains(word, StringComparison.Ordinal);

    private static string Squash(string? text) =>
        new((text ?? "").ToUpperInvariant().Where(char.IsLetterOrDigit).ToArray());
}
