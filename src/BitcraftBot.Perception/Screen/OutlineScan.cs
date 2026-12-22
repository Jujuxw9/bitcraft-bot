using BitcraftBot.Perception.Capture;

namespace BitcraftBot.Perception.Screen;

// v0.4.50 (P3, D-106) : lecture fine du contour après un survol, d'après le code du jeu (OutlineManager) :
// - couleurs officielles : vert (0,164,23) = utilisable, rouge (147,16,16) = refusé (outil ou niveau manquant),
//   orange (197,139,22) = sans colonie ou place passager, bleu (84,109,125) = personnage non joueur ;
//   alpha 0,835 et 2 px de large. Le vert mesuré en jeu (22/11 : vert 160 à 210) est plus vif que la couleur officielle :
//   le rendu final (Linework) n'est pas dans le dépôt. Les tolérances couvrent donc 0,9 à 1,25 fois la couleur officielle ;
// - survoler une ressource met AUSSI en vert les déployables du joueur à 15 cases au plus (le chariot) : les pixels
//   verts sont donc séparés en taches (composantes connexes), et seule la tache sous la souris compte.
// Seuls les pixels qui ont changé depuis l'image de départ (sans survol) sont comptés, 1 pixel sur 4.
public static class OutlineScan
{
    // Pas d'échantillonnage (pixels) : 1 pixel sur 4.
    public const int Step = 2;

    // Deux pixels échantillonnés sont dans la même tache s'ils sont à 2 pas au plus (trait de 2 px, anticrénelage).
    public const int Link = 2;

    // Tache verte plus petite : bruit, ou fougère (≈ 8 fois plus petite qu'un arbre ; tronc mesuré le 22/11 : 1 246).
    public const int MinBlobCount = 200;

    // Une ressource connue autre qu'un arbre (fougère…) dans la direction du contour : la tache doit être au moins
    // aussi grande (sinon c'est sans doute elle qui est survolée).
    public const int FernSafeCount = 500;

    // Contour rouge, orange ou bleu apparu (pixels comptés) : l'objet survolé est refusé, pas de M.
    public const int RefusedColorCount = 120;

    // La tache sous la souris : sa boîte, agrandie de cette marge (pixels), contient le point survolé.
    public const int NearMargin = 40;

    // Rouge du contour (147,16,16).
    public static bool IsOutlineRed(int r, int g, int b) =>
        r >= 115 && r <= 200 && g <= 60 && b <= 60 && r - g >= 80 && Math.Abs(g - b) <= 25;

    // Orange du contour (197,139,22).
    public static bool IsOutlineOrange(int r, int g, int b) =>
        r >= 160 && g >= 105 && g <= 185 && b <= 70 && r - g >= 30 && r - g <= 90;

    // Bleu du contour (84,109,125) : gris bleu, écarts entre canaux étroits.
    public static bool IsOutlineBlue(int r, int g, int b) =>
        r >= 66 && r <= 125 && g >= 88 && g <= 150 && b >= 100 && b <= 170 && g - r >= 12 && g - r <= 38 && b - g >= 6 && b - g <= 30;

