using System.IO;
using System.Threading.Channels;
using BitcraftBot.Server;
using BitcraftBot.Server.World;

namespace BitcraftBot.App;

// Archive du chat en local (v0.4.16, D-068) : chaque message du chat vu par le bot (Local, Région, LFG, Trade)
// et les messages privés lus pendant la découverte (module global) vont dans une base SQLite
// « archive-chat\chat.db » à côté du .exe. L'écriture se fait sur un fil à part : la fenêtre n'attend jamais.
// v0.4.40 (D-091, demande de Julien du 29/11) : l'onglet CHAT est retiré ; l'archive continue à l'identique.
public partial class MainWindow
{

    // Un message de Julien attend 10 s avant d'être archivé : le temps de savoir si c'est une réponse du bot (@gpt).
    private static readonly TimeSpan OwnMessageDelay = TimeSpan.FromSeconds(10);

    private ChatArchive? _chatArchive;
    private readonly HashSet<string> _chatArchiveSeen = [];
    private readonly Channel<IReadOnlyList<ArchivedChatMessage>> _chatArchiveQueue =
        Channel.CreateUnbounded<IReadOnlyList<ArchivedChatMessage>>(new UnboundedChannelOptions { SingleReader = true });
    private RegionDiscovery? _chatArchiveDmsFrom;
    private long _chatArchiveCount;
    private int _chatArchiveAddedThisRun;

    private void InitChatArchive()
    {
        var folder = Path.Combine(AppContext.BaseDirectory, ChatArchive.FolderName);
        _ = Task.Run(() =>
        {
            try
            {
                var archive = ChatArchive.OpenFolder(folder);
                var count = archive.Count();
                Interlocked.Exchange(ref _chatArchiveCount, count);
                _chatArchive = archive;
                _log.Info("Chat", $"Archive du chat : {count} messages, fichier {archive.Location}.");
                _ = Task.Run(WriteChatArchiveAsync);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or Microsoft.Data.Sqlite.SqliteException or InvalidOperationException)
            {
                _log.Alerte("Chat", $"Archive du chat impossible à ouvrir ({folder}) : {ex.Message}. Le chat ne sera pas archivé.");
            }
        });
    }

    // Appelé toutes les 500 ms avec la lecture du serveur : repère les nouveaux messages et les envoie au fil d'écriture.
    private void ArchiveChat(ServerReader reader, PlayerSnapshot s)
    {
        if (_chatArchive is null)
        {
            return;
        }
        var batch = new List<ArchivedChatMessage>();
        if (reader.Discovery is { } d && !ReferenceEquals(d, _chatArchiveDmsFrom))
        {
            _chatArchiveDmsFrom = d;
            foreach (var dm in d.DirectMessages)
            {
                if (_chatArchiveSeen.Add($"{ChatArchive.KindPrivate}:{dm.EntityId}"))
                {
                    batch.Add(ChatArchive.From(dm));
                }
            }
        }
        if (reader.State == ReaderState.Connecte && s.EntityId is { } me)
        {
            var now = DateTimeOffset.UtcNow;
            var region = string.IsNullOrWhiteSpace(s.RegionName) ? null : s.RegionName;
            foreach (var m in reader.ChatMessages())
            {
                var key = $"{ChatArchive.KindChat}:{m.EntityId}";
                if (_chatArchiveSeen.Contains(key))
                {
                    continue;
                }
                var own = m.OwnerEntityId == me;
                if (own && now - m.SentAt < OwnMessageDelay)
                {
                    continue;
                }
                _chatArchiveSeen.Add(key);
                batch.Add(ChatArchive.From(m, region, own && _gptPicker is { } p && p.WrittenByBot(m)));
            }
        }
        if (batch.Count > 0)
        {
            _chatArchiveQueue.Writer.TryWrite(batch);
        }
    }

    // Fil d'écriture : un seul, hors de la fenêtre.
    private async Task WriteChatArchiveAsync()
    {
        await foreach (var batch in _chatArchiveQueue.Reader.ReadAllAsync())
        {
            if (_chatArchive is not { } archive)
            {
                return;
            }
            try
            {
                var added = archive.Add(batch);
                if (added > 0)
                {
                    Interlocked.Add(ref _chatArchiveCount, added);
                    var first = Interlocked.Add(ref _chatArchiveAddedThisRun, added) == added;
                    if (first)
                    {
                        _log.Info("Chat", $"Archive du chat : premiers messages enregistrés ({added}).");
                    }
                }
            }
            catch (Exception ex) when (ex is Microsoft.Data.Sqlite.SqliteException or InvalidOperationException or IOException)
            {
                _log.Alerte("Chat", $"Archive du chat : {batch.Count} message(s) pas enregistré(s) : {ex.Message}.");
            }
        }
    }

    private void CloseChatArchive()
    {
        _chatArchiveQueue.Writer.TryComplete();
        var archive = _chatArchive;
        _chatArchive = null;
        archive?.Dispose();
    }
}
