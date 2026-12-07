using BitcraftBot.Core.Overlay;
using BitcraftBot.Server;
using BitcraftBot.Server.World;

namespace BitcraftBot.App;

// v0.4.52 (P5, D-108) : raison de chaque arrêt, lue sur le serveur.
// Messages du jeu : journal + bulle (sans arrêt). Déconnexion, mort, déplacement par le serveur : journal, bulle, arrêt.
public partial class MainWindow
{
    private const string EventsLog = "Événements du jeu";

    private readonly PlayerEventThrottle _eventThrottle = new();

    private void RunPlayerEvents(ServerReader reader)
    {
        foreach (var ev in reader.TakeEvents())
        {
            var detail = ev.Raw.Length > 0 && ev.Kind == PlayerEventKind.Notification
                ? $"{ev.French} (jeu : « {ev.Raw} »{(ev.Severity is { } s ? $", {s}" : "")})"
                : ev.Raw.Length > 0 ? $"{ev.French} (raison du serveur : {ev.Raw})" : ev.French;
            var notify = _eventThrottle.ShouldNotify(ev, DateTime.Now);
            if (!ev.StopsBot)
            {
                if (notify)
                {
                    _log.Info(EventsLog, detail);
                    NotifyOverlay(OverlayEventKind.Info, ev.French);
                }
                else
                {
                    _log.Detail(EventsLog, detail + " (répété)");
                }
                continue;
            }
            _log.Alerte(EventsLog, $"{detail} : bot arrêté.");
            _actions.Halt($"serveur : {ev.French.ToLowerInvariant()}");
            NotifyOverlay(OverlayEventKind.Alert, $"{ev.French} : bot arrêté");
        }
    }
}
