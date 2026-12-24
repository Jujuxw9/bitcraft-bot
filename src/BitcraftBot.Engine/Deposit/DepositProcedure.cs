using System.Text;
using BitcraftBot.Core.Logging;
using BitcraftBot.GameData;
using BitcraftBot.Server.World;

namespace BitcraftBot.Engine.Deposit;

// Chantier 6 (21/12) : le dépôt au Settlement Stash, comme un savoir-faire du cycle (ISkills.DepositAsync). Il est appelé par la
// boucle (WoodCycleLoop) une fois le bot arrivé à Riverwood, sous ctx.GestureAsync : les gardes (F8, panne du serveur) annulent
// son jeton. Étapes :
// 1. Préparer : trouver le stash, lister ce qu'il faut ranger (sac + chariot + chèvre ; nourriture et outils du sac gardés).
// 2. Aller au stash s'il est loin (dernier trajet en ville).
// 3. Ouvrir le stash (fenêtre vue à l'écran).
// 4. Ranger chaque pile, une par une ; preuve lue sur le serveur : la source baisse ET le stash monte.
// 5. Fermer.
// 6. Bilan : pour chaque objet, total avant (sources + stash) = total après, et aucun nouveau sac au sol.
// Rend Ok seulement si tout est rangé et prouvé ; Failed réessayable sinon (la boucle refait une fois) ; Failed NON réessayable
// si le stash est introuvable ou si des objets ont peut-être été perdus (il faut que Julien regarde).
public sealed class DepositProcedure(
    IDepositWorld world,
    IDepositSkills skills,
    DepositPlanner planner,
    Func<TimeSpan, CancellationToken, Task> wait,
    Func<DateTimeOffset> now,
    Action<LogLevel, string>? log = null,
    Func<int, bool, string>? itemName = null,
    // Bilan du matin : troncs (cargo) dont l'arrivée au stash vient d'être prouvée.
    Action<int>? trunksStored = null,
    // Cueillette : tout ce qui est rangé compte, pas seulement le cargo.
    bool countItems = false,
    // Repas au stash (22/12, éteint par défaut) : aliments du jeu, et ce qu'on sait déjà du geste. Null : jamais de reprise.
    IReadOnlyDictionary<int, FoodInfo>? foods = null,
    MealRestockState? meals = null,
    GoatDepositState? goat = null)
{
    // Distance au centre du bâtiment visée par le trajet. Serveur : 2 cases de l'EMPREINTE ; empreinte du stash : à vérifier en jeu.
    public static double ReachTiles { get; set; } = 2.0;

    // Preuve d'arrivée : personnage à moins de ArrivedTiles du centre (marge pour l'empreinte). À vérifier en jeu.
    // Relecture du 22/12 : 6 → 12 petites cases. Le long trajet se dit arrivé à 3 cases de l'écran (9 petites cases) et ne
    // repart plus : entre 6 et 9, le dépôt échouait à chaque essai. M sur le stash finit la marche tout seul.
    public static double ArrivedTiles { get; set; } = 12.0;

    public static readonly TimeSpan TravelMax = TimeSpan.FromMinutes(5);
    // M fait marcher jusqu'à la porte avant d'ouvrir (StashOpenWait) : 50 s, petit pas et 11 points survolés compris.
    public static readonly TimeSpan OpenMax = TimeSpan.FromSeconds(50);
    // Chèvre chargée encore en chemin : attente avant de lister ce qu'il faut ranger.
    public static readonly TimeSpan GoatWait = TimeSpan.FromSeconds(20);
    public static readonly TimeSpan StoreMax = TimeSpan.FromSeconds(25);
    public static readonly TimeSpan ProofWait = TimeSpan.FromSeconds(5);
    public static readonly TimeSpan Poll = TimeSpan.FromMilliseconds(250);
    // La boucle coupe le dépôt à 10 min : après Budget, plus de nouvelle pile ; on ferme et on rend « partiel » (réessayable).
    public static readonly TimeSpan Budget = TimeSpan.FromMinutes(8);
    public const int OpenTries = 3;
    // Gestes sans progrès de suite pour une ligne (un objet d'une source) ; un geste qui range une pile remet à zéro.
    public const int StoreTries = 2;
    // E-012 : aliment cueilli qui manque au bilan : mangé pendant le dépôt (une série de repas), jusqu'à cette quantité.
    public const int EatenMax = 20;
    // Trois piles de suite refusées : stash plein : on arrête de ranger. Compté à part pour les objets et le cargo : ce sont des
    // cases différentes du stash (64 et 16), l'un peut être plein et l'autre vide.
    public const int FailuresInARow = 3;

    // Le sac seul n'a pas pu être rangé (stash plein d'objets, cases mal lues) : la récolte continue s'il a encore tant de cases libres.
    public const int BagRoomToGoOn = 6;

    // Total trop petit au bilan : le serveur est peut-être en retard ; relu pendant ce temps avant de parler de perte (arrêt de la nuit).
    public static readonly TimeSpan LossWait = TimeSpan.FromSeconds(15);

    // Repas au stash : temps donné à toute la reprise ; elle ne commence pas après Budget.
    public static readonly TimeSpan MealsMax = TimeSpan.FromSeconds(60);

    // Dernier bilan (pour le rapport d'essai), une ligne par étape.
    public IReadOnlyList<string> Report => _report;

    private readonly List<string> _report = [];
    private DateTimeOffset _deadline;
    // Déjà dit au bilan pendant ce dépôt, par objet, toutes sources.
    private readonly Dictionary<(int ItemId, bool IsCargo), int> _stored = [];

    public async Task<SkillResult> RunAsync(CancellationToken token)
    {
        _report.Clear();
        _stored.Clear();
        _deadline = now() + Budget;
        // 1. Préparer.
        if (world.Stash is not { } site)
        {
            return Fail("Settlement Stash introuvable sur le serveur (banque où Julien a son inventaire personnel : l'ouvrir une fois à la main)", false);
        }
        // Chariot pas ramené (chèvre chargée plus près que lui) : la chèvre et le sac sont vidés quand même ; vide, elle ne gêne plus sa reprise.
        string? cartAway = null;
        if (world.LoadedCartOutOfReach)
        {
            Note(LogLevel.Info, "Dépôt : chariot chargé hors de portée : ramené avant de ranger.");
            var bring = await Gesture(t => skills.BringCartAsync(t), TravelMax, token).ConfigureAwait(false);
            if (bring.Outcome == SkillOutcome.Halted)
            {
                return bring;
            }
            if (!bring.IsOk || world.LoadedCartOutOfReach)
            {
                cartAway = $"chariot chargé hors de portée du dépôt ({bring.Reason ?? "encore trop loin"})";
                Note(LogLevel.Alerte, $"Dépôt : {cartAway} : le reste est rangé d'abord.");
            }
        }
        var goatAway = false;
        if (world.LoadedGoatOutOfReach)
        {
            var goatEnd = now() + GoatWait;
            while (world.LoadedGoatOutOfReach && now() < goatEnd)
            {
                await wait(Poll, token).ConfigureAwait(false);
            }
            goatAway = world.LoadedGoatOutOfReach;
            if (goatAway)
            {
                Note(LogLevel.Alerte, "Dépôt : chèvre chargée encore hors de portée : son contenu attend le prochain dépôt.");
            }
        }
        var plan = planner.Plan(world.Sources);
        if (plan.Count == 0)
        {
            if (cartAway is not null)
            {
                return Fail(cartAway, true);
            }
            if (goatAway && goat is { } g && ++g.Misses == 1)
            {
                return Fail("chèvre chargée hors de portée, rien d'autre à ranger", true);
            }
            Note(LogLevel.Info, "Dépôt : rien à ranger (seulement nourriture et outils).");
            return SkillResult.Ok();
        }
        var before = Snapshot(plan);
        Note(LogLevel.Info, $"Dépôt : {plan.Count} piles à ranger ({Describe(plan)}).");

        // 2. Aller au stash.
        // Chariot à portée d'ici mais pas du stash : M fait marcher jusqu'au stash, et sa fenêtre ne servirait plus. Il est rapproché avant.
        var cartFar = cartAway is null && CartFromStash(site) is > SettlementStash.VehicleReach and var d0 ? d0 : (double?)null;
        if (cartFar is { } away)
        {
            Note(LogLevel.Info, $"Dépôt : chariot à {away:0.0} petites cases du stash : rapproché avant d'ouvrir.");
        }
        if (!Arrived(site) || cartFar is not null)
        {
            var go = await Gesture(t => skills.GoToAsync(site.Position, ReachTiles, t), TravelMax, token).ConfigureAwait(false);
            if (go.Outcome == SkillOutcome.Halted)
            {
                return go;
            }
            if (!Arrived(site))
            {
                return Fail($"pas arrivé au Settlement Stash ({(go.IsOk ? "trajet fini mais trop loin, serveur" : go.Reason)}), à {Distance(site):0.0} cases", true);
            }
            Note(LogLevel.Info, $"Dépôt : à {Distance(site):0.0} cases du stash (serveur).");
            if (CartFromStash(site) is > SettlementStash.VehicleReach and var still)
            {
                Note(LogLevel.Alerte, $"Dépôt : chariot encore à {still:0.0} petites cases du stash ({go.Reason ?? "pas mieux possible"}).");
            }
        }

        // 3. Ouvrir.
        SkillResult open = SkillResult.Failed("pas essayé", true);
        for (var i = 0; i < OpenTries; i++)
        {
            open = await Gesture(t => skills.OpenStashAsync(site, t), OpenMax, token).ConfigureAwait(false);
            if (open.IsOk || open.Outcome == SkillOutcome.Halted || !open.CanRetry)
            {
                break;
            }
        }
        if (open.Outcome == SkillOutcome.Halted)
        {
            return open;
        }
        if (!open.IsOk)
        {
            return Fail($"le Settlement Stash ne s'ouvre pas : {open.Reason}", open.CanRetry);
        }
        Note(LogLevel.Info, "Dépôt : stash ouvert.");
        // Seulement maintenant : les sacs au sol sont lus autour du personnage ; un vieux sac près du stash, vu en arrivant, n'est pas une perte.
        var bagsBefore = MyGroundBags();

        // 4. Ranger.
        var failed = new List<string>();
        if (cartAway is not null)
        {
            failed.Add(cartAway);
        }
        // Lignes de la chèvre laissées à cause de sa fenêtre ou de sa distance (jamais à cause d'un refus du stash).
        var goatOnly = 0;
        // Lignes du sac laissées, quelle que soit la raison.
        var bagOnly = 0;
        // Vrai tant que tout le cargo laissé l'est à cause de la chèvre : avec toutes les cases d'objets du stash prises, des OBJETS laissés
        // (sac ou véhicule) ne sont pas une raison d'arrêter la nuit si les troncs rentrent (tests corsés du dépôt, 24/12).
        var cargoAllIn = true;
        if (goatAway && goat is not null)
        {
            failed.Add("contenu de la chèvre (hors de portée)");
            goatOnly++;
        }
        var inARow = new Dictionary<bool, int> { [false] = 0, [true] = 0 };
        // Véhicules où le geste ne peut pas se faire (fenêtre pas ouverte ou cachée, titre pas lu, véhicule parti) : leurs autres lignes sont sautées, sans compter comme
        // des refus du stash : le sac et l'autre véhicule sont rangés quand même.
        var blocked = new HashSet<ulong>();
        SkillResult? halted = null;
        // Troncs refusés par le stash lui-même (pas une fenêtre ni un véhicule parti).
        var cargoRefused = new HashSet<int>();
        foreach (var move in plan)
        {
            var fromBag = move.Source.Kind == SourceKind.Sac ? 1 : 0;
            if (now() >= _deadline)
            {
                failed.Add($"{Label(move)} (pas essayé : temps du dépôt écoulé)");
                bagOnly += fromBag;
                cargoAllIn &= !move.IsCargo;
                continue;
            }
            if (Gone(move))
            {
                // Véhicule plus à portée ou plus lu : laissé, ce n'est pas un refus du stash.
                failed.Add($"{Label(move)} (laissé : {move.Source.Label} plus à portée)");
                bagOnly += fromBag;
                cargoAllIn &= !move.IsCargo || move.Source.Kind == SourceKind.Chevre;
                goatOnly += move.Source.Kind == SourceKind.Chevre ? 1 : 0;
                continue;
            }
            if (blocked.Contains(move.Source.Inventory.EntityId))
            {
                failed.Add($"{Label(move)} (pas essayé : fenêtre inutilisable)");
                cargoAllIn &= !move.IsCargo || move.Source.Kind == SourceKind.Chevre;
                goatOnly += move.Source.Kind == SourceKind.Chevre ? 1 : 0;
                continue;
            }
            if (inARow[move.IsCargo] >= FailuresInARow)
            {
                failed.Add($"{Label(move)} (pas essayé : {FailuresInARow} refus de suite, stash plein ?)");
                bagOnly += fromBag;
                cargoAllIn &= !move.IsCargo;
                continue;
            }
            var (done, moved, stop, noWindow) = await StoreAsync(move, before, token).ConfigureAwait(false);
            if (stop is not null)
            {
                halted = stop;
                break;
            }
            if (done)
            {
                inARow[move.IsCargo] = 0;
                continue;
            }
            if (noWindow && move.Source.Kind != SourceKind.Sac)
            {
                blocked.Add(move.Source.Inventory.EntityId);
                goatOnly += move.Source.Kind == SourceKind.Chevre ? 1 : 0;
            }
            else
            {
                inARow[move.IsCargo] = moved > 0 ? 0 : inARow[move.IsCargo] + 1;
                if (move.IsCargo)
                {
                    cargoRefused.Add(move.ItemId);
                }
            }
            failed.Add($"{Label(move)} : {moved} rangés sur {move.Quantity}");
            bagOnly += fromBag;
            cargoAllIn &= !move.IsCargo || noWindow && move.Source.Kind == SourceKind.Chevre;
        }

        // Objets qui manquent au total (sources + stash). Une source qui n'est plus lue (véhicule sorti de la zone) ne compte ni avant
        // ni après : pas de fausse « perte ».
        Dictionary<(int, bool), string> Missing()
        {
            var present = world.Sources.Select(x => x.Inventory.EntityId).ToHashSet();
            var after = Snapshot(plan);
            return plan.Select(m => (m.ItemId, m.IsCargo)).Distinct()
                .Select(k => (k, Before: before.Total(k, present), After: after.Total(k, present)))
                .Where(x => x.After < x.Before - (plan.Any(m => m.Edible && (m.ItemId, m.IsCargo) == x.k) ? EatenMax : 0))
                .ToDictionary(x => x.k, x => $"{ItemLabel(x.k.ItemId, x.k.IsCargo)} : {x.Before} avant, {x.After} après");
        }
        Dictionary<(int, bool), string>? early = null;
        if (halted is null && inARow.Values.All(n => n < FailuresInARow) && MealsAllowed(token))
        {
            // Relevé aussi AVANT la reprise de repas : un plat repris puis mangé n'est pas une perte du dépôt.
            early = Missing();
            await TakeMealsAsync(token).ConfigureAwait(false);
        }

        // 5. Fermer (sauf arrêt : le jeton est annulé, le geste ne partirait pas).
        if (halted is null && !token.IsCancellationRequested)
        {
            var close = await Gesture(t => skills.CloseAsync(t), OpenMax, token).ConfigureAwait(false);
            if (!close.IsOk)
            {
                Note(LogLevel.Alerte, $"Dépôt : fermeture pas vue ({close.Reason}).");
            }
        }
        if (halted is not null)
        {
            return halted;
        }

        // 6. Bilan lu sur le serveur.
        // Avec une reprise de repas, une perte doit se voir avant ET après elle (avant seulement : le serveur était en retard).
        List<string> Lost() => Missing().Where(x => early is null || early.ContainsKey(x.Key)).Select(x => x.Value).ToList();
        var lost = Lost();
        for (var end = now() + LossWait; lost.Count > 0 && now() < end; lost = Lost())
        {
            await wait(Poll, token).ConfigureAwait(false);
        }
        var newBags = MyGroundBags().Except(bagsBefore).Count();
        if (lost.Count > 0 || newBags > 0)
        {
            return Fail($"total avant ≠ total après, objets peut-être perdus : {string.Join(" ; ", lost)}{(newBags > 0 ? $" ; {newBags} nouveau(x) sac(s) au sol" : "")}", false);
        }
        if (world.StashInventory is null)
        {
            return Fail("dépôt pas prouvé : inventaire du Settlement Stash pas lu sur le serveur", false);
        }
        if (goat is not null)
        {
            goat.Misses = goatOnly > 0 ? goat.Misses + 1 : 0;
            // Stash sans case d'objets libre : les objets laissés (sac ET véhicules) comptent comme un sac pas vidé. Les troncs, eux, doivent tous être rangés.
            var itemsLeft = cartAway is null && cargoAllIn && failed.Count > goatOnly && NoFreeItemPocket(world.StashPockets);
            goat.BagMisses = bagOnly > 0 && failed.Count == bagOnly + goatOnly || itemsLeft ? goat.BagMisses + 1 : 0;
        }
        if (failed.Count > 0 && failed.Count == goatOnly && goat is { Misses: > 1 })
        {
            Note(LogLevel.Alerte, $"Dépôt fini, sauf la chèvre ({string.Join(" ; ", failed)}) : la récolte continue, nouvel essai au prochain dépôt.");
            return SkillResult.Ok();
        }
        // Chariot vidé, sac pas rangé mais loin d'être plein : rien ne tombera au sol (la coupe s'arrête avant le sac plein). Même chose pour
        // des objets du chariot refusés par un stash sans case d'objets libre : ils attendent dans le chariot, les troncs sont rangés.
        if (goat is { BagMisses: > 1 } && (goatOnly == 0 || goat.Misses > 1) && world.Snapshot?.BagFreeSlots >= BagRoomToGoOn)
        {
            Note(LogLevel.Alerte, $"Dépôt fini, sauf {(failed.Count == bagOnly + goatOnly ? "le sac" : "des objets (troncs tous rangés)")} ({string.Join(" ; ", failed)}{(NoFreeItemPocket(world.StashPockets) ? " ; toutes les cases d'objets du stash sont prises, à vider" : "")}) : "
                + $"{world.Snapshot.BagFreeSlots} cases libres dans le sac, la récolte continue.");
            return SkillResult.Ok();
        }
        if (failed.Count > 0)
        {
            var full = cargoRefused.Count > 0 && cargoRefused.All(id => NoCargoRoom(world.StashPockets, id));
            return Fail($"dépôt partiel{(full ? ", stash plein (plus de place pour ce cargo)" : NoFreeItemPocket(world.StashPockets) ? ", toutes les cases d'objets du stash sont prises (à vider)" : "")} : {string.Join(" ; ", failed)}", true) with { StashFull = full };
        }
        Note(LogLevel.Info, $"Dépôt fini et prouvé : {Describe(plan)} ; total avant = total après pour chaque objet.");
        return SkillResult.Ok();
    }

    // Range un objet d'une source, pile par pile (un geste = une pile). done = source vide et tout arrivé au stash (serveur) ;
    // moved = quantité prouvée rangée. Au plus StoreTries gestes de suite sans progrès, et piles + StoreTries gestes en tout.
    private async Task<(bool Done, int Moved, SkillResult? Stop, bool NoWindow)> StoreAsync(DepositMove move, Counts before, CancellationToken token)
    {
        var sourceStart = SourceCount(move);
        var stashStart = StashCount(move);
        var maxGestures = StackCount(move) + StoreTries;
        string? why = null;
        var noProgress = 0;
        var noWindow = false;
        var anyDone = false;
        var told = 0;
        // Un TRANSFER vide tout un véhicule d'un coup : compté depuis le début du dépôt, pas depuis le début de cette ligne.
        var key = (move.ItemId, move.IsCargo);
        var others = _stored.GetValueOrDefault(key);
        // Dit au bilan au fur et à mesure : un arrêt au milieu du dépôt ne perd pas les piles déjà rangées.
        void Tell()
        {
            var proven = Math.Max(0, Math.Min(before.BySource.GetValueOrDefault((move.Source.Inventory.EntityId, move.ItemId, move.IsCargo)) - SourceCount(move),
                StashCount(move) - before.Stash.GetValueOrDefault(key) - others));
            if ((move.IsCargo || countItems) && proven > told)
            {
                trunksStored?.Invoke(proven - told);
                told = proven;
                _stored[key] = others + told;
            }
        }
        try
        {
            for (var gestures = 0; gestures < maxGestures && noProgress < StoreTries && SpareCount(move) > 0 && now() < _deadline; gestures++)
            {
                var sourceBefore = SourceCount(move);
                var stashBefore = StashCount(move);
                var r = await Gesture(t => skills.StoreAsync(move, t), StoreMax, token).ConfigureAwait(false);
                if (r.Outcome == SkillOutcome.Halted)
                {
                    return (false, 0, r, false);
                }
                if (!r.IsOk)
                {
                    why = r.Reason;
                    noProgress++;
                    if (!r.CanRetry)
                    {
                        noWindow = true;
                        break;
                    }
                    continue;
                }
                anyDone = true;
                // Preuve : la source baisse et le stash monte (le serveur peut répondre en deux messages).
                var end = now() + ProofWait;
                while (!(SourceCount(move) < sourceBefore && StashCount(move) > stashBefore) && now() < end)
                {
                    await wait(Poll, token).ConfigureAwait(false);
                }
                Tell();
                if (SourceCount(move) < sourceBefore)
                {
                    noProgress = 0;
                }
                else
                {
                    noProgress++;
                    why = "pile encore dans la source après le geste";
                }
            }
        }
        finally
        {
            // Aussi quand F8, une garde ou le délai coupe le geste juste après le rangement.
            Tell();
        }
        var left = SourceCount(move);
        var arrived = StashCount(move) - stashStart;
        var moved = Math.Max(0, Math.Min(sourceStart - left, arrived));
        // Tout ce qui devait partir est parti (Keep = 0 : la source est vide) et arrivé.
        if (SpareCount(move) <= 0 && arrived >= sourceStart - left - (move.Edible ? EatenMax : 0))
        {
            Note(LogLevel.Info, $"Dépôt : {Label(move)} rangé ({move.Source.Label} {sourceStart} → {left}, stash +{arrived}, serveur).");
            return (true, moved, null, false);
        }
        Note(LogLevel.Alerte, $"Dépôt : {Label(move)} pas rangé ({why ?? "pas prouvé"} ; {move.Source.Label} {sourceStart} → {left}, stash +{arrived}).");
        // Aucun geste fait (titre pas lu, délai), ou source partie pendant le geste : pas un refus du stash.
        return (false, moved, null, noWindow || !anyDone || Gone(move));
    }

    // Repas au stash : jamais une raison d'échec. Tout ce qui se passe mal ici est écrit au journal, et le dépôt continue. Seul un
    // arrêt demandé (jeton de la boucle) remonte ; une sécurité levée pendant le geste est vue par le geste suivant et les gardes.
    private async Task TakeMealsAsync(CancellationToken token)
    {
        if (foods is null || meals is not { } state)
        {
            return;
        }
        var end = now() + MealsMax;
        try
        {
            for (var i = 0; i < MealRestock.MaxTakes && now() < end; i++)
            {
                var bag = world.BagPockets;
                var stash = world.StashPockets;
                var (take, why) = MealRestock.Next(world.Snapshot?.Satiation, bag, stash, foods, start: i == 0);
                if (take is null)
                {
                    Note(LogLevel.Info, $"Repas au stash : {why}.");
                    return;
                }
                var id = take.Food.ItemId;
                Note(LogLevel.Info, $"Repas au stash : {why} ; je reprends « {take.Food.Name} » (case n° {take.StashPocket + 1} du stash).");
                var r = await Gesture(t => skills.TakeMealAsync(take, t), OpenMax, token).ConfigureAwait(false);
                if (r.Outcome == SkillOutcome.Halted)
                {
                    // Arrêt de sécurité (F8, souris bougée) : pas la faute du geste ; les gardes s'en occupent.
                    return;
                }
                if (!r.IsOk)
                {
                    GiveUp(state, r.Reason ?? "geste raté");
                    return;
                }
                // Preuve : le stash baisse et le sac monte.
                var proofEnd = now() + ProofWait;
                while (!(MealRestock.Count(world.StashPockets, id) < MealRestock.Count(stash, id) && MealRestock.Count(world.BagPockets, id) > MealRestock.Count(bag, id))
                    && now() < proofEnd)
                {
                    await wait(Poll, token).ConfigureAwait(false);
                }
                if (world.StashPockets is { } left && MealRestock.TookSomethingElse(stash!, left, id))
                {
                    state.Off = "le clic a pris un autre objet que le plat visé";
                    Note(LogLevel.Alerte, $"Repas au stash : {state.Off} ; plus de reprise avant le prochain démarrage du bot.");
                    return;
                }
                var got = MealRestock.Count(world.BagPockets, id) - MealRestock.Count(bag, id);
                if (got <= 0)
                {
                    GiveUp(state, "rien n'est arrivé dans le sac (serveur)");
                    return;
                }
                state.Failures = 0;
                Note(LogLevel.Info, $"Repas au stash : {got} × « {take.Food.Name} » dans le sac (serveur).");
            }
        }
        catch (Exception e) when (e is not OperationCanceledException || !token.IsCancellationRequested)
        {
            GiveUp(state, $"erreur : {e.Message}");
        }
    }

    private bool MealsAllowed(CancellationToken token) =>
        foods is { Count: > 0 } && meals is { Off: null } && !token.IsCancellationRequested && now() < _deadline;

    private void GiveUp(MealRestockState state, string why)
    {
        state.Failures++;
        if (state.Failures >= MealRestockState.MaxFailures)
        {
            state.Off = why;
        }
        Note(LogLevel.Alerte, $"Repas au stash : pas repris ({why}). Le dépôt continue{(state.Off is null ? "" : " ; plus d'essai avant le prochain démarrage du bot")}.");
    }

    // Un geste avec son délai : dépassé, son jeton est annulé et c'est un échec réessayable. Jeton de la boucle annulé : l'exception remonte.
    private static async Task<SkillResult> Gesture(Func<CancellationToken, Task<SkillResult>> gesture, TimeSpan max, CancellationToken token)
    {
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(token);
        cts.CancelAfter(max);
        try
        {
            return await gesture(cts.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (!token.IsCancellationRequested)
        {
            return SkillResult.Failed($"geste trop long (plus de {max.TotalSeconds:0} s)", canRetry: true);
        }
        // Jeton de la boucle annulé (gardes ou délai de 10 min) : l'exception remonte, ctx.GestureAsync décide (Halted ou réessai).
    }

    // Poches du stash lues : aucune case de cargo vide, et aucune pile de ce cargo où un de plus tiendrait (une case du stash garde
    // des milliers de troncs : entamée ne veut pas dire pleine). Quelque chose pas lu : on ne sait pas (faux).
    public static bool NoCargoRoom(BagLayout? stash, int itemId) =>
        stash is { CargoPockets: > 0 } s && s.Pockets.Skip(s.ItemPockets).All(p => p.Locked
            || !p.Unreadable && p.Contents is { Quantity: > 0 } c
                && (c.ItemId != itemId || p.Volume > 0 && p.Volume - (long)c.Quantity * Carts.CargoVolume < Carts.CargoVolume));

    // Toutes les cases d'objets du stash sont lues et prises (une pile du même objet peut encore y tenir).
    public static bool NoFreeItemPocket(BagLayout? stash) =>
        stash is { ItemPockets: > 0 } s && s.Pockets.Take(s.ItemPockets).All(p => p.Locked || !p.Unreadable && p.Contents is { Quantity: > 0 });

    private SkillResult Fail(string reason, bool canRetry)
    {
        Note(LogLevel.Alerte, $"Dépôt raté : {reason}.");
        return SkillResult.Failed(reason, canRetry);
    }

    private void Note(LogLevel level, string text)
    {
        _report.Add(text);
        log?.Invoke(level, text);
    }

    private bool Arrived(StashSite site) => Distance(site) <= ArrivedTiles;

    private double? CartFromStash(StashSite site) => world.LoadedCart is { } c ? SettlementStash.GameDistance(c, site.Position) : null;

    private double Distance(StashSite site) =>
        world.Snapshot?.Position is { } p ? p.DistanceTo(site.Position) : double.PositiveInfinity;

    // Véhicule plus à portée ou plus lu : son compte vaut 0 sans qu'il soit vide.
    private bool Gone(DepositMove move) => !world.Sources.Any(s => s.Inventory.EntityId == move.Source.Inventory.EntityId);

    private int SourceCount(DepositMove move) =>
        DepositPlanner.Count(world.Sources.FirstOrDefault(s => s.Inventory.EntityId == move.Source.Inventory.EntityId)?.Inventory,
            move.ItemId, move.IsCargo);

    // Ce qui peut encore partir de la source sans toucher à la quantité gardée.
    private int SpareCount(DepositMove move) => DepositPlanner.Spare(
        world.Sources.FirstOrDefault(s => s.Inventory.EntityId == move.Source.Inventory.EntityId)?.Inventory.Stacks
            .Where(s => s.ItemId == move.ItemId && s.IsCargo == move.IsCargo).Select(s => s.Quantity) ?? [], move.Keep);

    private int StashCount(DepositMove move) => DepositPlanner.Count(world.StashInventory, move.ItemId, move.IsCargo);

    // Quantités par source et dans le stash, pour chaque objet du plan.
    private Counts Snapshot(IReadOnlyList<DepositMove> plan)
    {
        var sources = world.Sources;
        var stash = world.StashInventory;
        var keys = plan.Select(m => (m.ItemId, m.IsCargo)).Distinct().ToList();
        var bySource = new Dictionary<(ulong, int, bool), int>();
        foreach (var src in sources)
        {
            foreach (var k in keys)
            {
                bySource[(src.Inventory.EntityId, k.ItemId, k.IsCargo)] = DepositPlanner.Count(src.Inventory, k.ItemId, k.IsCargo);
            }
        }
        return new Counts(bySource, keys.ToDictionary(k => k, k => DepositPlanner.Count(stash, k.ItemId, k.IsCargo)));
    }

    private sealed record Counts(Dictionary<(ulong Source, int ItemId, bool IsCargo), int> BySource, Dictionary<(int ItemId, bool IsCargo), int> Stash)
    {
        // Total d'un objet : sources présentes + stash.
        public int Total((int ItemId, bool IsCargo) k, IReadOnlySet<ulong> present) =>
            BySource.Where(e => e.Key.ItemId == k.ItemId && e.Key.IsCargo == k.IsCargo && present.Contains(e.Key.Source)).Sum(e => e.Value)
            + Stash.GetValueOrDefault(k);
    }

    private int StackCount(DepositMove move) =>
        world.Sources.FirstOrDefault(s => s.Inventory.EntityId == move.Source.Inventory.EntityId)?.Inventory.Stacks
            .Count(s => s.ItemId == move.ItemId && s.IsCargo == move.IsCargo && s.Quantity > 0) ?? 0;

    private HashSet<ulong> MyGroundBags() =>
        world.Snapshot is { EntityId: { } me } s ? s.GroundBags.Where(b => b.OwnerEntityId == me).Select(b => b.EntityId).ToHashSet() : [];

    private string ItemLabel(int id, bool cargo) => itemName?.Invoke(id, cargo) ?? (cargo ? $"cargo n° {id}" : $"objet n° {id}");

    private string Label(DepositMove m) => $"{m.Quantity} × {ItemLabel(m.ItemId, m.IsCargo)} ({m.Source.Label})";

    private static string Describe(IReadOnlyList<DepositMove> plan)
    {
        var sb = new StringBuilder();
        foreach (var g in plan.GroupBy(m => m.Source.Label))
        {
            sb.Append(sb.Length > 0 ? ", " : "").Append($"{g.Key} : {g.Sum(m => m.Quantity)}");
        }
        return sb.ToString();
    }
}

// Pour un essai seul (sans la boucle) : la même procédure lancée comme une tâche du moteur, sous les gardes.
public sealed class DepositTask(Func<DepositProcedure> create) : BotTask
{
    public override string Name => "Déposer au Settlement Stash";

    public override async Task<TaskEnd> RunAsync(TaskContext ctx)
    {
        await ctx.CheckGuardsAsync().ConfigureAwait(false);
        ctx.BeginStep("Déposer au Settlement Stash");
        var procedure = create();
        var r = await ctx.GestureAsync(t => procedure.RunAsync(t), TimeSpan.FromMinutes(10)).ConfigureAwait(false);
        switch (r.Outcome)
        {
            case SkillOutcome.Ok:
                ctx.EndStep("dépôt prouvé sur le serveur");
                return TaskEnd.Finished("dépôt fini");
            case SkillOutcome.Halted:
                return TaskEnd.Halted(r.Reason ?? "arrêt");
            default:
                ctx.FailStep(r.Reason ?? "raté");
                return TaskEnd.Failed(r.Reason ?? "dépôt raté");
        }
    }
}
