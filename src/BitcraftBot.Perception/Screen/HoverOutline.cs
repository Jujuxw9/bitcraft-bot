using BitcraftBot.Perception.Capture;

namespace BitcraftBot.Perception.Screen;

// v0.4.38 (demande de Julien, 28/11) : premier coup donné par le bot. Le jeu entoure d'un trait vert vif l'objet
// survolé par la souris (capture du 22/11 à 21:02:54). Le bot cherche l'arbre en survolant quelques points de l'écran,
// dans la direction où le serveur le place par rapport à la caméra (cône de la mini-carte), et regarde si un contour
// vert apparaît. La confirmation finale vient toujours du serveur (ressource frappée = celle visée).
public static class HoverOutline
{
    // Demi-angle de vue horizontal supposé (À vérifier) : sert seulement à ordonner les points, pas à viser au pixel.
    public const double HalfFieldOfView = 45;

    // Un contour est « apparu » si le nombre de pixels vert vif (comptés 1 sur 4) dépasse le plus bas vu de cette
    // recherche d'au moins ce seuil. Capture du 22/11 : contour d'un tronc = 1 246 pixels comptés ; sans survol, 0 sur la moitié des 268 captures (28/11).
    public const int AppearThreshold = 250;

    // Cap (degrés depuis le nord, sens des aiguilles d'une montre) d'un point vu du personnage, en unités N / E de l'écran.
    public static double Bearing(double dEast, double dNorth) => (Math.Atan2(dEast, dNorth) * 180 / Math.PI + 360) % 360;

    // Écart signé (-180 à 180) : positif = la cible est à droite de la caméra.
    public static double Offset(double targetBearing, double cameraBearing)
    {
        var d = (targetBearing - cameraBearing) % 360;
        if (d > 180) d -= 360;
        if (d < -180) d += 360;
        return d;
    }

    // Vrai si la cible est dans le champ de la caméra (avec une marge).
    public static bool InView(double offset) => Math.Abs(offset) <= HalfFieldOfView + 10;

    // Zones de l'interface du jeu à ne jamais survoler ni compter (en part de la largeur / hauteur) :
    // panneau de la cible en haut, mini-carte et boussole à droite, barres et panneau d'action en bas.
    public static bool IsInterface(double fx, double fy) =>
        fy < 0.11 || fy > 0.74 || (fx > 0.80 && fy < 0.40) || (fx < 0.26 && fy > 0.70);

    // Abscisse prévue de la cible (part de la largeur) pour un écart donné avec la caméra.
    public static double PredictedFraction(double offset) => 0.5 + Math.Clamp(offset / HalfFieldOfView, -1, 1) * 0.36;

    public const int MaxPoints = 40;

    // Points à survoler, du plus probable au moins probable. offset = écart de la cible avec la caméra (degrés).
    // v0.4.40 : colonnes tous les 3,5 % de la largeur (67 pixels en 1920) : un tronc de bouleau fait environ 90 pixels
    // de large (capture du 28/11 à 18:46), la souris ne peut plus passer entre deux colonnes sans le toucher.
    public static IReadOnlyList<(int X, int Y)> Points(double offset, int width, int height)
    {
        var predicted = PredictedFraction(offset);
        // Lignes : milieu de l'écran (tronc près du personnage), un peu plus haut, puis plus bas.
        double[] rows = [0.48, 0.40, 0.56, 0.33, 0.64];
        var points = new List<(int X, int Y, double Score)>();
        for (var c = -6; c <= 6; c++)
        {
            var dx = c * 0.035;
            foreach (var fy in rows)
            {
                var fx = predicted + dx;
                if (fx < 0.08 || fx > 0.92 || IsInterface(fx, fy))
                {
                    continue;
                }
                var score = Math.Abs(dx) * 2 + Math.Abs(fy - 0.48);
                points.Add(((int)Math.Round(fx * width), (int)Math.Round(fy * height), score));
            }
        }
        return points.OrderBy(p => p.Score).Select(p => (p.X, p.Y)).Take(MaxPoints).ToList();
    }

    public const int MaxSearchPoints = 110;

    // v0.4.41 : recherche sur tout l'écran de jeu, sans dépendre de la caméra (mini-carte illisible, arbre hors de vue,
    // arbre voisin accepté). Si l'écart avec la caméra est connu, ses points passent d'abord ; ensuite toute la grille,
    // du plus près du personnage (milieu de l'écran) au plus loin. Colonnes tous les 3,5 %, lignes tous les 7 %.
    public static IReadOnlyList<(int X, int Y)> SearchPoints(double? offset, int width, int height)
    {
        var first = offset is { } o ? Points(o, width, height) : [];
        var seen = first.ToHashSet();
        var grid = new List<(int X, int Y, double Score)>();
        for (var fx = 0.08; fx <= 0.92 + 1e-9; fx += 0.035)
        {
            for (var fy = 0.15; fy <= 0.71 + 1e-9; fy += 0.07)
            {
                if (IsInterface(fx, fy))
                {
                    continue;
                }
                var p = ((int)Math.Round(fx * width), (int)Math.Round(fy * height));
                if (seen.Contains(p))
                {
                    continue;
                }
                // Écran plus large que haut : un écart vertical compte double.
                var score = Math.Abs(fx - 0.5) + Math.Abs(fy - 0.48) * 2;
                grid.Add((p.Item1, p.Item2, score));
            }
        }
        return first.Concat(grid.OrderBy(g => g.Score).Select(g => (g.X, g.Y))).Take(MaxSearchPoints).ToList();
    }

    // Vert du contour (mesuré sur la capture du 22/11 : rouge 0 à 50, vert 160 à 210, bleu 60 à 95). L'herbe claire
    // d'une prairie (capture du 23/11 à 19:33) a un rouge de 80 à 112 : elle n'est pas comptée.
    public static bool IsOutlineGreen(int r, int g, int b) => r <= 60 && g >= 160 && g - r >= 120 && b <= 110 && g - b >= 70;

    // Pixels vert vif de la zone de jeu (interface exclue), 1 pixel sur 4 (un sur deux en largeur et en hauteur).
    public static int Count(Frame frame)
    {
        var count = 0;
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
                if (IsInterface(x / (double)w, fy))
                {
                    continue;
                }
                var i = row + x * 4;
                int b = px[i], g = px[i + 1], r = px[i + 2];
                if (IsOutlineGreen(r, g, b))
                {
                    count++;
                }
            }
        }
        return count;
    }
}
