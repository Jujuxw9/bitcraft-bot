using BitcraftBot.Perception.Capture;

namespace BitcraftBot.Perception.Screen;

// Cycle (21/12, dépôt du sac) : cases du sac dans la fenêtre « INVENTORY » (thème sombre, 1920 × 1080). Mesuré sur la capture
// de Julien du 21/12 (fenêtre du stash ouverte, gardée hors de Git), RELATIVEMENT au cadre de la fenêtre (WindowFrames : bords
// verticaux de 4 px ; Area = 314 px de large, haut du cadre sous le bandeau du titre) :
// - grille de 5 colonnes ; case de 50 × 58 px (bordure grise #646269 comprise), pas de 54 px en largeur et 68 px en hauteur ;
//   première case à (+24, +107) du coin du cadre ;
// - case de cargo (une seule, large) au-dessus de la grille, à (+105, +24), 104 × 64 px ;
// - sous la grille : SORT / TRANSFER puis deux rangées d'outils ; hauteur du cadre = 303 + 68 × rangées (643 px pour 5 rangées).
// Rang de la poche (serveur) → case : poche i = rangée i / 5, colonne i % 5, de gauche à droite puis de haut en bas.
// À VÉRIFIER en jeu : cet ordre (sur la capture, les 5 piles du sac occupent la première rangée : cohérent, pas prouvé) ;
// fenêtre plus haute (ou barre de défilement) avec plus de 25 cases : la hauteur du cadre est contrôlée, sinon refus.
// Case vide : dégradé gris uniforme sur chaque ligne (de #312E3D en haut à #63626A en bas) ; case pleine : icône, fond de
// couleur du rang, chiffre de la quantité.
public static class BagGrid
{
    public const int Columns = 5;
    public const int WindowWidth = 314;
    public const int GridX = 24;
    public const int GridY = 107;
    public const int PitchX = 54;
    public const int PitchY = 68;
    public const int CellWidth = 50;
    public const int CellHeight = 58;
    public const int CargoX = 105;
    public const int CargoY = 24;
    public const int CargoWidth = 104;
    public const int CargoHeight = 64;
    public const int FrameBase = 303;
    public const int HeightTolerance = 8;

    // Point « neutre » dans la fenêtre (corps vide entre la roue des réglages et la case de cargo) : la souris y est posée avant
    // de regarder les cases, pour qu'aucune case ne soit survolée (surbrillance, infobulle).
    public const int RestX = 80;
    public const int RestY = 60;

    public static int Rows(int itemPockets) => (Math.Max(0, itemPockets) + Columns - 1) / Columns;

    // Hauteur attendue du cadre pour ce nombre de cases d'objets.
    public static int ExpectedHeight(int itemPockets) => FrameBase + PitchY * Rows(itemPockets);

    // null si la fenêtre a la forme attendue ; sinon la raison (aucun clic ne doit partir).
    public static string? CheckLayout(OpenWindow inventory, int itemPockets)
    {
        if (inventory.Kind != WindowKind.Fenetre || !inventory.Dark || !inventory.SizeMatches)
        {
            return "fenêtre INVENTORY pas vue en entier (cadre du thème sombre)";
        }
        if (Math.Abs(inventory.Area.Width - WindowWidth) > 2)
        {
            return $"fenêtre INVENTORY de {inventory.Area.Width} px de large au lieu de {WindowWidth}";
        }
        if (itemPockets <= 0)
        {
            return "sac sans case d'objet sur le serveur";
        }
        var expected = ExpectedHeight(itemPockets);
        if (Math.Abs(inventory.Area.Height - expected) > HeightTolerance)
        {
            return $"fenêtre INVENTORY de {inventory.Area.Height} px de haut au lieu de {expected} pour {itemPockets} cases (grille pas reconnue)";
        }
        return null;
    }

    // Case de la poche d'objets « pocket », en pixels de l'image ; null hors de la grille.
    public static ScreenRect? Cell(OpenWindow inventory, int pocket, int itemPockets)
    {
        if (pocket < 0 || pocket >= itemPockets)
        {
            return null;
        }
        return new ScreenRect(inventory.Area.X + GridX + (pocket % Columns) * PitchX, inventory.Area.Y + GridY + (pocket / Columns) * PitchY,
            CellWidth, CellHeight);
    }

    // Case de cargo du sac (une seule poche de cargo prise en charge).
    public static ScreenRect CargoCell(OpenWindow inventory) =>
        new(inventory.Area.X + CargoX, inventory.Area.Y + CargoY, CargoWidth, CargoHeight);

    public static (int X, int Y) Rest(OpenWindow inventory) => (inventory.Area.X + RestX, inventory.Area.Y + RestY);

    // Vrai si une icône occupe la case : au moins 12 % des points de l'intérieur (6 px de marge) sortent du dégradé gris
    // d'une case vide (couleur ou écart à la ligne).
    public static bool IsOccupied(Frame frame, ScreenRect cell) => ForeignShare(frame, cell) >= 0.12;

    public static double ForeignShare(Frame frame, ScreenRect cell)
    {
        const int inset = 6;
        var x0 = Math.Max(0, cell.X + inset);
        var x1 = Math.Min(frame.Width, cell.X + cell.Width - inset);
        var y0 = Math.Max(0, cell.Y + inset);
        var y1 = Math.Min(frame.Height, cell.Y + cell.Height - inset);
        if (x1 <= x0 || y1 <= y0)
        {
            return 0;
        }
        var seen = 0;
        var foreign = 0;
        var row = new List<(int R, int G, int B)>();
        for (var y = y0; y < y1; y += 2)
        {
            row.Clear();
            for (var x = x0; x < x1; x += 2)
            {
                var i = (y * frame.Width + x) * 4;
                row.Add((frame.Pixels[i + 2], frame.Pixels[i + 1], frame.Pixels[i]));
            }
            var mid = row.Select(p => p.R + p.G + p.B).Order().ElementAt(row.Count / 2);
            foreach (var (r, g, b) in row)
            {
                seen++;
                var greyRamp = Math.Abs(r - g) <= 6 && b - r is >= 0 and <= 18;
                if (!greyRamp || Math.Abs(r + g + b - mid) > 30)
                {
                    foreign++;
                }
            }
        }
        return seen == 0 ? 0 : foreign / (double)seen;
    }

    // Cases pleines à l'écran, dans l'ordre des poches.
    public static IReadOnlyList<bool> Occupancy(Frame frame, OpenWindow inventory, int itemPockets) =>
        Enumerable.Range(0, itemPockets).Select(i => IsOccupied(frame, Cell(inventory, i, itemPockets)!.Value)).ToList();

    // Différences entre l'écran et le serveur (null côté serveur : poche verrouillée, pas comparée). Liste vide : accord.
    // « ignore » : case à ne pas comparer (aucune pour l'instant ; gardé pour une case survolée).
    public static IReadOnlyList<int> Mismatches(IReadOnlyList<bool> screen, IReadOnlyList<bool?> server, int? ignore = null)
    {
        var diff = new List<int>();
        for (var i = 0; i < Math.Max(screen.Count, server.Count); i++)
        {
            if (i == ignore)
            {
                continue;
            }
            if (i >= screen.Count || i >= server.Count)
            {
                diff.Add(i);
                continue;
            }
            if (server[i] is { } full && full != screen[i])
            {
                diff.Add(i);
            }
        }
        return diff;
    }
}
