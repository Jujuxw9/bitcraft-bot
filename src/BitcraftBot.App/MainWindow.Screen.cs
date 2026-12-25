using System.Diagnostics;
using System.IO;
using BitcraftBot.Perception.Capture;
using BitcraftBot.Perception.Ocr;
using BitcraftBot.Perception.Screen;

namespace BitcraftBot.App;

// Ce que voit le bot (v0.4.1, demande de Julien) : bureau de Windows, autre programme, jeu réduit, ou le jeu,
// et dans le jeu : accueil, connexion, chargement, en jeu. Tourne tout le temps (même sans « Démarrer »),
// une fois par seconde (plus souvent pendant le lancement du jeu), sur son propre fil. L'image n'est regardée que si le jeu est visible
// (jamais une autre fenêtre de Julien).
public partial class MainWindow
{
    private static readonly TimeSpan ScreenInterval = TimeSpan.FromSeconds(1);

    // 24/12 (Julien : « c'est long ») : du lancement du jeu par le bot jusqu'à la première image « en jeu », l'écran est lu bien plus
    // souvent, pour cliquer dès que l'accueil et la connexion sont là. Le reste du temps : une fois par seconde, comme avant.
    private static readonly TimeSpan StartupScreenInterval = TimeSpan.FromMilliseconds(250);
    private static readonly TimeSpan StartupWatchFor = StartupPlan.GiveUpAfter + TimeSpan.FromMinutes(1);
    private long _startupWatchUntilTicks;

    private bool StartupWatched => DateTime.UtcNow.Ticks < Interlocked.Read(ref _startupWatchUntilTicks);

    private void WatchStartupClosely() => Interlocked.Exchange(ref _startupWatchUntilTicks, (DateTime.UtcNow + StartupWatchFor).Ticks);

    private readonly OcrReader? _ocr;
    private volatile ScreenSituation? _situation;
    private ScreenSituation? _candidate;
    // Dernière image du jeu comprise ; null dès que le jeu n'est plus visible. Écrite par le fil de l'écran, lue partout.
    private volatile ScreenReading? _lastReading;
    private DateTime _lastReadingAt = DateTime.MinValue;
    private CancellationTokenSource? _screenCts;
    private readonly HashSet<GameScreen> _screensCaptured = [];

    // Réglages du jeu lus au démarrage (registre, lecture seule, liste blanche : jamais le jeton ni l'e-mail).
    private void CheckGameSettings()
    {
        try
        {
            var checks = GameSettings.Read();
            if (checks.Count == 0)
            {
                _log.Info("Réglages du jeu", "Réglages de BitCraft introuvables (jeu jamais lancé sur ce PC ?).");
                return;
            }
            foreach (var c in checks.Where(c => !c.Ok))
            {
                var message = $"« {c.French} » vaut {c.Value ?? "?"} (conseillé : {c.Expected}) : {c.Why}.";
                if (c.Required)
                {
                    _log.Alerte("Réglages du jeu", message);
                }
                else
                {
                    _log.Info("Réglages du jeu", message);
                }
            }
            var ok = checks.Count(c => c.Ok);
            _log.Info("Réglages du jeu", $"{ok} réglage(s) sur {checks.Count} comme conseillé ({string.Join(", ", checks.Where(c => c.Ok).Select(c => c.French))}).");
        }
        catch (Exception ex) when (ex is System.Security.SecurityException or UnauthorizedAccessException or IOException)
        {
            _log.Detail("Réglages du jeu", $"Lecture impossible : {ex.Message}");
        }
    }

    private void InitScreenWatch(OcrReader? ocr)
    {
        CheckGameSettings();
        FireAndLog(WatchGameSettingsAsync(), "Surveillance des réglages du jeu");
        _screenCts = new CancellationTokenSource();
        var token = _screenCts.Token;
        var classifier = ocr is null ? null : new GameScreenClassifier(ocr, LoadScreenCatalog());
        new Thread(() => ScreenLoop(classifier, ocr, token)) { IsBackground = true, Name = "Ce que voit le bot", Priority = ThreadPriority.BelowNormal }.Start();
    }

    private void CloseScreenWatch() => _screenCts?.Cancel();

    private readonly VeilWatch _veilWatch = new();

    // Dernier voile vu pendant que le serveur montrait le personnage à terre (fil de la lecture de l'écran seulement).
    private DateTimeOffset? _lastDownAt;

    // Le cycle tourne : il gère lui-même les morts (Engine/DeathRule). Lu aussi par le fil de l'écran.
    private bool CycleRunning => EngineBusy && _lastTaskCycle;

    private bool CharacterIsDown() => _serverReader?.Snapshot() is { } s && Engine.DangerWatch.IsDown(s);

