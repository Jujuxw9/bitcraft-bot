using System.Runtime.InteropServices;

namespace BitcraftBot.App;

// Empêche Windows de se mettre en veille et d'éteindre l'écran pendant une session du bot (nuits sans personne).
// Le verrouillage manuel de la session reste possible : rien n'est fait contre lui.
// À appeler toujours depuis le même fil (celui de l'interface) : Windows rattache cette demande au fil appelant.
internal static class SystemAwake
{
    private const uint EsContinuous = 0x80000000;
    private const uint EsSystemRequired = 0x00000001;
    private const uint EsDisplayRequired = 0x00000002;

    [DllImport("kernel32.dll")]
    private static extern uint SetThreadExecutionState(uint flags);

    public static bool IsOn { get; private set; }

    // Vrai si Windows a accepté la demande.
    public static bool Set(bool on)
    {
        var ok = SetThreadExecutionState(on ? EsContinuous | EsSystemRequired | EsDisplayRequired : EsContinuous) != 0;
        if (ok)
        {
            IsOn = on;
        }
        return ok;
    }
}
