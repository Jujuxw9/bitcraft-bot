using BitcraftBot.Perception.Capture;

namespace BitcraftBot.Perception.Screen;

// v0.4.43 (Julien, 02/12 : « il clique dès qu'il voit un truc vert ») : le jeu entoure du même vert tout objet utilisable
// (arbre, chariot, cuisine…). Le bot survole donc tout l'écran SANS appuyer sur M, note chaque contour vu, puis choisit :
// un contour n'est gardé que si l'objet connu par le serveur le plus proche dans cette direction est un arbre accepté,
// et s'il n'y a aucun véhicule du personnage (chariot, chèvre : toujours sortis, piège) de ce côté.
public static class OutlinePick
{
    // Écart maximal (degrés) entre la direction d'un contour et celle d'un arbre accepté (lecture du cône à 10° près,
    // angle de vue supposé).
    public const double TreeMargin = 18;

    // Aucun contour gardé à moins de cet écart (degrés) d'un véhicule du personnage.
    public const double TrapMargin = 15;

    // Contour du même objet : boîtes qui se recouvrent largement.
    public static bool SameObject(OutlineBox a, OutlineBox b)
    {
        var w = Math.Min(a.MaxX, b.MaxX) - Math.Max(a.MinX, b.MinX);
        var h = Math.Min(a.MaxY, b.MaxY) - Math.Max(a.MinY, b.MinY);
        if (w <= 0 || h <= 0)
        {
            return false;
        }
        var inter = (double)w * h;
        var small = Math.Min(a.Area, b.Area);
        return small > 0 && inter / small >= 0.5;
    }

    // Écart avec la caméra (degrés) d'un point de l'écran (part de la largeur) : inverse de PredictedFraction.
    public static double OffsetAt(double fraction) =>
        Math.Clamp((fraction - 0.5) / 0.36, -1.5, 1.5) * HoverOutline.HalfFieldOfView;

    // Boîte englobant les pixels vert vif de la zone de jeu (1 pixel sur 4). null = aucun.
    // v0.4.44 (essai du 02/12 : boîtes de 681 × 475 px) : avec une image de départ (sans survol), seuls les pixels
    // devenus verts comptent ; sinon l'herbe ou un autre contour déjà là agrandissait la boîte.
    public static OutlineBox? Box(Frame frame, Frame? baseline = null)
    {
        var compare = baseline is { } b0 && b0.Width == frame.Width && b0.Height == frame.Height && b0.Stride == frame.Stride ? b0.Pixels : null;
        int minX = int.MaxValue, minY = int.MaxValue, maxX = -1, maxY = -1, count = 0;
        var w = frame.Width;
        var h = frame.Height;
        var px = frame.Pixels;
        for (var y = 0; y < h; y += 2)
        {
            var fy = y / (double)h;
            if (fy < 0.11 || fy > 0.74)
            {
                continue;
            }
            var row = y * frame.Stride;
            for (var x = 0; x < w; x += 2)
            {
                if (HoverOutline.IsInterface(x / (double)w, fy))
                {
                    continue;
                }
                var i = row + x * 4;
                if (!HoverOutline.IsOutlineGreen(px[i + 2], px[i + 1], px[i]))
                {
                    continue;
                }
                if (compare is not null && HoverOutline.IsOutlineGreen(compare[i + 2], compare[i + 1], compare[i]))
                {
                    continue;
                }
                count++;
                minX = Math.Min(minX, x);
                maxX = Math.Max(maxX, x);
                minY = Math.Min(minY, y);
                maxY = Math.Max(maxY, y);
            }
        }
        return count == 0 ? null : new OutlineBox(minX, minY, maxX, maxY, count);
    }

    // v0.4.44 (Julien, 02/12 : « tu envoies la souris là où c'est évident qu'il n'y a rien ») : points à survoler
    // seulement dans la direction des arbres acceptés devant la caméra (l'arbre visé d'abord, puis du plus proche au
    // plus loin), jamais du côté d'un véhicule. Vide = aucun arbre accepté devant la caméra.
    // v0.4.45 (Julien, 02/12 : « cibler le milieu de l'écran, puis s'écarter petit à petit, et seulement après à droite
    // et à gauche ») : grille de l'écran, gardée seulement dans la direction d'un arbre accepté devant la caméra (à moins
    // de TreeMargin) et loin du chariot, puis triée du centre vers les bords. L'arbre visé donne un petit bonus.
    public static IReadOnlyList<(int X, int Y)> TreePoints(IReadOnlyList<KnownObject> objects, int width, int height, int max = 60)
    {
        var traps = objects.Where(o => o.Kind == KnownKind.Vehicle).Select(o => o.Offset).ToList();
        var trees = objects.Where(o => o.Kind == KnownKind.Tree && HoverOutline.InView(o.Offset)).ToList();
        var target = trees.FirstOrDefault(o => o.IsTarget);
        var points = new List<(int X, int Y, double Score)>();
        for (var fx = 0.08; fx <= 0.92 + 1e-9; fx += 0.035)
        {
            var at = OffsetAt(fx);
            if (!trees.Any(t => Math.Abs(HoverOutline.Offset(t.Offset, at)) <= TreeMargin)
                || traps.Any(t => Math.Abs(HoverOutline.Offset(t, at)) <= TrapMargin))
            {
                continue;
            }
            for (var fy = 0.26; fy <= 0.66 + 1e-9; fy += 0.07)
            {
                if (HoverOutline.IsInterface(fx, fy))
                {
                    continue;
                }
                // Écran plus large que haut : un écart vertical compte un peu plus.
                var score = Math.Abs(fx - 0.5) + Math.Abs(fy - 0.5) * 1.6;
                if (target is not null && Math.Abs(HoverOutline.Offset(target.Offset, at)) <= 6)
                {
                    score -= 0.05;
                }
                points.Add(((int)Math.Round(fx * width), (int)Math.Round(fy * height), score));
            }
        }
        return points.OrderBy(p => p.Score).Select(p => (p.X, p.Y)).Take(max).ToList();
    }

