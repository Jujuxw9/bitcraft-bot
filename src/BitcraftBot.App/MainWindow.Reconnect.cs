using BitcraftBot.Engine;
using BitcraftBot.Input.Actions;
using BitcraftBot.Input.Human;
using BitcraftBot.Perception.Capture;
using BitcraftBot.Perception.Hud;
using BitcraftBot.Perception.Ocr;
using BitcraftBot.Perception.Screen;
using BitcraftBot.Server;
using BitcraftBot.Server.World;

namespace BitcraftBot.App;

// 24/12 (D-142) : pendant l'attente d'une relance du cycle (MainWindow.Restart.cs), remettre la chaîne en place après une vraie coupure :
//   1. voile « Signed out » / « Failed to connect » du jeu : clic sur son seul bouton (retour à l'écran de connexion) ;
//   2. lecteur du serveur mort : nouvelle connexion, SEULEMENT si le jeu n'est relié à rien (Engine/ReaderReconnect.cs) ;
//   3. jeu fermé : relancé par Steam, bot déjà connecté (3 fois au plus par attente, 5 min entre deux).
// L'entrée dans le jeu reste celle du démarrage (ReenterGameAsync). Jamais après « Logged in elsewhere », ni si Julien est là.
public partial class MainWindow
{
    // Le clic en cours est celui du voile « Signed out » : la panne du lecteur ne le bloque pas.
    private static readonly AsyncLocal<bool> LeavingSignedOutVeil = new();

    // Le clic en cours arrête une coupe alors que la liaison du bot est muette (CycleRestart.MayStopCutBlind) : le lecteur ne le bloque pas.
    private static readonly AsyncLocal<bool> StoppingCutBlind = new();

    private sealed class ReconnectState
    {
        public int Tries;
        public DateTimeOffset? LastEnd;
        public DateTimeOffset? TitleSince;
        public DateTimeOffset? LastEntryEnd;
        public DateTimeOffset? TroubleSince;
        public int Launches;
        public DateTimeOffset? LastLaunch;
        public int VeilClicks;
        public DateTimeOffset? LastVeilClick;
        public DateTimeOffset? InGameSince;
        public int Logouts;
        public DateTimeOffset? LastLogout;
        public string? Said;
    }

    private DateTime _veilNotReadAt = DateTime.MinValue;

    // Centre de la mini-carte + 14 px vers le bas : quelques cases de marche (le sud, la mini-carte est verrouillée au nord).
    private static readonly (int X, int Y) MinimapStep = (MinimapCone.CenterX, MinimapCone.CenterY + 14);
    // Le serveur répond à une action en moins d'une seconde ; « Logged in elsewhere » aurait largement le temps de s'afficher et d'être lu.
    private static readonly TimeSpan OwnGameProof = TimeSpan.FromSeconds(8);
    private static readonly TimeSpan OwnGameMax = TimeSpan.FromSeconds(20);

    private void NoteForbiddingVeil() => Interlocked.Exchange(ref _veilSeenTicks, DateTime.Now.Ticks);

    // Le serveur montre le personnage déconnecté, ou la liaison du bot est tombée.
    private bool GameSignedOutKnown() => _serverReader is { } r && (r.State != ReaderState.Connecte || r.Snapshot().SignedIn == false);

    // Voile dont le seul bouton peut être cliqué : déconnexion par le jeu, ou annonce du serveur (« Okay »).
    private bool SignedOutVeilNow() => DateTime.Now - _lastReadingAt <= CycleRestart.ReadingMaxAge
        && _lastReading is { Screen: GameScreen.Voile } r && (ScreenVeil.IsSignedOut(r.VeilWord) || ScreenVeil.IsAnnouncement(r.VeilWord));

    // Lecture récente : en jeu, sans fenêtre ni chat.
    private bool PlainGameNow() => DateTime.Now - _lastReadingAt <= CycleRestart.ReadingMaxAge && _lastReading is { Screen: GameScreen.EnJeu }
        && _view is { ChatOpen: false, Windows.Count: 0 } v && DateTime.Now - v.At < TimeSpan.FromSeconds(3);

    private bool TitleNow() => DateTime.Now - _lastReadingAt <= CycleRestart.ReadingMaxAge
        && StartupScreens.ScreenOf(_lastReading) is GameScreen.Accueil or GameScreen.Connexion;