    // v0.4.56 (P12, D-112) : voile plein écran (mort, « Logged in elsewhere ») = arrêt du bot, bulle et journal.
    private void WatchVeil(ScreenReading reading)
    {
        var now = DateTimeOffset.Now;
        if (reading.Screen == GameScreen.Voile && CharacterIsDown())
        {
            _lastDownAt = now;
        }
        var deathHandled = Engine.DeathRule.VeilIsHandled(CycleRunning || _restartPending, _lastDownAt, now,
            _restartPending, _engineWorld?.Trouble is not null, reading.Screen == GameScreen.Voile ? reading.VeilWord : null);
        var signedOutKnown = reading.Screen == GameScreen.Voile && GameSignedOutKnown();
        var stopReason = _veilWatch.Update(reading, deathHandled, signedOutKnown);
        // v0.5.13 : « Logged in elsewhere » ou voile inconnu : la relance après panne ne reconnecte jamais le jeu après lui.
        if (_veilWatch.LeftUnread(reading)
            || reading.Screen == GameScreen.Voile && !_veilWatch.Doubtful(reading) && VeilWatch.ForbidsReconnect(reading.VeilWord, deathHandled, signedOutKnown))
        {
            NoteForbiddingVeil();
        }
        if (stopReason is not { } reason)
        {
            return;
        }
        var signedOut = ScreenVeil.IsSignedOut(reading.VeilWord);
        // Pendant l'attente d'une relance, c'est elle qui clique son bouton : pas de nouvel arrêt.
        if (signedOut && _restartPending)
        {
            return;
        }
        _log.Alerte("Écran", $"{char.ToUpperInvariant(reason[0])}{reason[1..]} : bot arrêté ({reading.Evidence}).");
        lock (_disconnectGate)
        {
            // Même arrêt que la déconnexion dite par le serveur : la relance du cycle a le droit de le lever.
            if (signedOut && !_actions.IsHalted)
            {
                _disconnectHaltReason = $"écran : {reason}";
            }
            _actions.Halt($"écran : {reason}", Input.Actions.HaltKind.Securite);
        }
        // La bulle est ajoutée sur le fil de l'interface (ce fil-ci est celui de la lecture de l'écran).
        Dispatcher.BeginInvoke(() => NotifyOverlay(Core.Overlay.OverlayEventKind.Alert, $"{char.ToUpperInvariant(reason[0])}{reason[1..]} : bot arrêté"));
    }

    private void ScreenLoop(GameScreenClassifier? classifier, OcrReader? ocr, CancellationToken token)
    {
        var locator = new GameWindowLocator();
        var capturer = new ScreenCapturer();
        var own = Process.GetCurrentProcess().ProcessName;
        GameWindow? game = null;
        var lastLocate = DateTime.MinValue;
        var lastFullPass = DateTime.MinValue;
        while (!token.WaitHandle.WaitOne(StartupWatched ? StartupScreenInterval : ScreenInterval))
        {
            try
            {
                var now = DateTime.Now;
                // Lectures rapprochées du lancement : le voile (deux lectures de suite) et les écrans inconnus gardent leur rythme d'une
                // seconde, sinon un simple fondu au noir du chargement arrêterait le bot.
                var fast = StartupWatched;
                var fullPass = !fast || now - lastFullPass >= ScreenInterval;
                if (fullPass)
                {
                    lastFullPass = now;
                }
                if (game is null || now - lastLocate >= TimeSpan.FromSeconds(3))
                {
                    // La recherche ignore les fenêtres réduites : on garde la dernière fenêtre connue pour le dire.
                    game = locator.Find() ?? game;
                    lastLocate = now;
                }
                if (game is not null && !ScreenSituations.Exists(game))
                {
                    game = null;
                }
                var running = game is not null;
                var minimized = running && ScreenSituations.IsMinimized(game!);
                var visible = running && !minimized && GameVisibility.IsUncovered(game!);
                var situation = ScreenSituations.Decide(running, minimized, visible, ScreenSituations.Foreground(), own);
                if (situation.Place == Place.Jeu && classifier is not null)
                {
                    var area = GameWindowLocator.GetClientArea(game!.Handle);
                    // Lancement : toujours une image neuve, pour que deux lectures de suite soient bien deux images.
                    var frame = !fast && _latestFrame is { } f && now - f.CapturedAt < TimeSpan.FromSeconds(1.5) && f.Source == area ? f : capturer.Capture(area);
                    var reading = classifier.ClassifyAsync(frame).GetAwaiter().GetResult();
                    situation = situation with { Game = reading.Screen, Evidence = reading.Evidence, Learned = reading.Learned };
                    // Un voile à compter, ou un écran normal qui remet le compte à zéro. Avant de publier la lecture : la relance ne doit pas
                    // voir l'écran de connexion avant de savoir qu'un voile interdit d'y entrer.
                    if (fullPass || reading.Screen != GameScreen.Voile)
                    {
                        WatchVeil(reading);
                    }
                    _lastReadingAt = DateTime.Now;
                    _lastReading = reading;
                    // v0.5.27 : chaque lecture renseigne le seul responsable de la touche de la carte, à l'heure de l'image.
                    _mapKey.Saw(SightOf(reading.Screen), frame.CapturedAt);
                    ReadBarPage(reading, frame);
                    if (reading.Screen == GameScreen.EnJeu)
                    {
                        Interlocked.Exchange(ref _startupWatchUntilTicks, 0);
                    }
                    KeepScreenCapture(frame, reading);
                    if (fullPass)
                    {
                        KeepUnexpectedScreen(frame, reading, now, game!);
                    }
                    if (fullPass && reading.Screen == GameScreen.Inconnu && !GameJustStarted() && ScreenSituations.Foreground()?.ProcessName == game!.ProcessName)
                    {
                        // Seulement si le jeu est au premier plan : jamais l'image d'un programme de Julien posé dessus.
                        QueueUnknownScreen(frame, now);
                    }
                    // Fenêtres cherchées dès que le jeu est là, même si elles cachent une partie du HUD.
                    if (reading.Screen is GameScreen.EnJeu or GameScreen.Couvert or GameScreen.InterfaceCachee or GameScreen.Carte)
                    {
                        WatchView(now, frame, ocr);
                    }
                    else
                    {
                        ClearView();
                    }
                }
                else
                {
                    _lastReading = null;
                    ClearView();
                }
                OnSituation(situation);
            }
            catch (Exception ex) when (ex is InvalidOperationException or ArgumentException or IOException)
            {
                try
                {
                    _log.Detail("Écran", $"Lecture de ce que voit le bot impossible : {ex.Message}");
                }
                catch (Exception)
                {
                    // Journal déjà fermé (fin du programme).
                }
            }
            catch (Exception ex)
            {
                // Aucune autre erreur ne doit tuer ce fil : journal (une ligne par sorte d'erreur et par minute), pause, on continue.
                WriteThrottled("Écran", "fil « Ce que voit le bot »", ex, "Erreur inattendue dans la lecture de l'écran (elle continue)");
                token.WaitHandle.WaitOne(TimeSpan.FromSeconds(2));
            }
        }
    }

