using System.Windows;
using System.Windows.Media;
using BitcraftBot.Core.Monitoring;
using BitcraftBot.Core.Overlay;
using BitcraftBot.Perception.Capture;
using BitcraftBot.Server;

namespace BitcraftBot.App;

// Overlay sur l'écran du jeu (demande de Julien, 2026-11-19) : le bot est-il connecté ? lit-il l'écran ?
// et rappel des touches. Visible seulement quand le jeu est visible (pas par-dessus un autre programme).
public partial class MainWindow
{
    private static readonly Brush OnBrush = Frozen(129, 201, 149);
    private static readonly Brush WaitBrush = Frozen(253, 214, 99);
    private static readonly Brush OffBrush = Frozen(170, 170, 170);

    private OverlayWindow? _overlay;
    private OverlayMenuWindow? _overlayMenu;
    private OverlayToastWindow? _overlayToasts;
    // Journal des événements importants et bulles de notification (étape 7).
    private readonly OverlayJournal _overlayJournal = new();
    private readonly OverlayToasts _toasts = new();
    // Arbres coupés pendant la session (pastille d'état, étape 4).
    private readonly TreeCounter _treesCut = new();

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

    // Appelé toutes les 500 ms (minuterie de l'onglet Personnage).
    private void UpdateOverlay()
    {
        // Recherche de la fenêtre du jeu partagée avec le contrôleur d'actions (v0.3.19).
        var game = CurrentGame();
        var gameActive = game is not null && _inputSender.IsForeground(game.Handle);
        // v0.4.37 (D-091) : F1 à F8 prises seulement quand le jeu est la fenêtre active.
        UpdateHotkeys(gameActive);

        // Menu ouvert (F1) : affiché même si la pastille est coupée dans les Paramètres.
        var visible = (_settings.OverlayEnabled || MenuModel.Open) && game is not null
                      && (gameActive || GameVisibility.IsUncovered(game));
        if (!visible)
        {
            _overlay?.Hide();
            _overlayMenu?.Hide();
            _overlayToasts?.Hide();
            return;
        }

        _overlay ??= new OverlayWindow();
        var state = _serverReader?.State ?? ReaderState.Deconnecte;
        _overlay.SetStyle(OverlayTheme.ParseScale(_settings.OverlayScale), _settings.OverlayOpacity);
        var serverLevel = OverlayPill.ServerLevel(state == ReaderState.Connecte, state == ReaderState.Connexion);
        var screenLevel = OverlayPill.ScreenLevel(_safety.IsRunning, _gameVisible);
        // Repas toujours affiché (demande de Julien, v0.3.16) : il garde sa couleur propre quand il est activé.
        var mealBrush = _settings.AutoEatEnabled ? _mealOverlayBrush : OverlayStyle.Off;
        _overlay.ShowDots(LevelBrush(serverLevel), LevelBrush(screenLevel), mealBrush);
        _overlay.ShowProgress(WatchedTreeRemaining());
        _overlay.ShowFooter(OverlayPill.TreesText(_treesCut.Count), _lastResourceSample is { } sample ? SystemSummary.Overlay(sample) : null);
        UpdateOverlayMenu();
        UpdateOverlayToasts(game!);
        if (!_overlay.IsVisible)
        {
            _overlay.Show();
        }
        _overlay.PlaceBottomCenter(game!.ClientArea.X, game.ClientArea.Y, game.ClientArea.Width, game.ClientArea.Height);
        _overlayMenu?.Place(game.ClientArea.X, game.ClientArea.Y, game.ClientArea.Width, game.ClientArea.Height);
    }

    private void CloseOverlay()
    {
        DisposeHotkeys();
        _overlay?.Close();
        _overlay = null;
        _overlayMenu?.Close();
        _overlayMenu = null;
        _overlayToasts?.Close();
        _overlayToasts = null;
    }

    // Note un événement important : page « Journal » du menu et, si demandé, bulle de notification (4 s).
    private void NotifyOverlay(OverlayEventKind kind, string text, bool toast = true)
    {
        var now = DateTimeOffset.Now;
        _overlayJournal.Add(kind, text, now);
        if (toast)
        {
            _toasts.Add(kind, text, now);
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

    // Pinceau de la charte pour un voyant de la pastille.
    private static Brush LevelBrush(PillLevel level) => level switch
    {
        PillLevel.Active => OverlayStyle.Active,
        PillLevel.Waiting => OverlayStyle.Waiting,
        PillLevel.Alert => OverlayStyle.Alert,
        _ => OverlayStyle.Off,
    };

    // Santé restante de l'arbre surveillé (null sans récolte en cours ou si le serveur ne donne pas la santé).
    private double? WatchedTreeRemaining()
    {
        if (_harvestWatch is not { Over: false } w)
        {
            return null;
        }
        var res = _lastSnapshot?.Resources.FirstOrDefault(r => r.EntityId == w.EntityId);
        return res is null ? null : OverlayPill.TreeRemaining(res.Health, res.MaxHealth);
    }

    private static Brush Frozen(byte r, byte g, byte b)
    {
        var brush = new SolidColorBrush(Color.FromRgb(r, g, b));
        brush.Freeze();
        return brush;
    }
}
