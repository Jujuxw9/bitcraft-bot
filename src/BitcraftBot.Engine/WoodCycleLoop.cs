using BitcraftBot.Core.Logging;
using BitcraftBot.Server.World;

namespace BitcraftBot.Engine;

// v0.5.11 : le cycle complet, sans fin dans la limite de 8 h par jour.
// Sortir le chariot et la chèvre, couper (HarvestWoodLoop) jusqu'au chariot ou au sac plein, aller à Riverwood, déposer,
// revenir au point de coupe, recommencer. Chaque étape est un savoir-faire d'un module (ISkills) ; ce fichier ne fait que
// les enchaîner, prouver chaque étape et s'arrêter proprement avec une raison.
public sealed class WoodCycleLoop(int tier, HarvestOptions? options = null) : BotTask
{
    public const string Cycles = "allers-retours";
    public const string Deposits = "dépôts";

    // Délais maximaux des gestes (anti-blocage E-002) : au-delà, le geste est annulé et l'étape ratée.
    public static readonly TimeSpan VehiclesMax = TimeSpan.FromMinutes(2);
    public static readonly TimeSpan TravelMax = TimeSpan.FromMinutes(30);
    public static readonly TimeSpan DepositMax = TimeSpan.FromMinutes(10);
    // Un geste raté mais réessayable est refait une fois ; deux échecs de suite arrêtent le cycle.
    public const int Attempts = 2;

    // Sac qui déborde = moment de déposer : l'arrêt « sac plein » de la récolte est toujours allumé dans le cycle.
    private readonly HarvestOptions _harvest = (options ?? new HarvestOptions()) with { StopOnBagFull = true };

    // Point de coupe : position au premier départ, puis lieu de retour après chaque dépôt.
    public ServerPosition? Forest { get; private set; }

    public override string Name => $"Cycle complet : bois T{tier}, dépôt à Riverwood";

    public override async Task<TaskEnd> RunAsync(TaskContext ctx)
    {
        while (true)
        {
            await ctx.CheckGuardsAsync().ConfigureAwait(false);

            if (await StepAsync(ctx, "Sortir le chariot et la chèvre", ctx.Skills.EnsureVehiclesOutAsync, VehiclesMax,
                "chariot et chèvre sortis") is { } vehiclesEnd)
            {
                return vehiclesEnd;
            }
            Forest ??= ctx.World.Snapshot?.Position;
            if (Forest is null)
            {
                return TaskEnd.Failed("position du personnage inconnue : point de coupe pas noté");
            }

            var harvest = new HarvestWoodLoop(tier, _harvest);
            var end = await harvest.RunAsync(ctx).ConfigureAwait(false);
            if (end.Kind != StopKind.Fin || !harvest.EndedFull)
            {
                // Objectif, heure de fin, plus d'arbre, échec ou arrêt : le cycle s'arrête avec la raison de la récolte.
                return end;
            }
            ctx.Log(LogLevel.Info, $"Cycle : {end.Reason} : départ pour Riverwood.");
            // Le point de reprise de cette récolte est fini : sinon la récolte du tour suivant le reprendrait et recompterait
            // ses arbres, sa liste noire et ses plans B (relecture du 21/12). Limite : une relance du gardien en route repart
            // de la position du moment.
            ctx.ClearCheckpoint();

            if (await StepAsync(ctx, "Aller à Riverwood", t => ctx.Skills.TravelToAsync(TravelTarget.Depot, t), TravelMax,
                "arrivé à Riverwood (serveur)") is { } goEnd)
            {
                return goEnd;
            }
            if (await StepAsync(ctx, "Déposer à Riverwood", ctx.Skills.DepositAsync, DepositMax,
                "dépôt prouvé sur le serveur") is { } depositEnd)
            {
                return depositEnd;
            }
            ctx.Count(Deposits);

            var forest = Forest.Value;
            if (await StepAsync(ctx, "Retourner en forêt", t => ctx.Skills.TravelToAsync(new TravelTarget("point de coupe", forest), t),
                TravelMax, $"de retour au point de coupe ({forest.ScreenText})") is { } backEnd)
            {
                return backEnd;
            }
            ctx.Count(Cycles);
            ctx.Log(LogLevel.Info, $"Cycle : aller-retour n° {ctx.Counters.GetValueOrDefault(Cycles)} fini, la coupe reprend.");
        }
    }

    // Une étape du cycle : le geste (deux essais s'il est réessayable). Null = réussie ; sinon la fin de la tâche.
    private static async Task<TaskEnd?> StepAsync(TaskContext ctx, string name, Func<CancellationToken, Task<SkillResult>> gesture,
        TimeSpan max, string proof)
    {
        SkillResult? last = null;
        for (var attempt = 1; attempt <= Attempts; attempt++)
        {
            await ctx.CheckGuardsAsync().ConfigureAwait(false);
            ctx.BeginStep(attempt == 1 ? name : $"{name} (essai {attempt})");
            last = await ctx.GestureAsync(gesture, max).ConfigureAwait(false);
            if (last.IsOk)
            {
                ctx.EndStep(proof);
                return null;
            }
            var reason = last.Reason ?? "raison inconnue";
            ctx.FailStep(reason);
            if (last.Outcome == SkillOutcome.Halted)
            {
                throw new TaskStoppedException(TaskEnd.Halted(reason));
            }
            if (!last.CanRetry)
            {
                break;
            }
        }
        return TaskEnd.Failed($"{name} : {last?.Reason ?? "raison inconnue"}");
    }
}
