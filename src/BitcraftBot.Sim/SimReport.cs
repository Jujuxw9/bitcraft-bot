using System.Text;
using System.Text.RegularExpressions;

namespace BitcraftBot.Sim;

// Résultat d'une nuit, et ce qui en sort pour le rapport.
public sealed class NightResult
{
    public NightResult(string scenario, SimConfig cfg, NightRunner night)
    {
        Scenario = scenario;
        Config = cfg;
        Night = night;
        var t = night.World.Tally;
        foreach (var a in t.Anomalies)
        {
            Bugs.Add((a.At, a.Kind, a.Text));
        }
        if (t.FoodOrToolsDeposited > 0)
        {
            Bugs.Add((cfg.Start, "nourriture ou outils déposés", $"{t.FoodOrToolsDeposited} déposés (doivent rester dans le sac)"));
        }
        if (night.MaxToday > TimeSpan.FromHours(8) + TimeSpan.FromMinutes(1))
        {
            Bugs.Add((cfg.Start, "limite de 8 h dépassée", $"{night.MaxToday.TotalHours:0.00} h en ligne dans la journée"));
        }
        if (night.LongestIdle > TimeSpan.FromMinutes(25))
        {
            Bugs.Add((cfg.Start, "longue inaction", $"{night.LongestIdle.TotalMinutes:0} min sans coup, dépôt ni marche (déconnexion du serveur vers 30 min, à vérifier)"));
        }
    }

    public string Scenario { get; }
    public SimConfig Config { get; }
    public NightRunner Night { get; }
    public List<(DateTimeOffset At, string Kind, string Text)> Bugs { get; } = [];

    // Du F3 au premier coup, et le lieu de départ (scénario « depart »).
    public string Start() => (Config.Place == StartPlace.LisiereDeForet ? "" : $"Départ {Config.Place}, chariot {(Config.CartLogsAtStart > 0 ? "chargé" : "vide")}, ")
        + (Night.World.Tally.FirstCutAt is { } at ? $"premier coup à {(at - Config.Start).TotalMinutes:0.0} min, chèvre {(Night.World.Tally.FirstCutWithGoat ? "sortie" : "rangée")}" : "jamais de premier coup")
        + (Night.World.Tally is { StaminaStops: > 0 } t
            ? $", endurance : {t.StaminaStops} arrêts ({t.AppResumesLost} reprises ratées, {t.StaminaStopTime.TotalSeconds / t.StaminaStops:0} s en moyenne jusqu'au coup suivant)"
            : "")
        + (Night.World.Tally.RegrownElsewhere + Night.World.Tally.RegrowLost > 0 ? $", repousse : {Night.World.Tally.RegrownElsewhere} ailleurs, {Night.World.Tally.RegrowLost} perdus" : "");

    public string OneLine()
    {
        var t = Night.World.Tally;
        return $"{Scenario,-12} graine {Config.Seed,3} : {t.TreesFelled,4} arbres ({t.YoungFelled} jeunes), {t.ItemsLost} objets perdus, {t.LogsDeposited,5} troncs déposés ({t.Deposits} dépôts), "
            + $"{Night.Assists.Count,3} aides, {Bugs.Count,3} anomalies, bot en ligne {Night.BotOnline.TotalHours:0.0} h, Maj+B {Night.World.BoardKeys} (chèvre montée {Night.World.GoatMounts}). {Start()}. Fin : {Night.EndReason}";
    }
}

public static class SimReport
{
    private static readonly TimeSpan Julien = TimeSpan.FromHours(1);

    // Raison sans chiffres ni noms d'arbre : pour regrouper.
    public static string Shape(string reason) =>
        Regex.Replace(Regex.Replace(reason, "« [^»]* »", "« … »"), @"\d+([,.]\d+)?", "N");