    // Analyse d'une image prise pendant le survol, comparée à l'image de départ.
    // colours (E-011, roches) : carré de l'écran où compter le rouge, l'orange et le bleu ; null = partout, comme pour les arbres.
    // Une roche fait un petit contour : le bruit bleu d'une forêt sombre, compté sur tout l'écran, la ferait toujours refuser.
    public static OutlineScanResult Analyze(Frame frame, Frame? baseline, OutlineBox? colours = null)
    {
        var compare = baseline is { } b0 && b0.Width == frame.Width && b0.Height == frame.Height && b0.Stride == frame.Stride ? b0.Pixels : null;
        var w = frame.Width;
        var h = frame.Height;
        var gw = (w + Step - 1) / Step;
        var gh = (h + Step - 1) / Step;
        var green = new bool[gw * gh];
        int red = 0, orange = 0, blue = 0;
        var px = frame.Pixels;
        for (var gy = 0; gy < gh; gy++)
        {
            var y = gy * Step;
            var fy = y / (double)h;
            if (fy < 0.11 || fy > 0.74)
            {
                continue;
            }
            var row = y * frame.Stride;
            for (var gx = 0; gx < gw; gx++)
            {
                var x = gx * Step;
                if (HoverOutline.IsInterface(x / (double)w, fy))
                {
                    continue;
                }
                var i = row + x * 4;
                int b = px[i], g = px[i + 1], r = px[i + 2];
                int ob = 0, og = 0, or = 0;
                if (compare is not null)
                {
                    (ob, og, or) = (compare[i], compare[i + 1], compare[i + 2]);
                }
                if (HoverOutline.IsOutlineGreen(r, g, b))
                {
                    if (compare is null || !HoverOutline.IsOutlineGreen(or, og, ob))
                    {
                        green[gy * gw + gx] = true;
                    }
                }
                else if (colours is { } zone && (x < zone.MinX || x > zone.MaxX || y < zone.MinY || y > zone.MaxY))
                {
                }
                else if (IsOutlineRed(r, g, b))
                {
                    if (compare is null || !IsOutlineRed(or, og, ob))
                    {
                        red++;
                    }
                }
                else if (IsOutlineOrange(r, g, b))
                {
                    if (compare is null || !IsOutlineOrange(or, og, ob))
                    {
                        orange++;
                    }
                }
                else if (IsOutlineBlue(r, g, b) && (compare is null || !IsOutlineBlue(or, og, ob)))
                {
                    blue++;
                }
            }
        }
        return new OutlineScanResult(Blobs(green, gw, gh), red, orange, blue);
    }

    // Composantes connexes des pixels verts (pas de Link cases), en coordonnées de l'image. Plus grande d'abord.
    private static IReadOnlyList<OutlineBox> Blobs(bool[] green, int gw, int gh)
    {
        var seen = new bool[green.Length];
        var blobs = new List<OutlineBox>();
        var stack = new Stack<int>();
        for (var start = 0; start < green.Length; start++)
        {
            if (!green[start] || seen[start])
            {
                continue;
            }
            int minX = int.MaxValue, minY = int.MaxValue, maxX = -1, maxY = -1, count = 0;
            seen[start] = true;
            stack.Push(start);
            while (stack.Count > 0)
            {
                var k = stack.Pop();
                var cx = k % gw;
                var cy = k / gw;
                count++;
                minX = Math.Min(minX, cx);
                maxX = Math.Max(maxX, cx);
                minY = Math.Min(minY, cy);
                maxY = Math.Max(maxY, cy);
                for (var dy = -Link; dy <= Link; dy++)
                {
                    var ny = cy + dy;
                    if (ny < 0 || ny >= gh)
                    {
                        continue;
                    }
                    for (var dx = -Link; dx <= Link; dx++)
                    {
                        var nx = cx + dx;
                        if (nx < 0 || nx >= gw)
                        {
                            continue;
                        }
                        var n = ny * gw + nx;
                        if (green[n] && !seen[n])
                        {
                            seen[n] = true;
                            stack.Push(n);
                        }
                    }
                }
            }
            blobs.Add(new OutlineBox(minX * Step, minY * Step, maxX * Step, maxY * Step, count));
        }
        return blobs.OrderByDescending(b => b.Count).ToList();
    }

    // v0.4.51 (vérif de la ligne 5) : miette verte (herbe, feuilles qui bougent) ignorée. Une fougère (≈ 150) reste
    // au-dessus, pour être refusée ensuite par sa taille.
    public const int NoiseCount = 30;

    // Tache sous la souris : boîte (agrandie de NearMargin) qui contient le point, miettes ignorées ; une boîte qui
    // contient le point sans marge passe d'abord (le centre d'un arbre est loin du tronc survolé), puis la plus proche.
    public static OutlineBox? Near(OutlineScanResult scan, int x, int y) =>
        scan.Blobs
            .Where(b => b.Count >= NoiseCount)
            .Where(b => x >= b.MinX - NearMargin && x <= b.MaxX + NearMargin && y >= b.MinY - NearMargin && y <= b.MaxY + NearMargin)
            .OrderBy(b => x >= b.MinX && x <= b.MaxX && y >= b.MinY && y <= b.MaxY ? 0 : 1)
            .ThenBy(b => Math.Abs(b.CenterX - x) + Math.Abs((b.MinY + b.MaxY) / 2.0 - y))
            .FirstOrDefault();

