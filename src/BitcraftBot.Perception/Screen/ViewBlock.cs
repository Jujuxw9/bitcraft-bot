using BitcraftBot.Perception.Capture;

namespace BitcraftBot.Perception.Screen;

// Essai du 23/12 (Bois de pins, nuit) : deux premiers coups sur quatre ratés avec « aucun contour vert » alors que la visée était
// juste. Le feuillage d'un arbre collé à la caméra remplissait l'image : le jeu ne dessine pas le contour d'un arbre à travers le
// décor. Ni l'heure ni la couleur du vert n'étaient en cause (mêmes minutes, même nuit : contours bien reconnus ailleurs).
// Reconnu à l'uni : le feuillage vu de tout près est un aplat, sans aucun détail, là où se tient toujours le personnage ET au-dessus.
// Mesuré sur 37 images des essais du 12 au 23/12, de jour et de nuit : 83 % et plus d'aplat autour du personnage et 95 % au-dessus
// quand la vue est bouchée (7 images) ; 18 % et 36 % au plus quand elle est libre (30 images). À vérifier : vue bouchée de jour.
public static class ViewBlock
{
    // Côté d'un carreau et écart de couleur au plus dans un aplat (par canal, en 1920×1080).
    public const int Tile = 20;
    public const int FlatSpread = 4;
    public const double BodyShare = 0.6;
    public const double AboveShare = 0.8;

    public static bool IsBlocked(Frame frame) =>
        FlatShare(frame, 880 / 1920.0, 420 / 1080.0, 1040 / 1920.0, 640 / 1080.0) >= BodyShare
        && FlatShare(frame, 300 / 1920.0, 140 / 1080.0, 1480 / 1920.0, 440 / 1080.0) >= AboveShare;

    // Part des carreaux unis dans une zone de l'image (en parts de la largeur et de la hauteur).
    public static double FlatShare(Frame frame, double left, double top, double right, double bottom)
    {
        int x1 = (int)(right * frame.Width), y1 = (int)(bottom * frame.Height);
        int flat = 0, all = 0;
        for (var y = (int)(top * frame.Height); y + Tile <= y1; y += Tile)
        {
            for (var x = (int)(left * frame.Width); x + Tile <= x1; x += Tile)
            {
                all++;
                flat += IsFlat(frame, x, y) ? 1 : 0;
            }
        }
        return all == 0 ? 0 : flat / (double)all;
    }

    private static bool IsFlat(Frame frame, int x0, int y0)
    {
        Span<byte> min = [255, 255, 255];
        Span<byte> max = [0, 0, 0];
        for (var y = y0; y < y0 + Tile; y++)
        {
            for (var x = x0; x < x0 + Tile; x++)
            {
                var i = y * frame.Stride + x * 4;
                for (var c = 0; c < 3; c++)
                {
                    var v = frame.Pixels[i + c];
                    min[c] = Math.Min(min[c], v);
                    max[c] = Math.Max(max[c], v);
                    if (max[c] - min[c] > FlatSpread)
                    {
                        return false;
                    }
                }
            }
        }
        return true;
    }
}
