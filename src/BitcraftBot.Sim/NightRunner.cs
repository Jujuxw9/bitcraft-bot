using BitcraftBot.Server.World;
using System.Text;
using BitcraftBot.Core.Logging;
using BitcraftBot.Core.Safety;
using BitcraftBot.Engine;

namespace BitcraftBot.Sim;

// Une nuit simulée : lance la vraie boucle (WoodCycleLoop, avec HarvestWoodLoop dedans) sur le monde inventé, puis
// joue le rôle de la fenêtre quand la tâche s'arrête. Ce que la fenêtre ne sait pas encore faire seule (relancer après
// une panne, fuir, fermer une fenêtre inconnue, changer de forêt) est compté comme une « aide du simulateur » : chaque
// aide est un trou dans l'autonomie du bot, à combler avant une vraie nuit.
public sealed class NightRunner
{
    private readonly SimConfig _cfg;
    private readonly SimWorld _world;
    private readonly SimSkills _skills;
    private readonly TaskRunner _runner;
    private readonly MemoryLog _log;
    private readonly OnlineTime _online = new();
    private long _finishedTotal = 10_000_000;
    private bool _assist;

    public NightRunner(SimConfig cfg, bool assist = true)
    {
        _cfg = cfg;
        _assist = assist;
        _world = new SimWorld(cfg);
        // Mémoire du module danger (morts, coins dangereux) : propre à chaque nuit.
        DangerRecovery.ResetMemory();
        _skills = new SimSkills(_world, cfg);
        _world.GestureProbe = () => _skills.ActiveGesture;
        _world.Screen = _skills.Screen;
        _log = new MemoryLog(_world);
        _skills.TripLog = _log.Write;
        _runner = new TaskRunner(_world, _skills, _world, _log) { Checkpoints = new MemoryCheckpoints(), ReportSink = new BilanSink(this) };
        _skills.AfterWait = WatchLimits;
        _world.GameCameBack = SignIn;
    }

    public SimWorld World => _world;
    public List<StopRecord> Stops { get; } = [];
    public List<(DateTimeOffset At, string Kind, string Text)> Assists { get; } = [];
    public MemoryLog Log => _log;
    public TimeSpan BotOnline { get; private set; }
    public TimeSpan MaxToday { get; private set; }
    public DateTimeOffset? EndedAt { get; private set; }
    public string EndReason { get; private set; } = "";
    public Dictionary<string, int> Counters { get; } = [];
    public TimeSpan LongestIdle { get; private set; }

    private DateTimeOffset? _sessionStart;
    private DateTimeOffset _lastProgressAt;
    private int _lastHits;
    private int _lastDeposited;

    // Sur un fil sans contexte (une fenêtre ou un test en a un) : les suites du moteur s'enchaînent alors sur le fil du lanceur.
    public Task RunAsync() => Task.Run(NightAsync);

