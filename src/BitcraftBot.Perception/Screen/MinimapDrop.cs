using BitcraftBot.Perception.Capture;
using BitcraftBot.Perception.Hud;

namespace BitcraftBot.Perception.Screen;

// v0.5.4 (essai de Julien, 13/12) : direction du personnage lue sur la goutte bleue, au centre de la mini-carte.
// Le jeu la tourne à chaque image où le personnage se déplace (LocalPlayerTracker.cs) : après une marche, sa pointe donne
// la vraie direction, à 3° près sur 9 images. Pendant une coupe elle ne bouge plus : ne pas s'en servir.
// Mini-carte orientée nord obligatoire (réglage « Lock minimap »).
public static class MinimapDrop
{
    // Forme de la goutte en 1920 × 1080 : un disque, et une pointe à Tip pixels du centre du disque.
    private const double Radius = 5.5;
    private const double Tip = 10.5;
    private const int Reach = 16;
    private const int MinPixels = 90;
    private const int MaxPixels = 150;

    // Pixels en trop ou en moins par rapport à la forme : 3 à 8 sur les images de contrôle.
    private const int MaxMisfit = 14;

    // Cap en degrés (0 = nord, 90 = est), ou null avec la raison.
    public static double? Read(Frame frame, out string why)
    {
        if (frame.Width != HudLayout.ReferenceWidth || frame.Height != HudLayout.ReferenceHeight)
        {
            why = "image pas en 1920 × 1080";
            return null;
        }
        var fill = Fill(frame);
        if (fill.Count is < MinPixels or > MaxPixels)
        {
            why = $"goutte de la mini-carte pas reconnue ({fill.Count} pixels bleus)";
            return null;
        }
        var cx = fill.Average(p => (double)p.X);
        var cy = fill.Average(p => (double)p.Y);
        var (misfit, angle, x, y) = Best(fill, Enumerable.Range(0, 120).Select(i => i * 3.0), cx, cy, 1.5, 0.5);
        (misfit, angle, _, _) = Best(fill, Enumerable.Range(-4, 9).Select(i => angle + i), x, y, 0.5, 0.25);
        if (misfit > MaxMisfit)
        {
            why = $"goutte de la mini-carte déformée ou cachée ({misfit} pixels d'écart)";
            return null;
        }
        why = "";
        return (angle + 360) % 360;
    }

    // Bleu de la goutte relié au centre : l'anneau blanc l'isole des autres repères.
    private static HashSet<(int X, int Y)> Fill(Frame frame)
    {
        bool Blue(int x, int y)
        {
            var i = (y * frame.Width + x) * 4;
            return Math.Abs(frame.Pixels[i + 2] - 21) < 45 && Math.Abs(frame.Pixels[i + 1] - 86) < 45 && Math.Abs(frame.Pixels[i] - 126) < 45;
        }
        var seen = new HashSet<(int X, int Y)>();
        var next = new Queue<(int X, int Y)>();
        void Visit(int x, int y)
        {
            if (Math.Abs(x - MinimapCone.CenterX) <= Reach && Math.Abs(y - MinimapCone.CenterY) <= Reach && Blue(x, y) && seen.Add((x, y)))
            {
                next.Enqueue((x, y));
            }
        }
        Visit(MinimapCone.CenterX, MinimapCone.CenterY);
        while (next.TryDequeue(out var p))
        {
            Visit(p.X + 1, p.Y);
            Visit(p.X - 1, p.Y);
            Visit(p.X, p.Y + 1);
            Visit(p.X, p.Y - 1);
        }
        return seen;
    }

    // Angle et centre du disque qui recouvrent le mieux les pixels lus. À égalité : milieu des angles aussi bons.
    private static (int Misfit, double Angle, double X, double Y) Best(HashSet<(int X, int Y)> fill, IEnumerable<double> angles,
        double cx, double cy, double reach, double step)
    {
        var tries = new List<(int Misfit, double Angle, double X, double Y)>();
        foreach (var angle in angles)
        {
            var best = (Misfit: int.MaxValue, Angle: angle, X: cx, Y: cy);
            for (var ox = -reach; ox <= reach; ox += step)
            {
                for (var oy = -reach; oy <= reach; oy += step)
                {
                    var misfit = Misfit(fill, angle, cx + ox, cy + oy);
                    if (misfit < best.Misfit)
                    {
                        best = (misfit, angle, cx + ox, cy + oy);
                    }
                }
            }
            tries.Add(best);
        }
        var least = tries.Min(t => t.Misfit);
        var first = tries.First(t => t.Misfit == least);
        var same = tries.Where(t => t.Misfit == least && Math.Abs(Signed(t.Angle - first.Angle)) <= 9).ToList();
        return (least, first.Angle + same.Average(t => Signed(t.Angle - first.Angle)), first.X, first.Y);
    }

    private static int Misfit(HashSet<(int X, int Y)> fill, double angle, double cx, double cy)
    {
        var (ux, uy) = (Math.Sin(angle * Math.PI / 180), -Math.Cos(angle * Math.PI / 180));
        var shoulder = Radius * Radius / Tip;
        var slope = Radius / Math.Sqrt(Tip * Tip - Radius * Radius);
        var misfit = 0;
        for (var y = (int)cy - 13; y <= (int)cy + 13; y++)
        {
            for (var x = (int)cx - 13; x <= (int)cx + 13; x++)
            {
                double dx = x - cx, dy = y - cy;
                var along = dx * ux + dy * uy;
                var aside = Math.Abs(dy * ux - dx * uy);
                var inside = dx * dx + dy * dy <= Radius * Radius || (along >= shoulder && along <= Tip && aside <= (Tip - along) * slope);
                misfit += inside != fill.Contains((x, y)) ? 1 : 0;
            }
        }
        return misfit;
    }

    private static double Signed(double angle) => ((angle + 540) % 360) - 180;
}
