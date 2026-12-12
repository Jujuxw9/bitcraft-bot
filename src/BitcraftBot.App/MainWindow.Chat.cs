using BitcraftBot.Input.Actions;
using BitcraftBot.Perception.Capture;
using BitcraftBot.Perception.Screen;

namespace BitcraftBot.App;

// Chat du jeu : le bot regarde seulement s'il est ouvert (aucune action tant que Julien écrit). Il n'y écrit jamais :
// les réponses « @GPT » (v0.4.5 à v0.5.1) ont été retirées en v0.5.2 (D-118).
public partial class MainWindow
{
    // Image neuve du jeu (jamais d'une autre fenêtre de Julien), null si le jeu n'est pas visible en entier.
    private Frame? CaptureGameNow()
    {
        if (CurrentGame() is not { } game || !GameVisibility.IsUncovered(game))
        {
            return null;
        }
        try
        {
            return new ScreenCapturer().Capture(GameWindowLocator.GetClientArea(game.Handle));
        }
        catch (Exception ex) when (ex is InvalidOperationException or ArgumentException)
        {
            return null;
        }
    }

    // ── Chat ouvert par Julien (W tapé dans le chat, 23/11 à 22:32) ──
    // L'écran est regardé une fois par seconde ; entre deux regards, Entrée et Échap tapées par Julien font foi.
    private bool _chatByKeys;
    private DateTime _chatByKeysAt = DateTime.MinValue;

    // Appelé par le crochet clavier : Entrée ou Échap tapée par Julien, jeu au premier plan.
    private void OnChatKey(int scanCode)
    {
        if (!GameIsForeground())
        {
            return;
        }
        var now = DateTime.Now;
        if (scanCode == GameKeys.Enter)
        {
            _chatByKeys = !ChatLikelyOpen(now);
            _chatByKeysAt = now;
        }
        else if (scanCode == GameKeys.Escape)
        {
            _chatByKeys = false;
            _chatByKeysAt = now;
        }
    }

    // Le chat du jeu est-il (sans doute) ouvert ? Dernier signe le plus récent : touches de Julien ou écran.
    private bool ChatLikelyOpen(DateTime now)
    {
        var v = _view;
        if (v is null || _chatByKeysAt > v.At)
        {
            return _chatByKeys && now - _chatByKeysAt < TimeSpan.FromMinutes(5);
        }
        return v.ChatOpen && now - v.At < TimeSpan.FromSeconds(3);
    }
}
