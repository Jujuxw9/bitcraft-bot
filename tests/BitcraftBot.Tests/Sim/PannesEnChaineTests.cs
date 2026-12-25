using BitcraftBot.Sim;
using BitcraftBot.Sim.Corses;

namespace BitcraftBot.Tests.SimTests;

// 25/12 : deux limites notées en mémoire, vérifiées : 1) seconde panne ou mort pendant l'attente d'une relance ; 2) lecteur du serveur
// fermé pour de bon (maintenance longue) = nuit finie après 2 h. Fréquences et durées choisies à la main ; un test vert ne prouve rien en jeu.
[Collection(DangerMemory.Name)]
public class PannesEnChaineTests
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

    // Une seule fois pendant l'attente d'une relance, dès que la condition tient.
    private static Func<bool> PendantLAttente(NightRunner n, Func<SimWorld, bool> quand, Action<SimWorld> panne)
    {
        var fait = false;
        n.World.WaitHooks.Add(_ =>
        {
            if (!fait && quand(n.World))
            {
                fait = true;
                panne(n.World);
            }
        });
        return () => fait;
    }

    private static void Retard(SimWorld w, TimeSpan duree)
    {
        w.TroubleText = "lecture du serveur en retard";
        w.TroubleUntil = w.Now + duree;
    }

    // Mort pendant l'attente d'une relance (serveur en retard, personnage connecté) : relevé par le cycle à la relance, nuit au bout.
    [Fact]
    public async Task MortPendantLAttenteDUneRelance()
    {
        var n = Nuit(3);
        Une(n, TimeSpan.FromMinutes(30), w => Retard(w, TimeSpan.FromMinutes(15)));
        var avant = -1;
        var mort = PendantLAttente(n, w => w.SignedIn && !w.Down, w => { avant = w.Tally.LogsDeposited; w.Hurt(1000, "loup (test)"); });
        await n.RunAsync().WaitAsync(TimeSpan.FromSeconds(120));
        Assert.True(mort());
        Assert.True(n.World.Tally.LogsDeposited > avant);
        Assert.Null(n.LostKind);
        Assert.True(n.World.Tally.Deaths >= 1);
        Assert.False(n.World.Down);
        Assert.True(n.World.Tally.LogsDeposited > 0);
    }

    // Seconde panne d'une autre sorte pendant l'attente : déconnexion, puis maintenance de 40 min (lecteur fermé) avant le retour en jeu.
    [Fact]
    public async Task MaintenancePendantLAttenteDUneDeconnexion()
    {
        var n = Nuit(3);
        Une(n, TimeSpan.FromMinutes(30), w => w.Disconnect());
        var avant = -1;
        var seconde = PendantLAttente(n, w => !w.SignedIn && !w.LinkClosed, w => { avant = w.Tally.LogsDeposited; w.StartMaintenance(TimeSpan.FromMinutes(40), comesBack: false); });
        await n.RunAsync().WaitAsync(TimeSpan.FromSeconds(120));
        Assert.True(seconde());
        Assert.Null(n.LostKind);
        Assert.True(n.Counters.GetValueOrDefault("lecteur reconnecté") >= 1);
        Assert.True(n.World.Tally.LogsDeposited > avant);
    }

    // Seconde panne du serveur juste après le retour en jeu, pendant la même attente : le bot attend encore et repart.
    [Fact]
    public async Task RetardDuServeurPendantLAttenteDUneDeconnexion()
    {
        var n = Nuit(3);
        Une(n, TimeSpan.FromMinutes(30), w => w.Disconnect());
        var avant = -1;
        var seconde = PendantLAttente(n, w => w.SignedIn, w => { avant = w.Tally.LogsDeposited; Retard(w, TimeSpan.FromMinutes(20)); });
        await n.RunAsync().WaitAsync(TimeSpan.FromSeconds(120));
        Assert.True(seconde());
        Assert.Null(n.LostKind);
        Assert.True(n.World.Tally.LogsDeposited > avant);
    }

    // Lecteur fermé pour de bon pendant 2 h 30 (maintenance plus longue que MaxWait, jeu à l'écran de connexion) : le temps de panne ne
    // compte pas dans les 2 h ; lecteur rouvert, jeu revenu, la nuit va au bout.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task LecteurFermePlusDeDeuxHeures(bool jeuRevientSeul)
    {
        var n = Nuit(5);
        Une(n, TimeSpan.FromMinutes(30), w => w.StartMaintenance(TimeSpan.FromMinutes(150), comesBack: jeuRevientSeul));
        // Troncs déposés à la fin de la maintenance (3 h après le début) : il doit y en avoir d'autres ensuite.
        var avant = -1;
        Une(n, TimeSpan.FromHours(3), w => avant = w.Tally.LogsDeposited);
        await n.RunAsync().WaitAsync(TimeSpan.FromSeconds(180));
        Assert.Null(n.LostKind);
        Assert.True(n.Counters.GetValueOrDefault("lecteur reconnecté") >= 1);
        Assert.Contains(n.World.Tally.Events, e => e.Kind == "maintenance");
        Assert.True(avant >= 0);
        Assert.True(n.World.Tally.LogsDeposited > avant);
    }

    // Au-delà de 6 h d'attente (MaxServerWait), la nuit s'arrête bien : la limite existe, elle n'est pas de 2 h.
    [Fact]
    public async Task LecteurFermeSeptHeuresFinitLaNuit()
    {
        var n = Nuit(8);
        Une(n, TimeSpan.FromMinutes(20), w => w.StartMaintenance(TimeSpan.FromHours(7), comesBack: false));
        await n.RunAsync().WaitAsync(TimeSpan.FromSeconds(180));
        Assert.NotNull(n.LostKind);
        Assert.Contains("après 6 h", n.EndReason, StringComparison.Ordinal);
    }
}

