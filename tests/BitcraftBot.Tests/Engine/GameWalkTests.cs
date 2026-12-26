using BitcraftBot.Engine;
using BitcraftBot.Server.World;

namespace BitcraftBot.Tests.EngineTests;

// 27/12 : chemin que le jeu trouve seul en un clic sur la grande carte.
public class GameWalkTests
{
    private static readonly Func<int, int, (short Elevation, short Water)?> Flat = (_, _) => ((short)10, (short)0);

    // Vrai relief de Riverwood autour du départ et de l'arbre de l'essai de Julien (~ : eau profonde).
    private static Func<int, int, (short Elevation, short Water)?> Riverwood()
    {
        var rows = File.ReadAllLines(Path.Combine(AppContext.BaseDirectory, "Engine", "riverwood-falaise-27-12.txt"))
            .ToDictionary(l => int.Parse(l.Split(':')[0]), l => l.Split(':')[1].Split(' ', StringSplitOptions.RemoveEmptyEntries));
        return (e, n) => rows.TryGetValue(n, out var r) && e >= 6780 && e - 6780 < r.Length
            ? r[e - 6780] == "~" ? ((short)100, (short)120) : (short.Parse(r[e - 6780]), (short)0)
            : null;
    }

    // L'essai : 20 clics de 1 à 4 cases sans arriver. Maintenant : quelques clics, chaque pas du détour praticable avec le chariot.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void TheTrialTreeBehindTheCliffTakesAFewClicks(bool cart)
    {
        var cell = Riverwood();
        var (east, north) = (6800.0, 9389.0);
        var goal = (E: 6814, N: 9424);
        var clicks = 0;
        while (TripLegs.Dist(east, north, goal.E, goal.N) > 3)
        {
            Assert.True(++clicks <= 8, "trop de clics");
            var path = HexPathfinder.Find(HexPathfinder.CellOf(east, north), goal, cell, new HexPathOptions { WithCart = cart, GoalTolerance = 1 });
            Assert.True(path.Found, path.Refusal);
            var straight = TripLegs.Next(path.Cells, east, north, cell);
            var leg = GameWalk.Next(path.Cells, east, north, cell, cart, straight?.PathIndex ?? -1) ?? straight;
            Assert.NotNull(leg);
            var at = HexPathfinder.CellOf(east, north);
            foreach (var c in leg.Route ?? [])
            {
                Assert.Equal(1, HexPathfinder.Distance(at, c));
                Assert.InRange(Math.Abs(cell(c.E, c.N)!.Value.Elevation - cell(at.E, at.N)!.Value.Elevation), 0, cart ? 5 : 6);
                at = c;
            }
            (east, north) = (leg.East, leg.North);
        }
    }

    [Fact]
    public void AWallTooWideForTheGameIsRefused()
    {
        // Mur de 60 cases de large entre les deux : hors de la zone que le jeu regarde.
        Func<int, int, (short Elevation, short Water)?> cell = (e, n) => n == 5 && Math.Abs(e) <= 30 ? ((short)60, (short)0) : ((short)10, (short)0);
        Assert.Null(GameWalk.Path((0, 0), (0, 10), cell, withCart: true));
        // Le même mur, étroit : contourné.
        cell = (e, n) => n == 5 && Math.Abs(e) <= 2 ? ((short)60, (short)0) : ((short)10, (short)0);
        var path = GameWalk.Path((0, 0), (0, 10), cell, withCart: true);
        Assert.NotNull(path);
        Assert.DoesNotContain(path, c => cell(c.E, c.N)!.Value.Elevation == 60);
    }

    [Fact]
    public void OnFootNoShortcutMaySwim()
    {
        // À pied, le jeu nage pour couper : refusé dès qu'un raccourci traverse l'eau profonde ; avec le chariot, il contourne.
        Func<int, int, (short Elevation, short Water)?> cell = (e, n) => n == 5 && Math.Abs(e) <= 2 ? ((short)10, (short)20) : ((short)10, (short)0);
        Assert.Null(GameWalk.Path((0, 0), (0, 10), cell, withCart: false));
        Assert.NotNull(GameWalk.Path((0, 0), (0, 10), cell, withCart: true));
    }

    [Fact]
    public void ADangerSpotOnAPossibleShortcutIsRefused()
    {
        Assert.NotNull(GameWalk.Path((0, 0), (12, 0), Flat, withCart: true));
        Assert.Null(GameWalk.Path((0, 0), (12, 0), Flat, withCart: true, forbidden: c => HexPathfinder.Distance(c, (6, 0)) <= 1));
    }

    // Pendant un détour, s'éloigner du but n'est pas être bloqué ; ne plus marcher l'est.
    [Fact]
    public void AWindingWalkIsStuckOnlyWhenItStops()
    {
        var t0 = new DateTime(2026, 12, 27, 0, 0, 0);
        var guard = new TravelGuard(0, 20, 60, t0, winding: true);
        for (var i = 1; i <= 20; i++)
        {
            Assert.Equal(TravelState.EnRoute, guard.Update(t0.AddSeconds(i), i * 1.5, 0, 100, t0.AddSeconds(i)));
        }
        var last = TravelState.EnRoute;
        for (var i = 21; i <= 60 && last == TravelState.EnRoute; i++)
        {
            last = guard.Update(t0.AddSeconds(i), 30, 0, 100, t0.AddSeconds(i));
        }
        Assert.Equal(TravelState.Bloque, last);
    }
}