    public static string Markdown(IReadOnlyList<NightResult> results, TimeSpan took, bool assist)
    {
        var sb = new StringBuilder();
        sb.AppendLine("# Simulateur de nuit : rapport");
        sb.AppendLine();
        sb.AppendLine($"{results.Count} nuit(s) simulée(s) en {took.TotalSeconds:0} s. Boucle testée : WoodCycleLoop (sortir chariot et chèvre → HarvestWoodLoop jusqu'au plein → Riverwood → dépôt → retour), "
            + "moteur et gardes réels ; monde, savoir-faire et pannes inventés. " + (assist
                ? "Quand la boucle s'arrête, le simulateur joue la fenêtre (relance, fuite, Échap, autre forêt) et compte une **aide** : chaque aide est un trou d'autonomie."
                : "Sans aide : la nuit s'arrête au premier arrêt de la boucle."));
        sb.AppendLine();
        sb.AppendLine("## Résumé par nuit");
        sb.AppendLine();
        sb.AppendLine("| Scénario | Graine | Arbres | Troncs déposés | Dépôts | Troncs perdus | Objets perdus | Aides | Anomalies | En ligne | Fin |");
        sb.AppendLine("|---|---|---|---|---|---|---|---|---|---|---|");
        foreach (var r in results)
        {
            var t = r.Night.World.Tally;
            sb.AppendLine($"| {r.Scenario} | {r.Config.Seed} | {t.TreesFelled} | {t.LogsDeposited} | {t.Deposits} | {t.LogsLost} | {t.ItemsLost} | "
                + $"{r.Night.Assists.Count} | {r.Bugs.Count} | {r.Night.BotOnline.TotalHours:0.0} h | {r.Night.EndReason.Replace("|", "/")} |");
        }
        sb.AppendLine();

        sb.AppendLine("## Anomalies (ce qui ne doit jamais arriver)");
        sb.AppendLine();
        var bugs = results.SelectMany(r => r.Bugs.Select(b => (r, b))).GroupBy(x => x.b.Kind).OrderByDescending(g => g.Count()).ToList();
        if (bugs.Count == 0)
        {
            sb.AppendLine("Aucune.");
        }
        foreach (var g in bugs)
        {
            var first = g.First();
            sb.AppendLine($"- **{g.Key}** : {g.Count()} fois, dans {g.Select(x => x.r).Distinct().Count()} nuit(s). Exemple ({first.r.Scenario}, graine {first.r.Config.Seed}, {first.b.At.ToOffset(Julien):HH:mm}) : {first.b.Text}");
        }
        sb.AppendLine();

        sb.AppendLine("## Arrêts de la boucle (regroupés)");
        sb.AppendLine();
        var stops = results.SelectMany(r => r.Night.Stops.Select(s => (r, s))).GroupBy(x => $"{x.s.Kind} : {Shape(x.s.Reason)}").OrderByDescending(g => g.Count()).ToList();
        foreach (var g in stops)
        {
            sb.AppendLine($"- {g.Count()} × {g.Key}");
        }
        sb.AppendLine();

        sb.AppendLine("## Aides du simulateur (trous d'autonomie)");
        sb.AppendLine();
        var assists = results.SelectMany(r => r.Night.Assists).GroupBy(a => a.Kind).OrderByDescending(g => g.Count()).ToList();
        if (assists.Count == 0)
        {
            sb.AppendLine("Aucune.");
        }
        foreach (var g in assists)
        {
            sb.AppendLine($"- **{g.Key}** : {g.Count()} fois. Exemple : {g.First().Text}");
        }
        sb.AppendLine();

        sb.AppendLine("## Pannes injectées");
        sb.AppendLine();
        foreach (var g in results.SelectMany(r => r.Night.World.Tally.Events).GroupBy(e => e.Kind).OrderByDescending(g => g.Count()))
        {
            sb.AppendLine($"- {g.Key} : {g.Count()}");
        }
        sb.AppendLine();

        sb.AppendLine("## Détail des arrêts (dernières lignes du journal du moteur)");
        foreach (var g in stops.Take(8))
        {
            var (r, s) = g.First();
            sb.AppendLine();
            sb.AppendLine($"### {g.Key}");
            sb.AppendLine($"{r.Scenario}, graine {r.Config.Seed}, {s.At.ToOffset(Julien):HH:mm:ss}");
            sb.AppendLine("```");
            foreach (var line in s.Tail)
            {
                sb.AppendLine(line);
            }
            sb.AppendLine("```");
        }
        return sb.ToString();
    }
}
