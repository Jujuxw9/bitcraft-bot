using BitcraftBot.Perception.Capture;

namespace BitcraftBot.Perception.Screen;

// v0.4.56 (P12, D-112) : voile plein écran du jeu. Le jeu pose un voile #1D1B22 à 80 % sur tout l'écran (interface
// comprise) quand le personnage est mort (« Knocked Out », « Go Home » / « Get Up ») ou que le compte est connecté
// ailleurs (« Logged in elsewhere », bouton « Logout »). Source : code du jeu (analyse du 06/12, resume-technique.md §12).
// Sous ce voile, chaque point vaut 0,8 × (29, 27, 34) + 0,2 × couleur d'origine : toutes ses couleurs restent entre
// 0,8 × voile et 0,8 × voile + 51.
public static class ScreenVeil
{
    public static readonly (byte R, byte G, byte B) Color = (0x1D, 0x1B, 0x22);
    public const double Opacity = 0.8;

    // Mots des écrans sous le voile (anglais, comme le jeu).
    // Ordre voulu : la mort et « ailleurs » d'abord ; « logout » (bouton commun à « Logged in elsewhere » et « Signed out ») en dernier.
    public static readonly string[] Words = ["player notification", "knocked out", "go home", "get up", "logged in elsewhere", "another location", "signed out", "failed to connect", "logout", "okay", "quit"];

    // Le jeu a lui-même quitté le serveur : inactivité, maintenance (« Signed out », « You were signed out », MainSceneController.cs) ou
    // liaison perdue (« Failed to connect », GameInitializer.cs). Son seul bouton (« Logout » ou « Ok ») ramène à l'écran de connexion.
    // « Quit » : seul bouton d'une annonce qui a déconnecté tout le monde (AdminBroadcast) et de « Update required ». Le jeu n'est plus relié.
    public static readonly string[] SignedOutWords = ["signed out", "failed to connect", "quit"];

    // Annonce du serveur, ou message d'erreur du jeu, sans déconnexion : le jeu attend son seul bouton « Okay ». Échap ne la ferme pas (elle
    // ouvrirait le menu Options en dessous : HotkeysActions.ProcessExit ne connaît pas ces voiles).
    public static bool IsAnnouncement(string? word) => word == "okay";

    // Mot du voile. Un texte libre (annonce) peut contenir « logout », « get updates », « signed out »… : avec un bouton « Okay », seuls les titres
    // sûrs comptent. « Player Notification » : message personnel des développeurs ou de la modération, pour Julien, jamais fermé par le bot.
    public static string? WordOf(string? text) =>
        GameScreenClassifier.FindWord(text, ["player notification", "knocked out", "logged in elsewhere", "another location"]) is { } sure ? sure
        : text is not null && System.Text.RegularExpressions.Regex.IsMatch(text, @"\bokay\b", System.Text.RegularExpressions.RegexOptions.IgnoreCase) ? "okay"
        : GameScreenClassifier.FindWord(text, Words);

    public static bool IsSignedOut(string? word) => word is not null && SignedOutWords.Contains(word);

    // Part des points qui doivent être dans la plage du voile (le reste : petits écarts, texte et boutons du voile).
    public const double MinShare = 0.95;

    // Vrai si presque tout l'écran est dans la plage du voile. La carte du monde (gris uni) est exclue.
    public static bool IsVeiled(Frame frame) => Share(frame) >= MinShare && !GameWindows.IsWorldMap(frame);

    // Part des points de l'écran dans la plage du voile (de 0 à 1), sur une grille de 40 × 24 points.
    public static double Share(Frame frame)
    {
        var hits = 0;
        var seen = 0;
        for (var row = 0; row < 24; row++)
        {
            var y = (int)((row + 0.5) * frame.Height / 24);
            for (var col = 0; col < 40; col++)
            {
                var x = (int)((col + 0.5) * frame.Width / 40);
                seen++;
                var i = (y * frame.Width + x) * 4;
                if (InRange(frame.Pixels[i + 2], Color.R) && InRange(frame.Pixels[i + 1], Color.G) && InRange(frame.Pixels[i], Color.B))
                {
                    hits++;
                }
            }
        }
        return seen == 0 ? 0 : hits / (double)seen;
    }

    // Une couleur sous le voile : entre 0,8 × voile (fond noir) et 0,8 × voile + 0,2 × 255 (fond blanc), ± 2 d'arrondi.
    private static bool InRange(byte value, byte veil)
    {
        var low = Opacity * veil - 2;
        var high = Opacity * veil + (1 - Opacity) * 255 + 2;
        return value >= low && value <= high;
    }
}
