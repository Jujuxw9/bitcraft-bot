using BitcraftBot.Core.Logging;
using BitcraftBot.Server.World;

namespace BitcraftBot.Engine;

// 27/12 (Julien) : arbres choisis un par un sur la carte. Tout droit : véhicules, aller au premier, le couper jusqu'au bout, arbre
// suivant ; plus de place : dépôt au stash puis retour au même arbre ; liste finie : dépôt et fin. Ni zones, ni exploration, ni
// attente de repousse, ni longue pause. Les gestes, les gardes et la fuite sont ceux du cycle.
public sealed partial class WoodCycleLoop
{
    // Essais pour un même arbre (trajet ou coups ratés) avant de passer au suivant.
    public const int PickTries = 3;
    public static readonly TimeSpan PickPause = TimeSpan.FromSeconds(20);
    public const string PicksDone = "arbres choisis finis";

    private readonly Dictionary<ulong, string> _pickSkipped = [];
    private readonly Dictionary<ulong, int> _pickTries = [];
    private readonly HashSet<ulong> _pickDone = [];

    // Arbres choisis dans l'ordre (null : cycle normal ; vide : relance après le dernier arbre, il reste le dépôt).
    public IReadOnlyList<TreePick>? Picks { get; init; }

    // Appelé quand un arbre choisi est coupé ou n'existe plus : il sort de la liste gardée par la fenêtre.
    public Action<TreePick>? OnPickDone { get; init; }

    private HarvestOptions PickHarvest(TreePick p) => _options with
    {
        PlanB = false, StopOnBagFull = true, BagLowSlots = BagLowSlots, TargetTrees = null, OneTour = false, DepositBy = null,
        TreeAllowed = TreeAllowed, TreeWanted = r => r.EntityId == p.EntityId, Misses = _misses, StopAt = _stopAt,
    };

    private async Task<TaskEnd> RunPicksAsync(TaskContext ctx, IReadOnlyList<TreePick> picks)
    {
        if (_options.Relaunched)
        {
            RestoreRun(ctx);
        }
        else
        {
            // Nouveau départ : l'arbre entamé d'une tâche d'avant ne doit pas passer devant les arbres choisis.
            ctx.ClearCheckpoint();
        }
        ctx.Skills.AvoidWhenPossible(() => _zones.ActiveDangers(ctx.Now.UtcDateTime));
        ctx.Log(LogLevel.Info, $"Arbres choisis, dans l'ordre : {string.Join(" ; ", picks.Select((p, i) => $"{i + 1}. {p.Name} ({p.At.ScreenText})"))}.");
        // Jamais deux dépôts de suite sans arbre entre eux (un objet que le stash ne prend pas resterait dans le chariot).
        var deposited = false;
        while (true)
        {
            try
            {
                await ctx.CheckGuardsAsync().ConfigureAwait(false);
                var pick = await NextPickAsync(ctx, picks).ConfigureAwait(false);
                if (!deposited && (NeedsDeposit(ctx) || AtDepot(ctx) && ctx.World.Cart is { CargoUsed: > 0 } || pick is null && Loaded(ctx)))
                {
                    ctx.Log(LogLevel.Info, pick is null ? "Arbres choisis : liste finie, dernier dépôt." : "Arbres choisis : plus de place, dépôt au stash.");
                    if (await DepositRoundAsync(ctx).ConfigureAwait(false) is { } depositEnd)
                    {
                        return depositEnd;
                    }
                    deposited = true;
                    continue;
                }
                if (pick is null)
                {
                    return PicksEnd(picks);
                }
                deposited = false;
                if (await PickAsync(ctx, picks, pick).ConfigureAwait(false) is { } end)
                {
                    return end;
                }
            }
            catch (TaskStoppedException ex) when (DangerRecovery.Handles(ex.End))
            {
                var stop = await DangerRecovery.RecoverAsync(ctx, ex.End, Forest).ConfigureAwait(false);
                var corner = DangerRecovery.TryChangeCorner(stop, ctx.Now);
                if (DangerRecovery.LastOutcome is { ResumeAwayFrom: { } at } outcome)
                {
                    _zones.NoteDanger(at, ctx.Now.UtcDateTime, death: outcome.Died || corner);
                }
                if (corner)
                {
                    ctx.Log(LogLevel.Alerte, $"Arbres choisis : {stop!.Reason} : suite avec les arbres d'un autre coin.");
                    stop = null;
                    ctx.ResetGuards();
                }
                if (stop is not null)
                {
                    return stop;
                }
                Forest = ctx.World.Snapshot?.Position;
                SaveState(ctx);
            }
        }
    }

