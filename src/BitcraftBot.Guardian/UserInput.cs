using System.Runtime.InteropServices;

namespace BitcraftBot.Guardian;

// Temps depuis la dernière action à la souris ou au clavier dans la session (GetLastInputInfo, lecture seule).
internal static class UserInput
{
    [StructLayout(LayoutKind.Sequential)]
    private struct LastInputInfo
    {
        public uint Size;
        public uint Time;
    }

    [DllImport("user32.dll")]
    private static extern bool GetLastInputInfo(ref LastInputInfo info);

    public static TimeSpan Idle()
    {
        var info = new LastInputInfo { Size = (uint)Marshal.SizeOf<LastInputInfo>() };
        // Lecture impossible : on fait comme si Julien venait de toucher le PC (côté sûr : pas de relance).
        return GetLastInputInfo(ref info) ? TimeSpan.FromMilliseconds(unchecked((uint)Environment.TickCount - info.Time)) : TimeSpan.Zero;
    }
}