// La même règle, sans simulateur : celle que la fenêtre du bot applique (MainWindow.Restart.cs, ReadRestartWatch → AppWorldView.Trouble).
public class AttenteLecteurFermeTests
{
    private static readonly DateTimeOffset T0 = new(2026, 12, 25, 22, 0, 0, TimeSpan.FromHours(1));

    private static BitcraftBot.Engine.RestartWatch Panne(bool panne) => new() { ServerTrouble = panne, SignedIn = !panne, PositionKnown = true };

    // Lecteur fermé, perdu, en erreur ou absent : toujours une panne du serveur pour l'attente (le temps ne compte pas dans les 2 h).
    [Theory]
    [InlineData(null)]
    [InlineData(BitcraftBot.Server.ReaderState.Deconnecte)]
    [InlineData(BitcraftBot.Server.ReaderState.Perdu)]
    [InlineData(BitcraftBot.Server.ReaderState.Erreur)]
    [InlineData(BitcraftBot.Server.ReaderState.Connexion)]
    public void LecteurFermeCompteCommePanne(BitcraftBot.Server.ReaderState? etat) =>
        Assert.NotNull(BitcraftBot.Engine.ReaderTrouble.Describe(etat, null));

    [Fact]
    public void DeuxHeuresSeulementDeServeurSain()
    {
        // Panne sans interruption : on attend jusqu'à 6 h.
        Assert.Null(BitcraftBot.Engine.CycleRestart.GiveUp(Panne(true), T0, T0.AddHours(2.5), T0.AddHours(2.5)));
        Assert.Null(BitcraftBot.Engine.CycleRestart.GiveUp(Panne(true), T0, T0.AddHours(5.9), T0.AddHours(5.9)));
        Assert.Contains("6 h", BitcraftBot.Engine.CycleRestart.GiveUp(Panne(true), T0, T0.AddHours(6.1), T0.AddHours(6.1)));
        // Serveur revenu à 2 h 30 : 2 h comptées depuis là.
        Assert.Null(BitcraftBot.Engine.CycleRestart.GiveUp(Panne(false), T0, T0.AddHours(4.4), T0.AddHours(2.5)));
        Assert.Contains("2 h de serveur sain", BitcraftBot.Engine.CycleRestart.GiveUp(Panne(false), T0, T0.AddHours(4.6), T0.AddHours(2.5)));
        // Jamais de panne : 2 h depuis l'arrêt.
        Assert.Contains("2 h", BitcraftBot.Engine.CycleRestart.GiveUp(Panne(false), T0, T0.AddHours(2.1)));
    }

    // Relecture du 25/12 : mort pendant l'attente d'une relance, serveur en retard ou instantané pas encore « à terre » : le voile de la mort
    // lu à l'écran n'arrête plus la nuit ; le cycle relancé relève le personnage. Jamais un voile illisible ni un autre mot.
    [Fact]
    public void VoileDeMortPendantLAttenteServeurEnRetard()
    {
        Assert.False(BitcraftBot.Engine.DeathRule.VeilIsHandled(true, null, T0));
        Assert.True(BitcraftBot.Engine.DeathRule.VeilIsHandled(true, null, T0, restartPending: true, veilWord: "knocked out"));
        Assert.True(BitcraftBot.Engine.DeathRule.VeilIsHandled(true, null, T0, true, "get up"));
        Assert.True(BitcraftBot.Engine.DeathRule.VeilIsHandled(true, null, T0, true, "go home"));
        Assert.False(BitcraftBot.Engine.DeathRule.VeilIsHandled(true, null, T0, true, null));
        Assert.False(BitcraftBot.Engine.DeathRule.VeilIsHandled(true, null, T0, true, "logged in elsewhere"));
        Assert.False(BitcraftBot.Engine.DeathRule.VeilIsHandled(true, null, T0, true, "logout"));
        // Hors attente (cycle en marche ou bot au repos), règle d'avant : il faut que le serveur l'ait vu à terre.
        Assert.False(BitcraftBot.Engine.DeathRule.VeilIsHandled(true, null, T0, false, "knocked out"));
        Assert.True(BitcraftBot.Engine.DeathRule.VeilIsHandled(true, T0.AddSeconds(-5), T0));
        // Voile de mort accepté : ni arrêt, ni « reconnexion interdite ».
        Assert.False(BitcraftBot.Perception.Screen.VeilWatch.ForbidsReconnect("knocked out", deathHandled: true, signedOutKnown: false));
    }
}
