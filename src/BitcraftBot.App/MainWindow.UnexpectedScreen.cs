using System.IO;
using BitcraftBot.Perception.Capture;
using BitcraftBot.Perception.Screen;

namespace BitcraftBot.App;

// Image de tout écran non prévu (déconnexion, message du serveur, menu, mort, voile) vu pendant une tâche ou une attente
// de relance, pour comprendre le lendemain ce qui s'est passé. L'image reste sur ce PC (images/analyse, hors de Git).
public partial class MainWindow
{
    private const string UnexpectedSubject = "ecran-inconnu";
    // La mort ou la déconnexion arrêtent la tâche tout de suite : on regarde encore un peu après.
    private static readonly TimeSpan AfterWorkWatch = TimeSpan.FromSeconds(60);

    // Fil de l'écran seulement.
    private readonly UnexpectedScreenRule _unexpectedScreens = new();
    private DateTime _lastWorkAt = DateTime.MinValue;

    private void KeepUnexpectedScreen(Frame frame, ScreenReading reading, DateTime now, GameWindow game)
    {
        if (BotWorking || _restartPending)
        {
            _lastWorkAt = now;
        }
        if (!UnexpectedScreenRule.IsUnexpected(reading, mapExpected: now < _travelMapAllowedUntil, windowExpected: now < _depositWindowsAllowedUntil))
        {
            _unexpectedScreens.BackToNormal();
            return;
        }
        // Jeu au premier plan seulement : jamais l'image d'un programme de Julien posé dessus. Jeu tout juste lancé : fenêtre vide.
        if (now - _lastWorkAt > AfterWorkWatch || GameJustStarted() || ScreenSituations.Foreground()?.ProcessName != game.ProcessName
            || !_unexpectedScreens.ShouldKeep(now, reading.Screen, ScreenCatalog.Print(frame)))
        {
            return;
        }
        try
        {
            var folder = FindAnalysisFolder() ?? Path.Combine(AppContext.BaseDirectory, "captures");
            var path = Path.Combine(folder, AnalysisFileName(UnexpectedSubject, now));
            // Fil de la lecture de l'écran (pas celui de l'interface) : l'attente ici ne fige rien.
            FrameSaver.SavePngAsync(frame, path).GetAwaiter().GetResult();
            _log.Info("Écran", $"Écran imprévu pendant une tâche ({GameScreens.French(reading.Screen)}) : image gardée : {path}");
            var removed = FolderBudget.Prune(folder, AnalysisPattern(UnexpectedSubject), path);
            if (removed > 0)
            {
                _log.Detail(ImagesLog, $"{removed} ancienne(s) image(s) d'écran imprévu supprimée(s) (au plus {FolderBudget.MaxFiles} images, {FolderBudget.MaxBytes / (1024 * 1024)} Mo).");
            }
        }
        catch (Exception ex) when (ex is InvalidOperationException or ArgumentException or IOException or UnauthorizedAccessException)
        {
            _log.Detail("Écran", $"Image de l'écran imprévu impossible : {ex.Message}");
        }
    }
}
