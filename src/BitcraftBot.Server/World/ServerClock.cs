namespace BitcraftBot.Server.World;

// v0.5.0 (D-116) : l'heure du serveur, vue du PC. Deux mesures tirées des heures que le SERVEUR écrit lui-même
// (dernière baisse d'endurance, début d'une recharge) :
// - l'écart PC − serveur : la plus petite différence vue entre l'heure de réception et l'heure écrite ;
// - le retard de lecture : ce que la dernière ligne reçue a de plus que cet écart.
// Pourquoi : (1) 181 appuis partis jusqu'à 1,2 s trop tôt (horloges différentes) ; (2) le 09/12, la lecture avait
// jusqu'à 8 minutes de retard sans que rien ne le dise : le bot croyait ses touches sans effet.
public sealed class ServerClock
{
    // Au-delà, ce que le bot lit n'est plus « maintenant » : aucune action.
    public static readonly TimeSpan MaxLag = TimeSpan.FromSeconds(3);

    // Mesures absurdes (ligne ancienne, horloge du PC fausse de plus de 5 min) : ignorées.
    private static readonly TimeSpan MaxOffset = TimeSpan.FromMinutes(5);

    private readonly object _lock = new();
    private double? _offsetMs;
    private double _lagMs;
    private DateTimeOffset _measuredAt;
    private int _samples;
    private long _lastStamp;
    private DateTimeOffset? _heardAt;

    // Silence maximal du serveur. Au repos, il envoie en continu les changements des tables de la région
    // (marché, chat, colonies, santé des ressources) : journaux des 08 au 13/12, 200 messages en 16 s au plus lent.
    // 45 s sans rien, c'est une liaison gelée ou une lecture bloquée, pas un serveur calme.
    public static readonly TimeSpan SilenceLimit = TimeSpan.FromSeconds(45);

    public int Samples
    {
        get
        {
            lock (_lock)
            {
                return _samples;
            }
        }
    }

    // Avance du PC sur le serveur (négative : le PC retarde). Zéro tant que rien n'est mesuré.
    public TimeSpan Offset
    {
        get
        {
            lock (_lock)
            {
                return TimeSpan.FromMilliseconds(_offsetMs ?? 0);
            }
        }
    }

    // Retard de la dernière ligne datée reçue.
    public TimeSpan Lag
    {
        get
        {
            lock (_lock)
            {
                return TimeSpan.FromMilliseconds(_lagMs);
            }
        }
    }

    // Une mesure vieille de plus de 30 s ne dit plus rien (personnage au repos : aucune heure nouvelle n'arrive).
    private static readonly TimeSpan MeasureValid = TimeSpan.FromSeconds(30);

    // En retard : dernière ligne datée trop vieille, ou serveur muet (rien reçu depuis SilenceLimit, ou jamais).
    // Un flux muet n'est jamais « à jour » : sans message, le retard mesuré ne dit plus rien.
    public bool IsLateAt(DateTimeOffset now)
    {
        lock (_lock)
        {
            if (_heardAt is not { } heard || now - heard > SilenceLimit)
            {
                return true;
            }
            return _lagMs > MaxLag.TotalMilliseconds && now - _measuredAt < MeasureValid;
        }
    }

    // Temps écoulé depuis le dernier message reçu (null : rien reçu depuis la connexion).
    public TimeSpan? SilenceAt(DateTimeOffset now)
    {
        lock (_lock)
        {
            return _heardAt is { } heard ? now - heard : null;
        }
    }

    // Un message (quel qu'il soit) vient d'arriver du serveur.
    public void Heard(DateTimeOffset at)
    {
        lock (_lock)
        {
            if (_heardAt is not { } heard || at > heard)
            {
                _heardAt = at;
            }
        }
    }

    // Heure du serveur correspondant à une heure du PC.
    public DateTimeOffset ToServer(DateTimeOffset pc) => pc - Offset;

    // Une ligne reçue en direct (jamais une réponse d'abonnement, qui contient des heures anciennes).
    // writtenMs : heure écrite par le serveur. Une heure déjà vue ou plus ancienne n'apprend rien.
    public void Observe(long writtenMs, DateTimeOffset receivedAt)
    {
        var diff = receivedAt.ToUnixTimeMilliseconds() - (double)writtenMs;
        Heard(receivedAt);
        lock (_lock)
        {
            if (writtenMs <= _lastStamp)
            {
                return;
            }
            // Première mesure : elle doit être plausible. Ensuite, un grand écart positif est un retard de lecture.
            if (_offsetMs is null ? Math.Abs(diff) > MaxOffset.TotalMilliseconds : diff < -MaxOffset.TotalMilliseconds)
            {
                return;
            }
            _lastStamp = writtenMs;
            _samples++;
            _offsetMs = _offsetMs is { } o ? Math.Min(o, diff) : diff;
            _lagMs = diff - _offsetMs.Value;
            _measuredAt = receivedAt;
        }
    }

    public void Reset()
    {
        lock (_lock)
        {
            _offsetMs = null;
            _lagMs = 0;
            _samples = 0;
            _lastStamp = 0;
            _heardAt = null;
        }
    }
}