    // Une situation n'est retenue que si elle est vue 2 fois de suite (évite les clignotements, ex. fondu du chargement).
    private void OnSituation(ScreenSituation s)
    {
        if (!s.SameAs(_candidate))
        {
            _candidate = s;
            return;
        }
        if (s.SameAs(_situation))
        {
            _situation = s;
            return;
        }
        _situation = s;
        // v0.4.15 : pas de texte dans les 30 s qui suivent le lancement du jeu : sa fenêtre est encore vide et laisse voir le
        // bureau de Windows (le 25/11, le texte des icônes du bureau a été écrit dans le journal).
        var text = s.Place == Place.Jeu && s.Game == GameScreen.Inconnu && !GameJustStarted() && _lastReading?.Text is { Length: > 0 } t
            ? $"{s.Describe()} ({s.Evidence}). Texte lu : « {t} »"
            : $"{s.Describe()} ({s.Evidence}).";
        _log.Info("Écran", text);
        Dispatcher.BeginInvoke(ShowSituation);
    }

    // Jeu lancé il y a moins de 30 s (fenêtre encore vide, transparente).
    private static bool GameJustStarted()
    {
        try
        {
            return System.Diagnostics.Process.GetProcessesByName("BitCraft").Any(p => DateTime.Now - p.StartTime < TimeSpan.FromSeconds(30));
        }
        catch (Exception ex) when (ex is InvalidOperationException or System.ComponentModel.Win32Exception or NotSupportedException)
        {
            return false;
        }
    }

    private void ShowSituation()
    {
        var s = _situation;
        SeenText.Text = s?.Describe() ?? "—";
        SeenText.Foreground = Theme(s is null ? "Muted" : s.InGame ? "Good" : s.Place == Place.Jeu ? "Warn" : "Muted");
    }

    // Garde une capture de chaque écran du jeu reconnu (une fois par lancement du bot) : elles servent à vérifier la
    // reconnaissance. Les écrans inconnus vont dans la file « à classer » (MainWindow.ScreenLearn.cs).
    private void KeepScreenCapture(Frame frame, ScreenReading reading)
    {
        string? name = null;
        if (reading.Screen is GameScreen.Accueil or GameScreen.Connexion or GameScreen.Chargement && _screensCaptured.Add(reading.Screen))
        {
            name = reading.Screen switch
            {
                GameScreen.Accueil => "ecran-accueil",
                GameScreen.Connexion => "ecran-connexion",
                _ => "ecran-chargement",
            };
        }
        if (name is null)
        {
            return;
        }
        var folder = FindAnalysisFolder() ?? Path.Combine(AppContext.BaseDirectory, "captures");
        // À part : l'écriture de l'image ne retarde pas la lecture suivante, donc pas le clic.
        FireAndLog(Task.Run(async () =>
        {
            var path = await SaveCappedPngAsync(frame, folder, AnalysisFileName(name), AnalysisPattern(name));
            _log.Detail("Écran", $"Capture gardée pour vérifier la reconnaissance : {path}");
        }), "Capture d'un écran du démarrage");
    }
}
