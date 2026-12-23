namespace BitcraftBot.Server.Aim;

// v0.5.0 (D-116) : caméra du jeu juste après W. Réglages du jeu (Main Camera.prefab, WorldCameraState.cs) : 53 unités
// derrière le personnage, inclinée de 32°, champ vertical de 60°, regard posé 6 unités au-dessus des pieds.
// Contrôlé sur deux captures du 23/11 (fiche 4, 2.11). En conduite : 56,5 et 7,5.
public sealed record GameCamera(WorldPoint Feet, double Heading, bool Driving = false)
{
    private const double Tilt = 32 * Math.PI / 180;

    public double Distance => Driving ? 56.5 : 53;

    public double LookAbove => Driving ? 7.5 : 6;

    // Place de la caméra vue de dessus (X, Z) : derrière le personnage.
    public (double X, double Z) GroundSpot =>
        (Feet.X - Distance * Math.Cos(Tilt) * Math.Sin(Heading * Math.PI / 180), Feet.Z - Distance * Math.Cos(Tilt) * Math.Cos(Heading * Math.PI / 180));

    // Pixel d'un point du monde, et sa profondeur devant la caméra (null : derrière elle).
    public (double X, double Y, double Depth)? Project(WorldPoint p, int width, int height)
    {
        var dx = p.X - Feet.X;
        var dy = p.Y - Feet.Y - LookAbove;
        var dz = p.Z - Feet.Z;
        var c = Heading * Math.PI / 180;
        var ahead = dx * Math.Sin(c) + dz * Math.Cos(c);
        var right = dx * Math.Cos(c) - dz * Math.Sin(c);
        var depth = Distance + ahead * Math.Cos(Tilt) - dy * Math.Sin(Tilt);
        if (depth <= 0.3)
        {
            return null;
        }
        var up = ahead * Math.Sin(Tilt) + dy * Math.Cos(Tilt);
        var f = Focal(height);
        return (width / 2.0 + f * right / depth, height / 2.0 - f * up / depth, depth);
    }

    public static double Focal(int height) => height / 2.0 / Math.Tan(30 * Math.PI / 180);
}
