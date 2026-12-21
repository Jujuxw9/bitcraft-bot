using BitcraftBot.Perception.Screen;
using BitcraftBot.Server.Aim;
using BitcraftBot.Server.World;

namespace BitcraftBot.Tests;

// v0.5.5 (D-124) : premier coup de hache calculé. Le chariot est toujours là : cas normal de ces tests.
public class V0505Tests
{
    private const int W = 1920, H = 1080;
    private static readonly ServerPosition Me = new(300, 300);

    private static GroundMap Flat()
    {
        var chunks = new List<TerrainChunk>();
        for (var x = 2; x <= 4; x++)
        {
            for (var z = 2; z <= 4; z++)
            {
                chunks.Add(new TerrainChunk(TerrainChunk.IndexOf(x, z), x, z, 1, new uint[TerrainChunk.Cells], new uint[TerrainChunk.Cells],
                    Enumerable.Repeat((short)20, TerrainChunk.Cells).ToArray(), new short[TerrainChunk.Cells]));
            }
        }
        return new GroundMap(chunks);
    }

    private static GameCamera Camera(double heading, bool cart = true)
    {
        var (x, z) = WorldGeometry.OfMoving(Me);
        return new GameCamera(new WorldPoint(x, 20, z), heading, cart);
    }

    private static NearbyResource Tree(ulong id, int x, int z, string name = "Young Pine Tree", int tier = 4) =>
        new(id, WildTrees.IdOf(name), name, tier, "Tree", new ServerPosition(x, z), 0) { ScreenDistance = new ServerPosition(x, z).ScreenDistanceTo(Me) };

    private static bool Hud(double x, double y) => HoverOutline.IsInterface(x / W, y / H);

    private static TrunkChoice? Choose(GameCamera camera, ulong wanted, params NearbyResource[] trees) =>
        TrunkAim.Choose(camera, Flat(), trees, wanted, t => t.Tier == 4, TrunkAim.Forbidden(camera, Flat(), [Me], W, H), W, H, Hud);

    // Des arbres tout autour, dans toutes les directions : jamais un point sur le chariot, le personnage ou l'interface.
    [Fact]
    public void Jamais_un_point_sur_le_chariot()
    {
        var checkedPoints = 0;
        for (var heading = 0; heading < 360; heading += 15)
        {
            var camera = Camera(heading);
            var zones = TrunkAim.Forbidden(camera, Flat(), [Me], W, H);
            // Le chariot tiré est au milieu de l'écran, un peu sous le centre.
            Assert.Contains(zones, z => z.Contains(960, 620));
            for (var dx = -10; dx <= 10; dx++)
            {
                for (var dz = -10; dz <= 10; dz++)
                {
                    foreach (var (x, y) in Choose(camera, 1, Tree(1, 300 + dx, 300 + dz))?.Points ?? [])
                    {
                        checkedPoints++;
                        Assert.DoesNotContain(zones, z => z.Contains(x, y));
                        Assert.False(Hud(x, y));
                    }
                }
            }
        }
        Assert.True(checkedPoints > 1000);
    }

    // Chariot posé ailleurs, personnage à pied : sa place est interdite aussi.
    [Fact]
    public void Chariot_pose_a_cote_interdit_aussi()
    {
        var camera = Camera(0, cart: false);
        var parked = new ServerPosition(304, 304);
        var (x, z) = WorldGeometry.OfMoving(parked);
        var at = camera.Project(new WorldPoint(x, 22, z), W, H)!.Value;
        Assert.Contains(TrunkAim.Forbidden(camera, Flat(), [parked], W, H), zone => zone.Contains(at.X, at.Y));
    }

    [Fact]
    public void Arbre_devant_vise_en_son_milieu_d_abord()
    {
        var choice = Choose(Camera(0), 1, Tree(1, 300, 304))!;
        var (x, z) = WorldGeometry.OfFixed(new ServerPosition(300, 304));
        var at = Camera(0).Project(new WorldPoint(x, 28, z), W, H)!.Value;
        Assert.Equal(((int)Math.Round(at.X), (int)Math.Round(at.Y)), choice.Points[0]);
        Assert.InRange(choice.Points.Count, 4, TrunkAim.MaxPoints);
    }

    [Fact]
    public void Arbre_trop_loin_cache_ou_d_un_autre_palier()
    {
        // Voulu trop loin : le plus proche du même palier est pris, jamais un autre palier.
        Assert.Equal(2ul, Choose(Camera(0), 1, Tree(1, 300, 330), Tree(2, 302, 304), Tree(3, 298, 303, tier: 2))!.Tree.EntityId);
        Assert.Null(Choose(Camera(0), 1, Tree(1, 300, 330)));
        Assert.Null(Choose(Camera(0), 9, Tree(3, 300, 304, tier: 2)));
        // Juste derrière un gros tronc d'un autre palier : pas visé.
        Assert.Null(Choose(Camera(0), 1, Tree(1, 300, 308), Tree(3, 300, 304, "Mature Oak Tree", 1)));
        // Arbre déjà abattu.
        Assert.Null(Choose(Camera(0), 1, Tree(1, 300, 304) with { Health = 0 }));
    }

    // Tirer le chariot avant et après M : normal. Le prendre ou le lâcher : arrêt.
    [Theory]
    [InlineData(9ul, 9ul, InteractVerdict.Confirmed)]
    [InlineData(null, null, InteractVerdict.Confirmed)]
    [InlineData(null, 9ul, InteractVerdict.Mounted)]
    [InlineData(9ul, null, InteractVerdict.Mounted)]
    [InlineData(9ul, 8ul, InteractVerdict.Mounted)]
    public void Chariot_tire_avant_et_apres(ulong? before, ulong? after, InteractVerdict expected) =>
        Assert.Equal(expected, InteractCheck.Judge(5, null, 5, true, after, true, false, before));

    [Fact]
    public void Contour_d_arbre_ou_de_fougere()
    {
        Assert.Null(OutlineScan.WhyNotTree(new OutlineBox(900, 120, 1060, 560, 1200), 420, H));
        // Fougère ou chariot : le contour ne monte pas au-dessus de la souris.
        Assert.NotNull(OutlineScan.WhyNotTree(new OutlineBox(900, 390, 960, 450, 600), 420, H));
        Assert.NotNull(OutlineScan.WhyNotTree(new OutlineBox(900, 120, 1060, 560, 90), 420, H));
    }
}
