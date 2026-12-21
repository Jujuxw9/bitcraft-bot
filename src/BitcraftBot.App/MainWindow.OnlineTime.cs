using System.IO;
using BitcraftBot.Core.Overlay;
using BitcraftBot.Core.Safety;
using BitcraftBot.Server;
using BitcraftBot.Server.World;

namespace BitcraftBot.App;

// v0.5.0 (D-116) : temps en ligne du jour (Julien et bot), lu sur le serveur. 8 h atteintes : le bot n'agit plus.
public partial class MainWindow
{
    private const string OnlineLog = "Temps de jeu";
    private static readonly string OnlinePath = Path.Combine(AppContext.BaseDirectory, "temps-en-ligne.json");
    private static readonly TimeSpan NearLimit = TimeSpan.FromMinutes(30);

    private OnlineTime _online = new();
    private DateTime _onlineSavedAt = DateTime.MinValue;
    private bool _dayOver;
    private bool _dayNearLogged;

    private void InitOnlineTime()
    {
        try
        {
            _online = OnlineTime.Load(OnlinePath);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Text.Json.JsonException)
        {
            _log.Alerte(OnlineLog, $"Temps de jeu gardé illisible ({ex.Message}) : le compte repart de zéro.");
        }
        _dayOver = _online.BotDayIsOver(DateTimeOffset.UtcNow);
        _log.Info(OnlineLog, OnlineTimeLine());
    }

    private void TrackOnlineTime(ServerReader reader, PlayerSnapshot s)
    {
        var now = reader.Clock.ToServer(DateTimeOffset.UtcNow);
        _online.Update(now, s.SignedIn == true, s.SignInUnix, s.SignedInSecondsTotal);
        // v0.5.12 (Julien 21/12) : seul le temps où le bot agit compte dans les 8 h par jour.
        _online.NoteBot(now, EngineBusy);
        var over = _online.BotDayIsOver(now);
        if (over && !_dayOver)
        {
            _log.Alerte(OnlineLog, $"{OnlineTimeLine()} : le bot n'agit plus jusqu'à {OnlineTime.DayStartHour} h. Tu peux continuer à jouer toi-même.");
            NotifyOverlay(OverlayEventKind.Alert, "8 h de bot aujourd'hui : le bot n'agit plus");
        }
        _dayOver = over;
        var near = !over && _online.BotToday(now) >= OnlineTime.DayLimit - NearLimit;
        if (near && !_dayNearLogged)
        {
            _log.Info(OnlineLog, $"{OnlineTimeLine()} : il reste moins de 30 min avant l'arrêt du bot.");
            NotifyOverlay(OverlayEventKind.Info, "Moins de 30 min avant les 8 h de jeu");
        }
        _dayNearLogged = near;
        if (DateTime.Now - _onlineSavedAt >= TimeSpan.FromMinutes(1))
        {
            _onlineSavedAt = DateTime.Now;
            try
            {
                _online.Save(OnlinePath);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                _log.Detail(OnlineLog, $"Temps de jeu pas enregistré : {ex.Message}");
            }
        }
    }

    private string OnlineTimeLine() =>
        $"Bot actif aujourd'hui : {OnlineTime.French(_online.BotToday(DateTimeOffset.UtcNow))} sur {OnlineTime.DayLimit.TotalHours:0} h (en ligne en tout : {OnlineTime.French(_online.Today(DateTimeOffset.UtcNow))})";
}
