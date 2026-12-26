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
        lock (FlightTimes)
        {
            FlightTimes.Clear();
            CornerChanges.Clear();
        }
    }

    // Dernière fin de la gestion du danger (lieu du danger, mort ou non) : pour ZoneCircuit.NoteDanger.
    public static DangerOutcome? LastOutcome { get; private set; }

    public const string Flights = "fuites";
    public const string DeathsCounter = "morts";
    public const string FleeStep = "Danger : fuir";

    // Plus de fuites que cela en une heure : le coin est trop dangereux, arrêt. (Avant le 21/12 22 h : par tâche, ce qui
    // arrêtait une nuit entière ; simulateur, 7 nuits sur 15.)
    public const int MaxFlightsPerTask = 10;
    public static readonly TimeSpan FlightWindow = TimeSpan.FromHours(1);
    private static readonly List<DateTimeOffset> FlightTimes = [];

    // Tests corsés « dangers » (24/12) : 10 fuites en une heure arrêtaient la NUIT entière (arrêt de sécurité sans relance), souvent
    // pour un seul loup qui rôde près du chariot. Le cycle de bois change plutôt de coin (coin noté dangereux comme après une mort) ;
    // arrêt seulement si cela arrive encore après MaxCornerChanges changements en CornerWindow.
    public const string TooManyFlights = "fuites en moins d'une heure : coin trop dangereux";
    public const int MaxCornerChanges = 3;
    public static readonly TimeSpan CornerWindow = TimeSpan.FromHours(3);
    private static readonly List<DateTimeOffset> CornerChanges = [];

    // Vrai si l'arrêt vient de la limite de fuites et qu'un changement de coin est encore permis : la limite repart de zéro.
    public static bool TryChangeCorner(TaskEnd? stop, DateTimeOffset now) => TryChangeCorner(stop, LastOutcome, now);

    public static bool TryChangeCorner(TaskEnd? stop, DangerOutcome? last, DateTimeOffset now)
    {
        if (stop is null || last is not { Result: DangerResult.Arret } o || !o.Reason.EndsWith(TooManyFlights, StringComparison.Ordinal))
        {
            return false;
        }
        lock (FlightTimes)
        {
            CornerChanges.RemoveAll(t => now - t > CornerWindow || t > now);
            if (CornerChanges.Count >= MaxCornerChanges)
            {
                return false;
            }
            CornerChanges.Add(now);
            FlightTimes.Clear();
            return true;
        }
    }

    // Abri après une fuite réussie : attendre que les abords du chariot (ou du point de reprise) soient libres avant de rendre
    // la main à la boucle, qui y retourne aussitôt. Libre = aucun ennemi agressif à 20 cases ou moins du chariot ni à 14 de moi,
    // pendant 10 s. Au bout de 5 min, une ligne au journal, et on patiente encore, jusqu'à 15 min ; puis on rend la main.
    public const double ClearCells = 20;
    public static readonly TimeSpan ClearStable = TimeSpan.FromSeconds(10);
    public static readonly TimeSpan ShelterRound = TimeSpan.FromMinutes(5);
    public static readonly TimeSpan ShelterMax = TimeSpan.FromMinutes(15);
    public static readonly TimeSpan ShelterPoll = TimeSpan.FromSeconds(2);

    public static bool Handles(TaskEnd end) => end.Kind == StopKind.Attaque;

    // Rend null si le danger est passé (reprendre), sinon la fin de la tâche (arrêt avec la raison).
    // hint : point à fuir si aucun ennemi n'est localisé (arbre en cours, ou position au moment du danger).
    public static async Task<TaskEnd?> RecoverAsync(TaskContext ctx, TaskEnd end, ServerPosition? hint = null)
    {
        // Relecture PR 84 : une sortie sans issue (arrêt de sécurité, gestes pas branchés) ne doit pas garder la fin d'avant.
        LastOutcome = null;
        if (ctx.Skills is not IDangerSkills skills)
        {
            ctx.Log(LogLevel.Alerte, "Danger : gestes de fuite pas branchés dans l'application : arrêt comme avant.");
            return end;
        }
        ctx.BeginStep(FleeStep);
        var handler = new DangerHandler(ctx.World, skills, new ContextLog(ctx), Deaths, Zones);
        var before = Deaths.Count;
        // Chariot tiré : il fuit avec le personnage. Ce sont les abords de l'endroit quitté qui doivent être libres avant de reprendre.
        var left = ctx.World.Snapshot?.Position;
        DangerOutcome outcome;
        try
        {
            outcome = await handler.HandleAsync(ctx.Token, hint).ConfigureAwait(false);
            if (outcome.IsSafe)
            {
                outcome = await ShelterAsync(ctx, handler, skills, ctx.World.Cart is { Held: false } cart ? cart.Position : left ?? hint, outcome).ConfigureAwait(false);
            }
        }
        catch (OperationCanceledException) when (!ctx.Token.IsCancellationRequested)
        {
            ctx.FailStep("fuite arrêtée par un arrêt de sécurité");
            return TaskEnd.Halted("fuite arrêtée par un arrêt de sécurité");
        }
        if (Deaths.Count > before)
        {
            ctx.Count(DeathsCounter, Deaths.Count - before);
        }
        ctx.Count(Flights);
        if (outcome.IsSafe && NoteFlight(ctx.Now) >= MaxFlightsPerTask)
        {
            outcome = outcome with { Result = DangerResult.Arret, Reason = $"{MaxFlightsPerTask} {TooManyFlights}" };
        }
        LastOutcome = outcome;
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

    // Note une fuite et rend le nombre de fuites de la dernière heure (heures futures oubliées : horloges des tests).
    private static int NoteFlight(DateTimeOffset now)
    {
        lock (FlightTimes)
        {
            FlightTimes.Add(now);
            FlightTimes.RemoveAll(t => now - t > FlightWindow || t > now);
            return FlightTimes.Count;
        }
    }

    // À l'abri : attendre que les abords du point de retour (le chariot) soient libres. Un ennemi qui revient me poursuivre :
    // nouvelle fuite (même gestion). Rend la fin de la gestion du danger (sûre, ou arrêt si une nouvelle fuite rate).
    private static async Task<DangerOutcome> ShelterAsync(TaskContext ctx, DangerHandler handler, IDangerSkills skills,
        ServerPosition? back, DangerOutcome outcome)
    {
        var start = ctx.Now;
        DateTimeOffset? clearSince = null;
        var rounds = 0;
        var announced = false;
        var meal = new WaitMeal();
        var mayReach = EnemyReach.Now(ctx.World);
        // Le chariot : il peut y venir en errant pendant l'attente.
        var mayComeTo = new EnemyReach().In(ctx.World);
        DateTimeOffset? troubleSince = null;
        while (true)
        {
            ctx.Token.ThrowIfCancellationRequested();
            var now = ctx.Now;
            if (ctx.World.Trouble is { Length: > 0 } trouble)
            {
                // Serveur en panne ou lecteur coupé : l'instantané est vieux (l'ennemi « encore là » aussi). Rester 15 min à
                // l'abri sans yeux cachait la panne (corsés toutes dur 74016). Après 20 s de panne (comme pendant la fuite), on
                // rend la main : les gardes de la boucle attendent la panne (2 min au plus) puis passent la main à la relance.
                troubleSince ??= now;
                if (now - troubleSince.Value >= DangerRules.ThreatGiveUp)
                {
                    ctx.Log(LogLevel.Info, $"Attente à l'abri arrêtée : serveur en panne ({trouble}) : la panne passe avant l'abri.");
                    return outcome;
                }
                await skills.WaitAsync(ShelterPoll, ctx.Token).ConfigureAwait(false);
                continue;
            }
            troubleSince = null;
            var s = ctx.World.Snapshot;
            var a = DangerWatch.Assess(s, now, mayReach: mayReach);
            if (a.Level is DangerLevel.Fuite or DangerLevel.ATerre)
            {
                var again = await handler.HandleAsync(ctx.Token, back).ConfigureAwait(false);
                if (!again.IsSafe)
                {
                    return again with { Died = again.Died || outcome.Died };
                }
                outcome = again with { Died = again.Died || outcome.Died, ResumeAwayFrom = again.ResumeAwayFrom ?? outcome.ResumeAwayFrom };
                clearSince = null;
                // Chaque fuite pendant l'abri compte dans la limite de 10 par heure, et l'abri garde sa limite de 15 min.
                if (NoteFlight(ctx.Now) >= MaxFlightsPerTask)
                {
                    return outcome with { Result = DangerResult.Arret, Reason = $"{MaxFlightsPerTask} {TooManyFlights}" };
                }
                if (ctx.Now - start >= ShelterMax)
                {
                    return outcome;
                }
                continue;
            }
            var me = s?.Position;
            var occupied = s?.NearbyEnemies is { } enemies && enemies.Any(e => e.Aggressive && !e.PositionUnknown
                && (back is { } b && e.CellsFrom(b) <= ClearCells && mayComeTo(e, b) || me is { } m && e.CellsFrom(m) <= DangerRules.SafeCells && mayReach(e, m)));
            // Blessé (vie sous 50 %) : rester à l'abri le temps qu'elle remonte (0,25 par seconde hors combat), dans la même limite.
            var max = s?.MaxHealth is > 0 ? s.MaxHealth.Value : 100;
            var hurt = s?.Health is { } h && h < max * DangerRules.HealthGiveUpRatio;
            if (!occupied && !hurt)
            {
                clearSince ??= now;
                if (now - clearSince.Value >= ClearStable)
                {
                    if (announced)
                    {
                        ctx.Log(LogLevel.Info, $"Abords du chariot libres et vie remontée après {(now - start).TotalMinutes:0.0} min d'attente à l'abri : reprise.");
                    }
                    return outcome;
                }
            }
            else
            {
                clearSince = null;
                if (!announced)
                {
                    announced = true;
                    var why = occupied ? "ennemi encore près du chariot" : $"vie basse ({s?.Health:0}/{max:0})";
                    ctx.Log(LogLevel.Info, $"Attente à l'abri : {why} (jusqu'à {ShelterMax.TotalMinutes:0} min).");
                }
            }
            if (now - start >= ShelterMax)
            {
                ctx.Log(LogLevel.Alerte, $"Toujours {(occupied ? "un ennemi près du chariot" : "la vie basse")} après {ShelterMax.TotalMinutes:0} min d'abri : reprise quand même (nouvelle fuite si besoin).");
                return outcome;
            }
            if (now - start >= ShelterRound * (rounds + 1))
            {
                rounds++;
                ctx.Log(LogLevel.Info, $"Toujours {(occupied ? "un ennemi près du chariot" : "la vie basse")} après {(now - start).TotalMinutes:0} min : on patiente encore.");
            }
            try
            {
                if (meal.IsDue(s?.Satiation, now))
                {
                    // La vie d'avant la fuite passerait pour une nouvelle attaque et annulerait le repas.
                    ctx.ResetGuards();
                }
                await meal.EatIfLowAsync(ctx).ConfigureAwait(false);
            }
            catch (TaskStoppedException ex) when (Handles(ex.End))
            {
                // Attaqué pendant le repas : le tour suivant refait l'état des lieux et fuit.
            }
            await skills.WaitAsync(ShelterPoll, ctx.Token).ConfigureAwait(false);
        }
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
