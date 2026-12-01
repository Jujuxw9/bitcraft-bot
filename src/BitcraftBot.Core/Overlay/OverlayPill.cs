namespace BitcraftBot.Core.Overlay;

// État d'un voyant de la pastille (couleur choisie par la vue selon la charte).
public enum PillLevel
{
    Active,
    Waiting,
    Alert,
    Off,
}

// Logique de la pastille d'état (chantier overlay, étape 4) : barre de progression de la tâche et compte des arbres coupés.
// Sans dépendance à WPF : testable dans le projet Core.
public static class OverlayPill
{
    // Part de santé restante de l'arbre visé, de 0 à 1 ; null si la santé ou le maximum est inconnu (« À vérifier » en jeu :
    // la santé lue sur le serveur est bien celle qui baisse à chaque coup).
    public static double? TreeRemaining(int? health, int? maxHealth)
    {
        if (health is not { } h || maxHealth is not { } m || m <= 0)
        {
            return null;
        }
        return Math.Clamp((double)h / m, 0.0, 1.0);
    }

    // Texte du compte des arbres coupés pendant la session ; null tant qu'aucun n'est coupé.
    public static string? TreesText(int count) => count switch
    {
        <= 0 => null,
        1 => "1 arbre coupé",
        _ => $"{count} arbres coupés",
    };

    // Voyant du serveur : connecté, en connexion ou coupé.
    public static PillLevel ServerLevel(bool connected, bool connecting) =>
        connected ? PillLevel.Active : connecting ? PillLevel.Waiting : PillLevel.Off;

    // Voyant de l'écran : lecture en cours (visible) ou en attente du jeu ; coupé si le bot est arrêté.
    public static PillLevel ScreenLevel(bool running, bool gameVisible) =>
        !running ? PillLevel.Off : gameVisible ? PillLevel.Active : PillLevel.Waiting;

    // Voyant du repas : actif ou coupé.
    public static PillLevel MealLevel(bool enabled) => enabled ? PillLevel.Active : PillLevel.Off;

    // Une ligne d'activité qui commence par un signe d'alerte passe en rouge doux.
    public static bool IsAlertLine(string? text) =>
        !string.IsNullOrEmpty(text) && (text.StartsWith('⚠') || text.StartsWith('✖'));
}

// Compte des arbres coupés pendant la session ; chaque arbre n'est compté qu'une fois.
public sealed class TreeCounter
{
    private readonly HashSet<ulong> _seen = [];

    public int Count => _seen.Count;

    // Note la fin d'une récolte réussie ; faux si cet arbre était déjà compté.
    public bool Add(ulong entityId) => _seen.Add(entityId);
}
