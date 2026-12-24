using System.Globalization;
using System.Text.RegularExpressions;

using BitcraftBot.Server.Aim;

namespace BitcraftBot.Server.World;

// v0.4.29 (T-10, étude memory/technique/deplacement-etude.md) : « Se déplacer ici ».
// Classes pures (sans écran ni clavier), testées dans V0429Tests.

// La barre du bas de la grande carte n'est pas une échelle : elle donne « Région (Rn) | (N, E) » sous la souris
// (P18, D-111 ; exemple « Keldan (R18) | (8918, 6700) »). L'échelle de la carte (cases par pixel) est calculée
// par le bot à partir de 3 lectures de ces coordonnées (centre, 200 px à droite, 200 px en bas), avec l'ordre des nombres.
public sealed record MapScale(bool FirstIsNorth, double CellsPerPixelX, double CellsPerPixelY, int CenterX, int CenterY,
    double CenterEast, double CenterNorth)
{
    public const int MaxCoordinate = 30_000;
    public const double MinCellsPerPixel = 0.01;
    // v0.4.35 (essai du 28/11) : 0,5 refusait le zoom habituel de Julien (≈ 0,9 case/pixel). Jusqu'à 1,5 case/pixel,
    // la visée à une case près reste possible (la barre est relue sous la souris et corrigée).
    public const double MaxCellsPerPixel = 1.5;

    // Écart permis entre les échelles en largeur et en hauteur (carte en hexagones : ≈ 0,87 lu le 28/11).
    public const double ScaleTolerance = 0.25;

    // Écart permis entre le centre de la carte et la position du serveur (le personnage peut encore marcher).
    public const int CenterTolerance = 8;

    private static readonly Regex Pair = new(@"\(\s*(\d{1,5})\s*[,.;]\s*(\d{1,5})\s*\)", RegexOptions.CultureInvariant);

    private static readonly Regex RegionPart = new(@"^\s*(?<name>[^|()]*?)\s*\(\s*R\s*(?<num>\d{1,2})\s*\)", RegexOptions.CultureInvariant);

    // v0.4.55 (P18) : région sous la souris (« Keldan (R18) | … » → « Keldan », 18). null si illisible. Lecture seule :
    // rien ne s'en sert encore pour agir.
    public static (string Name, int Number)? ParseMouseRegion(string? text)
    {
        if (string.IsNullOrWhiteSpace(text) || RegionPart.Match(text) is not { Success: true } m)
        {
            return null;
        }
        var number = int.Parse(m.Groups["num"].Value, CultureInfo.InvariantCulture);
        return number is >= 1 and <= 25 ? (m.Groups["name"].Value.Trim(), number) : null;
    }

    // Coordonnées sous la souris : les deux nombres de la barre, dans l'ordre affiché. null si illisible ou hors bornes.
    public static (int A, int B)? ParseMouseCoordinates(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return null;
        }
        var matches = Pair.Matches(text);
        if (matches.Count == 0)
        {
            return null;
        }
        var m = matches[^1];
        var a = int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture);
        var b = int.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture);
        if (a <= 0 || b <= 0 || a > MaxCoordinate || b > MaxCoordinate)
        {
            return null;
        }
        return (a, b);
    }

    // Calibration à partir de trois lectures : au centre, dx pixels à droite, dy pixels plus bas.
    // Vers la droite, E doit croître ; vers le bas, N doit décroître. Rend l'échelle ou la raison du refus.
    public static (MapScale? Scale, string? Refusal) Calibrate((int A, int B) center, (int A, int B) right, (int A, int B) down,
        int centerX, int centerY, int dx, int dy, ServerPosition? player = null, double maxCellsPerPixel = MaxCellsPerPixel)
    {
        if (dx <= 0 || dy <= 0)
        {
            return (null, "décalages de calibration invalides");
        }
        var rightDa = right.A - center.A;
        var rightDb = right.B - center.B;
        var downDa = down.A - center.A;
        var downDb = down.B - center.B;
        bool firstIsNorth;
        double eastPerPx;
        double northPerPx;
        // Cas 1 : (N, E) : à droite seul B change (croît), en bas seul A change (décroît).
        if (rightDb > 0 && downDa < 0 && Math.Abs(rightDa) <= Math.Max(1, rightDb / 10) && Math.Abs(downDb) <= Math.Max(1, -downDa / 10))
        {
            firstIsNorth = true;
            eastPerPx = rightDb / (double)dx;
            northPerPx = -downDa / (double)dy;
        }
        // Cas 2 : (E, N) : à droite seul A croît, en bas seul B décroît.
        else if (rightDa > 0 && downDb < 0 && Math.Abs(rightDb) <= Math.Max(1, rightDa / 10) && Math.Abs(downDa) <= Math.Max(1, -downDb / 10))
        {
            firstIsNorth = false;
            eastPerPx = rightDa / (double)dx;
            northPerPx = -downDb / (double)dy;
        }
        else
        {
            return (null, "lectures de la barre incohérentes (ordre des nombres non trouvé)");
        }
        if (Math.Abs(eastPerPx - northPerPx) > ScaleTolerance * Math.Max(eastPerPx, northPerPx))
        {
            return (null, $"échelles différentes en largeur et en hauteur ({eastPerPx:0.000} et {northPerPx:0.000} case/pixel)");
        }
        var scale = (eastPerPx + northPerPx) / 2;
        if (scale > maxCellsPerPixel)
        {
            return (null, $"carte trop dézoomée ({scale:0.00} case/pixel, {maxCellsPerPixel:0.0} au plus) : zoomer la grande carte du jeu à la molette, elle garde son zoom");
        }
        if (scale < MinCellsPerPixel)
        {
            return (null, "carte trop zoomée : zoom de la carte à régler à la main");
        }
        var east = firstIsNorth ? center.B : center.A;
        var north = firstIsNorth ? center.A : center.B;
        if (player is { } p && (Math.Abs(p.ScreenEast - east) > CenterTolerance || Math.Abs(p.ScreenNorth - north) > CenterTolerance))
        {
            return (null, $"centre de la carte (E {east}, N {north}) loin de la position du serveur ({p.ScreenText})");
        }
        return (new MapScale(firstIsNorth, eastPerPx, northPerPx, centerX, centerY, east, north), null);
    }

    // v0.4.36 : zoom voulu selon la distance du trajet. La cible doit tomber à ~180 pixels du centre
    // (loin de l'icône du personnage, assez de pixels par case pour viser à une case près).
    public const double IdealTargetPixels = 180;
    public const double MinTargetPixels = 90;
    public const double MaxTargetPixels = 380;
    public const double MaxAimCellsPerPixel = 0.5;
    // v0.4.37 (journal du 28/11) : à 0,02 case/pixel, les 200 pixels de la mesure ne font que 4 cases ;
    // l'arrondi de la barre donne alors 25 % d'erreur (refus « échelles différentes »). Zoom le plus fin visé : 0,05.
    public const double MinAimCellsPerPixel = 0.05;

    // Échelle (case/pixel) voulue pour un trajet de `distance` cases.
    public static double WantedScale(double distance) => Math.Min(MaxAimCellsPerPixel, Math.Max(MinAimCellsPerPixel, distance / IdealTargetPixels));

    // Vrai si l'échelle actuelle convient au trajet (cible ni collée au personnage, ni trop loin, visée assez fine).
    public static bool ScaleFits(double cellsPerPixel, double distance)
    {
        var pixels = distance / cellsPerPixel;
        return cellsPerPixel <= MaxAimCellsPerPixel && cellsPerPixel >= MinAimCellsPerPixel * 0.6 && pixels <= MaxTargetPixels
               && (pixels >= MinTargetPixels || cellsPerPixel <= MinAimCellsPerPixel * 1.5);
    }

    // Crans de molette à donner : `factor` = rapport d'échelle mesuré pour un cran vers le haut (≈ 0,8 si le haut zoome).
    // Positif = vers le haut. Borné à ±8.
    public static int NotchesFor(double current, double wanted, double factor)
    {
        if (factor <= 0 || Math.Abs(factor - 1) < 0.02)
        {
            return 0;
        }
        var n = Math.Log(wanted / current) / Math.Log(factor);
        return (int)Math.Clamp(Math.Round(n), -8, 8);
    }

    public double CellsPerPixel => (CellsPerPixelX + CellsPerPixelY) / 2;

    // Lecture de la barre → (E, N).
    public (int East, int North) ToEastNorth((int A, int B) read) => FirstIsNorth ? (read.B, read.A) : (read.A, read.B);

    // Case visée → point de l'écran.
    public (int X, int Y) ToScreen(double east, double north) =>
        ((int)Math.Round(CenterX + (east - CenterEast) / CellsPerPixelX),
         (int)Math.Round(CenterY - (north - CenterNorth) / CellsPerPixelY));

    // Correction après une lecture : nouveau point à partir du point actuel et de l'écart lu.
    public (int X, int Y) Correct((int X, int Y) current, (int East, int North) read, double east, double north) =>
        ((int)Math.Round(current.X + (east - read.East) / CellsPerPixelX),
         (int)Math.Round(current.Y - (north - read.North) / CellsPerPixelY));

    // Visée acceptée si l'écart est d'une case au plus dans les deux sens.
    public static bool OnTarget((int East, int North) read, double east, double north) =>
        Math.Abs(read.East - east) <= 1 && Math.Abs(read.North - north) <= 1;
}

