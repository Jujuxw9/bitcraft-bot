using System.Globalization;
using BitcraftBot.Server.Protocol;

namespace BitcraftBot.Server.World;

// v0.4.52 (P5, D-108) : raison de chaque arrêt, lue sur le serveur (lecture seule).
// Quatre tables publiques du serveur (code serveur messages/events.rs) :
// - player_notification_event : message du jeu au joueur (table « minuterie » : la ligne apparaît puis disparaît) ;
// - player_signed_out_event : personnage déconnecté (inactivité, action d'un admin, action du serveur) ;
// - player_death_event : mort du personnage ;
// - server_teleport_event : personnage déplacé par le serveur (mort, ruine effondrée, intérieur détruit…).
// Les trois dernières sont des tables « événement » : seules les insertions arrivent, rien n'est gardé.
// Limite : les refus d'une action du jeu (« Not enough stamina! » pendant une récolte) sont renvoyés au seul jeu,
// pas au bot. Ils n'arrivent ici que si le serveur les publie aussi en notification.
public static class PlayerEvents
{
    public const string NotificationTable = "player_notification_event";
    public const string SignedOutTable = "player_signed_out_event";
    public const string DeathTable = "player_death_event";
    public const string TeleportTable = "server_teleport_event";

    public static readonly IReadOnlyList<string> Tables = [NotificationTable, SignedOutTable, DeathTable, TeleportTable];

    public static bool IsEventTable(string table) =>
        table == ClimateDamage.Table || Tables.Contains(table, StringComparer.Ordinal);

    // Mêmes filtres que le jeu (SubscriptionQueries.cs) : le personnage, ou l'identité du compte pour la déconnexion.
    public static IReadOnlyList<string> Queries(string hexIdentity, ulong entityId)
    {
        var e = entityId.ToString(CultureInfo.InvariantCulture);
        return
        [
            $"SELECT * FROM {NotificationTable} WHERE player_entity_id = {e}",
            $"SELECT * FROM {SignedOutTable} WHERE identity = 0x{hexIdentity}",
            $"SELECT * FROM {DeathTable} WHERE player_entity_id = {e}",
            $"SELECT * FROM {TeleportTable} WHERE player_entity_id = {e}",
        ];
    }

    // Ordre des valeurs, copié des énumérations du serveur.
    private static readonly string[] Severities = ["Info", "ActionDenied", "ReducerError"];
    private static readonly string[] SignOutReasons = ["Inactivity", "AdminAction", "ServerAction"];
    private static readonly string[] TeleportReasons =
    [
        "RuinCollapse", "InteriorDeconstructed", "PlayerDied", "TeleportItem",
        "PlayerHousingChangedLocation", "PlayerHousingUnderMaintenance", "PlayerHousingDeconstructed",
    ];

    // Événements du personnage tirés des lignes ajoutées d'une mise à jour (les autres joueurs sont écartés par sécurité).
    public static IReadOnlyList<PlayerEvent> FromChange(TableChange change, ulong entityId, string? hexIdentity)
    {
        if (!IsEventTable(change.Table))
        {
            return [];
        }
        var list = new List<PlayerEvent>();
        foreach (var row in change.Inserts)
        {
            if (FromRow(change.Table, row, entityId, hexIdentity) is { } ev)
            {
                list.Add(ev);
            }
        }
        return list;
    }

    public static PlayerEvent? FromRow(string table, Row row, ulong entityId, string? hexIdentity)
    {
        switch (table)
        {
            case NotificationTable when row.U64("player_entity_id") == entityId:
                {
                    var raw = row.Get("message") is { ValueKind: System.Text.Json.JsonValueKind.String } m ? m.GetString() ?? "" : "";
                    var severity = row.Get("severity") is { } s ? PlayerActivity.EnumName(s, Severities) : null;
                    return new PlayerEvent(PlayerEventKind.Notification, raw, TranslateMessage(raw), StopsBot: false, severity);
                }
            case SignedOutTable when hexIdentity is not null && Row.Normalize(row.Identity("identity")) == Row.Normalize(hexIdentity):
                {
                    var reason = row.Get("reason") is { } r ? PlayerActivity.EnumName(r, SignOutReasons) : null;
                    return new PlayerEvent(PlayerEventKind.SignedOut, reason ?? "", SignOutFrench(reason), StopsBot: true);
                }
            case DeathTable when row.U64("player_entity_id") == entityId:
                return new PlayerEvent(PlayerEventKind.Death, "", "Personnage mort", StopsBot: true);
            case TeleportTable when row.U64("player_entity_id") == entityId:
                {
                    var reason = row.Get("reason") is { } r ? PlayerActivity.EnumName(r, TeleportReasons) : null;
                    // Déplacé sans le vouloir : le bot ne sait plus où il est. Arrêt, quelle que soit la raison.
                    return new PlayerEvent(PlayerEventKind.ServerTeleport, reason ?? "", TeleportFrench(reason), StopsBot: true);
                }
            default:
                return null;
        }
    }

