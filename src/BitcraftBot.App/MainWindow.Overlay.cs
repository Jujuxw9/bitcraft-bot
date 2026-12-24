using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using BitcraftBot.Core.Overlay;
using BitcraftBot.Engine;
using BitcraftBot.Server.World;
using BitcraftBot.Perception.Capture;

namespace BitcraftBot.App;

// Overlay sur l'écran du jeu. v0.5.7 (D-133) : un seul panneau fixe de 6 lignes (état du moteur), plus de menu ni de
// pages. Les bulles restent, pour les arrêts seulement. Visible seulement quand le jeu est visible.
// Touches F1 à F8 prises seulement quand le jeu est la fenêtre active (D-091) ; leur effet est dans MainWindow.Engine.cs.
public partial class MainWindow
{
    private const string OverlayTaskLog = "Tâches";

    private OverlayWindow? _overlay;
    private OverlayToastWindow? _overlayToasts;
    private GameHotkeys? _hotkeys;
    private readonly OverlayToasts _toasts = new();

    // Dernier refus de F3, montré sur le panneau pendant quelques secondes.
    private (string Text, DateTime Until)? _panelNote;
    private static readonly TimeSpan PanelNoteFor = TimeSpan.FromSeconds(15);

    private void InitOverlay()
    {
        OverlayCheck.IsChecked = _settings.OverlayEnabled;
    }

    private void OverlayCheck_Click(object sender, RoutedEventArgs e)
    {
        _settings.OverlayEnabled = OverlayCheck.IsChecked == true;
        _log.Info("Config", $"Overlay sur l'écran du jeu : {(_settings.OverlayEnabled ? "affiché" : "masqué")}.");
        UpdateOverlay();
    }

    // Appelé toutes les 500 ms (passage du serveur) et à chaque changement d'état du moteur : les durées avancent.
    private void UpdateOverlay()
    {
        var game = CurrentGame();
        var gameActive = game is not null && _inputSender.IsForeground(game.Handle);
        UpdateHotkeys(gameActive);

        var gameShown = game is not null && (gameActive || GameVisibility.IsUncovered(game));
        if (!gameShown)
        {
            _overlay?.Hide();
            _overlayToasts?.Hide();
            HideTreePoints();
            return;
        }
        // Bulles des arrêts : montrées même quand le panneau est masqué (F1).
        UpdateOverlayToasts(game!);
        if (!_settings.OverlayEnabled)
        {
            _overlay?.Hide();
            return;
        }
        _overlay ??= new OverlayWindow();
        _overlay.SetStyle(OverlayTheme.ParseScale(_settings.OverlayScale), _settings.OverlayOpacity,
            OverlayTheme.ParsePosition(_settings.OverlayPosition));
        // Moteur libre : le chariot affiché est relu (sinon celui de la dernière tâche resterait affiché).
        var status = _shownStatus.Busy ? _shownStatus : _shownStatus with { Cart = _engineWorld?.Cart };
        var view = OverlayPanel.Lines(status, DateTimeOffset.Now, PanelContextNow());
        _overlay.ShowLines(view.Lines, ToneBrush(view.Tone));
        if (!_overlay.IsVisible)
        {
            _overlay.Show();
        }
        _overlay.Place(game!.ClientArea.X, game.ClientArea.Y, game.ClientArea.Width, game.ClientArea.Height);
    }

    private PanelContext PanelContextNow()
    {
        if (_panelNote is { } note && DateTime.Now >= note.Until)
        {
            _panelNote = null;
        }
        return new PanelContext(
            Tier: CurrentTier(),
            ServerTrouble: _engineWorld?.Trouble,
            Blocked: _actions.IsHalted ? _actions.HaltReason ?? "actions bloquées" : null,
            Note: _panelNote?.Text,
            PauseRequested: _runner?.PauseRequested == true,
            Kind: ShownKind(),
            FullCycle: EngineBusy ? _lastTaskCycle : _settings.FullCycleEnabled,
            OneTour: !EngineBusy && OneTourWanted(ShownKind()));
    }

    private static Brush ToneBrush(PanelTone tone) => tone switch
    {
        PanelTone.EnMarche => OverlayStyle.Active,
        PanelTone.Attente => OverlayStyle.Paused,
        PanelTone.Arret => OverlayStyle.Alert,
        _ => OverlayStyle.Off,
    };

