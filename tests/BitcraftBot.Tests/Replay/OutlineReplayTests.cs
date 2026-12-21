using BitcraftBot.Perception.Screen;
using Xunit;

namespace BitcraftBot.Tests.Replay;

// Rejeu du contour du premier coup (OutlineScan) sur les vraies images gardées par le bot pendant les essais du 14, 18, 19
// et 21/12. Pour chaque survol : l'image de départ (« points-arbres », points visés effacés) et l'image du survol
// (« premier-coup-vise » quand le bot a donné le M, « premier-coup » quand il a renoncé), avec le point survolé et la
// taille du contour relus dans le journal de l'essai. Captures absentes : rien n'est vérifié.
public class OutlineReplayTests
{
    // Survols acceptés en jeu (journal : « Contour vert au point n° …, (x, y) : L×H px. Un seul M. ») : le rejeu doit
    // retrouver la même tache sous la souris, un arbre, et aucune couleur refusée.
    // Limite : le bot ne garde pas son image de départ. « points-arbres » est une capture prise ~0,15 s AVANT elle (avant que
    // le contour du survol précédent ne s'efface) : sur deux essais, elle montre encore une partie de l'arbre entouré. Pour
    // ceux-là, le rejeu se fait sans image de départ (start vide), ce qui compte tout le vert de l'image : plus sévère.
    public static TheoryData<string, string, int, int, int, int> Accepted => new()
    {
        { "20261214_analyse_premier-coup-vise_225904", "20261214_analyse_points-arbres_225902", 919, 375, 137, 361 },
        { "20261214_analyse_premier-coup-vise_230014", "20261214_analyse_points-arbres_230012", 1068, 330, 131, 309 },
        { "20261214_analyse_premier-coup-vise_230045", "20261214_analyse_points-arbres_230042", 785, 349, 251, 315 },
        { "20261214_analyse_premier-coup-vise_230212", "20261214_analyse_points-arbres_230209", 1036, 291, 175, 249 },
        { "20261214_analyse_premier-coup-vise_230321", "20261214_analyse_points-arbres_230319", 670, 329, 173, 295 },
        { "20261218_analyse_premier-coup-vise_204235", "20261218_analyse_points-arbres_204233", 1904, 671, 201, 215 },
        { "20261218_analyse_premier-coup-vise_204713", "20261218_analyse_points-arbres_204711", 943, 313, 119, 303 },
        { "20261218_analyse_premier-coup-vise_204906", "", 1012, 279, 217, 231 },
        { "20261218_analyse_premier-coup-vise_205902", "20261218_analyse_points-arbres_205858", 907, 381, 329, 559 },
        { "20261219_analyse_premier-coup-vise_102717", "20261219_analyse_points-arbres_102715", 900, 320, 83, 295 },
        { "20261219_analyse_premier-coup-vise_103404", "", 960, 457, 145, 559 },
        { "20261221_analyse_premier-coup-vise_211010", "20261221_analyse_points-arbres_211008", 959, 417, 125, 311 },
    };

    [Theory]
    [MemberData(nameof(Accepted))]
    public async Task AcceptedHoverIsReplayedIdentically(string look, string start, int x, int y, int width, int height)
    {
        if (await PairAsync(look, start) is not { } scan)
        {
            return;
        }
        var box = OutlineScan.Near(scan, x, y);
        Assert.NotNull(box);
        // Même tache que le jour de l'essai, à un pas d'échantillonnage près.
        Assert.InRange(box!.Width, width - OutlineScan.Step, width + OutlineScan.Step);
        Assert.InRange(box.Height, height - OutlineScan.Step, height + OutlineScan.Step);
        Assert.Null(OutlineScan.WhyNotTree(box, y, 1080));
        if (start.Length > 0)
        {
            // Couleurs refusées : seulement avec l'image de départ (sans elle, tout l'orange et le rouge du décor compte).
            Assert.Null(OutlineScan.RefusedColorAt(scan, x, y));
        }
    }

