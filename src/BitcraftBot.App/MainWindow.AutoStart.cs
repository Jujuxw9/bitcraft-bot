using System.Windows;
using BitcraftBot.Core.Overlay;
using BitcraftBot.Engine;

namespace BitcraftBot.App;

// « Démarrer tout seul une fois en jeu » (Julien, 24/12), éteint par défaut : après le lancement du jeu par le bot, un compte à rebours
// sur le jeu et sur la carte F3, annulé par F8, puis exactement F3 (StartEngineHarvest, mêmes contrôles et mêmes refus).
// Une fois par lancement du bot. Pas après une relance du gardien : elle a sa propre reprise.
public partial class MainWindow
{
    private const string AutoStartLog = "Départ seul";

    private AutoStartRule? _autoStart;

    private void InitAutoStart() => AutoStartCheck.IsChecked = _settings.AutoStartInGame;

    private void AutoStartCheck_Click(object sender, RoutedEventArgs e)
    {
        _settings.AutoStartInGame = AutoStartCheck.IsChecked == true;
        _settings.Save(LocalSettings.DefaultPath);
        _log.Info(AutoStartLog, _settings.AutoStartInGame
            ? "Départ seul allumé : quand le bot lance le jeu, F3 part seul une fois en jeu."
            : "Départ seul éteint : F3 à la main.");
    }

    // Fil de l'interface.
    private async Task RunAutoStartAsync()
    {
        if (!_settings.AutoStartInGame || RelaunchedByGuardian)
        {
            return;
        }
        var rule = new AutoStartRule(DateTime.Now);
        _autoStart = rule;
        string? waiting = null;
        var shown = 0;
        try
        {
            while (true)
            {
                var step = rule.Next(new AutoStartInput(
                    Enabled: _settings.AutoStartInGame,
                    BotRunning: _safety.IsRunning && !_stopping,
                    Taken: BotWorking,
                    Halted: _actions.IsHalted ? _actions.HaltReason ?? "raison inconnue" : null,
                    NotReady: WhyNoAutoStartYet()), DateTime.Now);
                switch (step)
                {
                    case AutoStartStep.Fini:
                        _log.Info(AutoStartLog, $"Pas de départ seul : {rule.Why}.");
                        ClearCountdown(shown);
                        return;
                    case AutoStartStep.Lancer:
                        ClearCountdown(shown);
                        _log.Info(AutoStartLog, "Compte à rebours fini : départ, comme F3.");
                        CancelRestart("F3");
                        StartEngineHarvest(picks: PicksForF3());
                        UpdateOverlay();
                        return;
                    case AutoStartStep.Compter when rule.SecondsLeft != shown:
                        if (shown == 0)
                        {
                            waiting = null;
                            _log.Info(AutoStartLog, $"En jeu : départ dans {rule.SecondsLeft} s (F8 pour annuler).");
                            // Bulle : vue même si le panneau est masqué (F1).
                            NotifyOverlay(OverlayEventKind.Pause, $"Départ dans {rule.SecondsLeft} s (F8 pour annuler)", always: true);
                        }
                        shown = rule.SecondsLeft;
                        _panelNote = ($"Départ dans {shown} s (F8 : annuler)", DateTime.Now + TimeSpan.FromSeconds(2));
                        UpdateOverlay();
                        ShowLaunch();
                        break;
                    case AutoStartStep.Attendre:
                        ClearCountdown(shown);
                        shown = 0;
                        if (rule.Why != waiting)
                        {
                            waiting = rule.Why;
                            _log.Info(AutoStartLog, $"Départ seul en attente : {waiting}.");
                        }
                        // Souris posée sur l'interface : sa bulle peut faire croire le jeu couvert, le départ attendrait sans fin.
                        await MoveMouseOffHudAsync();
                        break;
                }
                await Task.Delay(200);
            }
        }
        finally
        {
            _autoStart = null;
        }
    }

    // Le jeu doit être au premier plan : sinon F8 ne serait pas pris par le bot, et le départ ne pourrait plus être annulé.
    private string? WhyNoAutoStartYet() =>
        _lastSnapshot?.SignedIn != true ? "personnage pas encore en jeu"
            : ScreenNotReadyNow() ?? (GameIsForeground() ? null : "le jeu n'est pas la fenêtre active")
                ?? WhyNoEngineStart() ?? WhyNoKind(ChosenKind, CurrentTier(ChosenKind));

    private void ClearCountdown(int shown)
    {
        // Un refus de F3 affiché entre-temps reste visible.
        if (shown > 0 && _panelNote?.Text.StartsWith("Départ dans", StringComparison.Ordinal) == true)
        {
            _panelNote = null;
            UpdateOverlay();
        }
    }

    // F3, F7, F8 : Julien reprend la main. Vrai si F8 n'a fait qu'annuler le compte à rebours affiché (rien d'autre à arrêter).
    private bool AutoStartTakenBy(OverlayKey key)
    {
        if (_autoStart is not { } rule)
        {
            return false;
        }
        var counting = rule.Counting;
        rule.Cancel($"annulé par {key}");
        if (key != OverlayKey.F8 || !counting)
        {
            return false;
        }
        _log.Info(OverlayTaskLog, "F8 : départ seul annulé.");
        NotifyOverlay(OverlayEventKind.Pause, "Départ annulé (F3 pour lancer)");
        return true;
    }
}
