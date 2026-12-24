using BitcraftBot.Core.Overlay;
using BitcraftBot.Engine;
using BitcraftBot.Perception.Screen;
using BitcraftBot.Server;

namespace BitcraftBot.App;

// v0.5.13 : relance du cycle complet après une panne passagère, pour une nuit seule (règles : Engine/CycleRestart.cs).
// Trois causes seulement : serveur en panne ou lecteur muet, personnage déconnecté par le jeu, fenêtre inconnue à l'écran.
// Le bot attend que la cause ait disparu (relue toutes les secondes), avec un délai croissant (30 s, 1, 2, 4 puis 5 min),
// puis relance le cycle par le même chemin que F3 (point de reprise compris). 6 relances par heure au plus.
// Pendant l'attente : AUCUN clic, AUCUNE touche, sauf l'entrée dans le jeu (écran d'accueil ou de connexion reconnu) et, v0.5.20
// (accord écrit de Julien, 22/12), UNE touche Échap si l'écran est bloqué depuis 5 min par une fenêtre ou un écran inconnu
// (CycleRestart.WhyNoEscape) ; écran pas revenu en jeu 15 s après = arrêt définitif (peut-être le menu du jeu), plus rien n'est envoyé.
// Tout autre arrêt est définitif : le point de reprise reste « retenu » et le gardien attend Julien.
public partial class MainWindow
{
    private const string RestartLog = "Relance";

