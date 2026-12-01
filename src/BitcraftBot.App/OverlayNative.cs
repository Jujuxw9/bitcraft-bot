using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;

namespace BitcraftBot.App;

// Réglages communs des fenêtres d'overlay : transparentes, au-dessus, sans clavier, exclues des captures.
public static class OverlayNative
{
    private const int GWL_EXSTYLE = -20;
    private const int WS_EX_TRANSPARENT = 0x20;
    private const int WS_EX_TOOLWINDOW = 0x80;
    private const int WS_EX_LAYERED = 0x80000;
    private const int WS_EX_NOACTIVATE = 0x08000000;
    private const uint WDA_EXCLUDEFROMCAPTURE = 0x11;

    // Style de base d'une fenêtre d'overlay.
    public static void Prepare(Window window, string title)
    {
        window.WindowStyle = WindowStyle.None;
        window.AllowsTransparency = true;
        window.Background = Brushes.Transparent;
        window.Topmost = true;
        window.ShowInTaskbar = false;
        window.ShowActivated = false;
        window.Focusable = false;
        window.IsHitTestVisible = false;
        window.ResizeMode = ResizeMode.NoResize;
        window.SizeToContent = SizeToContent.WidthAndHeight;
        window.Title = title;
    }

    // À appeler dans OnSourceInitialized : laisse passer les clics et exclut la fenêtre des captures.
    public static void Harden(Window window)
    {
        var handle = new WindowInteropHelper(window).Handle;
        SetWindowLong(handle, GWL_EXSTYLE, GetWindowLong(handle, GWL_EXSTYLE) | WS_EX_TRANSPARENT | WS_EX_LAYERED | WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE);
        // Windows 10 2004 et plus récent. Sans effet ailleurs : sans gravité.
        SetWindowDisplayAffinity(handle, WDA_EXCLUDEFROMCAPTURE);
    }

    // Durée du fondu à l'ouverture et à la fermeture.
    private static readonly Duration FadeTime = new(TimeSpan.FromMilliseconds(140));

    // Ombre douce du panneau (la fenêtre doit garder une marge autour pour qu'elle soit visible).
    public static System.Windows.Media.Effects.DropShadowEffect Shadow() => new()
    {
        BlurRadius = 18,
        ShadowDepth = 3,
        Direction = 270,
        Opacity = 0.55,
        Color = Colors.Black,
    };

    // Affiche la fenêtre avec un fondu court. Sans effet si elle est déjà entièrement visible.
    public static void FadeIn(Window window)
    {
        if (window.IsVisible && window.Opacity >= 0.99)
        {
            return;
        }
        var current = window.IsVisible ? window.Opacity : 0;
        window.BeginAnimation(UIElement.OpacityProperty, null);
        window.Opacity = current;
        if (!window.IsVisible)
        {
            window.Show();
        }
        window.BeginAnimation(UIElement.OpacityProperty, new System.Windows.Media.Animation.DoubleAnimation(current, 1, FadeTime));
    }

    // Cache la fenêtre après un fondu court (rien à faire si elle est déjà cachée).
    public static void FadeOut(Window window)
    {
        if (!window.IsVisible)
        {
            return;
        }
        var fade = new System.Windows.Media.Animation.DoubleAnimation(window.Opacity, 0, FadeTime);
        fade.Completed += (_, _) =>
        {
            // Si la fenêtre a été rouverte entre-temps, elle n'est plus à 0 : on ne la cache pas.
            if (window.Opacity <= 0.01)
            {
                window.BeginAnimation(UIElement.OpacityProperty, null);
                window.Opacity = 0;
                window.Hide();
            }
        };
        window.BeginAnimation(UIElement.OpacityProperty, fade);
    }

    [DllImport("user32.dll")]
    private static extern int GetWindowLong(IntPtr hWnd, int index);

    [DllImport("user32.dll")]
    private static extern int SetWindowLong(IntPtr hWnd, int index, int value);

    [DllImport("user32.dll")]
    private static extern bool SetWindowDisplayAffinity(IntPtr hWnd, uint affinity);
}
