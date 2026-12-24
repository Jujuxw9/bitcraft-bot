using BitcraftBot.Perception.Capture;
using BitcraftBot.Perception.Screen;
using BitcraftBot.Server.World;
using Xunit;

namespace BitcraftBot.Tests;

// v0.4.56 (D-112, ligne 13 du 07/12) : P12 fenêtres par largeur (et thème sombre), voile plein écran = arrêt ;
// P13 heure du jeu et forêts sombres.
public class V0456Tests
{
    private const int W = 1920;
    private const int H = 1080;

    // Scène variée (dégradé de couleurs vives), comme un paysage de jour.
    private static Frame Scene()
    {
        var px = new byte[W * H * 4];
        for (var y = 0; y < H; y++)
        {
            for (var x = 0; x < W; x++)
            {
                var i = (y * W + x) * 4;
                px[i] = (byte)(x * 255 / W);
                px[i + 1] = (byte)(60 + y * 180 / H);
                px[i + 2] = (byte)((x + y) % 256);
                px[i + 3] = 255;
            }
        }
        return new Frame { Pixels = px, Width = W, Height = H, CapturedAt = DateTime.Now, Source = new ScreenRect(0, 0, W, H) };
    }

    private static Frame Uniform(byte r, byte g, byte b)
    {
        var f = Scene();
        Fill(f, 0, 0, W, H, r, g, b);
        return f;
    }

    private static void Fill(Frame f, int x0, int y0, int w, int h, byte r, byte g, byte b)
    {
        for (var y = y0; y < y0 + h; y++)
        {
            for (var x = x0; x < x0 + w; x++)
            {
                var i = (y * f.Width + x) * 4;
                f.Pixels[i] = b;
                f.Pixels[i + 1] = g;
                f.Pixels[i + 2] = r;
            }
        }
    }

    // Voile du jeu posé sur l'image : 0,8 × #1D1B22 + 0,2 × couleur d'origine.
    private static void Veil(Frame f)
    {
        var v = ScreenVeil.Color;
        for (var i = 0; i < f.Pixels.Length; i += 4)
        {
            f.Pixels[i] = (byte)Math.Round(0.8 * v.B + 0.2 * f.Pixels[i]);
            f.Pixels[i + 1] = (byte)Math.Round(0.8 * v.G + 0.2 * f.Pixels[i + 1]);
            f.Pixels[i + 2] = (byte)Math.Round(0.8 * v.R + 0.2 * f.Pixels[i + 2]);
        }
    }

    // ----- P12 : voile plein écran -----

    [Fact]
    public void Voile_sur_une_scene_reconnu()
    {
        var f = Scene();
        Assert.False(ScreenVeil.IsVeiled(f));
        Veil(f);
        Assert.True(ScreenVeil.IsVeiled(f));
    }

    [Fact]
    public void Voile_sur_un_ecran_blanc_ou_noir_reconnu()
    {
        var white = Uniform(255, 255, 255);
        Veil(white);
        Assert.True(ScreenVeil.IsVeiled(white));
        var black = Uniform(0, 0, 0);
        Veil(black);
        Assert.True(ScreenVeil.IsVeiled(black));
    }

    [Fact]
    public void Ecran_noir_ou_carte_du_monde_pas_un_voile()
    {
        // Noir pur (chargement) : trop sombre pour le voile.
        Assert.False(ScreenVeil.IsVeiled(Uniform(0, 0, 0)));
        // Carte du monde : gris uni (45, 45, 45), dans la plage du voile mais exclue.
        Assert.False(ScreenVeil.IsVeiled(Uniform(45, 45, 45)));
        // Fenêtre claire en jeu : rien à voir.
        Assert.False(ScreenVeil.IsVeiled(Uniform(233, 223, 196)));
    }

    [Theory]
    [InlineData("KNOCKED OUT Go Home Get Up", "knocked out", "personnage mort (voile du jeu)")]
    [InlineData("You have Logged in elsewhere LOGOUT", "logged in elsewhere", "compte connecté ailleurs (voile du jeu)")]
    [InlineData("", null, "voile du jeu (mort ou connexion ailleurs)")]
    public void Mot_du_voile_et_raison(string text, string? word, string reason)
    {
        var reading = GameScreenClassifier.ClassifyVeil(text, 0.99);
        Assert.Equal(GameScreen.Voile, reading.Screen);
        Assert.Equal(word, reading.VeilWord);
        Assert.Equal(reason, VeilWatch.Reason(reading.VeilWord));
    }

    [Fact]
    public void Voile_avec_mot_arret_immediat_une_seule_fois()
    {
        var watch = new VeilWatch();
        var dead = GameScreenClassifier.ClassifyVeil("KNOCKED OUT", 0.99);
        Assert.NotNull(watch.Update(dead));
        Assert.Null(watch.Update(dead));
        // Retour en jeu, puis nouveau voile : nouvel arrêt.
        Assert.Null(watch.Update(new ScreenReading(GameScreen.EnJeu, "coordonnées")));
        Assert.NotNull(watch.Update(dead));
    }

