using System.Text;

namespace BitcraftBot.Engine;

// 24/12 (essai court d'un tour) : bilan lisible des gestes du cycle, tiré des étapes du rapport d'essai.
// Chaque geste : « vu » (une étape réussie, preuve lue sur le serveur), « raté » (heure et raison de la dernière étape ratée)
// ou « pas essayé » (aucune étape). Fonction pure : testée sans jeu, jouée dans le simulateur.
public static class TourCheck
{
    public const string Seen = "vu";
    public const string Failed = "raté";
    public const string NotTried = "pas essayé";

    // AfterDeposit : seules les étapes après le premier dépôt réussi comptent (le retour, pas le premier trajet vers la coupe).
    public sealed record Gesture(string Name, string[] StepPrefixes, bool AfterDeposit = false);

    public sealed record Row(string Gesture, string State, DateTimeOffset? At, string Detail);

    // Dans l'ordre du tour. Préfixes des noms d'étapes donnés par WoodCycleLoop et HarvestWoodLoop.
    public static readonly IReadOnlyList<Gesture> Gestures =
    [
        new("Sortir le chariot et la chèvre (Maj+V, 0)", ["Sortir le chariot et la chèvre"]),
        new("Trajet vers la zone de coupe", ["Aller couper : "]),
        new("Choisir un arbre sauvage", ["Choisir "]),
        new("Approcher l'arbre", ["Approcher « ", "Se placer face à « "]),
        new("Premier coup (M sur le tronc)", ["Frapper « "]),
        new("Couper jusqu'à la chute", ["Couper « "]),
        new("Arrêter la coupe avant le départ (clic au sol)", ["Arrêter la coupe en cours avant le départ"]),
        new("Reprendre le chariot (Maj+B) et la chèvre", ["Reprendre le chariot et la chèvre avant le départ"]),
        new("Tirer le chariot jusqu'à Riverwood", ["Aller à Riverwood"]),
        new("Déposer au Settlement Stash", ["Déposer à Riverwood", "Déposer au Settlement Stash"]),
        new("Retour à la coupe", ["Aller couper : "], AfterDeposit: true),
    ];

    public static bool Applies(string taskName) => taskName.StartsWith(WoodCycleLoop.OneTourName, StringComparison.Ordinal);

    public static IReadOnlyList<Row> Rows(IReadOnlyList<TrialReport.StepLine> steps) => Gestures.Select(g =>
    {
        var deposited = steps.FirstOrDefault(s => s.Ok == true && s.Name.StartsWith("Déposer à Riverwood", StringComparison.Ordinal))?.At;
        var mine = steps.Where(s => g.StepPrefixes.Any(p => s.Name.StartsWith(p, StringComparison.Ordinal))
            && (!g.AfterDeposit || deposited is { } d && s.At >= d)).ToList();
        // Étape réussie sans rien prouver (« aucun arbre trouvé… ») : pas une preuve du geste.
        if (mine.FirstOrDefault(s => s.Ok == true && !s.Detail.StartsWith("aucun", StringComparison.OrdinalIgnoreCase)) is { } ok)
        {
            return new Row(g.Name, Seen, ok.At, ok.Detail);
        }
        if (mine.LastOrDefault() is { } bad)
        {
            return new Row(g.Name, Failed, bad.At, bad.Ok is null ? $"interrompu : {bad.Detail}" : bad.Detail);
        }
        return new Row(g.Name, NotTried, null, "");
    }).ToList();

    public static string Markdown(IReadOnlyList<TrialReport.StepLine> steps)
    {
        var rows = Rows(steps);
        var sb = new StringBuilder();
        sb.AppendLine("## Gestes du tour (essai court)");
        sb.AppendLine();
        sb.AppendLine($"{rows.Count(r => r.State == Seen)} vus, {rows.Count(r => r.State == Failed)} ratés, {rows.Count(r => r.State == NotTried)} pas essayés. « Vu » = étape réussie, preuve lue sur le serveur.");
        sb.AppendLine();
        sb.AppendLine("| Geste | État | Heure | Preuve ou raison |");
        sb.AppendLine("|---|---|---|---|");
        foreach (var r in rows)
        {
            var state = r.State == Failed ? $"**{r.State}**" : r.State;
            var at = r.At is { } t ? t.ToLocalTime().ToString("HH:mm:ss", System.Globalization.CultureInfo.InvariantCulture) : "";
            sb.AppendLine($"| {r.Gesture} | {state} | {at} | {r.Detail.Replace("|", "/", StringComparison.Ordinal).Replace("\n", " ", StringComparison.Ordinal)} |");
        }
        return sb.ToString();
    }

    // Une ligne par geste, pour le journal (onglet BOT) : Julien la lit sans ouvrir le rapport.
    public static IEnumerable<string> LogLines(IReadOnlyList<TrialReport.StepLine> steps) => Rows(steps).Select(r =>
        $"Essai court : {r.Gesture} : {r.State}" + (r.At is { } t ? $" ({t.ToLocalTime():HH:mm:ss})" : "") + (r.State == Failed ? $" : {r.Detail}" : ""));
}
