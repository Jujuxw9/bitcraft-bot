using System.IO;
using System.Windows;
using System.Windows.Threading;

namespace BitcraftBot.App;

// Filet global : toute erreur que personne n'a attrapée est écrite au journal de session (type, message, pile),
// et le bot passe en arrêt de sécurité (gestes arrêtés, touches relâchées). Sur le fil de l'interface, l'application
// reste ouverte ; sur un autre fil, Windows ferme le programme, mais la trace est écrite avant.
public partial class App : Application
{
    // Branché par la fenêtre principale dès que son journal existe.
    internal static Action<string, Exception>? UnexpectedError;

    // v0.5.9 (E-006) : un seul bot à la fois (relance du gardien et lancement à la main en même temps : jamais deux bots).
    private static Mutex? _single;

    protected override void OnStartup(StartupEventArgs e)
    {
        _single = new Mutex(true, @"Local\BitcraftBot-instance", out var alone);
        if (!alone)
        {
            MessageBox.Show("Le bot tourne déjà : un seul à la fois (jamais deux bots sur le même compte).", "Bot BitCraft",
                MessageBoxButton.OK, MessageBoxImage.Warning);
            // Sortie immédiate : aucune fenêtre créée, donc aucun signal de vie écrasé.
            Environment.Exit(0);
            return;
        }
        DispatcherUnhandledException += OnDispatcherError;
        AppDomain.CurrentDomain.UnhandledException += OnDomainError;
        TaskScheduler.UnobservedTaskException += OnUnobservedTask;
        base.OnStartup(e);
    }

    private void OnDispatcherError(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        Report("fil de l'interface", e.Exception);
        // Le programme reste ouvert : le bot est déjà en arrêt de sécurité.
        e.Handled = true;
    }

    private static void OnDomainError(object sender, UnhandledExceptionEventArgs e)
    {
        var ex = e.ExceptionObject as Exception ?? new InvalidOperationException($"Erreur inconnue : {e.ExceptionObject}");
        Report(e.IsTerminating ? "fil secondaire, le programme va se fermer" : "fil secondaire", ex);
    }

    private static void OnUnobservedTask(object? sender, UnobservedTaskExceptionEventArgs e)
    {
        Report("tâche non suivie", e.Exception);
        e.SetObserved();
    }

    private static void Report(string where, Exception ex)
    {
        try
        {
            if (UnexpectedError is { } sink)
            {
                sink(where, ex);
                return;
            }
        }
        catch (Exception)
        {
            // On écrit dans le fichier de secours ci-dessous.
        }
        try
        {
            // Pas encore (ou plus) de journal de session : fichier de secours à côté du programme.
            var folder = Path.Combine(AppContext.BaseDirectory, "journaux");
            Directory.CreateDirectory(folder);
            File.AppendAllText(Path.Combine(folder, "erreurs-hors-session.log"),
                $"{DateTime.Now:yyyy-MM-dd HH:mm:ss.fff} [ERREUR] [Filet] Erreur inattendue ({where}) : {ex}{Environment.NewLine}");
        }
        catch (Exception)
        {
            // Rien de plus possible.
        }
    }
}
