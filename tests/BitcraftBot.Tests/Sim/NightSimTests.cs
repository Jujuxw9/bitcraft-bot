using BitcraftBot.Engine;
using BitcraftBot.Sim;

namespace BitcraftBot.Tests.SimTests;

// Chantier 5-0 : le simulateur de nuit fait tourner la vraie boucle (WoodCycleLoop) sans le jeu.
// Ces tests vérifient le simulateur lui-même (il tourne, il est reproductible, il voit les pannes) ; les bugs de la boucle
// qu'il trouve sont dans son rapport, pas ici.
[Collection(DangerMemory.Name)]
public class NightSimTests
{
    // Sans chèvre : ces tests vérifient le simulateur. Chèvre qui suit comme le jeu (arrêt à 2 petites cases) : le bot bute sur
    // « la chèvre est plus près que le chariot » (défaut du bot, demande 52) ; voir DepartDeLEssai… pour la chèvre.
    private static SimConfig Short(int seed) => SimConfig.Scenario("rapide", seed) with { Duration = TimeSpan.FromHours(2), GoatOwned = false };

    [Fact]
    public async Task UneNuitCourteCoupeEtDepose()
    {
        var night = new NightRunner(Short(1));
        await night.RunAsync().WaitAsync(TimeSpan.FromSeconds(60));
        // 25/12 : marche à la vraie vitesse du jeu (1,04 case/s au lieu de 2), petit chariot du scénario « rapide » : 5 arbres en 2 h, 12 avant.
        Assert.True(night.World.Tally.TreesFelled >= 3);
        Assert.True(night.World.Tally.LogsDeposited > 0);
        Assert.True(night.World.Tally.Deposits > 0);
        Assert.Equal(0, night.World.Tally.FoodOrToolsDeposited);
        Assert.Contains(night.World.Bag, s => SimWorld.IsFood(s.Item));
        Assert.Contains(night.World.Bag, s => SimWorld.IsTool(s.Item));
    }

    [Fact]
    public async Task MemeGraineMemeNuit()
    {
        var a = new NightRunner(Short(7));
        var b = new NightRunner(Short(7));
        await a.RunAsync().WaitAsync(TimeSpan.FromSeconds(60));
        await b.RunAsync().WaitAsync(TimeSpan.FromSeconds(60));
        Assert.Equal(a.World.Tally.TreesFelled, b.World.Tally.TreesFelled);
        Assert.Equal(a.World.Tally.LogsDeposited, b.World.Tally.LogsDeposited);
        Assert.Equal(a.Stops.Count, b.Stops.Count);
    }

    [Fact]
    public async Task LaLimiteDe8HeuresParJourTient()
    {
        // Sans chèvre : ce test vérifie la limite de 8 h. Avec la chèvre qui suit, graine 3 bute sur « la chèvre est plus près que le
        // chariot » (défaut du bot vu le 22/12 avec Maj+B comme le jeu, signalé au fil du PC).
        var cfg = SimConfig.Scenario("rapide", 3) with { Duration = TimeSpan.FromHours(10), JulienPlayedToday = TimeSpan.FromHours(5), GoatOwned = false };
        var night = new NightRunner(cfg);
        await night.RunAsync().WaitAsync(TimeSpan.FromSeconds(120));
        Assert.True(night.MaxToday <= TimeSpan.FromHours(8) + TimeSpan.FromMinutes(1), $"{night.MaxToday}");
        Assert.Contains(night.Stops, s => s.Reason.Contains("8 h par jour", StringComparison.Ordinal));
    }

    [Fact]
    public async Task LesPannesArriventEtSontComptees()
    {
        var night = new NightRunner(SimConfig.Scenario("pannes", 2) with { Duration = TimeSpan.FromHours(3) });
        await night.RunAsync().WaitAsync(TimeSpan.FromSeconds(60));
        Assert.NotEmpty(night.World.Tally.Events);
        Assert.NotEmpty(night.Assists);
    }

