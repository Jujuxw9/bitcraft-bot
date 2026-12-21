using BitcraftBot.Input.Actions;
using BitcraftBot.Input.Mouse;
using BitcraftBot.Perception.Capture;

namespace BitcraftBot.App;

// Écoute de Julien dans le jeu (lecture seule, D-049). AUCUNE action envoyée au jeu.
// Souris : dernier clic dans le jeu (reprise des récoltes), molette et bouton du milieu (caméra tournée).
// Clavier : W = caméra recentrée ; Q / D = caméra tournée. Sert à la reprise, au premier coup et aux points des arbres.
// Ménage du 14/12 : l'apprentissage de la caméra par les clics de Julien (R1, camera-clics.json, carte « Caméra »)
// est retiré ; la visée est calculée (GameCamera, TrunkAim).
public partial class MainWindow
{
    private GlobalMouseHook? _mouseHook;

    private void InitMouseWatch()
    {
        try
        {
            _mouseHook = new GlobalMouseHook();
            _mouseHook.ButtonDown += (button, x, y, injected) =>
            {
                var at = DateTime.Now;
                if (!injected)
                {
                    NotePhysicalMouse(at);
                    Dispatcher.BeginInvoke(() => OnMouseButton(at, button, x, y));
                }
            };
            _mouseHook.Wheel += injected =>
            {
                var at = DateTime.Now;
                if (!injected)
                {
                    NotePhysicalMouse(at);
                    Dispatcher.BeginInvoke(() => OnCameraMoved(at, "molette"));
                }
            };
            _log.Info("Caméra", "Écoute de la souris active (lecture seule) : clics dans le jeu, molette.");
        }
        catch (InvalidOperationException ex)
        {
            _log.Erreur("Caméra", $"Écoute de la souris impossible : {ex.Message}. Les clics et la molette de Julien ne seront pas vus.");
        }
    }

    private void CloseMouseWatch()
    {
        _mouseHook?.Dispose();
        _mouseHook = null;
    }

    // Touches de caméra, tapées par Julien ou par le bot : seulement si le jeu est la fenêtre active.
    private bool _chatKeyLogged;

    private void OnCameraKey(int scanCode)
    {
        if (scanCode != GameKeys.W && scanCode != GameKeys.Q && scanCode != GameKeys.D)
        {
            return;
        }
        if (!GameIsForeground())
        {
            return;
        }
        // v0.4.5 : chat ouvert = la lettre est tapée dans le chat, la caméra ne bouge pas (W du 23/11 à 22:32).
        if (ChatLikelyOpen(DateTime.Now))
        {
            if (!_chatKeyLogged)
            {
                _chatKeyLogged = true;
                _log.Detail("Caméra", "W, Q ou D ignorée : le chat du jeu est ouvert (lettre tapée dans le chat).");
            }
            return;
        }
        _chatKeyLogged = false;
        if (scanCode == GameKeys.W)
        {
            // v0.4.25 : W recentre la caméra, la vue change : le point retenu pour la reprise n'est plus valable.
            _cameraMoves++;
            CheckAfterW();
            ShowTreePointsAfterW();
        }
        else
        {
            OnCameraMoved(DateTime.Now, scanCode == GameKeys.Q ? "Q" : "D");
        }
    }

    private void OnCameraMoved(DateTime at, string by)
    {
        if (!GameIsForeground())
        {
            return;
        }
        _cameraMoves++;
        HideTreePoints();
    }

    private void OnMouseButton(DateTime at, MouseButton button, int x, int y)
    {
        if (!GameIsForeground() || CurrentGame() is not { } game)
        {
            return;
        }
        if (button == MouseButton.Milieu)
        {
            OnCameraMoved(at, "bouton du milieu");
            return;
        }
        var area = GameWindowLocator.GetClientArea(game.Handle);
        if (area.IsEmpty || x < area.X || y < area.Y || x >= area.X + area.Width || y >= area.Y + area.Height)
        {
            return;
        }
        // v0.4.25 : dernier clic (gauche ou droit) dans le jeu, retenu pour la reprise des récoltes.
        RememberGameClick(at, x, y);
    }

    private bool GameIsForeground() => CurrentGame() is { } g && _inputSender.IsForeground(g.Handle);
}
