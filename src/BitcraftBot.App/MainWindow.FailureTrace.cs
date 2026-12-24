using BitcraftBot.Engine;

namespace BitcraftBot.App;

// 25/12 (préparation du premier essai réel) : une étape ratée laisse au journal l'état lu à cet instant (StepFailureTrace)
// et, au plus toutes les 30 s, une image de l'écran (images\analyse\…_analyse_etape-ratee_….png). Appelé sur le fil de la tâche :
// rien n'y attend l'écran, l'image est écrite à part.
public partial class MainWindow
{
    private DateTimeOffset? _lastFailureImage;

    private void OnStepFailed(string step, string reason)
    {
        var reading = _lastReading;
        var line = StepFailureTrace.Line(step, _serverReader?.Snapshot(), _cycle?.Keeper.Describe(),
            reading is null ? null : $"{reading.Screen} ({reading.Evidence})",
            reading is null ? null : DateTime.Now - _lastReadingAt,
            _windowsWithTitles.Select(w => w.French).ToList());
        _log.Info(EngineLog, line);
        var now = DateTimeOffset.Now;
        if (!StepFailureTrace.ImageDue(_lastFailureImage, now))
        {
            return;
        }
        _lastFailureImage = now;
        FireAndLog(Task.Run(async () =>
        {
            if (CaptureGameNow() is { } frame)
            {
                await SaveAnalysisAsync(frame, StepFailureTrace.ImageSubject, label: $"Image de l'étape ratée « {step} »");
            }
            else
            {
                _log.Detail(EngineLog, $"Image de l'étape ratée « {step} » impossible : jeu caché ou introuvable.");
            }
        }), "Image de l'étape ratée");
    }
}
