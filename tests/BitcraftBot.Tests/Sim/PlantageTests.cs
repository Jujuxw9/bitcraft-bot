using BitcraftBot.Engine;
using BitcraftBot.Sim;
using BitcraftBot.Sim.Corses;

namespace BitcraftBot.Tests.SimTests;

// 24/12 : famille « plantage » des tests corsés (Corses/Familles/Plantage.cs) : le jeu qui plante en pleine nuit. Fréquences inventées ;
// un test vert ne prouve rien en jeu.
[Collection(DangerMemory.Name)]
public class PlantageTests
{
    private static NightRunner Nuit(double heures) =>
        new(NuitCalme.Pour(5) with { Duration = TimeSpan.FromHours(heures) }, assist: false) { EscapeAfter5Min = true };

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

    // Jeu planté pendant la coupe : relancé par Steam (une fois), entrée dans le jeu, la nuit va au bout, rien de perdu.
    [Fact]
    public async Task JeuPlanteRelanceParSteamEtNuitAuBout()
    {
        var n = Nuit(3);
        Une(n, TimeSpan.FromMinutes(40), w => w.CrashGame("test"));
        await n.RunAsync().WaitAsync(TimeSpan.FromSeconds(120));
        Assert.Null(n.LostKind);
        Assert.Equal(1, n.World.SteamLaunches);
        Assert.True(n.World.Tally.LogsDeposited > 0);
        Assert.DoesNotContain(n.World.Tally.Anomalies, a => a.Kind == "deux jeux");
    }

    // Jeu replanté pendant son chargement : avant le 24/12, une seule relance par attente, 2 h d'attente puis la nuit perdue.
    // Maintenant une seconde relance 5 min plus tard.
    [Fact]
    public async Task JeuReplantePendantLeChargementRelanceUneSecondeFois()
    {
        var n = Nuit(3);
        Une(n, TimeSpan.FromMinutes(40), w => w.CrashGame("test"));
        var premiere = true;
        n.World.SteamLaunch = () =>
        {
            if (premiere)
            {
                premiere = false;
                return null; // Steam n'ouvre rien
            }
            return TimeSpan.FromSeconds(60);
        };
        await n.RunAsync().WaitAsync(TimeSpan.FromSeconds(120));
        Assert.Null(n.LostKind);
        Assert.Equal(2, n.World.SteamLaunches);
        Assert.True(n.World.Tally.LogsDeposited > 0);
    }

    // Steam n'ouvre jamais le jeu : 6 essais au plus (3 avant le 25/12), étalés sur 1 h, puis l'attente finit (jamais de boucle).
    [Fact]
    public async Task SteamMuetSixEssaisAuPlus()
    {
        var n = Nuit(4);
        Une(n, TimeSpan.FromMinutes(20), w => w.CrashGame("test"));
        n.World.SteamLaunch = () => null;
        await n.RunAsync().WaitAsync(TimeSpan.FromSeconds(120));
        Assert.Equal(ReaderReconnect.MaxLaunches, n.World.SteamLaunches);
        Assert.Equal(6, n.World.SteamLaunches);
        Assert.False(n.World.SignedIn);
    }
}
