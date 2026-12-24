using BitcraftBot.Perception.Capture;
using BitcraftBot.Perception.Ocr;

namespace BitcraftBot.Perception.Screen;

public enum StartupStep
{
    Attendre,
    CliquerAccueil,
    CliquerEntrer,
    Fini,
    Abandon,
}

// v0.5.2 (D-118, Q-028) : les deux clics de démarrage du jeu, quand c'est le bot qui l'a lancé.
// Règle pure : quoi faire maintenant, d'après l'écran lu. Connexion : au plus 2 clics, 8 s entre deux.
// Accueil (24/12) : au plus 6, 3 s entre deux ; le clic part plus tôt, le jeu peut ne pas l'écouter encore, et rien n'y est cliquable.
public sealed class StartupPlan(DateTime startedAt)
{
    public static readonly TimeSpan GiveUpAfter = TimeSpan.FromMinutes(5);
    private static readonly TimeSpan BetweenClicks = TimeSpan.FromSeconds(8);
    // L'écran a changé après le clic : il a donc marché, pas besoin d'attendre longtemps (v0.5.4).
    private static readonly TimeSpan AfterScreenChange = TimeSpan.FromSeconds(1);
    private static readonly TimeSpan BetweenWelcomeClicks = TimeSpan.FromSeconds(3);
    private const int MaxClicks = 2;
    private const int MaxWelcomeClicks = 6;

    private GameScreen? _seen;
    private DateTime _seenReading;
    private int _seenCount;
    private DateTime _clickedAt = DateTime.MinValue;
    private GameScreen? _clickedOn;
    private int _welcome;
    private int _enter;

    public string Why { get; private set; } = "";

    // reading : dernier écran lu ; readAt : heure de cette lecture ; inGame : personnage connecté d'après le serveur.
    public StartupStep Next(GameScreen? reading, DateTime readAt, bool inGame, DateTime now)
    {
        if (inGame || reading == GameScreen.EnJeu)
        {
            return StartupStep.Fini;
        }
        if (now - startedAt > GiveUpAfter)
        {
            return GiveUp($"pas encore en jeu après {GiveUpAfter.TotalMinutes:0} min");
        }
        if (reading != _seen)
        {
            (_seen, _seenCount) = (reading, 0);
        }
        if (readAt != _seenReading)
        {
            _seenReading = readAt;
            _seenCount++;
        }
        // Écran vu sur deux lectures de suite, et encore frais : pas pendant un fondu.
        if (_seenCount < 2 || now - readAt > TimeSpan.FromSeconds(3) || now - _clickedAt < (reading != _clickedOn ? AfterScreenChange : reading == GameScreen.Accueil ? BetweenWelcomeClicks : BetweenClicks))
        {
            return StartupStep.Attendre;
        }
        return reading switch
        {
            GameScreen.Accueil => _welcome < MaxWelcomeClicks ? StartupStep.CliquerAccueil : GiveUp("l'écran d'accueil ne réagit pas aux clics"),
            GameScreen.Connexion => _enter < MaxClicks ? StartupStep.CliquerEntrer : GiveUp("l'écran de connexion ne réagit pas aux clics"),
            _ => StartupStep.Attendre,
        };
    }

    // Un clic est parti : on laisse à l'écran le temps de changer.
    public void Clicked(StartupStep step, DateTime now)
    {
        _clickedAt = now;
        _clickedOn = step == StartupStep.CliquerAccueil ? GameScreen.Accueil : GameScreen.Connexion;
        _seenCount = 0;
        _ = step == StartupStep.CliquerAccueil ? _welcome++ : _enter++;
    }

    private StartupStep GiveUp(string why)
    {
        Why = why;
        return StartupStep.Abandon;
    }
}

// Place des deux clics (captures du 12/12, 1920 × 1080).
public static class StartupScreens
{
    // Accueil (« PRESS ANY BUTTON TO START ») : n'importe où. Ici rien n'est cliquable, même si l'écran suivant est déjà là.
    private static readonly ScreenRect WelcomeSpot = new(800, 300, 320, 240);

    // Bouton « ENTER BITCRAFT ». « LOG OUT » est 76 pixels plus bas : le mot est relu sur le bouton juste avant le clic.
    private static readonly ScreenRect EnterButton = new(200, 640, 380, 42);
    private static readonly ScreenRect EnterText = new(290, 644, 200, 34);

    public static ScreenRect WelcomeZone(int width, int height) => Scale(WelcomeSpot, width, height);

    public static ScreenRect EnterZone(int width, int height) => Scale(EnterButton, width, height);

    // v0.5.3 (Julien : « fais simple ») : le mot est lu sur un bouton clair, donc cliquable. Plus aucune attente de couleur :
    // au survol le bouton devient blanc, et doré seulement quand on appuie (la v0.5.2 attendait le doré).
    public static async Task<bool> EnterReadyAsync(OcrReader ocr, Frame frame) =>
        IsLight(frame, EnterZone(frame.Width, frame.Height))
        && IsEnterText(await ocr.ReadAsync(frame, Scale(EnterText, frame.Width, frame.Height), TextStyle.DarkText, 130));

    // v0.5.3 : l'accueil classé par Julien compte comme l'accueil. Seulement pour ce clic (exception à D-116 acceptée par Julien).
    public static GameScreen? ScreenOf(ScreenReading? reading) =>
        reading is { Screen: GameScreen.Appris, Learned: ScreenCatalog.WelcomeCategory } ? GameScreen.Accueil : reading?.Screen;

    public static bool IsEnterText(string text)
    {
        var letters = new string(text.ToUpperInvariant().Select(c => c switch { '1' => 'I', '8' => 'B', _ => c }).Where(char.IsLetter).ToArray());
        return letters.Contains("ENTER", StringComparison.Ordinal) && letters.Contains("CRAFT", StringComparison.Ordinal);
    }

    // Deux points du bouton, de part et d'autre du texte : clairs tous les deux (crème, blanc ou doré). Gris = le jeu charge.
    private static bool IsLight(Frame frame, ScreenRect button)
    {
        foreach (var part in new[] { 0.12, 0.88 })
        {
            var x = button.X + (int)(button.Width * part);
            var i = ((button.Y + button.Height / 2) * frame.Width + x) * 4;
            if (i < 0 || i + 2 >= frame.Pixels.Length || frame.Pixels[i + 2] < 195 || frame.Pixels[i + 1] < 165)
            {
                return false;
            }
        }
        return true;
    }

    private static ScreenRect Scale(ScreenRect r, int width, int height) =>
        new(r.X * width / 1920, r.Y * height / 1080, r.Width * width / 1920, r.Height * height / 1080);
}
