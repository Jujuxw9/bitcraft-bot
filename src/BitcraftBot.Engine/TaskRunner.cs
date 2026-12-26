using System.Collections.Immutable;
using BitcraftBot.Core.Logging;
using BitcraftBot.Server.World;

namespace BitcraftBot.Engine;

// Celui qui exécute (3.5) : une seule tâche à la fois, pause, reprise, arrêt, fin toujours propre.
// Start, Pause, Resume et Stop peuvent venir du fil de l'interface pendant que la tâche tourne sur un fil du pool.
// Status est un enregistrement immuable remplacé d'un coup ; StatusChanged est levé hors du verrou, et un abonné
// qui lève une exception ne fait jamais tomber le moteur.
public sealed class TaskRunner
{
    private readonly object _lock = new();
    private readonly IWorldView _world;
    private readonly ISkills _skills;
    private readonly IActionGate _gate;
    private readonly IEngineLog _log;
    private readonly Guards _guards = new();

    private EngineStatus _status = EngineStatus.Idle;
    private CancellationTokenSource? _cts;
    private Task _completion = Task.CompletedTask;
    private bool _running;
    private bool _pauseRequested;
    private string? _stopReason;
    // v0.5.8 : rapport d'essai de la tâche en cours (null hors tâche).
    private TrialReport? _report;

    public TaskRunner(IWorldView world, ISkills skills, IActionGate gate, IEngineLog log)
    {
        _world = world;
        _skills = skills;
        _gate = gate;
        _log = log;
    }

    // v0.5.8 (E-001) : où écrire le rapport d'essai de chaque tâche (null = pas de rapport).
    public ITrialReportSink? ReportSink { get; set; }

    // v0.5.9 (E-003) : où ranger le point de reprise (null = pas de point de reprise).
    public ICheckpointStore? Checkpoints { get; set; }

    // Bilan du matin (22/12) (null = pas de bilan). Une erreur de l'observateur n'arrête jamais le moteur.
    public ITaskObserver? Observer { get; set; }

    // Prévient à chaque changement d'état (n'importe quel fil). Status.Version augmente à chaque fois.
    public event Action<EngineStatus>? StatusChanged;

    // 25/12 (premier essai réel) : une étape ratée (nom, raison), sur le fil de la tâche. L'application y garde l'état lu
    // et une image de l'écran, pour comprendre l'échec sans refaire l'essai. Une erreur de l'abonné n'arrête jamais le moteur.
    public event Action<string, string>? StepFailed;

    public EngineStatus Status => Volatile.Read(ref _status);

    // Vrai tant qu'une tâche tourne (jusqu'à la fin de son nettoyage).
    public bool IsBusy
    {
        get
        {
            lock (_lock)
            {
                return _running;
            }
        }
    }

    // Pause demandée (F7), qu'elle ait déjà pris effet ou pas : F7 sait ainsi s'il faut reprendre.
    public bool PauseRequested
    {
        get
        {
            lock (_lock)
            {
                return _running && _pauseRequested;
            }
        }
    }

    // Tâche en cours (ou tâche finie) : pour attendre la fin, par exemple à la fermeture de l'application.
    public Task Completion
    {
        get
        {
            lock (_lock)
            {
                return _completion;
            }
        }
    }

    // Lance une tâche. null = acceptée ; sinon la raison du refus.
    public string? Start(BotTask task)
    {
        ArgumentNullException.ThrowIfNull(task);
        EngineStatus published;
        TaskContext context;
        Task<Task> run;
        lock (_lock)
        {
            if (_running)
            {
                return $"une tâche tourne déjà : « {_status.TaskName} »";
            }
            _running = true;
            _pauseRequested = false;
            _stopReason = null;
            _guards.Reset();
            _cts = new CancellationTokenSource();
            context = new TaskContext(this, _world, _skills, _cts.Token);
            var now = _world.Now;
            _report = new TrialReport(task.Name, now);
            published = Replace(s => new EngineStatus
            {
                State = EngineState.EnMarche,
                TaskName = task.Name,
                Since = now,
                LastStop = s.LastStop,
                Cart = _world.Cart,
            });
            run = new Task<Task>(() => RunAsync(task, context));
            _completion = run.Unwrap();
        }
        Observe(o => o.TaskStarted(task.Name, published.Since!.Value));
        // Publié avant le lancement : l'état « en marche » arrive toujours avant ceux des étapes.
        Raise(published);
        Log(LogLevel.Info, $"Tâche « {task.Name} » lancée.");
        run.Start(TaskScheduler.Default);
        return null;
    }

