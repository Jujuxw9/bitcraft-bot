using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using BitcraftBot.Core.Overlay;

namespace BitcraftBot.App;

// Pastille d'état posée sur l'écran du jeu, en bas, centrée entre les icônes de gauche (chat, amis…) et la barre d'action
// (v0.4.15, demande de Julien avec capture). Chantier overlay, étape 4 : pastille plus grande et plus claire.
//   1. trois voyants (serveur, écran, repas) en pastilles de couleur ;
//   2. une ligne « ce que fait le bot » ;
//   3. une barre de progression de la tâche (santé restante de l'arbre) ;
//   4. une ligne de pied : arbres coupés pendant la session et système (CPU, RAM).
// Ce n'est pas une modification du jeu : c'est une fenêtre à part, au-dessus, qui :
// - laisse passer les clics et ne prend jamais le clavier (le jeu reste la fenêtre active) ;
// - est exclue des captures d'écran (le bot ne la lit pas, elle n'apparaît pas dans les images).
// Le menu F1 à F8 a sa propre fenêtre (OverlayMenuWindow). Taille et opacité viennent des réglages (OverlayTheme).
public sealed class OverlayWindow : Window
{
    private const double BaseMaxWidth = 300;

    private readonly Border _pill = new();
    private readonly StackPanel _body = new();
    private readonly StackPanel _dotsRow = new() { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center };
    private readonly Ellipse[] _dots = [new Ellipse(), new Ellipse(), new Ellipse()];
    private readonly TextBlock[] _dotLabels = [new TextBlock(), new TextBlock(), new TextBlock()];
    private readonly TextBlock _status = new();
    private readonly Border _barTrack = new();
    private readonly Border _barFill = new();
    private readonly TextBlock _footer = new();

    private string? _treesText;
    private string? _systemText;
    private double? _progress;
    private OverlayScale _scale = OverlayScale.L;
    private double _opacity = OverlayTheme.DefaultOpacity;
    private (int X, int Y)? _anchor;

    public OverlayWindow()
    {
        OverlayNative.Prepare(this, "BitCraft Bot — overlay");
        string[] names = ["Serveur", "Écran", "Repas"];
        for (var i = 0; i < 3; i++)
        {
            _dotLabels[i].Text = names[i];
            _dotLabels[i].Foreground = OverlayStyle.Text;
            _dotLabels[i].FontFamily = OverlayStyle.Font;
            _dotLabels[i].FontWeight = FontWeights.SemiBold;
            _dotLabels[i].VerticalAlignment = VerticalAlignment.Center;
            _dots[i].Fill = OverlayStyle.Off;
            _dots[i].VerticalAlignment = VerticalAlignment.Center;
            _dotsRow.Children.Add(_dots[i]);
            _dotsRow.Children.Add(_dotLabels[i]);
        }
        _status.FontFamily = OverlayStyle.Font;
        _status.TextTrimming = TextTrimming.CharacterEllipsis;
        _status.HorizontalAlignment = HorizontalAlignment.Center;
        _status.Foreground = OverlayStyle.Text;
        _status.Visibility = Visibility.Collapsed;
        _footer.FontFamily = OverlayStyle.Font;
        _footer.TextTrimming = TextTrimming.CharacterEllipsis;
        _footer.HorizontalAlignment = HorizontalAlignment.Center;
        _footer.Foreground = OverlayStyle.Off;
        _footer.Visibility = Visibility.Collapsed;
        _barTrack.Background = OverlayStyle.Frozen(OverlayTheme.Text, 40);
        _barTrack.Child = _barFill;
        _barTrack.Visibility = Visibility.Collapsed;
        _barFill.HorizontalAlignment = HorizontalAlignment.Left;
        _barFill.Background = OverlayStyle.Active;
        _body.Children.Add(_dotsRow);
        _body.Children.Add(_status);
        _body.Children.Add(_barTrack);
        _body.Children.Add(_footer);
        _pill.Child = _body;
        _pill.BorderBrush = OverlayStyle.Frozen(OverlayTheme.Gold, 200);
        _pill.HorizontalAlignment = HorizontalAlignment.Center;
        Content = _pill;
        ApplyStyle();
        SizeChanged += (_, _) => Replace();
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        OverlayNative.Harden(this);
    }

    // Taille et opacité choisies dans les réglages ; la vue n'est refaite que si une valeur change.
    public void SetStyle(OverlayScale scale, double opacity)
    {
        opacity = OverlayTheme.ClampOpacity(opacity);
        if (scale == _scale && Math.Abs(opacity - _opacity) < 0.001)
        {
            return;
        }
        _scale = scale;
        _opacity = opacity;
        ApplyStyle();
    }

    // Les trois voyants : serveur, écran, repas (couleurs de la charte).
    public void ShowDots(Brush server, Brush screen, Brush meal)
    {
        SetDot(0, server);
        SetDot(1, screen);
        SetDot(2, meal);
    }

