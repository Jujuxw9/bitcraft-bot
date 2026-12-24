namespace BitcraftBot.Perception.Screen;

// v0.5.27 (24/12 soir) : la touche de la grande carte est un INTERRUPTEUR. Avant, quatre endroits l'appuyaient chacun de son côté
// (ouverture, fermeture, touche à l'aveugle, carte oubliée) : deux touches sans preuve entre elles rouvraient la carte, ou la carte
// ouverte en retard n'était plus surveillée (grande série v0.5.26 : écran extrême 75005, 9 nuits sur 20 ; dur sans ennemis 74015).
// Maintenant un seul responsable : toute touche de la carte lui est annoncée, et il refuse une touche tant que l'effet de la précédente
// n'est pas vu (ou qu'elle n'est pas prouvée perdue). Il sait si la carte est ouverte, fermée ou inconnue, et si le bot l'a ouverte.
// Un seul objet par bot (fenêtre ou nuit simulée), jamais un par fermeture.
public sealed class MapKeyOwner
{
    // Une image peut dater un peu (lecture de l'écran en retard) : une vue contraire de moins de 6 s n'est pas encore une preuve.
    // En jeu l'image est neuve ; le simulateur extrême la fait dater jusqu'à 5 s.
    public static readonly TimeSpan Settle = TimeSpan.FromSeconds(6);

    // Touche sans effet vu pendant ce temps : perdue. Le jeu ralenti peut mettre plusieurs secondes à ouvrir ou fermer la carte :
    // jusqu'à 15 s dans le simulateur extrême, plus une image en retard (relecture du 24/12) ; en jeu, retard réel à vérifier.
    public static readonly TimeSpan KeyLostAfter = TimeSpan.FromSeconds(21);


    // Carte laissée ouverte par le bot : un essai de fermeture au plus toutes les 10 s.
    public static readonly TimeSpan BetweenStrayRounds = TimeSpan.FromSeconds(10);

    // La lecture de l'écran (son propre fil) et les gestes (fil de l'interface) l'appellent tous deux.
    private readonly object _gate = new();

    private DateTime _openSeenAt = DateTime.MinValue;
    private DateTime _closedSeenAt = DateTime.MinValue;
    private MapSight _lastClear = MapSight.Incertaine;
    private DateTime _lastClearAt = DateTime.MinValue;

    // Dernière touche partie (ou peut-être partie). From : état qu'elle devait quitter. EffectSeen : l'autre état vu depuis.
    // Une image prise avant la touche montre toujours From (l'état d'avant) : l'autre état vu après la touche est donc une vraie
    // preuve, pourvu que la touche soit partie plus de Settle après la dernière vue de cet autre état (WhyNot l'exige).
    private DateTime? _pressAt;
    private MapSight _pressFrom;
    private bool _pressBlind;
    private bool _effectSeen;
    private bool _clearSincePress;

    private DateTime _lastStrayRound = DateTime.MinValue;

    // Vrai si la carte vue ouverte vient d'une touche du bot (et pas de Julien ni d'autre chose).
    private bool _botOpened;

    public int Presses { get; private set; }

    public bool BotOpened
    {
        get
        {
            lock (_gate)
            {
                return _botOpened;
            }
        }
    }

    // Touche dont l'effet n'est pas encore vu, et pas encore jugée perdue.
    public bool Pending(DateTime now)
    {
        lock (_gate)
        {
            now = Utc(now);
            return _pressAt is { } at && !_effectSeen && now - at < KeyLostAfter;
        }
    }

    // Touche pour FERMER dont l'effet n'est pas encore vu : une image « fermée » n'est alors pas encore sûre.
    public bool ClosingPending(DateTime now)
    {
        lock (_gate)
        {
            now = Utc(now);
            return Pending(now) && _pressFrom == MapSight.Ouverte;
        }
    }

    // Toute lecture de l'écran (classement une fois par seconde, regards de l'ouverture et de la fermeture), à l'heure de l'image.
    public void Saw(MapSight sight, DateTime now)
    {
        lock (_gate)
        {
            now = Utc(now);
            if (sight == MapSight.Incertaine)
            {
                return;
            }
            var openBefore = _openSeenAt;
            // Une image plus ancienne qu'une autre déjà lue ne fait pas reculer les heures (relecture du 24/12).
            if (sight == MapSight.Ouverte)
            {
                _openSeenAt = now > _openSeenAt ? now : _openSeenAt;
            }
            else
            {
                _closedSeenAt = now > _closedSeenAt ? now : _closedSeenAt;
            }
            if (now >= _lastClearAt)
            {
                _lastClear = sight;
                _lastClearAt = now;
            }
            var pending = _pressAt is { } at && now >= at && !_effectSeen;
            if (_pressAt is { } at2 && now >= at2)
            {
                _clearSincePress = true;
            }
            if (pending && sight != _pressFrom)
            {
                // Effet vu : la touche a changé l'état.
                _effectSeen = true;
                _botOpened = sight == MapSight.Ouverte;
                return;
            }
            if (sight == MapSight.Ouverte && (pending || _pressAt is { } last && now - last < KeyLostAfter + Settle))
            {
                // Touche pour fermer pas encore vue (ou perdue), ou carte vue ouverte peu après une touche du bot (une touche à
                // l'aveugle sur une carte déjà fermée la rouvre) : c'est la carte du bot.
                _botOpened = true;
            }
            // Fermée vue bien après la dernière vue ouverte, aucune touche en attente : refermée pour de bon.
            if (sight == MapSight.Fermee && !pending && now - openBefore >= Settle)
            {
                _botOpened = false;
            }
        }
    }