    // Vrai : quelque chose a été fait, ou rien d'autre n'est possible pour l'instant (l'attente continue).
    private async Task<bool> RecoverLinkAsync(ReconnectState link, RestartWatch watch, DateTime julienBefore, DateTime stoppedAt, CancellationToken token)
    {
        var now = DateTimeOffset.Now;
        link.TitleSince = TitleNow() ? link.TitleSince ?? now : null;
        link.TroubleSince = watch.ServerTrouble ? link.TroubleSince ?? now : null;
        link.InGameSince = PlainGameNow() ? link.InGameSince ?? now : null;
        if (SignedOutVeilNow())
        {
            if (CycleRestart.ShouldLeaveVeil(true, watch.VeilSeen, LastJulienInput > julienBefore, link.VeilClicks, link.LastVeilClick, now)
                && await LeaveSignedOutVeilAsync(julienBefore, stoppedAt, token))
            {
                link.VeilClicks++;
                link.LastVeilClick = DateTimeOffset.Now;
            }
            return true;
        }
        var state = _serverReader?.State;
        if (ReaderReconnect.IsDead(state, link.TroubleSince, now))
        {
            var input = new ReconnectInput
            {
                Now = now,
                State = state,
                TroubleSince = link.TroubleSince,
                GameRunning = IsGameRunning(),
                TitleSince = link.TitleSince,
                LastEntryEnd = link.LastEntryEnd,
                Tries = link.Tries,
                LastEnd = link.LastEnd,
            };
            // Jeu revenu en jeu avant le bot : quitter la partie par son menu, au lieu d'attendre 30 min.
            if (ReaderReconnect.ShouldLogOut(input, link.InGameSince, watch.VeilSeen, LastJulienInput > julienBefore, link.Logouts, link.LastLogout))
            {
                if (await LogOutByMenuAsync(julienBefore, stoppedAt, token))
                {
                    link.Logouts++;
                    link.LastLogout = DateTimeOffset.Now;
                }
                link.InGameSince = null;
                return true;
            }
            var why = ReaderReconnect.WhyNot(input);
            if (why is null)
            {
                link.Tries++;
                link.Said = null;
                await ReconnectReaderAsync(link.Tries, julienBefore, stoppedAt, token);
                link.LastEnd = DateTimeOffset.Now;
                link.TroubleSince = null;
            }
            else if (why.Length > 0 && why != link.Said)
            {
                link.Said = why;
                _log.Info(RestartLog, $"Relance en attente : {why}. Le bot quitte la partie par le menu du jeu ({ReaderReconnect.MaxLogouts} essais) ; sinon le jeu revient seul à l'écran de connexion (30 min sans action au plus).");
            }
            return true;
        }
        if (watch.SignedIn != true
            && ReaderReconnect.ShouldLaunchGame(state, watch.ServerTrouble, IsGameRunning(), link.Launches, link.LastLaunch, now, watch.VeilSeen))
        {
            link.Launches++;
            link.LastLaunch = now;
            LaunchGameBySteam($"Jeu fermé pendant l'attente, bot connecté : jeu relancé par Steam (essai {link.Launches} sur {ReaderReconnect.MaxLaunches}).");
            return true;
        }
        return false;
    }

