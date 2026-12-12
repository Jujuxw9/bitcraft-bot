using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using BitcraftBot.Server.Aim;

namespace BitcraftBot.App;

// v0.5.0 (D-116, étape 2) : points calculés sur les troncs, dessinés par-dessus le jeu quelques secondes après W.
// Fenêtre à part, comme l'overlay : les clics passent au travers, elle n'est pas dans les captures.
public sealed class TreePointsWindow : Window
{
    private readonly Canvas _canvas = new();

    public TreePointsWindow()
    {
        OverlayNative.Prepare(this, "BitCraft Bot — points sur les arbres");
        SizeToContent = SizeToContent.Manual;
        Content = _canvas;
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        OverlayNative.Harden(this);
    }

    // x, y, width, height : zone du jeu en pixels physiques.
    public void ShowPoints(int x, int y, int width, int height, IReadOnlyList<TreePoint> points)
    {
        if (!IsVisible)
        {
            Show();
        }
        var scale = VisualTreeHelper.GetDpi(this);
        Left = x / scale.DpiScaleX;
        Top = y / scale.DpiScaleY;
        Width = width / scale.DpiScaleX;
        Height = height / scale.DpiScaleY;
        _canvas.Children.Clear();
        foreach (var p in points)
        {
            var color = p.CanAim ? Color.FromRgb(255, 70, 220) : Color.FromRgb(160, 160, 160);
            var brush = new SolidColorBrush(color);
            double px = p.X / scale.DpiScaleX, py = p.Y / scale.DpiScaleY, half = Math.Max(4, p.HalfWidth / scale.DpiScaleX);
            // Trait = largeur prévue du tronc ; point = endroit où la souris irait.
            _canvas.Children.Add(new Line { X1 = px - half, X2 = px + half, Y1 = py, Y2 = py, Stroke = brush, StrokeThickness = 2 });
            var dot = new Ellipse { Width = 12, Height = 12, Fill = brush, Stroke = Brushes.White, StrokeThickness = 2 };
            Canvas.SetLeft(dot, px - 6);
            Canvas.SetTop(dot, py - 6);
            _canvas.Children.Add(dot);
            var label = new TextBlock
            {
                Text = $"{p.Tree.Name.Replace(" Tree", "", StringComparison.Ordinal)} · {p.Tree.ScreenDistance:0.0}",
                Foreground = Brushes.White,
                Background = new SolidColorBrush(Color.FromArgb(170, 0, 0, 0)),
                FontSize = 12,
                Padding = new Thickness(4, 1, 4, 1),
            };
            Canvas.SetLeft(label, px + 10);
            Canvas.SetTop(label, py - 20);
            _canvas.Children.Add(label);
        }
    }
}
