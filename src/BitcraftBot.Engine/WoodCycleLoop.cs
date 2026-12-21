using System.Text.Json;
using BitcraftBot.Core.Logging;
using BitcraftBot.Server.World;

namespace BitcraftBot.Engine;

// v0.5.11 : le cycle complet, sans fin dans la limite de 8 h par jour.
// Sortir le chariot et la chèvre, couper (HarvestWoodLoop) jusqu'au chariot ou au sac plein, aller à Riverwood, déposer,
// revenir couper (même zone si elle a encore des arbres, sinon la suivante : ZoneCircuit), recommencer. Plus d'arbre ici :
// zone suivante. Attaqué : fuite et reprise ailleurs (DangerRecovery). Chaque geste est un savoir-faire d'un module (ISkills) ;
// ce fichier ne fait que les enchaîner, prouver chaque étape et s'arrêter proprement avec une raison.
// zoneSettings : réglages des zones (par défaut : autour du stash de Riverwood) ; les tests passent une carte sans base.
public sealed class WoodCycleLoop(int tier, HarvestOptions? options = null, ZoneSettings? zoneSettings = null) : BotTask
{
    public const string Cycles = "allers-retours";
    public const string Deposits = "dépôts";
    public const string ZoneMoves = "changements de zone";

    // Délais maximaux des gestes (anti-blocage E-002) : au-delà, le geste est annulé et l'étape ratée.
    public static readonly TimeSpan VehiclesMax = TimeSpan.FromMinutes(2);
    public static readonly TimeSpan TravelMax = TimeSpan.FromMinutes(30);
    public static readonly TimeSpan DepositMax = TimeSpan.FromMinutes(10);
    // Attente de repousse : relue toutes les minutes (gardes, F7, F8, limite de 8 h par jour).
    public static readonly TimeSpan WaitPoll = TimeSpan.FromMinutes(1);
    // Un geste raté mais réessayable est refait une fois ; deux échecs de suite arrêtent le cycle.
    public const int Attempts = 2;
    // Garde-fou : tant de zones sans arbre de suite, sans un seul arbre coupé = arrêt (pas d'errance sans fin).
    public const int MaxEmptyZonesInARow = 6;
    // Au-delà de cette distance du point de coupe (relance du gardien en route ou à Riverwood), le bot y retourne d'abord.
    public const double FarFromForest = 20;
    // Zones injoignables de suite avant l'arrêt.
    public const int MaxUnreachableInARow = 3;
    // Trajet vers Riverwood raté (marche figée) : pause, puis nouvel essai, 3 fois au plus.
    public const int TravelRounds = 3;
    public static readonly TimeSpan TravelPause = TimeSpan.FromMinutes(3);

    // Cycle (21/12) : départ au dépôt dès que le sac n'a plus que BagLowSlots cases d'objets libres (serveur), avant tout débordement.
    public const int BagLowSlots = 2;

    // Sac qui déborde = moment de déposer : l'arrêt « sac plein » de la récolte reste allumé (filet si la lecture des cases rate).
    private readonly HarvestOptions _options = options ?? new HarvestOptions();
    // v0.5.12 (Julien 21/12) : anneaux autour du stash de Riverwood, le plus proche d'abord, terrain plat seulement.
    private readonly ZoneCircuit _zones = new(zoneSettings ?? ZoneSettings.AroundRiverwood);
    private TaskContext? _ctx;

    // Récolte d'un tour : sac presque plein = départ au dépôt ; seuls les arbres permis par les zones (plat, hors danger,
    // dans le rayon de la base) et par le filtre de l'appelant (arbres sauvages seulement) sont choisis ou acceptés.
    private HarvestOptions Harvest => _options with { StopOnBagFull = true, BagLowSlots = BagLowSlots, TreeAllowed = TreeAllowed };

    private bool TreeAllowed(NearbyResource r)
    {
        if (_options.TreeAllowed?.Invoke(r) == false)
        {
            return false;
        }
        var now = _ctx?.Now.UtcDateTime ?? DateTime.UtcNow;
        return _zones.Allowed([r], now).Any();
    }

