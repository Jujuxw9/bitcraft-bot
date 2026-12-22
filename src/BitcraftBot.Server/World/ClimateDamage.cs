using System.Globalization;
using BitcraftBot.Server.Protocol;

namespace BitcraftBot.Server.World;

// Froid ou ennemi (22/12, jeu 1.1) : le serveur publie à part chaque perte de vie due au froid ou à la chaleur
// (code officiel 5ffe215, agents/environment_debuff_agent.rs : la vie baisse et l'événement part dans la même transaction,
// avec la baisse exacte). Table « événement » : seules les insertions arrivent, rien n'est gardé.
public static class ClimateDamage
{
    public const string Table = "environment_damage_event";

    // Même requête que le jeu (SubscriptionQueries.cs).
    public static string Query(ulong player) =>
        $"SELECT * FROM {Table} WHERE player_entity_id = {player.ToString(CultureInfo.InvariantCulture)}";

    // Vie perdue par ce personnage à cause du climat dans ce message.
    public static double Of(IEnumerable<TableChange> changes, ulong player) =>
        changes.Where(c => c.Table == Table).SelectMany(c => c.Inserts)
            .Where(r => r.U64("player_entity_id") == player)
            .Sum(r => r.F64("damage") is { } d && double.IsFinite(d) && d > 0 ? d : 0);
}

// Une baisse de vie est-elle expliquée EN ENTIER par le climat ? Le moindre doute répond non, et le bot fuit comme avant :
// table refusée ou muette, baisse plus grande que les dégâts récents du climat, lectures trop espacées, ou vie sous la moitié.
// Un par lecteur de la vie (gardes, trajet, récolte). Pas sûr entre fils.
public sealed class ClimateCredit
{
    // Arrondis du serveur.
    public const double Tolerance = 0.5;
    // Chaque dégât du climat est gardé ce temps au plus. Court exprès : le froid frappe chaque seconde, et ce que la
    // nourriture rend entre-temps ne doit pas s'accumuler et cacher un vrai coup.
    public static readonly TimeSpan Keep = TimeSpan.FromSeconds(1.5);
    // Lectures plus espacées : tout est oublié.
    public static readonly TimeSpan MaxGap = TimeSpan.FromSeconds(3);
    public const double MinHealthRatio = 0.5;

    // Dégâts pas encore utilisés, du plus vieux au plus récent.
    private readonly Queue<(DateTimeOffset At, double Damage)> _recent = new();
    private double? _total;
    private DateTimeOffset _read;

    // before : vie de référence (vide : première lecture). total : PlayerSnapshot.ClimateDamage.
    // À appeler à chaque lecture, même sans baisse.
    public bool Explains(double? before, double health, double total, double? maxHealth, DateTimeOffset now)
    {
        var gap = now - _read > MaxGap;
        _read = now;
        if (_total is not { } last || before is not { } reference || total < last || gap)
        {
            // Première lecture, lecteur reparti de zéro, ou trou dans les lectures : rien d'avant ne compte.
            _total = total;
            _recent.Clear();
            return false;
        }
        _total = total;
        if (total > last)
        {
            _recent.Enqueue((now, total - last));
        }
        while (_recent.TryPeek(out var old) && now - old.At > Keep)
        {
            _recent.Dequeue();
        }
        var drop = reference - health;
        if (drop <= 0)
        {
            return false;
        }
        var explained = _recent.Count > 0 && drop <= _recent.Sum(r => r.Damage) + Tolerance
            && health >= (maxHealth is > 0 ? maxHealth.Value : 100) * MinHealthRatio;
        if (!explained)
        {
            _recent.Clear();
            return false;
        }
        Use(drop);
        return true;
    }

    // Les plus vieux d'abord : un dégât ne sert qu'une fois.
    private void Use(double drop)
    {
        while (drop > 0 && _recent.TryDequeue(out var old))
        {
            if (old.Damage > drop)
            {
                var rest = _recent.ToArray();
                _recent.Clear();
                _recent.Enqueue((old.At, old.Damage - drop));
                foreach (var r in rest)
                {
                    _recent.Enqueue(r);
                }
                return;
            }
            drop -= old.Damage;
        }
    }
}