    public static string SignOutFrench(string? reason) => reason switch
    {
        "Inactivity" => "Déconnecté par le jeu : inactivité (30 min sans action)",
        "AdminAction" => "Déconnecté par un administrateur",
        "ServerAction" => "Déconnecté par le serveur",
        _ => "Déconnecté du jeu",
    };

    public static string TeleportFrench(string? reason) => reason switch
    {
        "PlayerDied" => "Renvoyé au point de réapparition après la mort",
        "RuinCollapse" => "Déplacé par le serveur : ruine effondrée",
        "InteriorDeconstructed" => "Déplacé par le serveur : intérieur détruit",
        "TeleportItem" => "Téléporté par un objet",
        "PlayerHousingChangedLocation" or "PlayerHousingUnderMaintenance" or "PlayerHousingDeconstructed" => "Déplacé par le serveur : maison déplacée ou fermée",
        _ => "Déplacé par le serveur",
    };

    // Messages anglais du jeu (textes exacts du code serveur) → raison courte en français. Inconnu : texte d'origine.
    public static string TranslateMessage(string message)
    {
        var m = message.Trim();
        if (m.Length == 0)
        {
            return "Message vide du jeu";
        }
        var lower = m.ToLowerInvariant();
        foreach (var (key, french) in Known)
        {
            if (lower.Contains(key, StringComparison.Ordinal))
            {
                return french;
            }
        }
        return $"Message du jeu : « {m} »";
    }

    // Du plus précis au plus général : la première clé trouvée gagne.
    private static readonly (string Key, string French)[] Known =
    [
        ("not enough stamina", "Plus d'endurance"),
        ("too far", "Trop loin"),
        ("already depleted", "Ressource déjà épuisée"),
        ("already gathered all", "Déjà tout récolté ici"),
        ("inventory is full", "Inventaire plein"),
        ("inventory full", "Inventaire plein"),
        ("not enough space", "Inventaire plein"),
        ("no room", "Inventaire plein"),
        // v0.4.53 : « permission » et « swimming » avant « tool » (« no permission to use this tool » = permission).
        ("permission", "Pas la permission sur cette colonie"),
        ("while swimming", "Impossible en nageant"),
        ("tool", "Outil manquant ou trop faible"),
        ("knowledge", "Connaissance manquante"),
        ("empire", "Réservé à un empire"),
    ];
}

// Anti-répétition des bulles : le même message dans les 10 s n'ouvre pas de nouvelle bulle (il reste au journal).
// Les événements qui arrêtent le bot passent toujours.
public sealed class PlayerEventThrottle
{
    public static readonly TimeSpan Window = TimeSpan.FromSeconds(10);

    private readonly Dictionary<string, DateTime> _lastShown = new(StringComparer.Ordinal);

    public bool ShouldNotify(PlayerEvent ev, DateTime now)
    {
        if (ev.StopsBot)
        {
            return true;
        }
        if (_lastShown.TryGetValue(ev.French, out var last) && now - last < Window)
        {
            return false;
        }
        _lastShown[ev.French] = now;
        if (_lastShown.Count > 100)
        {
            foreach (var old in _lastShown.Where(p => now - p.Value >= Window).Select(p => p.Key).ToList())
            {
                _lastShown.Remove(old);
            }
        }
        return true;
    }
}

public enum PlayerEventKind
{
    Notification,
    SignedOut,
    Death,
    ServerTeleport,
}

// Un événement du personnage : texte d'origine (anglais ou nom de la raison), texte français, arrêt du bot ou non.
public sealed record PlayerEvent(PlayerEventKind Kind, string Raw, string French, bool StopsBot, string? Severity = null);