    // Prochain arbre de la liste. Ceux d'un coin dangereux passent après les autres, puis sont laissés.
    private async Task<TreePick?> NextPickAsync(TaskContext ctx, IReadOnlyList<TreePick> picks)
    {
        foreach (var p in picks.Where(p => !_pickDone.Contains(p.EntityId) && !_pickSkipped.ContainsKey(p.EntityId)))
        {
            // Lu en direct et tombé (coupé par quelqu'un d'autre, ou déjà par le bot).
            if (await PickGoneAsync(ctx, p).ConfigureAwait(false))
            {
                ctx.Log(LogLevel.Info, $"Arbre choisi « {p.Name} » ({p.At.ScreenText}) : plus là, arbre suivant.");
                FinishPick(p);
                continue;
            }
            if (!_zones.IsDangerous(p.At, ctx.Now.UtcDateTime))
            {
                return p;
            }
        }
        foreach (var p in picks.Where(p => !_pickDone.Contains(p.EntityId) && !_pickSkipped.ContainsKey(p.EntityId)))
        {
            Skip(ctx, p, "coin dangereux");
        }
        return null;
    }

    private static NearbyResource? Live(TaskContext ctx, TreePick p) => ctx.World.Snapshot?.Resources.FirstOrDefault(r => r.EntityId == p.EntityId);

    private static bool PickGone(TaskContext ctx, TreePick p) => Live(ctx, p) is { } r ? r.Health is <= 0
        : ctx.World.Snapshot is { Position: { } me, Resources.Count: > 0 } && me.ScreenDistanceTo(p.At) <= HarvestWoodLoop.ReadDistance;

    // Confirmé : une seule lecture incomplète du serveur ne retire pas l'arbre de la liste.
    private static async Task<bool> PickGoneAsync(TaskContext ctx, TreePick p) => PickGone(ctx, p)
        && !await ctx.WaitForAsync(() => PickGone(ctx, p) ? WaitSignal.Pending : WaitSignal.Done, HarvestWoodLoop.FelledConfirm).ConfigureAwait(false);

    // Un essai d'avant sur ce même arbre ne l'écarte pas (sauf interdit pour la nuit). Le point de reprise aussi : la récolte le relit.
    private void Forgive(TaskContext ctx, TreePick p)
    {
        if (_misses.Aside.TryGetValue(p.EntityId, out var aside) && aside != DateTimeOffset.MaxValue)
        {
            _misses.Aside.Remove(p.EntityId);
        }
        if (ctx.LoadCheckpoint() is { Blacklist: { } list } cp && list.TryGetValue(p.EntityId, out var saved) && saved != DateTimeOffset.MaxValue)
        {
            ctx.SaveCheckpoint(cp with { Blacklist = list.Where(b => b.Key != p.EntityId).ToDictionary(b => b.Key, b => b.Value) });
        }
    }

    // Un arbre : y aller avec le chariot, le couper. Null : continuer la liste.
    private async Task<TaskEnd?> PickAsync(TaskContext ctx, IReadOnlyList<TreePick> picks, TreePick p)
    {
        var name = $"arbre {picks.ToList().IndexOf(p) + 1} sur {picks.Count}";
        await WaitReliefAsync(ctx).ConfigureAwait(false);
        await StopCutBeforeDepartureAsync(ctx, Kind).ConfigureAwait(false);
        if (await VehiclesAsync(ctx, "Sortir le chariot et la chèvre", "véhicules prêts").ConfigureAwait(false) is { } vehiclesEnd)
        {
            return vehiclesEnd;
        }
        Forest = p.At;
        SaveState(ctx);
        RefreshTerrain(ctx);
        if (!PickInReach(ctx, p))
        {
            if (PickGoal(ctx, p) is not { } goal)
            {
                Skip(ctx, p, "le chariot ne peut pas y aller (falaise ou eau)");
                return null;
            }
            var target = new TravelTarget(name, goal) { Avoid = _zones.ActiveDangers(ctx.Now.UtcDateTime) };
            if (await StepAsync(ctx, $"Aller à l'{name}", t => ctx.Skills.TravelToAsync(target, t), TravelLimit(ctx, goal), $"arrivé ({p.At.ScreenText})").ConfigureAwait(false) is { } travelEnd)
            {
                await RetryOrSkipAsync(ctx, p, travelEnd.Reason).ConfigureAwait(false);
                return null;
            }
            if (PickGone(ctx, p))
            {
                return null;
            }
            // Arrivé à 3 cases près : parfois juste trop loin (arbre sur un rebord). Une approche courte et précise.
            if (!PickInReach(ctx, p) && await StepAsync(ctx, $"Rapprocher le chariot de l'{name}", t => ctx.Skills.TravelToAsync(target with { Arrival = 1 }, t),
                    TravelLimit(ctx, goal), "chariot rapproché").ConfigureAwait(false) is not null)
            {
                ctx.Log(LogLevel.Info, $"Arbres choisis : approche précise de l'{name} pas finie.");
            }
            if (!PickInReach(ctx, p))
            {
                await RetryOrSkipAsync(ctx, p, "arrivé, mais le chariot est resté trop loin de l'arbre").ConfigureAwait(false);
                return null;
            }
        }
        ctx.Log(LogLevel.Info, $"Arbres choisis : {name}, « {p.Name} » ({p.At.ScreenText}), coupé jusqu'au bout.");
        Forgive(ctx, p);
        var harvest = new HarvestWoodLoop(tier, PickHarvest(p));
        var end = await harvest.RunAsync(ctx).ConfigureAwait(false);
        if (harvest.LastCut is not null || await PickGoneAsync(ctx, p).ConfigureAwait(false))
        {
            ctx.Log(LogLevel.Info, $"Arbres choisis : {name} coupé.");
            FinishPick(p);
            ctx.ClearCheckpoint();
        }
        else if (harvest.EndedCartFar)
        {
            await RetryOrSkipAsync(ctx, p, end.Reason).ConfigureAwait(false);
        }
        else if (harvest.EndedNoTree || harvest.EndedMisses)
        {
            await RetryOrSkipAsync(ctx, p, _misses.InARow.LastOrDefault() ?? "pas coupable sur place (près d'un arbre planté ou d'un objet posé, ou pris par un autre joueur)").ConfigureAwait(false);
            _misses.InARow.RemoveAll(f => !f.Contains(HarvestWoodLoop.ForbiddenHit, StringComparison.Ordinal));
        }
        // Plein : le dépôt est fait au tour suivant, puis retour à cet arbre s'il est encore debout. Autre fin : heure, arrêt, échec.
        if (harvest.EndedFull)
        {
            if (!NeedsDeposit(ctx))
            {
                ctx.ClearCheckpoint();
                return await DepositRoundAsync(ctx).ConfigureAwait(false);
            }
            return null;
        }
        return harvest.EndedNoTree || harvest.EndedMisses || harvest.EndedCartFar ? null : end;
    }

