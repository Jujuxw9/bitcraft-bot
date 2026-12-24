using BitcraftBot.Server.World;

namespace BitcraftBot.Engine;

// Essai du 24/12 : juste après la prise du chariot, le serveur disait encore « marche » ; W et la visée partaient trop tôt et le
// tronçon ratait. Le personnage est-il arrêté ? Le serveur le dit (position = destination), ou bien sa position n'a plus changé
// pendant StaleAfter : la destination est alors celle d'une marche interrompue (prise du chariot), jamais effacée.
public sealed class StandWatch
{
    public static readonly TimeSpan StaleAfter = TimeSpan.FromSeconds(3);
    public static readonly TimeSpan Limit = TimeSpan.FromSeconds(8);

    private ServerPosition? _last;
    private DateTime _since;

    // Vrai si l'arrêt n'est prouvé que par la position immobile.
    public bool Stale { get; private set; }

    public bool Standing(DateTime now, ServerPosition? position, bool? walking)
    {
        Stale = false;
        if (position is not { } p)
        {
            _last = null;
            return false;
        }
        if (_last != p)
        {
            (_last, _since) = (p, now);
        }
        if (walking != true)
        {
            return true;
        }
        return Stale = now - _since >= StaleAfter;
    }
}
