using BitcraftBot.Core.Logging;
using BitcraftBot.Server.World;

namespace BitcraftBot.Engine;

// Geste de ramassage d'un tas au sol. À part des autres savoir-faire : tant que la fenêtre ne le fournit pas, le moteur ne ramasse rien.
// Contrat : le personnage est à ArrivalCells cases au plus du tas ; Ok = geste fait (la preuve, chariot et tas, est lue par le moteur).
public interface IPickUpSkills
{
    Task<SkillResult> PickUpAsync(GroundBag pile, CancellationToken token);
}

// 22/12 : troncs restés au sol quand le bot fuit en pleine coupe. Danger passé : revenir les ramasser.
// Code serveur officiel : un tas est à son propriétaire 300 s, puis à tout le monde jusqu'à sa disparition
// (dropped_inventory_state.rs) ; ramassage à 1 case au plus, refusé si le tas est à un autre (validate_interact) ; « Claim All »
// range dans le chariot à 15 petites cases au plus du tas, et ce qui n'y rentre pas finit dans les bras ou retombe (item_pick_up.rs).
// Un seul essai par tas ; un échec est une ligne au journal, jamais la fin de la nuit.
public sealed class GroundPickUp
{
    public const string PickedUp = "troncs ramassés";
    public const string Step = "Ramasser les troncs laissés au sol";

    // Portée du chariot : 15 petites cases en distance hexagonale, soit au moins 4,3 cases de l'écran dans toutes les directions.
    public const double CartCells = 4;
    public const double ArrivalCells = 4;
    // Temps gardé pour le geste et sa preuve, et vitesse de marche prudente.
    public static readonly TimeSpan Margin = TimeSpan.FromSeconds(30);
    public static readonly TimeSpan WalkPerCase = TimeSpan.FromSeconds(1.5);
    public static readonly TimeSpan GestureMax = TimeSpan.FromSeconds(20);
    public static readonly TimeSpan ProofMax = TimeSpan.FromSeconds(8);

    // Tas vus à mon nom depuis le début de la tâche, avec leur contenu ; tas déjà essayés ou d'avant la tâche.
    private readonly Dictionary<ulong, IReadOnlyDictionary<int, int>> _mine = [];
    private readonly HashSet<ulong> _done = [];
    private DateTimeOffset _since;
    private bool _due;

    // Début de la tâche : les tas déjà là sont à Julien, jamais touchés.
    public void Baseline(TaskContext ctx)
    {
        _since = ctx.World.ServerNow;
        _mine.Clear();
        _done.Clear();
        _due = false;
        foreach (var b in ctx.World.Snapshot?.GroundBags ?? [])
        {
            _done.Add(b.EntityId);
        }
    }

    // Julien a pris la main (pause F7) : tout ce qui est au sol à la reprise peut être à lui, donc plus touché.
    public void NotePause(PlayerSnapshot? s)
    {
        foreach (var b in s?.GroundBags ?? [])
        {
            _done.Add(b.EntityId);
        }
    }

    // Danger vu : retenir les tas à mon nom. Mort = on oublie (l'endroit a déjà tué).
    public void NoteFlight(TaskContext ctx, bool died = false)
    {
        _due = !died;
        Refresh(ctx.World.Snapshot);
    }

    private void Refresh(PlayerSnapshot? s)
    {
        foreach (var b in s?.GroundBags ?? [])
        {
            // Même règle qu'OverflowWatch : un tas d'avant la tâche peut n'être lu qu'après ; sans minuterie lue, rien n'est prouvé.
            if (b.Owner == BagOwner.AMoi && !_done.Contains(b.EntityId) && b.PublicAt is { } end
                && end - OverflowWatch.Ownership >= _since - OverflowWatch.ClockSlack)
            {
                _mine[b.EntityId] = Contents(b);
            }
            else if (b.Owner == BagOwner.AutreJoueur)
            {
                _mine.Remove(b.EntityId);
            }
        }
    }

