using BitcraftBot.Server.World;

namespace BitcraftBot.Engine;

// v0.5.9 (E-004) : faim lue sur le serveur, dans le moteur. Code officiel (analyse du 19/12) : la faim baisse seulement
// connecté (SatiationRegenRate, ~1 par minute vu aux journaux) ; à 0 c'est la famine (dégâts réguliers jusqu'au K.O.).
public enum HungerVerdict
{
    Inconnue,
    Assez,
    MangerAvant,
    Famine,
}

public static class HungerRule
{
    // Marge gardée en fin de coupe (minutes de faim).
    public const double MarginMinutes = 10;

    // Valeurs de départ, remplacées par les mesures (HungerMeter, rythme de coupe).
    public const double DefaultDropPerMinute = 1;
    public const double DefaultCutPointsPerMinute = 1000;

    // Avant de frapper un arbre de « treeHealth » points : la faim tient-elle toute la coupe, plus la marge ?
    // Le besoin est plafonné à 90 % de la faim maximale : un T4 peut demander plus qu'un ventre plein ; le repas automatique de
    // la fenêtre (faim < 30 %) mange de nouveau pendant la coupe (relecture du 19/12).
    // LeftMinutes / CutMinutes : pour l'arrêt avant la famine quand aucun repas n'est possible.
    public static (HungerVerdict Verdict, string Reason, double LeftMinutes, double CutMinutes) Check(PlayerSnapshot? s, double? treeHealth,
        double dropPerMinute, double cutPointsPerMinute)
    {
        if (s?.Satiation is not { } satiation)
        {
            return (HungerVerdict.Inconnue, "faim pas lue", double.PositiveInfinity, 0);
        }
        var drop = Math.Max(0.01, dropPerMinute);
        var cutMinutes = treeHealth is > 0 ? treeHealth.Value / Math.Max(1, cutPointsPerMinute) : 0;
        var leftMinutes = satiation / drop;
        if (satiation <= 0)
        {
            return (HungerVerdict.Famine, "faim à 0 : famine (la vie baisse jusqu'au K.O., même bot arrêté, tant que tu es connecté)", 0, cutMinutes);
        }
        var max = s.MaxSatiation is > 0 ? s.MaxSatiation.Value : 100;
        var need = Math.Min(cutMinutes + MarginMinutes, max * 0.9 / drop);
        return leftMinutes < need
            ? (HungerVerdict.MangerAvant, $"faim {satiation:0} : ~{leftMinutes:0} min avant la famine, coupe prévue ~{cutMinutes:0} min (+{MarginMinutes:0} de marge)", leftMinutes, cutMinutes)
            : (HungerVerdict.Assez, $"faim {satiation:0} : ~{leftMinutes:0} min, assez pour ~{cutMinutes:0} min de coupe", leftMinutes, cutMinutes);
    }
}

// Mesure de la baisse réelle de la faim (par minute), sur les lectures du serveur. Un repas (hausse) remet la mesure à zéro.
public sealed class HungerMeter
{
    public static readonly TimeSpan MinWindow = TimeSpan.FromMinutes(5);
    public const double MinRate = 0.2;
    public const double MaxRate = 5;

    private DateTimeOffset? _since;
    private double _from;
    private double _last;

    public double PerMinute { get; private set; } = HungerRule.DefaultDropPerMinute;

    public void Note(DateTimeOffset now, double? satiation)
    {
        if (satiation is not { } s)
        {
            return;
        }
        if (_since is null || s > _last + 0.5)
        {
            (_since, _from, _last) = (now, s, s);
            return;
        }
        _last = s;
        var minutes = (now - _since.Value).TotalMinutes;
        if (now - _since.Value >= MinWindow && _from - s > 0)
        {
            var rate = (_from - s) / minutes;
            if (rate is >= MinRate and <= MaxRate)
            {
                PerMinute = rate;
            }
        }
    }
}
