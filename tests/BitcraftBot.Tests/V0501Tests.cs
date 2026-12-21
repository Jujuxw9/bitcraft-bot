using BitcraftBot.Server.Aim;
using BitcraftBot.Server.World;
using Xunit;

namespace BitcraftBot.Tests;

// v0.5.1 : direction du personnage pendant une coupe avec le chariot. Mesures prises sur les images du 12/12 :
// direction de la caméra et place du personnage aux poignées, d'après la position des troncs à l'écran.
public class V0501Tests
{
    private static readonly ServerPosition Tree = new(300, 300);

    // Position du chariot pour que l'arbre soit à cette distance et dans cette direction.
    private static ServerPosition CartFacing(double distance, double bearing)
    {
        var (x, z) = WorldGeometry.OfFixed(Tree);
        var a = bearing * Math.PI / 180;
        return new ServerPosition((x - distance * Math.Sin(a)) / WorldGeometry.CellX, (z - distance * Math.Cos(a)) / WorldGeometry.CellZ);
    }

    // Dernier pas fini avant la lecture : seul LastMove donne sa direction.
    private static PlayerSnapshot Stopped(ServerPosition at, double walked, ulong? cart = 9, bool chopping = false, MoveSegment? move = null)
    {
        var a = walked * Math.PI / 180;
        return new PlayerSnapshot
        {
            Position = at,
            Destination = at,
            MountedOn = cart,
            LastMove = move ?? new MoveSegment(new ServerPosition(at.X - Math.Sin(a) / WorldGeometry.CellX, at.Z - Math.Cos(a) / WorldGeometry.CellZ), at),
            Resources = [new NearbyResource(5, 15, "Young Spruce Tree", 3, "Tree", Tree, 2)],
            Action = chopping ? new ActionInfo("Extract", 1, 1600, 5, null) : null,
        };
    }

    private static double Gap(double a, double b) => Math.Abs(((a - b + 540) % 360) - 180);

    [Theory]
    [InlineData(10.0, 300, 274, 324)] // image de 12:11:37
    [InlineData(10.8, 270, 299, 249)] // image de 12:11:52
    public void Coupe_avec_le_chariot_comme_sur_les_images(double distance, double bearing, double cart, double seen)
    {
        var heading = new HeadingTracker();
        heading.Update(Stopped(CartFacing(distance, bearing), cart, chopping: true));
        Assert.InRange(Gap(heading.Heading!.Value, seen), 0, 6);
        // L'ancien calcul (depuis le point du chariot) se trompait de plus de 20°.
        Assert.True(Gap(bearing, seen) > 20);
    }

    [Fact]
    public void La_direction_ne_derive_pas_pendant_la_coupe_puis_revient_dans_l_axe_du_chariot()
    {
        var heading = new HeadingTracker();
        var chop = Stopped(CartFacing(10, 300), 274, chopping: true);
        heading.Update(chop);
        var first = heading.Heading!.Value;
        for (var i = 0; i < 50; i++)
        {
            heading.Update(chop);
        }
        Assert.Equal(first, heading.Heading!.Value, 3);
        heading.Update(chop with { Action = null });
        Assert.InRange(Gap(heading.Heading!.Value, 274), 0, 6);
    }

    [Fact]
    public void Le_chariot_tourne_aussi_si_l_arbre_est_loin()
    {
        var heading = new HeadingTracker();
        heading.Update(Stopped(CartFacing(20, 0), 90, chopping: true));
        // Chariot puis personnage tournés vers l'arbre : il reste peu d'écart.
        Assert.InRange(Gap(heading.Heading!.Value, 0), 0, 10);
    }

    [Fact]
    public void A_pied_un_pas_court_deja_fini_change_la_direction()
    {
        var heading = new HeadingTracker();
        var at = new ServerPosition(310, 300);
        heading.Update(Stopped(at, 90, cart: null));
        heading.Update(Stopped(at, 180, cart: null));
        Assert.Equal(180, heading.Heading!.Value, 3);
    }
}
