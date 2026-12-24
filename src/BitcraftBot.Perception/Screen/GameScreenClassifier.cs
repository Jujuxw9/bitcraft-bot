using System.Text.RegularExpressions;
using BitcraftBot.Perception.Capture;
using BitcraftBot.Perception.Hud;
using BitcraftBot.Perception.Ocr;

namespace BitcraftBot.Perception.Screen;

// Écran du jeu reconnu sur une image (demande de Julien, v0.4.1) : le jeu passe par l'accueil (un clic),
// la connexion (bouton Login), le chargement, puis le jeu.
public enum GameScreen
{
    Inconnu,
    Accueil,
    Connexion,
    Chargement,
    EnJeu,
    // v0.4.56 (P12, D-112) : voile plein écran du jeu (mort ou compte connecté ailleurs) : aucune action, bot arrêté.
    Voile,
    // v0.5.0 (D-116) : états nommés. Aucun ne permet d'agir.
    Carte,
    // Boîte « oui / non » posée sur le voile (téléportation, ranger le véhicule, annuler une fabrication).
    Confirmation,
    Construction,
    // Le jeu est là mais cache ses barres (dialogue, cinématique, téléportation).
    InterfaceCachee,
    // HUD visible, mais en partie caché par une fenêtre du jeu ou un autre programme.
    Couvert,
    // Écran classé par Julien (nom dans ScreenReading.Learned).
    Appris,
}

// Indice : ce qui a permis de reconnaître l'écran (écrit dans le journal). Text : texte lu sur l'écran inconnu.
// VeilWord : mot du voile lu à l'écran (« knocked out », « logged in elsewhere »…), null s'il n'est pas lu.
public sealed record ScreenReading(GameScreen Screen, string Evidence, string? Text = null, string? VeilWord = null, string? Learned = null);

public static class GameScreens
{
    public static string French(GameScreen s) => s switch
    {
        GameScreen.Accueil => "écran d'accueil",
        GameScreen.Connexion => "écran de connexion",
        GameScreen.Chargement => "écran de chargement",
        GameScreen.EnJeu => "en jeu",
        GameScreen.Voile => "voile du jeu (mort ou connexion ailleurs)",
        GameScreen.Carte => "carte du monde",
        GameScreen.Confirmation => "confirmation demandée par le jeu",
        GameScreen.Construction => "mode construction",
        GameScreen.InterfaceCachee => "jeu sans ses barres (dialogue, téléportation…)",
        GameScreen.Couvert => "jeu couvert en partie par une fenêtre",
        GameScreen.Appris => "écran classé par Julien",
        _ => "écran inconnu",
    };
}

// v0.5.0 (D-116) : en 1920 × 1080, « en jeu » se prouve par les repères fixes du HUD (HudMarks), sans lire de texte.
// Sans eux, l'écran n'est JAMAIS « en jeu » : il a un autre nom, ou il est inconnu ; dans les deux cas, aucune action.
// Autre taille d'image (anciennes règles), du plus sûr au moins sûr :
// 1. En jeu : les coordonnées « N 8958, E 6747 » sous la mini-carte (lecture d'une petite zone, rapide).
// 2. Chargement : le mot « LOADING » en bas à gauche (vu le 2026-11-16, « Initializing player… »).
// 3. Sinon, lecture de tout l'écran et mots-clés : connexion (Enter BitCraft, Log out…), accueil (Press any button),
//    puis coordonnées dans le texte de tout l'écran. Mots vérifiés sur les captures de Julien du 2026-11-22.
//    Écran pas reconnu : « inconnu », avec le texte lu, pour corriger les mots-clés.
public sealed partial class GameScreenClassifier(OcrReader ocr, ScreenCatalog? catalog = null)
{
    // Zone du mot « LOADING » et de la ligne en dessous (capture du 2026-11-16, 1920 × 1080).
    public static readonly ScreenRect LoadingText = new(170, 882, 260, 50);

