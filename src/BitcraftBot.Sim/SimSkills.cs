using BitcraftBot.Engine;
using BitcraftBot.Server.World;

namespace BitcraftBot.Sim;

// Les savoir-faire joués dans le monde inventé. Chaque geste rend une tâche finie par le monde quand le temps avance
// (jamais par une attente propre au geste : seul le moteur fait avancer l'horloge, par WaitAsync). Un geste annulé
// (délai maximal, garde) s'arrête tout de suite.
public sealed class SimSkills(SimWorld world, SimConfig cfg) : ISkills, IDangerSkills
{
    // Appelé à chaque attente du moteur, après l'avance du temps (le lanceur y regarde la limite de 8 h par jour).
    public Action? AfterWait { get; set; }

    public string? Gesture { get; private set; }

    public string? BusyGesture => null;

    private (string Name, Task Task)? _current;

    // Nom du geste en cours, null si le dernier est fini (lu par le monde, sur le même fil que le moteur).
    public string? ActiveGesture => _current is { } c && !c.Task.IsCompleted ? c.Name : null;

    // Nombre de gestes par type (bilan).
    public Dictionary<string, int> Calls { get; } = [];

    public async Task WaitAsync(TimeSpan duration, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        world.Advance(duration);
        AfterWait?.Invoke();
        await Task.Yield();
        token.ThrowIfCancellationRequested();
    }

    private Task<SkillResult> Run(string name, CancellationToken token, Action<TaskCompletionSource<SkillResult>> start, Action? onCancel = null)
    {
        Calls[name] = Calls.GetValueOrDefault(name) + 1;
        Gesture = name;
        var tcs = new TaskCompletionSource<SkillResult>(TaskCreationOptions.RunContinuationsAsynchronously);
        if (world.SafetyHalt is { } halt)
        {
            tcs.TrySetResult(SkillResult.Halted(halt));
            return tcs.Task;
        }
        token.Register(() =>
        {
            world.StopWalking();
            world.CancelTimer();
            onCancel?.Invoke();
            tcs.TrySetCanceled(token);
        });
        start(tcs);
        _current = (name, tcs.Task);
        return tcs.Task;
    }

    private static P Toward(P from, P to, double stopShort)
    {
        var d = to - from;
        var len = d.Length;
        return len <= stopShort ? from : from + d * ((len - stopShort) / len);
    }

    // Marche par la carte vers l'arbre (à 2 cases). Pannes : personnage bloqué à mi-chemin, ou marche qui ne finit jamais.
    public Task<SkillResult> WalkNearAsync(NearbyResource resource, CancellationToken token) => Run("marche vers l'arbre", token, tcs =>
    {
        var to = Toward(world.Me, P.From(resource.Position), 2);
        if (world.HangNextWalk)
        {
            world.HangNextWalk = false;
            world.Tally.Events.Add((world.Now, "marche figée", "la marche ne finit jamais (clic perdu)"));
            return; // rien ne finit le geste : seul son délai maximal l'arrête
        }
        if (world.StuckNextWalk)
        {
            world.StuckNextWalk = false;
            world.Tally.Events.Add((world.Now, "bloqué", "personnage bloqué contre un obstacle à mi-chemin"));
            world.WalkTo(Toward(world.Me, to, world.Me.DistanceTo(to) / 2), cfg.WalkSpeed,
                () => world.After(TimeSpan.FromSeconds(3), () => tcs.TrySetResult(SkillResult.Failed("bloqué contre un obstacle", canRetry: true))));
            return;
        }
        world.WalkTo(to, cfg.WalkSpeed, () => tcs.TrySetResult(SkillResult.Ok()));
    });

