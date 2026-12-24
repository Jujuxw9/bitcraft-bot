using BitcraftBot.Core.Logging;
using BitcraftBot.Input.Actions;
using BitcraftBot.Perception.Capture;

namespace BitcraftBot.App;

// Contrôleur d'actions commun (v0.3.18) : toutes les touches et tous les clics du bot passent par lui,
// avec les mêmes sécurités (jeu actif et visible, Julien ne tape pas, une action à la fois, limite par minute,
// souris bougée, touches toujours relâchées). Aujourd'hui, seule action : Maj + E (repas automatique).
public partial class MainWindow
{
    private readonly ActionController _actions;
    private GameWindow? _actionGame;
    private DateTime _actionGameAt = DateTime.MinValue;
    private bool _closeReady;
    private bool _closeStarted;

    private ActionController CreateActionController()
    {
        var context = new ActionContext
        {
            GameWindow = () => CurrentGame()?.Handle,
            GameVisible = () => CurrentGame() is { } g && GameVisibility.IsUncovered(g),
            LastPhysicalKey = () => _lastPhysicalKey,
            // v0.5.0 (D-116) : sans preuve « en jeu », aucune action (ScreenGate). La grande carte ouverte par le bot pour un
            // déplacement ne bloque pas ses propres gestes (v0.4.29).
            ScreenNotReady = ScreenNotReadyNow,
            KeyRefused = RefusedBarKey,
            Blocked = WhyBlocked,
        };
        var controller = new ActionController(_inputSender, context, new ActionOptions { StopOnMouseMove = _settings.StopOnMouseMove });
        controller.Log += (level, message) =>
        {
            switch (level)
            {
                case ActionLogLevel.Erreur: _log.Erreur("Actions", message); break;
                case ActionLogLevel.Alerte: _log.Alerte("Actions", message); break;
                case ActionLogLevel.Info: _log.Info("Actions", message); break;
                default: _log.Detail("Actions", message); break;
            }
        };
        return controller;
    }

    // Raison de l'écran de ne pas agir maintenant (ScreenGate), null = en jeu. v0.5.13 : lue aussi par la relance après panne.
    // Personnage à terre : aucun geste, sauf le clic « Get Up » (ClickGetUpAsync, qui ne passe pas par ce contrôle).
    private string? ScreenNotReadyNow() => _engineWorld?.Snapshot is { } seen && Engine.DangerWatch.IsDown(seen) ? "personnage à terre" : Perception.Screen.ScreenGate.WhyNot(new Perception.Screen.GateInput
    {
        Startup = StartupScreen.Value,
        Reading = _lastReading,
        ReadingAge = DateTime.Now - _lastReadingAt,
        Windows = _view is { } v && DateTime.Now - v.At < TimeSpan.FromSeconds(3) ? v.Windows : [],
        MapAllowed = DateTime.Now < _travelMapAllowedUntil,
        ChatOpen = ChatLikelyOpen(DateTime.Now),
        // v0.5.11 : pendant un dépôt lancé par le bot, ses fenêtres (stash, sac, chariot, chèvre) ne bloquent pas ses gestes.
        WindowAllowed = w => DateTime.Now < _depositWindowsAllowedUntil && Perception.Screen.StashScreen.IsDepositWindow(w),
    });

    // v0.5.0 : une touche de la barre d'action n'est envoyée que si l'on sait ce que sa case contient maintenant.
    // Jamais le chariot, le radeau ni la chèvre, où que Julien les ait rangés.
    private string? RefusedBarKey(ushort key)
    {
        if (GameKeys.SlotOf(key) is not { } slot)
        {
            return null;
        }
        if (_barPage is not { } page)
        {
            return "page de la barre d'action pas lue à l'écran";
        }
        if (_lastSnapshot?.ActionBar is not { } bar)
        {
            return "barre d'action pas lue sur le serveur";
        }
        return Server.World.ActionBars.IsVehicle(Server.World.ActionBars.At(bar, page, slot))
            ? $"la case {slot + 1} contient un véhicule ou une monture" : null;
    }

    // v0.5.0 : session arrêtée (bouton ou 6 h atteintes depuis la v0.5.10), lecture du serveur en retard, ou 8 h de jeu dans la journée.
    // Lecteur du serveur en difficulté (Trouble : arrêté, muet, erreurs de lecture) : aucune action.
    private string? WhyBlocked()
    {
        if (!_safety.IsRunning)
        {
            return _safety.LastStopReason == Core.Safety.StopReason.DureeMaximale ? "session finie (durée max atteinte)" : "bot arrêté (bouton « Démarrer »)";
        }
        // Lecteur du serveur en panne, arrêté ou muet : aucune action (le bot ne voit plus le vrai monde).
        // Sauf pour le bouton du voile « Signed out » : le jeu a déjà quitté le serveur, le clic ne dépend d'aucune lecture (MainWindow.Reconnect.cs).
        if (LeavingSignedOutVeil.Value || StoppingCutBlind.Value)
        {
            return _dayOver ? "8 h de bot atteintes aujourd'hui" : null;
        }
        if (_serverReader?.Trouble is { } trouble)
        {
            return trouble;
        }
        if (_serverReader is { State: Server.ReaderState.Connecte } reader && reader.Clock.IsLateAt(DateTimeOffset.UtcNow))
        {
            return $"lecture du serveur en retard de {reader.Clock.Lag.TotalSeconds:0} s";
        }
        return _dayOver ? "8 h de bot atteintes aujourd'hui" : null;
    }

    // Fenêtre du jeu : celle de la lecture de l'écran si elle tourne, sinon cherchée (au plus toutes les 2 s).
    // Seule recherche partagée par l'overlay, le contrôleur d'actions et la touche Num 0 (v0.3.19).
    private GameWindow? CurrentGame()
    {
        if (_gameWindow is { } g)
        {
            return g;
        }
        if (DateTime.Now - _actionGameAt >= TimeSpan.FromSeconds(2))
        {
            _actionGameAt = DateTime.Now;
            _actionGame = _locator.Find();
        }
        return _actionGame;
    }

    // Couleur du thème BitCraft (Themes/BitCraft.xaml).
    private System.Windows.Media.Brush Theme(string key) => (System.Windows.Media.Brush)FindResource(key);
}
