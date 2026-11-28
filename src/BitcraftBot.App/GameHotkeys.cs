using System.Runtime.InteropServices;
using System.Windows.Interop;
using BitcraftBot.Core.Overlay;

namespace BitcraftBot.App;

// v0.4.37 (D-091) : touches F1 à F8 en raccourcis de Windows (RegisterHotKey), pour commander l'overlay sans quitter le jeu.
// Ce n'est pas une injection : rien n'est envoyé au jeu, Windows prévient seulement le bot qu'une touche a été tapée.
// Les touches ne sont prises que pendant que le jeu est la fenêtre active : ailleurs (navigateur, autre programme),
// F1 à F8 gardent leur rôle habituel.
public sealed class GameHotkeys : IDisposable
{
    private const int WM_HOTKEY = 0x0312;
    private const uint MOD_NOREPEAT = 0x4000;
    private const int FirstId = 0xB17;

    private readonly IntPtr _handle;
    private readonly HwndSource _source;
    private bool _registered;

    public event Action<OverlayKey>? Pressed;

    // Nombre de touches réellement prises (une autre application peut déjà en tenir une).
    public int RegisteredCount { get; private set; }

    public GameHotkeys(IntPtr handle)
    {
        _handle = handle;
        _source = HwndSource.FromHwnd(handle) ?? throw new InvalidOperationException("Fenêtre du bot introuvable.");
        _source.AddHook(Hook);
    }

    public bool IsActive => _registered;

    // Appelé toutes les 500 ms : touches prises si le jeu est la fenêtre active, rendues sinon.
    public void SetActive(bool active)
    {
        if (active == _registered)
        {
            return;
        }
        if (active)
        {
            RegisteredCount = 0;
            for (var i = 0; i < 8; i++)
            {
                if (RegisterHotKey(_handle, FirstId + i, MOD_NOREPEAT, (uint)(0x70 + i)))
                {
                    RegisteredCount++;
                }
            }
            _registered = true;
        }
        else
        {
            Release();
        }
    }

    private void Release()
    {
        for (var i = 0; i < 8; i++)
        {
            UnregisterHotKey(_handle, FirstId + i);
        }
        _registered = false;
    }

    private IntPtr Hook(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg == WM_HOTKEY)
        {
            var id = wParam.ToInt32() - FirstId;
            if (id is >= 0 and < 8)
            {
                handled = true;
                try
                {
                    Pressed?.Invoke((OverlayKey)(id + 1));
                }
                catch
                {
                    // Une erreur du menu ne doit jamais casser la boucle des messages de Windows.
                }
            }
        }
        return IntPtr.Zero;
    }

    public void Dispose()
    {
        Release();
        _source.RemoveHook(Hook);
    }

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool UnregisterHotKey(IntPtr hWnd, int id);
}