    // Premier coup : le personnage s'approche seul (≤ 10 cases), contour vert (raté au hasard), puis la coupe commence.
    public Task<SkillResult> FirstHitAsync(NearbyResource resource, CancellationToken token) => Run("premier coup", token, tcs =>
    {
        var tree = world.Trees.FirstOrDefault(t => t.Id == resource.EntityId);
        if (tree is not { Alive: true })
        {
            tcs.TrySetResult(SkillResult.Failed("arbre absent", canRetry: true));
            return;
        }
        if (world.Down)
        {
            tcs.TrySetResult(SkillResult.Failed("personnage à terre", canRetry: false));
            return;
        }
        var d = tree.Pos.DistanceTo(world.Me);
        if (d > 10)
        {
            tcs.TrySetResult(SkillResult.Failed($"arbre à {d:0.0} cases : trop loin pour le premier coup", canRetry: true));
            return;
        }
        void Hit()
        {
            world.After(TimeSpan.FromSeconds(1.2), () =>
            {
                if (world.Random() < cfg.HitMissChance)
                {
                    tcs.TrySetResult(SkillResult.Failed("contour vert pas vu", canRetry: true));
                    return;
                }
                world.StartCut(tree);
                tcs.TrySetResult(SkillResult.Ok(tree.Id));
            });
        }
        if (d > 1.8)
        {
            world.WalkTo(Toward(world.Me, tree.Pos, 1.5), cfg.WalkSpeed, Hit);
        }
        else
        {
            Hit();
        }
    });

    public Task<SkillResult> RepositionAsync(NearbyResource resource, ServerPosition? cart, CancellationToken token) => Run("replacement", token, tcs =>
    {
        var tree = P.From(resource.Position);
        var away = cart is { } c ? tree - P.From(c) : world.Me - tree;
        var len = away.Length < 0.01 ? 1 : away.Length;
        world.WalkTo(tree + away * (2.5 / len), cfg.WalkSpeed, () => tcs.TrySetResult(SkillResult.Ok()));
    });

    public Task<SkillResult> EatAsync(CancellationToken token) => Run("repas", token, tcs =>
    {
        if (world.Satiation > 100 - cfg.MealGain)
        {
            tcs.TrySetResult(SkillResult.Failed("pas besoin : aucun aliment ne rentre sans gaspiller", canRetry: false));
            return;
        }
        if (!world.Bag.Any(s => s.Item == SimWorld.FoodItem))
        {
            tcs.TrySetResult(SkillResult.Failed("plus de nourriture dans le sac", canRetry: true) with { Lasting = true });
            return;
        }
        void One()
        {
            world.After(TimeSpan.FromSeconds(2), () =>
            {
                world.Eat();
                if (world.Satiation <= 100 - cfg.MealGain && world.Bag.Any(s => s.Item == SimWorld.FoodItem))
                {
                    One();
                }
                else
                {
                    tcs.TrySetResult(SkillResult.Ok());
                }
            });
        }
        One();
    });

    // ---------- module danger (IDangerSkills) ----------

    // Ordre de marche vers le point (rend la main dès l'ordre donné).
    public Task<SkillResult> FleeTowardAsync(ServerPosition point, bool sprint, CancellationToken token)
    {
        Calls["fuite"] = Calls.GetValueOrDefault("fuite") + 1;
        if (world.Down)
        {
            return Task.FromResult(SkillResult.Failed("personnage à terre", canRetry: false));
        }
        world.StopCut();
        world.WalkTo(P.From(point), sprint ? cfg.WalkSpeed * 1.5 : cfg.WalkSpeed, () => { });
        return Task.FromResult(SkillResult.Ok());
    }

    public Task<SkillResult> GetUpAsync(CancellationToken token)
    {
        Calls["get up"] = Calls.GetValueOrDefault("get up") + 1;
        if (!world.Down)
        {
            return Task.FromResult(SkillResult.Failed("pas à terre", canRetry: false));
        }
        world.GetUp();
        return Task.FromResult(SkillResult.Ok());
    }

    public Task<SkillResult> SignOutViaMenuAsync(CancellationToken token)
    {
        Calls["déconnexion par le menu"] = Calls.GetValueOrDefault("déconnexion par le menu") + 1;
        world.SignedIn = false;
        world.DisconnectedAt = world.Now;
        world.StopCut();
        world.StopWalking();
        world.Tally.Events.Add((world.Now, "déconnexion par le menu", "fuite ratée : le bot déconnecte le personnage"));
        return Task.FromResult(SkillResult.Ok());
    }

    // ---------- savoir-faire du cycle (modules : chariot et chèvre, trajets, dépôt) ----------

