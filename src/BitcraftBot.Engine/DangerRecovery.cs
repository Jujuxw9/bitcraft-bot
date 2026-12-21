using BitcraftBot.Core.Logging;
using BitcraftBot.Server.World;

namespace BitcraftBot.Engine;

// Chantier 7 : point d'entrée unique du module danger pour une boucle (WoodCycleLoop, HarvestWoodLoop…), valable à toutes
// les étapes. Les gardes arrêtent l'étape en cours avec StopKind.Attaque dès qu'un ennemi me poursuit, est à portée d'attaque,
// que la vie baisse sans faim, ou que le personnage est à terre. La boucle attrape cet arrêt et appelle RecoverAsync :
//
//   catch (TaskStoppedException ex) when (DangerRecovery.Handles(ex.End))
//   {
//       if (await DangerRecovery.RecoverAsync(ctx, ex.End, Forest) is { } end) return end;   // arrêt du bot
//       // sinon : danger passé, reprendre l'étape (ou le cycle) ; Forest déplacé si besoin par DangerRecovery.MoveAway
//   }
//
// Les gestes viennent de ctx.Skills s'il implémente IDangerSkills (adaptateur de l'application) ; sinon le module ne peut
// pas fuir et la tâche s'arrête comme avant (« attaqué »).
public static class DangerRecovery
{
    // Mémoire partagée par toutes les tâches du bot : morts comptées (arrêt à 5) et coins dangereux (2 h).
    public static DeathCounter Deaths { get; private set; } = new();

    public static DangerZones Zones { get; private set; } = new();

    // Pour les tests : mémoire neuve.
    public static void ResetMemory()
    {
        Deaths = new DeathCounter();
        Zones = new DangerZones();
    }

    // Dernière fin de la gestion du danger (lieu du danger, mort ou non) : pour ZoneCircuit.NoteDanger.
    public static DangerOutcome? LastOutcome { get; private set; }

    public const string Flights = "fuites";
    public const string DeathsCounter = "morts";

    // Plus de fuites que cela pendant une tâche : le coin est trop dangereux, arrêt.
    public const int MaxFlightsPerTask = 10;

    public static bool Handles(TaskEnd end) => end.Kind == StopKind.Attaque;

    // Rend null si le danger est passé (reprendre), sinon la fin de la tâche (arrêt avec la raison).
    // hint : point à fuir si aucun ennemi n'est localisé (arbre en cours, ou position au moment du danger).
    public static async Task<TaskEnd?> RecoverAsync(TaskContext ctx, TaskEnd end, ServerPosition? hint = null)
    {
        if (ctx.Skills is not IDangerSkills skills)
        {
            ctx.Log(LogLevel.Alerte, "Danger : gestes de fuite pas branchés dans l'application : arrêt comme avant.");
            return end;
        }
        ctx.BeginStep("Danger : fuir");
        var handler = new DangerHandler(ctx.World, skills, new ContextLog(ctx), Deaths, Zones);
        var before = Deaths.Count;
        DangerOutcome outcome;
        try
        {
            outcome = await handler.HandleAsync(ctx.Token, hint).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (!ctx.Token.IsCancellationRequested)
        {
            ctx.FailStep("fuite arrêtée par un arrêt de sécurité");
            return TaskEnd.Halted("fuite arrêtée par un arrêt de sécurité");
        }
        LastOutcome = outcome;
        if (Deaths.Count > before)
        {
            ctx.Count(DeathsCounter, Deaths.Count - before);
        }
        ctx.Count(Flights);
        if (outcome.IsSafe && ctx.Counters.GetValueOrDefault(Flights) >= MaxFlightsPerTask)
        {
            outcome = outcome with { Result = DangerResult.Arret, Reason = $"{MaxFlightsPerTask} fuites dans la même tâche : coin trop dangereux" };
        }
        if (!outcome.IsSafe)
        {
            ctx.FailStep(outcome.Reason);
            return TaskEnd.Halted($"danger : {outcome.Reason}");
        }
        ctx.EndStep(outcome.Reason);
        // La vie a pu baisser pendant la fuite : sans cela, les gardes croiraient à une nouvelle attaque.
        ctx.ResetGuards();
        return null;
    }

    // Lieu de reprise : celui donné s'il est à plus de 40 cases de chaque coin dangereux, sinon la position actuelle
    // (le bot vient de fuir : il est déjà loin), sinon null (chercher ailleurs).
    public static ServerPosition? MoveAway(ServerPosition? wanted, PlayerSnapshot? now, DateTimeOffset at)
    {
        if (wanted is { } w && Zones.IsSafe(w, at))
        {
            return w;
        }
        return now?.Position is { } p && Zones.IsSafe(p, at) ? p : now?.Position;
    }

    // Un arbre est-il à éviter (ennemi agressif à 15 cases ou moins, ou coin dangereux de moins de 2 h à 40 cases) ?
    public static bool TreeAllowed(PlayerSnapshot? s, ServerPosition tree, DateTimeOffset now) =>
        DangerWatch.TreeIsSafe(s, tree) && Zones.IsSafe(tree, now);

    private sealed class ContextLog(TaskContext ctx) : IEngineLog
    {
        public void Write(LogLevel level, string message) => ctx.Log(level, message);
    }
}