// Vérification du trajet en ligne droite sur le relief gardé (règles du joueur, code serveur) :
// |écart de hauteur| ≥ 5 entre deux cases voisines = escalade (refusée) ; eau ≥ 5 de profondeur = nage (refusée).
public static class PathCheck
{
    public const int ClimbStep = 5;
    public const int SwimDepth = 5;
    public const double MaxDistance = 30;

    public sealed record Result(bool Allowed, string Detail, int ShallowWaterCells = 0)
    {
        public static Result Ok(int shallow) => new(true, shallow > 0 ? $"permis ({shallow} case(s) d'eau peu profonde)" : "permis", shallow);
    }

    // Grande case d'un point (coordonnées de l'écran) : arrondi hexagonal du jeu (HexCoordinates.from_position, le même que la visée).
    // Avant le 22/12, partie entière de E et de N : la case voisine était lue 6 fois sur 10.
    public static (int E, int N) CellOf(double east, double north)
    {
        var c = WorldGeometry.CellOfMoving(new ServerPosition(east * 3, north * 3));
        return (c.East, c.North);
    }

    // Centre d'une grande case : rangées impaires décalées d'une demi-case vers l'est.
    public static (double East, double North) CenterOf(int e, int n) => (e + ((n & 1) == 0 ? 0 : 0.5), n);

