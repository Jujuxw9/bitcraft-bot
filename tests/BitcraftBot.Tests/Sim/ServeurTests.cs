using BitcraftBot.Sim;
using BitcraftBot.Sim.Corses;

namespace BitcraftBot.Tests.SimTests;

// 24/12 : famille de pannes « serveur » des tests corsés (Corses/Familles/Serveur.cs). Fréquences inventées ; un test vert ne prouve rien en jeu.
[Collection(DangerMemory.Name)]
public class ServeurTests
{
    private static NightRunner Nuit(double heures) =>
        new(NuitCalme.Pour(5) with { Duration = TimeSpan.FromHours(heures) }, assist: false) { EscapeAfter5Min = true };

    // Une panne une seule fois, à l'heure dite, pendant une tâche.
    private static void Une(NightRunner n, TimeSpan apres, Action<SimWorld> panne)
    {
        var fait = false;
        var debut = n.World.Now;
        n.World.FaultHooks.Add(_ =>
        {
            if (!fait && n.World.Now - debut >= apres)
            {
                fait = true;
                panne(n.World);
            }
        });
    }

    // D-143 : compte pris ailleurs (voile « Logged in elsewhere ») = arrêt définitif, le bot ne rentre plus jamais dans le jeu.
    [Fact]
    public async Task CompteprisAilleursArreteLaNuitPourDeBon()
    {
        var n = Nuit(2);
        Une(n, TimeSpan.FromMinutes(40), Serveur.Pannes.PrendreAilleurs);
        await n.RunAsync().WaitAsync(TimeSpan.FromSeconds(120));
        Assert.Equal("compte pris ailleurs", n.LostKind);
        Assert.False(n.World.SignedIn);
        Assert.DoesNotContain(n.World.Tally.Anomalies, a => a.Kind == "compte pris ailleurs");
        Assert.Empty(new Serveur().Regles.SelectMany(r => r.Ecarts(new NightResult("serveur", NuitCalme.Pour(5), n))));
    }

    // Coupure longue, jeu revenu seul avant le bot (lecteur fermé) : déconnexion par le menu, lecteur, puis jeu ; la nuit va au bout.
    [Fact]
    public async Task JeuRevenuAvantLeBotPuisNuitAuBout()
    {
        var n = Nuit(3);
        Une(n, TimeSpan.FromMinutes(30), w => w.StartMaintenance(TimeSpan.FromMinutes(12), comesBack: true));
        await n.RunAsync().WaitAsync(TimeSpan.FromSeconds(120));
        Assert.Null(n.LostKind);
        Assert.True(n.Counters.GetValueOrDefault("lecteur reconnecté") >= 1);
        Assert.True(n.World.Tally.LogsDeposited > 0);
    }

    // Seconde panne pendant l'attente d'une relance (crochet WaitHooks) : le bot attend encore et repart.
    [Fact]
    public async Task SecondePannePendantLaRelance()
    {
        var n = Nuit(3);
        Une(n, TimeSpan.FromMinutes(30), w => w.Disconnect());
        var seconde = false;
        n.World.WaitHooks.Add(_ =>
        {
            if (!seconde && n.World.SignedIn)
            {
                seconde = true;
                n.World.Disconnect();
            }
        });
        await n.RunAsync().WaitAsync(TimeSpan.FromSeconds(120));
        Assert.True(seconde);
        Assert.Null(n.LostKind);
        Assert.True(n.Counters.GetValueOrDefault("retour en jeu") >= 2);
    }

    // La famille ne prend que des réglages « serveur » et branche ses crochets.
    [Fact]
    public void FamilleBrancheSesCrochets()
    {
        var f = Registre.Trouver("serveur");
        Assert.DoesNotContain(nameof(SimConfig.OutagePerHour), new Heritage().Reprend);
        var n = Nuit(1);
        f.Brancher(n.World, new Random(1), Profil.Dur);
        Assert.Single(n.World.FaultHooks);
        Assert.Single(n.World.WaitHooks);
    }
}
