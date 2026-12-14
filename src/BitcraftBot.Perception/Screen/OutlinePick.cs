namespace BitcraftBot.Perception.Screen;

// v0.4.43 (Julien, 02/12 : « il clique dès qu'il voit un truc vert ») : le jeu entoure du même vert tout objet utilisable
// (arbre, chariot, cuisine…). Le bot survole donc tout l'écran SANS appuyer sur M, note chaque contour vu, puis choisit :
// un contour n'est gardé que si l'objet connu par le serveur le plus proche dans cette direction est un arbre accepté,
// et s'il n'y a aucun véhicule du personnage (chariot, chèvre : toujours sortis, piège) de ce côté.
// Ménage du 14/12 : le choix du contour par direction (remplacé par la visée calculée, TrunkAim) est retiré ;
// seule reste la comparaison de deux contours (confirmation du survol).
public static class OutlinePick
{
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
}

public sealed record OutlineBox(int MinX, int MinY, int MaxX, int MaxY, int Count)
{
    public int Width => MaxX - MinX + 1;
    public int Height => MaxY - MinY + 1;
    public long Area => (long)Width * Height;
    public double CenterX => (MinX + MaxX) / 2.0;
}