    // Pause (F7) : prend effet entre deux étapes et pendant les attentes, jamais au milieu d'un geste.
    public void Pause()
    {
        lock (_lock)
        {
            if (!_running || _pauseRequested)
            {
                return;
            }
            _pauseRequested = true;
        }
        Log(LogLevel.Info, "Pause demandée : elle prend effet à la fin du geste en cours.");
    }

    public void Resume()
    {
        lock (_lock)
        {
            if (!_running || !_pauseRequested)
            {
                return;
            }
            _pauseRequested = false;
        }
        Log(LogLevel.Info, "Reprise demandée.");
    }

    // Arrêt (F8) : annule tout de suite le geste ou l'attente en cours.
    public void Stop(string reason)
    {
        CancellationTokenSource? cts;
        EngineStatus published;
        var why = string.IsNullOrWhiteSpace(reason) ? "arrêt demandé" : reason;
        lock (_lock)
        {
            if (!_running || _stopReason is not null)
            {
                return;
            }
            _stopReason = why;
            cts = _cts;
            published = Replace(s => s with { State = EngineState.Arrete, WaitReason = null });
        }
        Raise(published);
        Log(LogLevel.Info, $"Arrêt demandé : {why}.");
        try
        {
            cts?.Cancel();
        }
        catch (ObjectDisposedException)
        {
            // La tâche vient de finir : rien à annuler.
        }
    }

    private async Task RunAsync(BotTask task, TaskContext context)
    {
        var end = new TaskEnd(StopKind.Erreur, "arrêtée par une erreur : fin inattendue");
        try
        {
            end = await task.RunAsync(context).ConfigureAwait(false);
        }
        catch (TaskStoppedException stopped)
        {
            end = stopped.End;
        }
        catch (OperationCanceledException) when (context.Token.IsCancellationRequested)
        {
            end = new TaskEnd(StopKind.ArretDemande, StopReason() ?? "arrêt demandé");
        }
        catch (Exception ex)
        {
            end = new TaskEnd(StopKind.Erreur, $"arrêtée par une erreur : {ex.Message}");
            Log(LogLevel.Erreur, $"Erreur dans la tâche « {task.Name} » : {ex}");
        }
        finally
        {
            Finish(task, end, context.CheckpointOwned);
        }
    }

