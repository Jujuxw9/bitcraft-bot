using System.Globalization;
using System.Text;
using BitcraftBot.Core.Logging;

namespace BitcraftBot.Engine;

// v0.5.8 (E-001, D-134 point 6) : rapport d'essai automatique. Une tâche = un rapport : chaque étape (geste), sa preuve
// lue sur le serveur ou sa raison d'échec, sa durée ; les compteurs ; la raison de la fin. Julien n'a rien à raconter :
// Claude lit ce rapport. Rempli par le TaskRunner (fil de la tâche et fil de l'interface : verrou).
public sealed class TrialReport
{
    private static readonly CultureInfo Fr = CultureInfo.GetCultureInfo("fr-FR");
    private readonly object _lock = new();
    private readonly List<StepLine> _steps = [];
    private readonly List<(DateTimeOffset At, LogLevel Level, string Text)> _notes = [];
    private (string Name, DateTimeOffset Since)? _open;

    public TrialReport(string taskName, DateTimeOffset startedAt)
    {
        TaskName = taskName;
        StartedAt = startedAt;
    }

    public string TaskName { get; }

    // Essai court relancé après une panne : étapes des tâches d'avant du même essai (bilan des gestes seulement).
    public IReadOnlyList<StepLine> EarlierSteps { get; set; } = [];

    public DateTimeOffset StartedAt { get; }

    public sealed record StepLine(DateTimeOffset At, string Name, TimeSpan Took, bool? Ok, string Detail);

    public IReadOnlyList<StepLine> Steps
    {
        get
        {
            lock (_lock)
            {
                return _steps.ToList();
            }
        }
    }

    public void Begin(string name, DateTimeOffset at)
    {
        lock (_lock)
        {
            CloseOpen(at, "étape laissée sans fin (une autre a commencé)");
            _open = (name, at);
        }
    }

    public void End(DateTimeOffset at, bool ok, string detail)
    {
        lock (_lock)
        {
            if (_open is { } o)
            {
                _steps.Add(new StepLine(o.Since, o.Name, at - o.Since, ok, detail));
                _open = null;
            }
        }
    }

    // Messages du moteur hors début et fin d'étape (voisin pris, liste noire, cargaison apprise…).
    public void Note(DateTimeOffset at, LogLevel level, string text)
    {
        if (level < LogLevel.Info || text.StartsWith("Étape « ", StringComparison.Ordinal))
        {
            return;
        }
        lock (_lock)
        {
            _notes.Add((at, level, text));
        }
    }

    public string Render(DateTimeOffset endedAt, TaskEnd end, IReadOnlyDictionary<string, int> counters)
    {
        lock (_lock)
        {
            CloseOpen(endedAt, $"interrompue par la fin de la tâche ({end.Reason})");
            var sb = new StringBuilder();
            sb.AppendLine($"# Rapport d'essai : {TaskName}");
            sb.AppendLine();
            sb.AppendLine($"- **Début** : {StartedAt.ToLocalTime():dd/MM/yyyy HH:mm:ss}");
            sb.AppendLine($"- **Fin** : {endedAt.ToLocalTime():HH:mm:ss} ({Duration(endedAt - StartedAt)})");
            sb.AppendLine($"- **Résultat** : {KindText(end.Kind)} : {end.Reason}");
            var shown = counters.Count == 0 ? "aucun" : string.Join(" ; ", counters.OrderBy(c => c.Key, StringComparer.Ordinal).Select(c => $"{c.Key} : {c.Value}"));
            sb.AppendLine($"- **Compteurs** : {shown}");
            var ok = _steps.Count(s => s.Ok == true);
            var failed = _steps.Count(s => s.Ok == false);
            sb.AppendLine($"- **Étapes** : {_steps.Count} ({ok} réussies, {failed} ratées)");
            sb.AppendLine();
            sb.AppendLine("## Étapes");
            sb.AppendLine();
            sb.AppendLine("| Heure | Étape | Durée | Résultat | Preuve ou raison |");
            sb.AppendLine("|---|---|---|---|---|");
            foreach (var s in _steps)
            {
                var result = s.Ok switch { true => "réussie", false => "**ratée**", _ => "sans fin" };
                sb.AppendLine($"| {s.At.ToLocalTime():HH:mm:ss} | {Cell(s.Name)} | {Duration(s.Took)} | {result} | {Cell(s.Detail)} |");
            }
            if (TourCheck.Applies(TaskName))
            {
                sb.AppendLine();
                sb.Append(TourCheck.Markdown(EarlierSteps.Concat(_steps).ToList()));
            }
            if (_notes.Count > 0)
            {
                sb.AppendLine();
                sb.AppendLine("## Faits notés");
                sb.AppendLine();
                foreach (var (at, level, text) in _notes)
                {
                    var mark = level >= LogLevel.Alerte ? "⚠ " : "";
                    sb.AppendLine($"- {at.ToLocalTime():HH:mm:ss} {mark}{text}");
                }
            }
            return sb.ToString();
        }
    }

    public void CloseOpenStep(DateTimeOffset at, string why)
    {
        lock (_lock)
        {
            CloseOpen(at, why);
        }
    }

    private void CloseOpen(DateTimeOffset at, string why)
    {
        if (_open is { } o)
        {
            _steps.Add(new StepLine(o.Since, o.Name, at - o.Since, null, why));
            _open = null;
        }
    }

    private static string Cell(string text) => text.Replace("|", "/", StringComparison.Ordinal).Replace("\r", " ", StringComparison.Ordinal).Replace("\n", " ", StringComparison.Ordinal);

    private static string Duration(TimeSpan t) => t.TotalSeconds < 60
        ? t.TotalSeconds.ToString("0.0", Fr) + " s"
        : $"{(int)t.TotalMinutes} min {t.Seconds:00} s";

    private static string KindText(StopKind kind) => kind switch
    {
        StopKind.Fin => "fin normale",
        StopKind.ArretDemande => "arrêt demandé",
        StopKind.Echec => "échec",
        StopKind.ArretSecurite => "arrêt de sécurité",
        StopKind.Attaque => "attaque",
        StopKind.Erreur => "erreur",
        _ => kind.ToString(),
    };
}
