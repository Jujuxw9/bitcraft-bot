namespace BitcraftBot.Server.Protocol;

// Remise d'un message reçu à ses abonnés, sans jamais laisser une erreur de traitement tuer la boucle de réception.
// Une erreur sur UN message est comptée et signalée, puis la lecture continue. Trop d'erreurs de suite : lecture en panne.
public sealed class MessageDispatch
{
    // Au-delà de ce nombre d'erreurs de suite, les données lues ne sont plus fiables : la lecture s'arrête.
    public const int MaxConsecutiveErrors = 5;

    private int _errors;
    private int _consecutive;

    // Erreurs de traitement depuis l'ouverture de la liaison.
    public int Errors => Volatile.Read(ref _errors);

    public int Consecutive => Volatile.Read(ref _consecutive);

    // Erreur de traitement d'un message : l'exception et le nombre d'erreurs de suite.
    public event Action<Exception, int>? Failed;

    // false : seuil atteint, la boucle doit s'arrêter.
    public bool Deliver(Action<string>? handler, string message)
    {
        try
        {
            handler?.Invoke(message);
            Volatile.Write(ref _consecutive, 0);
            return true;
        }
        catch (Exception ex)
        {
            Interlocked.Increment(ref _errors);
            var consecutive = Interlocked.Increment(ref _consecutive);
            try
            {
                Failed?.Invoke(ex, consecutive);
            }
            catch (Exception)
            {
                // Le signalement ne doit jamais arrêter la lecture.
            }
            return consecutive < MaxConsecutiveErrors;
        }
    }

    // Texte pour le journal : type et message de l'exception, jamais le contenu du message reçu.
    public static string Describe(Exception ex) => $"{ex.GetType().Name} : {ex.Message}";
}
