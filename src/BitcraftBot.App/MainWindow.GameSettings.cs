using System.IO;
using System.Text.Json;
using BitcraftBot.Perception.Screen;

namespace BitcraftBot.App;

// v0.5.3 (demande de Julien, 13/12) : TOUS les réglages du jeu sont notés à chaque lancement du bot, même les inutiles,
// avec ce qui a changé depuis la dernière fois et ce qui gêne le bot. Relus chaque minute : un changement en jeu est noté aussi.
// Lecture seule, liste blanche (GameSettingsInventory) : jamais le jeton ni l'e-mail.
public partial class MainWindow
{
    private const string GameSettingsLog = "Réglages du jeu";
    private static readonly string GameSettingsPath = Path.Combine(AppContext.BaseDirectory, "reglages-jeu.json");
    private static readonly TimeSpan SettingsInterval = TimeSpan.FromMinutes(1);

    private async Task WatchGameSettingsAsync()
    {
        var last = LoadGameSettings();
        var first = true;
        string? problemsShown = null;
        while (!_stopping)
        {
            try
            {
                var now = await Task.Run(() => GameSettingsInventory.Read(azerty: true));
                if (now.RegistryFound)
                {
                    if (first)
                    {
                        WriteAllGameSettings(now);
                    }
                    var changes = last is null ? [] : GameSettingsInventory.Compare(last, now);
                    foreach (var c in changes)
                    {
                        _log.Info(GameSettingsLog, $"Changé : {c.Category} / {c.Name} : {c.Before} → {c.After}.");
                    }
                    var problems = GameSettingsNeeds.Problems(now);
                    var text = string.Join(" ; ", problems);
                    if (text != problemsShown)
                    {
                        problemsShown = text;
                        if (problems.Count == 0)
                        {
                            _log.Info(GameSettingsLog, "Touches du jeu : toutes celles dont le bot a besoin sont bonnes.");
                        }
                        foreach (var p in problems)
                        {
                            _log.Alerte(GameSettingsLog, $"À corriger : {p}.");
                        }
                    }
                    if (last is null || changes.Count > 0)
                    {
                        File.WriteAllText(GameSettingsPath, JsonSerializer.Serialize(now, new JsonSerializerOptions { WriteIndented = true }));
                    }
                    last = now;
                    first = false;
                }
                else if (first)
                {
                    first = false;
                    _log.Info(GameSettingsLog, "Réglages de BitCraft introuvables (jeu jamais lancé sur ce PC ?).");
                }
            }
            catch (Exception ex) when (ex is System.Security.SecurityException or UnauthorizedAccessException or IOException)
            {
                _log.Detail(GameSettingsLog, $"Relevé complet impossible : {ex.Message}");
            }
            await Task.Delay(SettingsInterval);
        }
    }

    // Neige encore allumée, relue au moment du F3 (le relevé d'une minute peut être en retard). Illisible : aucun avertissement.
    // 23/12 : les autres réglages à corriger (touches, riposte, coffres) sont dits aussi : avant, au journal seulement.
    private IReadOnlyList<string> ReadSnowSettings(out IReadOnlyList<string> problems)
    {
        problems = [];
        try
        {
            var report = GameSettingsInventory.Read(azerty: true);
            problems = report.RegistryFound ? GameSettingsNeeds.Problems(report) : [];
            return GameSettingsNeeds.SnowOn(report);
        }
        catch (Exception ex) when (ex is System.Security.SecurityException or UnauthorizedAccessException or IOException)
        {
            _log.Detail(GameSettingsLog, $"Réglages de neige illisibles : {ex.Message}");
            return [];
        }
    }

    // Une ligne de journal par catégorie ; « * » = différent du réglage d'origine du jeu.
    private void WriteAllGameSettings(GameSettingsReport report)
    {
        _log.Info(GameSettingsLog, $"Relevé complet : {report.Settings.Count} réglages et {report.Keybinds.Count} raccourcis (« * » = changé par rapport au jeu d'origine).");
        foreach (var g in report.Settings.GroupBy(s => s.Category))
        {
            _log.Info(GameSettingsLog, $"{g.Key} : {string.Join(" ; ", g.Select(s => $"{s.Name} = {s.Value}{(s.IsDefault ? "" : " *")}"))}.");
        }
        foreach (var g in report.Keybinds.GroupBy(k => k.Category))
        {
            _log.Info(GameSettingsLog, $"Keybinds, {g.Key} : {string.Join(" | ", g.Select(k => $"{k.Action} = {k.Primary} / {k.Secondary}{(k.IsDefault ? "" : " *")}"))}.");
        }
    }

    private static GameSettingsReport? LoadGameSettings()
    {
        try
        {
            return File.Exists(GameSettingsPath) ? JsonSerializer.Deserialize<GameSettingsReport>(File.ReadAllText(GameSettingsPath)) : null;
        }
        catch (Exception ex) when (ex is IOException or JsonException or UnauthorizedAccessException)
        {
            return null;
        }
    }
}
