using BitcraftBot.Perception.Capture;
using BitcraftBot.Perception.Hud;
using BitcraftBot.Server.World;
using Xunit;

namespace BitcraftBot.Tests;

// v0.4.55 (D-111, ligne 11 du 07/12) : P9 coordonnées exactes ; P17 couleurs du panneau de la cible ;
// P18 coordonnées et région sous la souris (grande carte) ; D-100 couleurs officielles de la carte.
public class V0455Tests
{
    // ----- P9 : formule exacte du jeu (MinimapArea.cs) -----

    [Theory]
    // Case entière (306, 306) → N 102, E 102.
    [InlineData(306.0, 306.0, 102, 102)]
    // Relevé réel de l'essai v0.3.9 (identique à l'ancienne formule).
    [InlineData(20121.8, 26708.9, 8903, 6707)]
    // Division entière : Ox 20099 → E 6699 (x ÷ 3 arrondi aurait donné 6700).
    [InlineData(20099.0, 26716.0, 8905, 6699)]
    // Petite case 8 → N 2 et pas 3 (8 ÷ 3 = 2,67 arrondi à 3 par l'ancienne formule).
    [InlineData(8.0, 8.0, 2, 2)]
    // Case entière sur une ligne impaire (ressource de location_state) : case ÷ 3, sans arrondi hexagonal.
    [InlineData(26781.0, 20121.0, 6707, 8927)]
    // Position flottante du personnage dans cette même case : même résultat.
    [InlineData(26781.4, 20121.0, 6707, 8927)]
    // Position flottante plus loin : case (26782, 20123) par l'arrondi hexagonal → E 8927, N 6707.
    [InlineData(26782.9, 20123.2, 6707, 8927)]
    public void Coordonnees_du_HUD_comme_le_jeu(double x, double z, int north, int east)
    {
        Assert.Equal((north, east), HudCoordinates.FromServer(x, z));
        var p = new ServerPosition(x, z);
        Assert.Equal($"N {north}, E {east}", p.ScreenText);
    }

    [Fact]
    public void Petite_case_par_arrondi_hexagonal()
    {
        // Position pile au centre d'une case : la case elle-même.
        Assert.Equal((100, 50), HudCoordinates.SmallTile(100, 50));
        // Un peu à côté du centre : même case.
        Assert.Equal((100, 50), HudCoordinates.SmallTile(100.3, 50.2));
        // Les coordonnées continues (distances, carte) ne changent pas.
        Assert.Equal(100 / 3.0, new ServerPosition(100, 50).ScreenEast, 6);
    }

    // ----- P17 : couleurs officielles des deux thèmes -----

    [Fact]
    public void Couleurs_officielles_des_deux_themes()
    {
        Assert.Equal(((byte)0xE9, (byte)0xDF, (byte)0xC4), HudLayout.CreamPanelColor);
        Assert.Equal(((byte)0x2E, (byte)0x2B, (byte)0x3B), HudLayout.DarkPanelColor);
        var first = HudLayout.DarkTargetPanelProbes[0];
        Assert.Equal(HudLayout.DarkPanelColor, (first.R, first.G, first.B));
    }

    [Fact]
    public void Theme_clair_officiel_reconnu()
    {
        var c = HudLayout.CreamPanelColor;
        Assert.Equal(TargetPanelStyle.Cream, BarReader.GetTargetPanelStyle(Filled(c.R, c.G, c.B)));
    }

    [Fact]
    public void Theme_sombre_officiel_reconnu_avec_son_cadre()
    {
        var frame = Filled(0, 0, 0);
        foreach (var (x, y, r, g, b) in HudLayout.DarkTargetPanelProbes)
        {
            Set(frame, x, y, r, g, b);
        }
        Assert.Equal(TargetPanelStyle.Dark, BarReader.GetTargetPanelStyle(frame));
        // Fond sombre uni partout (menu plein écran) : pas un panneau de cible.
        var d = HudLayout.DarkPanelColor;
        Assert.Equal(TargetPanelStyle.None, BarReader.GetTargetPanelStyle(Filled(d.R, d.G, d.B)));
    }

    // ----- P18 : la barre donne la région et les coordonnées sous la souris -----

    [Fact]
    public void Barre_region_et_coordonnees_sous_la_souris()
    {
        const string bar = "Keldan (R18) | (8918, 6700)";
        Assert.Equal((8918, 6700), MapScale.ParseMouseCoordinates(bar));
        Assert.Equal(("Keldan", 18), MapScale.ParseMouseRegion(bar));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("Set destination")]
    [InlineData("(8918, 6700)")]
    [InlineData("Keldan (R99) | (8918, 6700)")]
    public void Region_illisible_refusee(string? text) => Assert.Null(MapScale.ParseMouseRegion(text));

    // ----- D-100 : couleurs officielles de la carte -----

    [Theory]
    [InlineData(1u, 0x3D, 0x46, 0x2F)]  // Forêt calme
    [InlineData(2u, 0x34, 0x3A, 0x28)]  // Bois de pins
    [InlineData(7u, 0x6F, 0x65, 0x4B)]  // Désert
    [InlineData(16u, 0x2D, 0x4C, 0x1B)] // Canopée tropicale
    [InlineData(18u, 0x47, 0x45, 0x7B)] // Océan inexploré
    public void Biomes_aux_couleurs_officielles(uint biome, int r, int g, int b)
    {
        var c = TerrainColors.BiomeColor(biome, 128);
        Assert.Equal((r, g, b), ((int)c.R, (int)c.G, (int)c.B));
    }

    [Fact]
    public void Eau_peu_profonde_a_la_couleur_officielle()
    {
        // Eau juste au-dessus du sol, terrain plat, zone découverte : #2F374D.
        var cell = TerrainColors.Cell(1, 128, 10, 10 + 0, 1, true);
        Assert.NotEqual(0xFF2F374Du, cell); // eau == sol : pas de l'eau
        var water = TerrainColors.Cell(1, 128, 10, 11, 1, true);
        var (wr, wg, wb) = ((water >> 16) & 0xFF, (water >> 8) & 0xFF, water & 0xFF);
        Assert.InRange((int)wr, 0x2F - 4, 0x2F);
        Assert.InRange((int)wg, 0x37 - 4, 0x37);
        Assert.InRange((int)wb, 0x4D - 4, 0x4D);
    }

    private static Frame Filled(byte r, byte g, byte b)
    {
        const int w = 1300, h = 100;
        var pixels = new byte[w * h * 4];
        for (var i = 0; i < pixels.Length; i += 4)
        {
            pixels[i] = b;
            pixels[i + 1] = g;
            pixels[i + 2] = r;
            pixels[i + 3] = 255;
        }
        return new Frame { Pixels = pixels, Width = w, Height = h, CapturedAt = DateTime.Now, Source = new ScreenRect(0, 0, w, h) };
    }

    private static void Set(Frame f, int x, int y, byte r, byte g, byte b)
    {
        var i = (y * f.Width + x) * 4;
        f.Pixels[i] = b;
        f.Pixels[i + 1] = g;
        f.Pixels[i + 2] = r;
    }
}
