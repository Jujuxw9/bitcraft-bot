using System.Text.Json;
using BitcraftBot.Server.Protocol;

namespace BitcraftBot.Server.World;

// Chat du jeu, lu sur le serveur (lecture seule) pour l'archive locale (v0.4.16). Le bot n'écrit jamais dans le chat :
// les réponses « @GPT » ont été retirées en v0.5.2 (D-118).

// Canaux du chat (code serveur, enum ChatChannel). Seuls Local, Région, Recherche de groupe et Commerce acceptent les joueurs.
public enum ChatChannel
{
    Systeme = 0,
    Local = 2,
    Region = 3, // « General » dans le jeu
    RechercheGroupe = 7, // « Looking For Group »
    Commerce = 8, // « Trade »
}

// Un message du chat (table chat_message_state du module de région, publique).
public sealed record ChatMessage(ulong EntityId, ulong OwnerEntityId, string Username, string Language, int Channel, string Text,
    DateTimeOffset SentAt);

// Canaux lus (ceux où les joueurs écrivent).
public static class ChatChannels
{
    public static IReadOnlyList<ChatChannel> Read { get; } =
        [ChatChannel.Local, ChatChannel.Region, ChatChannel.RechercheGroupe, ChatChannel.Commerce];

    public static string Name(int channel) => (ChatChannel)channel switch
    {
        ChatChannel.Local => "Local",
        ChatChannel.Region => "Région",
        ChatChannel.RechercheGroupe => "Looking For Group",
        ChatChannel.Commerce => "Trade",
        _ => $"canal {channel}",
    };
}

public static class ChatMessages
{
    // Seulement les messages récents : le serveur garde 2 jours de chat, inutile de tout recevoir.
    public static string QuerySince(ChatChannel channel, long unixSeconds) =>
        $"SELECT * FROM chat_message_state WHERE channel_id = {(int)channel} AND timestamp > {unixSeconds.ToString(System.Globalization.CultureInfo.InvariantCulture)}";

    // v0.4.7 : une requête simple par canal (pas de « OR », plus sûr pour le serveur).
    public static IReadOnlyList<string> RecentQueries(long unixSeconds) =>
        ChatChannels.Read.Select(c => QuerySince(c, unixSeconds)).ToList();

    public static IReadOnlyList<ChatMessage> Read(TableCache cache)
    {
        var result = new List<ChatMessage>();
        foreach (var row in cache.Rows("chat_message_state"))
        {
            if (Parse(row) is { } m)
            {
                result.Add(m);
            }
        }
        return result.OrderBy(m => m.SentAt).ThenBy(m => m.EntityId).ToList();
    }

    public static ChatMessage? Parse(Row row)
    {
        if (row.U64("entity_id") is not { } id || row.U64("owner_entity_id") is not { } owner
            || row.I32("channel_id") is not { } channel || row.I64("timestamp") is not { } ts)
        {
            return null;
        }
        var text = Text(row, "text") ?? "";
        var (language, name) = SplitUsername(Text(row, "username") ?? "");
        return new ChatMessage(id, owner, name, language, channel, text, DateTimeOffset.FromUnixTimeSeconds(ts));
    }

    // Le serveur range le pseudo sous la forme « fr/Pseudo » (code de langue, barre, pseudo).
    public static (string Language, string Name) SplitUsername(string raw)
    {
        var slash = raw.IndexOf('/');
        return slash is > 0 and <= 8 ? (raw[..slash], raw[(slash + 1)..]) : ("", raw);
    }

    private static string? Text(Row row, string column) =>
        row.Get(column) is { ValueKind: JsonValueKind.String } v ? v.GetString() : null;
}