    // Relief autour du personnage (rayon de la base) pour le test « terrain plat » des zones.
    private void RefreshTerrain(TaskContext ctx)
    {
        if (ctx.World.Snapshot?.Position is { } p)
        {
            _zones.Terrain = ctx.World.TerrainAround(p.ScreenEast, p.ScreenNorth, 160) ?? _zones.Terrain;
        }
    }

    // Point de coupe : position au premier départ, puis zone choisie après chaque dépôt ou zone vide.
    public ServerPosition? Forest { get; private set; }

    public ZoneCircuit Zones => _zones;

    public override string Name => $"Cycle complet : bois T{tier}, dépôt à Riverwood";

    public override async Task<TaskEnd> RunAsync(TaskContext ctx)
    {
        _ctx = ctx;
        RestoreState(ctx);
        var emptyInARow = 0;
        while (true)
        {
            try
            {
                await ctx.CheckGuardsAsync().ConfigureAwait(false);

                // Relance loin du point de coupe : chariot plein = déposer d'abord ; sinon retourner couper.
                if (Forest is { } f && ctx.World.Snapshot?.Position is { } p && p.ScreenDistanceTo(f) > FarFromForest)
                {
                    ctx.Log(LogLevel.Info, $"Cycle : à {p.ScreenDistanceTo(f):0} cases du point de coupe {f.ScreenText} : "
                        + (NeedsDeposit(ctx) ? "chariot ou sac plein, dépôt d'abord." : "retour à la coupe d'abord."));
                    if (NeedsDeposit(ctx) && await DepositRoundAsync(ctx).ConfigureAwait(false) is { } early)
                    {
                        return early;
                    }
                    if (await GoCutAsync(ctx).ConfigureAwait(false) is { } back)
                    {
                        return back;
                    }
                }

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
                SaveState(ctx);

                RefreshTerrain(ctx);
                var harvest = new HarvestWoodLoop(tier, Harvest);
                var end = await harvest.RunAsync(ctx).ConfigureAwait(false);
                if (harvest.EndedFull)
                {
                    emptyInARow = 0;
                    ctx.Log(LogLevel.Info, $"Cycle : {end.Reason} : départ pour Riverwood.");
                    Forest = harvest.LastCut ?? Forest;
                    // Le point de reprise de cette récolte est fini : sinon la récolte suivante le reprendrait et recompterait
                    // ses arbres et sa liste noire. L'état du cycle (point de coupe, zones) reste sauvé.
                    ctx.ClearCheckpoint();
                    SaveState(ctx);
                    if (await DepositRoundAsync(ctx).ConfigureAwait(false) is { } depositEnd)
                    {
                        return depositEnd;
                    }
                }
                else if (harvest.EndedNoTree)
                {
                    emptyInARow = harvest.LastCut is null ? emptyInARow + 1 : 0;
                    var where = harvest.LastCut ?? Forest.Value;
                    if (harvest.LastCut is null)
                    {
                        // Arrivé dans la zone choisie sans y trouver d'arbre permis : sinon il y retournerait sans fin.
                        _zones.NoteUnreachable(where, ctx.Now.UtcDateTime);
                    }
                    _zones.NoteEmpty(where, ctx.Now.UtcDateTime, ctx.World.Regrowing, tier);
                    if (emptyInARow >= MaxEmptyZonesInARow)
                    {
                        // Pas d'arrêt de la nuit : les zones choisissent la suite (attente de la repousse au besoin).
                        ctx.Log(LogLevel.Alerte, $"Cycle : {emptyInARow} zones de suite sans arbre à couper : la suite attend la repousse si besoin.");
                        emptyInARow = 0;
                    }
                    ctx.Log(LogLevel.Info, $"Cycle : plus d'arbre autour de {where.ScreenText} : zone notée vide, zone suivante.");
                    ctx.ClearCheckpoint();
                    SaveState(ctx);
                }
                else
                {
                    // Objectif, heure de fin, échec ou arrêt : le cycle s'arrête avec la raison de la récolte.
                    return end;
                }

                if (await GoCutAsync(ctx).ConfigureAwait(false) is { } zoneEnd)
                {
                    return zoneEnd;
                }
            }
            catch (TaskStoppedException ex) when (DangerRecovery.Handles(ex.End))
            {
                var stop = await DangerRecovery.RecoverAsync(ctx, ex.End, Forest).ConfigureAwait(false);
                if (DangerRecovery.LastOutcome is { ResumeAwayFrom: { } at } outcome)
                {
                    _zones.NoteDanger(at, ctx.Now.UtcDateTime, death: outcome.Died);
                }
                if (stop is not null)
                {
                    return stop;
                }
                Forest = DangerRecovery.MoveAway(Forest, ctx.World.Snapshot, ctx.Now);
                SaveState(ctx);
            }
        }
    }

