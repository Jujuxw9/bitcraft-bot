using BitcraftBot.Server.World;

namespace BitcraftBot.Server.Aim;

// Un point du monde, en unités du jeu : X vers l'est, Y vers le haut, Z vers le nord.
public readonly record struct WorldPoint(double X, double Y, double Z);

// Grande case du terrain (E, N), celle des hauteurs.
public readonly record struct LargeCell(int East, int North);

// v0.5.0 (D-116) : passage des positions du serveur au monde du jeu. Code du jeu : FloatHexTile, HexCoordinates,
// HexMetrics ; formules et contrôle sur captures : fiches 4 (2.2, 2.3) et 10 (2.2) de technique/client-profond.
public static class WorldGeometry
{
    // Petite case : 5,7735 unités entre deux voisines d'une ligne, 5 entre deux lignes.
    public const double CellX = 5.773502691896258;
    public const double CellZ = 5.0;

    // Profondeur d'eau à partir de laquelle le personnage nage.
    public const int SwimDepth = 5;

    // Ce qui bouge (personnage, chariot) : position fine, la demi-case des lignes impaires y est déjà comprise.
    public static (double X, double Z) OfMoving(ServerPosition p) => (p.X * CellX, p.Z * CellZ);

    // Ressource ou bâtiment : case entière, décalée d'une demi-case sur les lignes impaires.
    public static (double X, double Z) OfFixed(ServerPosition p) =>
        ((p.X + (((int)p.Z & 1) == 1 ? 0.5 : 0)) * CellX, p.Z * CellZ);

    // Cap en degrés (0 = nord, 90 = est).
    public static double Bearing((double X, double Z) from, (double X, double Z) to) =>
        (Math.Atan2(to.X - from.X, to.Z - from.Z) * 180 / Math.PI + 360) % 360;

    // Grande case d'une ressource (petite case entière).
    public static LargeCell CellOfFixed(ServerPosition p)
    {
        int x = (int)p.X, z = (int)p.Z;
        var hx = x - FloorDiv(z, 2);
        var big = (int)Math.Round(z / 3.0, MidpointRounding.AwayFromZero);
        return new LargeCell((int)Math.Round(hx / 3.0, MidpointRounding.AwayFromZero) + FloorDiv(big, 2), big);
    }

    // Grande case de ce qui bouge : arrondi cubique de la position (le serveur ne passe pas par la petite case).
    public static LargeCell CellOfMoving(ServerPosition p)
    {
        var (wx, wz) = OfMoving(p);
        var v = wz / 30.0;
        var x = wx / (2 * 8.660254037844386) - v;
        var y = -wx / (2 * 8.660254037844386) - v;
        var z = -x - y;
        double ix = Math.Round(x), iy = Math.Round(y), iz = Math.Round(z);
        if (ix + iy + iz != 0)
        {
            double dx = Math.Abs(x - ix), dy = Math.Abs(y - iy), dz = Math.Abs(z - iz);
            if (dx > dy && dx > dz)
            {
                ix = -iy - iz;
            }
            else if (dz > dy)
            {
                iz = -ix - iy;
            }
        }
        return new LargeCell((int)ix + FloorDiv((int)iz, 2), (int)iz);
    }

    private static int FloorDiv(int a, int b) => (int)Math.Floor(a / (double)b);
}

// Hauteurs du sol et de l'eau, d'après les morceaux de terrain gardés.
public sealed class GroundMap(IEnumerable<TerrainChunk> chunks)
{
    private readonly Dictionary<ulong, TerrainChunk> _chunks = chunks.GroupBy(c => c.Index).ToDictionary(g => g.Key, g => g.First());

    public (int Ground, int Water)? At(LargeCell c)
    {
        var (cx, cz) = TerrainChunk.ChunkOf(c.East, c.North);
        if (!_chunks.TryGetValue(TerrainChunk.IndexOf(cx, cz), out var chunk))
        {
            return null;
        }
        var i = (c.North - cz * TerrainChunk.Size) * TerrainChunk.Size + (c.East - cx * TerrainChunk.Size);
        return (chunk.Elevations[i], chunk.WaterLevels[i]);
    }

    // Hauteur des pieds du personnage : le sol, ou la surface de l'eau s'il nage.
    public double? PlayerHeight(LargeCell c) =>
        At(c) is not { } cell ? null : cell.Water - cell.Ground >= WorldGeometry.SwimDepth ? cell.Water - 0.5 : cell.Ground;
}
