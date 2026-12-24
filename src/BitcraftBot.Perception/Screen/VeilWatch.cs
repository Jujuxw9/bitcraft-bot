namespace BitcraftBot.Perception.Screen;

// v0.4.56 (P12, D-112) : quand arrêter le bot sur le voile du jeu.
// - Voile avec un mot reconnu (« Knocked Out », « Logged in elsewhere »…) : arrêt immédiat.
// - Voile sans mot reconnu : arrêt s'il est vu 2 fois de suite (un fondu au noir ne dure qu'un instant).
// Un seul arrêt par voile : le suivant attend que l'écran redevienne normal.
// deathHandled : le cycle relève lui-même le personnage (« Get Up », Engine/DeathRule) : le voile de la mort n'arrête pas. « Logged in
// elsewhere » arrête toujours. Si le cycle s'arrête pendant ce voile (5e mort…), l'arrêt est posé à la lecture suivante.
public sealed class VeilWatch
{
    private int _seen;
    private bool _halted;

    // Raison de l'arrêt (en français), ou null s'il ne faut pas arrêter maintenant.
    // signedOutKnown : le serveur a dit le personnage déconnecté, ou la liaison est fermée : un voile dont le titre n'est pas (encore) lu n'est
    // pas jugé. Un « Logged in elsewhere » lu arrête toujours.
    public string? Update(ScreenReading reading, bool deathHandled = false, bool signedOutKnown = false)
    {
        if (reading.Screen != GameScreen.Voile)
        {
            _seen = 0;
            _halted = false;
            return null;
        }
        _seen++;
        if (_halted || (reading.VeilWord is null && _seen < 2))
        {
            return null;
        }
        if (deathHandled && reading.VeilWord is null or "knocked out" or "go home" or "get up" && !_halted)
        {
            return null;
        }
        if (signedOutKnown && Unread(reading.VeilWord))
        {
            return null;
        }
        // Annonce du serveur (« Okay ») : pas un arrêt de sécurité. L'écran n'est pas « en jeu », donc aucun geste ; la relance du cycle la ferme.
        if (ScreenVeil.IsAnnouncement(reading.VeilWord))
        {
            return null;
        }
        _halted = true;
        return Reason(reading.VeilWord);
    }

    // Titre du voile pas lu : rien, ou seulement le bouton « Logout », commun à deux voiles.
    private static bool Unread(string? word) => word is null or "logout";

    // Ce voile interdit-il toute reconnexion automatique ? Oui, sauf la mort relevée par le cycle, la déconnexion par le jeu, et un titre
    // pas lu alors que la déconnexion est déjà connue (rien n'est cliqué tant que le titre n'est pas lu).
    public static bool ForbidsReconnect(string? word, bool deathHandled, bool signedOutKnown) =>
        !ScreenVeil.IsSignedOut(word) && !ScreenVeil.IsAnnouncement(word)
        && !(deathHandled && (word is null or "knocked out" or "go home" or "get up"))
        && !(signedOutKnown && Unread(word));

    public static string Reason(string? word) => word switch
    {
        "signed out" or "failed to connect" or "quit" => "personnage déconnecté par le jeu (voile du jeu)",
        "knocked out" or "go home" or "get up" => "personnage mort (voile du jeu)",
        "player notification" => "message personnel des développeurs du jeu, à lire par Julien (voile du jeu)",
        "logged in elsewhere" or "another location" or "logout" => "compte connecté ailleurs (voile du jeu)",
        _ => "voile du jeu (mort ou connexion ailleurs)",
    };
}
