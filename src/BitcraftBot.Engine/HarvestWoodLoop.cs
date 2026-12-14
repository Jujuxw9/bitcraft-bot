using BitcraftBot.Core.Logging;
using BitcraftBot.Server.World;

namespace BitcraftBot.Engine;

// Première tâche (moteur.md, 4) : couper les arbres d'un palier autour du chariot, jusqu'au chariot plein,
// plus d'arbre, trois échecs de suite, F8 ou une garde. Chaque preuve est lue sur l'instantané du serveur,
// jamais sur le seul résultat d'un savoir-faire.
public sealed class HarvestWoodLoop(int tier) : BotTask
{
    // Compteurs affichés.
    public const string TreesCut = "arbres coupés";
    public const string Misses = "coups ratés";
    public const string Neighbours = "voisins pris";

    // Au-delà, le personnage marche d'abord jusqu'à l'arbre.
    public const double ApproachCases = 4;
    public const int MaxFailuresInARow = 3;
    public static readonly TimeSpan BlacklistFor = TimeSpan.FromMinutes(10);
    public static readonly TimeSpan ArriveProof = TimeSpan.FromSeconds(10);
    public static readonly TimeSpan HitProof = TimeSpan.FromSeconds(5);
    // Sans aucun coup (santé qui baisse ou nouveau coup lu) pendant ce temps : coupe bloquée.
    public static readonly TimeSpan CutIdle = TimeSpan.FromMinutes(3);

    public int Tier => tier;

    public override string Name => $"Récolter du bois T{tier}";

