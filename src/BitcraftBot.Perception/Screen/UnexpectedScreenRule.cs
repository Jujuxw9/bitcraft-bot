namespace BitcraftBot.Perception.Screen;

// Quand garder l'image d'un écran imprévu : une seule par nouvel écran (vu deux lectures de suite), au plus une toutes
// les 30 s et 40 par lancement du bot. Un seul fil s'en sert.
public sealed class UnexpectedScreenRule
{
    public static readonly TimeSpan MinInterval = TimeSpan.FromSeconds(30);
    public const int MaxPerSession = 40;

    private GameScreen? _previous;
    private byte[]? _lastPrint;
    private DateTime _lastKeptAt = DateTime.MinValue;
    private int _kept;

    // mapExpected, windowExpected : le bot vient d'ouvrir lui-même la carte ou les fenêtres de dépôt.
    public static bool IsUnexpected(ScreenReading reading, bool mapExpected, bool windowExpected) => reading.Screen switch
    {
        GameScreen.EnJeu or GameScreen.Accueil or GameScreen.Connexion or GameScreen.Chargement => false,
        GameScreen.Carte => !mapExpected,
        GameScreen.Couvert => !windowExpected,
        GameScreen.Appris => reading.Learned is not (ScreenCatalog.WelcomeCategory or "Connexion" or "Chargement"),
        _ => true,
    };

    // Écran normal revu : le prochain écran imprévu est un nouvel écran.
    public void BackToNormal()
    {
        _previous = null;
        _lastPrint = null;
    }

    public bool ShouldKeep(DateTime now, GameScreen screen, byte[] print)
    {
        var stable = _previous == screen;
        _previous = screen;
        if (!stable || _kept >= MaxPerSession || now - _lastKeptAt < MinInterval
            || (_lastPrint is { } last && ScreenCatalog.Similarity(last, print) >= ScreenCatalog.SameImage))
        {
            return false;
        }
        _lastPrint = print;
        _lastKeptAt = now;
        _kept++;
        return true;
    }
}
