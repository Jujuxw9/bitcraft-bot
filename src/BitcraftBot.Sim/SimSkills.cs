using BitcraftBot.Core.Logging;
using BitcraftBot.Engine;
using BitcraftBot.Server.Aim;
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

    // Comme la fenêtre : écran qui refuse les gestes (ScreenGate sur l'écran simulé).
    public string? ScreenRefusal => Screen.WhyNot() ?? Screen.KeyWait;

    // 24/12 : écran du jeu et ses pannes, joué avec les vraies règles d'écran du bot.
    private SimScreen? _screen;

    public SimScreen Screen => _screen ??= new SimScreen(world, cfg, WaitAsync);

    // Famille « plantage » : processus du jeu fermé. Comme la fenêtre (CurrentGame() null, ActionController « jeu introuvable »),
    // échec durable sans rien envoyer.
    internal SkillResult? GameGone() => world.GameClosed || world.GameLoading
        ? SkillResult.Failed("jeu introuvable", canRetry: false) with { NotSent = true }
        : null;

    // Geste refusé par l'écran avant tout envoi (WaitGestureAsync de la fenêtre) : null = permis.
    private async Task<SkillResult?> ScreenRefusalAsync(string what, CancellationToken token)
    {
        if (GameGone() is { } gone)
        {
            return gone;
        }
        // Fenêtres d'un dépôt coupé : fermées avant tout autre geste (MainWindow.CloseLeftoverDepositAsync).
        if (what != "dépôt" && _depot is { } depot && await depot.CloseLeftoverAsync(what, token) is { } left)
        {
            return left with { Reason = $"{what} : {left.Reason}" };
        }
        if (await Screen.ReadyAsync(token) is { } why)
        {
            world.Tally.Events.Add((world.Now, "écran : geste refusé", $"{what} : {why}"));
            return SkillResult.Failed($"{what} : pas envoyé ({why})", canRetry: true) with { NotSent = true };
        }
        return null;
    }

    // Tronçon par la grande carte (plus de 3 cases) ou clic au sol, avant la marche elle-même. null = parti.
    public async Task<SkillResult?> LegScreenAsync(string what, double distance, CancellationToken token)
    {
        if (WalkRule.For(distance) != WalkMeans.LongTrajet)
        {
            return await ScreenRefusalAsync(what, token);
        }
        if (GameGone() is { } gone)
        {
            return gone;
        }
        if (_depot is { } depot && await depot.CloseLeftoverAsync(what, token) is { } left)
        {
            return left with { Reason = $"{what} : {left.Reason}" };
        }
        var (ok, sent, why) = await Screen.MapLegAsync(token);
        if (ok)
        {
            return null;
        }
        world.Tally.Events.Add((world.Now, "écran : tronçon raté", $"{what} : {why}"));
        return SkillResult.Failed($"{what} : pas arrivé ({why})", canRetry: true) with { NotSent = !sent };
    }

    private (string Name, Task Task)? _current;

    // Nom du geste en cours, null si le dernier est fini (lu par le monde, sur le même fil que le moteur).
    public string? ActiveGesture => _current is { } c && !c.Task.IsCompleted ? c.Name : null;

    // Nombre de gestes par type (bilan).
    public Dictionary<string, int> Calls { get; } = [];

    // Horloge virtuelle : une attente s'inscrit avec son heure de réveil ; le lanceur (PumpAsync) avance jusqu'au réveil le
    // plus proche, une fois que tout ce qui pouvait tourner a tourné. Avant (22/12), chaque attente avançait elle-même
    // l'horloge : deux boucles en même temps (moteur et long trajet) la faisaient courir, et un calcul un peu long du trajet
    // passait pour des minutes de marche figée. Tout tourne sur un seul fil : même graine = même nuit.
    private readonly PriorityQueue<TaskCompletionSource, (DateTimeOffset Due, long Order)> _sleepers = new();
    private readonly Queue<Action> _ready = new();
    private long _order;

    public Task WaitAsync(TimeSpan duration, CancellationToken token)
    {
        if (token.IsCancellationRequested)
        {
            return Task.FromCanceled(token);
        }
        var tcs = new TaskCompletionSource();
        _sleepers.Enqueue(tcs, (world.Now + duration, _order++));
        if (token.CanBeCanceled)
        {
            var registration = token.Register(() => Post(() => tcs.TrySetCanceled(token)));
            tcs.Task.ContinueWith(_ => registration.Dispose(), CancellationToken.None, TaskContinuationOptions.ExecuteSynchronously, TaskScheduler.Default);
        }
        return tcs.Task;
    }

    // Fin d'un geste : jamais à l'intérieur d'un pas du monde, mais juste après, par le lanceur.
    public void Post(Action action) => _ready.Enqueue(action);

    // Fait tourner le moteur et le monde jusqu'à la fin de la tâche.
    public void Pump(Task until)
    {
        while (!until.IsCompleted)
        {
            if (_ready.TryDequeue(out var action))
            {
                action();
                continue;
            }
            if (!_sleepers.TryDequeue(out var sleeper, out var at))
            {
                throw new InvalidOperationException("simulateur : plus aucune attente en cours et la tâche n'est pas finie");
            }
            if (sleeper.Task.IsCompleted)
            {
                continue;
            }
            if (at.Due > world.Now)
            {
                world.Advance(at.Due - world.Now);
                AfterWait?.Invoke();
            }
            _ready.Enqueue(() => sleeper.TrySetResult());
        }
    }

    private Task<SkillResult> Run(string name, CancellationToken token, Action<GestureEnd> start, Action? onCancel = null)
    {
        Calls[name] = Calls.GetValueOrDefault(name) + 1;
        Gesture = name;
        var tcs = new GestureEnd(this);
        if (world.SafetyHalt is { } halt)
        {
            tcs.TrySetResult(SkillResult.Halted(halt));
            return tcs.Task;
        }
        if (GameGone() is { } gone)
        {
            tcs.TrySetResult(gone);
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
    public async Task<SkillResult> WalkNearAsync(NearbyResource resource, CancellationToken token)
    {
        if (await LegScreenAsync("marche vers l'arbre", world.Me.DistanceTo(P.From(resource.Position)), token) is { } refused)
        {
            return refused;
        }
        return await WalkNearCoreAsync(resource, token);
    }

    private Task<SkillResult> WalkNearCoreAsync(NearbyResource resource, CancellationToken token) => Run("marche vers l'arbre", token, tcs =>
    {
        var to = world.Landing(Toward(world.Me, P.From(resource.Position), 2));
        if (world.HangNextWalk)
        {
            world.HangNextWalk = false;
            world.Tally.Events.Add((world.Now, "marche figée", "la marche ne finit jamais (clic perdu)"));
            return; // rien ne finit le geste : seul son délai maximal l'arrête
        }
        if (world.Trajets?.Bute(world.Me, to, world.Cart.Held) is { } bute)
        {
            world.WalkTo(bute, cfg.WalkSpeed, () => world.After(TimeSpan.FromSeconds(3), () => tcs.TrySetResult(SkillResult.Failed("bloqué contre un obstacle", canRetry: true))));
            return;
        }
        if (world.StuckNextWalk)
        {
            world.StuckNextWalk = false;
            world.Tally.Events.Add((world.Now, "bloqué", "personnage bloqué contre un obstacle à mi-chemin"));
            world.WalkTo(Toward(world.Me, to, world.Me.DistanceTo(to) / 2), cfg.WalkSpeed,
                () => world.After(TimeSpan.FromSeconds(3), () => tcs.TrySetResult(SkillResult.Failed("bloqué contre un obstacle", canRetry: true))));
            return;
        }
        world.WalkTo(to, (world.Cart.Held ? cfg.CartSpeed : cfg.WalkSpeed) / Screen.Slow, () => tcs.TrySetResult(SkillResult.Ok()));
    });

    // Premier coup : le personnage s'approche seul (≤ 10 cases), contour vert (raté au hasard), puis la coupe commence.
    public async Task<SkillResult> FirstHitAsync(NearbyResource resource, CancellationToken token)
    {
        // W puis M : refusés tant que l'écran n'est pas « en jeu ».
        if (await ScreenRefusalAsync("premier coup (W)", token) is { } refused)
        {
            return refused;
        }
        return await FirstHitCoreAsync(resource, token);
    }

    private Task<SkillResult> FirstHitCoreAsync(NearbyResource resource, CancellationToken token) => Run("premier coup", token, tcs =>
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
            world.After(TimeSpan.FromSeconds((1.2 + cfg.ChooseSeconds) * Screen.Slow), () =>
            {
                if (world.Random() < cfg.HitMissChance || world.Hidden(tree) || Screen.CameraBlocked())
                {
                    tcs.TrySetResult(SkillResult.Failed("contour vert pas vu", canRetry: true));
                    return;
                }
                // Comme la fenêtre (MainWindow.FirstHit, juste avant M) : la cible relue sur le serveur doit être encore permise (25/12,
                // coupe dur 74005 : arbre planté à 1,8 case pendant la visée, puis touché par le M raté).
                if (HarvestTargets.Refusal(tree.Kind, world.Snapshot?.Resources.FirstOrDefault(r => r.EntityId == tree.Id)) is { } gone)
                {
                    tcs.TrySetResult(SkillResult.Failed($"« {resource.Name} » n'est plus permis ou plus là juste avant M ({gone})", canRetry: true));
                    return;
                }
                // 25/12 : comme la fenêtre (MainWindow.FirstHit) : M envoyé, aucune récolte (ou autre chose lancé) : la fenêtre bloque ses
                // gestes et l'arrêt est définitif (CycleRestart, BlockHalt). Éteint d'office (SimConfig.FirstHitBlockChance).
                if (world.Misses(cfg.FirstHitBlockChance, "premier coup bloquant : M sans récolte"))
                {
                    world.BlockHalt = "premier coup : M sans récolte, vérifier le jeu";
                    tcs.TrySetResult(SkillResult.Halted(world.BlockHalt));
                    return;
                }
                // Famille « coupe » : la souris peut toucher un autre arbre (voisin, ou devant sur la ligne de visée).
                var touched = world.AimRedirect?.Invoke(tree) ?? tree;
                // Le geste ne sait pas quel arbre la souris a touché : il rend celui qu'il visait. Outil cassé : le coup part, rien ne porte.
                world.StartCut(touched);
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

    public async Task<SkillResult> RepositionAsync(NearbyResource resource, ServerPosition? cart, CancellationToken token)
    {
        if (await ScreenRefusalAsync("replacement", token) is { } refused)
        {
            return refused;
        }
        return await RepositionCoreAsync(resource, cart, token);
    }

    private Task<SkillResult> RepositionCoreAsync(NearbyResource resource, ServerPosition? cart, CancellationToken token) => Run("replacement", token, tcs =>
    {
        var tree = P.From(resource.Position);
        var away = cart is { } c ? tree - P.From(c) : world.Me - tree;
        var len = away.Length < 0.01 ? 1 : away.Length;
        var to = tree + away * (2.5 / len);
        if (WalkRule.DryTargets(world.Me.Server, [to.Server], world.BotTerrainCell).Count == 0)
        {
            tcs.TrySetResult(SkillResult.Failed("nage ou escalade sur le chemin", canRetry: true));
            return;
        }
        world.WalkTo(to, cfg.WalkSpeed, () => tcs.TrySetResult(SkillResult.Ok()));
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
        // Comme la fenêtre (ClickGroundAsync) : un clic au sol à 6 cases au plus vers le point, jamais par l'eau profonde.
        var me = world.Me.Server;
        var dry = WalkRule.FleeTargets(me, WalkRule.GroundTargets(me, point, WalkRule.FleeSteps), world.BotTerrainCell, out _);
        if (dry.Count == 0)
        {
            return Task.FromResult(SkillResult.Failed("nage ou escalade sur le chemin", canRetry: true));
        }
        world.StopCut();
        var to = P.From(dry[0]);
        // Chariot tiré : sa vitesse, sans sprint.
        world.WalkTo(to, world.Cart.Held ? cfg.CartSpeed : sprint ? cfg.WalkSpeed * cfg.SprintFactor : cfg.WalkSpeed, () => { });
        return Task.FromResult(SkillResult.Ok());
    }

    public Task LetGoCartAsync(CancellationToken token) => Keeper.LetGoToFleeAsync(token);

    public Task RegrabCartAsync(CancellationToken token) => Keeper.RegrabAfterDeathAsync(token);

    public Task<SkillResult> GetUpAsync(CancellationToken token)
    {
        Calls["get up"] = Calls.GetValueOrDefault("get up") + 1;
        if (!world.Down)
        {
            return Task.FromResult(SkillResult.Failed("pas à terre", canRetry: false));
        }
        if (world.SafetyHalt is { } halt)
        {
            return Task.FromResult(SkillResult.Halted(halt));
        }
        if (!world.CanGetUp)
        {
            return Task.FromResult(SkillResult.Failed("« Get Up » pas encore permis (15 s à terre)", canRetry: true));
        }
        // Famille « dangers » : clic sur « Get Up » sans effet (bouton pas trouvé, clic perdu) ; la fenêtre ne voit pas de preuve
        // sur le serveur et le dit (MainWindow.Cycle.cs, EngineGetUpAsync).
        if (world.Misses(cfg.GetUpLostChance, "« Get Up » sans effet"))
        {
            return Task.FromResult(SkillResult.Failed("« Get Up » pas reconnu avec certitude ou pas de preuve sur le serveur", canRetry: true));
        }
        world.GetUp();
        return Task.FromResult(SkillResult.Ok());
    }

    public Task<SkillResult> SignOutViaMenuAsync(CancellationToken token)
    {
        Calls["déconnexion par le menu"] = Calls.GetValueOrDefault("déconnexion par le menu") + 1;
        // Comme la vraie fenêtre (MainWindow.Cycle.cs) : bouton pas repéré, rien n'est fait.
        if (!cfg.MenuSignOut)
        {
            world.Tally.Events.Add((world.Now, "déconnexion par le menu", "fuite ratée : geste pas codé dans la fenêtre, le personnage reste en jeu"));
            return Task.FromResult(SkillResult.Failed("déconnexion par le menu : à calibrer avec Julien (bouton pas repéré)", canRetry: false));
        }
        world.SignedIn = false;
        world.DisconnectedAt = world.Now;
        world.StopCut();
        world.StopWalking();
        world.Tally.Events.Add((world.Now, "déconnexion par le menu", "fuite ratée : le bot déconnecte le personnage"));
        return Task.FromResult(SkillResult.Ok());
    }

    // ---------- savoir-faire du cycle (modules : chariot et chèvre, trajets, dépôt) ----------

    // Chariot et chèvre : le VRAI VehicleKeeper du moteur ; le simulateur ne joue que les touches et la marche (SimVehicles).
    private VehicleKeeper? _keeper;

    public VehicleKeeper Keeper => _keeper ??= new VehicleKeeper(new SimVehicles(world, this, cfg), new SimVehicles(world, this, cfg),
        () => world.Snapshot?.Position, WaitAsync, () => world.Now, (l, m) => TripLog?.Invoke(l, m)) { UseGoat = () => cfg.UseGoat };

    // Ancienne fenêtre (avant la relecture du 22/12) : marche par la grande carte seulement, refusée à 3 cases ou moins.
    public bool OldAppWalk { get; init; }

    public Task<SkillResult> EnsureVehiclesOutAsync(CancellationToken token)
    {
        Calls["sortir chariot et chèvre"] = Calls.GetValueOrDefault("sortir chariot et chèvre") + 1;
        Gesture = "sortir chariot et chèvre";
        var task = Keeper.EnsureVehiclesOutAsync(token);
        _current = ("sortir chariot et chèvre", task);
        return task;
    }

    public LongTrip Trip => _trip ??= new LongTrip(world, new SimTrip(world, cfg, this), WaitAsync, (l, m) => TripLog?.Invoke(l, m),
        new LongTripSettings { DepotFallback = (world.StashAt.E, world.StashAt.N) });

    public void AvoidWhenPossible(Func<IReadOnlyList<AvoidSpot>> spots) => Trip.AvoidWhenPossible = spots;

    // Journal du moteur (lanceur), pour le vrai long trajet.
    public Action<LogLevel, string>? TripLog { get; set; }

    private LongTrip? _trip;

    // Long trajet : le VRAI LongTrip du moteur (chemin hexagonal sur le relief, tronçons vérifiés par PathCheck, chariot
    // contrôlé à chaque tronçon). Le simulateur ne joue que les gestes de la fenêtre : un tronçon (WalkLegAsync), Maj+B.
    public Task<SkillResult> TravelToAsync(TravelTarget target, CancellationToken token)
    {
        Calls[$"trajet vers {target.Name}"] = Calls.GetValueOrDefault($"trajet vers {target.Name}") + 1;
        Gesture = $"trajet vers {target.Name}";
        if (world.Down)
        {
            return Task.FromResult(SkillResult.Failed("personnage à terre", canRetry: false));
        }
        var task = Trip.TravelToAsync(target, token);
        _current = ($"trajet vers {target.Name}", task);
        return task;
    }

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
            var ok = corners.Where(c => !w.Crosses(from, c) && !w.Crosses(c, to)).OrderBy(c => from.DistanceTo(c) + c.DistanceTo(to)).ToList();
            if (ok.Count > 0)
            {
                points.Add(ok[0]);
                continue;
            }
            // Aucun coin seul : deux coins (le plus proche du départ, puis celui qui voit l'arrivée).
            var first = corners.Where(c => !w.Crosses(from, c)).OrderBy(c => from.DistanceTo(c)).FirstOrDefault();
            if (first == default)
            {
                continue;
            }
            var second = corners.Where(c => !w.Crosses(first, c) && !w.Crosses(c, to)).OrderBy(c => c.DistanceTo(to)).FirstOrDefault();
            points.Add(first);
            if (second != default)
            {
                points.Add(second);
            }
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
    public async Task<SkillResult> DepositAsync(CancellationToken token)
    {
        if (await ScreenRefusalAsync("dépôt", token) is { } refused)
        {
            return refused;
        }
        if (cfg.DepositWindows)
        {
            return await WindowDepositAsync(token);
        }
        return await DepositCoreAsync(token);
    }

    // 24/12, famille « depot » : la vraie procédure du dépôt sur des fenêtres simulées (Depot/SimDepot.cs).
    private Depot.SimDepot? _depot;

    public Depot.SimDepot WindowDeposit => _depot ??= new Depot.SimDepot(world, cfg, this) { Log = (l, m) => TripLog?.Invoke(l, m) };

    private async Task<SkillResult> WindowDepositAsync(CancellationToken token)
    {
        Calls["dépôt"] = Calls.GetValueOrDefault("dépôt") + 1;
        Gesture = "dépôt";
        if (world.SafetyHalt is { } halt)
        {
            return SkillResult.Halted(halt);
        }
        if (GameGone() is { } gone)
        {
            return gone;
        }
        var task = WindowDeposit.RunAsync(token);
        _current = ("dépôt", task);
        var r = await task;
        if (r.IsOk)
        {
            world.Tally.Deposits++;
        }
        return r;
    }

    private Task<SkillResult> DepositCoreAsync(CancellationToken token) => Run("dépôt", token, tcs =>
    {
        // Distance au stash (là où le trajet mène, DepotFallback = StashAt), pas au centre de la Riverwood simulée, 2 cases plus loin :
        // arrivé à 3 cases du but (ArrivalCells), le bot pouvait être à plus de 6 cases du centre (2 nuits sur 400, faux défaut).
        if (world.Me.DistanceTo(world.StashAt) > 6)
        {
            tcs.TrySetResult(SkillResult.Failed($"pas à Riverwood ({world.Me.DistanceTo(world.StashAt):0} cases du stash)", canRetry: true));
            return;
        }
        // Jeu (22/12, fil « dépôt au stash ») : M sur le stash fait marcher jusqu'à lui (2 petites cases de son empreinte) puis
        // ouvre ; les fenêtres du chariot et de la chèvre ne servent qu'à 10 petites cases au plus du personnage.
        var atStash = world.StashAt + (world.Me - world.StashAt) * (0.7 / Math.Max(0.7, world.Me.DistanceTo(world.StashAt)));
        world.Me = atStash;
        if (world.Cart.Held)
        {
            world.Cart.Pos = world.Me;
        }
        if (!world.Cart.Out || SimVehicles.Hex(world.Cart.Pos, world.Me) > 10)
        {
            // Chariot trop loin : réessayable, comme dans la fenêtre (DepositProcedure, « dépôt partiel »), et vu après la marche
            // jusqu'au stash : le serveur montre alors la nouvelle position du personnage.
            var fail = world.Cart.Out
                ? SkillResult.Failed($"chariot à {SimVehicles.Hex(world.Cart.Pos, world.Me):0.0} petites cases du personnage au stash (fenêtre utilisable à 10)", canRetry: true)
                : SkillResult.Failed("chariot rangé à Riverwood", canRetry: false);
            world.Touch();
            world.After(TimeSpan.FromSeconds(4), () => tcs.TrySetResult(fail));
            return;
        }
        if (world.Misses(cfg.StashMissChance, "le Settlement Stash ne s'ouvre pas"))
        {
            world.Touch();
            world.After(TimeSpan.FromSeconds(20), () => tcs.TrySetResult(SkillResult.Failed("le Settlement Stash ne s'ouvre pas", canRetry: true)));
            return;
        }
        var queue = new Queue<Action>();
        string? full = null;
        var missed = 0;
        // Chèvre à côté (6 cases) : sa cargaison se dépose aussi.
        var goatBoxes = world.Goat is { Out: true } gc && SimVehicles.Hex(gc.Pos, world.Me) <= 10 ? gc.Cargo : [];
        foreach (var box in world.Cart.Slots.Concat(goatBoxes).Where(b => b.Qty > 0))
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
            if (queue.Count == 0 && missed > 0)
            {
                world.Touch();
                tcs.TrySetResult(SkillResult.Failed($"dépôt partiel : {missed} pile(s) pas parties", canRetry: true));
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
                var move = queue.Dequeue();
                if (world.Misses(cfg.PileMissChance, "une pile ne part pas dans le stash"))
                {
                    missed++;
                }
                else
                {
                    move();
                }
                world.Touch();
                Next();
            });
        }
        Next();
    });
}

// Ce que la fenêtre fait pour le long trajet (ITripServices), joué dans le monde inventé.
public sealed class SimTrip(SimWorld world, SimConfig cfg, SimSkills skills) : ITripServices
{
    public Func<int, int, (short Elevation, short Water)?> Terrain(double east, double north, double radius) => world.BotTerrainCell;

    // Comme la fenêtre (processus BitCraft absent) : jeu planté ou pas encore relancé.
    public bool GameGone() => world.GameClosed;

    // Un tronçon par la grande carte. Pannes : blocage (le personnage s'arrête à mi-chemin), marche figée, chariot coincé.
    public async Task<SkillResult> WalkLegAsync(double east, double north, CancellationToken token)
    {
        if (skills.GameGone() is { } gone)
        {
            return gone;
        }
        if (!world.Down && world.SignedIn
            && await skills.LegScreenAsync($"tronçon vers N {north:0}, E {east:0}", world.Me.DistanceTo(new P(east, north)), token) is { } refused)
        {
            return refused;
        }
        return await WalkLegCoreAsync(east, north, token);
    }

    private Task<SkillResult> WalkLegCoreAsync(double east, double north, CancellationToken token)
    {
        var tcs = new GestureEnd(skills);
        token.Register(() =>
        {
            world.StopWalking();
            tcs.TrySetCanceled(token);
        });
        var to = new P(east, north);
        if (world.Down || !world.SignedIn)
        {
            tcs.TrySetResult(SkillResult.Failed("personnage à terre ou déconnecté", canRetry: false));
            return tcs.Task;
        }
        if (world.HangNextWalk)
        {
            world.HangNextWalk = false;
            world.Tally.Events.Add((world.Now, "marche figée", "tronçon : la marche ne finit jamais"));
            return tcs.Task;
        }
        if (world.Cart.Held && world.CartStuckNextTrip)
        {
            // Chariot coincé (rocher, pente). Dans le jeu, tiré, il ne reste jamais seul derrière : le personnage est « monté », il se bloque avec
            // lui (seuls une descente, une mort ou une déconnexion les séparent).
            world.CartStuckNextTrip = false;
            world.StuckNextWalk = true;
            world.Tally.Events.Add((world.Now, "chariot coincé", "personnage bloqué avec son chariot pendant un tronçon"));
        }
        var speed = (world.Cart.Held ? cfg.CartSpeed : cfg.WalkSpeed) / skills.Screen.Slow;
        // 27/12 : pas joignable tout droit : le jeu fait lui-même le détour (GameWalk), case par case ; les pannes l'arrêtent sur ce chemin.
        var straight = PathCheck.CheckLeg(world.Me.E, world.Me.N, east, north, world.BotTerrainCell, GameWalk.MaxLeg + 2).Allowed;
        var route = straight ? null : GameWalk.Path(PathCheck.CellOf(world.Me.E, world.Me.N), PathCheck.CellOf(east, north), world.BotTerrainCell, world.Cart.Held);
        void Bump() => tcs.TrySetResult(SkillResult.Failed("bloqué contre un obstacle", canRetry: true));
        var stuck = world.StuckNextWalk;
        if (stuck)
        {
            world.StuckNextWalk = false;
            world.Tally.Events.Add((world.Now, "bloqué", "tronçon : bloqué contre un obstacle à mi-chemin"));
        }
        void Walk(int i)
        {
            var next = route is null || i >= route.Count - 1 ? to : CenterOf(route[i]);
            if (world.Trajets?.Bute(world.Me, next, world.Cart.Held) is { } bute)
            {
                world.WalkTo(bute, speed, Bump);
            }
            else if (stuck && (route is null || i >= route.Count * 0.4))
            {
                world.WalkTo(world.Me + (next - world.Me) * 0.4, speed, Bump);
            }
            else if (route is null || i >= route.Count - 1)
            {
                world.WalkTo(route is null ? world.Landing(to) : to, speed, () => tcs.TrySetResult(SkillResult.Ok()));
            }
            else
            {
                world.WalkTo(next, speed, () => Walk(i + 1));
            }
        }
        static P CenterOf((int E, int N) c)
        {
            var (e, n) = PathCheck.CenterOf(c.E, c.N);
            return new P(e, n);
        }
        Walk(0);
        return tcs.Task;
    }

    public ServerPosition? Goat => world.Goat is { Out: true } g ? g.Pos.Server : null;

    // Comme la fenêtre : écran qui refuse les gestes (ScreenGate sur l'écran simulé).
    public string? GesturesRefused() => skills.Screen.WhyNot();

    public ServerPosition? Stash => world.StashAt.Server;

    // Comme la fenêtre : prise et lâcher du chariot par le module chariot et chèvre.
    public Task<SkillResult> TakeCartAsync(CancellationToken token) => skills.Keeper.TakeCartAsync(token);

    public Task<SkillResult> DropCartAsync(CancellationToken token) => skills.Keeper.DropCartAsync(token);
}

// Ce que la fenêtre fait pour le module chariot et chèvre (IVehicleView + IVehicleSkills), joué dans le monde inventé.
public sealed class SimVehicles(SimWorld world, SimSkills skills, SimConfig cfg) : IVehicleView, IVehicleSkills
{
    public IReadOnlyList<VehicleInfo> Vehicles
    {
        get
        {
            // Même lecture (et même retard) que l'instantané du serveur.
            var c = ((IWorldView)world).Cart;
            var list = new List<VehicleInfo>
            {
                new(SimWorld.CartId, 1, "", VehicleKind.Cart, c is not null, c?.Position, c?.Held == true, null) { Cargo = c },
            };
            if (world.Goat is { } g)
            {
                list.Add(new(SimWorld.GoatId, 2, "", VehicleKind.Goat, g.Out, g.Out ? g.Pos.Server : null, g.Mounted, cfg.GoatFollows)
                {
                    Cargo = g.Out ? new CartInfo(SimWorld.GoatId, g.Pos.Server, g.Mounted, g.Cargo.Count(b => b.Qty > 0), g.Cargo.Length, g.Cargo.Count(b => b.Qty < b.Cap))
                    {
                        ProvenEmpty = g.Cargo.Length > 0 && g.Cargo.All(b => b.Qty <= 0),
                    } : null,
                });
            }
            return list;
        }
    }

    public bool? FillVehicleFirst => true;

    // Touche : le geste rend la main tout de suite ; l'effet vient un peu plus tard (KeyDelayMax), ou jamais (KeyLostChance).
    // whyNot : contrôle juste avant la touche, comme la fenêtre ; une raison = touche pas envoyée.
    private async Task<SkillResult> Press(string key, Action act, Func<string?>? whyNot = null)
    {
        if (skills.GameGone() is { } gone)
        {
            return gone;
        }
        if (await skills.Screen.ReadyAsync(CancellationToken.None) is { } screen)
        {
            world.Tally.Events.Add((world.Now, "écran : geste refusé", $"touche {key} : {screen}"));
            return SkillResult.Failed($"touche pas envoyée : {screen}", canRetry: true);
        }
        if (whyNot?.Invoke() is { } why)
        {
            return SkillResult.Failed($"touche pas envoyée : {why}", canRetry: true);
        }
        if (!world.Misses(cfg.KeyLostChance, $"touche {key} envoyée, le jeu ne fait rien"))
        {
            world.KeyEffect(act);
        }
        world.Touch();
        return SkillResult.Ok();
    }

    // Maj+V, comme le jeu : le chariot sort sur la case du personnage ; déjà sorti à 10 petites cases au plus, il est rangé (chargé, le jeu
    // ouvre une fenêtre : rien ici, et c'est une anomalie du bot). Monté, le serveur refuse.
    public Task<SkillResult> DeployCartAsync(Func<string?> whyNot, CancellationToken token) => Press("Maj+V", CartKey, whyNot);

    public Task<SkillResult> StoreCartAsync(Func<string?> whyNot, CancellationToken token) => Press("Maj+V", CartKey, whyNot);

    private void CartKey()
    {
        if (world.Cart.Held || world.Goat is { Mounted: true })
        {
            return;
        }
        if (!world.Cart.Out)
        {
            world.Cart.Out = true;
            world.Cart.Pos = world.Me + new P(0.1, 0);
        }
        else if (world.Cart.Slots.Any(s => s.Qty > 0))
        {
            world.Tally.Anomaly(world.Now, "maj+v", "Maj+V sur un chariot chargé : fenêtre « Store deployable »");
        }
        else if (Hex(world.Cart.Pos, world.Me) <= 10)
        {
            world.Cart.Out = false;
        }
    }

    // 25/12 : comme la fenêtre (MainWindow.Cycle.cs, GoatSlotRefusal) : touche 0 pas envoyée, refus durable. Éteint d'office (SimConfig).
    private SkillResult? GoatKeyRefused() =>
        world.Misses(cfg.GoatKeyRefusedChance, "touche 0 refusée par la fenêtre : page de la barre d'action pas lue")
            ? SkillResult.Failed("touche 0 : page de la barre d'action pas lue à l'écran", canRetry: false)
            : null;

    // Touche 0 : la chèvre sort et suit.
    public Task<SkillResult> DeployGoatAsync(CancellationToken token) => GoatKeyRefused() is { } refused ? Task.FromResult(refused) : Press("0", () =>
    {
        if (world.Goat is { Out: false } g)
        {
            g.Out = true;
            g.Pos = world.Me + new P(cfg.GoatDropE, cfg.GoatDropN);
        }
    });

    // Touche 0 sur la chèvre sortie, tout près : rangée. Le bot ne le demande que si elle est vide.
    public Task<SkillResult> StoreGoatAsync(Func<string?> whyNot, CancellationToken token) => GoatKeyRefused() is { } refused ? Task.FromResult(refused) : Press("0", () =>
    {
        if (world.Goat is { Out: true } g && g.Pos.Server.HexDistanceTo(world.Me.Server) <= VehicleRule.StoreReach)
        {
            g.Out = false;
        }
    }, whyNot);

    // Maj+B, comme le jeu (22/12) : descend de la chèvre montée ; lâche le chariot tiré ; sinon prend le véhicule à soi le plus
    // proche (capacité > 0 : chariot et chèvre, capacité 1) à MountRadius petites cases au plus, en distance hexagonale du jeu.
    // Chèvre la plus proche : le personnage la monte, pas de chariot. À égalité : la chèvre (cas défavorable, ordre du client inconnu).
    // Plus loin que la portée : la touche ne fait rien.
    public Task<SkillResult> ToggleCartAsync(Func<string?> whyNot, CancellationToken token) => Press("Maj+B", () =>
    {
        world.BoardKeys++;
        if (world.Goat is { Mounted: true } on)
        {
            on.Mounted = false;
            world.Me = on.Pos + new P(0.4, 0);
            return;
        }
        if (world.Cart.Held && world.Misses(cfg.DropRefusedChance, "lâcher refusé par le serveur (place encombrée ou dénivelé)"))
        {
            return;
        }
        if (world.Cart.Held)
        {
            // Le personnage descend à la place du conducteur, à côté du chariot (distance exacte : à vérifier en jeu).
            world.Cart.Held = false;
            world.Me = world.Cart.Pos + new P(0.4, 0);
            return;
        }
        var cart = world.Cart.Out ? Hex(world.Cart.Pos, world.Me) : double.MaxValue;
        var goat = world.Goat is { Out: true } g ? Hex(g.Pos, world.Me) : double.MaxValue;
        if (Math.Min(cart, goat) > cfg.MountRadius)
        {
            return;
        }
        if (goat <= cart)
        {
            world.Goat!.Mounted = true;
            world.Me = world.Goat.Pos;
            world.GoatMounts++;
            world.Tally.Events.Add((world.Now, "maj+b", $"Maj+B : chèvre montée (chèvre à {goat:0.0}, chariot à {cart:0.0} petites cases)"));
            return;
        }
        world.Me = world.Cart.Pos;
        world.Cart.Held = true;
        world.Cart.Pos = world.Me;
        if (cfg.GoatFollows && world.Goat is { Out: true } f)
        {
            world.FollowGoat(f);
        }
    }, whyNot);

    // Distance du jeu en petites cases (le plus grand écart sur les trois axes de l'hexagone).
    public static double Hex(P a, P b) => HeadingTracker.HexDistance(WorldGeometry.OfMoving(a.Server), WorldGeometry.OfMoving(b.Server));

    // Marche comme la fenêtre (relecture du 22/12) : sur place sous 1 case, clic au sol jusqu'à 3 cases, long trajet au-delà.
    // Ancienne fenêtre (OldAppWalk) : grande carte seulement, qui refuse un but à 3 cases ou moins de l'icône du joueur.
    public Task<SkillResult> WalkToAsync(ServerPosition target, CancellationToken token)
    {
        var goal = P.From(target);
        // Comme la fenêtre (MainWindow.Cycle.cs, WalkToAsync) : le moyen de marche se choisit sur la position lue sur le
        // serveur, pas sur la vraie (qui a pu avancer pendant un retard de lecture).
        var d = (world.Snapshot?.Position is { } seen ? P.From(seen) : world.Me).DistanceTo(goal);
        if (skills.OldAppWalk && d <= WalkRule.GroundCases)
        {
            return Task.FromResult(SkillResult.Failed($"grande carte : but à {d:0.0} cases, trop près de l'icône du joueur", canRetry: true));
        }
        if (!skills.OldAppWalk && WalkRule.For(d) == WalkMeans.LongTrajet)
        {
            return skills.Trip.RunAsync(new LongTripRequest(target.ScreenEast, target.ScreenNorth, $"marche jusqu'à {target.ScreenText}",
                WithCart: world.Cart.Held), token);
        }
        if (d < WalkRule.HereCases)
        {
            return Task.FromResult(SkillResult.Ok());
        }
        var tcs = new GestureEnd(skills);
        token.Register(() =>
        {
            world.StopWalking();
            tcs.TrySetCanceled(token);
        });
        // But occupé (sur le chariot ou la chèvre) : le personnage s'arrête à une case. But libre (la place où il est descendu, à 0,4 case) : il y va.
        var taken = (world.Cart.Out && world.Cart.Pos.DistanceTo(goal) < 0.39) || (world.Goat is { Out: true } gt && gt.Pos.DistanceTo(goal) < 0.39);
        var stop = !taken ? goal : d > 1 ? world.Me + (goal - world.Me) * ((d - 1) / d) : world.Me;
        // Comme la fenêtre : relief pas lu, eau profonde ou marche trop haute sur le chemin, le clic n'est pas fait.
        if (WalkRule.DryTargets(world.Me.Server, [stop.Server], world.BotTerrainCell).Count == 0)
        {
            return Task.FromResult(SkillResult.Failed("nage, escalade ou relief pas lu sur le chemin", canRetry: true));
        }
        // Sol couvert au but : la fenêtre clique plus court d'une demi-case (WalkRule.GroundSteps). Une fois sur quatre, ESTIMÉ.
        if (cfg.WalkError > 0 && d > 1 && world.Misses(0.25, "clic au sol plus court d'une demi-case (sol couvert)"))
        {
            stop += (world.Me - stop) * (0.5 / Math.Max(0.5, world.Me.DistanceTo(stop)));
        }
        // Famille « trajets » : clic au sol sans effet (SUPPOSÉ : la fenêtre voit en 3 s que le personnage ne part pas), ou butée.
        if (world.Trajets is { } tr && tr.ClicPerdu())
        {
            world.After(TimeSpan.FromSeconds(3), () => tcs.TrySetResult(SkillResult.Failed("clic au sol sans effet : le personnage ne part pas", canRetry: true)));
            return Drive(tcs.Task, token);
        }
        if (world.Trajets?.Bute(world.Me, stop, world.Cart.Held) is { } bute)
        {
            world.WalkTo(bute, world.Cart.Held ? cfg.CartSpeed : cfg.WalkSpeed, () => tcs.TrySetResult(SkillResult.Failed("bloqué contre un obstacle", canRetry: true)));
            return Drive(tcs.Task, token);
        }
        world.WalkTo(stop, world.Cart.Held ? cfg.CartSpeed : cfg.WalkSpeed, () => tcs.TrySetResult(SkillResult.Ok()));
        return Drive(tcs.Task, token);
    }

    // Le module attend ce geste sans faire avancer l'horloge : le geste la fait avancer lui-même (2 min au plus).
    private async Task<SkillResult> Drive(Task<SkillResult> gesture, CancellationToken token)
    {
        for (var i = 0; i < 240 && !gesture.IsCompleted; i++)
        {
            await skills.WaitAsync(TimeSpan.FromSeconds(0.5), token).ConfigureAwait(false);
        }
        if (!gesture.IsCompleted)
        {
            world.StopWalking();
            return SkillResult.Failed("marche courte pas finie en 2 min", canRetry: true);
        }
        return await gesture.ConfigureAwait(false);
    }
}

// Fin d'un geste, rendue au moteur par le lanceur (SimSkills.Pump), sur le fil unique du simulateur.
public sealed class GestureEnd(SimSkills skills)
{
    private readonly TaskCompletionSource<SkillResult> _tcs = new();

    public Task<SkillResult> Task => _tcs.Task;

    public void TrySetResult(SkillResult result) => skills.Post(() => _tcs.TrySetResult(result));

    public void TrySetCanceled(CancellationToken token) => skills.Post(() => _tcs.TrySetCanceled(token));
}
