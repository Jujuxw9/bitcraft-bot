using BitcraftBot.App;
using BitcraftBot.Engine;
using BitcraftBot.Perception.Screen;

namespace BitcraftBot.Tests;

// Lancement plus rapide et départ tout seul (Julien, 24/12).
public sealed class FastStartupTests
{
    private static readonly DateTime T0 = new(2026, 12, 24, 1, 0, 0);
    private static readonly AutoStartInput Ready = new(Enabled: true, BotRunning: true, Taken: false, Halted: null, NotReady: null);

    private static DateTime At(double s) => T0.AddSeconds(s);

    [Fact]
    public void Lectures_rapprochees_le_clic_part_a_la_deuxieme_image()
    {
        var plan = new StartupPlan(T0);
        Assert.Equal(StartupStep.Attendre, plan.Next(GameScreen.Accueil, At(1), false, At(1.05)));
        // Même image relue : ne compte pas.
        Assert.Equal(StartupStep.Attendre, plan.Next(GameScreen.Accueil, At(1), false, At(1.2)));
        Assert.Equal(StartupStep.CliquerAccueil, plan.Next(GameScreen.Accueil, At(1.3), false, At(1.35)));
    }

    // Accueil pas encore à l'écoute : nouveau clic après 3 s, 6 au plus.
    [Fact]
    public void L_accueil_est_reclique_apres_3_s_six_fois_au_plus()
    {
        var plan = new StartupPlan(T0);
        var clicks = new List<double>();
        var step = StartupStep.Attendre;
        for (var s = 0.25; s < 60 && step != StartupStep.Abandon; s += 0.25)
        {
            step = plan.Next(GameScreen.Accueil, At(s), false, At(s));
            if (step == StartupStep.CliquerAccueil)
            {
                clicks.Add(s);
                plan.Clicked(step, At(s));
            }
        }
        Assert.Equal([0.5, 3.5, 6.5, 9.5, 12.5, 15.5], clicks);
        Assert.Equal(StartupStep.Abandon, step);
    }

    [Fact]
    public void Eteint_par_defaut_et_pas_touche_par_les_reglages_recommandes()
    {
        Assert.False(new LocalSettings().AutoStartInGame);
        var on = new LocalSettings { AutoStartInGame = true };
        on.ApplyRecommended();
        Assert.True(on.AutoStartInGame);
        Assert.Empty(on.NotRecommended(false));
        Assert.Equal(AutoStartStep.Fini, new AutoStartRule(T0).Next(Ready with { Enabled = false }, T0));
    }

    [Fact]
    public void Compte_a_rebours_puis_un_seul_depart()
    {
        var rule = new AutoStartRule(T0);
        Assert.Equal(AutoStartStep.Attendre, rule.Next(Ready with { NotReady = "chargement" }, At(1)));
        Assert.False(rule.Counting);
        Assert.Equal(AutoStartStep.Compter, rule.Next(Ready, At(10)));
        Assert.True(rule.Counting);
        Assert.Equal(5, rule.SecondsLeft);
        Assert.Equal(AutoStartStep.Compter, rule.Next(Ready, At(14.5)));
        Assert.Equal(1, rule.SecondsLeft);
        Assert.Equal(AutoStartStep.Lancer, rule.Next(Ready, At(15)));
        Assert.Equal(AutoStartStep.Fini, rule.Next(Ready, At(16)));
    }

    [Fact]
    public void Une_fenetre_ouverte_reprend_le_compte_a_zero()
    {
        var rule = new AutoStartRule(T0);
        rule.Next(Ready, At(10));
        Assert.Equal(AutoStartStep.Attendre, rule.Next(Ready with { NotReady = "fenêtre ouverte" }, At(14)));
        Assert.Equal(AutoStartStep.Compter, rule.Next(Ready, At(16)));
        Assert.Equal(5, rule.SecondsLeft);
    }

    [Fact]
    public void F8_annule_pour_de_bon()
    {
        var rule = new AutoStartRule(T0);
        rule.Next(Ready, At(10));
        rule.Cancel("annulé par F8");
        Assert.False(rule.Counting);
        Assert.Equal(AutoStartStep.Fini, rule.Next(Ready, At(20)));
        Assert.Equal("annulé par F8", rule.Why);
    }

    // Un arrêt (F7, F8, mort, voile), le bot arrêté ou une tâche déjà lancée : jamais de départ, même si tout redevient normal.
    [Fact]
    public void Jamais_de_depart_apres_un_arret()
    {
        foreach (var stop in new[] { Ready with { Halted = "personnage mort" }, Ready with { BotRunning = false }, Ready with { Taken = true } })
        {
            var rule = new AutoStartRule(T0);
            rule.Next(Ready, At(10));
            Assert.Equal(AutoStartStep.Fini, rule.Next(stop, At(12)));
            Assert.Equal(AutoStartStep.Fini, rule.Next(Ready, At(30)));
        }
    }

    [Fact]
    public void Abandon_apres_5_minutes_sans_etre_pret()
    {
        var rule = new AutoStartRule(T0);
        Assert.Equal(AutoStartStep.Attendre, rule.Next(Ready with { NotReady = "chargement" }, At(299)));
        Assert.Equal(AutoStartStep.Fini, rule.Next(Ready with { NotReady = "chargement" }, At(301)));
    }
}
