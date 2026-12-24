using System.Globalization;
using BitcraftBot.Core.Logging;

namespace BitcraftBot.Engine;

// Ce qu'une tâche reçoit pour travailler : le monde, les savoir-faire, le jeton, et les outils d'étape.
// Règles tenues ici : gardes avant chaque étape et pendant chaque attente (Guards.Poll au plus) ; une garde qui dit
// « arrêt » annule le geste en cours par son jeton ; la pause n'interrompt pas un geste, elle prend effet après.
public sealed class TaskContext
{
    private readonly TaskRunner _runner;
    private string? _step;
    private DateTimeOffset _stepSince;

    internal TaskContext(TaskRunner runner, IWorldView world, ISkills skills, CancellationToken token)
    {
        _runner = runner;
        World = world;
        Skills = skills;
        Token = token;
    }

    public IWorldView World { get; }

    public ISkills Skills { get; }

    // Annulé par Stop (F8) ou par une garde.
    public CancellationToken Token { get; }

    public DateTimeOffset Now => World.Now;

    // Gardes avant une étape : rend la main si tout va bien, attend (pause, panne du serveur) en regardant toutes
    // les Guards.Poll, ou lève TaskStoppedException. Rend le temps passé à attendre.
    public async Task<TimeSpan> CheckGuardsAsync()
    {
        var started = Now;
        var waited = false;
        while (true)
        {
            Token.ThrowIfCancellationRequested();
            var verdict = _runner.EvaluateGuards();
            switch (verdict.Action)
            {
                case GuardAction.Stop:
                    throw new TaskStoppedException(verdict.End!);
                case GuardAction.Wait:
                    if (_runner.EnterWait(verdict.WaitState, verdict.Reason))
                    {
                        Log(LogLevel.Info, $"Tâche en attente : {verdict.Reason}.");
                    }
                    waited = true;
                    await Skills.WaitAsync(Guards.Poll, Token).ConfigureAwait(false);
                    break;
                default:
                    if (waited && _runner.LeaveWait())
                    {
                        Log(LogLevel.Info, "Tâche reprise.");
                    }
                    return waited ? Now - started : TimeSpan.Zero;
            }
        }
    }

    // Début d'une étape : nom affiché, heure de début, ligne de journal.
    public void BeginStep(string name)
    {
        _step = name;
        _stepSince = Now;
        _runner.SetStep(name, _stepSince);
        _runner.ReportBegin(name, _stepSince);
        Log(LogLevel.Info, $"Étape « {name} » : début.");
    }

    // Fin réussie de l'étape, avec la preuve lue sur le serveur.
    public void EndStep(string proof)
    {
        Log(LogLevel.Info, $"Étape « {_step} » réussie en {Elapsed()} : {proof}.");
        _runner.ReportEnd(Now, true, proof);
    }

    // Fin ratée de l'étape, avec la raison.
    public void FailStep(string reason)
    {
        Log(LogLevel.Alerte, $"Étape « {_step} » ratée en {Elapsed()} : {reason}.");
        _runner.ReportEnd(Now, false, reason);
        _runner.RaiseStepFailed(_step ?? "(sans nom)", reason);
    }

    // Un geste (savoir-faire), surveillé par les gardes toutes les Guards.Poll : une garde « arrêt » annule son jeton
    // et lève TaskStoppedException. La pause et la panne du serveur n'interrompent pas le geste.
    // v0.5.9 (E-002, anti-blocage) : maxDuration = délai maximal du geste. Dépassé : le geste est annulé par son jeton
    // (son propre mécanisme l'arrête : fin du trajet, blocage du premier coup), GestureSettle d'attente pour qu'il se termine
    // sur le fil de l'interface, puis échec réessayable « geste trop long ». Sans délai : comme avant.
    // Le temps passé en pause (F7) ne compte pas dans le délai (relecture croisée du 19/12).
    public static readonly TimeSpan MaxScreenHold = TimeSpan.FromMinutes(10);

