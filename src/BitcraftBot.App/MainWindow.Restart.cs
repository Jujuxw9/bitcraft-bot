using BitcraftBot.Core.Overlay;
using BitcraftBot.Engine;

namespace BitcraftBot.App;

// v0.5.13 : relance du cycle complet après une panne passagère, pour une nuit seule (règles : Engine/CycleRestart.cs).
// Trois causes seulement : serveur en panne ou lecteur muet, personnage déconnecté par le jeu, fenêtre inconnue à l'écran.
// Le bot attend que la cause ait disparu (relue toutes les secondes), avec un délai croissant (30 s, 1, 2, 4 puis 5 min),
// puis relance le cycle par le même chemin que F3 (point de reprise compris). 6 relances par heure au plus.
// Pendant l'attente : AUCUN clic, AUCUNE touche (Échap n'est jamais envoyée) ; une fenêtre inconnue doit se fermer seule.
// Tout autre arrêt est définitif : le point de reprise reste « retenu » et le gardien attend Julien.
public partial class MainWindow
{
    private const string RestartLog = "Relance";

    private readonly RestartBudget _restartBudget = new();
    // Raison exacte de l'arrêt de sécurité posé par une déconnexion du personnage par le jeu (MainWindow.Events.cs).
    private volatile string? _disconnectHaltReason;
    private long _physicalMouseTicks;
    // La dernière tâche lancée était le cycle complet.
    private bool _lastTaskCycle;
    private CancellationTokenSource? _restartCts;
    // Relance en attente : lu par le signal de vie (autre fil).
    private volatile bool _restartPending;

    // Clic ou molette de Julien (souris physique, pas simulée). N'importe quel fil.
    private void NotePhysicalMouse(DateTime at) => Interlocked.Exchange(ref _physicalMouseTicks, at.Ticks);

    private DateTime LastJulienInput
    {
        get
        {
            var mouse = new DateTime(Interlocked.Read(ref _physicalMouseTicks));
            return mouse > _lastPhysicalKey ? mouse : _lastPhysicalKey;
        }
    }

    private bool LimitReached() => !_safety.IsRunning || _dayOver;

    // Fil de l'interface : appelé une fois par arrêt du moteur (ShowEngineStatus).
    private void ConsiderRestart(StopInfo stop)
    {
        if (!_lastTaskCycle)
        {
            return;
        }
        var halted = _actions.IsHalted;
        var safety = _actions.IsSafetyHalt;
        var haltReason = _actions.HaltReason;
        var verdict = CycleRestart.Classify(new RestartInput
        {
            Stop = stop,
            CycleTask = true,
            SafetyHalt = safety,
            DisconnectHalt = safety && haltReason is not null && haltReason == _disconnectHaltReason,
            BlockHalt = halted && !safety && haltReason != EngineInterruptReason,
            ServerTrouble = _engineWorld?.Trouble is not null,
            ScreenBlocked = ScreenNotReadyNow() is not null,
            JulienActive = DateTime.Now - LastJulienInput < CycleRestart.JulienRecent,
            LimitReached = LimitReached(),
        });
        if (verdict.Cause is not { } cause)
        {
            _log.Info(RestartLog, $"Cycle arrêté : arrêt définitif ({verdict.Reason}) : pas de relance automatique, le bot attend Julien.");
            // Signal de vie tout de suite : « libre », le gardien ne relancera pas (point de reprise retenu par le moteur).
            WriteHeartbeat(closedCleanly: false);
            return;
        }
        if (_restartBudget.NextDelay(DateTimeOffset.Now) is not { } delay)
        {
            var text = $"Cycle arrêté ({CycleRestart.French(cause)}) : déjà {CycleRestart.MaxPerHour} relances en 1 h, arrêt définitif. Vérifier le jeu.";
            _log.Alerte(RestartLog, text);
            System.Media.SystemSounds.Exclamation.Play();
            NotifyOverlay(OverlayEventKind.Alert, text);
            WriteHeartbeat(closedCleanly: false);
            return;
        }
        FireAndLog(RestartAfterAsync(cause, delay, stop), "Relance du cycle après panne");
    }

    // Ce que la relance regarde pendant l'attente (fil de l'interface).
    private RestartWatch ReadRestartWatch()
    {
        var snap = _engineWorld?.Snapshot;
        return new RestartWatch
        {
            ServerTrouble = _engineWorld?.Trouble is not null,
            SignedIn = snap?.SignedIn,
            PositionKnown = snap?.Position is not null,
            ScreenNotReady = ScreenNotReadyNow(),
            LimitReached = LimitReached(),
            OtherSafetyHalt = _actions.IsSafetyHalt && _actions.HaltReason != _disconnectHaltReason,
        };
    }

