using BitcraftBot.Server.World;

namespace BitcraftBot.Server.Aim;

// v0.4.48 (P4, D-104) : direction du personnage, déduite de son dernier déplacement lu sur le serveur.
// Code du jeu : W remet la caméra derrière le personnage, et le cône de la mini-carte n'est jamais mis à jour par W.
// Après W, la caméra regarde donc dans la direction du personnage : c'est cette direction qu'on suit ici.
// Le personnage se tourne vers sa cible quand il récolte, attaque, construit… : toute action de ce genre, commencée
// après le dernier déplacement, rend la direction inconnue (le bot revient alors à la lecture du cône).
// Règle pure, sans écran : l'heure est donnée par l'appelant.
public sealed class FacingTracker
{
    // Distance minimale (cases affichées) pour qu'un déplacement donne une direction : écarte les petits écarts à l'arrêt.
    public const double MinStep = 1.0;

    // Actions qui ne tournent pas le personnage vers une cible.
    private static readonly HashSet<string> NeutralActions = new(StringComparer.Ordinal) { "None", "PlayerMove", "DeployableMove" };

    private ServerPosition? _anchor;
    private long _headingMs;

    // Direction en degrés (0 = nord, 90 = est, comme HoverOutline.Bearing), null = inconnue.
    public double? Heading { get; private set; }

    // Raison lisible quand la direction est inconnue (pour le journal).
    public string Why { get; private set; } = "aucun déplacement vu";

    public void Update(ServerPosition? position, ActionInfo? action, long nowMs)
    {
        if (position is not { } p)
        {
            return;
        }
        if (_anchor is not { } a)
        {
            _anchor = p;
            return;
        }
        var dEast = p.ScreenEast - a.ScreenEast;
        var dNorth = p.ScreenNorth - a.ScreenNorth;
        if (Math.Sqrt(dEast * dEast + dNorth * dNorth) >= MinStep)
        {
            Heading = (Math.Atan2(dEast, dNorth) * 180 / Math.PI + 360) % 360;
            _headingMs = nowMs;
            _anchor = p;
            Why = "";
        }
        if (Heading is not null && action is { } act && !NeutralActions.Contains(act.Type) && act.StartMs > _headingMs)
        {
            Heading = null;
            Why = $"action « {act.French} » après le dernier déplacement (le personnage s'est tourné vers sa cible)";
        }
    }

    // Reconnexion, autre personnage : on repart de zéro.
    public void Reset()
    {
        _anchor = null;
        Heading = null;
        Why = "aucun déplacement vu";
    }
}
