using BitcraftBot.Core.Overlay;
using BitcraftBot.Server.Aim;
using BitcraftBot.Server.World;

namespace BitcraftBot.App;

// v0.4.48 (D-104) : suivis tirés du serveur à chaque passage de la boucle de lecture.
// P4 : direction du personnage (dernier déplacement), utilisée comme direction de la caméra après W.
// P7 : inactivité. Le jeu déconnecte après 30 min sans action de jeu : alerte dans l'overlay à 25 min.
public partial class MainWindow
{
    private const string IdleLog = "Inactivité";

    private readonly FacingTracker _facing = new();
    private readonly IdleWatch _idle = new();
    private object? _trackedReader;

    private void TrackFacingAndIdle(object reader, PlayerSnapshot s)
    {
        if (!ReferenceEquals(reader, _trackedReader))
        {
            _trackedReader = reader;
            _facing.Reset();
            _heading.Reset();
            _idle.Reset();
        }
        if (s.SignedIn != true)
        {
            _idle.Reset();
            return;
        }
        _facing.Update(s.Position, s.Action);
        _heading.Update(s);
        HideTreePointsIfMoved(s);
        var now = DateTime.Now;
        if (_idle.Update(s, now))
        {
            var left = _idle.MinutesLeft(now);
            _log.Alerte(IdleLog, $"Aucune action de jeu depuis {IdleWatch.WarnAfter.TotalMinutes:0} min : le jeu te déconnecte dans {left} min environ.");
            NotifyOverlay(OverlayEventKind.Alert, $"Inactif depuis 25 min : déconnexion dans {left} min");
        }
    }
}
