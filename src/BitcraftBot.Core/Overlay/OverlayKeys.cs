namespace BitcraftBot.Core.Overlay;

// Touches F1 à F8 de l'overlay, prises pendant que le jeu est la fenêtre active (D-091).
// v0.5.7 (D-133) : plus de menu. F1 afficher / masquer · F3 démarrer · F6 palier · F7 pause / reprise · F8 stop.
// F2, F4 et F5 ne font plus rien.
public enum OverlayKey
{
    F1 = 1, F2, F3, F4, F5, F6, F7, F8,
}

public static class OverlayKeys
{
    public const int MinTier = 1;
    public const int MaxTier = 10;

    // Touche virtuelle Windows → touche de l'overlay (VK_F1 = 0x70 … VK_F8 = 0x77).
    public static OverlayKey? FromVirtualKey(int vk) => vk is >= 0x70 and <= 0x77 ? (OverlayKey)(vk - 0x70 + 1) : null;

    // Scancode (écoute du clavier) des touches F1 à F8 : 0x3B à 0x42, non étendues.
    public static bool IsOverlayScanCode(int scanCode, bool extended) => !extended && scanCode is >= 0x3B and <= 0x42;

    // Palier ramené entre T1 et le plus haut que la hache permet (maxAllowed null = outils pas lus : jusqu'à T10).
    public static int ClampTier(int tier, int? maxAllowed)
    {
        var top = maxAllowed is { } m ? Math.Clamp(m, MinTier, MaxTier) : MaxTier;
        return Math.Clamp(tier, MinTier, top);
    }

    // F6 : palier suivant, en boucle, jamais au-dessus de ce que la hache permet (v0.4.44).
    public static int NextTier(int tier, int? maxAllowed)
    {
        var top = maxAllowed is { } m ? Math.Clamp(m, MinTier, MaxTier) : MaxTier;
        var current = ClampTier(tier, maxAllowed);
        return current >= top ? MinTier : current + 1;
    }
}