    // cell(E, N) rend (sol, eau) d'une grande case, null si son relief n'est pas connu.
    public static Result Check(double fromEast, double fromNorth, double toEast, double toNorth,
        Func<int, int, (short Elevation, short Water)?> cell, double maxDistance = MaxDistance)
    {
        var distance = Math.Sqrt((toEast - fromEast) * (toEast - fromEast) + (toNorth - fromNorth) * (toNorth - fromNorth));
        if (distance > maxDistance)
        {
            return new Result(false, $"trop loin pour l'instant ({distance:0} cases, {maxDistance:0} au plus)");
        }
        if (distance < 1)
        {
            return new Result(false, "déjà sur place");
        }
        // Ligne droite + deux parallèles à ± 1 case (le personnage dévie un peu) : les trois doivent passer.
        var nx = -(toNorth - fromNorth) / distance;
        var ny = (toEast - fromEast) / distance;
        var shallow = 0;
        foreach (var offset in new[] { 0.0, 1.0, -1.0 })
        {
            var r = CheckLine(fromEast + nx * offset, fromNorth + ny * offset, toEast + nx * offset, toNorth + ny * offset, cell);
            if (!r.Allowed)
            {
                return offset == 0 ? r : r with { Detail = r.Detail + " (à une case du trajet)" };
            }
            shallow = Math.Max(shallow, r.ShallowWaterCells);
        }
        return Result.Ok(shallow);
    }

