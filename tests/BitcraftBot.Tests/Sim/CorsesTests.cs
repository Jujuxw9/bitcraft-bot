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

    // Chaque famille ne change QUE les réglages qu'elle déclare (Reprend), et deux familles ne prennent jamais le même : pas de conflit
    // entre fils, et Héritage s'efface tout seul devant une famille qui reprend un de ses réglages.
    [Fact]
    public void FamillesIsoleesParLeursReglages()
    {
        var calme = NuitCalme.Pour(7);
        var props = typeof(SimConfig).GetProperties().Where(p => p.CanRead && p.GetIndexParameters().Length == 0).ToList();
        foreach (var f in Registre.Familles)
        {
            Assert.All(f.Reprend, n => Assert.NotNull(typeof(SimConfig).GetProperty(n)));
            foreach (var profil in Enum.GetValues<Profil>())
            {
                var allume = f.Allumer(calme, profil);
                var changes = props.Where(p => !Equals(p.GetValue(calme), p.GetValue(allume))).Select(p => p.Name).ToList();
                Assert.True(changes.All(f.Reprend.Contains), $"{f.Nom} {profil} change aussi : {string.Join(", ", changes.Except(f.Reprend))}");
            }
        }
        var doublons = Registre.Familles.SelectMany(f => f.Reprend.Select(n => (n, f.Nom))).GroupBy(x => x.n).Where(g => g.Count() > 1).Select(g => g.Key).ToList();
        Assert.Empty(doublons);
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
        Assert.StartsWith("TZ=Europe/Paris", a.Rejouer);

        brut.Night.World.Tally.Anomaly(brut.Night.World.Now, "coup sur un arbre planté", "test");
        var ecarts = Regles.Communes.Single(r => r.Nom == "aucun coup sur un arbre planté").Ecarts(brut).ToList();
        Assert.Single(ecarts);
    }

    // 25/12 (règle de Julien : jamais un arbre planté) : coupe dur 74005, un arbre est planté à 1,8 case de la cible pendant la visée,
    // puis le M raté le touchait. Maintenant le M est refusé (comme la fenêtre) et l'arbre écarté pour la nuit.
    [Fact]
    public async Task PlantationApparuePendantLaViseeJamaisFrappee()
    {
        var (nuit, brut) = await Campagne.JouerAsync(Registre.Lire("coupe"), Profil.Dur, 74005).WaitAsync(TimeSpan.FromSeconds(300));
        Assert.Empty(Regles.Communes.Single(r => r.Nom == "aucun coup sur un arbre planté").Ecarts(brut));
        // 25/12 : vraie procédure du dépôt dans la nuit de base (temps du monde décalé) : 629 troncs au lieu de 1 442, même graine. La
        // nuit va au bout et le bot coupe encore après les plantations (23:53, 23:54) ; ce monde-là manque d'arbres ensuite (attentes).
        Assert.True(nuit.Troncs > 500, $"{nuit.Troncs} troncs");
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
        var n = new NuitCorsee("ecran", "ecran", "dur", 1, false, true, 100, 2, 1, 5, "fin", ["a", "a"], ["aucun objet perdu — 1 objet"], "simulateur-nuit corses …");
        var md = Campagne.Markdown(new RapportCorse("0.0.0", "local", DateTimeOffset.UnixEpoch, [n]));
        Assert.Contains("| ecran | dur | 0/1 | 1/1 | 100 | 5 |", md);
        Assert.Contains("**aucun objet perdu** : 1 nuit(s)", md);
        Assert.Contains("2 × a", md);
    }
}
