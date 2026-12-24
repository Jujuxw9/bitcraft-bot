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

    // Le bot a une tâche en cours : tâche du moteur, trajet, récolte suivie ou premier coup.
    private bool BotWorking => EngineBusy || _travelBusy || _firstHitBusy || _harvestWatch is { Over: false };

    private void RunPlayerEvents(ServerReader reader)
    {
        foreach (var ev in reader.TakeEvents())
        {
            var detail = ev.Raw.Length > 0 && ev.Kind == PlayerEventKind.Notification
                ? $"{ev.French} (jeu : « {ev.Raw} »{(ev.Severity is { } s ? $", {s}" : "")})"
                : ev.Raw.Length > 0 ? $"{ev.French} (raison du serveur : {ev.Raw})" : ev.French;
            var notify = _eventThrottle.ShouldNotify(ev, DateTime.Now);
            // v0.5.7 (moteur) : heure du dernier « inventory is full », lue par la tâche de bois (chariot plein).
            if (_inventoryFull.Note(ev, DateTimeOffset.Now))
            {
                _log.Info(EventsLog, "« Inventory is full » noté pour le moteur (chariot plein ?).");
            }
            // Mort pendant le cycle : le module danger relève le personnage (« Get Up ») et compte les morts, arrêt à la 5e.
            if (ev.Kind == PlayerEventKind.Death && !Engine.DeathRule.StopsBot(ev, CycleRunning || _restartPending))
            {
                _log.Alerte(EventsLog, $"{detail} : le cycle le relève (« Get Up »).");
                NotifyOverlay(OverlayEventKind.Alert, $"{ev.French} : le bot le relève");
                continue;
            }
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
            var haltReason = $"serveur : {ev.French.ToLowerInvariant()}";
            // v0.5.13 : déconnexion par le jeu (inactivité, action du serveur) notée telle quelle : seule cette raison exacte
            // permet la relance du cycle après panne. Action d'un administrateur, mort, téléportation : jamais de relance.
            lock (_disconnectGate)
            {
                if (Engine.CycleRestart.IsRestartableDisconnect(ev.Kind, ev.Raw, _actions.IsHalted))
                {
                    _disconnectHaltReason = haltReason;
                }
                else if (ev.Kind == PlayerEventKind.SignedOut && ev.Raw is not ("Inactivity" or "ServerAction"))
                {
                    // Déconnecté par un administrateur : le voile du jeu est le même que pour une maintenance, mais jamais de reconnexion.
                    NoteForbiddingVeil();
                    _disconnectHaltReason = null;
                }
                else if (_disconnectHaltReason == haltReason && !_actions.IsSafetyHalt)
                {
                    // Même texte, mais arrêt pas relançable (pause F7 en cours…) : l'ancienne raison ne doit pas l'autoriser.
                    _disconnectHaltReason = null;
                }
                _actions.Halt(haltReason, Input.Actions.HaltKind.Securite);
            }
            NotifyOverlay(OverlayEventKind.Alert, $"{ev.French} : bot arrêté");
        }
    }
}
