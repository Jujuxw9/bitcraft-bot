namespace BitcraftBot.Perception.Capture;

// Plafond d'images gardées par le bot : pour chaque groupe (dossier + modèle de nom, ex. « *_analyse_premier-coup_*.png »),
// au plus Max fichiers ; au-delà, les plus anciens sont supprimés. Le dossier n'est lu qu'une fois par groupe
// (à la première image), ensuite la liste est tenue en mémoire. Seuls les fichiers du groupe sont touchés :
// jamais les captures faites à la main ni les autres images du dossier. Sûr entre plusieurs fils.
public sealed class ImageFolderCap
{
    private readonly object _lock = new();
    private readonly Dictionary<string, Group> _groups = new(StringComparer.OrdinalIgnoreCase);
    private readonly Action<string> _delete;
    private readonly Func<string, string, IEnumerable<string>> _list;

    private sealed class Group
    {
        public readonly LinkedList<string> Order = new();
        public readonly HashSet<string> Known = new(StringComparer.OrdinalIgnoreCase);
    }

    public ImageFolderCap(int max = 300, Action<string>? delete = null, Func<string, string, IEnumerable<string>>? list = null)
    {
        Max = Math.Max(1, max);
        _delete = delete ?? File.Delete;
        _list = list ?? ListOldestFirst;
    }

    public int Max { get; }

    // À appeler juste après l'écriture d'une image. Rend la liste des fichiers supprimés (les plus anciens du groupe).
    public IReadOnlyList<string> Added(string path, string pattern)
    {
        var folder = Path.GetDirectoryName(Path.GetFullPath(path)) ?? "";
        var key = folder + "|" + pattern;
        var removed = new List<string>();
        lock (_lock)
        {
            if (!_groups.TryGetValue(key, out var group))
            {
                group = new Group();
                _groups[key] = group;
                foreach (var file in _list(folder, pattern))
                {
                    if (group.Known.Add(Path.GetFullPath(file)))
                    {
                        group.Order.AddLast(Path.GetFullPath(file));
                    }
                }
            }
            var full = Path.GetFullPath(path);
            if (group.Known.Add(full))
            {
                group.Order.AddLast(full);
            }
            while (group.Order.Count > Max && group.Order.First is { } oldest)
            {
                group.Order.RemoveFirst();
                group.Known.Remove(oldest.Value);
                if (string.Equals(oldest.Value, full, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }
                try
                {
                    _delete(oldest.Value);
                    removed.Add(oldest.Value);
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                {
                    // Fichier ouvert ailleurs ou protégé : laissé tel quel, il ne compte plus dans le groupe.
                }
            }
        }
        return removed;
    }

    private static IEnumerable<string> ListOldestFirst(string folder, string pattern)
    {
        if (!Directory.Exists(folder))
        {
            return [];
        }
        try
        {
            return new DirectoryInfo(folder).EnumerateFiles(pattern)
                .OrderBy(f => f.LastWriteTimeUtc).ThenBy(f => f.Name, StringComparer.Ordinal)
                .Select(f => f.FullName).ToList();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return [];
        }
    }
}
