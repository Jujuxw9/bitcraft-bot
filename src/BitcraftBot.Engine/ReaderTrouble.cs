using BitcraftBot.Server;

namespace BitcraftBot.Engine;

// Santé du lecteur du serveur vue par le moteur. ServerReader.Trouble ne parle que d'un lecteur connecté ou tombé ;
// pour le moteur, un lecteur absent ou en connexion n'est pas sain non plus. Fonction pure.
public static class ReaderTrouble
{
    // state null : pas de lecteur. trouble : ServerReader.Trouble. null = sain.
    public static string? Describe(ReaderState? state, string? trouble) => state switch
    {
        ReaderState.Connecte => string.IsNullOrWhiteSpace(trouble) ? null : trouble,
        null or ReaderState.Deconnecte => "serveur pas connecté",
        ReaderState.Connexion => "connexion au serveur en cours",
        _ => string.IsNullOrWhiteSpace(trouble) ? "lecteur du serveur arrêté" : trouble,
    };
}
