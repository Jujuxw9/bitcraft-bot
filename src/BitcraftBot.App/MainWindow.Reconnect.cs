using BitcraftBot.Engine;
using BitcraftBot.Input.Actions;
using BitcraftBot.Input.Human;
using BitcraftBot.Perception.Capture;
using BitcraftBot.Perception.Ocr;
using BitcraftBot.Perception.Screen;
using BitcraftBot.Server;
using BitcraftBot.Server.World;

namespace BitcraftBot.App;

// 24/12 (D-142) : pendant l'attente d'une relance du cycle (MainWindow.Restart.cs), remettre la chaîne en place après une vraie coupure :
//   1. voile « Signed out » / « Failed to connect » du jeu : clic sur son seul bouton (retour à l'écran de connexion) ;
//   2. lecteur du serveur mort : nouvelle connexion, SEULEMENT si le jeu n'est relié à rien (Engine/ReaderReconnect.cs) ;
//   3. jeu fermé : relancé par Steam, une fois, bot déjà connecté.
// L'entrée dans le jeu reste celle du démarrage (ReenterGameAsync). Jamais après « Logged in elsewhere », ni si Julien est là.
public partial class MainWindow
{
    // Le clic en cours est celui du voile « Signed out » : la panne du lecteur ne le bloque pas.
    private static readonly AsyncLocal<bool> LeavingSignedOutVeil = new();

    private sealed class ReconnectState
    {
        public int Tries;
        public DateTimeOffset? LastEnd;
        public DateTimeOffset? TitleSince;
        public DateTimeOffset? LastEntryEnd;
        public DateTimeOffset? TroubleSince;
        public bool Launched;
        public int VeilClicks;
        public DateTimeOffset? LastVeilClick;
        public string? Said;
    }

    private void NoteForbiddingVeil() => Interlocked.Exchange(ref _veilSeenTicks, DateTime.Now.Ticks);

    // Le serveur montre le personnage déconnecté, ou la liaison du bot est tombée.
    private bool GameSignedOutKnown() => _serverReader is { } r && (r.State != ReaderState.Connecte || r.Snapshot().SignedIn == false);

    private bool SignedOutVeilNow() => DateTime.Now - _lastReadingAt <= CycleRestart.ReadingMaxAge
        && _lastReading is { Screen: GameScreen.Voile } r && ScreenVeil.IsSignedOut(r.VeilWord);

    private bool TitleNow() => DateTime.Now - _lastReadingAt <= CycleRestart.ReadingMaxAge
        && StartupScreens.ScreenOf(_lastReading) is GameScreen.Accueil or GameScreen.Connexion;

    // Vrai : quelque chose a été fait, ou rien d'autre n'est possible pour l'instant (l'attente continue).
    private async Task<bool> RecoverLinkAsync(ReconnectState link, RestartWatch watch, DateTime julienBefore, DateTime stoppedAt, CancellationToken token)
    {
        var now = DateTimeOffset.Now;
        link.TitleSince = TitleNow() ? link.TitleSince ?? now : null;
        link.TroubleSince = watch.ServerTrouble ? link.TroubleSince ?? now : null;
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
            var why = ReaderReconnect.WhyNot(new ReconnectInput
            {
                Now = now,
                State = state,
                TroubleSince = link.TroubleSince,
                GameRunning = IsGameRunning(),
                TitleSince = link.TitleSince,
                LastEntryEnd = link.LastEntryEnd,
                Tries = link.Tries,
                LastEnd = link.LastEnd,
            });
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
                _log.Info(RestartLog, $"Relance en attente : {why}. Le jeu revient à l'écran de connexion de lui-même (30 min sans action au plus).");
            }
            return true;
        }
        if (watch.SignedIn != true && !link.Launched
            && ReaderReconnect.ShouldLaunchGame(state, watch.ServerTrouble, IsGameRunning(), link.Launched, watch.VeilSeen))
        {
            link.Launched = true;
            LaunchGameBySteam("Jeu fermé pendant l'attente, bot connecté : jeu relancé par Steam (une seule fois).");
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
        var zone = new ScreenRect(frame.Width / 4, frame.Height / 4, frame.Width / 2, frame.Height / 2);
        var lines = new List<GetUpChooser.Word>();
        foreach (var style in new[] { TextStyle.BrightText, TextStyle.DarkText })
        {
            foreach (var (text, box) in await ocr.ReadLinesAsync(frame, zone, style, 140))
            {
                lines.Add(new GetUpChooser.Word(text, box.X, box.Y, box.Width, box.Height));
            }
        }
        if (SignedOutChooser.Choose(lines) is not { } at)
        {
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
            var r = await _actions.ClickSignedOutAsync("Relance : bouton du voile « Signed out »", x, y, area, _startupMouse, WhyNotNow);
            _log.Info(RestartLog, $"Voile de déconnexion du jeu : clic sur son bouton en ({x}, {y}) : {r.Detail}.");
            // Refusé : rien n'est parti, l'essai ne compte pas.
            return r.Outcome != ActionOutcome.Refuse;
        }
        finally
        {
            LeavingSignedOutVeil.Value = false;
        }
    }
}