    // Après le danger. Lève seulement les arrêts des gardes (nouvelle attaque, F8, 8 h…), comme toute étape.
    public async Task RunAsync(TaskContext ctx, bool enabled)
    {
        if (!_due)
        {
            return;
        }
        _due = false;
        Refresh(ctx.World.Snapshot);
        var piles = (ctx.World.Snapshot?.GroundBags ?? []).Where(b => _mine.ContainsKey(b.EntityId) && !_done.Contains(b.EntityId)
            && b.Stacks.Any(x => x.IsCargo)).OrderBy(b => b.ScreenDistance).Select(b => b.EntityId).ToList();
        foreach (var id in piles)
        {
            // Une nouvelle fuite pendant l'essai ne ramène pas au même tas.
            _done.Add(id);
            await TryAsync(ctx, id, enabled).ConfigureAwait(false);
        }
    }

    private async Task TryAsync(TaskContext ctx, ulong id, bool enabled)
    {
        if (WhyNot(ctx, id, out var pile) is { } no)
        {
            ctx.Log(LogLevel.Info, $"Troncs au sol{(pile is null ? "" : $" ({Trunks(pile)}, {pile.Position.ScreenText})")} : laissés, {no}.");
            return;
        }
        if (!enabled || ctx.Skills is not IPickUpSkills skills)
        {
            ctx.Log(LogLevel.Info, $"Troncs au sol ({Trunks(pile!)}, {pile!.Position.ScreenText}) : ramassage possible, mais éteint : laissés.");
            return;
        }
        await ctx.CheckGuardsAsync().ConfigureAwait(false);
        ctx.BeginStep(Step);
        if (pile!.ScreenDistance > ArrivalCells)
        {
            var left = Deadline(pile)!.Value - Margin - ctx.World.ServerNow;
            var walk = WoodCycleLoop.TravelLimit(pile.ScreenDistance);
            var go = await ctx.GestureAsync(t => ctx.Skills.TravelToAsync(new TravelTarget("troncs laissés au sol", pile.Position), t),
                left < walk ? left : walk).ConfigureAwait(false);
            if (!Continue(ctx, go))
            {
                return;
            }
        }
        // Sur place : tout est relu (ennemi, chariot, délai, tas encore là).
        if (WhyNot(ctx, id, out pile) is { } changed)
        {
            ctx.FailStep(changed);
            return;
        }
        if (pile!.ScreenDistance > ArrivalCells)
        {
            ctx.FailStep($"tas encore à {pile.ScreenDistance:0.0} cases");
            return;
        }
        var before = Contents(pile);
        var cart = ctx.World.Cart!;
        if (!Continue(ctx, await ctx.GestureAsync(t => skills.PickUpAsync(pile, t), GestureMax).ConfigureAwait(false)))
        {
            return;
        }
        // Preuve : les troncs du tas sont entrés dans le chariot (un tas disparu peut aussi avoir été pris par un autre).
        var trunks = pile.Stacks.Where(x => x.IsCargo).Select(x => x.ItemId).ToHashSet();
        var wanted = trunks.Sum(i => before[i]);
        int Gained() => ctx.World.Cart is { } c && c.EntityId == cart.EntityId ? trunks.Sum(i => Math.Max(0, InCart(c, i) - InCart(cart, i))) : 0;
        var all = await ctx.WaitForAsync(() => Gained() >= wanted ? WaitSignal.Done : WaitSignal.Pending, ProofMax).ConfigureAwait(false);
        var got = Math.Min(wanted, Gained());
        if (got > 0)
        {
            ctx.Count(PickedUp, got);
        }
        if (all)
        {
            ctx.EndStep($"{got} tronc(s) dans le chariot (serveur)");
        }
        else
        {
            ctx.FailStep($"{got} tronc(s) sur {wanted} dans le chariot (serveur) : la nuit continue");
        }
    }

    // Raté = étape ratée et on passe à la suite ; arrêt de sécurité = arrêt, comme partout.
    private static bool Continue(TaskContext ctx, SkillResult r)
    {
        if (r.IsOk)
        {
            return true;
        }
        var why = r.Reason ?? "raison inconnue";
        ctx.FailStep(why);
        return r.Outcome == SkillOutcome.Halted ? throw new TaskStoppedException(TaskEnd.Halted(why)) : false;
    }

