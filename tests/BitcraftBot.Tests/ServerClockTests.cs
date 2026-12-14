using BitcraftBot.Server.World;

namespace BitcraftBot.Tests;

// Heure du serveur : un flux muet n'est jamais vu comme « à jour ».
public class ServerClockTests
{
    private static readonly DateTimeOffset T0 = new(2026, 12, 14, 2, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Rien_recu_depuis_la_connexion_n_est_pas_a_jour()
    {
        var clock = new ServerClock();
        Assert.True(clock.IsLateAt(T0));
        Assert.Null(clock.SilenceAt(T0));
    }

    [Fact]
    public void Flux_muet_au_dela_du_delai_est_en_retard_meme_sans_retard_mesure()
    {
        var clock = new ServerClock();
        clock.Heard(T0);
        Assert.False(clock.IsLateAt(T0.AddSeconds(10)));
        Assert.Equal(TimeSpan.Zero, clock.Lag);
        Assert.True(clock.IsLateAt(T0 + ServerClock.SilenceLimit + TimeSpan.FromSeconds(1)));
        Assert.Equal(46, clock.SilenceAt(T0.AddSeconds(46))!.Value.TotalSeconds, 3);
    }

    [Fact]
    public void Une_ligne_datee_compte_comme_message_recu()
    {
        var clock = new ServerClock();
        clock.Observe(T0.ToUnixTimeMilliseconds(), T0.AddSeconds(0.2));
        Assert.False(clock.IsLateAt(T0.AddSeconds(1)));
        // Personnage au repos mais serveur qui parle : à jour.
        clock.Heard(T0.AddSeconds(40));
        Assert.False(clock.IsLateAt(T0.AddSeconds(70)));
    }

    [Fact]
    public void Un_message_plus_ancien_ne_recule_pas_l_heure_du_dernier_message()
    {
        var clock = new ServerClock();
        clock.Heard(T0.AddSeconds(30));
        clock.Heard(T0);
        Assert.Equal(10, clock.SilenceAt(T0.AddSeconds(40))!.Value.TotalSeconds, 3);
    }

    [Fact]
    public void Remise_a_zero_oublie_le_dernier_message()
    {
        var clock = new ServerClock();
        clock.Heard(T0);
        clock.Reset();
        Assert.True(clock.IsLateAt(T0));
    }
}