    // Chariot à portée de l'arbre (la coupe y met les troncs) et personnage pas loin.
    private static bool PickInReach(TaskContext ctx, TreePick p) =>
        ctx.World.Cart is { } cart && TreeChooser.InCartReach(p.At, cart.Position)
        && ctx.World.Snapshot?.Position is { } me && me.ScreenDistanceTo(p.At) <= HarvestWoodLoop.DirectHitRange;

    // Où mener le chariot : l'arbre, ou la case joignable la plus proche s'il est sur un rebord. Null : pas de chemin. Relief pas lu :
    // l'arbre (le trajet jugera).
    private ServerPosition? PickGoal(TaskContext ctx, TreePick p)
    {
        if (_zones.Terrain is not { } terrain || ctx.World.Snapshot?.Position is not { } me)
        {
            return p.At;
        }
        var (e, n) = CutArea.CellOf(p.At);
        var path = HexPathfinder.Find(HexPathfinder.CellOf(me.ScreenEast, me.ScreenNorth), (e, n), terrain, new HexPathOptions { WithCart = true, GoalTolerance = 1 });
        if (path.Found || path.Refusal is null)
        {
            return p.At;
        }
        var reach = CutArea.CartReachable(me, p.At, me.ScreenDistanceTo(p.At) + 60, terrain);
        if (PickRule.Stop(p.At, reach, terrain) is not { } stop)
        {
            return null;
        }
        var (east, north) = PathCheck.CenterOf(stop.E, stop.N);
        return new ServerPosition(east * 3, north * 3);
    }

    private async Task RetryOrSkipAsync(TaskContext ctx, TreePick p, string reason)
    {
        var tries = _pickTries[p.EntityId] = _pickTries.GetValueOrDefault(p.EntityId) + 1;
        if (tries >= PickTries || reason.Contains(LongTrip.NoPath, StringComparison.Ordinal))
        {
            Skip(ctx, p, reason);
            return;
        }
        ctx.Log(LogLevel.Alerte, $"Arbre choisi « {p.Name} » ({p.At.ScreenText}) : {reason} ; nouvel essai ({tries + 1} sur {PickTries}).");
        await WatchedWaitAsync(ctx, PickPause).ConfigureAwait(false);
    }

    private void Skip(TaskContext ctx, TreePick p, string reason)
    {
        _pickSkipped[p.EntityId] = reason;
        ctx.ClearCheckpoint();
        ctx.Log(LogLevel.Alerte, $"Arbre choisi « {p.Name} » ({p.At.ScreenText}) laissé : {reason}. Arbre suivant.");
    }

    private void FinishPick(TreePick p)
    {
        _pickDone.Add(p.EntityId);
        OnPickDone?.Invoke(p);
    }

    private static bool Loaded(TaskContext ctx) => ctx.World.Cart is { CargoUsed: > 0 } || ctx.World.Goat is { CargoUsed: > 0 };

    private TaskEnd PicksEnd(IReadOnlyList<TreePick> picks)
    {
        var left = picks.Where(p => _pickSkipped.ContainsKey(p.EntityId)).Select(p => $"« {p.Name} » ({p.At.ScreenText}) : {_pickSkipped[p.EntityId]}").ToList();
        var text = $"{PicksDone} : {_pickDone.Count} sur {picks.Count}" + (left.Count > 0 ? $" ; laissé(s) : {string.Join(" ; ", left)}" : "");
        return _pickDone.Count > 0 || picks.Count == 0 ? TaskEnd.Finished(text) : TaskEnd.Failed(text);
    }
}
