using BitcraftBot.Server.World;

namespace BitcraftBot.Engine;

// v0.5.9 (E-003, point de reprise) : où en est une tâche, sauvé après chaque action terminée (début d'une coupe, arbre abattu
// et compté, arbre en liste noire). Repris au F3 seulement si tout est revérifié sur le serveur (CheckpointRule).
// Aucune donnée privée : ni jeton, ni e-mail. Format versionné (Version) : un autre format est ignoré.
public sealed record TaskCheckpoint
{
    public const int CurrentVersion = 1;
    public const string WoodTask = "bois";

    // E-011 : un point n'est repris que par le même genre de récolte (« bois », « pierre », « cueillette »).
    public static string TaskOf(HarvestKind kind) => HarvestTargets.Word(kind);

    // Genre du point (nom inconnu : bois, comme avant ; la tâche refusera un point qui n'est pas le sien).
    [System.Text.Json.Serialization.JsonIgnore]
    public HarvestKind HarvestKind => Enum.GetValues<HarvestKind>().FirstOrDefault(k => TaskOf(k) == Task);

    public int Version { get; init; } = CurrentVersion;
    public string Task { get; init; } = WoodTask;
    public int Tier { get; init; }
    public DateTimeOffset SavedAt { get; init; }
    // Début de la tâche sauvée (journal et analyse seulement : la durée affichée repart à la reprise).
    public DateTimeOffset TaskStartedAt { get; init; }
    public Dictionary<string, int> Counters { get; init; } = [];
    // Liste noire : identité de l'arbre → fin de l'exclusion.
    public Dictionary<ulong, DateTimeOffset> Blacklist { get; init; } = [];
    public List<int> LearnedCargo { get; init; } = [];
    // Échecs de suite (raisons) : repris, pour que « 3 échecs de suite → arrêt » tienne malgré un arrêt et un F3.
    public List<string> Failures { get; init; } = [];
    // E-007 : heure de fin fixée au premier F3 (gardée telle quelle à la reprise) et plans B déjà faits.
    public DateTimeOffset? StopAt { get; init; }
    public int PlanBs { get; init; }
    public bool HitSincePlanB { get; init; }
    public ulong? CartEntityId { get; init; }
    public double CartX { get; init; }
    public double CartZ { get; init; }
    // Arbre en cours de coupe (null : entre deux arbres).
    public ulong? TreeId { get; init; }
    public string? TreeName { get; init; }
    public double TreeX { get; init; }
    public double TreeZ { get; init; }
    // v0.5.11 (cycle complet) : état du cycle (point de coupe, zones vidées), en JSON ; null hors cycle.
    public string? Cycle { get; init; }
    // v0.5.13 (D4) : arrêt qui retient ce point (F8, objet perdu, arbre interdit, 8 h…) : une relance du gardien ne le reprend pas.
    // null = libre. Un F3 de Julien le reprend et le libère à la sauvegarde suivante.
    public string? HeldBy { get; init; }

    public ServerPosition CartPosition => new(CartX, CartZ);

    public ServerPosition TreePosition => new(TreeX, TreeZ);
}

// Où ranger le point de reprise. Les erreurs d'écriture sont attrapées par l'appelant (jamais fatales).
// 25/12 (fenêtre contre simulateur) : le point de reprise passe par ce texte JSON dans la fenêtre (CheckpointFile) ET dans le
// simulateur (MemoryCheckpoints) : une relance simulée relit donc exactement ce qu'une vraie relance relirait du fichier.
public static class CheckpointJson
{
    private static readonly System.Text.Json.JsonSerializerOptions Options = new() { WriteIndented = true };

    public static string Write(TaskCheckpoint checkpoint) => System.Text.Json.JsonSerializer.Serialize(checkpoint, Options);

    public static TaskCheckpoint? Read(string json) => System.Text.Json.JsonSerializer.Deserialize<TaskCheckpoint>(json, Options);
}

public interface ICheckpointStore
{
    TaskCheckpoint? Load();

    void Save(TaskCheckpoint checkpoint);

    void Clear();
}

// Revérification sur le serveur avant de reprendre un point (règle pure). null = reprise possible, sinon la raison.
public static class CheckpointRule
{
    public static readonly TimeSpan MaxAge = TimeSpan.FromHours(2);
    // Le chariot lâché ne bouge pas tout seul : au-delà, la place a changé (le butin n'irait plus au même endroit).
    public const double CartMoved = 3;
    // Personnage trop loin du chariot (réapparition après une mort, téléportation) : la récolte ne reprend pas d'elle-même.
    public const double PlayerAway = 15;

    public static string? WhyNot(TaskCheckpoint cp, DateTimeOffset now, string task, int tier, PlayerSnapshot? snapshot, CartInfo? cart)
    {
        if (cp.Version != TaskCheckpoint.CurrentVersion || cp.Task != task)
        {
            return "point d'une autre tâche ou d'un autre format";
        }
        var age = now - cp.SavedAt;
        if (age < TimeSpan.Zero || age > MaxAge)
        {
            return $"point trop vieux ({age.TotalMinutes:0} min, {MaxAge.TotalHours:0} h au plus)";
        }
        if (cp.Tier != tier)
        {
            return $"autre palier (T{cp.Tier} sauvé, T{tier} demandé)";
        }
        if (snapshot?.Position is not { } me)
        {
            return "position du personnage inconnue";
        }
        if (cart is null)
        {
            return "aucun chariot sorti";
        }
        if (cp.CartEntityId is { } id && id != cart.EntityId)
        {
            return "ce n'est plus le même chariot";
        }
        var moved = cart.Position.ScreenDistanceTo(cp.CartPosition);
        // Tiré, il suit le personnage : sa place d'avant ne compte pas. Point sauvé avant la première coupe (cycle) : chariot pas
        // enregistré, rien à comparer (essai du 24/12 : « chariot déplacé de 11597,6 cases »).
        if (cp.CartEntityId is not null && !cart.Held && moved > CartMoved)
        {
            return $"chariot déplacé de {moved:0.0} cases";
        }
        var away = me.ScreenDistanceTo(cart.Position);
        return away > PlayerAway ? $"personnage à {away:0} cases du chariot (mort, téléporté ?)" : null;
    }
}
