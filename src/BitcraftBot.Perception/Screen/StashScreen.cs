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

    // Essai du 22/12 (code du client, UIState.FocusInventory) : le jeu garde la liste des inventaires touchés ; les DEUX DERNIERS sont
    // en jaune, et tout transfert va vers celui des deux qui n'est pas la source. Règle unique pour le sac, le chariot et la chèvre :
    // le stash et la source sont jaunes, et aucune autre fenêtre. Le stash jaune ne suffit pas : après un clic sur son seul titre,
    // l'autre jaune peut être le sac, et le contenu du chariot irait dans le sac.
    public static bool StashFacing(IEnumerable<OpenWindow> windows, Func<string?, bool> source)
    {
        var list = windows.ToList();
        return Single(list, IsStash) is { Active: true } && Single(list, source) is { Active: true }
            && !list.Any(w => w.Kind == WindowKind.Fenetre && w.Active && !IsStash(w.Title) && !source(w.Title));
    }

    // Autre fenêtre qui touche ce bouton ou cette case (bandeau du titre compris) ; null si aucune : le clic tombe bien dans « owner ».
    // Une fenêtre neuve (la chèvre) s'ouvre souvent par-dessus une autre : le clic sur son titre la met devant.
    public static OpenWindow? Covering(ScreenRect target, OpenWindow owner, IEnumerable<OpenWindow> windows) =>
        windows.FirstOrDefault(o => o.Kind == WindowKind.Fenetre && o.Area != owner.Area
            // Un seul bord vu : sa vraie largeur est inconnue ; toucher la fenêtre suffit.
            && (o.SizeMatches ? Touch(WithBand(o.Area), target) : Touch(WithBand(o.Area), WithBand(owner.Area))));

    // La même chose, avec l'image : une fenêtre qui touche la cible ne gêne pas s'il est PROUVÉ que « owner » est dessus.
    public static OpenWindow? Covering(ScreenRect target, OpenWindow owner, IEnumerable<OpenWindow> windows, Func<IReadOnlyList<WindowFrames.Line>> lines) =>
        Covering(target, owner, windows) is not { } over ? null
        // Fenêtre claire : pas de bord repérable, donc jamais de preuve.
        : Covering(target, owner, windows.Where(w => !w.Dark)) is { } light ? light
        : IsInFront(target, owner, lines()) ? null : over;

    // « owner » est devant les autres à la hauteur de la cible : ses deux bords y sont entiers, et aucun bord d'une autre fenêtre n'est
    // vu entre eux. Une fenêtre posée dessus cacherait un bord, ou montrerait le sien. 110 px de plus vers le bas : le bandeau du titre
    // n'a pas de bord, ceux de la fenêtre commencent juste dessous.
    public static bool IsInFront(ScreenRect target, OpenWindow owner, IReadOnlyList<WindowFrames.Line> lines)
    {
        int left = owner.Area.X + 4, right = owner.Area.X + owner.Area.Width - 8;
        int top = target.Y, bottom = target.Y + target.Height;
        bool Whole(int x) => lines.Any(l => Math.Abs(l.X - x) <= 1 && l.Top <= top && l.Top + l.Length >= bottom);
        return owner.SizeMatches && Whole(left) && Whole(right)
            && !lines.Any(l => l.X > left + 1 && l.X < right - 1 && l.Top < bottom + 110 && l.Top + l.Length > top);
    }

    // Étiquette du bâtiment lue près de la souris (lecture de texte, tolérante aux espaces et à la casse).
    public static bool IsBuildingLabel(string? text) => Squash(text).Contains("SETTLEMENTSTASH", StringComparison.Ordinal);

    // Bouton « TRANSFER » parmi les lignes lues dans une fenêtre : le plus bas (les boutons sont en bas de la fenêtre).
    public static ScreenRect? Transfer(IEnumerable<(string Text, ScreenRect Box)> lines) =>
        lines.Where(l => Squash(l.Text).Contains("TRANSFER", StringComparison.Ordinal))
            .OrderByDescending(l => l.Box.Y)
            .Select(l => (ScreenRect?)l.Box)
            .FirstOrDefault();

    // Rejeu du 22/12 (fenêtres déplacées dans les vraies captures) : le sac posé SOUS le chariot laissait son bouton TRANSFER
    // dans la bande lue sous le chariot (40 px), et c'était le plus bas : le bot aurait cliqué le TRANSFER du SAC (nourriture
    // comprise). Désormais : seul un TRANSFER entièrement dans le cadre de la fenêtre compte.
    public static ScreenRect? TransferOf(OpenWindow window, IEnumerable<(string Text, ScreenRect Box)> lines) =>
        Transfer(lines.Where(l => Inside(l.Box, window.Area)));

    // Zone lue pour le bouton TRANSFER : moitié basse du cadre et 40 px de plus, coupée au bord de l'image.
    public static ScreenRect TransferZone(OpenWindow w, int frameWidth, int frameHeight) =>
        Clip(new ScreenRect(w.Area.X, w.Area.Y + w.Area.Height / 2, w.Area.Width, w.Area.Height / 2 + 40), frameWidth, frameHeight);

    // Bandeau du titre (110 px au-dessus du cadre), coupé au bord de l'image : on y lit « SETTLEMENT STASH » avant de cliquer.
    public static ScreenRect TitleBand(OpenWindow w, int frameWidth, int frameHeight) =>
        Clip(new ScreenRect(w.Area.X, w.Area.Y - 110, w.Area.Width, 110), frameWidth, frameHeight);

    // Autre fenêtre vue (titre lu ou non, morceau de cadre compris) qui touche celle-ci, bandeau du titre compris ; null si
    // aucune. Deux fenêtres qui se chevauchent : on ne sait pas laquelle est dessus, donc aucun clic dans celle-ci.
    // v0.5.16 (relecture) : repas repris au stash : raison de ne pas cliquer la case du stash (une fenêtre la touche : le sac posé
    // dessus ferait tomber le clic sur une case du sac). Null = clic permis.
    public static string? MealClickRefusal(OpenWindow stash, IEnumerable<OpenWindow> windows) =>
        Overlapping(stash, windows) is { } over ? $"une fenêtre (« {over.Title} ») touche le stash : aucun plat pris" : null;

    public static OpenWindow? Overlapping(OpenWindow window, IEnumerable<OpenWindow> windows) =>
        windows.FirstOrDefault(o => o.Kind == WindowKind.Fenetre && o.Area != window.Area && Touch(WithBand(o.Area), WithBand(window.Area)));

    // Ligne du titre du stash parmi les lignes lues dans le bandeau.
    public static ScreenRect? Title(IEnumerable<(string Text, ScreenRect Box)> lines) => Title(lines, IsStash);

    public static ScreenRect? Title(IEnumerable<(string Text, ScreenRect Box)> lines, Func<string?, bool> rule) =>
        lines.Where(l => rule(l.Text)).Select(l => (ScreenRect?)l.Box).FirstOrDefault();

    // Où cliquer un titre lu : son début (40 px), jamais le milieu. La lecture de texte peut coller au titre les quantités d'une
    // autre fenêtre à la même hauteur, et le milieu tomberait sur une case du sac (nourriture). Null : ce point est dans une autre
    // fenêtre, aucun clic. Fenêtre dont un seul bord est vu : elle peut être le sac, d'un côté ou de l'autre de ce bord (le sac est
    // sombre : une zone claire garde sa taille).
    public static ScreenRect? TitleClick(ScreenRect title, OpenWindow owner, IEnumerable<OpenWindow> windows)
    {
        var spot = new ScreenRect(title.X, title.Y, Math.Min(title.Width, 40), title.Height);
        const int bagWidth = 314;
        return windows.Any(o => o.Area != owner.Area && Touch(o.SizeMatches || !o.Dark ? o.Area
            : new ScreenRect(o.Area.X - bagWidth, o.Area.Y, o.Area.Width + 2 * bagWidth, o.Area.Height), spot)) ? null : spot;
    }

    // Fenêtre du dépôt à fermer et place de sa croix : le stash d'abord (fermé, il ferme les autres), puis les autres. Une croix sous
    // une autre fenêtre n'est jamais cliquée : le clic pourrait tomber sur une case du sac. Null : aucune croix libre.
    public static (OpenWindow Window, ScreenRect Cross)? NextToClose(IReadOnlyList<OpenWindow> windows) => NextToClose(windows, IsDepositWindow);

    // Même règle pour toute fenêtre choisie par « rule » (relance du cycle : fenêtre inconnue).
    public static (OpenWindow Window, ScreenRect Cross)? NextToClose(IReadOnlyList<OpenWindow> windows, Func<OpenWindow, bool> rule)
    {
        foreach (var w in windows.Where(rule).OrderByDescending(x => IsStash(x.Title)))
        {
            if (Cross(w, windows) is { } cross)
            {
                return (w, cross);
            }
        }
        return null;
    }

    // Fenêtre d'un véhicule (chariot, chèvre), autre que la source du geste, à fermer parce qu'elle gêne, et place de sa croix. blocked :
    // fenêtre dont le titre, le bouton ou la case est couvert (seulement une fenêtre qui la touche) ; null : la source n'est pas vue, elle
    // est peut-être entièrement dessous. Jamais le stash ni le sac : les fermer fermerait tout. Null : rien à fermer, ou croix couverte.
    public static (OpenWindow Window, ScreenRect Cross)? VehicleToClose(IReadOnlyList<OpenWindow> windows, Func<string?, bool> source, OpenWindow? blocked)
    {
        foreach (var w in windows.Where(w => IsDepositWindow(w) && !IsStash(w.Title) && !IsInventory(w.Title) && !source(w.Title)
            && (blocked is null || w.Area != blocked.Area && Touch(WithBand(w.Area), WithBand(blocked.Area)))))
        {
            if (Cross(w, windows) is { } cross)
            {
                return (w, cross);
            }
        }
        return null;
    }

    // Croix de la fenêtre ; null : sous une autre fenêtre.
    private static ScreenRect? Cross(OpenWindow w, IReadOnlyList<OpenWindow> windows)
    {
        var (x, y) = WindowFrames.CloseButton(w);
        return TitleClick(new ScreenRect(x - 2, y - 2, 4, 4), w, windows);
    }

    // Points à survoler pour trouver l'étiquette du stash, par rapport au pied du bâtiment (pixels, 1080p) : d'abord tout droit au-dessus,
    // puis un peu à gauche et à droite : un joueur, un véhicule ou un petit bâtiment devant ne cache pas toute la largeur.
    public static readonly IReadOnlyList<(int Side, int Lift)> HoverPoints =
        [.. new[] { 0, -90, 90 }.SelectMany(side => new[] { 60, 120, 180, 240, 30 }.Where(lift => side == 0 || lift is 60 or 120 or 180).Select(lift => (side, lift)))];

    // Une seule fenêtre qui répond à la règle, sinon null (zéro ou plusieurs : on ne devine pas).
    public static OpenWindow? Single(IEnumerable<OpenWindow> windows, Func<string?, bool> rule)
    {
        var found = windows.Where(w => w.Kind == WindowKind.Fenetre && rule(w.Title)).ToList();
        return found.Count == 1 ? found[0] : null;
    }

    private static ScreenRect WithBand(ScreenRect r) => new(r.X, r.Y - 110, r.Width, r.Height + 110);

    private static bool Touch(ScreenRect a, ScreenRect b) =>
        a.X < b.X + b.Width && b.X < a.X + a.Width && a.Y < b.Y + b.Height && b.Y < a.Y + a.Height;

    private static bool Inside(ScreenRect inner, ScreenRect outer) =>
        inner.X >= outer.X && inner.Y >= outer.Y && inner.X + inner.Width <= outer.X + outer.Width && inner.Y + inner.Height <= outer.Y + outer.Height;

    // Même coupe que le dépôt (MainWindow.ClipTo) : au moins 1 px, dans l'image.
    private static ScreenRect Clip(ScreenRect r, int width, int height)
    {
        var x = Math.Clamp(r.X, 0, width - 1);
        var y = Math.Clamp(r.Y, 0, height - 1);
        return new ScreenRect(x, y, Math.Max(1, Math.Min(r.X + r.Width, width) - x), Math.Max(1, Math.Min(r.Y + r.Height, height) - y));
    }

    private static bool Has(string? title, string word) => Squash(title).Contains(word, StringComparison.Ordinal);

    private static string Squash(string? text) =>
        new((text ?? "").ToUpperInvariant().Where(char.IsLetterOrDigit).ToArray());
}
