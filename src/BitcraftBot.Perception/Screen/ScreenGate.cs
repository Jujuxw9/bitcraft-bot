namespace BitcraftBot.Perception.Screen;

// v0.5.0 (D-116) : « le bot peut-il agir maintenant, d'après l'écran ? ». Règle unique et pure : sans preuve récente
// que le personnage est jouable, la réponse est non. Avant, un écran inconnu laissait le bot agir.
public sealed record GateInput
{
    // Dernière image lue et son âge ; null = rien lu encore, ou jeu pas visible.
    public ScreenReading? Reading { get; init; }

    public TimeSpan ReadingAge { get; init; }

    public IReadOnlyList<OpenWindow> Windows { get; init; } = [];

    // Le bot a ouvert lui-même la grande carte pour un trajet.
    public bool MapAllowed { get; init; }

    public bool ChatOpen { get; init; }

    // v0.5.2 : écran de démarrage (accueil ou connexion) où le geste en cours a le droit d'agir.
    public GameScreen? Startup { get; init; }

    // v0.5.11 (dépôt au Settlement Stash) : fenêtres ouvertes par le bot lui-même pour le dépôt (stash, sac, chariot, chèvre),
    // permises pendant le dépôt seulement, comme la grande carte d'un trajet (MapAllowed). null = aucune.
    public Func<OpenWindow, bool>? WindowAllowed { get; init; }
}

public static class ScreenGate
{
    // Une lecture par seconde ; au-delà de 4 s, l'image ne dit plus ce qui est à l'écran maintenant.
    public static readonly TimeSpan MaxAge = TimeSpan.FromSeconds(4);

    // Raison de ne pas agir, ou null.
    public static string? WhyNot(GateInput i)
    {
        if (i.Reading is not { } r)
        {
            return "écran du jeu pas encore lu";
        }
        if (i.ReadingAge > MaxAge)
        {
            return $"écran plus lu depuis {i.ReadingAge.TotalSeconds:0} s";
        }
        if (i.Startup is GameScreen.Accueil or GameScreen.Connexion)
        {
            return StartupScreens.ScreenOf(r) == i.Startup ? null : "l'écran de démarrage a changé";
        }
        if (r.Screen == GameScreen.Carte)
        {
            return i.MapAllowed ? null : "carte du monde ouverte";
        }
        var windows = i.Windows.Where(w => !(i.MapAllowed && w.Kind == WindowKind.Carte) && i.WindowAllowed?.Invoke(w) != true).ToList();
        if (windows.Count > 0)
        {
            return $"fenêtre du jeu ouverte ({string.Join(", ", windows.Select(w => w.French))})";
        }
        if (r.Screen != GameScreen.EnJeu)
        {
            return r.Learned is { } name ? $"écran « {name} »" : $"le jeu n'est pas prêt ({GameScreens.French(r.Screen)})";
        }
        return i.ChatOpen ? "chat du jeu ouvert" : null;
    }
}