    public static readonly string[] LoadingWords = ["loading", "initializing", "connecting", "reconnecting"];

    // Connexion : vu le 2026-11-22 (compte déjà connu) : « WELCOME », « ENTER BITCRAFT », « LOG OUT »,
    // « ANNOUNCEMENTS », « HAVING TROUBLE? », « CHANGE YOUR EMAIL ». Les mots « login », « password »… restent
    // pour l'écran sans compte connu (pas encore vu, À vérifier).
    public static readonly string[] LoginWords =
        ["enter bitcraft", "log out", "having trouble", "change your email", "announcements", "login", "log in", "sign in", "password", "username"];

    // Accueil : « PRESS ANY BUTTON TO START » (vu le 2026-11-22).
    public static readonly string[] WelcomeWords = ["press any", "any button"];

    // Mots des boîtes de confirmation (vus sur les captures : « TELEPORT », « STORE DEPLOYABLE », « CANCEL PROJECT EARLY »).
    public static readonly string[] ConfirmWords = ["are you sure", "store deployable", "cancel project", "teleport", "cancel"];

    public static readonly string[] ConstructionWords = ["end construction"];

    public async Task<ScreenReading> ClassifyAsync(Frame frame)
    {
        if (HudMarks.Supports(frame))
        {
            return await ClassifyByMarksAsync(frame);
        }
        return await ClassifyByTextAsync(frame);
    }

    private async Task<ScreenReading> ClassifyByMarksAsync(Frame frame)
    {
        var hud = HudMarks.Read(frame);
        switch (hud.State)
        {
            case HudSight.Present:
                return new ScreenReading(GameScreen.EnJeu, hud.Evidence);
            case HudSight.PartlyHidden:
                return new ScreenReading(GameScreen.Couvert, hud.Evidence);
            case HudSight.Veiled:
                return ClassifyVeiled(await ReadBoxAsync(frame), hud.Evidence);
        }
        // Voile posé sur un écran sans barres (carte + « Teleport ? ») : la boîte dit ce que c'est.
        if (ScreenVeil.IsVeiled(frame) && await ReadBoxAsync(frame) is var boxText && FindWord(boxText, [.. ScreenVeil.Words, .. ConfirmWords]) is not null)
        {
            return ClassifyVeiled(boxText, "voile sombre sur tout l'écran");
        }
        // Éléments fixes de la carte tous vus : c'est elle, même si le terrain affiché ressemble à une fenêtre.
        if (WorldMapMarks.Seen(frame))
        {
            return new ScreenReading(GameScreen.Carte, "panneau, croix et barre de la carte");
        }
        if (WindowFrames.Detect(frame) is { Count: > 0 } frames)
        {
            return new ScreenReading(GameScreen.Couvert, $"{frames.Count} fenêtre(s) du jeu sur le HUD");
        }
        if (GameWindows.IsWorldMap(frame))
        {
            return new ScreenReading(GameScreen.Carte, "fond gris de la carte");
        }
        if (catalog?.Recognize(ScreenCatalog.Print(frame)) is { } known)
        {
            return new ScreenReading(GameScreen.Appris, $"semblable à {known.Share:P0} aux écrans classés", Learned: known.Category);
        }
        if (hud.EdgesVisible >= 2)
        {
            return new ScreenReading(GameScreen.InterfaceCachee, "boutons du HUD visibles, mais ni vie ni barre d'action");
        }
        var reading = await ClassifyByTextAsync(frame);
        // Sans les repères, des coordonnées ou la mini-carte disent seulement que le jeu est là, pas que l'on peut agir.
        return reading.Screen == GameScreen.EnJeu
            ? reading with { Screen = GameScreen.InterfaceCachee, Evidence = $"{reading.Evidence}, mais barres du HUD absentes" }
            : reading;
    }