    // Choix du contour. Candidats déjà regroupés (un par objet). Objets connus : écart avec la caméra (degrés) et genre.
    // Renvoie le meilleur candidat accepté, et pour chacun la raison (journal).
    public static (OutlineCandidate? Best, IReadOnlyList<string> Reasons) Choose(
        IReadOnlyList<OutlineCandidate> candidates, int width, IReadOnlyList<KnownObject> objects)
    {
        var reasons = new List<string>();
        OutlineCandidate? best = null;
        var bestGap = double.MaxValue;
        foreach (var c in candidates)
        {
            var at = OffsetAt(c.Box.CenterX / (double)width);
            var label = $"contour en ({c.HoverX}, {c.HoverY}), {c.Box.Width}×{c.Box.Height} px, {at:+0;-0}°";
            var trap = objects.Where(o => o.Kind == KnownKind.Vehicle).Select(o => Math.Abs(HoverOutline.Offset(o.Offset, at))).DefaultIfEmpty(double.MaxValue).Min();
            if (trap <= TrapMargin)
            {
                reasons.Add($"{label} : refusé, chariot ou monture de ce côté ({trap:0}°)");
                continue;
            }
            // v0.4.50 (P3) : les petites ressources (fougères…) ne décident pas de la direction (trop nombreuses, v0.4.44).
            var nearest = objects.Where(o => o.Kind != KnownKind.Small).OrderBy(o => Math.Abs(HoverOutline.Offset(o.Offset, at))).FirstOrDefault();
            if (nearest is null)
            {
                reasons.Add($"{label} : refusé, aucun arbre connu dans cette direction");
                continue;
            }
            var gap = Math.Abs(HoverOutline.Offset(nearest.Offset, at));
            if (nearest.Kind != KnownKind.Tree)
            {
                reasons.Add($"{label} : refusé, plus proche de « {nearest.Name} » ({gap:0}°) que d'un arbre visé");
                continue;
            }
            if (gap > TreeMargin)
            {
                reasons.Add($"{label} : refusé, aucun arbre visé à moins de {TreeMargin:0}° (le plus proche à {gap:0}°)");
                continue;
            }
            // v0.4.50 (P3, machette dans la ceinture : fougère en vert comme un arbre) : tache trop petite refusée ;
            // une petite ressource connue plus près que l'arbre dans cette direction exige une tache de taille d'arbre.
            if (c.Box.Count < OutlineScan.MinBlobCount)
            {
                reasons.Add($"{label} : refusé, tache trop petite ({c.Box.Count} pixels, fougère ?)");
                continue;
            }
            var fern = objects.FirstOrDefault(o => o.Kind == KnownKind.Small && Math.Abs(HoverOutline.Offset(o.Offset, at)) <= TreeMargin
                                                   && o.Cases < nearest.Cases);
            if (fern is not null && c.Box.Count < OutlineScan.FernSafeCount)
            {
                reasons.Add($"{label} : refusé, « {fern.Name} » plus près que l'arbre dans cette direction et tache petite ({c.Box.Count} pixels)");
                continue;
            }
            // L'arbre visé d'abord : petit avantage.
            var score = gap - (nearest.IsTarget ? 3 : 0);
            reasons.Add($"{label} : possible, « {nearest.Name} » à {gap:0}°");
            if (score < bestGap)
            {
                bestGap = score;
                best = c;
            }
        }
        return (best, reasons);
    }
}

public sealed record OutlineBox(int MinX, int MinY, int MaxX, int MaxY, int Count)
{
    public int Width => MaxX - MinX + 1;
    public int Height => MaxY - MinY + 1;
    public long Area => (long)Width * Height;
    public double CenterX => (MinX + MaxX) / 2.0;
}

// Point survolé (coordonnées de l'image du jeu) et contour vu à ce moment.
public sealed record OutlineCandidate(int HoverX, int HoverY, OutlineBox Box);

public enum KnownKind
{
    Tree,
    Other,
    Vehicle,
    // v0.4.50 (P3) : petite ressource proche (fougère, fleur…) : sert seulement à la règle de taille.
    Small,
}

// Objet connu par le serveur : écart avec la caméra (degrés, positif = à droite), distance en cases.
public sealed record KnownObject(string Name, double Offset, KnownKind Kind, bool IsTarget = false, double Cases = 0);
