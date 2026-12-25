using BitcraftBot.Server.World;

namespace BitcraftBot.Engine;

// v0.5.9 (E-002, anti-blocage) : règle pure qui dit si une coupe est ARRÊTÉE (pas seulement lente).
// Essai du 19/12 : un Mature T4 se coupe en ~75 min, par cycles de 6 min de coupe et ~35 s de repos d'endurance ; la reprise
// automatique relance la coupe. Le repos n'est jamais un blocage. La coupe est jugée arrêtée seulement si, depuis StallGrace :
// - aucun progrès (points de l'arbre qui baissent, nouveau coup lu : dit par l'appelant) ;
// - le personnage ne fait RIEN (aucune action serveur : ni récolte, ni repas, ni fabrication de Julien) ;
// - l'arbre est lu sur le serveur, vivant (hors de la zone lue : seulement le filet des 3 min) ;
// - l'endurance est pleine (FullStamina du maximum). Endurance non lue : jamais (le filet des 3 min de HarvestWoodLoop reste).
// 25/12 (simulateur corrigé, PR 117 ; essai du 24/12 : 5 reprises sur 5 ratées) : une reprise ratée coûtait 3 à 6 min (45 s endurance
// pleine, puis un premier coup qui peut rater, puis encore 45 s). Maintenant :
// - après un repos d'endurance vu pendant la coupe (endurance lue sous 15 % depuis le dernier progrès), RestedGrace suffit : la reprise de la
//   fenêtre (M à 95 %, confirmation 5 s, un second M au plus) a fini bien avant ; au-delà, elle a raté ;
// - juste après une relance ratée (quick), QuickGrace : la coupe n'a pas repris, inutile d'attendre encore 45 s pour le savoir.
// Sans repos ni relance ratée (coupe arrêtée par autre chose), StallGrace reste 45 s.
public sealed class CutStallWatch(DateTimeOffset start, bool quick = false)
{
    public static readonly TimeSpan StallGrace = TimeSpan.FromSeconds(45);
    // 20 s : la reprise de la fenêtre (M à 95 %, confirmation 5 s, pause 0,7 s, second M, confirmation 5 s) finit vers 12 s ; marge
    // pour un second M retardé (relecture du 25/12).
    public static readonly TimeSpan RestedGrace = TimeSpan.FromSeconds(20);
    public const double RestBelow = 0.15;
    public static readonly TimeSpan QuickGrace = TimeSpan.FromSeconds(5);
    public const double FullStamina = 0.98;

    private DateTimeOffset _lastProgress = start;
    private DateTimeOffset? _idleFullSince;
    // Endurance lue pas pleine depuis le dernier progrès : la coupe s'est arrêtée faute d'endurance.
    private bool _rested;
    private bool _quick = quick;

    // Délai en cours avant de juger la coupe arrêtée.
    public TimeSpan Grace => _quick ? QuickGrace : _rested ? RestedGrace : StallGrace;

    // Un progrès vu (points qui baissent, nouveau coup) : tout repart de zéro.
    public void Progress(DateTimeOffset now)
    {
        _lastProgress = now;
        _idleFullSince = null;
        _rested = false;
        _quick = false;
    }

    // Vrai = coupe arrêtée depuis Grace, endurance pleine, sans récolte en cours.
    public bool Stalled(DateTimeOffset now, PlayerSnapshot? s, bool treeSeen)
    {
        // Repos : endurance sous RestBelow (la chaîne s'arrête quand il manque l'endurance d'un coup). Une endurance seulement pas pleine
        // (juste après un coup) n'est pas un repos (relecture du 25/12).
        if (s is { Stamina: { } st, MaxStamina: { } max } && max > 0 && st < max * RestBelow)
        {
            _rested = true;
        }
        if (s is null || !treeSeen || s.Action is not null || !IsFull(s))
        {
            _idleFullSince = null;
            return false;
        }
        _idleFullSince ??= now;
        return now - _idleFullSince.Value >= Grace && now - _lastProgress >= Grace;
    }

    // Phrase pour le journal et le rapport.
    public static string Reason(PlayerSnapshot? s, TimeSpan? grace = null) =>
        $"coupe arrêtée : endurance pleine ({s?.Stamina ?? 0:0}/{s?.MaxStamina ?? 0:0}), aucune action en cours ni aucun coup depuis {(grace ?? StallGrace).TotalSeconds:0} s";

    public static bool IsFull(PlayerSnapshot s) =>
        s.Stamina is { } st && s.MaxStamina is { } max && max > 0 && st >= max * FullStamina;
}