    // Toujours appelé : état « libre », raison gardée, nouveau Start accepté.
    private void Finish(BotTask task, TaskEnd end, bool checkpointOwned)
    {
        EngineStatus published;
        CancellationTokenSource? cts;
        TrialReport? report;
        IReadOnlyDictionary<string, int> counters;
        var stop = new StopInfo(end.Kind, end.Reason, task.Name, _world.Now) { Cause = end.Cause };
        // Avant l'état « libre » : une relance ne peut pas commencer avant que cette fin soit notée.
        Observe(o => o.TaskStopped(stop));
        lock (_lock)
        {
            report = _report;
            _report = null;
            counters = _status.Counters;
            published = Replace(s => EngineStatus.Idle with { LastStop = stop, Cart = s.Cart, Counters = s.Counters });
            cts = _cts;
            _cts = null;
            _running = false;
            _pauseRequested = false;
            _stopReason = null;
        }
        cts?.Dispose();
        Raise(published);
        var level = end.Kind is StopKind.Fin or StopKind.ArretDemande ? LogLevel.Info : LogLevel.Alerte;
        Log(level, $"Tâche « {task.Name} » finie : {end.Reason}.");
        // v0.5.9 (E-003) : fin normale (chariot plein, plus d'arbre) → plus rien à reprendre. Tout autre arrêt garde le point.
        // Seulement si cette tâche a repris ou sauvé le point : un F3 sur un autre palier qui finit tout de suite ne l'efface pas.
        if (end.Kind == StopKind.Fin && checkpointOwned && Checkpoints is { } store)
        {
            try
            {
                store.Clear();
                Log(LogLevel.Info, "Point de reprise effacé : la tâche a fini normalement.");
            }
            catch (Exception ex)
            {
                Log(LogLevel.Alerte, $"Point de reprise pas effacé : {ex.Message}");
            }
        }
        // v0.5.13 (D4) : tout autre arrêt marque le point de reprise « retenu » : une relance du gardien (bot planté juste après)
        // ne le reprend pas et attend Julien. Un F3 le reprend ; la relance après panne (CycleRestart) le libère elle-même.
        else if (end.Kind != StopKind.Fin && Checkpoints is { } held)
        {
            try
            {
                if (held.Load() is { } cp && cp.HeldBy is null)
                {
                    held.Save(cp with { HeldBy = end.Reason });
                    Log(LogLevel.Info, "Point de reprise retenu : une relance du gardien ne le reprendra pas (F3 le reprend).");
                }
            }
            catch (Exception ex)
            {
                Log(LogLevel.Alerte, $"Point de reprise pas marqué « retenu » : {ex.Message}");
            }
        }
        // 24/12 (essai court d'un tour) : le bilan des gestes aussi au journal, lisible sans ouvrir le rapport.
        // Un essai coupé par une panne puis relancé seul : les gestes des tâches d'avant comptent (moins de 2 h, même essai).
        if (report is not null && TourCheck.Applies(task.Name))
        {
            CloseForBilan(report, end);
            var earlier = _tourCarry is { } carry && _world.Now - carry.At < TourCarryMax ? carry.Steps : [];
            var all = earlier.Concat(report.Steps).ToList();
            report.EarlierSteps = earlier;
            foreach (var line in TourCheck.LogLines(all))
            {
                Log(line.Contains($": {TourCheck.Failed}", StringComparison.Ordinal) ? LogLevel.Alerte : LogLevel.Info, line);
            }
            // F8 ou tour fini : l'essai est clos ; tout autre arrêt peut être relancé.
            _tourCarry = end.Kind is StopKind.Fin or StopKind.ArretDemande ? null : (_world.Now, all);
        }
        else if (report is not null)
        {
            _tourCarry = null;
        }
        WriteReport(report, end, counters);
    }

    private static readonly TimeSpan TourCarryMax = TimeSpan.FromHours(2);

    // Vrai F3 : un nouvel essai court ne reprend pas les gestes d'un essai d'avant.
    public void ForgetTour() => _tourCarry = null;
    private (DateTimeOffset At, IReadOnlyList<TrialReport.StepLine> Steps)? _tourCarry;

    private void CloseForBilan(TrialReport report, TaskEnd end) => report.CloseOpenStep(_world.Now, $"interrompue par la fin de la tâche ({end.Reason})");

    // Le rapport ne doit jamais faire tomber le moteur : une erreur d'écriture est seulement notée au journal.
    private void WriteReport(TrialReport? report, TaskEnd end, IReadOnlyDictionary<string, int> counters)
    {
        if (report is null || ReportSink is not { } sink)
        {
            return;
        }
        try
        {
            sink.Write(report.TaskName, report.StartedAt, report.Render(_world.Now, end, counters));
        }
        catch (Exception ex)
        {
            Log(LogLevel.Alerte, $"Rapport d'essai pas écrit : {ex.Message}");
        }
    }

    internal void RaiseStepFailed(string step, string reason)
    {
        try
        {
            StepFailed?.Invoke(step, reason);
        }
        catch (Exception ex)
        {
            Log(LogLevel.Detail, $"Trace de l'étape ratée impossible : {ex.Message}");
        }
    }

    internal void ReportBegin(string name, DateTimeOffset at) => Volatile.Read(ref _report)?.Begin(name, at);

    internal void ReportEnd(DateTimeOffset at, bool ok, string detail) => Volatile.Read(ref _report)?.End(at, ok, detail);

    // --- Appelé par TaskContext (fil de la tâche). ---

    // Chantier 7 : après une fuite ou un « Get Up », la vie de référence des gardes repart de la vie actuelle.
    internal void ResetGuards() => _guards.Reset();

    private Func<EnemyInfo, ServerPosition, bool>? _mayReach;

