using BitcraftBot.Sim;
using BitcraftBot.Sim.Corses;

namespace BitcraftBot.Tests.SimTests;

// 24/12 : cadre des tests corsés (Corses/, memory/technique/tests-corses.md). Vérifie le cadre lui-même, pas les familles.
[Collection(DangerMemory.Name)]
public class CorsesTests
{
    // Le registre trouve les familles tout seul, noms uniques et lisibles en ligne de commande.
    [Fact]
    public void RegistreTrouveLesFamilles()
    {
        var noms = Registre.Familles.Select(f => f.Nom).ToList();
        Assert.Contains("ecran", noms);
        Assert.Equal(Heritage.NomFixe, noms[^1]);
        Assert.Equal(noms.Count, noms.Distinct().Count());
        Assert.All(noms, n => Assert.Matches("^[a-z0-9-]+$", n));
        Assert.All(Registre.Familles, f => Assert.False(string.IsNullOrWhiteSpace(f.Imite + f.AttenduDuBot)));
        Assert.Equal(["ecran"], Registre.Lire("ecran").Select(f => f.Nom));
        Assert.Equal(Registre.Familles.Count, Registre.Lire("toutes").Count);
        Assert.Throws<ArgumentException>(() => Registre.Lire("inconnue"));
    }

    // Nuit calme : aucune panne. Chaque famille seule ne change que la nuit calme, et chaque profil est au moins aussi dur que le précédent.
    [Fact]
    public void NuitCalmeSansPanneEtProfilsCroissants()
    {
        var calme = NuitCalme.Pour(5);
        Assert.False(calme.ScreenFaults);
        Assert.Equal(0, calme.OutagePerHour + calme.StuckPerHour + calme.EnemyPerHour + calme.KeyLostChance + calme.RivalPerHour + calme.HitMissChance);
        foreach (var f in Registre.Familles)
        {
            Assert.NotEqual(calme, f.Allumer(calme, Profil.Realiste));
            Assert.Equal(calme.Seed, f.Allumer(calme, Profil.Extreme).Seed);
        }
        var ecran = Registre.Trouver("ecran");
        var (r, d, x) = (ecran.Allumer(calme, Profil.Realiste), ecran.Allumer(calme, Profil.Dur), ecran.Allumer(calme, Profil.Extreme));
        Assert.True(r.ScreenMisreadPerHour < d.ScreenMisreadPerHour && d.ScreenMisreadPerHour < x.ScreenMisreadPerHour);
        Assert.True(x.ZoomMisreadChance <= 0.9);
        // L'exemple garde les valeurs du fil écran (scénarios « realiste » et « dur »).
        Assert.Equal(SimConfig.Scenario("dur", 1).ZoomMisreadChance, d.ZoomMisreadChance);
    }

    // Graine propre à une famille : stable (même valeur à chaque lancement) et différente d'une famille à l'autre.
    [Fact]
    public void GraineDeFamilleStable()
    {
        Assert.Equal(Profils.GrainePour(73001, "ecran"), Profils.GrainePour(73001, "ecran"));
        Assert.NotEqual(Profils.GrainePour(73001, "ecran"), Profils.GrainePour(73001, "serveur"));
        Assert.Equal(821_422_723, Profils.GrainePour(1, "ecran"));
    }

    // Une nuit courte : même graine = même résultat ; la règle « arbre planté » voit un coup sur un arbre planté.
    [Fact]
    public async Task NuitRejouableEtReglesVerifiees()
    {
        var familles = Registre.Lire("ecran");
        var (a, _) = await Campagne.JouerAsync(familles, Profil.Dur, 74001, heures: 1).WaitAsync(TimeSpan.FromSeconds(120));
        var (b, brut) = await Campagne.JouerAsync(familles, Profil.Dur, 74001, heures: 1).WaitAsync(TimeSpan.FromSeconds(120));
        Assert.Equal(a.Troncs, b.Troncs);
        Assert.Equal(a.PannesInjectees, b.PannesInjectees);
        Assert.True(a.PannesInjectees > 0);
        Assert.Contains("--familles ecran --profil dur --graine 74001", a.Rejouer);

        brut.Night.World.Tally.Anomaly(brut.Night.World.Now, "coup sur un arbre planté", "test");
        var ecarts = Regles.Communes.Single(r => r.Nom == "aucun coup sur un arbre planté").Ecarts(brut).ToList();
        Assert.Single(ecarts);
    }

    // Une famille peut brancher une panne nouvelle sans toucher à SimWorld : le crochet est appelé pendant la nuit.
    [Fact]
    public async Task CrochetDeFamilleAppele()
    {
        var night = new NightRunner(NuitCalme.Pour(3) with { Duration = TimeSpan.FromMinutes(30) }, assist: false);
        var appels = 0;
        night.World.FaultHooks.Add(_ => appels++);
        await night.RunAsync().WaitAsync(TimeSpan.FromSeconds(120));
        Assert.True(appels > 0);
    }

    [Fact]
    public void RapportMarkdownCourt()
    {
        var n = new NuitCorsee("ecran", "dur", 1, false, true, 100, 2, 1, 5, "fin", ["a", "a"], ["aucun objet perdu — 1 objet"], "simulateur-nuit corses …");
        var md = Campagne.Markdown(new RapportCorse("0.0.0", "local", DateTimeOffset.UnixEpoch, [n]));
        Assert.Contains("| ecran | dur | 0/1 | 1/1 | 100 | 5 |", md);
        Assert.Contains("**aucun objet perdu** : 1 nuit(s)", md);
        Assert.Contains("2 × a", md);
    }
}