    // Le texte d'une boîte est au-dessus du voile, au centre de l'écran : crème et lisible.
    private async Task<string> ReadBoxAsync(Frame frame)
    {
        var box = new ScreenRect(frame.Width / 2 - 270, frame.Height / 4, 540, frame.Height / 2);
        return $"{await ocr.ReadAsync(frame, box, TextStyle.BrightText, 180, scale: 2)} {await ocr.ReadAsync(frame, box, TextStyle.DarkText, 90, scale: 2)}";
    }

    // Voile prouvé par les repères assombris : mort, compte ailleurs, ou simple confirmation (séparé pour être testé).
    public static ScreenReading ClassifyVeiled(string text, string evidence)
    {
        if (FindWord(text, ScreenVeil.Words) is { } word)
        {
            return new ScreenReading(GameScreen.Voile, $"{evidence} et mot « {word} »", Compact(text), word);
        }
        return FindWord(text, ConfirmWords) is { } c
            ? new ScreenReading(GameScreen.Confirmation, $"{evidence} et mot « {c} »", Compact(text))
            : new ScreenReading(GameScreen.Voile, $"{evidence}, texte pas reconnu", Compact(text));
    }

    private async Task<ScreenReading> ClassifyByTextAsync(Frame frame)
    {
        // Zone étroite d'abord : la zone large attrape aussi la distance du repère (« 35m ») au milieu du texte.
        foreach (var zone in new[] { HudLayout.Coordinates, HudLayout.CoordinatesSearch })
        {
            var coordinates = await ocr.ReadAsync(frame, Scale(zone, frame), TextStyle.BrightText, 220, scale: 2);
            if (LooksLikeCoordinates(coordinates))
            {
                return new ScreenReading(GameScreen.EnJeu, $"coordonnées « {coordinates.Trim()} » sous la mini-carte");
            }
        }
        var loading = await ocr.ReadAsync(frame, Scale(LoadingText, frame), TextStyle.BrightText, 150, scale: 2);
        if (FindWord(loading, LoadingWords) is { } lw)
        {
            return new ScreenReading(GameScreen.Chargement, $"mot « {lw} » en bas à gauche");
        }
        // Personnage (goutte bleue) au centre de la mini-carte (v0.4.4) : les coordonnées sont parfois mal lues
        // (chasse, bandeaux, discussion), 20 « écran inconnu » en jeu le 23/11.
        // v0.4.57 (vérif de la ligne 13) : avant le voile. Une nuit sombre peut avoir 95 % de ses points dans la plage
        // du voile ; la goutte bleue, elle, n'est plus reconnue sous le voile (testé) : si on la voit, l'écran n'est pas voilé.
        if (MinimapCone.PlayerVisible(frame))
        {
            return new ScreenReading(GameScreen.EnJeu, "personnage au centre de la mini-carte");
        }
        // v0.4.56 (P12) : voile plein écran (mort, « Logged in elsewhere ») ; le texte du voile dit lequel.
        // Après les coordonnées et la goutte bleue : si l'une se lit, l'écran n'est pas voilé (une nuit sombre ne compte pas).
        if (ScreenVeil.IsVeiled(frame))
        {
            var veilText = await ocr.ReadAsync(frame, new ScreenRect(0, 0, frame.Width, frame.Height), TextStyle.BrightText, 200, scale: 1);
            return ClassifyVeil(veilText, ScreenVeil.Share(frame));
        }
        // Tout l'écran : texte clair, puis texte foncé (boutons clairs ?).
        var whole = new ScreenRect(0, 0, frame.Width, frame.Height);
        var bright = await ocr.ReadAsync(frame, whole, TextStyle.BrightText, 200, scale: 1);
        var dark = await ocr.ReadAsync(frame, whole, TextStyle.DarkText, 70, scale: 1);
        // Tout le texte sert à reconnaître l'écran ; seul le journal reçoit un extrait (avant : coupé à 300 caractères
        // AVANT la reconnaissance, les mots de la connexion tombaient dans la partie coupée).
        return ClassifyText($"{bright} {dark}");
    }