    private async Task NightAsync()
    {
        var end = _cfg.Start + _cfg.Duration;
        // Julien a joué plus tôt dans la journée (compte dans les 8 h).
        var playedFrom = _cfg.Start - _cfg.JulienPlayedToday - TimeSpan.FromMinutes(30);
        _online.Update(playedFrom + _cfg.JulienPlayedToday, true, playedFrom.ToUnixTimeSeconds(), _finishedTotal);
        _finishedTotal += (long)_cfg.JulienPlayedToday.TotalSeconds;
        _online.Update(_cfg.Start, false, null, _finishedTotal);
        _sessionStart = _cfg.Start;
        _world.SignInAt = _cfg.Start;
        _lastProgressAt = _world.Now;
        var relaunchesWithoutProgress = 0;
        var backoff = TimeSpan.FromSeconds(30);

        while (_world.Now < end)
        {
            UpdateOnline();
            if (_online.DayIsOver(_world.Now))
            {
                // Limite de 8 h par jour : déconnexion, attente du changement de journée (6 h).
                SignOut();
                var next = OnlineTime.DayStart(_world.Now).AddDays(1);
                Note("limite 8 h", $"8 h atteintes aujourd'hui : bot déconnecté jusqu'à {next.ToOffset(_cfg.Start.Offset):HH:mm}");
                Idle(next > end ? end : next);
                if (_world.Now < end)
                {
                    SignIn();
                }
                continue;
            }
            if (!_world.SignedIn && !_assist)
            {
                LostKind = "jeu pas revenu après déconnexion";
                EndReason = "personnage déconnecté, le bot ne reconnecte pas le jeu";
                break;
            }
            if (!_world.SignedIn)
            {
                // D-133 : relance avec une attente qui s'allonge.
                Idle(_world.Now + backoff);
                backoff = TimeSpan.FromTicks(Math.Min(backoff.Ticks * 2, TimeSpan.FromMinutes(10).Ticks));
                SignIn();
                Assist("relance après coupure", "reconnexion du bot puis du jeu (D-133) : pas encore faite par la boucle");
                continue;
            }
            backoff = TimeSpan.FromSeconds(30);

            _world.FaultsOn = true;
            Counters["lancements"] = Counters.GetValueOrDefault("lancements") + 1;
            // Monde du simulateur centré ailleurs que la vraie Riverwood : la base des zones = la Riverwood simulée.
            var cycle = new WoodCycleLoop(_cfg.Tier, new HarvestOptions { Kind = _cfg.Kind, Relaunched = Stops.Count > 0, OneTour = OneTour }, Zones());
            _felledAtLaunch = _world.Tally.TreesFelled;
            _lastProgressAt = _world.Now;
            var restored = Stops.Count > 0 ? _runner.Checkpoints?.Load()?.Counters : null;
            var gate = new StartGate();
            var refused = _runner.Start(new GatedTask(cycle, gate));
            if (refused is not null)
            {
                throw new InvalidOperationException(refused);
            }
            try
            {
                gate.Open();
                _skills.Pump(_runner.Completion);
                await _runner.Completion.ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                _world.Tally.Anomaly(_world.Now, "tâche plantée", ex.ToString());
            }
            _world.FaultsOn = false;
            foreach (var k in new[] { WoodCycleLoop.Deposits, WoodCycleLoop.Cycles })
            {
                // Additionnés d'une tâche à l'autre, sans ce que la tâche a repris du point de reprise.
                Counters[k] = Counters.GetValueOrDefault(k) + _runner.Status.Counters.GetValueOrDefault(k) - (restored?.GetValueOrDefault(k) ?? 0);
            }
            var stop = _runner.Status.LastStop!;
            Stops.Add(new StopRecord(stop.At, stop.Kind, stop.Reason, _log.Tail(12)));
            var lines = _log.Lines.Skip(_logMark).ToList();
            _logMark = _log.Lines.Count;
            var trip = lines.FindIndex(l => l.Contains("aller-retour n°", StringComparison.Ordinal));
            if (trip >= 0 && lines.Skip(trip).FirstOrDefault(l => l.Contains("Reprise du point de", StringComparison.Ordinal)) is { } again)
            {
                _world.Tally.Anomaly(stop.At, "point de reprise relu dans le cycle",
                    $"après un aller-retour, la récolte reprend le point de reprise de la même tâche : compteurs, échecs et liste noire ajoutés une seconde fois ({again[9..]})");
            }
            if (stop.Reason.Contains("n'est pas entré dans le chariot", StringComparison.Ordinal) && _world.Cart.Slots.Any(b => b.Qty < b.Cap))
            {
                _world.Tally.Anomaly(stop.At, "faux arrêt « bois pas entré »",
                    $"arrêt alors que le chariot a de la place ({string.Join(" + ", _world.Cart.Slots.Select(b => $"{b.Qty}/{b.Cap}"))}) : l'arbre abattu n'a donné aucun tronc pendant la coupe suivie (arbre déjà entamé ?)");
            }
            if (stop.Kind == StopKind.Erreur)
            {
                _world.Tally.Anomaly(stop.At, "erreur du moteur", stop.Reason);
            }
            if (_world.Now >= end)
            {
                break;
            }
            // 24/12 : essai court d'un tour : fin normale après le tour = nuit finie.
            if (OneTour && stop.Kind == StopKind.Fin && stop.Reason == WoodCycleLoop.OneTourDone)
            {
                EndReason = stop.Reason;
                TourDone = true;
                break;
            }
            if (_stopForLimit)
            {
                _stopForLimit = false;
                if (_sessionCapHit)
                {
                    _sessionCapHit = false;
                    _sessionStart = _world.Now;
                    Assist("plafond de session", "plafond de 6 h par session atteint (actif même « Durée max » décochée) : relancé par le simulateur, le bot s'arrêterait là");
                }
                continue;
            }

            var progressed = _world.Tally.TreesFelled > _lastHits || _world.Tally.LogsDeposited > _lastDeposited;
            _lastHits = _world.Tally.TreesFelled;
            _lastDeposited = _world.Tally.LogsDeposited;
            relaunchesWithoutProgress = progressed ? 0 : relaunchesWithoutProgress + 1;
            if (!_assist)
            {
                // v0.5.13 : relance comme le bot (CycleRestart), sans Échap ni reconnexion du jeu.
                if (BotRestart(stop) is { } lost)
                {
                    EndReason = lost;
                    break;
                }
                continue;
            }
            if (relaunchesWithoutProgress >= 6)
            {
                EndReason = $"6 relances de suite sans aucun arbre ni dépôt ; dernier arrêt : {stop.Reason}";
                break;
            }
            var recovered = Recover(stop);
            for (var k = 0; recovered && k < 10 && (_world.Down || _world.UnknownWindow is not null || _world.Enemy is { } en && en.Pos.DistanceTo(_world.Me) < 20); k++)
            {
                recovered = Recover(stop);
            }
            if (!recovered)
            {
                EndReason = $"arrêt que le simulateur ne sait pas rattraper : {stop.Reason}";
                break;
            }
        }
        if (_world.SignedIn)
        {
            SignOut();
        }
        else if (!_signedOutCounted)
        {
            var len = (_world.DisconnectedAt ?? _world.Now) - _world.SignInAt;
            _botOnline += len;
            _signedOutCounted = true;
        }
        EndedAt = _world.Now;
        if (EndReason == "")
        {
            EndReason = "fin de la nuit simulée";
        }
        BotOnline = _botOnline;
    }