    internal GuardVerdict EvaluateGuards()
    {
        var snapshot = _world.Snapshot;
        string? stop;
        bool pause;
        lock (_lock)
        {
            stop = _stopReason;
            pause = _pauseRequested;
        }
        var verdict = _guards.Evaluate(new GuardInput
        {
            Now = _world.Now,
            SafetyHalt = _gate.SafetyHalt,
            Trouble = _world.Trouble,
            Health = snapshot?.Health,
            Satiation = snapshot?.Satiation,
            MaxHealth = snapshot?.MaxHealth,
            ClimateDamage = snapshot?.ClimateDamage ?? 0,
            PauseRequested = pause,
            StopRequested = stop,
            Danger = DangerWatch.Assess(snapshot, _world.Now, mayReach: _mayReach ??= EnemyReach.Now(_world)),
        });
        // Comparé sur ce qui est affiché : un CartInfo relu porte une nouvelle liste de cases (égalité de référence).
        var cart = _world.Cart;
        var shown = Status.Cart;
        if (cart?.EntityId != shown?.EntityId || cart?.CargoText != shown?.CargoText)
        {
            Publish(s => s with { Cart = cart });
        }
        return verdict;
    }

    // Vrai si l'état vient de changer (pour ne journaliser qu'une fois).
    internal bool EnterWait(EngineState state, string? reason)
    {
        var changed = false;
        Publish(s =>
        {
            if (s.State is EngineState.Arrete || (s.State == state && s.WaitReason == reason))
            {
                return s;
            }
            changed = true;
            return s with { State = state, WaitReason = reason };
        });
        return changed;
    }

    internal bool LeaveWait()
    {
        var changed = false;
        Publish(s =>
        {
            if (s.State is not (EngineState.EnPause or EngineState.EnAttente))
            {
                return s;
            }
            changed = true;
            return s with { State = EngineState.EnMarche, WaitReason = null };
        });
        return changed;
    }

    internal void SetStep(string name, DateTimeOffset since) =>
        Publish(s => s with { StepName = name, StepSince = since });

    internal void AddCounter(string name, int by, bool restored = false)
    {
        if (!restored)
        {
            Observe(o => o.Counted(name, by));
        }
        Publish(s => s with
        {
            Counters = ImmutableDictionary.CreateRange(s.Counters).SetItem(name, (s.Counters.TryGetValue(name, out var n) ? n : 0) + by),
        });
    }

    private void Observe(Action<ITaskObserver> notify)
    {
        if (Observer is not { } observer)
        {
            return;
        }
        try
        {
            notify(observer);
        }
        catch (Exception ex)
        {
            Log(LogLevel.Alerte, $"Bilan de la nuit : erreur ignorée ({ex.Message}).");
        }
    }

    internal void Log(LogLevel level, string message)
    {
        Volatile.Read(ref _report)?.Note(_world.Now, level, message);
        try
        {
            _log.Write(level, message);
        }
        catch (Exception)
        {
            // Un journal qui lève ne doit pas arrêter le moteur.
        }
    }

    private string? StopReason()
    {
        lock (_lock)
        {
            return _stopReason;
        }
    }

    // Remplace l'état sous verrou ; rien n'est publié si l'état ne change pas.
    private void Publish(Func<EngineStatus, EngineStatus> change)
    {
        EngineStatus? published = null;
        lock (_lock)
        {
            var before = _status;
            var next = change(before);
            if (!ReferenceEquals(next, before))
            {
                published = Replace(_ => next);
            }
        }
        if (published is not null)
        {
            Raise(published);
        }
    }

    // À appeler sous verrou.
    private EngineStatus Replace(Func<EngineStatus, EngineStatus> change)
    {
        var next = change(_status) with { Version = _status.Version + 1 };
        Volatile.Write(ref _status, next);
        return next;
    }

    private void Raise(EngineStatus status)
    {
        var handlers = StatusChanged;
        if (handlers is null)
        {
            return;
        }
        foreach (var handler in handlers.GetInvocationList().Cast<Action<EngineStatus>>())
        {
            try
            {
                handler(status);
            }
            catch (Exception ex)
            {
                Log(LogLevel.Alerte, $"Un abonné à l'état du moteur a levé une erreur (ignorée) : {ex.Message}");
            }
        }
    }
}
