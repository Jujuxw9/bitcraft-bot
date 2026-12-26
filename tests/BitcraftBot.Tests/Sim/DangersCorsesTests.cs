using BitcraftBot.Engine;
using BitcraftBot.Server.World;
using BitcraftBot.Sim;
using BitcraftBot.Sim.Corses;

namespace BitcraftBot.Tests.SimTests;

// 24/12 : famille de pannes « dangers » (Corses/Familles/Dangers.cs) et les trois défauts du bot qu'elle a montrés.
[Collection(DangerMemory.Name)]
public class DangersCorsesTests
{
    private static readonly DateTime T0 = new(2026, 12, 24, 22, 0, 0, DateTimeKind.Utc);

    private static Task<(NuitCorsee Nuit, NightResult Brut)> Jouer(Profil profil, int graine, double heures) =>
        Campagne.JouerAsync([Registre.Trouver("dangers")], profil, graine, heures).WaitAsync(TimeSpan.FromSeconds(120));

    [Fact]
    public void FamilleDeclareeEtProfilsCroissants()
    {
        var f = Registre.Trouver("dangers");
        var calme = NuitCalme.Pour(3);
        var (r, d) = (f.Allumer(calme, Profil.Realiste), f.Allumer(calme, Profil.Dur));
        Assert.True(r.EnemyPerHour < d.EnemyPerHour && r.GetUpLostChance < d.GetUpLostChance);
        Assert.True(f.Allumer(calme, Profil.Extreme).KillerShare <= 0.9);
        Assert.Equal(0, calme.GetUpLostChance);
    }

    // Défaut 1 : l'attente de la repousse ne regardait les gardes qu'une fois par minute. Graine 74003 (dur) : attaqué pendant
    // « Attendre la repousse » à 22:52, vu seulement à terre (23:06). Maintenant : fuite à temps, aucune mort les 2 premières heures.
    [Fact]
    public async Task AttaquePendantLAttenteVueAvantLaMort()
    {
        var (nuit, brut) = await Jouer(Profil.Dur, 74003, 2);
        Assert.Equal(0, brut.Night.World.Tally.Deaths);
        Assert.Contains(brut.Night.Log.Lines, l => l.Contains("Danger : Wolf", StringComparison.Ordinal));
        Assert.DoesNotContain(nuit.Ecarts, e => e.Contains("mort", StringComparison.Ordinal));
    }

    // Défaut 2 : 10 fuites en une heure arrêtaient la nuit entière. Maintenant le cycle change de coin, 3 fois au plus en 3 h.
    [Fact]
    public void TropDeFuitesChangeDeCoinTroisFoisAuPlus()
    {
        DangerRecovery.ResetMemory();
        var stop = TaskEnd.Halted($"danger : 10 {DangerRecovery.TooManyFlights}");
        var trop = new DangerOutcome(DangerResult.Arret, $"10 {DangerRecovery.TooManyFlights}");
        var now = new DateTimeOffset(T0);
        Assert.True(DangerRecovery.TryChangeCorner(stop, trop, now));
        Assert.True(DangerRecovery.TryChangeCorner(stop, trop, now.AddMinutes(20)));
        Assert.True(DangerRecovery.TryChangeCorner(stop, trop, now.AddMinutes(40)));
        Assert.False(DangerRecovery.TryChangeCorner(stop, trop, now.AddMinutes(60)));
        Assert.True(DangerRecovery.TryChangeCorner(stop, trop, now.AddHours(3.5)));
        // Les autres arrêts du danger (5 morts, fuite ratée) restent des arrêts.
        Assert.False(DangerRecovery.TryChangeCorner(stop, new DangerOutcome(DangerResult.Arret, "5 morts : arrêt du bot (règle de Julien)"), now.AddHours(4)));
        Assert.False(DangerRecovery.TryChangeCorner(null, trop, now.AddHours(4)));
        DangerRecovery.ResetMemory();
    }

    // La même chose dans une nuit : graine 75002 (extrême) s'arrêtait à 23:15 ; elle change de coin et continue. 24/12 : ennemis du
    // simulateur alignés sur le jeu (fil « morts en série »), la 75002 ne fuit plus 10 fois par heure : graine 75003. 25/12 : repas
    // automatique de la fenêtre imité, la 75003 change de coin plus tard dans la nuit : graine 75001. 26/12 : fuite par le
    // chemin le plus court et relief des ennemis, la 75001 ne fuit plus que 6 fois en tout : graine 75004 (5 graines sur 12 changent de coin).
    // 27/12 : trajets par la grande carte (GameWalk), la 75004 ne fuit plus assez : graine 75006 (8 graines sur 14 changent de coin).
    [Fact]
    public async Task NuitExtremeChangeDeCoinAuLieuDArreter()
    {
        var (_, brut) = await Jouer(Profil.Extreme, 75006, 2);
        Assert.Contains(brut.Night.Log.Lines, l => l.Contains("changement de coin au lieu d'arrêter la nuit", StringComparison.Ordinal));
    }

    // Défaut 3 : relief et coins dangereux (3 h, 6 h après une mort) ne laissaient plus AUCUNE zone : des heures d'attente sans couper.
    // Plus rien de prêt : les coins notés depuis 30 min (1 h après une mort) sont rouverts.
    [Fact]
    public void VieuxCoinsDangereuxRouvertsQuandPlusRienNEstPret()
    {
        var c = new ZoneCircuit();
        var attaque = new ServerPosition(300, 300);
        var mort = new ServerPosition(900, 900);
        ServerPosition[] arbres = [new(303, 300), new(903, 900)];
        c.NoteDanger(attaque, T0);
        c.NoteDanger(mort, T0, death: true);
        c.NoteDanger(new ServerPosition(5000, 5000), T0);
        Assert.Equal(0, c.RetryOldDangers(T0.AddMinutes(20), arbres));
        Assert.Equal(1, c.RetryOldDangers(T0.AddMinutes(31), arbres));
        Assert.False(c.IsDangerous(attaque, T0.AddMinutes(31)));
        Assert.True(c.IsDangerous(mort, T0.AddMinutes(31)));
        Assert.Equal(1, c.RetryOldDangers(T0.AddMinutes(61), arbres));
        Assert.False(c.IsDangerous(mort, T0.AddMinutes(61)));
        // Un coin sans arbre connu reste évité (l'exploration ne va pas y chercher).
        Assert.True(c.IsDangerous(new ServerPosition(5000, 5000), T0.AddMinutes(61)));

        // Relecture : un coin « mort » prolongé par une attaque compte depuis cette attaque, pas depuis la mort.
        var c2 = new ZoneCircuit();
        c2.NoteDanger(mort, T0, death: true);
        c2.NoteDanger(mort, T0.AddHours(3.5));
        Assert.Equal(0, c2.RetryOldDangers(T0.AddHours(3.6), arbres));
        Assert.Equal(1, c2.RetryOldDangers(T0.AddHours(4.6), arbres));
    }

    // Graine 73001 (réaliste) : avant, 2 h 30 sans couper derrière deux coins dangereux, 1 142 troncs ; maintenant la nuit est réussie.
    [Fact]
    public async Task NuitRealisteSansAttenteDeplusieursHeures()
    {
        var (nuit, _) = await Jouer(Profil.Realiste, 73001, 8);
        Assert.True(nuit.Reussie, string.Join(" ; ", nuit.Ecarts.Prepend(nuit.Fin)));
    }
}