    public override async Task<TaskEnd> RunAsync(TaskContext ctx)
    {
        var blacklist = new Dictionary<ulong, DateTimeOffset>();
        var failures = new List<string>();
        // « inventory is full » compte s'il est vu depuis le dernier coup (ou depuis le début de la tâche).
        var lastHit = ctx.Now;

        TaskEnd? Fail(NearbyResource tree, string reason)
        {
            ctx.FailStep(reason);
            blacklist[tree.EntityId] = ctx.Now + BlacklistFor;
            failures.Add($"« {tree.Name} » : {reason}");
            ctx.Count(Misses);
            ctx.Log(LogLevel.Info, $"« {tree.Name} » en liste noire {BlacklistFor.TotalMinutes:0} min ({failures.Count} échec(s) de suite).");
            return failures.Count >= MaxFailuresInARow
                ? TaskEnd.Failed($"{MaxFailuresInARow} échecs de suite : {string.Join(" ; ", failures.TakeLast(MaxFailuresInARow))}")
                : null;
        }

        while (true)
        {
            // 1. Contrôles.
            await ctx.CheckGuardsAsync().ConfigureAwait(false);
            ctx.BeginStep("Contrôles");
            var snap = ctx.World.Snapshot;
            if (snap?.Position is not { } me)
            {
                ctx.FailStep("position du personnage inconnue");
                return TaskEnd.Failed("position du personnage inconnue");
            }
            var cart = ctx.World.Cart;
            if (cart is null)
            {
                ctx.FailStep("aucun chariot sorti");
                return TaskEnd.Failed("aucun chariot sorti : sors le chariot près des arbres");
            }
            var fullSeen = ctx.World.InventoryFullSeen(lastHit);
            if (CartRule.IsFull(cart, fullSeen))
            {
                ctx.EndStep(CartRule.Reason(cart, fullSeen));
                return TaskEnd.Finished(CartRule.Reason(cart, fullSeen));
            }
            ctx.EndStep($"position {me.ScreenText}, chariot {cart.CargoText} à {cart.Position.ScreenDistanceTo(me):0.0} cases");

            // 2. Choisir.
            await ctx.CheckGuardsAsync().ConfigureAwait(false);
            ctx.BeginStep("Choisir un arbre");
            var now = ctx.Now;
            foreach (var expired in blacklist.Where(b => b.Value <= now).Select(b => b.Key).ToList())
            {
                blacklist.Remove(expired);
            }
            var tree = TreeChooser.Choose(snap.Resources, tier, me, cart.Position, blacklist.Keys.ToHashSet());
            if (tree is null)
            {
                ctx.EndStep("aucun arbre trouvé");
                return TaskEnd.Finished("plus d'arbre à portée du chariot");
            }
            ctx.EndStep($"« {tree.Name} » ({tree.Position.ScreenText}) à {tree.Position.ScreenDistanceTo(me):0.0} cases, "
                + $"{tree.Position.ScreenDistanceTo(cart.Position):0.0} du chariot");

            // 3. Approcher.
            if (tree.Position.ScreenDistanceTo(me) > ApproachCases)
            {
                await ctx.CheckGuardsAsync().ConfigureAwait(false);
                ctx.BeginStep($"Approcher « {tree.Name} »");
                var walk = await ctx.GestureAsync(t => ctx.Skills.WalkNearAsync(tree, t)).ConfigureAwait(false);
                if (Ends(walk) is { } walkEnd)
                {
                    ctx.FailStep(walkEnd.Reason);
                    return walkEnd;
                }
                var why = walk.IsOk ? null : walk.Reason ?? "trajet raté";
                if (why is null && !await ctx.WaitForAsync(() => Near(ctx.World.Snapshot, tree) ? WaitSignal.Done : WaitSignal.Pending, ArriveProof).ConfigureAwait(false))
                {
                    why = $"pas arrivé à {ApproachCases:0} cases de l'arbre, ou pas arrêté (serveur)";
                }
                if (why is not null)
                {
                    if (Fail(tree, why) is { } end)
                    {
                        return end;
                    }
                    continue;
                }
                ctx.EndStep($"à {ctx.World.Snapshot?.Position?.ScreenDistanceTo(tree.Position):0.0} cases de l'arbre, arrêté (serveur)");
            }

            // 4. Frapper.
            await ctx.CheckGuardsAsync().ConfigureAwait(false);
            ctx.BeginStep($"Frapper « {tree.Name} »");
            var before = ctx.World.Snapshot?.LastExtract;
            var hitAt = ctx.Now;
            var hit = await ctx.GestureAsync(t => ctx.Skills.FirstHitAsync(tree, t)).ConfigureAwait(false);
            if (Ends(hit) is { } hitEnd)
            {
                ctx.FailStep(hitEnd.Reason);
                return hitEnd;
            }
            NearbyResource? struck = null;
            if (hit.IsOk)
            {
                await ctx.WaitForAsync(() => (struck = Struck(ctx.World.Snapshot, before)) is null ? WaitSignal.Pending : WaitSignal.Done, HitProof).ConfigureAwait(false);
            }
            if (struck is null)
            {
                var why = hit.IsOk ? $"le serveur ne montre aucune récolte sur un arbre T{tier}" : hit.Reason ?? "premier coup raté";
                if (Fail(tree, why) is { } end)
                {
                    return end;
                }
                continue;
            }
            if (hit.HitEntityId is { } said && said != struck.EntityId)
            {
                ctx.Log(LogLevel.Detail, $"Le premier coup annonçait l'entité {said}, le serveur montre « {struck.Name} » : le serveur fait foi.");
            }
            if (struck.EntityId != tree.EntityId)
            {
                ctx.Count(Neighbours);
                ctx.Log(LogLevel.Info, $"Voisin pris : « {struck.Name} » ({struck.Position.ScreenText}) frappé au lieu de « {tree.Name} », même palier : accepté.");
            }
            lastHit = hitAt;
            ctx.EndStep($"récolte de « {struck.Name} » vue sur le serveur");

            // 5. Couper.
            ctx.BeginStep($"Couper « {struck.Name} »");
            var cutting = struck;
            var lastHealth = cutting.Health;
            var lastExtract = ctx.World.Snapshot?.LastExtract;
            var full = false;
            var felled = await ctx.WaitForAsync(() =>
            {
                var s = ctx.World.Snapshot;
                var r = s?.Resources.FirstOrDefault(x => x.EntityId == cutting.EntityId);
                // Arbre tombé d'abord : il est compté, même si son dernier tronc a rempli le chariot.
                if (s is not null && (r is null || r.Health is <= 0))
                {
                    return WaitSignal.Done;
                }
                if (CartRule.IsFull(ctx.World.Cart, ctx.World.InventoryFullSeen(lastHit)))
                {
                    full = true;
                    return WaitSignal.Done;
                }
                if (s is null || r is null)
                {
                    return WaitSignal.Pending;
                }
                var progress = false;
                if (r.Health is { } h && (lastHealth is not { } lh || h < lh))
                {
                    progress = lastHealth is not null;
                    lastHealth = h;
                }
                if (s.LastExtract is { } x && x.Target == cutting.EntityId && !Equals(x, lastExtract))
                {
                    progress = true;
                }
                lastExtract = s.LastExtract;
                return progress ? WaitSignal.Progress : WaitSignal.Pending;
            }, CutIdle).ConfigureAwait(false);
            if (full)
            {
                var reason = CartRule.Reason(ctx.World.Cart, ctx.World.InventoryFullSeen(lastHit));
                ctx.EndStep(reason);
                return TaskEnd.Finished(reason);
            }
            if (!felled)
            {
                if (Fail(cutting, $"coupe bloquée : aucun coup en {CutIdle.TotalMinutes:0} min") is { } end)
                {
                    return end;
                }
                continue;
            }
            ctx.EndStep($"« {cutting.Name} » abattu (plus dans l'instantané, ou santé à 0)");

            // 6. Compter.
            ctx.Count(TreesCut);
            failures.Clear();
        }
    }

    // Halted → arrêt de la tâche ; raté sans nouvel essai possible → arrêt ; sinon null.
    private static TaskEnd? Ends(SkillResult r) => r.Outcome switch
    {
        SkillOutcome.Halted => TaskEnd.Halted(r.Reason ?? "arrêt de sécurité pendant le geste"),
        SkillOutcome.Failed when !r.CanRetry => TaskEnd.Failed(r.Reason ?? "geste impossible"),
        _ => null,
    };

    private static bool Near(PlayerSnapshot? s, NearbyResource tree) =>
        s?.Position is { } p && p.ScreenDistanceTo(tree.Position) <= ApproachCases && s.Walking != true;

    // Arbre du palier que le serveur montre frappé : récolte en cours, ou nouveau coup depuis « before ».
    private NearbyResource? Struck(PlayerSnapshot? s, ExtractInfo? before)
    {
        if (s is null)
        {
            return null;
        }
        var target = s.Action?.Type == "Extract" ? s.Action.Target ?? s.LastExtract?.Target : null;
        if (target is null && s.LastExtract is { } last && !Equals(last, before))
        {
            target = last.Target;
        }
        return target is { } t && s.Resources.FirstOrDefault(r => r.EntityId == t) is { } res
            && ResourceNames.IsTreeTarget(res) && res.Tier == tier ? res : null;
    }
}