    // Raison de ne pas appuyer à cause de la couleur (rouge, orange, bleu). null = rien de refusé.
    public static string? RefusedColor(OutlineScanResult scan)
    {
        if (scan.Red >= RefusedColorCount)
        {
            return $"contour rouge ({scan.Red} pixels) : outil ou niveau manquant";
        }
        if (scan.Orange >= RefusedColorCount)
        {
            return $"contour orange ({scan.Orange} pixels) : objet sans colonie ou place passager";
        }
        if (scan.Blue >= RefusedColorCount)
        {
            return $"contour bleu ({scan.Blue} pixels) : personnage non joueur";
        }
        return null;
    }

    // v0.5.11 (essai du 21/12, forêt sombre de Pine Woods) : les ombres et feuilles qui bougent entre l'image de référence et
    // l'image du survol tombent dans la plage du bleu (140 à 200 pixels) alors que le jeu entoure bien l'arbre en vert : 8 survols
    // refusés de suite sur un arbre à 1,2 case. Le jeu n'entoure qu'un objet à la fois : une grande tache verte sous la souris,
    // plus grande que le bleu compté, prouve que l'objet survolé est l'arbre ; le bleu est alors du bruit. Rouge et orange : inchangés.
    public static string? RefusedColorAt(OutlineScanResult scan, int x, int y)
    {
        if (scan.Red < RefusedColorCount && scan.Orange < RefusedColorCount && scan.Blue >= RefusedColorCount
            && Near(scan, x, y) is { } green && green.Count >= MinBlobCount && green.Count > scan.Blue)
        {
            return null;
        }
        return RefusedColor(scan);
    }

    // v0.5.5 : le contour est-il bien celui d'un arbre ? Il monte loin au-dessus de la souris, même quand le jeu cache la cime
    // (Julien, 13/12). Fougère, buisson ou objet au sol : petit, ou entièrement autour de la souris. null = c'est bon.
    public static string? WhyNotTree(OutlineBox box, int hoverY, int height)
    {
        if (box.Count < MinBlobCount)
        {
            return $"trop petit ({box.Count} pixels)";
        }
        var above = hoverY - box.MinY;
        var reachesTop = box.MinY <= height * 0.13;
        return above >= height * 0.07 || reachesTop ? null : $"il ne monte que de {above} pixels au-dessus de la souris (pas un arbre)";
    }

    // E-011 : taille du contour d'une roche, comparée à la taille calculée (à vérifier en jeu : le contour suit le modèle, un peu
    // plus grand ou plus petit que la forme cliquable). radius et reach : rayon et plus grande demi-longueur attendus, en pixels.
    public const int MinRockCount = NoiseCount;
    public const double RockSmallest = 0.35;
    public const double RockLargest = 2.5;
    // Part du tour attendu qui doit être vue (trait de 2 px, 1 pixel sur 4 : environ π × rayon pixels comptés).
    public const double RockPerimeter = 0.4;

    // Le contour est-il bien celui de la roche visée ? Souris dedans, et taille proche de la taille calculée. null = c'est bon.
    public static string? WhyNotRock(OutlineBox box, int x, int y, double radius, double reach, string what = "roche")
    {
        if (x < box.MinX || x > box.MaxX || y < box.MinY || y > box.MaxY)
        {
            return "la souris n'est pas dans le contour";
        }
        var least = Math.Max(MinRockCount, RockPerimeter * Math.PI * radius);
        if (box.Count < least)
        {
            return $"trop petit ({box.Count} pixels, {least:0} attendus au moins)";
        }
        var (min, max) = (2 * radius * RockSmallest, 2 * reach * RockLargest);
        return box.Width < min || box.Height < min ? $"{box.Width}×{box.Height} px : trop petit pour cette {what} ({min:0} px au moins)"
            : box.Width > max || box.Height > max ? $"{box.Width}×{box.Height} px : trop grand pour cette {what} ({max:0} px au plus)"
            : null;
    }
}

// Taches vertes apparues (plus grande d'abord) et pixels apparus des couleurs refusées.
public sealed record OutlineScanResult(IReadOnlyList<OutlineBox> Blobs, int Red, int Orange, int Blue);
