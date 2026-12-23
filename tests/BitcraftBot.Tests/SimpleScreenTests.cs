using BitcraftBot.App;
using BitcraftBot.Engine;
using BitcraftBot.Server.World;

namespace BitcraftBot.Tests;

// Écran principal simplifié (Julien, 23/12 : trop d'options, un essai lancé sans le cycle complet).
public sealed class SimpleScreenTests
{
    [Fact]
    public void La_carte_F3_dit_quand_il_n_y_aura_pas_de_depot()
    {
        var cycle = LaunchCard.Of(EngineStatus.Idle, true, HarvestKind.Bois, 4);
        Assert.Equal("Cycle complet, bois T4", cycle.Title);
        Assert.Equal(LaunchTone.Cycle, cycle.Tone);
        var alone = LaunchCard.Of(EngineStatus.Idle, false, HarvestKind.Pierre, 2);
        Assert.Equal("Récolte seule, pierre T2", alone.Title);
        Assert.Contains("AUCUN DÉPÔT", alone.Detail);
        Assert.Equal(LaunchTone.SansDepot, alone.Tone);
        // F3 serait refusé : jamais de carte verte ; la récolte seule reste orange.
        var blocked = LaunchCard.Of(EngineStatus.Idle, true, HarvestKind.Bois, 4, "bot arrêté");
        Assert.Equal("F3 NE PEUT PAS ENCORE LANCER", blocked.Label);
        Assert.Equal(LaunchTone.Bloque, blocked.Tone);
        Assert.Equal(LaunchTone.SansDepot, LaunchCard.Of(EngineStatus.Idle, false, HarvestKind.Bois, 4, "bot arrêté").Tone);
    }

    // Pendant une tâche : la tâche, pas le choix du prochain F3.
    [Fact]
    public void La_carte_F3_montre_la_tache_en_cours()
    {
        var status = EngineStatus.Idle with { State = EngineState.EnMarche, TaskName = "Cycle complet : bois T4, dépôt à Riverwood", StepName = "Couper" };
        var view = LaunchCard.Of(status, false, HarvestKind.Bois, 2);
        Assert.Equal(status.TaskName, view.Title);
        Assert.Equal("Étape : Couper", view.Detail);
        Assert.Equal(LaunchTone.EnCours, view.Tone);
        Assert.Equal("Attente : endurance",
            LaunchCard.Of(status with { State = EngineState.EnAttente, WaitReason = "endurance" }, true, HarvestKind.Bois, 4).Detail);
    }

    [Fact]
    public void Chaque_ecart_est_dit_et_le_bouton_les_remet_tous()
    {
        Assert.Empty(new LocalSettings().NotRecommended(false));
        var s = new LocalSettings
        {
            FullCycleEnabled = false, StoneEnabled = true, ForageEnabled = true, GoatOut = false, AutoEatEnabled = false,
            AutoResumeEnabled = false, AutoAbilitiesEnabled = false, TravelEnabled = false, StartupClicksEnabled = false,
            StopOnBagFullEnabled = false, StashMealsEnabled = true, PlanBEnabled = true, TargetTrees = 3, StopAtTime = "07:00",
            OverlayTier = 4, StopOnMouseMove = false, GuardEnabled = true,
        };
        Assert.Equal(15, s.NotRecommended(true).Count);
        s.ApplyRecommended();
        Assert.Empty(s.NotRecommended(false));
        // Pas touchés : palier, arrêt à la souris, garde de nuit.
        Assert.Equal(4, s.OverlayTier);
        Assert.False(s.StopOnMouseMove);
        Assert.True(s.GuardEnabled);
    }
}
