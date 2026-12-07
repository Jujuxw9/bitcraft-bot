using BitcraftBot.Server.World;

namespace BitcraftBot.Server.Aim;

// v0.4.48 (P4, D-104) : direction du personnage, déduite de son dernier déplacement lu sur le serveur.
// Code du jeu : W remet la caméra derrière le personnage, et le cône de la mini-carte n'est jamais mis à jour par W.
// Après W, la caméra regarde donc dans la direction du personnage : c'est cette direction qu'on suit ici.
// Le personnage se tourne vers sa cible quand il récolte, attaque, construit… : toute action de ce genre, commencée
// après le dernier déplacement, rend la direction inconnue (le bot revient alors à la lecture du cône).
// v0.4.49 (vérif de la ligne 3) : une action est « nouvelle » si son début diffère de celui vu au passage d'avant le
// déplacement (plus de comparaison entre l'heure du serveur et celle du PC, et une récolte commencée dans la même
// demi-seconde que la fin de la marche est vue). Un saut trop grand (téléportation) rend la direction inconnue.
// Règle pure, sans écran.
public sealed class FacingTracker
{
    // Distance minimale (cases affichées) pour qu'un déplacement donne une direction : écarte les petits écarts à l'arrêt.
    public const double MinStep = 1.0;

    // Au-delà (cases affichées entre deux lectures, une toutes les 0,5 s), ce n'est pas une marche : téléportation.
    public const double MaxStep = 20.0;

    // Actions qui ne tournent pas le personnage vers une cible.
    private static readonly HashSet<string> NeutralActions = new(StringComparer.Ordinal) { "None", "PlayerMove", "DeployableMove" };

    private ServerPosition? _anchor;
    private long? _previousActionStart;
    private long? _actionAtHeading;

    // Direction en degrés (0 = nord, 90 = est, comme HoverOutline.Bearing), null = inconnue.
    public double? Heading { get; private set; }

    // Raison lisible quand la direction est inconnue (pour le journal).
    public string Why { get; private set; } = "aucun déplacement vu";

    public void Update(ServerPosition? position, ActionInfo? action)
    {
        var previousActionStart = _previousActionStart;
        _previousActionStart = action?.StartMs;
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
        var step = Math.Sqrt(dEast * dEast + dNorth * dNorth);
        if (step > MaxStep)
        {
            _anchor = p;
            Heading = null;
            Why = $"saut de {step:0} cases (téléportation ?)";
            return;
        }
        if (step >= MinStep)
        {
            Heading = (Math.Atan2(dEast, dNorth) * 180 / Math.PI + 360) % 360;
            // L'action vue juste avant ce déplacement est « ancienne » ; toute autre est commencée après.
            _actionAtHeading = previousActionStart;
            _anchor = p;
            Why = "";
        }
        if (Heading is not null && action is { } act && !NeutralActions.Contains(act.Type) && act.StartMs != _actionAtHeading)
        {
            Heading = null;
            Why = $"action « {act.French} » après le dernier déplacement (le personnage s'est tourné vers sa cible)";
        }
    }

    // Reconnexion, autre personnage : on repart de zéro.
    public void Reset()
    {
        _anchor = null;
        _previousActionStart = null;
        _actionAtHeading = null;
        Heading = null;
        Why = "aucun déplacement vu";
    }
}