    // Zones passées au cycle. Monde du simulateur centré ailleurs que la vraie Riverwood : la base = la Riverwood simulée.
    // CutCells : cases proposées UNE fois au début de la nuit, comme l'onglet Nuit avant F3 (MainWindow.NightTab.cs : CartReachable
    // depuis le stash dans le rayon de la carte, puis CutArea.Propose), et gardées pour toutes les relances (même fichier des cases).
    private ZoneSettings Zones()
    {
        var home = ZoneSettings.AroundRiverwood with { Home = _world.Riverwood.Server };
        if (!_cfg.CutCells)
        {
            return home;
        }
        if (ChosenCells is null)
        {
            var stash = _world.StashAt.Server;
            var zones = new ZoneCircuit(home) { Terrain = _world.TerrainCell };
            var reach = CutArea.CartReachable(stash, stash, NightMapRadius, _world.TerrainCell);
            ChosenCells = CutArea.Propose(_world.TreesAround(_world.StashAt, NightMapRadius + 5), _cfg.Tier, zones, reach, [], _world.Now.UtcDateTime);
            Note("cases", $"{ChosenCells.Count} case(s) de coupe proposées par l'onglet Nuit");
            _log.Write(LogLevel.Info, $"Onglet Nuit (simulé) : {ChosenCells.Count} case(s) de coupe proposées ; le bot ne coupe que dedans.");
        }
        return home with { Cells = ChosenCells };
    }

    // NightMap.Radius de la fenêtre (cases autour du stash).
    public const double NightMapRadius = 145;

    public HashSet<(int E, int N)>? ChosenCells { get; private set; }

    private TimeSpan _botOnline;
    private bool _stopForLimit;
    private bool _sessionCapHit;

    private readonly RestartBudget _budget = new();

    // Variantes de f3d7a58 : une Échap après 5 min d'écran bloqué ; écran d'accueil reconnu après une déconnexion.
    public bool EscapeAfter5Min { get; init; }
    // 24/12 : essai court d'un tour (HarvestOptions.OneTour) ; TourDone : le tour est allé au bout ; TourBilan : gestes du dernier lancement.
    public bool OneTour { get; init; }
    public bool TourDone { get; private set; }
    public void SetTourBilan(string text) => TourBilan = text;
    public string? TourBilan { get; private set; }
    public bool StartupRecognized { get; init; } = true;

    // MainWindow.Restart.cs StopCutAfterStopAsync : clic au sol dès que les gestes sont permis, 2 min au plus.
    private void StopCutAfterStop(StopInfo stop)
    {
        if (stop.Kind == StopKind.ArretDemande)
        {
            return;
        }
        var deadline = _world.Now + TimeSpan.FromMinutes(2);
        var blind = false;
        while (_world.Cutting is not null)
        {
            var blocked = !_world.SignedIn || _world.Trouble is not null || _world.UnknownWindow is not null || _world.Down;
            // Liaison muette mais jeu à l'écran : un seul clic sans le serveur (MainWindow.Restart.cs, CycleRestart.MayStopCutBlind).
            var screenNotReady = !_world.SignedIn ? "accueil" : _world.UnknownWindow ?? (_skills.Screen.MapOpen ? "carte" : _world.Down ? "à terre" : null);
            if (blocked && CycleRestart.MayStopCutBlind(_world.LinkClosed ? Server.ReaderState.Perdu : Server.ReaderState.Connecte, _world.Trouble, screenNotReady, blind))
            {
                blind = true;
                _world.StopCut();
                Counters["coupe arrêtée sans le serveur"] = Counters.GetValueOrDefault("coupe arrêtée sans le serveur") + 1;
                return;
            }
            if (!blocked)
            {
                _world.StopCut();
                Counters["coupe arrêtée après arrêt"] = Counters.GetValueOrDefault("coupe arrêtée après arrêt") + 1;
                return;
            }
            if (_world.Now > deadline)
            {
                Counters["coupe pas arrêtée (2 min)"] = Counters.GetValueOrDefault("coupe pas arrêtée (2 min)") + 1;
                return;
            }
            Idle(_world.Now + TimeSpan.FromSeconds(1));
        }
    }

    // Catégorie de la nuit perdue (null = finie ou relancée) : fenêtre, déconnexion, plafond, définitif.
    public string? LostKind { get; private set; }

    // Relance de la fenêtre v0.5.13 (MainWindow.Restart.cs), règles du moteur (CycleRestart). Null = relancé ; sinon raison de fin.
    private string? BotRestart(StopInfo stop)
    {
        _world.WaitingRestart = true;
        try
        {
            return BotRestartCore(stop);
        }
        finally
        {
            _world.WaitingRestart = false;
        }
    }

