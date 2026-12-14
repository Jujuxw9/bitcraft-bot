using System.IO;
using System.Windows;
using System.Windows.Media.Imaging;
using BitcraftBot.Core.Overlay;
using BitcraftBot.Perception.Capture;
using BitcraftBot.Perception.Screen;

namespace BitcraftBot.App;

// v0.5.0 (D-116, Julien 12/12 : « si tu es sûr de ne pas les reconnaître, tu me dis, et moi je te dis dans quelle
// catégorie les mettre ») : file des écrans inconnus, classés par Julien dans PARAMÈTRES, puis reconnus par le bot.
// Tout reste sur ce PC, à côté du .exe : ecrans\a-classer (images) et ecrans\appris.json (empreintes).
public partial class MainWindow
{
    private const string LearnLog = "Écrans";
    private const int MaxQueuedScreens = 30;
    private static readonly TimeSpan UnknownToastInterval = TimeSpan.FromMinutes(10);

    private static readonly string ScreensFolder = Path.Combine(AppContext.BaseDirectory, "ecrans");
    private static readonly string QueueFolder = Path.Combine(ScreensFolder, "a-classer");
    private static readonly string LearnedPath = Path.Combine(ScreensFolder, "appris.json");

    private ScreenCatalog _screenCatalog = new();

    // Empreintes déjà en file (fil de l'écran seulement) : la même vue n'est demandée qu'une fois.
    private readonly List<byte[]> _queuedPrints = [];
    private byte[]? _unknownCandidate;
    private DateTime _unknownToastAt = DateTime.MinValue;

    // Page de la barre d'action affichée (0 à 3), lue à l'écran ; null tant qu'elle n'est pas sûre.
    private int? _barPage;

    private ScreenCatalog LoadScreenCatalog()
    {
        try
        {
            _screenCatalog = ScreenCatalog.Load(LearnedPath);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Text.Json.JsonException or FormatException)
        {
            _log.Alerte(LearnLog, $"Écrans appris illisibles ({ex.Message}) : le bot repart sans eux, le fichier n'est pas effacé.");
        }
        return _screenCatalog;
    }

    // La page reste connue quand une fenêtre cache la barre ; elle est oubliée quand on quitte le jeu.
    private void ReadBarPage(ScreenReading reading, Frame frame)
    {
        if (reading.Screen == GameScreen.EnJeu)
        {
            _barPage = HudMarks.ActionBarPage(frame);
        }
        else if (reading.Screen is GameScreen.Accueil or GameScreen.Connexion or GameScreen.Chargement)
        {
            _barPage = null;
        }
    }

    // Fil de l'écran : un écran inconnu vu deux fois de suite (donc pas un fondu) et différent de ceux en file.
    private void QueueUnknownScreen(Frame frame, DateTime now)
    {
        var print = ScreenCatalog.Print(frame);
        var stable = _unknownCandidate is { } c && ScreenCatalog.Similarity(c, print) >= ScreenCatalog.SameImage;
        _unknownCandidate = print;
        if (!stable || _queuedPrints.Any(p => ScreenCatalog.Similarity(p, print) >= ScreenCatalog.SameImage))
        {
            return;
        }
        _queuedPrints.Add(print);
        if (QueuedFiles().Count >= MaxQueuedScreens)
        {
            return;
        }
        var path = Path.Combine(QueueFolder, $"{now:yyyyMMdd_HHmmss}.png");
        FrameSaver.SavePngAsync(frame, path).GetAwaiter().GetResult();
        _log.Info(LearnLog, $"Écran inconnu gardé, à classer dans PARAMÈTRES : {path}");
        Dispatcher.BeginInvoke(() =>
        {
            ShowScreenQueue();
            if (now - _unknownToastAt >= UnknownToastInterval)
            {
                _unknownToastAt = now;
                NotifyOverlay(OverlayEventKind.Info, "Écran inconnu : à classer dans PARAMÈTRES");
            }
        });
    }

    private static List<string> QueuedFiles() =>
        Directory.Exists(QueueFolder) ? [.. Directory.GetFiles(QueueFolder, "*.png").OrderBy(f => f, StringComparer.Ordinal)] : [];

