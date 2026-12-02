namespace BitcraftBot.Core.Overlay;

// Placement du panneau vertical du menu sur l'écran du jeu (chantier overlay, étape 3).
// Tout est en pixels indépendants de l'écran (DIP) : l'appelant convertit la zone du jeu avant.
public static class OverlayLayout
{
    // Marge entre le panneau et le bord de la zone de jeu.
    public const double EdgeMargin = 16;

    // Part de la hauteur gardée libre en haut (mini-carte, boussole) et en bas (barre d'action, pastille d'état).
    public const double TopFree = 0.10;
    public const double BottomFree = 0.14;

    // Hauteur maximale du panneau : la zone libre entre le haut et le bas.
    public static double MaxPanelHeight(double areaHeight) => Math.Max(0, areaHeight * (1 - TopFree - BottomFree));

    // Coin haut-gauche du panneau : bord choisi, centré en hauteur dans la zone libre.
    public static (double X, double Y) PanelOrigin(OverlayPosition position, double areaX, double areaY,
        double areaWidth, double areaHeight, double panelWidth, double panelHeight)
    {
        var x = position switch
        {
            OverlayPosition.Center => areaX + (areaWidth - panelWidth) / 2,
            OverlayPosition.Right => areaX + areaWidth - panelWidth - EdgeMargin,
            _ => areaX + EdgeMargin,
        };
        var top = areaY + areaHeight * TopFree;
        var free = MaxPanelHeight(areaHeight);
        var height = Math.Min(panelHeight, free);
        var y = top + (free - height) / 2;
        return (Math.Round(x), Math.Round(y));
    }

    // v0.4.44 (Julien, 02/12) : bulles à droite, juste sous la mini-carte et le nom de la région (« KELDAN (R18) »,
    // vers 34 % de la hauteur en 1920 × 1080), au lieu d'en haut au centre. Si le menu est à droite, elles passent
    // en haut à gauche.
    public const double ToastTop = 0.37;
    public const double ToastTopLeft = 0.03;

    public static (double X, double Y) ToastOrigin(OverlayPosition menuPosition, double areaX, double areaY,
        double areaWidth, double areaHeight, double toastWidth)
    {
        if (menuPosition == OverlayPosition.Right)
        {
            return (Math.Round(areaX + EdgeMargin), Math.Round(areaY + areaHeight * ToastTopLeft));
        }
        var x = areaX + areaWidth - toastWidth - EdgeMargin;
        x = Math.Max(areaX, Math.Min(x, areaX + areaWidth - toastWidth));
        return (Math.Round(x), Math.Round(areaY + areaHeight * ToastTop));
    }
}