    private string? BotRestartCore(StopInfo stop)
    {
        var windowStop = _world.UnknownWindow is not null && stop.Reason.Contains("fenêtre inconnue", StringComparison.Ordinal);
        // Le bot voit une fenêtre comme « écran pas prêt » : geste raté (Echec), pas un arrêt de sécurité du contrôleur.
        var asSeen = windowStop ? stop with { Kind = StopKind.Echec } : stop;
        // Jeu planté : sortie sans ligne « signed out » côté serveur, donc pas l'arrêt de sécurité d'une déconnexion (MainWindow.Events.cs).
        var disconnected = !_world.SignedIn && !_world.QuietSignOut;
        var verdict = CycleRestart.Classify(new RestartInput
        {
            Stop = asSeen,
            CycleTask = true,
            // Blocage de la fenêtre (premier coup bloquant) : ni arrêt de sécurité ni panne, BlockHalt (MainWindow.Restart.cs ConsiderRestart).
            SafetyHalt = disconnected || (stop.Kind == StopKind.ArretSecurite && !windowStop && stop.Cause != StopCause.ServeurEnPanne && _world.BlockHalt is null),
            BlockHalt = _world.BlockHalt is not null,
            DisconnectHalt = disconnected,
            ServerTrouble = _world.Trouble is not null,
            // Jeu fermé : la dernière lecture de l'écran reste « fraîche » 4 s (CycleRestart.ReadingMaxAge), puis l'écran n'est plus lu.
            ScreenBlocked = _world.UnknownWindow is not null || _skills.Screen.MapOpen
                || _world.GameClosed && _world.CrashedAt is { } crash && _world.Now - crash > CycleRestart.ReadingMaxAge,
            LimitReached = _online.DayIsOver(_world.Now),
            GameClosed = _world.GameClosed,
        });
        if (verdict.Cause is not { } cause)
        {
            LostKind = "arrêt définitif";
            return $"arrêt définitif, pas de relance ({verdict.Reason}) : {stop.Reason}";
        }
        if (_budget.NextDelay(_world.Now, cause) is not { } delay)
        {
            LostKind = "plafond de relances";
            return $"{CycleRestart.MaxPerHour} relances en 1 h : arrêt définitif ({stop.Reason})";
        }
        StopCutAfterStop(stop);
        var since = _world.Now;
        var reentries = 0;
        DateTimeOffset? reentryEnd = null;
        // MainWindow.Reconnect.cs : voile « Signed out », puis lecteur reconnecté avant le jeu (mêmes règles du moteur).
        var (linkTries, veilClicks) = (0, 0);
        DateTimeOffset? linkEnd = null, titleSince = null, veilAt = null, linkTrouble = null;
        DateTimeOffset? troubleUntil = null;
        var escaped = false;
        var (crosses, logouts) = (0, 0);
        var launches = 0;
        DateTimeOffset? lastLaunch = null;
        DateTimeOffset? lastCross = null, lastLogout = null, inGameSince = null;
        DateTimeOffset? blockedSince = null;
        Counters["relances bot"] = Counters.GetValueOrDefault("relances bot") + 1;
        while (true)
        {
            Idle(_world.Now + CycleRestart.Poll);
            var watch = new RestartWatch
            {
                ServerTrouble = _world.LinkClosed || _world.SignedIn && _world.Trouble is not null,
                SignedIn = _world.SignedIn,
                Down = _world.SignedIn && _world.Trouble is null && _world.Down,
                PositionKnown = true,
                ScreenNotReady = _world.UnknownWindow ?? (_skills.Screen.CloseStrayDuringWait() ? "carte du monde ouverte" : null),
                OtherSafetyHalt = _world.DeathHalt is not null,
                LimitReached = _online.DayIsOver(_world.Now),
                VeilSeen = _world.ElsewhereVeil,
            };
            if (_world.Now >= _cfg.Start + _cfg.Duration)
            {
                return null;
            }
            troubleUntil = watch.ServerTrouble ? _world.Now : troubleUntil;
            if (CycleRestart.GiveUp(watch, since, _world.Now, troubleUntil) is { } giveUp)
            {
                LostKind = _world.ElsewhereVeil ? "compte pris ailleurs" : _world.GameClosed ? "jeu fermé, pas relancé" : !_world.SignedIn ? "jeu pas revenu après déconnexion" : _world.UnknownWindow is not null ? "fenêtre restée ouverte" : "attente abandonnée";
                return $"relance abandonnée ({giveUp}) ; {LostKind} ({stop.Reason})";
            }
            // v0.5.20 : vraie règle du bot (CycleRestart.ScreenFor / BlockedSince / WhyNoEscape / AfterEscape), comme
            // MainWindow.Restart.cs. Écran lu à chaque tour (lecture fraîche) ; hors connexion = écran de démarrage.
            var covered = _world.UnknownWindow is not null || _skills.Screen.MapOpen;
            var screen = CycleRestart.ScreenFor(true, TimeSpan.Zero, !_world.SignedIn, covered, false, !covered);
            blockedSince = CycleRestart.BlockedSince(blockedSince, screen, _world.Now, _world.SignedIn);
            var gesture = new EscapeInput
            {
                BlockedSince = blockedSince,
                Now = _world.Now,
                AlreadySent = escaped,
                ReaderConnected = _world.SignedIn && !_world.LinkClosed,
                ServerTrouble = _world.Trouble is not null,
                SignedIn = _world.SignedIn,
                LimitReached = watch.LimitReached,
                Screen = screen,
            };
            // Annonce du serveur : un voile du jeu, qu'Échap ne ferme pas ; son bouton « Okay » (CycleRestart.ShouldLeaveVeil).
            if (_world.UnknownWindow == SimWorld.Announcement)
            {
                blockedSince = null;
                if (_world.Now - since >= delay && _world.SignedIn && CycleRestart.ShouldLeaveVeil(true, _world.ElsewhereVeil, false, veilClicks, veilAt, _world.Now))
                {
                    veilClicks++;
                    veilAt = _world.Now;
                    CloseWindow("annonce fermée (Okay)", "annonce : bouton « Okay » raté");
                }
                if (_world.UnknownWindow is not null)
                {
                    continue;
                }
            }
            else if (EscapeAfter5Min && !escaped && CycleRestart.MayCloseWindow(gesture, crosses, lastCross))
            {
                crosses++;
                lastCross = _world.Now;
                CloseWindow("fenêtre fermée (croix)", "croix de la fenêtre ratée");
                continue;
            }
            if (EscapeAfter5Min && !escaped && CycleRestart.WhyNoEscape(gesture with { CrossPending = CycleRestart.CrossPending(crosses, lastCross, _world.Now) }) is null)
            {
                escaped = true;
                Note("échap", $"une touche Échap (règle du bot) : fenêtre « {_world.UnknownWindow} » fermée");
                if (!_world.Misses(_cfg.EscapeLostChance, "Échap : la fenêtre reste ouverte"))
                {
                    _world.UnknownWindow = null;
                    _world.UnknownWindowUntil = null;
                    _skills.Screen.GameReset();
                }
                Counters["échap"] = Counters.GetValueOrDefault("échap") + 1;
                // Après Échap : deux lectures « en jeu » de suite avant 15 s, sinon arrêt définitif (règle du bot).
                var sentAt = _world.Now;
                var inGame = 0;
                var after = EscapeAfterVerdict.Attendre;
                while (after == EscapeAfterVerdict.Attendre)
                {
                    Idle(_world.Now + TimeSpan.FromSeconds(1));
                    // Comme la fenêtre (MainWindow.Restart.cs) : la carte laissée ouverte par le bot est refermée aussi pendant ces 15 s.
                    if (_world.SignedIn && _world.UnknownWindow is null)
                    {
                        _skills.Screen.CloseStrayDuringWait();
                    }
                    inGame = _world.UnknownWindow is null && !_skills.Screen.MapOpen && _world.SignedIn ? inGame + 1 : 0;
                    after = CycleRestart.AfterEscape(inGame, _world.Now - sentAt);
                }
                if (after == EscapeAfterVerdict.Arret)
                {
                    LostKind = "écran pas revenu après Échap";
                    return $"arrêt définitif : écran pas revenu en jeu {CycleRestart.EscapeProof.TotalSeconds:0} s après Échap ({stop.Reason})";
                }
            }
            var atTitle = !_world.SignedIn && !_world.SignedOutVeil && !_world.GameReconnecting && !_world.GameClosed && !_world.GameLoading && StartupRecognized;
            titleSince = atTitle ? titleSince ?? _world.Now : null;
            linkTrouble = watch.ServerTrouble ? linkTrouble ?? _world.Now : null;
            if (_world.Now - since >= delay && !_world.SignedIn && _world.SignedOutVeil)
            {
                if (CycleRestart.ShouldLeaveVeil(true, _world.ElsewhereVeil, false, veilClicks, veilAt, _world.Now))
                {
                    veilClicks++;
                    veilAt = _world.Now;
                    _world.SignedOutVeil = _world.Misses(_cfg.SignInLostChance, "bouton du voile « Signed out » raté");
                }
                continue;
            }
            var linkState = _world.LinkClosed ? Server.ReaderState.Perdu : Server.ReaderState.Connecte;
            inGameSince = _world.SignedIn && _world.UnknownWindow is null && !_skills.Screen.MapOpen ? inGameSince ?? _world.Now : null;
            if (_world.Now - since >= delay && ReaderReconnect.IsDead(linkState, linkTrouble, _world.Now))
            {
                var input = new ReconnectInput
                {
                    Now = _world.Now, State = linkState, TroubleSince = linkTrouble, GameRunning = !_world.GameClosed, TitleSince = titleSince,
                    Tries = linkTries, LastEnd = linkEnd, LastEntryEnd = reentryEnd,
                };
                if (ReaderReconnect.ShouldLogOut(input, inGameSince, _world.ElsewhereVeil, false, logouts, lastLogout))
                {
                    logouts++;
                    lastLogout = _world.Now;
                    if (!_world.Misses(_cfg.SignInLostChance, "déconnexion par le menu ratée"))
                    {
                        _world.Disconnect();
                        // Retour direct à l'écran de connexion, sans voile.
                        _world.SignedOutVeil = false;
                        Counters["déconnexion par le menu"] = Counters.GetValueOrDefault("déconnexion par le menu") + 1;
                    }
                    continue;
                }
                if (ReaderReconnect.WhyNot(input) is null)
                {
                    linkTries++;
                    Idle(_world.Now + TimeSpan.FromSeconds(10));
                    _world.LinkClosed = _world.ServerDown;
                    linkEnd = _world.Now;
                    Counters["lecteur reconnecté"] = Counters.GetValueOrDefault("lecteur reconnecté") + (_world.LinkClosed ? 0 : 1);
                }
                continue;
            }
            // MainWindow.Reconnect.cs : jeu fermé (planté), bot connecté : relancé par Steam.
            if (_world.Now - since >= delay && !_world.SignedIn
                && ReaderReconnect.ShouldLaunchGame(linkState, watch.ServerTrouble, !_world.GameClosed, launches, lastLaunch, _world.Now, _world.ElsewhereVeil))
            {
                launches++;
                lastLaunch = _world.Now;
                _world.LaunchGame();
                Counters["jeu relancé par Steam"] = Counters.GetValueOrDefault("jeu relancé par Steam") + 1;
                continue;
            }
            if (_world.Now - since >= delay && CycleRestart.ShouldReenter(cause, atTitle, _world.ElsewhereVeil, false, !_world.LinkClosed, !CycleRestart.MayTryReentry(reentries, reentryEnd, _world.Now), _world.SignedIn))
            {
                reentries++;
                if (!_world.ServerDown && !_world.Misses(_cfg.SignInLostChance, "retour en jeu raté"))
                {
                    SignIn();
                }
                reentryEnd = _world.Now;
                Counters["retour en jeu"] = Counters.GetValueOrDefault("retour en jeu") + 1;
                continue;
            }
            if (_world.Now - since >= delay && CycleRestart.StillThere(watch) is null)
            {
                _budget.Record(_world.Now);
                Note("relance bot", $"{CycleRestart.French(cause)} : relance après {(_world.Now - since).TotalSeconds:0} s");
                return null;
            }
        }
    }