    // Ramener le chariot et la chèvre près du bot (le trajet ne prend le chariot qu'à 8 cases au plus), aller à Riverwood, déposer.
    private static async Task<TaskEnd?> DepositRoundAsync(TaskContext ctx)
    {
        if (await StepAsync(ctx, "Reprendre le chariot et la chèvre avant le départ", ctx.Skills.EnsureVehiclesOutAsync, VehiclesMax,
            "chariot et chèvre près du personnage") is { } vehiclesEnd)
        {
            return vehiclesEnd;
        }
        // Trajet figé (marche bloquée) : pas de fin de nuit pour un seul échec ; pause, puis nouvel essai, TravelRounds fois au plus.
        for (var round = 1; ; round++)
        {
            var goEnd = await StepAsync(ctx, round == 1 ? "Aller à Riverwood" : $"Aller à Riverwood (reprise {round})",
                t => ctx.Skills.TravelToAsync(TravelTarget.Depot, t), TravelMax, "arrivé à Riverwood (serveur)").ConfigureAwait(false);
            if (goEnd is null)
            {
                break;
            }
            if (round >= TravelRounds)
            {
                return goEnd;
            }
            ctx.Log(LogLevel.Alerte, $"Cycle : trajet vers Riverwood raté ({goEnd.Reason}) : pause de {TravelPause.TotalMinutes:0} min puis nouvel essai.");
            ctx.BeginStep($"Pause avant un nouvel essai de trajet ({TravelPause.TotalMinutes:0} min)");
            var until = ctx.Now + TravelPause;
            while (ctx.Now < until)
            {
                await ctx.CheckGuardsAsync().ConfigureAwait(false);
                await ctx.Skills.WaitAsync(TimeSpan.FromSeconds(30), ctx.Token).ConfigureAwait(false);
            }
            ctx.EndStep("pause finie");
        }
        if (await StepAsync(ctx, "Déposer à Riverwood", ctx.Skills.DepositAsync, DepositMax,
            "dépôt prouvé sur le serveur") is { } depositEnd)
        {
            return depositEnd;
        }
        ctx.Count(Deposits);
        // Garde-fou : sac encore presque plein après un dépôt prouvé (nourriture gardée trop nombreuse ?) : sinon le cycle ferait
        // l'aller-retour forêt ↔ Riverwood sans fin.
        if (BagLow(ctx.World.Snapshot))
        {
            return TaskEnd.Failed($"sac encore presque plein après le dépôt ({ctx.World.Snapshot?.BagFreeSlots} case(s) libre(s)) : "
                + "la nourriture et les outils gardés prennent trop de place");
        }
        return null;
    }

    // Sac presque plein (lu sur le serveur).
    public static bool BagLow(PlayerSnapshot? s) => s?.BagFreeSlots is { } free && free <= BagLowSlots;

    // Relance loin de la coupe : faut-il déposer d'abord ?
    private static bool NeedsDeposit(TaskContext ctx) => ctx.World.Cart is { CargoFree: <= 0 } || BagLow(ctx.World.Snapshot);