    // Chariot sorti (Maj + V) et lâché, chèvre sortie (touche 0, Q-043). Chariot sorti mais loin : le personnage va le chercher.
    public Task<SkillResult> EnsureVehiclesOutAsync(CancellationToken token) => Run("sortir chariot et chèvre", token, tcs =>
    {
        void Goat()
        {
            if (world.Goat is { Out: false } g)
            {
                world.After(TimeSpan.FromSeconds(2), () =>
                {
                    g.Out = true;
                    g.Pos = world.Me + new P(0, -1);
                    world.Touch();
                    tcs.TrySetResult(SkillResult.Ok());
                });
                return;
            }
            tcs.TrySetResult(SkillResult.Ok());
        }
        void Cart()
        {
            if (world.Cart.Held)
            {
                world.Cart.Held = false; // Maj + B : lâché à côté
                world.Touch();
            }
            if (!world.Cart.Out)
            {
                world.After(TimeSpan.FromSeconds(2), () =>
                {
                    world.Cart.Out = true;
                    world.Cart.Pos = world.Me + new P(1, 0);
                    world.Touch();
                    Goat();
                });
                return;
            }
            Goat();
        }
        var far = world.Cart.Out ? world.Cart.Pos.DistanceTo(world.Me) : 0;
        if (far > 60)
        {
            tcs.TrySetResult(SkillResult.Failed($"chariot sorti à {far:0} cases : trop loin pour aller le chercher", canRetry: false));
            return;
        }
        if (far > 3)
        {
            WalkRoute(Toward(world.Me, world.Cart.Pos, 1.5), cfg.WalkSpeed, Cart);
            return;
        }
        Cart();
    });

    // Long trajet : prend le chariot (Maj + B), étapes de 30 cases au plus, contourne l'eau profonde, lâche le chariot à
    // l'arrivée. Pannes : blocage (pas de côté puis nouvel essai, 3 fois par étape), marche figée.
    public Task<SkillResult> TravelToAsync(TravelTarget target, CancellationToken token) => Run($"trajet vers {target.Name}", token, tcs =>
    {
        var dest = target.Position is { } p ? P.From(p) : world.Riverwood;
        if (world.Down)
        {
            tcs.TrySetResult(SkillResult.Failed("personnage à terre", canRetry: false));
            return;
        }
        var legs = Route(world.Me, dest);
        var leg = 0;
        var tries = 0;
        void Next()
        {
            if (leg >= legs.Count)
            {
                world.Cart.Held = false; // lâché à côté
                world.Touch();
                tcs.TrySetResult(SkillResult.Ok());
                return;
            }
            var to = legs[leg];
            if (world.HangNextWalk)
            {
                world.HangNextWalk = false;
                world.Tally.Events.Add((world.Now, "marche figée", "trajet : la marche ne finit jamais"));
                return;
            }
            if (world.StuckNextWalk)
            {
                world.StuckNextWalk = false;
                world.Tally.Events.Add((world.Now, "bloqué", "trajet : bloqué contre un obstacle"));
                tries++;
                if (tries > 3)
                {
                    tcs.TrySetResult(SkillResult.Failed("trajet bloqué 3 fois sur la même étape", canRetry: true));
                    return;
                }
                var side = new P(world.Random() * 4 - 2, world.Random() * 4 - 2);
                world.WalkTo(world.Me + side, world.Cart.Held ? cfg.CartSpeed : cfg.WalkSpeed, Next);
                return;
            }
            tries = 0;
            leg++;
            world.WalkTo(to, world.Cart.Held ? cfg.CartSpeed : cfg.WalkSpeed, Next);
        }
        void Take()
        {
            if (world.Cart.Out)
            {
                world.Cart.Held = true; // Maj + B
                world.Touch();
            }
            Next();
        }
        if (world.Cart.Out && world.Cart.Pos.DistanceTo(world.Me) > 3)
        {
            WalkRoute(Toward(world.Me, world.Cart.Pos, 1.5), cfg.WalkSpeed, Take);
            return;
        }
        Take();
    });

    // Marche par étapes qui contournent l'eau profonde, sans panne.
    private void WalkRoute(P to, double speed, Action done)
    {
        var legs = new Queue<P>(Route(world.Me, to));
        void Next()
        {
            if (legs.Count == 0)
            {
                done();
                return;
            }
            world.WalkTo(legs.Dequeue(), speed, Next);
        }
        Next();
    }

