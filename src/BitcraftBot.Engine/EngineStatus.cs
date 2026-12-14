using System.Collections.Immutable;
using BitcraftBot.Server.World;

namespace BitcraftBot.Engine;

// État du moteur (3.6). Arrete : arrêt en cours (le geste se termine), puis Libre avec LastStop rempli.
public enum EngineState
{
    Libre,
    EnMarche,
    EnPause,
    EnAttente,
    Arrete,
}

// Pourquoi une tâche s'est arrêtée.
public enum StopKind
{
    // Fin normale : chariot plein, plus d'arbre…
    Fin,
    // Échecs : 3 échecs de suite, savoir-faire impossible…
    Echec,
    // Arrêt de sécurité (gestes bloqués, serveur muet trop longtemps, Halted d'un savoir-faire).
    ArretSecurite,
    // Arrêt demandé (F8).
    ArretDemande,
    // Vie qui baisse hors faim.
    Attaque,
    // Exception dans la tâche.
    Erreur,
}

// Fin d'une tâche, rendue par la tâche ou décidée par une garde.
public sealed record TaskEnd(StopKind Kind, string Reason)
{
    public static TaskEnd Finished(string reason) => new(StopKind.Fin, reason);

    public static TaskEnd Failed(string reason) => new(StopKind.Echec, reason);

    public static TaskEnd Halted(string reason) => new(StopKind.ArretSecurite, reason);
}

// Dernier arrêt, gardé après la fin de la tâche.
public sealed record StopInfo(StopKind Kind, string Reason, string TaskName, DateTimeOffset At);

// Ce que l'overlay affiche. Enregistrement immuable, remplacé d'un coup à chaque changement.
// Version augmente à chaque publication : un abonné peut ignorer un état plus ancien que le dernier reçu.
public sealed record EngineStatus
{
    public static readonly EngineStatus Idle = new();

    public long Version { get; init; }

    public EngineState State { get; init; } = EngineState.Libre;

    public string? TaskName { get; init; }

    public string? StepName { get; init; }

    // Début de la tâche et de l'étape en cours.
    public DateTimeOffset? Since { get; init; }

    public DateTimeOffset? StepSince { get; init; }

    // Compteurs de la tâche : « arbres coupés », « coups ratés », « voisins pris »…
    public IReadOnlyDictionary<string, int> Counters { get; init; } = ImmutableDictionary<string, int>.Empty;

    public StopInfo? LastStop { get; init; }

    // Chariot : cases occupées / totales (CartInfo.CargoText), null = pas de chariot sorti.
    public CartInfo? Cart { get; init; }

    // Raison de l'attente ou de la pause (EnPause, EnAttente), sinon null.
    public string? WaitReason { get; init; }

    public bool Busy => State != EngineState.Libre;
}