    // Reconnaissance par mots-clés du texte de tout l'écran (séparée pour être testée sans image).
    public static ScreenReading ClassifyText(string text)
    {
        var extract = Compact(text);
        if (FindWord(text, LoadingWords) is { } lw)
        {
            return new ScreenReading(GameScreen.Chargement, $"mot « {lw} »", extract);
        }
        if (FindWord(text, LoginWords) is { } li)
        {
            return new ScreenReading(GameScreen.Connexion, $"mot « {li} »", extract);
        }
        if (FindWord(text, WelcomeWords) is { } we)
        {
            return new ScreenReading(GameScreen.Accueil, $"mot « {we} »", extract);
        }
        if (FindWord(text, ConstructionWords) is { } cw)
        {
            return new ScreenReading(GameScreen.Construction, $"mot « {cw} »", extract);
        }
        // Coordonnées trouvées dans le texte de tout l'écran (la petite zone a pu être mal lue : bandeau
        // « ENTERING … » au-dessus, journal du 22/11 à 23:48:10).
        if (CoordinatesShape().Match(text) is { Success: true } c)
        {
            return new ScreenReading(GameScreen.EnJeu, $"coordonnées « {c.Value.Trim()} » dans le texte de l'écran", extract);
        }
        return new ScreenReading(GameScreen.Inconnu, string.IsNullOrWhiteSpace(text) ? "aucun texte lu" : "aucun mot connu", extract);
    }

    // Écran voilé : le mot du voile, s'il est lu, dit si c'est une mort ou une connexion ailleurs (séparé pour être testé).
    public static ScreenReading ClassifyVeil(string? text, double share)
    {
        var word = FindWord(text, ScreenVeil.Words);
        return new ScreenReading(GameScreen.Voile,
            word is null ? $"voile sombre sur {share:P0} de l'écran, texte pas reconnu" : $"voile sombre et mot « {word} »",
            Compact(text ?? ""), word);
    }

    // « N 8958, E 6747 », même mal lu (« N 0927, E 6707 », « N 8923r E 6713 ») : seule la présence compte ici.
    public static bool LooksLikeCoordinates(string? text) => text is not null && CoordinatesShape().IsMatch(text);

    [GeneratedRegex(@"\bN\s*-?\d[\d.,]{2,}.*?\bE\s*-?\d[\d\s]{2,}")]
    private static partial Regex CoordinatesShape();

    public static string? FindWord(string? text, IEnumerable<string> words)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return null;
        }
        // Début de mot obligatoire : « disconnecting » (annonces de l'écran de connexion) ne doit pas donner « connecting ».
        var normalized = " " + Spaces().Replace(text.ToLowerInvariant(), " ") + " ";
        return words.FirstOrDefault(w => Regex.IsMatch(normalized, @"(?<![\p{L}\p{N}])" + Regex.Escape(w), RegexOptions.CultureInvariant));
    }

    // Les zones sont mesurées en 1920 × 1080 : ramenées à la taille de l'image.
    public static ScreenRect Scale(ScreenRect r, Frame frame)
    {
        if (frame.Width == HudLayout.ReferenceWidth && frame.Height == HudLayout.ReferenceHeight)
        {
            return r;
        }
        var sx = frame.Width / (double)HudLayout.ReferenceWidth;
        var sy = frame.Height / (double)HudLayout.ReferenceHeight;
        return new ScreenRect((int)(r.X * sx), (int)(r.Y * sy), Math.Max(1, (int)(r.Width * sx)), Math.Max(1, (int)(r.Height * sy)));
    }

    private static string Compact(string text)
    {
        var t = Spaces().Replace(text, " ").Trim();
        return t.Length > 300 ? t[..300] + "…" : t;
    }

    [GeneratedRegex(@"\s+")]
    private static partial Regex Spaces();
}