    // Nouveau lecteur. Le jeu n'est relié à rien : sans la découverte par le module global si le jeu est ouvert (RegionFinder).
    // Surveillé pendant tout l'essai : F3, F7, F8, un geste de Julien ou le jeu qui quitte l'accueil l'abandonnent aussitôt.
    private async Task ReconnectReaderAsync(int attempt, DateTime julienBefore, DateTime stoppedAt, CancellationToken token)
    {
        var region = _settings.ServerRegion;
        if (_tokenStore.Load() is not { } serverToken || region is < 1 or > 100)
        {
            _log.Alerte(RestartLog, "Reconnexion du lecteur impossible : jeton ou région manquants.");
            return;
        }
        _log.Info(RestartLog, $"Liaison fermée, jeu pas relié au serveur : le bot se reconnecte avant le jeu (essai {attempt}).");
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(token);
        limit.CancelAfter(ReaderReconnect.TryMax);
        string? aborted = null;
        var ready = false;
        ServerReader? mine = null;
        try
        {
            var opening = OpenServerReaderAsync(serverToken, region, discover: !IsGameRunning(), limit.Token, r => mine = r);
            while (!limit.IsCancellationRequested)
            {
                aborted = _stopping ? "fermeture du bot"
                    : ReaderReconnect.MustAbort(LastJulienInput > julienBefore, LastVeilSeen >= stoppedAt, IsGameRunning(), TitleNow());
                if (aborted is not null)
                {
                    limit.Cancel();
                    break;
                }
                if (opening.IsCompleted)
                {
                    if (mine is not { State: ReaderState.Connexion or ReaderState.Connecte })
                    {
                        break;
                    }
                    if (mine is { State: ReaderState.Connecte, Trouble: null } && mine.Snapshot().EntityId is not null)
                    {
                        ready = true;
                        _log.Info(RestartLog, "Lecteur du serveur reconnecté.");
                        return;
                    }
                }
                await Task.WhenAny(opening, Task.Delay(250, CancellationToken.None));
                if (opening.IsCompleted)
                {
                    await Task.Delay(250, CancellationToken.None);
                }
            }
            await opening;
        }
        catch (OperationCanceledException)
        {
            // Délai dépassé ou essai abandonné : fermé ci-dessous.
        }
        finally
        {
            // Liaison déjà établie : elle est passée avant le jeu, la fermer n'apporterait rien. Sinon, fermée. Jamais le lecteur d'un autre.
            var keep = ready || mine?.State == ReaderState.Connecte && (aborted is not null || token.IsCancellationRequested);
            if (mine is not null && !keep && ReferenceEquals(_serverReader, mine))
            {
                await mine.AbandonAsync(aborted ?? "reconnexion pas aboutie");
            }
            ShowServerState();
        }
        token.ThrowIfCancellationRequested();
        _log.Info(RestartLog, aborted is not null
            ? $"Reconnexion abandonnée : {aborted}."
            : $"Reconnexion pas aboutie : nouvel essai dans {ReaderReconnect.PauseAfter(attempt).TotalMinutes:0} min au plus tôt.");
    }

    // Texte clair et texte foncé, au centre de l'écran (voile, menu Options).
    private static async Task<List<GetUpChooser.Word>> CenterLinesAsync(OcrReader ocr, Frame frame, bool fullHeight = false)
    {
        var zone = fullHeight ? new ScreenRect(frame.Width / 4, 0, frame.Width / 2, frame.Height)
            : new ScreenRect(frame.Width / 4, frame.Height / 4, frame.Width / 2, frame.Height / 2);
        var lines = new List<GetUpChooser.Word>();
        foreach (var style in new[] { TextStyle.BrightText, TextStyle.DarkText })
        {
            foreach (var (text, box) in await ocr.ReadLinesAsync(frame, zone, style, 140))
            {
                lines.Add(new GetUpChooser.Word(text, box.X, box.Y, box.Width, box.Height));
            }
        }
        return lines;
    }

    // Clic sur le seul bouton du voile, titre et bouton relus à l'écran (SignedOutChooser). Faux : clic pas encore possible.
    private async Task<bool> LeaveSignedOutVeilAsync(DateTime julienBefore, DateTime stoppedAt, CancellationToken token)
    {
        if (_actions.IsHalted && !OnlyDisconnectHalt() || _ocr is not { } ocr || CurrentGame() is not { } game)
        {
            return false;
        }
        if (await Task.Run(CaptureGameNow) is not { } frame)
        {
            return false;
        }
        var lines = await CenterLinesAsync(ocr, frame);
        if (SignedOutChooser.Choose(lines) is not { } at)
        {
            if (DateTime.Now - _veilNotReadAt > TimeSpan.FromMinutes(10))
            {
                _veilNotReadAt = DateTime.Now;
                _log.Alerte(RestartLog, $"Voile du jeu ({_lastReading?.VeilWord ?? "?"}) : bouton pas reconnu, aucun clic. Texte lu : « {string.Join(" / ", lines.Select(l => l.Text))} ».");
            }
            return false;
        }
        // La lecture a pris du temps : F7, F8, Julien ou un autre arrêt entre-temps gardent la main (rien n'est levé, rien n'est cliqué).
        token.ThrowIfCancellationRequested();
        string? WhyNotNow() => token.IsCancellationRequested ? "relance annulée"
            : LastJulienInput > julienBefore ? "Julien a touché le clavier ou la souris"
            : LastVeilSeen >= stoppedAt ? "voile du jeu qui interdit la reconnexion"
            : SignedOutVeilNow() ? null : "le voile a changé";
        if (WhyNotNow() is not null || _actions.IsHalted && !OnlyDisconnectHalt())
        {
            return false;
        }
        if (_actions.IsHalted)
        {
            _actions.Resume("relance après déconnexion : voile « Signed out » du jeu à quitter");
        }
        var c = GameWindowLocator.GetClientArea(game.Handle);
        var (x, y) = (frame.Source.X + at.X, frame.Source.Y + at.Y);
        var area = new SafeArea(c.X + c.Width / 4, c.Y + c.Height / 4, c.X + c.Width * 3 / 4, c.Y + c.Height * 3 / 4);
        LeavingSignedOutVeil.Value = true;
        try
        {
            var r = await _actions.ClickSignedOutAsync("Relance : seul bouton du voile du jeu", x, y, area, _startupMouse, WhyNotNow);
            _log.Info(RestartLog, $"Voile du jeu ({_lastReading?.VeilWord ?? "?"}) : clic sur son seul bouton en ({x}, {y}) : {r.Detail}. Texte lu : « {string.Join(" / ", lines.Select(l => l.Text))} ».");
            // Refusé : rien n'est parti, l'essai ne compte pas.
            return r.Outcome != ActionOutcome.Refuse;
        }
        finally
        {
            LeavingSignedOutVeil.Value = false;
        }
    }