    private readonly RestartBudget _restartBudget = new();
    // Raison exacte de l'arrêt de sécurité posé par une déconnexion du personnage par le jeu (MainWindow.Events.cs).
    private volatile string? _disconnectHaltReason;
    // « Vérifier, noter la raison, arrêter » en un seul geste : le voile (fil de l'écran) et le serveur (fil de l'interface) arrivent ensemble.
    private readonly Lock _disconnectGate = new();
    private long _physicalMouseTicks;
    // La dernière tâche lancée était le cycle complet.
    private volatile bool _lastTaskCycle;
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
            GameClosed = !IsGameRunning(),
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
        // Dès l'arrêt (et pas seulement après la coupe à arrêter) : une mort ou un voile « Signed out » à ce moment-là appartient à la relance.
        _restartPending = verdict.Restart;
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
            if (_restartBudget.NextDelay(DateTimeOffset.Now, cause) is not { } delay)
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
        var blind = false;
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
            // Liaison muette mais jeu à l'écran : un seul clic sans le serveur (Julien, 24/12).
            if (_engineWorld.Trouble is not null && !_firstHitBusy && !_travelBusy
                && CycleRestart.MayStopCutBlind(_serverReader?.State, _serverReader?.Trouble, ScreenNotReadyNow(), blind) && GesturesOkIgnoringReader())
            {
                blind = true;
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
        _log.Alerte(RestartLog, blind
            ? "Cycle arrêté pendant une coupe, liaison du serveur muette mais jeu à l'écran : UN clic au sol sans le serveur pour arrêter la coupe (dernière position connue), sinon le sac déborderait."
            : "Cycle arrêté pendant une coupe (serveur : récolte en cours) : clic au sol pour l'arrêter, sinon les troncs tomberaient au sol.");
        StoppingCutBlind.Value = blind;
        SkillResult r;
        try
        {
            r = await WalkRule.FirstClickAsync(WalkRule.CutStopPlaces(me, cut, blind), away => EngineGroundWalkAsync(away, WalkRule.FleeSteps, "arrêt de la coupe", null, token));
        }
        finally
        {
            StoppingCutBlind.Value = false;
        }
        if (blind)
        {
            // Pas de preuve possible : le serveur se tait. Le cycle relu à la relance dira si la coupe est arrêtée.
            // Un seul clic, réussi ou non (« n'a pas bougé » est normal sans le serveur) : aucune autre tentative dans cette attente.
            _log.Info(RestartLog, $"Clic d'arrêt de la coupe tenté une fois sans le serveur (retour du geste : {(r.IsOk ? "fait" : r.Reason)}) : preuve impossible tant que le serveur se tait ; la relance relira la coupe.");
            return;
        }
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

    // Gestes permis si l'on oublie le seul lecteur du serveur (écran, fenêtre du jeu, cadence, F7 / F8).
    private bool GesturesOkIgnoringReader()
    {
        StoppingCutBlind.Value = true;
        try
        {
            return _actions.WhyNot() is null;
        }
        finally
        {
            StoppingCutBlind.Value = false;
        }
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
            Down = _engineWorld?.Trouble is null && snap?.SignedIn == true && DangerWatch.IsDown(snap),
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
        var rank = n <= CycleRestart.MaxPerHour ? $"{n}/{CycleRestart.MaxPerHour}" : $"{n} (plafond de l'heure atteint : {CycleRestart.French(cause)}, le bot attend une place, D-133)";
        var announce = $"Cycle arrêté ({CycleRestart.French(cause)}) : relance n° {rank} dans {Describe(delay)} au plus tôt, "
            + "une fois la cause disparue.";
        _log.Alerte(RestartLog, $"{announce} Raison de l'arrêt : {stop.Reason}. Aucun clic ni aucune touche pendant l'attente"
            + " (sauf l'entrée dans le jeu, écran d'accueil ou de connexion reconnu, et une seule Échap si une fenêtre ou un écran"
            + $" inconnu bloque l'écran depuis {CycleRestart.EscapeAfter.TotalMinutes:0} min ; la croix d'une fenêtre reconnue ; le seul bouton d'un voile du jeu ; et la déconnexion par le menu si le jeu est revenu avant le bot).");
        NotifyOverlay(OverlayEventKind.Alert, announce);
        // Le bot peut encore planter pendant l'attente : le gardien doit alors pouvoir reprendre ce point.
        HoldCheckpoint(null);
        WriteHeartbeat(closedCleanly: false);
        var until = since + delay;
        string? still = null;
        var reentries = 0;
        DateTimeOffset? reentryEnd = null;
        var link = new ReconnectState();
        var elsewhere = new ElsewhereWatch();
        var crosses = 0;
        DateTimeOffset? lastCross = null, lastCrossClicked = null;
        DateTimeOffset? troubleUntil = null;
        DateTimeOffset? blockedSince = null;
        DateTimeOffset? escapedAt = null;
        var escapeSent = false;
        string? escapeRefused = null;
        // Après Échap : lectures « en jeu » de suite (une lecture comptée une fois, à sa date).
        var inGameInARow = 0;
        var lastReadingCounted = DateTime.MinValue;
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
            // Liaison fermée comprise : elle est rouverte ci-dessous dès que le jeu est à l'accueil (MaxServerWait en tout).
            troubleUntil = watch.ServerTrouble ? now : troubleUntil;
            if (CycleRestart.GiveUp(watch, since, now, troubleUntil) is { } giveUp)
            {
                GiveUpRestart(giveUp);
                return;
            }
            // Le compte joue ailleurs alors que le jeu de ce PC est à l'accueil ou fermé : c'est Julien, le bot n'y touche plus.
            if (elsewhere.Update(TitleNow() || !IsGameRunning(), watch.SignedIn == true && !watch.ServerTrouble, _engineWorld?.Snapshot?.Position, now))
            {
                GiveUpRestart("le personnage se déplace alors que le jeu de ce PC n'est pas en jeu : compte connecté ailleurs, jamais de reconnexion");
                return;
            }
            // 24/12 : la carte ne compte pas pour Échap (sa touche la ferme) : sans cela, l'attente durait 2 h.
            if (!watch.ServerTrouble && watch.SignedIn == true)
            {
                await CloseStrayMapAsync();
            }
            // v0.5.20 : une touche Échap au plus par attente (toute cause, écran bloqué depuis 5 min), puis l'écran est revérifié.
            // Seule une lecture récente (4 s au plus) montrant une fenêtre ou un écran inconnu fait avancer le décompte (relecture du 22/12).
            var escapeScreen = EscapeScreenNow(watch);
            blockedSince = CycleRestart.BlockedSince(blockedSince, escapeScreen, now, watch.SignedIn);
            // 24/12 (D-143) : d'abord la croix de la fenêtre, 1 min après. Échap reste la dernière chance, à 5 min.
            if (!escapeSent && CycleRestart.MayCloseWindow(EscapeInputNow(blockedSince, now, watch, julienBefore, escapeScreen), crosses, lastCross))
            {
                lastCross = now;
                if (await CloseUnknownWindowAsync(julienBefore, token))
                {
                    crosses++;
                    lastCrossClicked = now;
                    continue;
                }
            }
            if (escapedAt is { } sentAt)
            {
                var readingAt = _lastReadingAt;
                if (readingAt > sentAt.LocalDateTime && readingAt != lastReadingCounted)
                {
                    lastReadingCounted = readingAt;
                    inGameInARow = escapeScreen == EscapeScreen.EnJeu ? inGameInARow + 1 : 0;
                }
                var after = CycleRestart.AfterEscape(inGameInARow, now - sentAt);
                if (after == EscapeAfterVerdict.Arret)
                {
                    EscapeFailed(watch.ScreenNotReady);
                    return;
                }
                if (after == EscapeAfterVerdict.Attendre)
                {
                    continue;
                }
                escapedAt = null;
                _log.Info(RestartLog, $"Échap : écran de nouveau en jeu ({CycleRestart.InGameReadingsAfterEscape} lectures de suite), la relance continue.");
            }
            else if (!escapeSent && TryEscapeNow(blockedSince, now, watch, julienBefore, escapeScreen,
                CycleRestart.CrossPending(crosses, lastCrossClicked, now)) is { } refused)
            {
                if (refused.Length > 0 && refused != escapeRefused)
                {
                    escapeRefused = refused;
                    _log.Info(RestartLog, $"Échap pas envoyée pour l'instant : {refused}.");
                }
            }
            else if (!escapeSent)
            {
                var r = await _actions.PressRestartEscapeAsync("Relance : Échap (écran bloqué depuis 5 min)");
                // Envoyée, ou peut-être à moitié (interrompue, erreur) : comptée comme envoyée, l'écran est revérifié.
                if (r.Outcome != Input.Actions.ActionOutcome.Refuse)
                {
                    escapeSent = true;
                    escapedAt = DateTimeOffset.Now;
                    _log.Alerte(RestartLog, $"Écran bloqué depuis {CycleRestart.EscapeAfter.TotalMinutes:0} min ({watch.ScreenNotReady}) : "
                        + $"une touche Échap ({r.Detail}). Écran revérifié pendant {CycleRestart.EscapeProof.TotalSeconds:0} s.");
                    continue;
                }
                if (r.Detail != escapeRefused)
                {
                    escapeRefused = r.Detail;
                    _log.Info(RestartLog, $"Échap refusée par le contrôleur : {r.Detail}.");
                }
            }
            if (now < until)
            {
                continue;
            }
            // 24/12 (D-142) : voile « Signed out » quitté, lecteur reconnecté avant le jeu, jeu relancé s'il est fermé.
            if (await RecoverLinkAsync(link, watch, julienBefore, stoppedAt, token))
            {
                continue;
            }
            // Toute cause : le jeu est revenu à l'écran d'accueil ou de connexion : les deux clics du démarrage (MayTryReentry).
            var startup = StartupScreens.ScreenOf(_lastReading) is GameScreen.Accueil or GameScreen.Connexion;
            if (CycleRestart.ShouldReenter(cause, startup, watch.VeilSeen, LastJulienInput > julienBefore,
                _serverReader is { State: ReaderState.Connecte }, !CycleRestart.MayTryReentry(reentries, reentryEnd, now),
                watch.SignedIn == true))
            {
                reentries++;
                await ReenterGameAsync();
                reentryEnd = DateTimeOffset.Now;
                // Le jeu est peut-être en train de se relier : pas de reconnexion du lecteur juste après (ReaderReconnect.AfterEntry).
                link.LastEntryEnd = reentryEnd;
                link.TitleSince = null;
                continue;
            }
            var missing = CycleRestart.StillThere(watch) ?? WhyNoRestartNow();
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
        if (OnlyDisconnectHalt())
        {
            _actions.Resume("relance après déconnexion : personnage de nouveau en jeu (serveur et écran)");
        }
        _restartBudget.Record(DateTimeOffset.Now);
        _log.Info(RestartLog, $"Cause disparue ({CycleRestart.French(cause)}) : relance du cycle au point de reprise (comme F3).");
        _night?.ExpectRestart(CycleRestart.French(cause));
        StartEngineHarvest(resumeKind: _taskKind);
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
        if (_actions.IsHalted && !OnlyDisconnectHalt())
        {
            _log.Alerte(RestartLog, $"Entrée dans le jeu refusée : actions bloquées ({_actions.HaltReason}).");
            return;
        }
        if (_actions.IsHalted)
        {
            _actions.Resume("relance après déconnexion : entrée dans le jeu (écran d'accueil ou de connexion reconnu)");
        }
        _log.Info(RestartLog, "Déconnexion : écran d'accueil ou de connexion reconnu, le bot entre dans le jeu (clics du démarrage).");
        await RunStartupClicksAsync();
    }

    // v0.5.20 : null = Échap permise maintenant ; "" = rien à dire (écran en jeu ou trop tôt) ; sinon la raison, notée une fois.
    private string? TryEscapeNow(DateTimeOffset? blockedSince, DateTimeOffset now, RestartWatch watch, DateTime julienBefore,
        EscapeScreen screen, bool crossPending)
    {
        var why = CycleRestart.WhyNoEscape(EscapeInputNow(blockedSince, now, watch, julienBefore, screen) with { CrossPending = crossPending });
        if (why is null)
        {
            return null;
        }
        // Raisons ordinaires (écran en jeu, attente des 5 min) : rien au journal.
        return blockedSince is null || now - blockedSince.Value < CycleRestart.EscapeAfter ? "" : why;
    }

    private EscapeInput EscapeInputNow(DateTimeOffset? blockedSince, DateTimeOffset now, RestartWatch watch, DateTime julienBefore, EscapeScreen screen) => new()
    {
        BlockedSince = blockedSince,
        Now = now,
        AlreadySent = false,
        // Limite connue : une souris seulement déplacée (sans clic ni molette) n'est pas vue comme Julien.
        JulienSince = LastJulienInput > julienBefore,
        VeilSeen = watch.VeilSeen,
        OverlayHalt = IsOverlayHalt(),
        OtherHalt = _actions.IsHalted,
        ReaderConnected = _serverReader is { State: ReaderState.Connecte },
        ServerTrouble = watch.ServerTrouble,
        SignedIn = watch.SignedIn,
        LimitReached = watch.LimitReached,
        Screen = screen,
    };

    // v0.5.20 : lecture de l'écran vue par la règle d'Échap (CycleRestart.ScreenFor). Fenêtre : celles qui bloquent les gestes, lues
    // il y a moins de 3 s ; écran inconnu : classé « Inconnu ». Le chat ouvert, la carte ou une boîte oui / non ne comptent pas.
    private EscapeScreen EscapeScreenNow(RestartWatch watch)
    {
        var reading = _lastReading;
        var screen = StartupScreens.ScreenOf(reading);
        var windowOpen = _view is { } v && DateTime.Now - v.At < TimeSpan.FromSeconds(3) && v.Windows.Any(w => w.Kind == WindowKind.Fenetre);
        return CycleRestart.ScreenFor(reading is not null, DateTime.Now - _lastReadingAt,
            screen is GameScreen.Accueil or GameScreen.Connexion or GameScreen.Chargement or GameScreen.Voile,
            // Barres du jeu cachées (dialogue, fenêtre pas reconnue) : écran inconnu aussi, sinon rien ne le débloquait jamais.
            windowOpen, screen is GameScreen.Inconnu or GameScreen.InterfaceCachee, watch.ScreenNotReady is null);
    }

    // v0.5.20 : Échap envoyée, écran toujours pas en jeu 15 s après : peut-être le menu du jeu. Arrêt de sécurité (plus aucune touche
    // ni aucun clic, capacités comprises) et arrêt définitif de la relance : le bot attend Julien.
    private void EscapeFailed(string? screen)
    {
        var why = $"Échap envoyée, écran toujours pas en jeu {CycleRestart.EscapeProof.TotalSeconds:0} s après ({screen ?? "?"}) : "
            + "peut-être le menu du jeu, plus rien n'est envoyé";
        _actions.Halt("Échap de la relance sans retour en jeu (menu du jeu ?)", Input.Actions.HaltKind.Securite);
        GiveUpRestart(why);
    }

    private bool OnlyDisconnectHalt() => CycleRestart.MayLiftHalt(_actions.IsSafetyHalt, _actions.HaltReason, _disconnectHaltReason);

    // Ce qui empêche encore la relance côté fenêtre (geste manuel en cours, tâche déjà relancée…), null = rien.
    private string? WhyNoRestartNow()
    {
        if (EngineBusy)
        {
            return "une tâche tourne déjà";
        }
        if (_actions.IsHalted && !OnlyDisconnectHalt())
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