    // 21/12, 20:48, forêt sombre de Pine Woods, « Mature Pine Tree » à 1,2 case : la v0.5.8 a refusé 8 survols pour
    // « contour bleu » (141 à 202 pixels). Rejeu du dernier, en (685, 443) : le bleu est bien là (la v0.5.8 refuse), mais
    // le jeu entourait l'arbre en vert sous la souris : la correction de la v0.5.11 (RefusedColorAt) donne le M.
    [Fact]
    public async Task DarkForestFalseBlueOf21DecIsNowAccepted()
    {
        if (await PairAsync("20261221_analyse_premier-coup_204817", "20261221_analyse_points-arbres_204811") is not { } scan)
        {
            return;
        }
        Assert.InRange(scan.Blue, OutlineScan.RefusedColorCount, 260);
        Assert.Contains("bleu", OutlineScan.RefusedColor(scan));
        var box = OutlineScan.Near(scan, 685, 443);
        Assert.NotNull(box);
        Assert.True(box!.Count > scan.Blue, $"tache verte {box.Count} pixels, bleu {scan.Blue}");
        Assert.Null(OutlineScan.WhyNotTree(box, 443, 1080));
        Assert.Null(OutlineScan.RefusedColorAt(scan, 685, 443));
    }

    // 21/12, 21:00:52, même forêt : M donné en jeu sur un contour de 63×297 px. Le rejeu retrouve la tache, mais compte
    // 142 pixels « rouges » apparus (seuil 120) loin de la souris : l'écorce rouge sombre des grands pins, dont les ombres
    // bougent entre deux images (même cause que le faux bleu). En jeu, ce jour-là, le rouge est resté sous le seuil.
    // Risque connu, côté sûr (un M refusé, jamais un M de trop) : le rouge n'a pas l'exception du bleu (v0.5.11), voulu.
    [Fact]
    public async Task PineBarkShadowsGiveRedNoiseNearTheLimit()
    {
        if (await PairAsync("20261221_analyse_premier-coup-vise_210052", "20261221_analyse_points-arbres_210049") is not { } scan)
        {
            return;
        }
        var box = OutlineScan.Near(scan, 857, 356);
        Assert.NotNull(box);
        Assert.Equal((63, 297), (box!.Width, box.Height));
        Assert.Null(OutlineScan.WhyNotTree(box, 356, 1080));
        Assert.InRange(scan.Red, 100, 200);
        Assert.Contains("rouge", OutlineScan.RefusedColorAt(scan, 857, 356));
    }

    // 21/12, 20:48:36 : contour en (951, 296) refusé « trop petit (161 pixels) » (journal). Le rejeu refuse aussi.
    [Fact]
    public async Task SmallOutlineOf21DecIsStillRefused()
    {
        if (await PairAsync("20261221_analyse_premier-coup_204836", "20261221_analyse_points-arbres_204830") is not { } scan)
        {
            return;
        }
        var box = OutlineScan.Near(scan, 951, 296);
        Assert.NotNull(box);
        Assert.InRange(box!.Count, 150, 170);
        Assert.Contains("trop petit", OutlineScan.WhyNotTree(box, 296, 1080));
    }

    private static async Task<OutlineScanResult?> PairAsync(string look, string start)
    {
        if (ReplayCaptures.Analyse(look) is not { } lookPath)
        {
            return null;
        }
        var lookFrame = await ReplayCaptures.LoadAsync(lookPath);
        if (start.Length == 0)
        {
            return OutlineScan.Analyze(lookFrame, null);
        }
        if (ReplayCaptures.Analyse(start) is not { } startPath)
        {
            return null;
        }
        var startFrame = ReplayCaptures.Unpaint(await ReplayCaptures.LoadAsync(startPath), lookFrame);
        return OutlineScan.Analyze(lookFrame, startFrame);
    }
}