    // 24/12 (D-143) : quitter la partie par le menu du jeu : bouton Options du HUD, « Logout », puis « Logout » de la question. Chaque bouton est
    // relu à l'écran avant son clic ; rien de lu = plus aucun clic (le menu reste ouvert, le jeu déconnecte le personnage 30 min après sa
    // dernière action, comme avant). Vrai : au moins un clic est parti, l'essai compte.
    private async Task<bool> LogOutByMenuAsync(DateTime julienBefore, DateTime stoppedAt, CancellationToken token)
    {
        if (_actions.IsHalted && !OnlyDisconnectHalt() || _ocr is not { } ocr || CurrentGame() is not { } game)
        {
            return false;
        }
        string? WhyNotNow() => token.IsCancellationRequested ? "relance annulée"
            : LastJulienInput > julienBefore ? "Julien a touché le clavier ou la souris"
            : LastVeilSeen >= stoppedAt ? "voile du jeu qui interdit la reconnexion" : null;

        async Task<bool> ClickAsync(string label, Frame frame, int x, int y)
        {
            token.ThrowIfCancellationRequested();
            if (WhyNotNow() is not null || _actions.IsHalted && !OnlyDisconnectHalt())
            {
                return false;
            }
            if (_actions.IsHalted)
            {
                _actions.Resume("relance après une panne : quitter la partie par le menu du jeu");
            }
            var c = GameWindowLocator.GetClientArea(game.Handle);
            var area = new SafeArea(c.X, c.Y, c.X + c.Width - 1, c.Y + c.Height - 1);
            // La liaison du bot est fermée : même exception que pour le voile, le clic ne dépend d'aucune lecture du serveur.
            LeavingSignedOutVeil.Value = true;
            try
            {
                var r = await _actions.ClickSignedOutAsync(label, frame.Source.X + x, frame.Source.Y + y, area, _startupMouse, WhyNotNow);
                _log.Info(RestartLog, $"{label} en ({x}, {y}) : {r.Detail}.");
                return r.Done;
            }
            finally
            {
                LeavingSignedOutVeil.Value = false;
            }
        }

        if (await Task.Run(CaptureGameNow) is not { } start || HudMarks.Read(start).State != HudSight.Present || !PlainGameNow())
        {
            return false;
        }
        // Julien joue-t-il ailleurs ? Un jeu dépassé par une connexion plus récente ne le montre qu'à sa prochaine action (serveur : « Stale
        // connection », ensure_signed_in). Un petit pas par la mini-carte : le voile « Logged in elsewhere » apparaît (arrêt définitif), ou le
        // personnage bouge et ce jeu tient bien le compte. Sans cette preuve, le bot ne quitte pas la partie : sa reconnexion éjecterait Julien.
        if (await ProveOwnGameAsync(ocr, start, ClickAsync) is not { } proof)
        {
            return false;
        }
        if (!proof)
        {
            _log.Info(RestartLog, "Pas de preuve que ce jeu tient encore le compte (personnage pas vu bouger, ou voile du jeu) : le bot ne quitte pas la partie.");
            return true;
        }
        if (await Task.Run(CaptureGameNow) is not { } ready || HudMarks.Read(ready).State != HudSight.Present || !PlainGameNow())
        {
            return true;
        }
        start = ready;
        _log.Info(RestartLog, "Liaison du bot fermée, jeu revenu en jeu avant lui : le bot quitte la partie par le menu du jeu, puis se reconnecte avant le jeu.");
        if (!await ClickAsync("Relance : bouton Options", start, MenuLogoutChooser.OptionsButton.X, MenuLogoutChooser.OptionsButton.Y))
        {
            return true;
        }
        foreach (var (label, choose) in new (string, Func<IReadOnlyList<GetUpChooser.Word>, (int X, int Y)?>)[]
            { ("Relance : « Logout » du menu", MenuLogoutChooser.Logout), ("Relance : « Logout » de la question", MenuLogoutChooser.Confirm) })
        {
            (int X, int Y)? at = null;
            Frame? frame = null;
            List<GetUpChooser.Word> lines = [];
            // Le menu s'ouvre en une fraction de seconde : 3 lectures au plus.
            for (var i = 0; i < 3 && at is null; i++)
            {
                await Task.Delay(800, token);
                frame = await Task.Run(CaptureGameNow);
                if (frame is not null)
                {
                    lines = await CenterLinesAsync(ocr, frame, fullHeight: true);
                    at = choose(lines);
                }
            }
            if (at is not { } p || frame is null)
            {
                _log.Alerte(RestartLog, $"{label} : pas lu, aucun clic. Texte lu : « {string.Join(" / ", lines.Select(l => l.Text))} ».");
                return true;
            }
            if (!await ClickAsync(label, frame, p.X, p.Y))
            {
                return true;
            }
        }
        return true;
    }

