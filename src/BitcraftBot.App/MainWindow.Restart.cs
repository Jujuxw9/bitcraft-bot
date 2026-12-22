using BitcraftBot.Core.Overlay;
using BitcraftBot.Engine;
using BitcraftBot.Perception.Screen;
using BitcraftBot.Server;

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

    // Voile du jeu vu (fil de l'écran, MainWindow.Screen.cs).
    private long _veilSeenTicks;

    private DateTime LastVeilSeen => new(Interlocked.Read(ref _veilSeenTicks));

    // Après l'arrêt : une coupe encore en cours est arrêtée (clic au sol) pendant 2 min au plus, dès que les gestes sont permis.
    private static readonly TimeSpan CutCleanupWait = TimeSpan.FromMinutes(2);
    private static readonly TimeSpan CutCleanupProof = TimeSpan.FromSeconds(10);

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
        var julienActive = DateTime.Now - LastJulienInput < CycleRestart.JulienRecent;
        var verdict = CycleRestart.Classify(new RestartInput
        {
            Stop = stop,
            CycleTask = true,
            SafetyHalt = safety,
            DisconnectHalt = safety && haltReason is not null && haltReason == _disconnectHaltReason,
            BlockHalt = halted && !safety && haltReason != EngineInterruptReason,
            ServerTrouble = _engineWorld?.Trouble is not null,
            ScreenBlocked = ScreenNotReadyNow() is not null,
            JulienActive = julienActive,
            LimitReached = LimitReached(),
        });
        // Coupe encore en cours : arrêtée même pour un arrêt définitif, SAUF F8 / F7 et Julien (on ne touche à rien).
        var cleanCut = stop.Kind != StopKind.ArretDemande && !julienActive && !IsOverlayHalt();
        FireAndLog(AfterCycleStopAsync(stop, verdict, cleanCut), "Après l'arrêt du cycle");
    }

    private async Task AfterCycleStopAsync(StopInfo stop, RestartVerdict verdict, bool cleanCut)
    {
        _restartCts?.Cancel();
        var cts = new CancellationTokenSource();
        _restartCts = cts;
        try
        {
            if (cleanCut)
            {
                await StopCutAfterStopAsync(cts.Token);
            }
            if (verdict.Cause is not { } cause)
            {
                _log.Info(RestartLog, $"Cycle arrêté : arrêt définitif ({verdict.Reason}) : pas de relance automatique, le bot attend Julien.");
                return;
            }
            if (_restartBudget.NextDelay(DateTimeOffset.Now) is not { } delay)
            {
                var text = $"Cycle arrêté ({CycleRestart.French(cause)}) : déjà {CycleRestart.MaxPerHour} relances en 1 h, arrêt définitif. Vérifier le jeu.";
                _log.Alerte(RestartLog, text);
                System.Media.SystemSounds.Exclamation.Play();
                NotifyOverlay(OverlayEventKind.Alert, text);
                _night?.RestartWaiting(CycleRestart.French(cause));
                _night?.RestartAbandoned($"déjà {CycleRestart.MaxPerHour} relances en 1 h");
                return;
            }
            await RestartAfterAsync(cause, delay, stop, cts.Token);
        }
        catch (OperationCanceledException)
        {
            _log.Info(RestartLog, "Suite de l'arrêt du cycle annulée (F3, F7 ou F8).");
            _night?.RestartAbandoned("annulée par F3, F7 ou F8");
        }
        finally
        {
            if (ReferenceEquals(_restartCts, cts))
            {
                _restartCts = null;
                _restartPending = false;
                // Erreur pendant l'attente : sans effet si la relance est partie ou déjà abandonnée.
                if (!EngineBusy)
                {
                    _night?.RestartAbandoned("erreur pendant la relance");
                }
            }
            cts.Dispose();
            // Signal de vie tout de suite : « libre » (le gardien ne relancera pas) ou « en attente ».
            WriteHeartbeat(closedCleanly: false);
        }
    }

    // v0.5.13 (simulateur : troncs perdus) : après l'arrêt du cycle, une récolte encore en cours sur le serveur ferait tomber les
    // troncs au sol. Même geste que StopCutBeforeDepartureAsync : clic au sol à 3 cases, à l'opposé de l'arbre, dès que les gestes
    // sont permis (écran en jeu, serveur sain, aucun arrêt). Preuve sur le serveur ; échec = alerte. Julien qui touche à quelque
    // chose, F7, F8 ou une nouvelle tâche : on ne touche à rien.
    private async Task StopCutAfterStopAsync(CancellationToken token)
    {
        var julienBefore = LastJulienInput;
        var deadline = DateTime.Now + CutCleanupWait;
        string? why = null;
        while (true)
        {
            if (_engineWorld?.Snapshot?.Action?.Type != "Extract")
            {
                return;
            }
            if (LastJulienInput > julienBefore || IsOverlayHalt() || EngineBusy || _stopping)
            {
                return;
            }
            why = _engineWorld.Trouble is { } trouble ? $"serveur : {trouble}"
                : _actions.WhyNot() is { } notNow ? notNow
                : _firstHitBusy || _travelBusy ? "un autre geste est en cours"
                : null;
            if (why is null)
            {
                break;
            }
            if (DateTime.Now > deadline)
            {
                CutCleanupAlert($"clic au sol impossible depuis {CutCleanupWait.TotalMinutes:0} min ({why})");
                return;
            }
            await Task.Delay(TimeSpan.FromSeconds(1), token);
        }
        var snap = _engineWorld!.Snapshot!;
        if (snap.Position is not { } me)
        {
            CutCleanupAlert("position du personnage inconnue");
            return;
        }
        var cut = snap.Resources.FirstOrDefault(r => r.EntityId == snap.Action?.Target)?.Position;
        var dx = cut is { } c ? me.X - c.X : 1;
        var dz = cut is { } c2 ? me.Z - c2.Z : 0;
        var len = Math.Sqrt(dx * dx + dz * dz);
        var away = len < 0.01 ? new Server.World.ServerPosition(me.X + 9, me.Z) : new Server.World.ServerPosition(me.X + dx / len * 9, me.Z + dz / len * 9);
        _log.Alerte(RestartLog, "Cycle arrêté pendant une coupe (serveur : récolte en cours) : clic au sol pour l'arrêter, sinon les troncs tomberaient au sol.");
        var r = await EngineFleeTowardAsync(away, false, token);
        var proofEnd = DateTime.Now + CutCleanupProof;
        while (r.IsOk && _engineWorld.Snapshot?.Action?.Type == "Extract" && DateTime.Now < proofEnd)
        {
            await Task.Delay(TimeSpan.FromMilliseconds(250), token);
        }
        if (r.IsOk && _engineWorld.Snapshot?.Action?.Type != "Extract")
        {
            _log.Info(RestartLog, "Coupe arrêtée après l'arrêt du cycle (serveur : plus de récolte en cours).");
            return;
        }
        CutCleanupAlert(r.IsOk ? $"récolte toujours en cours {CutCleanupProof.TotalSeconds:0} s après le clic au sol" : $"clic au sol raté ({r.Reason})");
    }

    private void CutCleanupAlert(string why)
    {
        var text = $"Coupe toujours en cours après l'arrêt du cycle : {why}. Des troncs peuvent tomber au sol, vérifier le jeu.";
        _log.Alerte(RestartLog, text);
        System.Media.SystemSounds.Exclamation.Play();
        NotifyOverlay(OverlayEventKind.Alert, text);
    }

    // Ce que la relance regarde pendant l'attente (fil de l'interface).
    private RestartWatch ReadRestartWatch(DateTime stoppedAt)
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
            VeilSeen = LastVeilSeen >= stoppedAt,
        };
    }

    private async Task RestartAfterAsync(RestartCause cause, TimeSpan delay, StopInfo stop, CancellationToken token)
    {
        _restartPending = true;
        _night?.RestartWaiting(CycleRestart.French(cause));
        var since = DateTimeOffset.Now;
        // Voile regardé depuis l'arrêt lui-même (une déconnexion peut être suivie du voile « Logged in elsewhere »).
        var stoppedAt = stop.At.LocalDateTime - TimeSpan.FromSeconds(5);
        var julienBefore = LastJulienInput;
        var n = _restartBudget.InLastHour(since) + 1;
        var announce = $"Cycle arrêté ({CycleRestart.French(cause)}) : relance n° {n}/{CycleRestart.MaxPerHour} dans {Describe(delay)} au plus tôt, "
            + "une fois la cause disparue.";
        _log.Alerte(RestartLog, $"{announce} Raison de l'arrêt : {stop.Reason}. Aucun clic ni aucune touche pendant l'attente"
            + (cause == RestartCause.Deconnexion ? " (sauf l'entrée dans le jeu, écran d'accueil ou de connexion reconnu)." : "."));
        NotifyOverlay(OverlayEventKind.Alert, announce);
        // Le bot peut encore planter pendant l'attente : le gardien doit alors pouvoir reprendre ce point.
        HoldCheckpoint(null);
        WriteHeartbeat(closedCleanly: false);
        var until = since + delay;
        string? still = null;
        var reentered = false;
        while (true)
        {
            await Task.Delay(TimeSpan.FromSeconds(1), token);
            if (LastJulienInput > julienBefore)
            {
                GiveUpRestart("Julien a touché le clavier ou la souris");
                return;
            }
            var now = DateTimeOffset.Now;
            var watch = ReadRestartWatch(stoppedAt);
            if (CycleRestart.GiveUp(watch, since, now) is { } giveUp)
            {
                GiveUpRestart(giveUp);
                return;
            }
            if (now < until)
            {
                continue;
            }
            // Déconnexion : le jeu est revenu à l'écran d'accueil ou de connexion : les deux clics du démarrage, une fois.
            var startup = StartupScreens.ScreenOf(_lastReading) is GameScreen.Accueil or GameScreen.Connexion;
            if (CycleRestart.ShouldReenter(cause, startup, watch.VeilSeen, LastJulienInput > julienBefore,
                _serverReader is { State: ReaderState.Connecte }, reentered))
            {
                reentered = true;
                await ReenterGameAsync();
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
        _night?.ExpectRestart(CycleRestart.French(cause));
        StartEngineHarvest();
        if (!EngineBusy)
        {
            GiveUpRestart("relance refusée (voir la raison ci-dessus)");
        }
    }

    // v0.5.13 : entrée dans le jeu après une déconnexion : l'arrêt de sécurité de LA déconnexion est levé (raison exacte), puis
    // les clics du démarrage déjà prouvés en jeu (RunStartupClicksAsync : accueil, « ENTER BITCRAFT » relu avant le clic, jamais
    // « LOG OUT » ni « EXIT », 2 clics par écran et 5 min au plus). Aucun programme fermé ni lancé.
    private async Task ReenterGameAsync()
    {
        if (_actions.IsSafetyHalt && _actions.HaltReason != _disconnectHaltReason)
        {
            return;
        }
        if (_actions.IsHalted)
        {
            _actions.Resume("relance après déconnexion : entrée dans le jeu (écran d'accueil ou de connexion reconnu)");
        }
        _log.Info(RestartLog, "Déconnexion : écran d'accueil ou de connexion reconnu, le bot entre dans le jeu (clics du démarrage).");
        await RunStartupClicksAsync();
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
        _night?.RestartAbandoned(why);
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