    private static Result CheckLine(double fromEast, double fromNorth, double toEast, double toNorth,
        Func<int, int, (short Elevation, short Water)?> cell, bool leaveWater = false, double step = 0.5)
    {
        var distance = Math.Sqrt((toEast - fromEast) * (toEast - fromEast) + (toNorth - fromNorth) * (toNorth - fromNorth));
        var steps = Math.Max(1, (int)Math.Ceiling(distance / step));
        // leaveWater : vrai tant que le personnage n'est pas encore sorti de l'eau où il se trouve au départ.
        var leaving = leaveWater;
        int? waterLevel = null;
        (int E, int N)? previous = null;
        int? previousHeight = null;
        var shallow = 0;
        var seen = new HashSet<(int, int)>();
        for (var i = 0; i <= steps; i++)
        {
            var t = i / (double)steps;
            var (e, n) = CellOf(fromEast + (toEast - fromEast) * t, fromNorth + (toNorth - fromNorth) * t);
            if (previous == (e, n))
            {
                continue;
            }
            if (cell(e, n) is not { } c)
            {
                return new Result(false, $"relief inconnu (E {e}, N {n})");
            }
            var depth = c.Water - c.Elevation;
            if (depth >= SwimDepth)
            {
                if (leaving)
                {
                    // Nageur : à la hauteur de l'eau. Une berge trop haute reste une escalade.
                    previous = (e, n);
                    waterLevel = c.Water;
                    continue;
                }
                return new Result(false, $"eau profonde, nage (E {e}, N {n})");
            }
            if (waterLevel is { } level && c.Elevation - level >= ClimbStep)
            {
                return new Result(false, $"escalade nécessaire (berge de {c.Elevation - level} au-dessus de l'eau en E {e}, N {n})");
            }
            waterLevel = null;
            leaving = false;
            if (depth > 0 && seen.Add((e, n)))
            {
                shallow++;
            }
            // Hauteur pour le joueur : le sol (l'eau peu profonde ne porte pas).
            int height = c.Elevation;
            if (previousHeight is { } ph && Math.Abs(height - ph) >= ClimbStep)
            {
                return new Result(false, $"escalade nécessaire (écart de {Math.Abs(height - ph)} en E {e}, N {n})");
            }
            previous = (e, n);
            previousHeight = height;
        }
        // Parti de l'eau profonde et jamais sorti : refusé, l'arrivée doit être au sec.
        return leaving ? new Result(false, "eau profonde, nage (arrivée pas au sec)") : Result.Ok(shallow);
    }

    // Simulateur 22/12 : clic au sol (marche courte, fuite, replacement). Même interdits que Check (ni nage, ni escalade, ni
    // relief inconnu) sur toute la ligne, avec une marge plus fine : une demi-case de chaque côté, à partir d'une case du
    // départ (sinon plus rien ne serait permis au bord de l'eau). Personnage déjà dans l'eau profonde : il peut en sortir, tout
    // droit, sans jamais y retourner ; l'arrivée est toujours au sec.
    public const double GroundSide = 0.5;

    public static Result CheckGround(double fromEast, double fromNorth, double toEast, double toNorth,
        Func<int, int, (short Elevation, short Water)?> cell)
    {
        var distance = Distance(fromEast, fromNorth, toEast, toNorth);
        if (distance < 0.01)
        {
            return new Result(false, "déjà sur place");
        }
        var ue = (toEast - fromEast) / distance;
        var un = (toNorth - fromNorth) / distance;
        var center = CheckLine(fromEast, fromNorth, toEast, toNorth, cell, leaveWater: true, step: 0.2);
        if (!center.Allowed || distance <= 1)
        {
            return center;
        }
        // Les côtés ne partent de l'eau que si le personnage y est lui-même : au sec, une petite déviation ne doit jamais faire nager.
        var (startE, startN) = CellOf(fromEast, fromNorth);
        var swimming = cell(startE, startN) is { } start && start.Water - start.Elevation >= SwimDepth;
        foreach (var side in new[] { GroundSide, -GroundSide })
        {
            var r = CheckLine(fromEast + ue - un * side, fromNorth + un + ue * side, toEast - un * side, toNorth + ue * side, cell,
                leaveWater: swimming, step: 0.2);
            if (!r.Allowed)
            {
                return r with { Detail = r.Detail + " (à une demi-case du trajet)" };
            }
        }
        return center;
    }

