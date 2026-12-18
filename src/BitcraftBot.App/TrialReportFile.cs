using System.IO;
using System.Text;
using BitcraftBot.Core.Logging;
using BitcraftBot.Engine;

namespace BitcraftBot.App;

// v0.5.8 (E-001, D-134) : rapport d'essai de chaque tâche, écrit à côté du journal de la session
// (journaux/vX.Y.Z/AAAA-MM-JJ/rapport_HH-mm-ss.md). Jamais dans Git : le dossier des journaux n'est pas suivi.
internal sealed class TrialReportFile(SessionLog log) : ITrialReportSink
{
    public void Write(string taskName, DateTimeOffset startedAt, string markdown)
    {
        var folder = Path.GetDirectoryName(log.FilePath) ?? AppContext.BaseDirectory;
        Directory.CreateDirectory(folder);
        var path = Path.Combine(folder, $"rapport_{startedAt.ToLocalTime():HH-mm-ss}.md");
        File.WriteAllText(path, markdown, new UTF8Encoding(false));
        log.Info("Moteur", $"Rapport d'essai écrit : {path}");
    }
}
