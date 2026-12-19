using BitcraftBot.Server.World;

namespace BitcraftBot.Engine;

// v0.5.9 (E-005) : un autre joueur coupe-t-il le même arbre ? Sur la dernière minute, l'arbre perd plus de Ratio fois ce que
// le bot frappe (dégâts lus, coups datés), plus MarginHits coups de marge. Rapport et non différence : un écart connu entre
// dégâts lus et points perdus (×1,21 vu le 19/12) ne déclenche rien. Au repos (le bot ne frappe pas), une baisse de plus de
// MarginHits coups suffit. Règle pure.
public sealed class ContestWatch
{
    public static readonly TimeSpan Window = TimeSpan.FromMinutes(1);
    public const double Ratio = 2;
    public const int MarginHits = 3;

    private readonly Queue<(DateTimeOffset At, double Drop, double Ours)> _samples = new();
    private double? _lastHealth;
    private ExtractInfo? _lastHit;
    private double _hitDamage;

    public ContestWatch(double? health, ExtractInfo? lastHit)
    {
        _lastHealth = health;
        _lastHit = lastHit;
    }

    // Vrai = l'arbre baisse bien plus vite que les coups du bot : un autre joueur le coupe.
    public bool Note(DateTimeOffset now, double? health, ExtractInfo? hit, ulong tree)
    {
        var drop = health is { } h && _lastHealth is { } before && h < before ? before - h : 0;
        _lastHealth = health ?? _lastHealth;
        var ours = 0.0;
        if (hit is { } x && x.Target == tree && !Equals(x, _lastHit))
        {
            ours = x.Damage;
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
        if (_hitDamage <= 0)
        {
            return false;
        }
        var lost = _samples.Sum(s => s.Drop);
        var struck = _samples.Sum(s => s.Ours);
        return lost > Ratio * struck + MarginHits * _hitDamage;
    }

    public static string Reason => $"l'arbre perd bien plus de points que les coups du bot (plus de {Ratio:0} fois en {Window.TotalSeconds:0} s) : un autre joueur le coupe";
}
