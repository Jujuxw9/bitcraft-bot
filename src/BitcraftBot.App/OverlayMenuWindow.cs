using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using BitcraftBot.Core.Overlay;

namespace BitcraftBot.App;

// Panneau vertical du menu F1 (chantier overlay, étape 3) : titre, fil d'Ariane, lignes avec icône et valeur à droite,
// ligne choisie en or, barre des touches en pastilles. Placé à gauche, au centre ou à droite, à l'échelle choisie.
// Comme la pastille, la fenêtre laisse passer les clics, ne prend pas le clavier et reste hors des captures.
public sealed class OverlayMenuWindow : Window
{
    private readonly Border _panel = new();
    private readonly StackPanel _content = new();

    // Marge (DIP) autour du panneau pour l'ombre ; le placement la déduit pour que le panneau lui-même soit bien placé.
    private const double ShadowMargin = 14;

    // Dernier contenu affiché : la vue n'est refaite que s'il change (pas de dessin inutile toutes les 500 ms).
    private string? _signature;

    private OverlayScale _scale = OverlayScale.L;
    private OverlayPosition _position = OverlayPosition.Left;
    private (int X, int Y, int W, int H)? _area;

    public OverlayMenuWindow()
    {
        OverlayNative.Prepare(this, "BitCraft Bot — menu");
        _panel.CornerRadius = new CornerRadius(OverlayTheme.CornerRadius);
        _panel.BorderThickness = new Thickness(1);
        _panel.BorderBrush = OverlayStyle.Frozen(OverlayTheme.Gold, 200);
        _panel.Child = _content;
        _panel.Effect = OverlayNative.Shadow();
        // Marge transparente autour du panneau : l'ombre doit y tenir.
        _panel.Margin = new Thickness(ShadowMargin);
        Content = _panel;
        SizeChanged += (_, _) => Replace();
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        OverlayNative.Harden(this);
    }

    // Met à jour la vue. Ne reconstruit rien si rien n'a changé.
    public void ShowMenu(string title, string breadcrumb, IReadOnlyList<OverlayRow> rows, IReadOnlyList<KeyHint> hints,
        OverlayScale scale, OverlayPosition position, double opacity)
    {
        var signature = string.Join("|", title, breadcrumb, scale, opacity,
            string.Join(";", rows.Select(r => $"{r.Icon}/{r.Label}/{r.Value}/{r.Selected}/{r.Wrap}")),
            string.Join(";", hints.Select(h => h.Key + h.Label)));
        var moved = position != _position;
        _position = position;
        if (signature == _signature)
        {
            if (moved)
            {
                Replace();
            }
            return;
        }
        _signature = signature;
        _scale = scale;
        _panel.Background = OverlayStyle.Frozen(OverlayTheme.Background, OverlayTheme.OpacityByte(opacity));
        _panel.Width = OverlayTheme.PanelWidth(scale);
        _panel.Padding = new Thickness(Px(10));
        _content.Children.Clear();

        _content.Children.Add(Text(title, 13, FontWeights.Bold, OverlayStyle.Gold));
        var crumb = Text(breadcrumb, 10.5, FontWeights.Normal, OverlayStyle.Off);
        crumb.Margin = new Thickness(0, Px(1), 0, Px(6));
        _content.Children.Add(crumb);

        foreach (var row in rows)
        {
            _content.Children.Add(BuildRow(row));
        }

        _content.Children.Add(BuildHints(hints));
        Replace();
    }

    // Place le panneau dans la zone du jeu (pixels écran).
    public void Place(int areaX, int areaY, int areaWidth, int areaHeight)
    {
        if (_area == (areaX, areaY, areaWidth, areaHeight))
        {
            return;
        }
        _area = (areaX, areaY, areaWidth, areaHeight);
        Replace();
    }

