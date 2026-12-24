using BitcraftBot.Server.World;
using Xunit;

namespace BitcraftBot.Tests.Engine;

// 24/12 (tests corsés, graine dure 74014) : la vérification d'un tronçon parcourt exactement chaque grande case traversée.
// Avant : un échantillon toutes les demi-cases sautait le coin d'une case, et le chariot passait une marche de 5.
public class PathCheckCellsTests
{
    private static Func<int, int, (short Elevation, short Water)?> Ground(Func<int, int, short> height) =>
        (e, n) => (height(e, n), (short)0);

    [Fact]
    public void Graine_74014_coin_saute_refuse()
    {
        // Le vrai tronçon de la nuit : de N -22, E -9 vers N -24, E -6 ; il effleure le coin de la case E -7, N -23 (marche de 5).
        var r = PathCheck.Check(-9, -22, -6, -24, Ground((e, n) => (e, n) == (-7, -23) ? (short)5 : (short)0));
        Assert.False(r.Allowed);
        Assert.Contains("escalade", r.Detail);
    }

    [Fact]
    public void Meme_trajet_plat_permis() =>
        Assert.True(PathCheck.Check(-9, -22, -6, -24, Ground((_, _) => 0)).Allowed);

    [Fact]
    public void Aucune_case_oubliee_et_voisines_a_la_suite()
    {
        var rng = new Random(74014);
        for (var k = 0; k < 3000; k++)
        {
            double e0 = rng.NextDouble() * 40 - 20, n0 = rng.NextDouble() * 40 - 20;
            double e1 = e0 + rng.NextDouble() * 30 - 15, n1 = n0 + rng.NextDouble() * 30 - 15;
            if (k % 5 == 0)
            {
                // Centres et bords exacts : sommets et bords longés.
                (e0, n0, e1, n1) = (Math.Round(e0 * 2) / 2, Math.Round(n0), Math.Round(e1 * 2) / 2, Math.Round(n1));
            }
            var cells = PathCheck.CellsCrossed(e0, n0, e1, n1);
            var all = cells.Select(c => c.Cell).Concat(cells.SelectMany(c => c.Touched)).ToHashSet();
            for (var i = 1; i < cells.Count; i++)
            {
                Assert.Equal(1, HexDistance(cells[i - 1].Cell, cells[i].Cell));
            }
            for (var i = 0; i <= 2000; i++)
            {
                var t = i / 2000.0;
                Assert.Contains(PathCheck.CellOf(e0 + (e1 - e0) * t, n0 + (n1 - n0) * t), all);
            }
        }
    }

    [Fact]
    public void Bord_longe_les_deux_cases_verifiees()
    {
        // Plein nord le long du bord entre E 0 et E 1 des rangées impaires : une marche de 5 sur l'une des deux cases est refusée.
        var r = PathCheck.Check(1, -7, 1, -11, Ground((e, n) => (n & 1) != 0 && e == 1 ? (short)5 : (short)0));
        Assert.False(r.Allowed);
    }

    [Fact]
    public void Passage_pres_d_un_sommet_refuse()
    {
        // Seconde nuit 74014 : le trajet effleure E -1, N -1 entre E 0, N -2 (−1) et E -1, N -2 (−6) ; le personnage passe de
        // l'une à l'autre directement (marche de 5) même si chaque case traversée est à moins de 5 de la suivante.
        Func<int, int, (short Elevation, short Water)?> h = (e, n) => ((e, n) switch
        {
            (0, -2) => (short)-1,
            (-1, -1) => (short)-4,
            (-1, -2) => (short)-6,
            _ => (short)-3,
        }, (short)-20);
        Assert.Equal(3, PathCheck.CellsCrossed(0.2, -1.8, -1.0, -1.55).Count);
        var r = PathCheck.Check(0.2, -1.8, -1.0, -1.55, h);
        Assert.False(r.Allowed);
        Assert.Contains("près d'un coin", r.Detail);
    }

    [Fact]
    public void Case_longee_puis_marche_vers_la_suivante_refusee()
    {
        // v0.5.25, coupe dur 74014 : le trajet longe le bord entre E -6, N -23 et E -5, N -22, puis entre en E -6, N -22. Le personnage
        // sur le bord peut passer de la case longée (−12) à la suivante (−17) : marche de 5. À −13, l'écart n'est que de 4 : permis.
        Func<int, int, (short Elevation, short Water)?> Relief(short longee) => (e, n) => ((e, n) switch
        {
            (-5, -23) => (short)-10,
            (-6, -23) => (short)-14,
            (-5, -22) => longee,
            (-6, -22) => (short)-17,
            _ => (short)-14,
        }, (short)-40);
        var r = PathCheck.Check(-4.5, -23, -6, -22, Relief(-12));
        Assert.False(r.Allowed);
        Assert.Contains("case longée", r.Detail);
        Assert.True(PathCheck.Check(-4.5, -23, -6, -22, Relief(-13)).Allowed);
    }

    private static int HexDistance((int E, int N) a, (int E, int N) b)
    {
        int ax = a.E - (int)Math.Floor(a.N / 2.0), bx = b.E - (int)Math.Floor(b.N / 2.0);
        int dx = bx - ax, dz = b.N - a.N, dy = -dx - dz;
        return Math.Max(Math.Abs(dx), Math.Max(Math.Abs(dy), Math.Abs(dz)));
    }
}
