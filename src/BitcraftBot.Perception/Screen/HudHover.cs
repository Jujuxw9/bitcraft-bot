namespace BitcraftBot.Perception.Screen;

// 26/12 (essai v0.5.30) : la souris de Julien, posée sur la mini-carte, affichait une bulle du jeu qui cachait un repère du HUD : le jeu
// était cru couvert par une fenêtre et plus aucun geste ne partait. Même risque (supposé, pas vu en jeu) sur les barres et les boutons du bas.
// Règle pure : la souris est-elle peut-être la cause ? Si oui, le bot l'écarte (aucun clic) au lieu d'attendre.
public static class HudHover
{
    // Place de repos, en proportion de l'écran : hors du HUD, et pas sur le personnage (centre).
    public const double RestX = 0.36;
    public const double RestY = 0.36;

    // fx, fy : souris en proportion de la zone du jeu. Fenêtre reconnue : c'est elle la cause, pas la souris.
    public static bool MayHideHud(ScreenReading? reading, IReadOnlyList<OpenWindow> windows, double fx, double fy) =>
        reading is { Screen: GameScreen.Couvert or GameScreen.InterfaceCachee }
        && windows.Count == 0
        && fx is >= 0 and < 1 && fy is >= 0 and < 1
        && HoverOutline.IsInterface(fx, fy);
}
