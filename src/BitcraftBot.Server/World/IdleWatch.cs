namespace BitcraftBot.Server.World;

// v0.4.48 (P7, D-104) : compteur d'inactivité. Le serveur du jeu déconnecte après 30 min sans action de jeu
// (auto_logout_agent, contrôle toutes les 30 s). La lecture seule du bot ne compte pas.
// On compte comme action de jeu ce que le serveur montre : déplacement, action commencée, coup de récolte, cible changée.
// Règle pure : l'heure est donnée par l'appelant.
public enum IdleLevel
{
    Active,

    // 25 min sans action : alerte dans l'overlay.
    Warning,
}

public sealed class IdleWatch
{
    public static readonly TimeSpan WarnAfter = TimeSpan.FromMinutes(25);
    public static readonly TimeSpan LogoutAfter = TimeSpan.FromMinutes(30);

    // Déplacement minimal (cases affichées) qui compte comme action : écarte les petits écarts à l'arrêt.
    private const double MinMove = 0.5;

    private ServerPosition? _position;
    private long? _actionStart;
    private ExtractInfo? _extract;
    private ulong? _target;
    private bool _warned;

    public DateTime? LastActivity { get; private set; }

    // Vrai une seule fois par période d'inactivité, au passage des 25 min.
    public bool Update(PlayerSnapshot s, DateTime now)
    {
        var active = LastActivity is null;
        if (s.Position is { } p)
        {
            if (_position is not { } old || p.ScreenDistanceTo(old) >= MinMove)
            {
                active |= _position is not null;
                _position = p;
            }
        }
        if (s.Action is { } a && a.StartMs != _actionStart)
        {
            active |= _actionStart is not null;
            _actionStart = a.StartMs;
        }
        if (s.LastExtract is { } e && e != _extract)
        {
            active |= _extract is not null;
            _extract = e;
        }
        if (s.Target != _target)
        {
            active |= s.Target is not null;
            _target = s.Target;
        }
        if (active)
        {
            LastActivity = now;
            _warned = false;
            return false;
        }
        if (!_warned && Level(now) == IdleLevel.Warning)
        {
            _warned = true;
            return true;
        }
        return false;
    }

    public IdleLevel Level(DateTime now) =>
        LastActivity is { } last && now - last >= WarnAfter ? IdleLevel.Warning : IdleLevel.Active;

    // Minutes restantes avant la déconnexion par le jeu (0 au plus bas).
    public int MinutesLeft(DateTime now) =>
        LastActivity is { } last ? (int)Math.Max(0, Math.Ceiling((last + LogoutAfter - now).TotalMinutes)) : 30;

    public void Reset()
    {
        _position = null;
        _actionStart = null;
        _extract = null;
        _target = null;
        _warned = false;
        LastActivity = null;
    }
}
