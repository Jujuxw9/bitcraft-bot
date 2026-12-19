using BitcraftBot.Server.World;

namespace BitcraftBot.Engine;

// v0.5.9 (E-002, anti-blocage) : règle pure qui dit si une coupe est ARRÊTÉE (pas seulement lente).
// Essai du 19/12 : un Mature T4 se coupe en ~75 min, par cycles de 6 min de coupe et ~35 s de repos d'endurance ; la reprise
// automatique relance la coupe. Le repos n'est jamais un blocage. La coupe est jugée arrêtée seulement si, depuis StallGrace :
// - aucun progrès (points de l'arbre qui baissent, nouveau coup lu : dit par l'appelant) ;
// - le personnage ne fait RIEN (aucune action serveur : ni récolte, ni repas, ni fabrication de Julien) ;
// - l'arbre est lu sur le serveur, vivant (hors de la zone lue : seulement le filet des 3 min) ;
// - l'endurance est pleine (FullStamina du maximum). Endurance non lue : jamais (le filet des 3 min de HarvestWoodLoop reste).
public sealed class CutStallWatch(DateTimeOffset start)
{
    public static readonly TimeSpan StallGrace = TimeSpan.FromSeconds(45);
    public const double FullStamina = 0.98;

    private DateTimeOffset _lastProgress = start;
    private DateTimeOffset? _idleFullSince;

    // Un progrès vu (points qui baissent, nouveau coup) : tout repart de zéro.
    public void Progress(DateTimeOffset now)
    {
        _lastProgress = now;
        _idleFullSince = null;
    }

    // Vrai = coupe arrêtée depuis StallGrace, endurance pleine, sans récolte en cours.
    public bool Stalled(DateTimeOffset now, PlayerSnapshot? s, bool treeSeen)
    {
        if (s is null || !treeSeen || s.Action is not null || !IsFull(s))
        {
            _idleFullSince = null;
            return false;
        }
        _idleFullSince ??= now;
        return now - _idleFullSince.Value >= StallGrace && now - _lastProgress >= StallGrace;
    }

    // Phrase pour le journal et le rapport.
    public static string Reason(PlayerSnapshot? s) =>
        $"coupe arrêtée : endurance pleine ({s?.Stamina ?? 0:0}/{s?.MaxStamina ?? 0:0}), aucune action en cours ni aucun coup depuis {StallGrace.TotalSeconds:0} s";

    private static bool IsFull(PlayerSnapshot s) =>
        s.Stamina is { } st && s.MaxStamina is { } max && max > 0 && st >= max * FullStamina;
}
