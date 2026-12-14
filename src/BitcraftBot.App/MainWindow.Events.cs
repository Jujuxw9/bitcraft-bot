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

    // Le bot a une tâche en cours : trajet, récolte suivie ou premier coup.
    private bool BotWorking => _travelBusy || _firstHitBusy || _harvestWatch is { Over: false };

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
            // v0.4.59 (Julien, 07/12) : déplacé par le serveur pendant que le bot ne fait rien (téléportation par objet,
            // par exemple) : simple ligne de journal, ni alerte ni arrêt.
            if (ev.Kind == PlayerEventKind.ServerTeleport && !BotWorking)
            {
                _log.Info(EventsLog, $"{detail} (bot au repos : pas d'alerte).");
                continue;
            }
            _log.Alerte(EventsLog, $"{detail} : bot arrêté.");
            // Mort, déconnexion, déplacement par le serveur : arrêt de sécurité (capacités arrêtées aussi).
            _actions.Halt($"serveur : {ev.French.ToLowerInvariant()}", Input.Actions.HaltKind.Securite);
            NotifyOverlay(OverlayEventKind.Alert, $"{ev.French} : bot arrêté");
        }
    }
}