    private void CloseWindow(string counter, string missed)
    {
        if (!_world.Misses(_cfg.EscapeLostChance, missed))
        {
            _world.UnknownWindow = null;
            _world.UnknownWindowUntil = null;
        }
        Counters[counter] = Counters.GetValueOrDefault(counter) + 1;
    }

    // Ce que la fenêtre devrait faire après un arrêt. Faux = la nuit s'arrête.
    private bool Recover(StopInfo stop)
    {
        var r = stop.Reason;
        if (_world.UnknownWindow is { } w)
        {
            Idle(_world.Now + TimeSpan.FromSeconds(2));
            _world.UnknownWindow = null;
            Assist("fenêtre inconnue", $"fenêtre « {w} » fermée (Échap) puis relance");
            return true;
        }
        if (_world.Down)
        {
            Idle(_world.Now + TimeSpan.FromSeconds(10));
            _world.GetUp();
            Assist("à terre", "« Get Up » puis relance");
            return true;
        }
        if (_world.Enemy is { } e && e.Pos.DistanceTo(_world.Me) < 20 || stop.Kind == StopKind.Attaque)
        {
            // Fuite à l'opposé tant que l'ennemi est à moins de 30 cases, puis attente de son départ (le cycle revient au chariot).
            _world.StopCut();
            for (var k = 0; k < 4 && _world.Enemy is { } foe && foe.Pos.DistanceTo(_world.Me) < 25; k++)
            {
                var away = _world.Me - foe.Pos;
                var len = Math.Max(0.1, away.Length);
                _world.WalkTo(_world.Me + away * (20 / len), _cfg.WalkSpeed, () => { });
                Idle(_world.Now + TimeSpan.FromSeconds(20 / _cfg.WalkSpeed));
            }
            while (_world.Enemy is not null)
            {
                Idle(_world.Now + TimeSpan.FromSeconds(30));
            }
            Assist("fuite", $"attaqué : fuite loin de l'ennemi, attente de son départ, relance ({r})");
            return true;
        }
        if (!_world.SignedIn)
        {
            return true; // la boucle principale relance (D-133)
        }
        if (_world.Trouble is not null || stop.Kind == StopKind.ArretSecurite && r.Contains("serveur", StringComparison.Ordinal))
        {
            while (_world.SignedIn && _world.Trouble is not null)
            {
                Idle(_world.Now + TimeSpan.FromSeconds(30));
            }
            Assist("serveur", $"attente du serveur puis relance ({r})");
            return true;
        }
        if (r.Contains("plus d'arbre", StringComparison.Ordinal) || stop.Kind == StopKind.Echec && r.Contains("échecs de suite", StringComparison.Ordinal))
        {
            // Le chariot est déplacé vers le meilleur coin : l'arbre mûr du palier qui a le plus d'arbres du palier à 5 cases.
            var cartAt = _world.Cart.Pos;
            if (!_world.Forests.Any(fc => fc.DistanceTo(cartAt) <= _cfg.ForestRadius + 3))
            {
                _world.Tally.Anomaly(_world.Now, "point de coupe hors forêt",
                    $"la boucle a cherché des arbres avec le chariot à {cartAt}, loin de toute forêt (point de coupe noté au mauvais endroit après une relance ?)");
            }
            var alive = _world.Trees.Where(t => t.Alive && t.Tier == _cfg.Tier).ToList();
            var spot = alive.Where(t => !t.Young)
                .Select(t => (t.Pos, n: alive.Count(o => o.Pos.DistanceTo(t.Pos) <= 4.5), d: t.Pos.DistanceTo(cartAt)))
                .Where(x => x.n >= 2)
                .OrderByDescending(x => x.n - x.d / 20).Select(x => (P?)x.Pos).FirstOrDefault();
            if (spot is not { } f)
            {
                return false;
            }
            _world.Me = f + new P(1, 1);
            _world.Cart.Pos = f + new P(0.5, 0);
            _world.Cart.Held = false;
            if (_world.Goat is { Out: true } g)
            {
                g.Pos = f + new P(0, -1);
            }
            Idle(_world.Now + TimeSpan.FromSeconds(f.DistanceTo(cartAt) / _cfg.CartSpeed));
            _world.Touch();
            Assist("déplacer le chariot", $"chariot déplacé vers un autre coin d'arbres ({f}, à {f.DistanceTo(cartAt):0} cases) : {r}");
            return true;
        }
        if (r.Contains("Stash plein", StringComparison.Ordinal))
        {
            return false; // plus de place à Riverwood : la nuit s'arrête (normal)
        }
        if (stop.Kind == StopKind.Echec)
        {
            Assist("relance", $"échec du cycle, simple relance : {r}");
            return true;
        }
        return false;
    }