    // Null : rien n'est parti (coordonnées illisibles, clic refusé) ; vrai : le personnage a bougé dans ce jeu, aucun voile 8 s après.
    private async Task<bool?> ProveOwnGameAsync(OcrReader ocr, Frame start, Func<string, Frame, int, int, Task<bool>> click)
    {
        var proof = new HudMoveProof();
        async Task<string?> CoordinatesAsync() => await Task.Run(CaptureGameNow) is { } f
            ? await ocr.ReadAsync(f, HudLayout.Coordinates, TextStyle.BrightText, 220, scale: 2) : null;
        for (var i = 0; i < 8 && !proof.Ready; i++)
        {
            proof.Read(await CoordinatesAsync());
            await Task.Delay(300);
        }
        if (!proof.Ready || !await click("Relance : petit pas par la mini-carte", start, MinimapStep.X, MinimapStep.Y))
        {
            return null;
        }
        var sent = DateTime.Now;
        var moved = false;
        while (DateTime.Now - sent < OwnGameMax)
        {
            await Task.Delay(500);
            if (DateTime.Now - _lastReadingAt <= CycleRestart.ReadingMaxAge && _lastReading is { Screen: not GameScreen.EnJeu })
            {
                return false;
            }
            moved |= proof.Read(await CoordinatesAsync());
            if (moved && DateTime.Now - sent >= OwnGameProof)
            {
                return true;
            }
        }
        return false;
    }

    // 24/12 (D-143) : fenêtre inconnue reconnue à son cadre : clic sur sa croix, vue à l'écran et sous aucune autre fenêtre. Vrai : clic parti.
    private async Task<bool> CloseUnknownWindowAsync(DateTime julienBefore, CancellationToken token)
    {
        if (await Task.Run(CaptureGameNow) is not { } frame || CurrentGame() is not { } game)
        {
            return false;
        }
        var windows = GameWindows.Detect(frame);
        if (StashScreen.NextToClose(windows, w => w.Kind == WindowKind.Fenetre && w.Dark && w.SizeMatches && WindowFrames.CloseButtonSeen(frame, w)) is not { } next)
        {
            return false;
        }
        token.ThrowIfCancellationRequested();
        var c = GameWindowLocator.GetClientArea(game.Handle);
        var (x, y) = (frame.Source.X + next.Cross.X + next.Cross.Width / 2, frame.Source.Y + next.Cross.Y + next.Cross.Height / 2);
        var r = await _actions.ClickSignedOutAsync("Relance : croix de la fenêtre qui bloque", x, y,
            new SafeArea(c.X, c.Y, c.X + c.Width - 1, c.Y + c.Height - 1), _startupMouse,
            () => token.IsCancellationRequested ? "relance annulée" : LastJulienInput > julienBefore ? "Julien a touché le clavier ou la souris" : null,
            // Image neuve juste avant l'appui : la fenêtre a pu se fermer seule, le clic partirait dans le jeu.
            () => Task.Run(() => CaptureGameNow() is { } last && WindowFrames.Detect(last).Any(w => w.Area == next.Window.Area) ? null : "la fenêtre n'est plus là"));
        _log.Alerte(RestartLog, $"Fenêtre inconnue ({string.Join(", ", (_view?.Windows ?? windows).Select(w => w.French))}) : clic sur sa croix en ({x}, {y}) : {r.Detail}.");
        return r.Done;
    }
}
