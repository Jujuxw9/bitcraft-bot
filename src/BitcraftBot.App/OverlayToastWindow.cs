using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using BitcraftBot.Core.Overlay;

namespace BitcraftBot.App;

// Bulles de notification (chantier overlay, étape 7) : jusqu'à 3, empilées (v0.4.44 : à droite sous la mini-carte),
// effacées seules après 4 s (la durée est gérée par OverlayToasts). Comme les autres fenêtres d'overlay :
// clics traversants, pas de clavier, hors des captures.
public sealed class OverlayToastWindow : Window
{
    private readonly StackPanel _stack = new() { Orientation = Orientation.Vertical };

    // Dernier contenu affiché : la vue n'est refaite que s'il change.
    private string? _signature;
    private OverlayScale _scale = OverlayScale.L;
    private OverlayPosition _menuPosition = OverlayPosition.Left;
    private (int X, int Y, int W, int H)? _area;

    public OverlayToastWindow()
    {
        OverlayNative.Prepare(this, "BitCraft Bot — notifications");
        Content = _stack;
        SizeChanged += (_, _) => Replace();
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        OverlayNative.Harden(this);
    }

    // Met à jour les bulles ; ne reconstruit rien si rien n'a changé.
    public void ShowToasts(IReadOnlyList<OverlayEvent> toasts, OverlayScale scale, double opacity, OverlayPosition menuPosition)
    {
        var moved = menuPosition != _menuPosition;
        _menuPosition = menuPosition;
        if (moved)
        {
            Replace();
        }
        var signature = string.Join("|", scale, opacity, menuPosition, string.Join(";", toasts.Select(t => $"{t.Kind}/{t.Text}")));
        if (signature == _signature)
        {
            return;
        }
        _signature = signature;
        _scale = scale;
        _stack.Children.Clear();
        foreach (var toast in toasts)
        {
            _stack.Children.Add(Bubble(toast, opacity));
        }
        Replace();
    }

    // Place les bulles sous la mini-carte (ou en haut à gauche si le menu est à droite), en pixels écran.
    public void Place(int areaX, int areaY, int areaWidth, int areaHeight)
    {
        if (_area == (areaX, areaY, areaWidth, areaHeight))
        {
            return;
        }
        _area = (areaX, areaY, areaWidth, areaHeight);
        Replace();
    }

    // v0.4.44 (Julien, 02/12 : « en plus petit et un peu plus stylé ») : barre de couleur à gauche, signe, titre court
    // en gras, détail dessous en plus petit ; largeur bornée, le texte passe à la ligne au lieu d'être coupé.
    private Border Bubble(OverlayEvent toast, double opacity)
    {
        var accent = toast.Kind switch
        {
            OverlayEventKind.Success => OverlayStyle.Active,
            OverlayEventKind.Alert => OverlayStyle.Alert,
            OverlayEventKind.Pause => OverlayStyle.Waiting,
            _ => OverlayStyle.Gold,
        };
        var (title, detail) = ToastText.Split(toast.Text);
        var texts = new StackPanel { Orientation = Orientation.Vertical, MaxWidth = Px(250) };
        var head = new StackPanel { Orientation = Orientation.Horizontal };
        head.Children.Add(Text(OverlayJournal.Mark(toast.Kind), 10.5, FontWeights.Bold, accent, new Thickness(0, 0, Px(6), 0)));
        var titleText = Text(title, 10.5, FontWeights.SemiBold, OverlayStyle.Text, new Thickness(0));
        titleText.TextWrapping = TextWrapping.Wrap;
        titleText.MaxWidth = Px(232);
        head.Children.Add(titleText);
        texts.Children.Add(head);
        if (detail is not null)
        {
            var detailText = Text(detail, 9.5, FontWeights.Normal, OverlayStyle.Off, new Thickness(Px(16), Px(1), 0, 0));
            detailText.TextWrapping = TextWrapping.Wrap;
            texts.Children.Add(detailText);
        }
        var bar = new Border { Width = Px(3), Background = accent, CornerRadius = new CornerRadius(Px(2)), Margin = new Thickness(0, 0, Px(8), 0) };
        var row = new DockPanel();
        DockPanel.SetDock(bar, Dock.Left);
        row.Children.Add(bar);
        row.Children.Add(texts);
        return new Border
        {
            Background = OverlayStyle.Frozen(OverlayTheme.Background, OverlayTheme.OpacityByte(Math.Min(1, opacity + 0.04))),
            BorderBrush = OverlayStyle.Frozen(OverlayTheme.Gold, 70),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(Px(7)),
            Padding = new Thickness(Px(6), Px(5), Px(10), Px(6)),
            Margin = new Thickness(0, 0, 0, Px(5)),
            HorizontalAlignment = _menuPosition == OverlayPosition.Right ? HorizontalAlignment.Left : HorizontalAlignment.Right,
            Child = row,
        };
    }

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
        var (x, y) = OverlayLayout.ToastOrigin(_menuPosition, topLeft.X, topLeft.Y, size.X, size.Y, ActualWidth);
        if (Math.Abs(Left - x) > 0.5) Left = x;
        if (Math.Abs(Top - y) > 0.5) Top = y;
    }

    private double Px(double value) => Math.Round(value * OverlayTheme.Factor(_scale));

    private TextBlock Text(string text, double baseSize, FontWeight weight, Brush color, Thickness margin) => new()
    {
        Text = text,
        FontSize = OverlayTheme.FontSize(baseSize, _scale),
        FontWeight = weight,
        FontFamily = OverlayStyle.Font,
        Foreground = color,
        Margin = margin,
        VerticalAlignment = VerticalAlignment.Center,
    };
}
