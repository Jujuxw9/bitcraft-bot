using BitcraftBot.Server.World;

namespace BitcraftBot.Engine;

// 24/12 (D-143) : le compte joue ailleurs. Le jeu de ce PC est fermé, à l'accueil ou à l'écran de connexion, et pourtant le serveur montre le
// personnage en jeu ET qui se déplace : quelqu'un (Julien) joue sur une autre machine. Le bot abandonne pour de bon, il ne dispute pas le compte.
// Un personnage en jeu mais immobile ne prouve rien (déconnexion pas encore traitée par le serveur) : aucun clic, on attend.
public sealed class ElsewhereWatch
{
    // Le temps que le serveur traite la déconnexion et les derniers pas.
    public static readonly TimeSpan Settle = TimeSpan.FromSeconds(10);
    // En petites cases du serveur.
    public const double MinMove = 3;

    private DateTimeOffset? _since;
    private ServerPosition? _from;

    // gameOut : jeu fermé, ou à l'accueil / à l'écran de connexion. signedIn : lecteur sain et personnage connecté.
    public bool Update(bool gameOut, bool signedIn, ServerPosition? at, DateTimeOffset now)
    {
        if (!gameOut || !signedIn)
        {
            _since = null;
            _from = null;
            return false;
        }
        _since ??= now;
        if (now - _since < Settle || at is not { } p)
        {
            return false;
        }
        if (_from is not { } from)
        {
            _from = p;
            return false;
        }
        return p.DistanceTo(from) >= MinMove;
    }
}
