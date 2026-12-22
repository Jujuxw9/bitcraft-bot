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
// table refusée ou muette, baisse plus grande que les dégâts du climat, lectures trop espacées, ou vie sous la moitié.
// Un par lecteur de la vie (gardes, trajet, récolte). Pas sûr entre fils.
public sealed class ClimateCredit
{
    // Arrondis du serveur.
    public const double Tolerance = 0.5;
    // Dégâts du climat gardés ce temps au plus : plus vieux, ils ne doivent pas cacher un vrai coup.
    public static readonly TimeSpan Keep = TimeSpan.FromSeconds(3);
    public const double MinHealthRatio = 0.5;

    private double? _used;
    private double _seen;
    private DateTimeOffset _since;
    private DateTimeOffset _read;

    // before : vie de référence (vide : première lecture). total : PlayerSnapshot.ClimateDamage.
    // À appeler à chaque lecture, même sans baisse.
    public bool Explains(double? before, double health, double total, double? maxHealth, DateTimeOffset now)
    {
        var gap = now - _read > Keep;
        _read = now;
        if (_used is not { } used || before is not { } reference || total < used || gap)
        {
            // Première lecture, lecteur reparti de zéro, ou trou dans les lectures : rien d'avant ne compte.
            (_used, _seen, _since) = (total, total, now);
            return false;
        }
        var drop = reference - health;
        if (total > _seen)
        {
            (_seen, _since) = (total, now);
        }
        var credit = total - used;
        if (drop <= 0)
        {
            if (now - _since > Keep)
            {
                _used = total;
            }
            return false;
        }
        var explained = credit > 0 && now - _since <= Keep && drop <= credit + Tolerance
            && health >= (maxHealth is > 0 ? maxHealth.Value : 100) * MinHealthRatio;
        _used = explained ? Math.Min(total, used + drop) : total;
        return explained;
    }
}
