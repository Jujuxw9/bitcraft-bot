using BitcraftBot.Perception.Capture;
using BitcraftBot.Perception.Hud;

namespace BitcraftBot.Perception.Screen;

// Essai du 24/12 : la grande carte zoomée montre du terrain partout, le gris du fond ne suffit plus. Ses éléments fixes ne
// changent pas avec le zoom : bandeau bleu « Map Options » à droite, croix crème en haut à droite, barre sombre du bas
// (« Set destination / Zoom / Pan »). Les trois ensemble, sinon rien : une fenêtre du jeu a aussi un bandeau bleu.
// Couleurs mesurées sur deux captures du 24/12 (avant et après zoom), identiques à quelques unités près.
public static class WorldMapMarks
{
    // Part des points de chaque élément (bannière et barre : la souris peut en cacher quelques-uns).
    public const double MinShare = 0.85;

    // Points mesurés en 1920 × 1080, hors des textes.
    private static readonly (int X, int Y)[] Header =
        [.. from y in new[] { 402, 408, 434, 440 } from i in Enumerable.Range(0, 15) select (1625 + i * 18, y)];

    private static readonly (int X, int Y)[] Bar =
        [.. from y in new[] { 1002, 1042 } from i in Enumerable.Range(0, 29) select (680 + i * 20, y)];

    private static readonly (int X, int Y)[] Close =
        [(1874, 26), (1874, 66), (1854, 46), (1894, 46), (1864, 34), (1884, 34), (1864, 58), (1884, 58)];

    public static bool Seen(Frame frame) =>
        Share(frame, Close, IsCream) >= MinShare && Share(frame, Header, IsBlue) >= MinShare && Share(frame, Bar, IsDark) >= MinShare;

    private static double Share(Frame frame, (int X, int Y)[] points, Func<int, int, int, bool> test)
    {
        var hits = 0;
        foreach (var (px, py) in points)
        {
            var x = px * frame.Width / HudLayout.ReferenceWidth;
            var y = py * frame.Height / HudLayout.ReferenceHeight;
            var i = (y * frame.Width + x) * 4;
            if (test(frame.Pixels[i + 2], frame.Pixels[i + 1], frame.Pixels[i]))
            {
                hits++;
            }
        }
        return hits / (double)points.Length;
    }

    // Mesuré : (21 à 59, 86 à 97, 126 à 131).
    private static bool IsBlue(int r, int g, int b) => r <= 75 && g is >= 72 and <= 112 && b is >= 112 and <= 148;

    // Mesuré : (211 à 214, 202 à 205, 178 à 180) ; un peu plus clair si la souris est dessus.
    private static bool IsCream(int r, int g, int b) => r is >= 195 and <= 245 && g is >= 188 and <= 238 && b is >= 160 and <= 215 && r - b is >= 18 and <= 50;

    // Mesuré : (29 à 34, 27 à 33, 33 à 37) ; la neige derrière la barre, un peu transparente, l'éclaircit.
    private static bool IsDark(int r, int g, int b) => r <= 58 && g <= 58 && b <= 62 && b >= g;
}
