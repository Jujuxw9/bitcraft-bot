using BitcraftBot.Perception.Capture;
using BitcraftBot.Perception.Hud;

namespace BitcraftBot.Perception.Screen;

// v0.5.0 (D-116) : fenêtres du thème sombre, reconnues par leur cadre. Le jeu dessine de chaque côté une ligne verticale
// de 4 px d'une couleur exacte : gris #828286, ou jaune #BA9B17 pour les inventaires actifs (ceux que « Transfer » vise),
// à 4 px du bord, sur un fond #2E2B3B. Contrôle du 12/12 : toutes les fenêtres de 37 captures trouvées, avec leur largeur
// officielle, et aucune ligne vue ailleurs. Une seule ligne visible (fenêtre qui sort de l'écran) suffit à bloquer.
public static class WindowFrames
{
    public static readonly (byte R, byte G, byte B) Grey = (0x82, 0x82, 0x86);
    public static readonly (byte R, byte G, byte B) Yellow = (0xBA, 0x9B, 0x17);

    // Largeurs officielles des fenêtres du jeu, en pixels (1920 × 1080).
    public static readonly int[] Widths = [314, 368, 476, 584, 692, 908, 1124, 1340];

    private const int LineTolerance = 4;
    private const int BodyTolerance = 5;
    private const int MinLength = 100;

    public sealed record Line(int X, int Top, int Length, bool Active);

    public static IReadOnlyList<OpenWindow> Detect(Frame frame)
    {
        if (!HudMarks.Supports(frame))
        {
            return [];
        }
        var lines = Lines(frame);
        var windows = new List<OpenWindow>();
        var used = new HashSet<Line>();
        foreach (var left in lines)
        {
            if (used.Contains(left))
            {
                continue;
            }
            // Bord droit : même couleur, hauteurs qui se recouvrent, à une largeur officielle.
            var right = lines.FirstOrDefault(r => r.X > left.X && !used.Contains(r) && r.Active == left.Active
                && Widths.Contains(r.X - left.X + 12) && Overlap(left, r));
            if (right is null)
            {
                continue;
            }
            used.Add(left);
            used.Add(right);
            var top = Math.Min(left.Top, right.Top);
            var bottom = Math.Max(left.Top + left.Length, right.Top + right.Length);
            windows.Add(new OpenWindow(WindowKind.Fenetre, new ScreenRect(left.X - 4, top, right.X - left.X + 12, bottom - top), Dark: true, Active: left.Active));
        }
        // Lignes seules : fenêtre coupée par le bord de l'écran ou par une autre.
        windows.AddRange(lines.Where(l => !used.Contains(l))
            .Select(l => new OpenWindow(WindowKind.Fenetre, new ScreenRect(Math.Max(0, l.X - 4), l.Top, 12, l.Length), Dark: true, SizeMatches: false, Active: l.Active)));
        return windows;
    }

    // Centre de la croix de fermeture d'une fenêtre entière : 6 px à gauche du bord droit, 64 px au-dessus du cadre.
    public static (int X, int Y) CloseButton(OpenWindow w) => (w.Area.X + w.Area.Width - 6, w.Area.Y - 64);

    public static readonly (byte R, byte G, byte B) CloseBlue = (0x15, 0x56, 0x7E);

    // La croix est-elle vraiment dessinée à cette place (losange bleu, croix crème) ? Sinon, aucun clic : il tomberait dans le jeu.
    public static bool CloseButtonSeen(Frame frame, OpenWindow w)
    {
        var (cx, cy) = CloseButton(w);
        int blue = 0, cream = 0;
        for (var y = Math.Max(0, cy - 12); y <= Math.Min(frame.Height - 1, cy + 12); y++)
        {
            for (var x = Math.Max(0, cx - 12); x <= Math.Min(frame.Width - 1, cx + 12); x++)
            {
                if (Near(frame, x, y, CloseBlue, 14))
                {
                    blue++;
                }
                var i = (y * frame.Width + x) * 4;
                if (frame.Pixels[i + 2] >= 190 && frame.Pixels[i + 1] >= 180 && frame.Pixels[i] is >= 140 and <= 230)
                {
                    cream++;
                }
            }
        }
        return blue >= 30 && cream >= 8;
    }

    public static IReadOnlyList<Line> Lines(Frame frame)
    {
        var found = new List<Line>();
        for (var x = 3; x < HudLayout.ReferenceWidth - 6; x++)
        {
            foreach (var (color, active) in new[] { (Grey, false), (Yellow, true) })
            {
                int run = 0, best = 0, top = 0;
                for (var y = 0; y < frame.Height; y++)
                {
                    if (Near(frame, x, y, color, LineTolerance) && Near(frame, x + 3, y, color, LineTolerance)
                        && (Near(frame, x - 2, y, GameWindows.DarkPanelColor, BodyTolerance) || Near(frame, x + 5, y, GameWindows.DarkPanelColor, BodyTolerance)))
                    {
                        run++;
                        if (run > best)
                        {
                            best = run;
                            top = y - run + 1;
                        }
                    }
                    else
                    {
                        run = 0;
                    }
                }
                if (best >= MinLength)
                {
                    found.Add(new Line(x, top, best, active));
                }
            }
        }
        return found;
    }

    private static bool Overlap(Line a, Line b) => a.Top < b.Top + b.Length && b.Top < a.Top + a.Length;

    private static bool Near(Frame frame, int x, int y, (byte R, byte G, byte B) c, int tolerance)
    {
        var i = (y * frame.Width + x) * 4;
        return Math.Abs(frame.Pixels[i + 2] - c.R) <= tolerance && Math.Abs(frame.Pixels[i + 1] - c.G) <= tolerance && Math.Abs(frame.Pixels[i] - c.B) <= tolerance;
    }
}