    private void CloseOverlay()
    {
        DisposeHotkeys();
        _overlay?.Close();
        _overlay = null;
        _overlayToasts?.Close();
        _overlayToasts = null;
        _treePoints?.Close();
        _treePoints = null;
    }

    // Événement important : bulle (4 s) seulement pour un arrêt ou une alerte (Alert, Pause) ; le reste est déjà au journal.
    private void NotifyOverlay(OverlayEventKind kind, string text, bool toast = true, bool always = false)
    {
        if (always || (toast && kind is OverlayEventKind.Alert or OverlayEventKind.Pause))
        {
            _toasts.Add(kind, text, DateTimeOffset.Now);
        }
    }

    // Montre les bulles encore valables, ou cache leur fenêtre quand il n'y en a plus.
    private void UpdateOverlayToasts(GameWindow game)
    {
        var visible = _toasts.Visible(DateTimeOffset.Now);
        if (visible.Count == 0)
        {
            if (_overlayToasts is not null)
            {
                OverlayNative.FadeOut(_overlayToasts);
            }
            return;
        }
        _overlayToasts ??= new OverlayToastWindow();
        _overlayToasts.ShowToasts(visible, OverlayTheme.ParseScale(_settings.OverlayScale), _settings.OverlayOpacity,
            OverlayTheme.ParsePosition(_settings.OverlayPosition));
        _overlayToasts.Place(game.ClientArea.X, game.ClientArea.Y, game.ClientArea.Width, game.ClientArea.Height);
        OverlayNative.FadeIn(_overlayToasts);
    }

    // Touches F1 à F8 prises seulement quand le jeu est la fenêtre active.
    private void UpdateHotkeys(bool gameActive)
    {
        if (_hotkeys is null)
        {
            var handle = new WindowInteropHelper(this).Handle;
            if (handle == IntPtr.Zero)
            {
                return;
            }
            _hotkeys = new GameHotkeys(handle);
            // GameHotkeys avale les erreurs (boucle des messages de Windows) : elles sont journalisées ici.
            _hotkeys.Pressed += key => Step($"touche {key} de l'overlay", () => OnOverlayKey(key));
        }
        var was = _hotkeys.IsActive;
        _hotkeys.SetActive(gameActive);
        if (!was && _hotkeys.IsActive && _hotkeys.RegisteredCount < 8)
        {
            _log.Alerte(OverlayTaskLog, $"Touches de l'overlay : {_hotkeys.RegisteredCount} sur 8 prises (une autre application tient les autres).");
        }
    }

    private void DisposeHotkeys()
    {
        _hotkeys?.Dispose();
        _hotkeys = null;
    }

    // Réglages de l'overlay dans l'onglet OPTIONS (gardés dans config.local.json).
    private bool _optionsSyncing;

    private void InitOverlayOptions()
    {
        _optionsSyncing = true;
        OverlayScaleCombo.ItemsSource = OverlayTheme.ScaleNames;
        OverlayPositionCombo.ItemsSource = OverlayTheme.PositionNames;
        OverlayOpacityCombo.ItemsSource = OverlayTheme.OpacityChoices;
        _optionsSyncing = false;
        ShowOverlaySettingsInOptions();
    }

    private void ShowOverlaySettingsInOptions()
    {
        _optionsSyncing = true;
        OverlayScaleCombo.SelectedItem = OverlayTheme.ParseScale(_settings.OverlayScale).ToString();
        OverlayPositionCombo.SelectedItem = OverlayTheme.PositionText(OverlayTheme.ParsePosition(_settings.OverlayPosition));
        OverlayOpacityCombo.SelectedItem = OverlayTheme.OpacityText(OverlayTheme.NearestOpacity(_settings.OverlayOpacity));
        _optionsSyncing = false;
    }

    private void OverlayOption_Changed(object sender, System.Windows.Controls.SelectionChangedEventArgs e)
    {
        if (_optionsSyncing || OverlayScaleCombo.SelectedItem is not string scale
            || OverlayPositionCombo.SelectedItem is not string position || OverlayOpacityCombo.SelectedItem is not string opacity)
        {
            return;
        }
        _settings.OverlayScale = scale;
        _settings.OverlayPosition = OverlayTheme.PositionFromText(position).ToString();
        _settings.OverlayOpacity = OverlayTheme.OpacityFromText(opacity);
        _settings.Save(LocalSettings.DefaultPath);
        UpdateOverlay();
    }
}
