using BitcraftBot.Perception.Capture;

namespace BitcraftBot.Tests;

// Plafond d'images par dossier : les plus anciennes du même groupe sont supprimées, le dossier n'est lu qu'une fois.
public class ImageFolderCapTests
{
    private const string Pattern = "*_analyse_premier-coup_*.png";

    private static string In(string name) => Path.GetFullPath(Path.Combine("C:\\essai", name));

    [Fact]
    public void Au_dela_du_plafond_les_plus_anciennes_sont_supprimees()
    {
        var deleted = new List<string>();
        var cap = new ImageFolderCap(3, deleted.Add, (_, _) => []);
        for (var i = 1; i <= 5; i++)
        {
            cap.Added(In($"20261214_analyse_premier-coup_00000{i}.png"), Pattern);
        }
        Assert.Equal([In("20261214_analyse_premier-coup_000001.png"), In("20261214_analyse_premier-coup_000002.png")], deleted);
    }

    [Fact]
    public void Le_dossier_n_est_lu_qu_une_fois_et_les_anciennes_images_comptent()
    {
        var reads = 0;
        var deleted = new List<string>();
        var cap = new ImageFolderCap(2, deleted.Add, (_, _) =>
        {
            reads++;
            return [In("vieille-1.png"), In("vieille-2.png")];
        });
        cap.Added(In("neuve-1.png"), Pattern);
        cap.Added(In("neuve-2.png"), Pattern);
        Assert.Equal(1, reads);
        Assert.Equal([In("vieille-1.png"), In("vieille-2.png")], deleted);
    }

    [Fact]
    public void Meme_nom_ecrit_deux_fois_compte_une_seule_fois()
    {
        var deleted = new List<string>();
        var cap = new ImageFolderCap(2, deleted.Add, (_, _) => []);
        cap.Added(In("a.png"), Pattern);
        cap.Added(In("a.png"), Pattern);
        cap.Added(In("b.png"), Pattern);
        Assert.Empty(deleted);
    }

    [Fact]
    public void Groupes_separes_par_modele_de_nom()
    {
        var deleted = new List<string>();
        var cap = new ImageFolderCap(1, deleted.Add, (_, _) => []);
        cap.Added(In("x_analyse_premier-coup_1.png"), Pattern);
        cap.Added(In("x_essai-deplacement_a.png"), "*_essai-deplacement_*.png");
        Assert.Empty(deleted);
    }

    [Fact]
    public void Suppression_impossible_ne_leve_pas()
    {
        var cap = new ImageFolderCap(1, _ => throw new IOException("ouvert ailleurs"), (_, _) => []);
        cap.Added(In("a.png"), Pattern);
        Assert.Empty(cap.Added(In("b.png"), Pattern));
    }

    [Fact]
    public void Vrai_dossier_plafonne()
    {
        var folder = Path.Combine(Path.GetTempPath(), "bitcraft-cap-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        try
        {
            var other = Path.Combine(folder, "20261214_analyse_capture-bot_010101.png");
            File.WriteAllText(other, "capture faite à la main");
            var cap = new ImageFolderCap(2);
            for (var i = 0; i < 4; i++)
            {
                var path = Path.Combine(folder, $"20261214_analyse_premier-coup_01010{i}.png");
                File.WriteAllText(path, "x");
                cap.Added(path, Pattern);
            }
            Assert.Equal(2, Directory.GetFiles(folder, Pattern).Length);
            Assert.True(File.Exists(other));
        }
        finally
        {
            Directory.Delete(folder, true);
        }
    }
}