    // Étapes de 30 cases au plus ; une étape qui traverse l'eau profonde passe par un coin de la mare.
    private List<P> Route(P from, P to)
    {
        var points = new List<P> { from };
        foreach (var w in world.Water.Where(w => w.Crosses(from, to)))
        {
            P[] corners = [new(w.E1 - 2, w.N1 - 2), new(w.E2 + 2, w.N1 - 2), new(w.E1 - 2, w.N2 + 2), new(w.E2 + 2, w.N2 + 2)];
            var best = corners.Where(c => !w.Crosses(from, c) && !w.Crosses(c, to)).OrderBy(c => from.DistanceTo(c) + c.DistanceTo(to)).FirstOrDefault();
            points.Add(best);
        }
        points.Add(to);
        var legs = new List<P>();
        for (var i = 1; i < points.Count; i++)
        {
            var a = points[i - 1];
            var b = points[i];
            var n = Math.Max(1, (int)Math.Ceiling(a.DistanceTo(b) / 30));
            for (var k = 1; k <= n; k++)
            {
                legs.Add(a + (b - a) * (k / (double)n));
            }
        }
        return legs;
    }

    // Dépôt : troncs dans le Cargo Stockpile, le reste (sac sauf nourriture et outils, chèvre) dans le Settlement Stash.
    // Un objet à la fois (1,5 s), preuve : totaux avant = après.
    public Task<SkillResult> DepositAsync(CancellationToken token) => Run("dépôt", token, tcs =>
    {
        if (world.Me.DistanceTo(world.Riverwood) > 6)
        {
            tcs.TrySetResult(SkillResult.Failed($"pas à Riverwood ({world.Me.DistanceTo(world.Riverwood):0} cases du dépôt)", canRetry: false));
            return;
        }
        if (!world.Cart.Out || world.Cart.Pos.DistanceTo(world.Me) > 6)
        {
            tcs.TrySetResult(SkillResult.Failed("chariot pas à côté du personnage à Riverwood", canRetry: false));
            return;
        }
        var queue = new Queue<Action>();
        string? full = null;
        foreach (var box in world.Cart.Slots.Where(b => b.Qty > 0))
        {
            queue.Enqueue(() =>
            {
                if (cfg.StashCargoSlots > 0 && world.Stockpile.Values.Sum() + box.Qty > cfg.StashCargoSlots * cfg.StashCargoSlotCapacity)
                {
                    full = "Settlement Stash plein (cases de cargo)";
                    return;
                }
                world.Stockpile[box.Item] = world.Stockpile.GetValueOrDefault(box.Item) + box.Qty;
                world.Tally.LogsDeposited += box.Qty;
                box.Qty = 0;
            });
        }
        void ToStash(List<Stack> from, Stack s)
        {
            if (!(cfg.StashSlotVolume > 0 ? world.AddToStash(s.Item, s.Qty) : world.AddTo(world.Stash, world.StashSlots, s.Item, s.Qty)))
            {
                full = "Settlement Stash plein";
                return;
            }
            if (SimWorld.IsFood(s.Item) || SimWorld.IsTool(s.Item))
            {
                world.Tally.FoodOrToolsDeposited += s.Qty;
            }
            world.Tally.ItemsDeposited += s.Qty;
            from.Remove(s);
        }
        foreach (var s in world.Bag.Where(s => !SimWorld.IsFood(s.Item) && !SimWorld.IsTool(s.Item)).ToList())
        {
            queue.Enqueue(() => ToStash(world.Bag, s));
        }
        foreach (var s in world.Cart.Items.ToList())
        {
            queue.Enqueue(() => ToStash(world.Cart.Items, s));
        }
        if (world.Goat is { } g)
        {
            foreach (var s in g.Items.ToList())
            {
                queue.Enqueue(() => ToStash(g.Items, s));
            }
        }
        void Next()
        {
            if (full is not null)
            {
                tcs.TrySetResult(SkillResult.Failed(full, canRetry: false));
                return;
            }
            if (queue.Count == 0)
            {
                world.Tally.Deposits++;
                world.Touch();
                tcs.TrySetResult(SkillResult.Ok());
                return;
            }
            world.After(TimeSpan.FromSeconds(1.5), () =>
            {
                queue.Dequeue()();
                world.Touch();
                Next();
            });
        }
        Next();
    });
}