    // Tronçon d'un trajet : Check, ou bien, au bord d'un danger (eau profonde, marche à escalader), un pas court par clic au sol
    // (ShortLeg cases au plus) qui ne s'approche pas du danger. Même règle pour le moteur et pour la fenêtre.
    public const double ShortLeg = 3;

    public static Result CheckLeg(double fromEast, double fromNorth, double toEast, double toNorth,
        Func<int, int, (short Elevation, short Water)?> cell, double maxDistance = MaxDistance)
    {
        var normal = Check(fromEast, fromNorth, toEast, toNorth, cell, maxDistance);
        var distance = Distance(fromEast, fromNorth, toEast, toNorth);
        if (normal.Allowed || distance is < 1 or > ShortLeg)
        {
            return normal;
        }
        var ground = CheckGround(fromEast, fromNorth, toEast, toNorth, cell);
        if (!ground.Allowed || DangerAt(toEast, toNorth, cell) < DangerAt(fromEast, fromNorth, cell) - 0.01)
        {
            return normal;
        }
        return ground with { Detail = $"{ground.Detail}, pas court au bord d'un danger" };
    }

    // Distance (cases) du point à l'eau profonde ou à la marche infranchissable la plus proche ; DangerSight = rien de plus près.
    public const double DangerSight = 3;

    public static double DangerAt(double east, double north, Func<int, int, (short Elevation, short Water)?> cell)
    {
        var (e0, n0) = CellOf(east, north);
        if (cell(e0, n0) is not { } here || here.Water - here.Elevation >= SwimDepth)
        {
            return 0;
        }
        var best = DangerSight;
        for (var e = e0 - 3; e <= e0 + 3; e++)
        {
            for (var n = n0 - 3; n <= n0 + 3; n++)
            {
                if (cell(e, n) is { } c && (c.Water - c.Elevation >= SwimDepth || Math.Abs(c.Elevation - here.Elevation) >= ClimbStep))
                {
                    var (ce, cn) = CenterOf(e, n);
                    var de = Math.Max(0, Math.Abs(ce - east) - 0.5);
                    var dn = Math.Max(0, Math.Abs(cn - north) - 0.5);
                    best = Math.Min(best, Math.Sqrt(de * de + dn * dn));
                }
            }
        }
        return best;
    }

    private static double Distance(double e1, double n1, double e2, double n2) =>
        Math.Sqrt((e2 - e1) * (e2 - e1) + (n2 - n1) * (n2 - n1));

    // Lecture d'une case dans le relief gardé.
    public static Func<int, int, (short Elevation, short Water)?> FromChunks(IEnumerable<TerrainChunk> chunks)
    {
        var byPos = chunks.Where(c => c.Dimension == TerrainChunk.Overworld).GroupBy(c => (c.ChunkX, c.ChunkZ)).ToDictionary(g => g.Key, g => g.First());
        return (e, n) =>
        {
            var (cx, cz) = TerrainChunk.ChunkOf(e, n);
            if (!byPos.TryGetValue((cx, cz), out var chunk))
            {
                return null;
            }
            var i = chunk.CellIndex(e - cx * TerrainChunk.Size, n - cz * TerrainChunk.Size);
            return (chunk.Elevations[i], chunk.WaterLevels[i]);
        };
    }
}

public enum TravelState
{
    EnRoute,
    Arrive,
    Bloque,
    TropLong,
    Danger,
    ATerre,
    LiaisonPerdue,
}

// Suivi d'un trajet à partir des instantanés du serveur : arrivée, blocage, temps maximum, danger (vie qui baisse), à terre.
public sealed class TravelGuard
{
    public const double ArrivalCells = 1.5;
    public static readonly TimeSpan StillForArrival = TimeSpan.FromSeconds(1);
    public static readonly TimeSpan StuckWindow = TimeSpan.FromSeconds(5);
    public const double StuckProgress = 0.5;
    public static readonly TimeSpan ServerSilence = TimeSpan.FromSeconds(5);