    // Pendant la tâche : limite de 8 h par jour et « Durée max » (comme la fenêtre : arrêt demandé).
    private void WatchLimits()
    {
        UpdateOnline();
        if (_stopForLimit)
        {
            return;
        }
        if (_online.DayIsOver(_world.Now))
        {
            _stopForLimit = true;
            _runner.Stop("limite de 8 h par jour atteinte");
        }
        else if (_sessionStart is { } s && _world.Now - s >= (_cfg.SessionLimit ?? OnlineTime.SessionLimit))
        {
            // SafetyMonitor : 6 h par session même « Durée max » décochée (D-136).
            _stopForLimit = true;
            _sessionCapHit = true;
            _runner.Stop($"plafond de session atteint ({(_cfg.SessionLimit ?? OnlineTime.SessionLimit).TotalHours:0} h)");
        }
        else if (_world.Now >= _cfg.Start + _cfg.Duration)
        {
            _stopForLimit = true;
            _runner.Stop("fin de la nuit simulée");
        }
        // Temps sans rien de neuf (ni coup, ni dépôt) : le serveur déconnecte au bout de ~30 min (à vérifier).
        // Une marche courte (un pas pendant une longue attente) peut finir entre deux contrôles : la dernière action du monde compte aussi.
        if (_world.Tally.Hits != _hitsSeen || _world.Tally.LogsDeposited != _depSeen || _world.Dest is not null || _world.LastActivity > _lastProgressAt)
        {
            _hitsSeen = _world.Tally.Hits;
            _depSeen = _world.Tally.LogsDeposited;
            _lastProgressAt = _world.Now;
        }
        else if (_world.Now - _lastProgressAt > LongestIdle)
        {
            LongestIdle = _world.Now - _lastProgressAt;
        }
    }

