using BitcraftBot.Server.World;

namespace BitcraftBot.Engine;

// v0.5.9 (E-005) : un autre joueur coupe-t-il le même arbre ? Relecture du 19/12 : le serveur retire exactement les dégâts
// du coup, mais le bot ne lit que le dernier coup (une seule ligne, écrasée à chaque coup) : des coups du bot passent
// inaperçus, la baisse des points dépasse alors ce qu'il « voit » frapper. Pour ne jamais céder à tort, le bot ne juge que
// pendant qu'il NE frappe PAS (repos d'endurance, repas) : sur les Window dernières secondes, ni récolte en cours ni coup lu, et
// l'arbre perd plus de MarginHits coups → un autre joueur le coupe. Limite : un autre joueur n'est vu que pendant nos
// repos (sans risque : on continue alors de couper). Règle pure.
public sealed class ContestWatch
{
    public static readonly TimeSpan Window = TimeSpan.FromSeconds(20);
    public const int MarginHits = 3;
    // Après la fin de la récolte, les points du dernier coup peuvent arriver en retard : ignorés pendant ce temps.
    public static readonly TimeSpan Settle = TimeSpan.FromSeconds(5);

    private readonly Queue<(DateTimeOffset At, double Drop, bool Ours)> _samples = new();
    private double? _lastHealth;
    private ExtractInfo? _lastHit;
    private double _hitDamage;
    private DateTimeOffset? _idleSince;

    public ContestWatch(double? health, ExtractInfo? lastHit)
    {
        _lastHealth = health;
        _lastHit = lastHit;
        if (lastHit is { Damage: > 0 } h)
        {
            _hitDamage = h.Damage;
        }
    }

    // Vrai = l'arbre baisse alors que le bot ne frappe pas : un autre joueur le coupe.
    public bool Note(DateTimeOffset now, double? health, ExtractInfo? hit, ulong tree, bool extracting)
    {
        if (health is null)
        {
            // Arbre pas lu : la baisse accumulée pendant le trou n'est pas datée ; repartir de la santé relue.
            _samples.Clear();
            _lastHealth = null;
            return false;
        }
        var drop = _lastHealth is { } before && health < before ? before - health.Value : 0;
        _lastHealth = health;
        // Le personnage récolte (action serveur « Extract ») : ses coups non lus expliqueraient la baisse ; on ne juge pas.
        var ours = extracting;
        _idleSince = extracting ? null : _idleSince ?? now;
        if (_idleSince is { } idle && now - idle < Settle)
        {
            drop = 0;
        }
        if (hit is { } x && x.Target == tree && !Equals(x, _lastHit))
        {
            ours = true;
            if (x.Damage > 0)
            {
                _hitDamage = x.Damage;
            }
        }
        _lastHit = hit ?? _lastHit;
        _samples.Enqueue((now, drop, ours));
        while (_samples.Count > 0 && now - _samples.Peek().At > Window)
        {
            _samples.Dequeue();
        }
        // Fenêtre complète seulement (dès le premier relevé, une baisse due à nos derniers coups serait mal comptée).
        if (_hitDamage <= 0 || now - _samples.Peek().At < Window - TimeSpan.FromSeconds(1) || _samples.Any(s => s.Ours))
        {
            return false;
        }
        return _samples.Sum(s => s.Drop) > MarginHits * _hitDamage;
    }

    public static string Reason => $"l'arbre perd des points alors que le bot ne frappe pas (plus de {MarginHits} coups en {Window.TotalSeconds:0} s) : un autre joueur le coupe";
}