    private readonly double _targetEast;
    private readonly double _targetNorth;
    private readonly DateTime _start;
    private readonly List<(DateTime At, double Distance)> _history = [];
    private double? _lastHealth;
    private readonly ClimateCredit _climate = new();
    private DateTime? _stillSince;
    private (double E, double N)? _lastPos;

    public TravelGuard(double targetEast, double targetNorth, double distance, DateTime start)
    {
        _targetEast = targetEast;
        _targetNorth = targetNorth;
        _start = start;
        MaxDuration = TimeSpan.FromSeconds(10 + 2 * distance);
    }

    public TimeSpan MaxDuration { get; }

    public string Detail { get; private set; } = "";

    public double DistanceLeft(double east, double north) =>
        Math.Sqrt((east - _targetEast) * (east - _targetEast) + (north - _targetNorth) * (north - _targetNorth));

    // Un nouvel instantané (now = heure de lecture ; lastUpdate = dernière nouvelle du serveur).
    // climate : PlayerSnapshot.ClimateDamage ; une baisse due en entier au froid ou à la chaleur n'est pas un danger à fuir.
    public TravelState Update(DateTime now, double east, double north, double? health, DateTime lastUpdate, double climate = 0, double? maxHealth = null)
    {
        if (now - lastUpdate > ServerSilence)
        {
            Detail = "plus de nouvelles du serveur depuis 5 s";
            return TravelState.LiaisonPerdue;
        }
        if (health is { } h && h <= 0)
        {
            Detail = "vie à 0 (à terre)";
            return TravelState.ATerre;
        }
        var cold = health is { } read && _climate.Explains(_lastHealth, read, climate, maxHealth, new DateTimeOffset(now));
        if (health is { } h2 && _lastHealth is { } before && h2 < before - 0.01 && !cold)
        {
            Detail = $"vie qui baisse ({before:0} → {h2:0})";
            _lastHealth = h2;
            return TravelState.Danger;
        }
        if (health is not null)
        {
            _lastHealth = health;
        }
        var left = DistanceLeft(east, north);
        if (_lastPos is { } p && Math.Abs(p.E - east) < 0.05 && Math.Abs(p.N - north) < 0.05)
        {
            _stillSince ??= now;
        }
        else
        {
            _stillSince = null;
        }
        _lastPos = (east, north);
        if (left <= ArrivalCells && _stillSince is { } s && now - s >= StillForArrival)
        {
            Detail = $"arrivé à {left:0.0} case de la cible";
            return TravelState.Arrive;
        }
        if (now - _start > MaxDuration)
        {
            Detail = $"trajet trop long (plus de {MaxDuration.TotalSeconds:0} s)";
            return TravelState.TropLong;
        }
        _history.Add((now, left));
        _history.RemoveAll(x => now - x.At > StuckWindow + TimeSpan.FromSeconds(1));
        var old = _history.FirstOrDefault(x => now - x.At >= StuckWindow);
        if (old != default && old.Distance - left < StuckProgress && left > ArrivalCells)
        {
            Detail = $"bloqué : {left:0.0} cases restantes, moins de 0,5 case gagnée en 5 s";
            return TravelState.Bloque;
        }
        Detail = $"{left:0.0} cases restantes";
        return TravelState.EnRoute;
    }

    // Point de fuite : 10 cases à l'opposé d'une menace (ou du sens de marche).
    public static (double East, double North) FleePoint(double east, double north, double fromEast, double fromNorth, double cells = 10)
    {
        var dx = east - fromEast;
        var dy = north - fromNorth;
        var len = Math.Sqrt(dx * dx + dy * dy);
        if (len < 0.01)
        {
            return (east, north - cells);
        }
        return (east + dx / len * cells, north + dy / len * cells);
    }
}

