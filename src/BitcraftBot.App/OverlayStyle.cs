using System.Windows.Media;
using BitcraftBot.Core.Overlay;

namespace BitcraftBot.App;

// Pinceaux WPF de la charte de l'overlay (couleurs définies dans Core/Overlay/OverlayTheme.cs).
public static class OverlayStyle
{
    public static Color ToColor(ThemeColor c, byte alpha = 255) => Color.FromArgb(alpha, c.R, c.G, c.B);

    public static Brush Frozen(ThemeColor c, byte alpha = 255)
    {
        var b = new SolidColorBrush(ToColor(c, alpha));
        b.Freeze();
        return b;
    }

    public static readonly Brush Gold = Frozen(OverlayTheme.Gold);
    public static readonly Brush Text = Frozen(OverlayTheme.Text);
    public static readonly Brush Back = Frozen(OverlayTheme.Background);
    public static readonly Brush Active = Frozen(OverlayTheme.Active);
    public static readonly Brush Waiting = Frozen(OverlayTheme.Waiting);
    public static readonly Brush Alert = Frozen(OverlayTheme.Alert);
    public static readonly Brush Off = Frozen(OverlayTheme.Off);
    public static readonly Brush Paused = Frozen(OverlayTheme.Paused);

    // v0.5.7 (D-133) : panneau du moteur, une seule police à chasse fixe (colonnes alignées par des espaces).
    public static readonly FontFamily PanelFont = new("Consolas, Courier New");

    // Famille de police : la première installée de la liste de la charte.
    public static readonly FontFamily Font = new(string.Join(", ", OverlayTheme.FontFamilies));
}
