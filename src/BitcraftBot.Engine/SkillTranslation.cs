using BitcraftBot.Server.World;

namespace BitcraftBot.Engine;

// Traduction de l'issue d'un geste existant (trajet, premier coup) en SkillResult. Fonctions pures, testées.
// L'adaptateur de l'application lit l'état du contrôleur d'actions et l'instantané, puis appelle ces fonctions.
public static class SkillTranslation
{
    // Issue d'un geste :
    // - le contrôleur d'actions est arrêté après le geste (sécurité ou blocage) → Halted : plus rien ne peut partir,
    //   insister ferait échouer tous les arbres suivants ;
    // - geste réussi → Ok ;
    // - sinon Failed : durable (pas de chariot, position inconnue, jeu introuvable…) = pas de nouvel essai.
    public static SkillResult FromGesture(bool succeeded, string? haltAfter, string failure, bool durable, ulong? hitEntityId = null)
    {
        if (!string.IsNullOrWhiteSpace(haltAfter))
        {
            return SkillResult.Halted(haltAfter);
        }
        if (succeeded)
        {
            return SkillResult.Ok(hitEntityId);
        }
        return SkillResult.Failed(string.IsNullOrWhiteSpace(failure) ? "geste raté" : failure, canRetry: !durable);
    }

    // Ressource que le serveur montre frappée : récolte en cours (cible de l'action, sinon dernier coup),
    // ou nouveau coup depuis « before ». null = rien de lu.
    public static ulong? StruckEntity(PlayerSnapshot? snapshot, ExtractInfo? before)
    {
        if (snapshot is null)
        {
            return null;
        }
        var target = snapshot.Action?.Type == "Extract" ? snapshot.Action.Target ?? snapshot.LastExtract?.Target : null;
        if (target is null && snapshot.LastExtract is { } last && !Equals(last, before))
        {
            target = last.Target;
        }
        return target is { } t && t != 0 ? t : null;
    }
}

// Heure du dernier « inventory is full » dit par le jeu (événements du joueur). Écrit par le fil de l'interface,
// lu par le moteur : protégé par un verrou.
public sealed class InventoryFullClock
{
    private readonly object _lock = new();
    private DateTimeOffset? _last;

    public DateTimeOffset? Last
    {
        get
        {
            lock (_lock)
            {
                return _last;
            }
        }
    }

    // Vrai si l'événement est le message « inventory is full » du jeu (l'heure est alors gardée).
    public bool Note(PlayerEvent ev, DateTimeOffset at)
    {
        if (!IsInventoryFull(ev))
        {
            return false;
        }
        lock (_lock)
        {
            if (_last is not { } last || at > last)
            {
                _last = at;
            }
        }
        return true;
    }

    // Le jeu a dit « inventory is full » depuis cette heure (incluse).
    public bool SeenSince(DateTimeOffset since)
    {
        lock (_lock)
        {
            return _last is { } last && last >= since;
        }
    }

    public static bool IsInventoryFull(PlayerEvent ev) =>
        ev.Kind == PlayerEventKind.Notification
        && (ev.Raw.Contains("inventory is full", StringComparison.OrdinalIgnoreCase)
            || ev.Raw.Contains("inventory full", StringComparison.OrdinalIgnoreCase));
}
