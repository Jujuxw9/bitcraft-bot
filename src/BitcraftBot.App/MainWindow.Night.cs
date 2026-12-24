using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using BitcraftBot.Engine;
using BitcraftBot.Server.World;

namespace BitcraftBot.App;

// Bilan du matin (22/12). Les règles et le texte sont dans Engine/NightReport.cs ; la fenêtre ne fait qu'afficher la carte
// et passer ce que le moteur ne voit pas (troncs au sol, relances, fermeture).
public partial class MainWindow
{
    private const string NightLog = "Bilan";

    private NightTracker? _night;
    // Hors de la fenêtre : une fenêtre figée n'arrête pas le signe de vie du bilan.
    private Timer? _nightTimer;

    private void InitNightReport(TaskRunner runner)
    {
        var folder = Path.GetDirectoryName(_log.FilePath) ?? AppContext.BaseDirectory;
        var night = new NightTracker(new NightReportFile(Path.Combine(AppContext.BaseDirectory, NightReportFile.FileName)),
            at => Path.Combine(folder, $"bilan_{at.ToLocalTime():yyyy-MM-dd_HH-mm-ss}.md"), text => _log.Alerte(NightLog, text))
        {
            DayOver = () => _dayOver,
            // Mêmes refus que F3 : session arrêtée, actions bloquées (sauf F7 / F8, que F3 lève lui-même).
            Go = () => !_safety.IsRunning ? NightGo.DemarrerPuisF3 : _actions.IsHalted && !IsOverlayHalt() ? NightGo.F7PuisF3 : NightGo.F3,
        };
        _night = night;
        night.Changed += () =>
        {
            try
            {
                Dispatcher.BeginInvoke(() => Step("bilan de la nuit", ShowNightReport));
            }
            catch (Exception)
            {
                // Fenêtre fermée.
            }
        };
        runner.Observer = night;
        _nightTimer = new Timer(_ => night.Tick(DateTimeOffset.Now, runner.Status), null, TimeSpan.FromSeconds(5), TimeSpan.FromSeconds(5));
        // Windows qui s'éteint ou redémarre (mise à jour) : levé avant la fermeture de la fenêtre.
        Application.Current.SessionEnding += (_, _) => night.Closing(NightTracker.WindowsStop, DateTimeOffset.Now);
        if (night.Report is { Seen: false } last)
        {
            _log.Info(NightLog, $"Dernier bilan ({NightText.Period(last)}) : {NightText.Explain(last).What} {string.Join(" ; ", NightText.Rows(last).Select(x => $"{x.Label} : {x.Value}"))}.");
        }
        ShowNightReport();
    }

    private void WatchGroundTrunks(PlayerSnapshot? snapshot)
    {
        if (_night is not { } night || snapshot is null)
        {
            return;
        }
        // Heure du dernier ajout au tas, ramenée à l'heure du PC (les minuteries sont à l'heure du serveur).
        var ahead = (_engineWorld?.ServerNow ?? DateTimeOffset.UtcNow) - DateTimeOffset.UtcNow;
        night.GroundTrunks(snapshot.GroundBags.Where(b => b.Owner == BagOwner.AMoi)
            .Select(b => (Bag: b.EntityId, Trunks: b.Stacks.Where(s => s.IsCargo || _taskKind == HarvestKind.Cueillette).Sum(s => s.Quantity), Dropped: b.PublicAt - OverflowWatch.Ownership - ahead))
            .Where(b => b.Trunks > 0).ToList(), DateTimeOffset.Now);
    }

    private void CloseNightReport()
    {
        _nightTimer?.Dispose();
        _nightTimer = null;
    }

    private void ShowNightReport()
    {
        if (_night?.Report is not { Seen: false } r)
        {
            NightCard.Visibility = Visibility.Collapsed;
            NightTabReport.Visibility = Visibility.Collapsed;
            return;
        }
        var end = NightText.Explain(r);
        ShowNightTabReport(r, end);
        NightCard.Visibility = Visibility.Visible;
        NightTitle.Text = $"BILAN DE LA NUIT   {NightText.Period(r)}";
        NightWhat.Text = end.What;
        NightWhat.Foreground = (Brush)FindResource(end.Good ? "Good" : "Bad");
        NightTodo.Text = $"À faire : {end.Todo}";
        // « VU » seulement une fois la nuit finie.
        NightSeenButton.IsEnabled = r is { EndedAt: not null, RestartPending: null };
        NightRows.Children.Clear();
        foreach (var (label, value) in NightText.Rows(r))
        {
            var cell = new StackPanel { Margin = new Thickness(0, 0, 28, 4), MaxWidth = 420 };
            cell.Children.Add(new TextBlock { Text = label, Style = (Style)FindResource("MutedText") });
            cell.Children.Add(new TextBlock { Text = value, FontSize = 15, FontWeight = FontWeights.SemiBold, TextWrapping = TextWrapping.Wrap });
            NightRows.Children.Add(cell);
        }
    }

    // 24/12 : le même bilan, en colonne, dans l'onglet Nuit (le bouton « VU » reste dans l'onglet Bot).
    private void ShowNightTabReport(NightReport r, NightText.Ending end)
    {
        NightTabReport.Visibility = Visibility.Visible;
        NightTabReportTitle.Text = $"DERNIÈRE NUIT   {NightText.Period(r)}";
        NightTabReportWhat.Text = end.What;
        NightTabReportWhat.Foreground = (Brush)FindResource(end.Good ? "Good" : "Bad");
        NightTabReportTodo.Text = $"À faire : {end.Todo}";
        NightTabReportRows.Children.Clear();
        foreach (var (label, value) in NightText.Rows(r))
        {
            var row = new DockPanel { Margin = new Thickness(0, 1, 0, 1) };
            var name = new TextBlock { Text = label, Style = (Style)FindResource("MutedText"), Width = 120 };
            DockPanel.SetDock(name, Dock.Left);
            row.Children.Add(name);
            row.Children.Add(new TextBlock { Text = value, FontWeight = FontWeights.SemiBold, TextWrapping = TextWrapping.Wrap });
            NightTabReportRows.Children.Add(row);
        }
    }

    private void NightSeenButton_Click(object sender, RoutedEventArgs e) => _night?.MarkSeen();

    private void NightFileButton_Click(object sender, RoutedEventArgs e)
    {
        if (_night?.Report?.MarkdownPath is not { } path || !File.Exists(path))
        {
            _log.Alerte(NightLog, "Bilan pas trouvé dans le dossier des journaux.");
            return;
        }
        try
        {
            Process.Start(new ProcessStartInfo(path) { UseShellExecute = true });
        }
        catch (System.ComponentModel.Win32Exception)
        {
            // Aucun programme pour les .md : le Bloc-notes.
            Process.Start(new ProcessStartInfo("notepad.exe", $"\"{path}\""));
        }
    }
}