    private async Task RestartAfterAsync(RestartCause cause, TimeSpan delay, StopInfo stop)
    {
        _restartCts?.Cancel();
        var cts = new CancellationTokenSource();
        _restartCts = cts;
        _restartPending = true;
        var since = DateTimeOffset.Now;
        var julienBefore = LastJulienInput;
        var n = _restartBudget.InLastHour(since) + 1;
        var announce = $"Cycle arrêté ({CycleRestart.French(cause)}) : relance n° {n}/{CycleRestart.MaxPerHour} dans {Describe(delay)} au plus tôt, "
            + "une fois la cause disparue.";
        _log.Alerte(RestartLog, $"{announce} Raison de l'arrêt : {stop.Reason}. Aucun clic ni aucune touche pendant l'attente.");
        NotifyOverlay(OverlayEventKind.Alert, announce);
        // Le bot peut encore planter pendant l'attente : le gardien doit alors pouvoir reprendre ce point.
        HoldCheckpoint(null);
        WriteHeartbeat(closedCleanly: false);
        var started = false;
        try
        {
            var until = since + delay;
            string? still = null;
            while (true)
            {
                await Task.Delay(TimeSpan.FromSeconds(1), cts.Token);
                if (LastJulienInput > julienBefore)
                {
                    GiveUpRestart("Julien a touché le clavier ou la souris");
                    return;
                }
                var now = DateTimeOffset.Now;
                var watch = ReadRestartWatch();
                if (CycleRestart.GiveUp(watch, since, now) is { } giveUp)
                {
                    GiveUpRestart(giveUp);
                    return;
                }
                if (now < until)
                {
                    continue;
                }
                var missing = CycleRestart.StillThere(watch) ?? WhyNoRestartNow(cause);
                if (missing is null)
                {
                    break;
                }
                if (missing != still)
                {
                    still = missing;
                    _log.Info(RestartLog, $"Relance en attente : {missing}.");
                }
            }
            if (cause == RestartCause.Deconnexion && _actions.IsSafetyHalt && _actions.HaltReason == _disconnectHaltReason)
            {
                _actions.Resume("relance après déconnexion : personnage de nouveau en jeu (serveur et écran)");
            }
            _restartBudget.Record(DateTimeOffset.Now);
            _log.Info(RestartLog, $"Cause disparue ({CycleRestart.French(cause)}) : relance du cycle au point de reprise (comme F3).");
            StartEngineHarvest();
            started = EngineBusy;
            if (!started)
            {
                GiveUpRestart("relance refusée (voir la raison ci-dessus)");
            }
        }
        catch (OperationCanceledException)
        {
            _log.Info(RestartLog, "Relance automatique annulée (F3, F7 ou F8).");
        }
        finally
        {
            if (ReferenceEquals(_restartCts, cts))
            {
                _restartCts = null;
                _restartPending = false;
            }
            cts.Dispose();
            WriteHeartbeat(closedCleanly: false);
        }
    }

    // Ce qui empêche encore la relance côté fenêtre (geste manuel en cours, tâche déjà relancée…), null = rien.
    private string? WhyNoRestartNow(RestartCause cause)
    {
        if (EngineBusy)
        {
            return "une tâche tourne déjà";
        }
        if (_actions.IsHalted && !(cause == RestartCause.Deconnexion && _actions.HaltReason == _disconnectHaltReason))
        {
            return $"actions bloquées ({_actions.HaltReason})";
        }
        return WhyNoEngineStart();
    }

    private void GiveUpRestart(string why)
    {
        var text = $"Relance automatique abandonnée : {why}. Arrêt définitif, le bot attend Julien.";
        _log.Alerte(RestartLog, text);
        System.Media.SystemSounds.Exclamation.Play();
        NotifyOverlay(OverlayEventKind.Alert, text);
        HoldCheckpoint(why);
    }

    // F3, F7, F8 : une relance en attente est annulée (Julien reprend la main). Fil de l'interface.
    private void CancelRestart(string key)
    {
        if (_restartCts is not { } cts)
        {
            return;
        }
        _log.Info(RestartLog, $"{key} : relance automatique en attente annulée.");
        cts.Cancel();
        if (key != "F3")
        {
            HoldCheckpoint($"relance annulée par {key}");
        }
    }

    // Point de reprise retenu (why) ou libéré (null) : seule une relance du gardien en tient compte. Jamais fatal.
    private void HoldCheckpoint(string? why)
    {
        if (_runner?.Checkpoints is not { } store)
        {
            return;
        }
        try
        {
            if (store.Load() is { } cp && cp.HeldBy != why)
            {
                store.Save(cp with { HeldBy = why });
            }
        }
        catch (Exception ex)
        {
            _log.Alerte(RestartLog, $"Point de reprise pas mis à jour : {ex.Message}");
        }
    }

    private static string Describe(TimeSpan t) => t.TotalSeconds < 60 ? $"{t.TotalSeconds:0} s" : $"{t.TotalMinutes:0} min";
}