    // Ligne d'activité (cachée si vide) ; rouge doux pour une alerte.
    public void ShowStatus(string? text)
    {
        var visible = !string.IsNullOrWhiteSpace(text);
        SetVisible(_status, visible);
        if (!visible)
        {
            return;
        }
        if (_status.Text != text)
        {
            _status.Text = text;
        }
        var brush = OverlayPill.IsAlertLine(text) ? OverlayStyle.Alert : OverlayStyle.Text;
        if (!ReferenceEquals(_status.Foreground, brush))
        {
            _status.Foreground = brush;
        }
    }

    // Barre de progression : part de santé restante de l'arbre (null = barre cachée).
    public void ShowProgress(double? remaining)
    {
        if (remaining == _progress)
        {
            return;
        }
        _progress = remaining;
        SetVisible(_barTrack, remaining is not null);
        ApplyBar();
    }

    // Ligne de pied : arbres coupés puis système (cachée si les deux sont vides).
    public void ShowFooter(string? trees, string? system)
    {
        if (trees == _treesText && system == _systemText)
        {
            return;
        }
        _treesText = trees;
        _systemText = system;
        var text = string.Join("  ·  ", new[] { trees, system }.Where(t => !string.IsNullOrEmpty(t)));
        SetVisible(_footer, text.Length > 0);
        _footer.Text = text;
    }

    // Place la pastille dans l'espace libre entre les icônes de gauche et la barre d'action (zone en pixels écran).
    // Relevé sur une capture 1920 × 1080 : icônes de gauche jusqu'à x ≈ 265, barre d'action à partir de x ≈ 612,
    // icônes centrées vers y ≈ 1045. Le bas de la pastille est donc à 98,5 % de la hauteur, son milieu à 23 % de la largeur.
    public void PlaceBottomCenter(int areaX, int areaY, int areaWidth, int areaHeight)
    {
        _anchor = (areaX + (int)(areaWidth * 0.23), areaY + (int)(areaHeight * 0.985));
        Replace();
    }

    private void SetDot(int i, Brush brush)
    {
        if (!ReferenceEquals(_dots[i].Fill, brush))
        {
            _dots[i].Fill = brush;
        }
    }

    private static void SetVisible(UIElement e, bool visible)
    {
        var v = visible ? Visibility.Visible : Visibility.Collapsed;
        if (e.Visibility != v)
        {
            e.Visibility = v;
        }
    }

    // Tailles, marges et fond selon l'échelle et l'opacité.
    private void ApplyStyle()
    {
        double F(double size) => OverlayTheme.FontSize(size, _scale);
        var f = OverlayTheme.Factor(_scale);
        _pill.Background = OverlayStyle.Frozen(OverlayTheme.Background, OverlayTheme.OpacityByte(_opacity));
        _pill.CornerRadius = new CornerRadius(OverlayTheme.CornerRadius * Math.Min(f, 1.5));
        _pill.BorderThickness = new Thickness(1);
        _pill.Padding = new Thickness(10 * f, 5 * f, 10 * f, 6 * f);
        _pill.MaxWidth = BaseMaxWidth * f;
        for (var i = 0; i < 3; i++)
        {
            var d = Math.Round(9 * f);
            _dots[i].Width = d;
            _dots[i].Height = d;
            _dots[i].Margin = new Thickness(i == 0 ? 0 : 12 * f, 0, 5 * f, 0);
            _dotLabels[i].FontSize = F(9);
        }
        _status.FontSize = F(8.5);
        _status.Margin = new Thickness(0, 4 * f, 0, 0);
        _footer.FontSize = F(7.5);
        _footer.Margin = new Thickness(0, 3 * f, 0, 0);
        _barTrack.Height = Math.Round(6 * f);
        _barTrack.CornerRadius = new CornerRadius(3 * f);
        _barFill.CornerRadius = new CornerRadius(3 * f);
        _barTrack.Margin = new Thickness(0, 4 * f, 0, 0);
        ApplyBar();
    }

    // La barre se remplit selon la part restante ; vert, puis ambre sous 35 %, puis rouge doux sous 15 %.
    private void ApplyBar()
    {
        var width = OverlayTheme.PanelWidth(_scale) - 24;
        _barTrack.Width = width;
        var share = _progress ?? 0;
        _barFill.Width = Math.Round(width * share);
        _barFill.Background = share < 0.15 ? OverlayStyle.Alert : share < 0.35 ? OverlayStyle.Waiting : OverlayStyle.Active;
    }

    private void Replace()
    {
        if (_anchor is not { } a)
        {
            return;
        }
        var source = PresentationSource.FromVisual(this);
        var toDip = source?.CompositionTarget?.TransformFromDevice ?? Matrix.Identity;
        var p = toDip.Transform(new Point(a.X, a.Y));
        var left = p.X - ActualWidth / 2;
        var top = p.Y - ActualHeight;
        if (Math.Abs(Left - left) > 0.5) Left = left;
        if (Math.Abs(Top - top) > 0.5) Top = top;
    }
}