    // Choisit la zone où couper (ZoneCircuit) et y va. Null = arrivé (ou attente finie) ; sinon la fin de la tâche.
    private async Task<TaskEnd?> GoCutAsync(TaskContext ctx)
    {
        var unreachable = 0;
        while (true)
        {
            await ctx.CheckGuardsAsync().ConfigureAwait(false);
            var snap = ctx.World.Snapshot;
            if (snap?.Position is not { } me)
            {
                return TaskEnd.Failed("position du personnage inconnue : zone de coupe pas choisie");
            }
            RefreshTerrain(ctx);
            var known = snap.Resources.Concat(ctx.World.Remembered).Where(TreeAllowed);
            var d = _zones.Next(known, tier, me, ctx.Now.UtcDateTime, lastCut: Forest, regrowing: ctx.World.Regrowing);
            ctx.Log(LogLevel.Info, $"Cycle : zone de coupe : {d.Reason}");
            switch (d.Kind)
            {
                case ZoneDecisionKind.Nothing:
                    return TaskEnd.Finished($"plus aucun arbre connu : {d.Reason}");
                case ZoneDecisionKind.Wait:
                    var until = d.WaitUntil ?? ctx.Now.UtcDateTime + WaitPoll;
                    ctx.BeginStep($"Attendre la repousse (jusqu'à {until.ToLocalTime():HH:mm})");
                    while (ctx.Now.UtcDateTime < until)
                    {
                        await ctx.CheckGuardsAsync().ConfigureAwait(false);
                        await ctx.Skills.WaitAsync(WaitPoll, ctx.Token).ConfigureAwait(false);
                    }
                    ctx.EndStep("heure de repousse passée");
                    continue;
            }
            if (!d.ShouldTravel || d.Target is not { } target)
            {
                return TaskEnd.Failed($"zone de coupe sans but : {d.Reason}");
            }
            var name = d.TravelName;
            if (await StepAsync(ctx, $"Aller couper : {name}", t => ctx.Skills.TravelToAsync(new TravelTarget(name, target), t), TravelMax,
                $"arrivé ({target.ScreenText})") is { } travelEnd)
            {
                // Zone injoignable : notée, puis la suivante (3 fois au plus de suite, sinon arrêt avec la raison).
                _zones.NoteUnreachable(target, ctx.Now.UtcDateTime);
                if (++unreachable >= MaxUnreachableInARow)
                {
                    return travelEnd;
                }
                ctx.Log(LogLevel.Alerte, $"Cycle : {name} injoignable ({travelEnd.Reason}) : zone suivante.");
                continue;
            }
            if (Forest is { } before && _zones.KeyOf(before) != _zones.KeyOf(target))
            {
                ctx.Count(ZoneMoves);
            }
            Forest = target;
            ctx.Count(Cycles);
            SaveState(ctx);
            ctx.Log(LogLevel.Info, $"Cycle : tour n° {ctx.Counters.GetValueOrDefault(Cycles)} : la coupe reprend à {target.ScreenText}.");
            return null;
        }
    }

    // État du cycle dans le point de reprise (relance du gardien en route ou à Riverwood).
    private sealed record State(double? ForestX, double? ForestZ, string? Zones);

    private void SaveState(TaskContext ctx)
    {
        ctx.CycleState = JsonSerializer.Serialize(new State(Forest?.X, Forest?.Z, _zones.Save()));
        if (ctx.LoadCheckpoint() is { } cp)
        {
            ctx.SaveCheckpoint(cp);
        }
        else
        {
            ctx.SaveCheckpoint(new TaskCheckpoint { Tier = tier, SavedAt = ctx.Now, TaskStartedAt = ctx.TaskSince });
        }
    }

    private void RestoreState(TaskContext ctx)
    {
        if (ctx.LoadCheckpoint()?.Cycle is not { } json)
        {
            return;
        }
        try
        {
            if (JsonSerializer.Deserialize<State>(json) is { } s)
            {
                if (s.ForestX is { } x && s.ForestZ is { } z)
                {
                    Forest = new ServerPosition(x, z);
                }
                _zones.Load(s.Zones);
                ctx.CycleState = json;
                ctx.Log(LogLevel.Info, $"Cycle repris : point de coupe {Forest?.ScreenText ?? "inconnu"}.");
            }
        }
        catch (JsonException ex)
        {
            ctx.Log(LogLevel.Alerte, $"État du cycle illisible, ignoré : {ex.Message}");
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