    // Raison de laisser le tas, null = à ramasser. Au moindre doute (rien lu), on le laisse.
    private string? WhyNot(TaskContext ctx, ulong id, out GroundBag? pile)
    {
        var s = ctx.World.Snapshot;
        pile = s?.GroundBags.FirstOrDefault(b => b.EntityId == id);
        if (s?.Position is not { } me || pile is not { } p)
        {
            return "tas ou personnage plus lu";
        }
        if (s.Action?.Type == "Extract")
        {
            return "coupe encore en cours";
        }
        if (!p.Mine || !_mine.TryGetValue(id, out var known) || p.Owner == BagOwner.Libre && Contents(p).Any(x => x.Value > known.GetValueOrDefault(x.Key)))
        {
            return "le tas n'est plus sûrement au bot";
        }
        if (Deadline(p) is not { } end || end - ctx.World.ServerNow < Margin + WalkPerCase * p.ScreenDistance)
        {
            return "plus assez de temps avant de perdre le tas";
        }
        if (s.NearbyEnemies is not { } enemies)
        {
            return "ennemis pas lus";
        }
        if (enemies.Any(e => e.ChasingMe || e.Aggressive && (e.PositionUnknown || e.CellsFrom(p.Position) <= DangerRecovery.ClearCells
            || e.CellsFrom(me) <= DangerRules.SafeCells)))
        {
            return "endroit pas encore sûr (ennemi)";
        }
        if (s.Health is not { } h || h < (s.MaxHealth is > 0 ? s.MaxHealth.Value : 100) * DangerRules.HealthGiveUpRatio)
        {
            return "vie trop basse";
        }
        if (ctx.World.GroundAt((int)Math.Floor(p.Position.ScreenEast), (int)Math.Floor(p.Position.ScreenNorth)) is not { } ground)
        {
            return "relief pas lu";
        }
        if (ground.Water > ground.Elevation)
        {
            return "pas sur la terre ferme";
        }
        if (ctx.World.Cart is not { } cart || cart.Position.ScreenDistanceTo(p.Position) > CartCells)
        {
            return "chariot trop loin du tas";
        }
        return Fits(cart, p) ? null : "pas assez de place dans le chariot";
    }

    // Tous les troncs doivent rentrer : une case ne se complète qu'avec ce qu'elle contient, puis des cases vides.
    public static bool Fits(CartInfo cart, GroundBag pile)
    {
        var empty = cart.Slots.Where(x => x.IsEmpty).Select(x => x.Capacity).OrderByDescending(x => x).ToList();
        foreach (var stack in pile.Stacks.Where(x => x.IsCargo).GroupBy(x => x.ItemId))
        {
            var left = stack.Sum(x => x.Quantity) - cart.Slots.Where(x => !x.IsEmpty && x.ItemId == stack.Key).Sum(x => Math.Max(0, x.Capacity - x.Quantity));
            while (left > 0)
            {
                if (empty.Count == 0 || empty[0] <= 0)
                {
                    return false;
                }
                left -= empty[0];
                empty.RemoveAt(0);
            }
        }
        return true;
    }

    // À moi : avant que n'importe qui puisse le prendre. Libre : avant sa disparition.
    private static DateTimeOffset? Deadline(GroundBag b) => b.Owner == BagOwner.Libre ? b.DespawnAt : b.PublicAt;

    private static Dictionary<int, int> Contents(GroundBag b) => b.Stacks.GroupBy(x => x.ItemId).ToDictionary(g => g.Key, g => g.Sum(x => x.Quantity));

    private static int InCart(CartInfo c, int item) => c.Slots.Where(x => x.ItemId == item).Sum(x => x.Quantity);

    private static string Trunks(GroundBag b) => $"{b.Stacks.Where(x => x.IsCargo).Sum(x => x.Quantity)} tronc(s)";
}