    [Fact]
    public void Voile_sans_mot_arret_apres_dix_lectures()
    {
        var watch = new VeilWatch();
        var veil = GameScreenClassifier.ClassifyVeil("", 0.97);
        for (var i = 1; i < VeilWatch.UnreadLimit; i++)
        {
            Assert.Null(watch.Update(veil));
            Assert.True(watch.Doubtful(veil));
        }
        Assert.Equal("voile du jeu (mort ou connexion ailleurs)", watch.Update(veil));
        Assert.False(watch.Doubtful(veil));
        // Fondu d'un instant : un seul voile entre deux écrans normaux, pas d'arrêt.
        var other = new VeilWatch();
        Assert.Null(other.Update(veil));
        Assert.Null(other.Update(new ScreenReading(GameScreen.Chargement, "loading")));
        Assert.Null(other.Update(veil));
    }

    [Fact]
    public void Voile_dans_les_noms_des_ecrans()
    {
        Assert.Equal("voile du jeu (mort ou connexion ailleurs)", GameScreens.French(GameScreen.Voile));
    }

    // ----- P12 : fenêtres par largeur, thème sombre -----

    [Theory]
    [InlineData(314, true)]
    [InlineData(1340, true)]
    [InlineData(600, true)]
    [InlineData(200, false)]
    [InlineData(1500, false)]
    public void Largeur_des_fenetres_du_jeu(int width, bool ok)
    {
        Assert.Equal(ok, GameWindows.WidthMatches(width, 1920));
    }

    [Fact]
    public void Fenetre_sombre_reconnue()
    {
        var f = Scene();
        var c = GameWindows.DarkPanelColor;
        Fill(f, 300, 300, 600, 480, c.R, c.G, c.B);
        var windows = GameWindows.Detect(f);
        var w = Assert.Single(windows);
        Assert.True(w.Dark);
        Assert.True(w.SizeMatches);
        Assert.Contains("fenêtre sombre", w.French);
    }

    [Fact]
    public void Grande_zone_sombre_hors_largeur_ignoree()
    {
        // Bande sombre de 1560 px de large (ciel de nuit) : plus large qu'une fenêtre du jeu.
        var f = Scene();
        var c = GameWindows.DarkPanelColor;
        Fill(f, 0, 400, 1560, 300, c.R, c.G, c.B);
        Assert.Empty(GameWindows.Detect(f));
    }

    [Fact]
    public void Gris_de_la_carte_pas_une_fenetre_sombre()
    {
        var f = Scene();
        Fill(f, 300, 300, 600, 480, 45, 45, 45);
        Assert.Empty(GameWindows.Detect(f));
    }

    [Fact]
    public void Zone_creme_hors_largeur_bloque_toujours()
    {
        // D-052 : une grande zone crème bloque même si sa largeur n'est pas celle d'une fenêtre ; le journal le dit.
        var f = Scene();
        Fill(f, 0, 400, 1560, 300, 233, 223, 196);
        var w = Assert.Single(GameWindows.Detect(f));
        Assert.False(w.Dark);
        Assert.False(w.SizeMatches);
        Assert.Contains("taille inhabituelle", w.French);
    }

    [Fact]
    public void Fenetre_creme_normale_inchangee()
    {
        var f = Scene();
        Fill(f, 300, 300, 600, 480, 233, 223, 196);
        var w = Assert.Single(GameWindows.Detect(f));
        Assert.False(w.Dark);
        Assert.True(w.SizeMatches);
    }

    // ----- P13 : heure du jeu et forêts sombres -----

    [Theory]
    [InlineData(0L, 0, false)]
    [InlineData(5699L, 5699, false)]
    [InlineData(5700L, 5700, true)]
    [InlineData(6899L, 6899, true)]
    [InlineData(6900L, 0, false)]
    [InlineData(6900L * 1000 + 6000, 6000, true)]
    public void Heure_du_jeu(long unix, int seconds, bool night)
    {
        var t = DateTimeOffset.FromUnixTimeSeconds(unix);
        Assert.Equal(seconds, GameLight.SecondsInCycle(t));
        Assert.Equal(night, GameLight.IsNight(t));
    }

    private static TerrainChunk Chunk(int cx, int cz, uint biome)
    {
        var biomes = new uint[TerrainChunk.Cells];
        Array.Fill(biomes, biome);
        return new TerrainChunk(TerrainChunk.IndexOf(cx, cz), cx, cz, TerrainChunk.Overworld, biomes, new uint[TerrainChunk.Cells],
            new short[TerrainChunk.Cells], new short[TerrainChunk.Cells]);
    }

    [Fact]
    public void Biome_sous_le_personnage()
    {
        var chunks = new[] { Chunk(10, 20, 2), Chunk(11, 20, 1) };
        // E 330, N 650 : morceau (10, 20), bois de pins.
        Assert.Equal(2, GameLight.BiomeAt(chunks, 330.4, 650.2));
        Assert.Equal(1, GameLight.BiomeAt(chunks, 352.0, 650.0));
        Assert.Null(GameLight.BiomeAt(chunks, 10, 10));
    }

    [Fact]
    public void Forets_sombres_et_lumiere_faible()
    {
        var day = DateTimeOffset.FromUnixTimeSeconds(100);
        var pine = GameLight.At(day, 2);
        Assert.True(pine.DarkBiome);
        Assert.True(pine.Dim);
        Assert.Equal("Bois de pins", pine.Biome);
        var calm = GameLight.At(day, 1);
        Assert.False(calm.Dim);
        var night = GameLight.At(DateTimeOffset.FromUnixTimeSeconds(5800), null);
        Assert.True(night.Night);
        Assert.True(night.Dim);
        Assert.Contains("biome inconnu", night.French);
        foreach (var b in new[] { 2, 6, 13, 16, 17 })
        {
            Assert.True(GameLight.At(day, b).DarkBiome);
        }
    }
}
