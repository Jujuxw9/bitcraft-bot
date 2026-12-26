using System.Runtime.InteropServices;

namespace BitcraftBot.App;

// Remet la fenêtre du jeu devant, comme un clic sur son icône dans la barre des tâches (bouton « Lancer » de l'onglet Nuit).
// Windows ne l'accepte que juste après un clic de Julien dans la fenêtre du bot : le résultat est toujours vérifié ensuite.
internal static class GameFront
{
    private const int Restore = 9;

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetForegroundWindow(IntPtr window);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool IsIconic(IntPtr window);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool ShowWindow(IntPtr window, int command);

    public static void Bring(IntPtr game)
    {
        if (IsIconic(game))
        {
            ShowWindow(game, Restore);
        }
        SetForegroundWindow(game);
    }
}