    private int _logMark;
    private int _felledAtLaunch;

    // Arbres repris du point de reprise au lancement (première reprise de la tâche seulement : elle est légitime).
    private static int _restoredAtLaunch(List<string> lines)
    {
        var first = lines.FirstOrDefault(l => l.Contains("Reprise du point de", StringComparison.Ordinal));
        if (first is null)
        {
            return 0;
        }
        var m = System.Text.RegularExpressions.Regex.Match(first, @": (\d+) arbre");
        return m.Success ? int.Parse(m.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture) : 0;
    }

    private long _hitsSeen;
    private int _depSeen;

    private void UpdateOnline()
    {
        _online.Update(_world.Now, _world.SignedIn, _world.SignedIn ? _world.SignInAt.ToUnixTimeSeconds() : null, _finishedTotal);
        var today = _online.Today(_world.Now);
        if (today > MaxToday)
        {
            MaxToday = today;
        }
    }

    private void SignOut()
    {
        if (!_world.SignedIn)
        {
            return;
        }
        var len = _world.Now - _world.SignInAt;
        _botOnline += len;
        _finishedTotal += (long)len.TotalSeconds;
        _world.SignedIn = false;
        _world.StopCut();
        _world.StopWalking();
        _signedOutCounted = true;
        _online.Update(_world.Now, false, null, _finishedTotal);
    }