    public async Task<SkillResult> GestureAsync(Func<CancellationToken, Task<SkillResult>> gesture, TimeSpan? maxDuration = null)
    {
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(Token);
        var deadline = maxDuration is { } max ? Now + max : (DateTimeOffset?)null;
        var running = gesture(cts.Token);
        TaskEnd? stop = null;
        var timedOut = false;
        var lastTick = Now;
        var screenHeld = TimeSpan.Zero;
        while (!running.IsCompleted && !Token.IsCancellationRequested)
        {
            var tick = Skills.WaitAsync(Guards.Poll, cts.Token);
            await Task.WhenAny(running, tick).ConfigureAwait(false);
            // Relecture croisée du 19/12 : le temps passé en pause (F7) ne compte pas dans le délai du geste.
            var tickAt = Now;
            if (deadline is not null && _runner.PauseRequested)
            {
                deadline += tickAt - lastTick;
            }
            // 24/12 : écran qui refuse les gestes (écran mal lu, carte pas encore refermée) : le geste attend sans rien pouvoir faire,
            // ce temps ne compte pas dans son délai, 10 min au plus (au-delà, l'écran bloqué est l'affaire de la relance : Échap).
            // Rallonge plafonnée aussi au délai du geste lui-même : une fuite (15 s) doit échouer vite pour le plan de secours.
            else if (deadline is not null && screenHeld < MaxScreenHold && screenHeld < maxDuration!.Value && Skills.ScreenRefusal is not null)
            {
                var add = tickAt - lastTick;
                deadline += add;
                screenHeld += add;
            }
            lastTick = tickAt;
            if (running.IsCompleted || Token.IsCancellationRequested)
            {
                break;
            }
            var verdict = _runner.EvaluateGuards();
            if (verdict.Action == GuardAction.Stop)
            {
                stop = verdict.End;
                cts.Cancel();
                break;
            }
            if (deadline is { } d && Now >= d)
            {
                timedOut = true;
                cts.Cancel();
                break;
            }
        }
        SkillResult result;
        try
        {
            result = await running.ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (stop is not null || Token.IsCancellationRequested)
        {
            result = SkillResult.Halted("geste annulé");
        }
        catch (OperationCanceledException) when (timedOut)
        {
            result = SkillResult.Failed($"geste trop long (plus de {maxDuration!.Value.TotalSeconds:0} s) : arrêté", canRetry: true);
        }
        if (stop is not null)
        {
            throw new TaskStoppedException(stop);
        }
        Token.ThrowIfCancellationRequested();
        if (timedOut && !result.IsOk)
        {
            Count(GestureTimeouts);
            Log(LogLevel.Alerte, $"Étape « {_step} » : {result.Reason}. Attente de {GestureSettle.TotalSeconds:0} s pour que le geste se termine.");
            await Skills.WaitAsync(GestureSettle, Token).ConfigureAwait(false);
            if (Skills.BusyGesture is { } busy)
            {
                // Le geste ne s'est pas arrêté : ses verrous (actions bloquées, geste en cours) resteraient posés.
                Log(LogLevel.Alerte, $"Geste figé ({busy}) {GestureSettle.TotalSeconds:0} s après son arrêt : la tâche s'arrête.");
                FailStep($"geste figé ({busy})");
                throw new TaskStoppedException(TaskEnd.Failed($"geste figé ({busy}) : il ne s'est pas arrêté après son délai ; F8 puis relancer le bot"));
            }
        }
        return result;
    }

    // Compteur des gestes coupés par leur délai maximal (E-002).
    public const string GestureTimeouts = "gestes trop longs";

    // Après un geste coupé par son délai : temps laissé au geste pour finir sur le fil de l'interface.
    public static readonly TimeSpan GestureSettle = TimeSpan.FromSeconds(5);

    // Attend une preuve, en regardant les gardes toutes les Guards.Poll. idleTimeout repart à chaque Progress ;
    // le temps passé en pause ou en panne ne compte pas. Vrai = prouvé ; faux = délai dépassé.
    public async Task<bool> WaitForAsync(Func<WaitSignal> proof, TimeSpan idleTimeout)
    {
        var deadline = Now + idleTimeout;
        while (true)
        {
            deadline += await CheckGuardsAsync().ConfigureAwait(false);
            switch (proof())
            {
                case WaitSignal.Done:
                    return true;
                case WaitSignal.Progress:
                    deadline = Now + idleTimeout;
                    break;
            }
            if (Now >= deadline)
            {
                return false;
            }
            await Skills.WaitAsync(Guards.Poll, Token).ConfigureAwait(false);
        }
    }

    // v0.5.9 (E-003) : compteurs affichés et début de la tâche (pour le point de reprise).
    public IReadOnlyDictionary<string, int> Counters => _runner.Status.Counters;

    public DateTimeOffset TaskSince => _runner.Status.Since ?? Now;

    // Point de reprise : lu, sauvé, effacé sans jamais faire tomber la tâche (erreur = ligne au journal).
    public TaskCheckpoint? LoadCheckpoint()
    {
        try
        {
            return _runner.Checkpoints?.Load();
        }
        catch (Exception ex)
        {
            Log(LogLevel.Alerte, $"Point de reprise illisible, ignoré : {ex.Message}");
            ClearCheckpoint();
            return null;
        }
    }

    // Vrai si cette tâche a repris ou sauvé le point : seule elle peut l'effacer à sa fin normale.
    public bool CheckpointOwned { get; set; }

    // Relecture du 22/12 : compteurs du point de reprise ajoutés une seule fois par tâche. La récolte suivante de la même tâche
    // (après un danger) relit un point écrit par cette tâche : ses arbres sont déjà dans les compteurs.
    public bool CountersRestored { get; set; }

    // v0.5.11 (cycle complet) : état du cycle, joint à chaque point de reprise sauvé (même par la récolte).
    public string? CycleState { get; set; }

    public void SaveCheckpoint(TaskCheckpoint checkpoint)
    {
        CheckpointOwned = true;
        if (CycleState is not null)
        {
            checkpoint = checkpoint with { Cycle = CycleState };
        }
        try
        {
            _runner.Checkpoints?.Save(checkpoint);
        }
        catch (Exception ex)
        {
            Log(LogLevel.Alerte, $"Point de reprise pas sauvé : {ex.Message}");
        }
    }

    public void ClearCheckpoint()
    {
        try
        {
            _runner.Checkpoints?.Clear();
        }
        catch (Exception ex)
        {
            Log(LogLevel.Alerte, $"Point de reprise pas effacé : {ex.Message}");
        }
    }

    // Chantier 7 : vie de référence et panne des gardes oubliées (après une fuite ou un « Get Up »).
    public void ResetGuards() => _runner.ResetGuards();

    // Ajoute à un compteur affiché (« arbres coupés »…).
    public void Count(string name, int by = 1) => _runner.AddCounter(name, by, restored: false);

    // Compteur relu d'un point de reprise : affiché, mais déjà compté par le bilan de la nuit.
    public void RestoreCount(string name, int by) => _runner.AddCounter(name, by, restored: true);

    public void Log(LogLevel level, string message) => _runner.Log(level, message);

    private string Elapsed() =>
        (Now - _stepSince).TotalSeconds.ToString("0.0", CultureInfo.GetCultureInfo("fr-FR")) + " s";
}
