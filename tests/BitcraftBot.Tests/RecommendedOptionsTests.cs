using System.Text.Json;
using BitcraftBot.App;
using BitcraftBot.Engine;
using BitcraftBot.Perception.Screen;
using BitcraftBot.Server.World;

namespace BitcraftBot.Tests;

// Essai du 23/12 (v0.5.22) : « Cycle complet » était éteint dans le fichier de Julien, et rien à l'écran ne le disait.
public sealed class RecommendedOptionsTests : IDisposable
{
    private readonly string _path = Path.Combine(Path.GetTempPath(), $"config-{Guid.NewGuid():N}.json");

    public void Dispose() => File.Delete(_path);

    // Fichier écrit par la v0.5.22 : pas de numéro d'options, cycle éteint, préférences de Julien.
    private void WriteOldFile() => File.WriteAllText(_path, """
        { "FullCycleEnabled": false, "StoneEnabled": true, "PlanBEnabled": true, "TargetTrees": 3, "StopAtTime": "07:00",
          "OverlayEnabled": false, "OverlayTier": 4, "StopOnMouseMove": false, "GuardEnabled": true, "ServerRegion": 18 }
        """);

    [Fact]
    public void Un_ancien_fichier_recoit_les_options_recommandees_une_seule_fois()
    {
        WriteOldFile();
        var s = LocalSettings.Load(_path);
        Assert.True(s.RecommendedJustApplied);
        Assert.True(s.FullCycleEnabled);
        Assert.False(s.StoneEnabled);
        Assert.False(s.PlanBEnabled);
        Assert.Null(s.TargetTrees);
        Assert.Null(s.StopAtTime);
        // Le panneau est toujours là au démarrage : il dit ce que F3 lancera.
        Assert.True(s.OverlayEnabled);
        // Préférences gardées.
        Assert.Equal(4, s.OverlayTier);
        Assert.False(s.StopOnMouseMove);
        Assert.True(s.GuardEnabled);

        // Julien l'éteint ensuite : son choix reste, au démarrage suivant et à ceux d'après.
        s.FullCycleEnabled = false;
        s.TargetTrees = 2;
        s.Save(_path);
        for (var i = 0; i < 2; i++)
        {
            var again = LocalSettings.Load(_path);
            Assert.False(again.RecommendedJustApplied);
            Assert.False(again.FullCycleEnabled);
            Assert.Equal(2, again.TargetTrees);
            again.Save(_path);
        }
    }

    [Theory]
    [InlineData(null)]
    [InlineData("pas du JSON")]
    public void Sans_fichier_lisible_le_cycle_complet_est_allume_et_le_choix_suivant_reste(string? content)
    {
        if (content is not null)
        {
            File.WriteAllText(_path, content);
        }
        var s = LocalSettings.Load(_path);
        Assert.True(s.FullCycleEnabled);
        Assert.False(s.StoneEnabled || s.ForageEnabled || s.PlanBEnabled || s.StashMealsEnabled || s.MaxDurationEnabled);
        s.FullCycleEnabled = false;
        s.Save(_path);
        Assert.False(LocalSettings.Load(_path).FullCycleEnabled);
    }

    [Fact]
    public void Le_panneau_dit_le_mode_avant_et_pendant()
    {
        var cycle = OverlayPanel.Lines(EngineStatus.Idle, DateTimeOffset.UnixEpoch, new PanelContext(4, FullCycle: true));
        Assert.Equal("F3 lance : CYCLE COMPLET, bois T4, avec dépôt", cycle.Lines[1]);
        var alone = OverlayPanel.Lines(EngineStatus.Idle, DateTimeOffset.UnixEpoch, new PanelContext(4));
        Assert.Equal("F3 lance : RÉCOLTE SEULE, bois T4, sans dépôt", alone.Lines[1]);

        var running = EngineStatus.Idle with { State = EngineState.EnMarche, TaskName = "Cycle complet : bois T4, dépôt à Riverwood" };
        Assert.Equal("Tâche  Cycle complet : bois T4, dépôt à Riverwood",
            OverlayPanel.Lines(running, DateTimeOffset.UnixEpoch, new PanelContext(4, FullCycle: true)).Lines[1]);
        foreach (var kind in Enum.GetValues<HarvestKind>())
        {
            Assert.True($"F3 lance : {OverlayPanel.Mode(true, kind, 10)}".Length <= OverlayPanel.Width);
            Assert.True($"F3 lance : {OverlayPanel.Mode(false, kind, 10)}".Length <= OverlayPanel.Width);
        }
    }

    // Un coup pas parti sur le bon arbre bloquait les actions : arrêt jamais relancé, donc fin de la nuit.
    [Theory]
    [InlineData(InteractVerdict.Confirmed, 5UL, false, true)]
    [InlineData(InteractVerdict.Confirmed, null, false, true)]
    [InlineData(InteractVerdict.Confirmed, 7UL, true, true)]
    [InlineData(InteractVerdict.Confirmed, 7UL, false, false)]
    [InlineData(InteractVerdict.NoTarget, 5UL, true, false)]
    [InlineData(InteractVerdict.Unchecked, 5UL, true, false)]
    [InlineData(null, 5UL, true, false)]
    public void Un_coup_pas_parti_sur_le_bon_arbre_est_un_simple_echec(InteractVerdict? verdict, ulong? before, bool screenClear, bool harmless) =>
        Assert.Equal(harmless, InteractCheck.HarmlessMiss(verdict, 7, before, 7, screenClear));

    [Theory]
    [InlineData(9UL)]
    [InlineData(null)]
    public void Une_autre_cible_a_la_fin_de_l_attente_n_est_pas_un_simple_echec(ulong? now) =>
        Assert.False(InteractCheck.HarmlessMiss(InteractVerdict.Confirmed, 7, 7, now, true));

    // Avant : les touches du chariot n'étaient pas contrôlées, et un mauvais réglage n'était dit qu'au journal.
    [Fact]
    public void Une_touche_du_chariot_changee_est_dite_au_F3()
    {
        var report = GameSettingsInventory.Build(_ => null, azerty: true);
        Assert.DoesNotContain(GameSettingsNeeds.Problems(report), p => p.Contains("Quick"));
        var moved = report with
        {
            Keybinds = report.Keybinds.Select(k => k.Action == "Quick Board" ? k with { PrimaryPath = "<Keyboard>/g", Primary = "G" } : k).ToList(),
        };
        var problem = Assert.Single(GameSettingsNeeds.Problems(moved), p => p.Contains("Quick Board"));
        Assert.Contains("Maj + B", problem);

        var check = Preflight.Check(new PreflightInput(true, 80, 100, 200, false, true, true, GameSettings: [problem]));
        Assert.True(check.CanStart);
        Assert.Contains("Quick Board", Assert.Single(check.Warnings));
    }
}
