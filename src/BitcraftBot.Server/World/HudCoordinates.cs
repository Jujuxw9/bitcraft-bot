namespace BitcraftBot.Server.World;

// v0.4.55 (P9, D-111) : coordonnées N et E du HUD calculées comme le jeu.
// Source : MinimapArea.cs (N = Oz / 3, E = Ox / 3, division entière) et HexCoordinates.FromPosition
// (position → case hexagonale par arrondi cubique, puis passage en coordonnées « offset » : Ox = iX + iZ / 2, Oz = iZ).
// x et z : position du serveur en petites cases (location_x / 1000, location_z / 1000).
public static class HudCoordinates
{
    public static (int North, int East) FromServer(double x, double z)
    {
        // Position entière = une case déjà connue (location_state des ressources et bâtiments, ou personnage arrêté) :
        // le jeu affiche directement case ÷ 3. Repasser par l'arrondi hexagonal décalerait les lignes impaires d'une case.
        var (ox, oz) = x == Math.Floor(x) && z == Math.Floor(z) ? ((int)x, (int)z) : SmallTile(x, z);
        return (oz / 3, ox / 3);
    }

    // Petite case (coordonnées offset) qui contient la position, comme le client du jeu.
    public static (int X, int Z) SmallTile(double x, double z)
    {
        // Coordonnées cubiques : cx = x − z/2, cy = −x − z/2, cz = z.
        var cx = x - z / 2;
        var cy = -x - z / 2;
        var cz = -cx - cy;
        // Mathf.RoundToInt de Unity arrondit au pair le plus proche quand on tombe pile au milieu.
        var ix = (int)Math.Round(cx, MidpointRounding.ToEven);
        var iy = (int)Math.Round(cy, MidpointRounding.ToEven);
        var iz = (int)Math.Round(cz, MidpointRounding.ToEven);
        if (ix + iy + iz != 0)
        {
            var dx = Math.Abs(cx - ix);
            var dy = Math.Abs(cy - iy);
            var dz = Math.Abs(cz - iz);
            if (dx > dy && dx > dz)
            {
                ix = -iy - iz;
            }
            else if (dz > dy)
            {
                iz = -ix - iy;
            }
        }
        // Division entière de C# (vers zéro), comme dans le jeu.
        return (ix + iz / 2, iz);
    }
}