    // Raison de ne pas appuyer maintenant pour quitter l'état from (Ouverte = fermer, Fermee = ouvrir) ; current : regard tout neuf.
    public string? WhyNot(MapSight from, MapSight current, DateTime now)
    {
        lock (_gate)
        {
            now = Utc(now);
            Saw(current, now);
            if (_pressAt is { } at && !_effectSeen)
            {
                if (now - at < KeyLostAfter)
                {
                    return $"touche de la carte d'il y a {(now - at).TotalSeconds:0} s, effet pas encore vu";
                }
                if (!_clearSincePress)
                {
                    return "touche de la carte sans effet vu, écran jamais lu depuis";
                }
            }
            if (current != from)
            {
                return current == MapSight.Incertaine ? "écran pas reconnu" : $"carte vue {French(current)}";
            }
            var contrary = from == MapSight.Ouverte ? _closedSeenAt : _openSeenAt;
            if (now - contrary < Settle)
            {
                return $"carte vue {French(Opposite(from))} il y a moins de {Settle.TotalSeconds:0} s (image en retard ?)";
            }
            return null;
        }
    }

    // Touche à l'aveugle (écran lu « jeu sans ses barres ») : seulement si le bot a vu la carte ouverte en dernier.
    public string? WhyNotBlind(DateTime now)
    {
        lock (_gate)
        {
            now = Utc(now);
            if (_pressAt is { } at && !_effectSeen && (now - at < KeyLostAfter || _pressBlind && !_clearSincePress))
            {
                // Jamais deux touches à l'aveugle de suite : un écran resté « sans barres » ne prouve pas que la première n'a rien fait
                // (écran dur 74008 : elle avait fermé la carte, un dialogue cachait les barres, la seconde l'a rouverte).
                return _pressBlind ? "touche à l'aveugle déjà partie, effet pas encore vu" : "touche de la carte en attente de son effet";
            }
            if (_lastClear != MapSight.Ouverte)
            {
                return "carte pas vue ouverte en dernier";
            }
            return now - _closedSeenAt < Settle ? $"carte vue fermée il y a moins de {Settle.TotalSeconds:0} s" : null;
        }
    }

    // La touche est partie, ou a pu partir (geste interrompu) : à annoncer à chaque fois, même si le jeu l'avale.
    public void Pressed(MapSight from, DateTime now, bool blind = false)
    {
        lock (_gate)
        {
            now = Utc(now);
            _pressAt = now;
            _pressFrom = from;
            _pressBlind = blind;
            _effectSeen = false;
            _clearSincePress = false;
            Presses++;
        }
    }

    // Carte laissée ouverte par une touche du bot et vue à l'écran, bot pas en train de s'en servir : à refermer maintenant.
    // Jamais une carte ouverte par Julien : tout geste de sa part depuis la dernière touche du bot rend la main.
    public bool ShouldCloseStray(DateTime now, DateTime lastJulienInput, MapSight current, bool inUse)
    {
        lock (_gate)
        {
            now = Utc(now);
            lastJulienInput = Utc(lastJulienInput);
            Saw(current, now);
            if (inUse || current != MapSight.Ouverte || !_botOpened || _pressAt is not { } last || lastJulienInput > last
                || now - _lastStrayRound < BetweenStrayRounds || WhyNot(MapSight.Ouverte, current, now) is not null)
            {
                return false;
            }
            _lastStrayRound = now;
            return true;
        }
    }

    // Heures comparées en UTC : le passage à l'heure d'hiver ne date jamais une touche « dans le futur » (relecture du 24/12).
    private static DateTime Utc(DateTime t) => t == DateTime.MinValue || t == DateTime.MaxValue ? t : t.Kind == DateTimeKind.Utc ? t : t.ToUniversalTime();

    private static MapSight Opposite(MapSight s) => s == MapSight.Ouverte ? MapSight.Fermee : MapSight.Ouverte;

    private static string French(MapSight s) => s == MapSight.Ouverte ? "ouverte" : "fermée";
}
