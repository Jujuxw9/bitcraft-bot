using BitcraftBot.Perception.Capture;
using BitcraftBot.Perception.Hud;

namespace BitcraftBot.Perception.Screen;

// v0.5.0 (D-116) : preuve « en jeu » sans lecture de texte. Le HUD du jeu ne bouge jamais d'un pixel : ses petites
// icônes blanches (croix de la vie, éclair de l'endurance, flèches de la barre d'action) sont toujours aux mêmes points.
// Contrôle du 12/12 sur 340 captures de Julien : toutes les vues de jeu ont 100 % de ces points blancs, les autres
// (bureau, carte, construction, chargement, mort, fenêtre de confirmation) presque aucun.
public enum HudSight
{
    // Aucun repère : ce n'est pas le jeu, ou le jeu cache son interface.
    Absent,

    // Les quatre repères du centre sont là : le personnage est jouable.
    Present,

    // Repères du centre présents, mais d'autres parties du HUD sont cachées : quelque chose est posé sur le jeu.
    PartlyHidden,

    // Repères présents mais assombris : le jeu a posé son voile (mort, confirmation, connexion ailleurs).
    Veiled,
}

// EdgesVisible : parties du bord encore visibles (boutons du bas, mini-carte), de 0 à 3.
public sealed record HudReading(HudSight State, string Evidence, int EdgesVisible = 0);

public static class HudMarks
{
    private const int White = 215;

    // Blanc du HUD sous le voile #1D1B22 à 80 % (mélange linéaire du jeu) : mesuré 115 à 136 sur 11 captures.
    private const int VeiledLow = 113;
    private const int VeiledHigh = 138;

    // Part des points exigée. Vues de jeu : 100 % ; autres écrans : 18 % au plus (centre).
    public const double MinShare = 0.9;

    private static readonly (string Name, int[] Points)[] Center =
    [
        ("vie", Parse(HudMarksData.Vie)), ("endurance", Parse(HudMarksData.Endurance)),
        ("flèche haut", Parse(HudMarksData.PageHaut)), ("flèche bas", Parse(HudMarksData.PageBas)),
    ];

    private static readonly (string Name, int[] Points)[] Edges =
    [
        ("boutons du bas à droite", Parse(HudMarksData.MenuDroite)), ("boutons du bas à gauche", Parse(HudMarksData.MenuGauche)),
        ("mini-carte", Parse(HudMarksData.MiniCarte)),
    ];

    // Les repères sont mesurés au pixel en 1920 × 1080 (D-006) : autre taille = pas de preuve possible.
    public static bool Supports(Frame frame) => frame.Width == HudLayout.ReferenceWidth && frame.Height == HudLayout.ReferenceHeight;

    public static HudReading Read(Frame frame)
    {
        if (!Supports(frame))
        {
            return new HudReading(HudSight.Absent, $"image de {frame.Width} × {frame.Height} au lieu de 1920 × 1080");
        }
        if (Center.All(m => Share(frame, m.Points, IsWhite) >= MinShare))
        {
            var hidden = Edges.Where(m => Share(frame, m.Points, IsWhite) < MinShare).Select(m => m.Name).ToList();
            return hidden.Count == 0
                ? new HudReading(HudSight.Present, "repères du HUD tous visibles")
                : new HudReading(HudSight.PartlyHidden, $"HUD caché en partie ({string.Join(", ", hidden)})");
        }
        // Voile : au moins trois repères sur sept assombris (sur la carte, le centre n'existe pas ; une boîte peut en cacher un).
        var veiled = Center.Concat(Edges).Count(m => Share(frame, m.Points, IsVeiled) >= 0.6);
        return veiled >= 3 ? new HudReading(HudSight.Veiled, $"HUD assombri par le voile du jeu ({veiled} repères)")
            : new HudReading(HudSight.Absent, "repères du HUD absents", Edges.Count(m => Share(frame, m.Points, IsWhite) >= MinShare));
    }

    // Page de la barre d'action affichée (0 à 3) : quatre points empilés à droite des flèches, celui de la page est blanc.
    // null : HUD pas visible, ou pas un seul point blanc.
    public static int? ActionBarPage(Frame frame)
    {
        if (!Supports(frame) || !Center.All(m => Share(frame, m.Points, IsWhite) >= MinShare))
        {
            return null;
        }
        var lit = new List<int>();
        for (var i = 0; i < PageDotY.Length; i++)
        {
            var max = 0;
            for (var y = PageDotY[i] - 2; y <= PageDotY[i] + 2; y++)
            {
                for (var x = PageDotX - 3; x <= PageDotX + 3; x++)
                {
                    max = Math.Max(max, Darkest(frame, y * frame.Width + x));
                }
            }
            if (max >= 245)
            {
                lit.Add(i);
            }
        }
        return lit.Count == 1 ? lit[0] : null;
    }

    private const int PageDotX = 1315;
    private static readonly int[] PageDotY = [996, 1008, 1020, 1031];

    private static double Share(Frame frame, int[] points, Func<Frame, int, bool> test)
    {
        var hits = 0;
        foreach (var p in points)
        {
            if (test(frame, p))
            {
                hits++;
            }
        }
        return points.Length == 0 ? 0 : hits / (double)points.Length;
    }

    private static bool IsWhite(Frame frame, int point) => Darkest(frame, point) >= White;

    private static bool IsVeiled(Frame frame, int point)
    {
        var i = point * 4;
        int b = frame.Pixels[i], g = frame.Pixels[i + 1], r = frame.Pixels[i + 2];
        return r is >= VeiledLow and <= VeiledHigh && g is >= VeiledLow and <= VeiledHigh && b is >= VeiledLow and <= VeiledHigh;
    }

    private static int Darkest(Frame frame, int point)
    {
        var i = point * 4;
        return Math.Min(frame.Pixels[i], Math.Min(frame.Pixels[i + 1], frame.Pixels[i + 2]));
    }

    // « y:x0-x1,x;… » → numéros de pixels.
    private static int[] Parse(string data)
    {
        var points = new List<int>();
        foreach (var row in data.Split(';'))
        {
            var colon = row.IndexOf(':');
            var y = int.Parse(row[..colon], System.Globalization.CultureInfo.InvariantCulture);
            foreach (var run in row[(colon + 1)..].Split(','))
            {
                var ends = run.Split('-').Select(v => int.Parse(v, System.Globalization.CultureInfo.InvariantCulture)).ToArray();
                for (var x = ends[0]; x <= ends[^1]; x++)
                {
                    points.Add(y * HudLayout.ReferenceWidth + x);
                }
            }
        }
        return [.. points];
    }
}
