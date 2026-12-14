using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using BitcraftBot.Core.Overlay;

namespace BitcraftBot.App;

// v0.5.7 (D-133) : overlay au plus simple. Un seul panneau fixe de 6 lignes de texte, fond sombre uni, une police ;
// la première ligne (état du moteur) en couleur. Le texte vient de OverlayPanel (fonction pure, BitcraftBot.Engine).
// Ce n'est pas une modification du jeu : une fenêtre à part, au-dessus, qui laisse passer les clics, ne prend jamais
// le clavier et n'apparaît pas dans les captures (OverlayNative). Taille, côté et opacité viennent des réglages.
public sealed class OverlayWindow : Window
{
    private const int LineCount = 6;

    private readonly Border _panel = new();
    private readonly TextBlock[] _lines = new TextBlock[LineCount];

    private OverlayScale _scale = OverlayScale.L;
    private double _opacity = OverlayTheme.DefaultOpacity;
    private OverlayPosition _position = OverlayPosition.Left;
    private (int X, int Y, int W, int H)? _area;

    public OverlayWindow()
    {
        OverlayNative.Prepare(this, "BitCraft Bot — overlay");
        var stack = new StackPanel();
        for (var i = 0; i < LineCount; i++)
        {
            _lines[i] = new TextBlock
            {
                FontFamily = OverlayStyle.PanelFont,
                Foreground = OverlayStyle.Text,
                TextWrapping = TextWrapping.NoWrap,
            };
            stack.Children.Add(_lines[i]);
        }
        _lines[0].FontWeight = FontWeights.Bold;
        _panel.Child = stack;
        Content = _panel;
        ApplyStyle();
        SizeChanged += (_, _) => Replace();
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        OverlayNative.Harden(this);
    }

    // Taille, côté et opacité choisis dans OPTIONS ; la vue n'est refaite que si une valeur change.
    public void SetStyle(OverlayScale scale, double opacity, OverlayPosition position)
    {
        opacity = OverlayTheme.ClampOpacity(opacity);
        var moved = position != _position;
        _position = position;
        if (scale != _scale || Math.Abs(opacity - _opacity) >= 0.001)
        {
            _scale = scale;
            _opacity = opacity;
            ApplyStyle();
        }
        if (moved)
        {
            Replace();
        }
    }

    // Les 6 lignes ; la première dans la couleur de l'état.
    public void ShowLines(IReadOnlyList<string> lines, Brush stateBrush)
    {
        for (var i = 0; i < LineCount; i++)
        {
            var text = i < lines.Count ? lines[i] : "";
            if (_lines[i].Text != text)
            {
                _lines[i].Text = text;
            }
        }
        if (!ReferenceEquals(_lines[0].Foreground, stateBrush))
        {
            _lines[0].Foreground = stateBrush;
        }
    }

    // Zone du jeu en pixels écran.
    public void Place(int areaX, int areaY, int areaWidth, int areaHeight)
    {
        if (_area == (areaX, areaY, areaWidth, areaHeight))
        {
            return;
        }
        _area = (areaX, areaY, areaWidth, areaHeight);
        Replace();
    }

    private void ApplyStyle()
    {
        var f = OverlayTheme.Factor(_scale);
        _panel.Background = OverlayStyle.Frozen(OverlayTheme.Background, OverlayTheme.OpacityByte(_opacity));
        _panel.Padding = new Thickness(Math.Round(10 * f), Math.Round(6 * f), Math.Round(10 * f), Math.Round(6 * f));
        foreach (var line in _lines)
        {
            line.FontSize = OverlayTheme.FontSize(8.5, _scale);
        }
    }

    // Même place que l'ancien menu : côté choisi, centré en hauteur entre la mini-carte et la barre d'action.
    private void Replace()
    {
        if (_area is not { } a)
        {
            return;
        }
        var source = PresentationSource.FromVisual(this);
        var toDip = source?.CompositionTarget?.TransformFromDevice ?? Matrix.Identity;
        var topLeft = toDip.Transform(new Point(a.X, a.Y));
        var size = toDip.Transform(new Point(a.W, a.H));
        var (x, y) = OverlayLayout.PanelOrigin(_position, topLeft.X, topLeft.Y, size.X, size.Y, ActualWidth, ActualHeight);
        if (Math.Abs(Left - x) > 0.5) Left = x;
        if (Math.Abs(Top - y) > 0.5) Top = y;
    }
}
