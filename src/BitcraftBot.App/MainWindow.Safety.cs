using System.IO;
using BitcraftBot.Core.Logging;
using BitcraftBot.Core.Overlay;
using BitcraftBot.Input.Actions;
using BitcraftBot.Perception.Capture;
using Frame = BitcraftBot.Perception.Capture.Frame;

namespace BitcraftBot.App;

// Tenue de nuit (bot sans personne devant) : aucune erreur ne tue le bot sans trace, aucune touche ne reste enfoncée,
// Windows ne s'endort pas pendant une session, les images gardées ne s'accumulent pas sans fin.
public partial class MainWindow
{
    private const string NetLog = "Filet";
    private const string ImagesLog = "Images";

    // Une ligne par sorte d'erreur (lieu + type) et par minute : jamais d'inondation du journal.
    private readonly ErrorThrottle _errorThrottle = new();

    // Au plus 300 images par groupe (dossier + sorte d'image), les plus anciennes supprimées.
    private static readonly ImageFolderCap ImageCap = new(300);

    // Filet global (App.xaml.cs) : erreur que personne n'a attrapée. Journal (type, message, pile), puis arrêt de sécurité.
    // Appelable depuis n'importe quel fil ; ne lève jamais.
    private void OnUnexpectedError(string where, Exception ex)
    {
        WriteThrottled(NetLog, where, ex, $"Erreur inattendue ({where})");
        SafetyStop($"erreur inattendue ({where}, {ex.GetType().Name})");
    }

    // Arrêt de sécurité : plus aucun geste (capacités comprises) et relâchement de tout ce que le bot tient.
    private void SafetyStop(string reason)
    {
        var first = false;
        try
        {
            if (_actions is { } actions)
            {
                first = !actions.IsSafetyHalt;
                actions.Halt(reason, HaltKind.Securite);
                actions.ReleaseAll(reason);
            }
        }
        catch (Exception)
        {
            // Le filet ne doit jamais lever lui-même.
        }
        if (first)
        {
            try
            {
                Dispatcher.BeginInvoke(() =>
                {
                    try
                    {
                        NotifyOverlay(OverlayEventKind.Alert, "Erreur inattendue : bot arrêté (voir le journal)");
                    }
                    catch (Exception)
                    {
                        // Overlay indisponible : le journal suffit.
                    }
                });
            }
            catch (Exception)
            {
                // Fenêtre déjà fermée.
            }
        }
    }

    // Écrit une erreur au journal, sans inonder. Ne lève jamais (journal fermé à la fin du programme, par exemple).
    private void WriteThrottled(string category, string where, Exception ex, string title)
    {
        try
        {
            if (_errorThrottle.ShouldLog($"{category}|{where}|{ex.GetType().FullName}", DateTime.Now, out var hidden))
            {
                var repeats = hidden > 0 ? $" (même erreur {hidden} fois de plus depuis la ligne précédente)" : "";
                _log?.Erreur(category, $"{title}{repeats} : {ex}");
            }
        }
        catch (Exception)
        {
            // Journal indisponible : rien de plus à faire.
        }
    }

    // Tâche lancée sans attendre (« _ = XAsync() ») : son erreur était perdue. Elle est maintenant journalisée avec le nom
    // de la tâche, et reset (sur le fil de l'interface) remet l'état de la tâche d'aplomb quand c'est utile.
    private void FireAndLog(Task task, string name, Action? reset = null)
    {
        task.ContinueWith(t =>
        {
            var error = t.Exception!;
            var ex = error.InnerExceptions.Count == 1 ? error.InnerExceptions[0] : error;
            WriteThrottled("Tâches", name, ex, $"Tâche « {name} » arrêtée par une erreur inattendue");
            if (reset is null)
            {
                return;
            }
            try
            {
                Dispatcher.BeginInvoke(() =>
                {
                    try
                    {
                        reset();
                    }
                    catch (Exception again)
                    {
                        WriteThrottled("Tâches", name + " (remise en état)", again, $"Tâche « {name} » : remise en état impossible");
                    }
                });
            }
            catch (Exception)
            {
                // Fenêtre déjà fermée.
            }
        }, CancellationToken.None, TaskContinuationOptions.OnlyOnFaulted | TaskContinuationOptions.ExecuteSynchronously, TaskScheduler.Default);
    }

    // Corps d'un « async void » (bouton, événement) : toute erreur est journalisée au lieu de remonter au filet global.
    private async Task GuardAsync(string name, Func<Task> body)
    {
        try
        {
            await body();
        }
        catch (Exception ex)
        {
            WriteThrottled("Tâches", name, ex, $"« {name} » arrêté par une erreur inattendue");
        }
    }

    // Un interrupteur (repas, reprise, capacités) ne lève plus un arrêt : seul un geste explicite le fait.
    private void NoteStillHalted(string category)
    {
        if (_actions.IsHalted)
        {
            _log.Info(category, $"Le bot reste bloqué ({_actions.HaltReason}) : l'interrupteur ne lève pas l'arrêt. "
                                + "Pour reprendre : F7 dans le jeu, ou « Arrêter » puis « Démarrer ».");
        }
    }

    // Veille et écran : tenus allumés pendant une session du bot, rendus à Windows à l'arrêt et à la fermeture.
    private void KeepSystemAwake(bool on)
    {
        if (SystemAwake.IsOn == on)
        {
            return;
        }
        if (SystemAwake.Set(on))
        {
            _log.Info("Système", on
                ? "Veille de Windows et extinction de l'écran empêchées pendant la session (le verrouillage manuel reste possible)."
                : "Veille de Windows et extinction de l'écran de nouveau permises.");
        }
        else
        {
            _log.Alerte("Système", on
                ? "Windows refuse d'empêcher la veille : le PC peut s'endormir pendant la session."
                : "Windows refuse de rendre la veille normale.");
        }
    }

    // Image d'analyse automatique : nom daté, et plafond de son groupe appliqué (les plus anciennes supprimées).
    private async Task<string> SaveCappedPngAsync(Frame frame, string folder, string fileName, string pattern)
    {
        var path = Path.Combine(folder, fileName);
        await FrameSaver.SavePngAsync(frame, path);
        var removed = ImageCap.Added(path, pattern);
        if (removed.Count > 0)
        {
            _log.Detail(ImagesLog, $"{removed.Count} ancienne(s) image(s) « {pattern} » supprimée(s) dans {folder} (au plus {ImageCap.Max} gardées).");
        }
        return path;
    }

    // « 20261214_analyse_premier-coup_031522.png » et son groupe « *_analyse_premier-coup_*.png ».
    private static string AnalysisFileName(string subject, DateTime? at = null)
    {
        var time = at ?? DateTime.Now;
        return $"{time:yyyyMMdd}_analyse_{subject}_{time:HHmmss}.png";
    }

    private static string AnalysisPattern(string subject) => $"*_analyse_{subject}_*.png";
}
