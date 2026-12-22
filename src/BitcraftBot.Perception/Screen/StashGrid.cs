using BitcraftBot.Perception.Capture;

namespace BitcraftBot.Perception.Screen;

// Repas au stash (22/12) : cases d'objets de la fenêtre « SETTLEMENT STASH » (thème sombre, 1920 × 1080). Mesuré sur la capture de
// Julien du 21/12 (gardée hors de Git), relativement au cadre de la fenêtre, comme BagGrid : 16 colonnes × 4 rangées, case de
// 50 × 58 px, pas de 54 × 68 px, première case à (+24, +24). Deux rangées de cargo dessous, jamais visées.
// Ordre supposé : poche i = rangée i / 16, colonne i % 16. À VÉRIFIER en jeu ; toutes les cases pleines à l'écran sont comparées au
// serveur avant chaque clic, et un clic qui prend un autre objet arrête la reprise.
public static class StashGrid
{
    public const int Columns = 16;
    public const int ItemPockets = 64;
    public const int WindowWidth = 908;
    public const int WindowHeight = 478;
    public const int GridX = 24;
    public const int GridY = 24;

    // null si la fenêtre a la forme attendue ; sinon la raison (aucun clic ne doit partir).
    public static string? CheckLayout(OpenWindow stash, int itemPockets) =>
        stash.Kind != WindowKind.Fenetre || !stash.Dark || !stash.SizeMatches ? "fenêtre du stash pas vue en entier (cadre du thème sombre)"
        : itemPockets != ItemPockets ? $"stash de {itemPockets} cases d'objets au lieu de {ItemPockets}"
        : Math.Abs(stash.Area.Width - WindowWidth) > 2 || Math.Abs(stash.Area.Height - WindowHeight) > BagGrid.HeightTolerance
            ? $"fenêtre du stash de {stash.Area.Width} × {stash.Area.Height} px au lieu de {WindowWidth} × {WindowHeight}"
        : null;

    public static ScreenRect Cell(OpenWindow stash, int pocket) =>
        pocket is < 0 or >= ItemPockets
            ? throw new ArgumentOutOfRangeException(nameof(pocket))
            : new ScreenRect(stash.Area.X + GridX + pocket % Columns * BagGrid.PitchX, stash.Area.Y + GridY + pocket / Columns * BagGrid.PitchY,
                BagGrid.CellWidth, BagGrid.CellHeight);

    // Cases pleines à l'écran, dans l'ordre des poches.
    public static IReadOnlyList<bool> Occupancy(Frame frame, OpenWindow stash) =>
        Enumerable.Range(0, ItemPockets).Select(i => BagGrid.IsOccupied(frame, Cell(stash, i))).ToList();
}