// Voile du jeu déjà déconnecté (« Signed out », « You were signed out », « Failed to connect ») : son seul bouton (« Logout », « Ok ») ramène
// à l'écran de connexion. Jamais sur « Logged in elsewhere » ni sur la mort. Tout doit être lu : le titre ET un seul bouton.
public static class SignedOutChooser
{
    private static readonly string[] Titles = ["signedout", "failedtoconnect"];
    private static readonly string[] Buttons = ["logout", "ok", "okay", "quit"];
    // Annonce du serveur (AdminBroadcast, MainSceneController.cs) : titre et texte libres, un seul bouton, « Okay », ou « Quit » si le
    // serveur a déconnecté tout le monde. « Update required » (écran de connexion) : « Quit » aussi.
    private static readonly string[] AnnouncementButtons = ["okay", "quit"];
    private static readonly string[] OtherButtons = ["logout", "ok", "cancel", "yes", "no", "submit", "accept", "buy"];
    private static readonly string[] Never = ["elsewhere", "anotherlocation", "knockedout", "playernotification"];

    public static (int X, int Y)? Choose(IReadOnlyList<GetUpChooser.Word> lines)
    {
        var words = lines.Select(w => (Word: w, Text: new string(w.Text.Replace('0', 'o').Where(char.IsLetter).Select(char.ToLowerInvariant).ToArray()))).ToList();
        // « Go Home » et « Get Up » : des boutons, pas un mot dans une phrase (« get updates »).
        if (words.Any(w => Never.Any(w.Text.Contains) || w.Text.Length <= 12 && (w.Text.Contains("gohome") || w.Text.EndsWith("getup"))))
        {
            return null;
        }
        List<(GetUpChooser.Word Word, string Text)> buttons;
        if (words.Where(w => Titles.Any(w.Text.Contains)).ToList() is { Count: > 0 } titles)
        {
            var titleY = titles.Min(w => w.Word.CenterY);
            buttons = words.Where(w => Buttons.Contains(w.Text) && w.Word.CenterY > titleY).ToList();
        }
        else
        {
            // Titre inconnu : le seul bouton, un texte au-dessus de lui, rien en dessous.
            buttons = words.Where(w => AnnouncementButtons.Contains(w.Text)).ToList();
            if (buttons.Count == 0 || words.Any(w => OtherButtons.Contains(w.Text))
                || words.Any(w => w.Text.Length > 0 && w.Word.CenterY > buttons[0].Word.CenterY + 25)
                || !words.Any(w => w.Text.Length > 0 && w.Word.CenterY < buttons[0].Word.CenterY - 25))
            {
                return null;
            }
        }
        // Le même bouton peut être lu deux fois (texte clair, puis foncé).
        return buttons.Count > 0 && buttons.All(b => Math.Abs(b.Word.CenterX - buttons[0].Word.CenterX) <= 25 && Math.Abs(b.Word.CenterY - buttons[0].Word.CenterY) <= 25)
            ? (buttons[0].Word.CenterX, buttons[0].Word.CenterY) : null;
    }
}

// Fenêtre « à terre » : Get Up seulement, jamais Go Home (règles de la nuit §3).
public static class GetUpChooser
{
    public sealed record Word(string Text, int X, int Y, int Width, int Height)
    {
        public int CenterX => X + Width / 2;
        public int CenterY => Y + Height / 2;
    }

    // Rend le centre du texte « Get Up » SEULEMENT si « Go Home » est lu ailleurs, à plus de 100 px. Sinon null (ne rien cliquer).
    public static (int X, int Y)? Choose(IReadOnlyList<Word> lines)
    {
        var getUp = lines.Where(w => Normalize(w.Text).Contains("getup")).ToList();
        var goHome = lines.Where(w => Normalize(w.Text).Contains("gohome")).ToList();
        if (getUp.Count != 1 || goHome.Count != 1)
        {
            return null;
        }
        var g = getUp[0];
        var h = goHome[0];
        if (Normalize(g.Text).Contains("gohome"))
        {
            return null;
        }
        var dx = g.CenterX - h.CenterX;
        var dy = g.CenterY - h.CenterY;
        if (Math.Sqrt(dx * dx + dy * dy) <= 100)
        {
            return null;
        }
        return (g.CenterX, g.CenterY);
    }

    private static string Normalize(string s) => new(s.Where(char.IsLetter).Select(char.ToLowerInvariant).ToArray());
}
