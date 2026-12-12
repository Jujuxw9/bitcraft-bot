using System.Windows;
using BitcraftBot.Input.Actions;
using BitcraftBot.Input.Human;
using BitcraftBot.Perception.Capture;
using BitcraftBot.Perception.Screen;
using BitcraftBot.Server;

namespace BitcraftBot.App;

// v0.5.2 (D-118) : le bot a lancé le jeu, il fait aussi les deux clics du démarrage (accueil, puis « ENTER BITCRAFT »).
// Seulement après son propre lancement du jeu, jamais « LOG OUT » ni « EXIT » : le bouton est relu juste avant le clic.
// Mêmes sécurités que les autres gestes (jeu au premier plan, Julien ne tape pas, bouton « Arrêter »).
public partial class MainWindow
{
    // Écran de démarrage où CE geste a le droit d'agir. Les autres actions du bot restent bloquées hors du jeu.
    private static readonly AsyncLocal<GameScreen?> StartupScreen = new();

    private readonly HumanMouse _startupMouse = new(new Random());

    private void InitStartupClicks() => StartupClicksCheck.IsChecked = _settings.StartupClicksEnabled;

    private void StartupClicksCheck_Click(object sender, RoutedEventArgs e)
    {
        _settings.StartupClicksEnabled = StartupClicksCheck.IsChecked == true;
        _settings.Save(LocalSettings.DefaultPath);
        _log.Info("Démarrage", _settings.StartupClicksEnabled ? "Entrée dans le jeu par le bot : activée." : "Entrée dans le jeu par le bot : coupée.");
    }

    private async Task RunStartupClicksAsync()
    {
        if (!_settings.StartupClicksEnabled)
        {
            _log.Info("Démarrage", "Clics de démarrage coupés (OPTIONS) : entre dans le jeu toi-même.");
            return;
        }
        var plan = new StartupPlan(DateTime.Now);
        string? waiting = null;
        var notGold = 0;
        while (!_stopping)
        {
            await Task.Delay(500);
            if (!_settings.StartupClicksEnabled || !_safety.IsRunning || _serverReader is not { State: ReaderState.Connecte })
            {
                _log.Info("Démarrage", "Clics de démarrage arrêtés (option coupée, bot arrêté ou serveur perdu).");
                return;
            }
            var step = plan.Next(_lastReading?.Screen, _lastReadingAt, _lastSnapshot?.SignedIn == true, DateTime.Now);
            if (step == StartupStep.Fini)
            {
                _log.Info("Démarrage", "Personnage en jeu.");
                return;
            }
            if (step == StartupStep.Abandon)
            {
                StartupGaveUp(plan.Why);
                return;
            }
            if (step == StartupStep.Attendre)
            {
                continue;
            }
            var welcome = step == StartupStep.CliquerAccueil;
            StartupScreen.Value = welcome ? GameScreen.Accueil : GameScreen.Connexion;
            try
            {
                if (_actions.WhyNot() is { } why)
                {
                    if (why != waiting)
                    {
                        waiting = why;
                        _log.Info("Démarrage", $"Clic de démarrage en attente : {why}.");
                    }
                    continue;
                }
                if (CaptureGameNow() is not { } frame)
                {
                    continue;
                }
                // Bouton gris ou absent : le jeu charge encore. On attend (5 min au plus en tout).
                if (!welcome && (_ocr is not { } ocr || await StartupScreens.ReadEnterAsync(ocr, frame) == EnterButtonState.Absent))
                {
                    continue;
                }
                var zone = welcome ? StartupScreens.WelcomeZone(frame.Width, frame.Height) : StartupScreens.EnterZone(frame.Width, frame.Height);
                var c = frame.Source;
                var target = new SafeArea(c.X + zone.X, c.Y + zone.Y, c.X + zone.X + zone.Width - 1, c.Y + zone.Y + zone.Height - 1);
                var (x, y) = ((target.Left + target.Right) / 2 + Random.Shared.Next(-40, 41), (target.Top + target.Bottom) / 2 + Random.Shared.Next(-8, 9));
                var window = new SafeArea(c.X, c.Y, c.X + c.Width - 1, c.Y + c.Height - 1);
                if (!welcome)
                {
                    // Souris posée d'abord : le bouton doit devenir doré. C'est la preuve que le clic ira sur lui, et pas sur « LOG OUT ».
                    var moved = await _actions.MoveAsync("« ENTER BITCRAFT »", x, y, window, _startupMouse);
                    await Task.Delay(250);
                    if (!moved.Done || CaptureGameNow() is not { } hovered || await StartupScreens.ReadEnterAsync(_ocr!, hovered) != EnterButtonState.Survole)
                    {
                        _log.Detail("Démarrage", "Souris posée, mais « ENTER BITCRAFT » n'est pas doré : pas de clic.");
                        if (++notGold >= 4)
                        {
                            StartupGaveUp("le bouton « ENTER BITCRAFT » ne réagit pas à la souris");
                            return;
                        }
                        await Task.Delay(2000);
                        continue;
                    }
                }
                var result = await _actions.ClickAsync(welcome ? "Écran d'accueil" : "« ENTER BITCRAFT »", x, y, window, _startupMouse, mustBeIn: target);
                if (result.Done || result.Outcome == ActionOutcome.Erreur)
                {
                    plan.Clicked(step, DateTime.Now);
                }
                else if (result.Outcome == ActionOutcome.Interrompu)
                {
                    // Julien a repris la souris ou la fenêtre : on lui laisse la main.
                    StartupGaveUp(result.Detail);
                    return;
                }
            }
            finally
            {
                StartupScreen.Value = null;
            }
        }
    }

    private void StartupGaveUp(string why)
    {
        _log.Alerte("Démarrage", $"Clics de démarrage abandonnés : {why}. Entre dans le jeu toi-même.");
        NotifyOverlay(Core.Overlay.OverlayEventKind.Alert, "Entre dans le jeu toi-même");
    }
}
