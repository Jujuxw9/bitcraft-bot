using System.Text;
using System.Text.Json;

namespace BitcraftBot.Core.Night;

// v0.5.9 (E-006, gardien) : « signal de vie » écrit par le bot toutes les 30 s à côté de lui (signal-de-vie.json), lu par le
// gardien (BitcraftBot-Gardien.exe, lancé par le Planificateur de tâches). Ni jeton, ni e-mail dedans.
public sealed record Heartbeat
{
    public const int CurrentVersion = 1;

    public int Version { get; init; } = CurrentVersion;
    public int Pid { get; init; }
    public string ExePath { get; init; } = "";
    public DateTimeOffset At { get; init; }
    // « Garde de nuit » allumée par Julien (OPTIONS) : seul cas où le gardien a le droit de relancer.
    public bool Guarded { get; init; }
    // Heure où la garde a été allumée : un abandon plus ancien est levé (Julien a éteint puis rallumé la garde).
    public DateTimeOffset? GuardedSince { get; init; }
    // Bot fermé par Julien (ou normalement) : jamais relancé.
    public bool ClosedCleanly { get; init; }
    public string EngineState { get; init; } = "";
    public string? Task { get; init; }
    // Démarrage du bot (période de grâce), dernier passage de la fenêtre (fenêtre figée = signal écrit mais UiAt vieux).
    public DateTimeOffset StartedAt { get; init; }
    public DateTimeOffset UiAt { get; init; }
    // Bot bloqué pour une raison qu'une relance ne réglerait pas (connexion refusée, jeu déjà lancé…) : pas de relance.
    public string? Blocked { get; init; }
    // Jeu lancé par le bot (processus) : le seul jeu que le gardien a le droit de fermer.
    public int? GamePid { get; init; }
    // Bot lancé par le gardien (« --reprise-gardien ») : il peut être relancé même avant d'avoir repris sa tâche.
    public bool RelaunchedByGuardian { get; init; }
    // Temps de session du bot (limite de 6 h, D-116, D-136), relance du gardien comprise : repris par le bot relancé.
    public TimeSpan SessionElapsed { get; init; }
}

public static class HeartbeatFile
{
    public const string FileName = "signal-de-vie.json";

    private static readonly JsonSerializerOptions Options = new() { WriteIndented = true };

    // Écriture sûre : fichier temporaire puis remplacement (le gardien ne lit jamais un fichier à moitié écrit).
    public static void Write(string folder, Heartbeat beat) => AtomicFile.WriteJson(Path.Combine(folder, FileName), beat, Options);

    // Fichier absent, illisible ou d'un autre format : null.
    public static Heartbeat? Read(string folder)
    {
        try
        {
            var path = Path.Combine(folder, FileName);
            return File.Exists(path) && JsonSerializer.Deserialize<Heartbeat>(File.ReadAllText(path, Encoding.UTF8), Options) is { Version: Heartbeat.CurrentVersion } b ? b : null;
        }
        catch (Exception ex) when (ex is IOException or JsonException or UnauthorizedAccessException)
        {
            return null;
        }
    }
}

// Historique des relances du gardien (gardien-relances.json) : pour l'attente qui s'allonge entre deux relances (D-133).
public sealed record GuardianHistory
{
    public List<DateTimeOffset> Relaunches { get; init; } = [];

    public const string FileName = "gardien-relances.json";

    public static GuardianHistory Read(string folder)
    {
        try
        {
            var path = Path.Combine(folder, FileName);
            return File.Exists(path) ? JsonSerializer.Deserialize<GuardianHistory>(File.ReadAllText(path, Encoding.UTF8)) ?? new() : new();
        }
        catch (Exception ex) when (ex is IOException or JsonException or UnauthorizedAccessException)
        {
            return new();
        }
    }

    public void Write(string folder) => AtomicFile.WriteJson(Path.Combine(folder, FileName), this, new JsonSerializerOptions { WriteIndented = true });
}

internal static class AtomicFile
{
    public static void WriteJson<T>(string path, T value, JsonSerializerOptions options)
    {
        var temp = path + ".tmp";
        try
        {
            File.WriteAllText(temp, JsonSerializer.Serialize(value, options), new UTF8Encoding(false));
            File.Move(temp, path, overwrite: true);
        }
        catch
        {
            try
            {
                File.Delete(temp);
            }
            catch (IOException)
            {
            }
            throw;
        }
    }
}
