namespace BitcraftBot.Perception.Capture;

// Plafond d'un groupe d'images en nombre ET en taille : les plus anciennes sont supprimées. Seuls les fichiers du modèle
// de nom donné sont touchés. Le dossier est relu à chaque appel (images rares).
public static class FolderBudget
{
    public const int MaxFiles = 400;
    public const long MaxBytes = 300L * 1024 * 1024;

    // Fichiers à supprimer, parmi une liste rangée du plus ancien au plus récent. keep n'est jamais supprimé.
    public static IReadOnlyList<string> Excess(IReadOnlyList<(string Path, long Size)> oldestFirst, string keep,
        int maxFiles = MaxFiles, long maxBytes = MaxBytes)
    {
        var count = oldestFirst.Count;
        var bytes = oldestFirst.Sum(f => f.Size);
        var excess = new List<string>();
        foreach (var (path, size) in oldestFirst)
        {
            if (count <= maxFiles && bytes <= maxBytes)
            {
                break;
            }
            if (string.Equals(path, keep, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }
            excess.Add(path);
            count--;
            bytes -= size;
        }
        return excess;
    }

    // Rend le nombre de fichiers supprimés.
    public static int Prune(string folder, string pattern, string keep, int maxFiles = MaxFiles, long maxBytes = MaxBytes)
    {
        var files = new DirectoryInfo(folder).EnumerateFiles(pattern)
            .OrderBy(f => f.LastWriteTimeUtc).ThenBy(f => f.Name, StringComparer.Ordinal)
            .Select(f => (f.FullName, f.Length)).ToList();
        var removed = 0;
        foreach (var path in Excess(files, Path.GetFullPath(keep), maxFiles, maxBytes))
        {
            try
            {
                File.Delete(path);
                removed++;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                // Fichier ouvert ailleurs : laissé, il sera repris à la prochaine image.
            }
        }
        return removed;
    }
}