    // Essai en jeu du 22/12 (v0.5.20) : chariot sorti à 3 petites cases, chèvre sortie plus près, « suivre » éteint ; Maj+B prenait
    // la chèvre et le chariot n'était jamais pris. Le simulateur monte la chèvre comme le jeu ; le bot doit quand même partir avec
    // le chariot et couper.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task DepartDeLEssaiChariotPrisMalgreLaChevre(bool goatFollows)
    {
        var night = new NightRunner(SimConfig.Scenario("essai", 4001) with { Duration = TimeSpan.FromHours(2), GoatFollows = goatFollows });
        await night.RunAsync().WaitAsync(TimeSpan.FromSeconds(120));
        Assert.True(night.World.BoardKeys > 0);
        Assert.DoesNotContain("chariot pas pris", night.EndReason, StringComparison.Ordinal);
        // « Suivre » éteint : la chèvre reste au départ ; le trajet s'arrête sur « chèvre à la traîne » (défaut du bot, signalé).
        if (goatFollows)
        {
            // Troncs déposés : preuve que le chariot est parti, a été rempli et ramené. Un grand arbre peut ne pas tomber en 2 h (fuite,
            // serveur en panne) : ce n'est pas ce que ce test vérifie.
            Assert.True(night.World.Tally.LogsDeposited > 0, night.EndReason);
        }
    }

    // 23/12 : « 30 min sans action » étaient déjà passées au lancement, chaque nuit commençait par une fausse déconnexion.
    // Essai du 24/12 et départs voisins (0 et 6 : au milieu des arbres plantés, puis stash, forêt, pente, eau, loin du chariot) : premier
    // coup en peu de temps, chèvre sortie même si le chariot est déjà chargé, jamais près d'un arbre planté.
    [Theory]
    [InlineData(0)]
    [InlineData(6)]
    [InlineData(7)]
    [InlineData(8)]
    [InlineData(9)]
    [InlineData(10)]
    [InlineData(11)]
    public async Task DepartPartoutPremierCoupViteAvecLaChevre(int seed)
    {
        var cfg = SimConfig.Scenario("depart", seed).PerfectGestures() with
        {
            Duration = TimeSpan.FromMinutes(15), HitMissChance = 0, StuckPerHour = 0, HangPerHour = 0, EnemyPerHour = 0, OutagePerHour = 0,
            DisconnectPerHour = 0, UnknownWindowPerHour = 0,
        };
        Assert.True(cfg.CartLogsAtStart > 0);
        var night = new NightRunner(cfg, assist: false);
        await night.RunAsync();
        var t = night.World.Tally;
        Assert.True(t.FirstCutAt - cfg.Start < TimeSpan.FromMinutes(4), $"premier coup : {t.FirstCutAt}");
        Assert.True(t.FirstCutWithGoat);
        Assert.True(night.World.Cart.Held);
        Assert.Equal(0, night.World.GoatMounts);
        Assert.Empty(t.Anomalies);
        // Chariot chargé garé au stash (graine 7) : il est vidé d'abord, la chèvre sort ensuite.
        var how = seed == 7 ? "Cycle : chariot chargé garé au sta" : "Chariot déjà chargé : la chèvre sort quand même";
        Assert.Contains(night.Log.Lines, l => l.Contains(how, StringComparison.Ordinal));
    }

    [Fact]
    public async Task PasDeDeconnexionPourInactiviteAuDepart()
    {
        var night = new NightRunner(SimConfig.Scenario("objectif", 73_001) with { Duration = TimeSpan.FromMinutes(20) }, assist: false);
        await night.RunAsync();
        Assert.DoesNotContain(night.World.Tally.Events, e => e.Kind == "inactivité");
    }

    // Touches perdues, dépôt raté, arrivée imprécise… : tirage à part, donc toujours reproductible.
    [Fact]
    public async Task GestesRatesReproductibles()
    {
        var cfg = SimConfig.Scenario("dur", 74_001) with { Duration = TimeSpan.FromHours(2), KeyLostChance = 0.3 };
        var a = new NightRunner(cfg, assist: false);
        var b = new NightRunner(cfg, assist: false);
        await a.RunAsync();
        await b.RunAsync();
        Assert.Contains(a.World.Tally.Events, e => e.Kind == "geste sans effet");
        Assert.Equal(a.Log.Lines, b.Log.Lines);
    }

    // La fenêtre du bot ne sait pas déconnecter le personnage par le menu : le simulateur ne doit pas l'inventer.
    [Fact]
    public async Task DeconnexionParLeMenuPasInventee()
    {
        var cfg = SimConfig.Scenario("realiste", 1);
        var world = new SimWorld(cfg);
        var r = await new SimSkills(world, cfg).SignOutViaMenuAsync(CancellationToken.None);
        Assert.False(r.IsOk);
        Assert.True(world.SignedIn);
    }
}
