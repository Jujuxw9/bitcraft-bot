namespace BitcraftBot.Perception.Screen;

// v0.4.56 (P12, D-112) : quand arrêter le bot sur le voile du jeu.
// - Voile avec un mot reconnu (« Knocked Out », « Logged in elsewhere »…) : arrêt immédiat.
// - Voile sans mot reconnu : arrêt s'il est vu 2 fois de suite (un fondu au noir ne dure qu'un instant).
// Un seul arrêt par voile : le suivant attend que l'écran redevienne normal.
public sealed class VeilWatch
{
    private int _seen;
    private bool _halted;

    // Raison de l'arrêt (en français), ou null s'il ne faut pas arrêter maintenant.
    public string? Update(ScreenReading reading)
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
        _halted = true;
        return Reason(reading.VeilWord);
    }

    public static string Reason(string? word) => word switch
    {
        "knocked out" or "go home" or "get up" => "personnage mort (voile du jeu)",
        "logged in elsewhere" or "logout" => "compte connecté ailleurs (voile du jeu)",
        _ => "voile du jeu (mort ou connexion ailleurs)",
    };
}
