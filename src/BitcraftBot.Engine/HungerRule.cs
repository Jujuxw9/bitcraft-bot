using BitcraftBot.Core.Logging;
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

    // Fin de la nuit quand la faim est à 0 (ou va l'être) et qu'aucun repas n'est possible (règle de Julien : jamais manger au stash).
    public static TaskEnd FamineEnd(string reason) =>
        TaskEnd.Failed($"faim à 0 (ou bientôt) et repas impossible : {reason}. Mets de la nourriture en tête du sac ; "
            + "la famine continue de blesser tant que tu es connecté") with { Cause = StopCause.Famine };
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

// Simulateur 22/12 : la récolte mange avant et pendant la coupe, mais pas les attentes (repousse : jusqu'à 2 h, abri après une fuite,
// pauses) : la faim y tombait à 0 et le personnage finissait à terre. Repas demandé pendant l'attente quand la faim est basse.
public sealed class WaitMeal
{
    public const double Low = 20;
    // Repas raté : nouvel essai après ce temps, pas à chaque tour d'attente.
    public static readonly TimeSpan RetryAfter = TimeSpan.FromMinutes(5);

    private DateTimeOffset? _last;

    public bool IsDue(double? satiation, DateTimeOffset now) => satiation is <= Low && (_last is not { } l || now - l >= RetryAfter);

    // Un repas raté ne finit pas la tâche (la récolte qui suit juge la famine) ; un arrêt de sécurité, lui, passe. Sauf la famine :
    // tests corsés de la v0.5.27 (dangers dur 74010) : faim à 0 pendant une attente et plus de nourriture dans le sac, le bot
    // réessayait toutes les 5 min et le personnage mourait de faim 3 fois. Faim à 0 et échec qui dure (Lasting) : même arrêt que
    // pendant la coupe (HungerRule.FamineEnd), tout de suite.
    public async Task EatIfLowAsync(TaskContext ctx)
    {
        if (!IsDue(ctx.World.Snapshot?.Satiation, ctx.Now))
        {
            return;
        }
        _last = ctx.Now;
        ctx.Log(LogLevel.Info, $"Repas pendant l'attente : faim {ctx.World.Snapshot?.Satiation:0}.");
        var eat = await ctx.GestureAsync(ctx.Skills.EatAsync, HarvestWoodLoop.EatMax).ConfigureAwait(false);
        if (eat.Outcome == SkillOutcome.Halted)
        {
            throw new TaskStoppedException(TaskEnd.Halted(eat.Reason ?? "arrêt de sécurité pendant le repas"));
        }
        if (!eat.IsOk && eat.Lasting && ctx.World.Snapshot?.Satiation is <= 0)
        {
            ctx.Log(LogLevel.Alerte, $"Repas pendant l'attente raté ({eat.Reason}) avec la faim à 0 : arrêt avant que la famine mette le personnage à terre.");
            throw new TaskStoppedException(HungerRule.FamineEnd(eat.Reason ?? "repas impossible"));
        }
        if (!eat.IsOk)
        {
            ctx.Log(LogLevel.Alerte, $"Repas pendant l'attente raté ({eat.Reason}) : nouvel essai dans {RetryAfter.TotalMinutes:0} min.");
        }
    }
}
