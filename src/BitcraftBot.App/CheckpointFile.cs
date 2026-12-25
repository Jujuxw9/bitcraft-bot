using System.IO;
using System.Text;
using BitcraftBot.Engine;

namespace BitcraftBot.App;

// v0.5.9 (E-003) : point de reprise rangé à côté du bot (comme les réglages), en JSON lisible. Écriture sûre : fichier
// temporaire puis remplacement, un plantage pendant l'écriture laisse l'ancien point intact. Ni jeton, ni e-mail dedans.
internal sealed class CheckpointFile(string path) : ICheckpointStore
{
    public const string FileName = "point-de-reprise.json";

    public static string DefaultPath => Path.Combine(AppContext.BaseDirectory, FileName);

    public TaskCheckpoint? Load() =>
        File.Exists(path) ? CheckpointJson.Read(File.ReadAllText(path, Encoding.UTF8)) : null;

    public void Save(TaskCheckpoint checkpoint)
    {
        var temp = path + ".tmp";
        try
        {
            File.WriteAllText(temp, CheckpointJson.Write(checkpoint), new UTF8Encoding(false));
            File.Move(temp, path, overwrite: true);
        }
        catch
        {
            // Pas de fichier temporaire orphelin ; l'erreur remonte (notée au journal par le moteur).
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

    public void Clear()
    {
        if (File.Exists(path))
        {
            File.Delete(path);
        }
    }
}
