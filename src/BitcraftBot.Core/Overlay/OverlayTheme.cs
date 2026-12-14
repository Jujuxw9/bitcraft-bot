namespace BitcraftBot.Core.Overlay;

// Taille de l'overlay (chantier du 01/12, étape 1) : S, M, L (par défaut) ou XL.
public enum OverlayScale
{
    S,
    M,
    L,
    XL,
}

// Côté de l'écran où se place le panneau de l'overlay.
public enum OverlayPosition
{
    Left,
    Center,
    Right,
}

// Couleur sans dépendance à WPF (le thème reste testable dans le projet Core).
public readonly record struct ThemeColor(byte R, byte G, byte B)
{
    // Lit « #RRGGBB ».
    public static ThemeColor FromHex(string hex)
    {
        var h = hex.TrimStart('#');
        return new ThemeColor(Convert.ToByte(h[..2], 16), Convert.ToByte(h[2..4], 16), Convert.ToByte(h[4..6], 16));
    }

    public string ToHex() => $"#{R:X2}{G:X2}{B:X2}";
}

// Charte de l'overlay : couleurs, polices, tailles selon l'échelle.
public static class OverlayTheme
{
    // Couleurs (choix 3 du plan overlay).
    public static readonly ThemeColor Background = ThemeColor.FromHex("#0B1828");
    public static readonly ThemeColor Gold = ThemeColor.FromHex("#D2B65D");
    public static readonly ThemeColor Text = ThemeColor.FromHex("#E9DFC4");
    public static readonly ThemeColor Active = ThemeColor.FromHex("#81C995");
    public static readonly ThemeColor Waiting = ThemeColor.FromHex("#FDD663");
    public static readonly ThemeColor Alert = ThemeColor.FromHex("#F28B82");
    public static readonly ThemeColor Off = ThemeColor.FromHex("#9AA0A6");
    // v0.5.7 (D-133) : panneau du moteur : orange en pause ou en attente.
    public static readonly ThemeColor Paused = ThemeColor.FromHex("#F5A54A");

    // v0.4.44 (Julien, 02/12) : une couleur par palier, T1 à T10, reprise du site des recettes (style.css).
    // À vérifier : sont-elles exactement celles du jeu ?
    private static readonly ThemeColor[] Tiers =
    [
        ThemeColor.FromHex("#A1A1A1"), ThemeColor.FromHex("#7FC36B"), ThemeColor.FromHex("#5FA8E0"), ThemeColor.FromHex("#B07CE0"),
        ThemeColor.FromHex("#E0A040"), ThemeColor.FromHex("#E06A5A"), ThemeColor.FromHex("#E05AB0"), ThemeColor.FromHex("#5AD7D0"),
        ThemeColor.FromHex("#D8D85A"), ThemeColor.FromHex("#FFFFFF"),
    ];

    public static ThemeColor TierRgb(int tier) => tier is >= 1 and <= 10 ? Tiers[tier - 1] : Text;

    // « T3 » → 3 ; autre texte → null.
    public static int? TierOf(string? value) =>
        value is { Length: >= 2 } v && v[0] == 'T' && int.TryParse(v.AsSpan(1), out var t) && t is >= 1 and <= 10 ? t : null;

    // Opacité du fond : 88 % par défaut, bornée pour rester lisible et visible.
    public const double DefaultOpacity = 0.88;
    public const double MinOpacity = 0.4;
    public const double MaxOpacity = 1.0;

    public const double CornerRadius = 12;

    // Polices : la première installée est utilisée.
    public static readonly string[] FontFamilies = ["Segoe UI Variable", "Segoe UI"];

    // Facteur appliqué à toutes les tailles : L = environ 1,5 fois l'ancien overlay.
    public static double Factor(OverlayScale scale) => scale switch
    {
        OverlayScale.S => 1.0,
        OverlayScale.M => 1.25,
        OverlayScale.L => 1.5,
        OverlayScale.XL => 1.85,
        _ => 1.5,
    };

    // Taille d'une police de base (en points) pour l'échelle choisie.
    public static double FontSize(double baseSize, OverlayScale scale) => Math.Round(baseSize * Factor(scale), 1);

    // Largeur de référence d'un panneau (px à 96 DPI).
    public static double PanelWidth(OverlayScale scale) => Math.Round(230 * Factor(scale));

    // Valeur de l'opacité ramenée dans les bornes.
    public static double ClampOpacity(double value) =>
        double.IsNaN(value) ? DefaultOpacity : Math.Clamp(value, MinOpacity, MaxOpacity);

    // Opacité sur 0..255 pour le fond.
    public static byte OpacityByte(double value) => (byte)Math.Round(ClampOpacity(value) * 255);

    // Lit un réglage enregistré ; une valeur inconnue redonne la valeur par défaut.
    public static OverlayScale ParseScale(string? text) =>
        Enum.TryParse<OverlayScale>(text, true, out var s) && Enum.IsDefined(s) ? s : OverlayScale.L;

    // Opacités proposées : 60 %, 70 %, 80 %, 88 % (défaut), 100 %.
    private static readonly double[] OpacitySteps = [0.6, 0.7, 0.8, DefaultOpacity, 1.0];

    public static string PositionText(OverlayPosition p) => p switch
    {
        OverlayPosition.Left => "Gauche",
        OverlayPosition.Center => "Centre",
        _ => "Droite",
    };

    // Listes de choix de l'onglet OPTIONS.
    public static readonly string[] ScaleNames = ["S", "M", "L", "XL"];

    public static readonly string[] PositionNames = ["Gauche", "Centre", "Droite"];

    public static IReadOnlyList<string> OpacityChoices => OpacitySteps.Select(OpacityText).ToList();

    // Opacité proposée la plus proche d'une valeur enregistrée.
    public static double NearestOpacity(double value) =>
        OpacitySteps.OrderBy(s => Math.Abs(s - ClampOpacity(value))).First();

    public static double OpacityFromText(string text) =>
        double.TryParse(text.Replace("%", "").Trim(), out var pct) ? NearestOpacity(pct / 100.0) : DefaultOpacity;

    public static OverlayPosition PositionFromText(string text) => text switch
    {
        "Centre" => OverlayPosition.Center,
        "Droite" => OverlayPosition.Right,
        _ => OverlayPosition.Left,
    };

    public static string OpacityText(double value) => $"{Math.Round(ClampOpacity(value) * 100)} %";

    public static OverlayPosition ParsePosition(string? text) =>
        Enum.TryParse<OverlayPosition>(text, true, out var p) && Enum.IsDefined(p) ? p : OverlayPosition.Left;
}