    private void SignIn()
    {
        if (!_signedOutCounted)
        {
            // Coupure venue du monde : la session finit à l'heure de la coupure.
            var len = (_world.DisconnectedAt ?? _world.Now) - _world.SignInAt;
            _botOnline += len;
            _finishedTotal += (long)len.TotalSeconds;
        }
        if (_world.ElsewhereVeil)
        {
            _world.Tally.Anomaly(_world.Now, "compte pris ailleurs", "personnage remis en jeu malgré le voile « Logged in elsewhere »");
        }
        _signedOutCounted = false;
        _world.SignedOutVeil = false;
        _world.QuietSignOut = false;
        _world.SignedIn = true;
        _world.LastActivity = _world.Now;
        _world.SignInAt = _world.Now;
        _world.Touch();
    }

    private bool _signedOutCounted;

    // Attente hors tâche, par pas de 30 s : à la limite de 8 h par jour, le bot se déconnecte même pendant une attente.
    private void Idle(DateTimeOffset until)
    {
        while (_world.Now < until)
        {
            var step = until - _world.Now < TimeSpan.FromSeconds(30) ? until - _world.Now : TimeSpan.FromSeconds(30);
            _world.Advance(step);
            UpdateOnline();
            if (_world.SignedIn && _online.DayIsOver(_world.Now))
            {
                SignOut();
            }
        }
        UpdateOnline();
    }

    private void Note(string kind, string text) => _world.Tally.Events.Add((_world.Now, kind, text));

    private void Assist(string kind, string text) => Assists.Add((_world.Now, kind, text));
}

public sealed record StopRecord(DateTimeOffset At, StopKind Kind, string Reason, IReadOnlyList<string> Tail);

// Journal du moteur gardé en mémoire (heure simulée).
public sealed class MemoryLog(SimWorld world) : IEngineLog
{
    private readonly List<string> _lines = [];

    public IReadOnlyList<string> Lines => _lines;

    public void Write(LogLevel level, string message)
    {
        lock (_lines)
        {
            _lines.Add($"{world.Now.ToOffset(TimeSpan.FromHours(1)):HH:mm:ss} [{level}] {message}");
        }
    }

    public IReadOnlyList<string> Tail(int n)
    {
        lock (_lines)
        {
            return _lines.Skip(Math.Max(0, _lines.Count - n)).ToList();
        }
    }
}

// 25/12 : gardé en texte JSON, comme le fichier de la fenêtre (CheckpointFile) : avant, l'objet lui-même était relu, et une perte
// à l'écriture du fichier (champ pas sérialisé, clé illisible) n'aurait jamais été vue par une nuit simulée.
public sealed class MemoryCheckpoints : ICheckpointStore
{
    private string? _json;

    public TaskCheckpoint? Load() => _json is null ? null : CheckpointJson.Read(_json);

    public void Save(TaskCheckpoint checkpoint) => _json = CheckpointJson.Write(checkpoint);

    public void Clear() => _json = null;
}

// La tâche démarre sur un autre fil (TaskRunner) : elle attend ici que le lanceur la reprenne sur le fil du simulateur.
public sealed class StartGate : System.Runtime.CompilerServices.INotifyCompletion
{
    private volatile Action? _next;

    public StartGate GetAwaiter() => this;

    public bool IsCompleted => false;

    public void GetResult()
    {
    }

    public void OnCompleted(Action continuation) => _next = continuation;

    public void Open()
    {
        if (!SpinWait.SpinUntil(() => _next is not null, TimeSpan.FromSeconds(30)))
        {
            throw new InvalidOperationException("simulateur : la tâche n'a pas démarré");
        }
        _next!();
    }
}

// Garde le bilan des gestes d'un essai court (section du rapport d'essai), pour le rapport du simulateur.
public sealed class BilanSink(NightRunner night) : ITrialReportSink
{
    public void Write(string taskName, DateTimeOffset startedAt, string markdown)
    {
        var at = markdown.IndexOf("## Gestes du tour", StringComparison.Ordinal);
        if (at >= 0)
        {
            var end = markdown.IndexOf("\n## ", at + 5, StringComparison.Ordinal);
            night.SetTourBilan(end < 0 ? markdown[at..] : markdown[at..end]);
        }
    }
}

public sealed class GatedTask(BotTask inner, StartGate gate) : BotTask
{
    public override string Name => inner.Name;

    public override async Task<TaskEnd> RunAsync(TaskContext ctx)
    {
        await gate;
        return await inner.RunAsync(ctx).ConfigureAwait(false);
    }
}