    private Border BuildRow(OverlayRow row)
    {
        var grid = new Grid();
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var fore = row.Selected ? OverlayStyle.Back : OverlayStyle.Text;
        if (row.Icon.Length > 0)
        {
            var icon = Text(row.Icon, 13, FontWeights.Normal, row.Selected ? OverlayStyle.Back : OverlayStyle.Gold);
            icon.FontFamily = OverlayStyle.IconFont;
            icon.Margin = new Thickness(0, 0, Px(8), 0);
            icon.VerticalAlignment = VerticalAlignment.Center;
            Grid.SetColumn(icon, 0);
            grid.Children.Add(icon);
        }
        var label = Text(row.Label, row.Wrap ? 11.5 : 12.5, row.Selected ? FontWeights.Bold : FontWeights.Normal, fore);
        label.HorizontalAlignment = HorizontalAlignment.Left;
        // v0.4.44 (Julien, 02/12 : « des pointillés, j'arrive pas à lire ») : les lignes d'information passent à la ligne.
        if (row.Wrap)
        {
            label.TextWrapping = TextWrapping.Wrap;
        }
        else
        {
            label.TextTrimming = TextTrimming.CharacterEllipsis;
        }
        Grid.SetColumn(label, 1);
        grid.Children.Add(label);
        if (row.Value is not null)
        {
            var value = Text(row.Value, 12.5, FontWeights.SemiBold, row.Selected ? OverlayStyle.Back : ValueBrush(row.Value));
            value.HorizontalAlignment = HorizontalAlignment.Right;
            value.Margin = new Thickness(Px(8), 0, 0, 0);
            Grid.SetColumn(value, 2);
            grid.Children.Add(value);
        }
        return new Border
        {
            Background = row.Selected ? OverlayStyle.Frozen(OverlayTheme.Gold, 235) : Brushes.Transparent,
            CornerRadius = new CornerRadius(Px(6)),
            Padding = new Thickness(Px(8), Px(4), Px(8), Px(4)),
            Margin = new Thickness(0, Px(1), 0, Px(1)),
            Child = grid,
        };
    }

    // « oui » en vert, « non » en gris, palier (« T3 ») dans sa couleur ; les autres valeurs en crème.
    private static Brush ValueBrush(string value) => value switch
    {
        "oui" => OverlayStyle.Active,
        "non" => OverlayStyle.Off,
        _ when OverlayTheme.TierOf(value) is { } tier => OverlayStyle.Frozen(OverlayTheme.TierRgb(tier)),
        _ => OverlayStyle.Text,
    };

    private WrapPanel BuildHints(IReadOnlyList<KeyHint> hints)
    {
        var wrap = new WrapPanel { Margin = new Thickness(0, Px(8), 0, 0) };
        foreach (var hint in hints)
        {
            var inner = new StackPanel { Orientation = Orientation.Horizontal };
            var key = Text(hint.Key, 10, FontWeights.Bold, OverlayStyle.Gold);
            key.Margin = new Thickness(0, 0, Px(4), 0);
            inner.Children.Add(key);
            inner.Children.Add(Text(hint.Label, 10, FontWeights.Normal, OverlayStyle.Text));
            wrap.Children.Add(new Border
            {
                Background = OverlayStyle.Frozen(OverlayTheme.Gold, 40),
                BorderBrush = OverlayStyle.Frozen(OverlayTheme.Gold, 120),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(Px(5)),
                Padding = new Thickness(Px(5), Px(1), Px(5), Px(2)),
                Margin = new Thickness(0, 0, Px(4), Px(4)),
                Child = inner,
            });
        }
        return wrap;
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
        var panelWidth = Math.Max(0, ActualWidth - 2 * ShadowMargin);
        var panelHeight = Math.Max(0, ActualHeight - 2 * ShadowMargin);
        var (x, y) = OverlayLayout.PanelOrigin(_position, topLeft.X, topLeft.Y, size.X, size.Y, panelWidth, panelHeight);
        x -= ShadowMargin;
        y -= ShadowMargin;
        if (Math.Abs(Left - x) > 0.5) Left = x;
        if (Math.Abs(Top - y) > 0.5) Top = y;
        MaxHeight = OverlayLayout.MaxPanelHeight(size.Y) + 2 * ShadowMargin;
    }

    // Longueur mise à l'échelle choisie.
    private double Px(double value) => Math.Round(value * OverlayTheme.Factor(_scale));

    private TextBlock Text(string text, double baseSize, FontWeight weight, Brush color) => new()
    {
        Text = text,
        FontSize = OverlayTheme.FontSize(baseSize, _scale),
        FontWeight = weight,
        FontFamily = OverlayStyle.Font,
        Foreground = color,
    };
}
