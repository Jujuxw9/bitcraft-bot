using BitcraftBot.Engine;
using BitcraftBot.Input.Actions;
using BitcraftBot.Input.Human;
using BitcraftBot.Perception.Capture;
using BitcraftBot.Perception.Ocr;
using BitcraftBot.Perception.Screen;
using BitcraftBot.Server;
using BitcraftBot.Server.World;

namespace BitcraftBot.App;

// 24/12 (D-141) : pendant l'attente d'une relance du cycle (MainWindow.Restart.cs), remettre la chaîne en place après une vraie coupure :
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

    // Vrai : quelque chose a été fait, ou rien d'autre n'est possible pour l'instant (l'attente continue).
    private async Task<bool> RecoverLinkAsync(ReconnectState link, RestartWatch watch, DateTime julienBefore)
    {
        var now = DateTimeOffset.Now;
        var title = DateTime.Now - _lastReadingAt <= CycleRestart.ReadingMaxAge
            && StartupScreens.ScreenOf(_lastReading) is GameScreen.Accueil or GameScreen.Connexion;
        link.TitleSince = title ? link.TitleSince ?? now : null;
        link.TroubleSince = watch.ServerTrouble ? link.TroubleSince ?? now : null;
        if (SignedOutVeilNow())
        {
            if (CycleRestart.ShouldLeaveVeil(true, watch.VeilSeen, LastJulienInput > julienBefore, link.VeilClicks, link.LastVeilClick, now)
                && await LeaveSignedOutVeilAsync())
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
                Tries = link.Tries,
                LastEnd = link.LastEnd,
            });
            if (why is null)
            {
                link.Tries++;
                link.Said = null;
                await ReconnectReaderAsync(link.Tries);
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
    private async Task ReconnectReaderAsync(int attempt)
    {
        var region = _settings.ServerRegion;
        if (_tokenStore.Load() is not { } token || region is < 1 or > 100)
        {
            _log.Alerte(RestartLog, "Reconnexion du lecteur impossible : jeton ou région manquants.");
            return;
        }
        _log.Info(RestartLog, $"Liaison fermée, jeu pas relié au serveur : le bot se reconnecte avant le jeu (essai {attempt}).");
        using var limit = new CancellationTokenSource(ReaderReconnect.TryMax);
        var end = DateTime.Now + ReaderReconnect.TryMax;
        try
        {
            await OpenServerReaderAsync(token, region, discover: !IsGameRunning(), limit.Token);
            while (_serverReader is { State: ReaderState.Connexion or ReaderState.Connecte } reader && !_stopping)
            {
                if (reader.State == ReaderState.Connecte && reader.Trouble is null && reader.Snapshot().EntityId is not null)
                {
                    _log.Info(RestartLog, "Lecteur du serveur reconnecté.");
                    return;
                }
                if (DateTime.Now > end)
                {
                    break;
                }
                await Task.Delay(500);
            }
        }
        catch (OperationCanceledException)
        {
            // Délai dépassé : abandonné ci-dessous.
        }
        finally
        {
            ShowServerState();
        }
        if (_serverReader is { } failed)
        {
            await failed.AbandonAsync("reconnexion pas aboutie");
        }
        _log.Info(RestartLog, $"Reconnexion pas aboutie : nouvel essai dans {ReaderReconnect.PauseAfter(attempt).TotalMinutes:0} min au plus tôt.");
    }

    // Clic sur le seul bouton du voile, titre et bouton relus à l'écran (SignedOutChooser). Faux : clic pas encore possible.
    private async Task<bool> LeaveSignedOutVeilAsync()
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
            var r = await _actions.ClickSignedOutAsync("Relance : bouton du voile « Signed out »", x, y, area, _startupMouse,
                () => SignedOutVeilNow() ? null : "le voile a changé");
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