    private void InitScreenLearning()
    {
        ScreenCategoryBox.ItemsSource = ScreenCatalog.Categories;
        _log.Info(LearnLog, $"{_screenCatalog.Count} écran(s) déjà classé(s), {QueuedFiles().Count} à classer.");
        ShowScreenQueue();
    }

    private void ShowScreenQueue()
    {
        var files = QueuedFiles();
        ScreenQueueTitle.Text = files.Count == 0 ? "ÉCRANS À CLASSER" : $"ÉCRANS À CLASSER ({files.Count})";
        ScreenQueueInfo.Text = files.Count == 0
            ? $"Rien à classer. {_screenCatalog.Count} écran(s) appris."
            : "Le bot ne reconnaît pas cette image. Qu'est-ce que c'est ?";
        ScreenQueuePanel.Visibility = files.Count == 0 ? Visibility.Collapsed : Visibility.Visible;
        ScreenQueueImage.Source = null;
        if (files.Count == 0)
        {
            return;
        }
        try
        {
            // Image chargée en mémoire (réduite) : le fichier reste libre pour être déplacé ou supprimé.
            var image = new BitmapImage();
            image.BeginInit();
            image.CacheOption = BitmapCacheOption.OnLoad;
            image.CreateOptions = BitmapCreateOptions.IgnoreImageCache;
            image.DecodePixelWidth = 960;
            image.UriSource = new Uri(files[0]);
            image.EndInit();
            ScreenQueueImage.Source = image;
        }
        catch (Exception ex) when (ex is IOException or NotSupportedException or UnauthorizedAccessException)
        {
            _log.Alerte(LearnLog, $"Image illisible ({Path.GetFileName(files[0])}) : {ex.Message}");
        }
    }

    private async void ScreenClassifyButton_Click(object sender, RoutedEventArgs e) => await GuardAsync("Classer un écran", ClassifyScreenAsync);

    private async Task ClassifyScreenAsync()
    {
        var category = ScreenOtherBox.Text.Trim() is { Length: > 0 } other ? other : ScreenCategoryBox.SelectedItem as string ?? "";
        if (category.Length == 0 || QueuedFiles().FirstOrDefault() is not { } file)
        {
            ScreenQueueInfo.Text = "Choisissez d'abord une catégorie, ou écrivez la vôtre.";
            return;
        }
        ScreenClassifyButton.IsEnabled = false;
        try
        {
            var frame = await FrameLoader.LoadAsync(file);
            _screenCatalog.Learn(category, ScreenCatalog.Print(frame), DateTime.Now);
            _screenCatalog.Save(LearnedPath);
            File.Delete(file);
            _log.Info(LearnLog, $"Appris : « {category} » ({_screenCatalog.Count} écran(s) en tout).");
            ScreenOtherBox.Text = "";
            FireAndLog(SkipQueuedLikeAsync(category), "Retrait des écrans semblables");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException or ArgumentException)
        {
            _log.Erreur(LearnLog, $"Écran pas appris : {ex.Message}");
        }
        finally
        {
            ScreenClassifyButton.IsEnabled = true;
            ShowScreenQueue();
        }
    }

    // Les images en file que le bot reconnaît maintenant ne sont plus demandées.
    private async Task SkipQueuedLikeAsync(string category)
    {
        var skipped = 0;
        foreach (var file in QueuedFiles())
        {
            try
            {
                if (_screenCatalog.Recognize(ScreenCatalog.Print(await FrameLoader.LoadAsync(file))) is not null)
                {
                    File.Delete(file);
                    skipped++;
                }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException or ArgumentException)
            {
                _log.Detail(LearnLog, $"Image ignorée ({Path.GetFileName(file)}) : {ex.Message}");
            }
        }
        if (skipped > 0)
        {
            _log.Info(LearnLog, $"{skipped} image(s) semblable(s) retirée(s) de la file après « {category} ».");
            ShowScreenQueue();
        }
    }

    private void ScreenDiscardButton_Click(object sender, RoutedEventArgs e)
    {
        if (QueuedFiles().FirstOrDefault() is { } file)
        {
            File.Delete(file);
            _log.Info(LearnLog, $"Image retirée sans être classée : {Path.GetFileName(file)}");
        }
        ShowScreenQueue();
    }
}
