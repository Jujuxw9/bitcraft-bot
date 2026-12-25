using BitcraftBot.Engine;
using BitcraftBot.Server.World;
using BitcraftBot.Sim;

namespace BitcraftBot.Tests.EngineTests;

// 24/12 : essai court d'un tour (case de l'onglet Nuit) : un tour, puis arrêt, avec le bilan des gestes.
[Collection(DangerMemory.Name)]
public class OneTourTrialTests
{
    private static readonly DateTimeOffset T0 = new(2026, 12, 26, 18, 0, 0, TimeSpan.Zero);

    private static TrialReport.StepLine Step(int minute, string name, bool? ok, string detail = "preuve") =>
        new(T0.AddMinutes(minute), name, TimeSpan.FromSeconds(5), ok, detail);

    [Fact]
    public void Le_bilan_dit_vu_rate_ou_pas_essaye_pour_chaque_geste()
    {
        var rows = TourCheck.Rows(
        [
            Step(0, "Sortir le chariot et la chèvre", true, "véhicules prêts"),
            Step(1, "Aller couper : zone (1, 2)", true),
            Step(2, "Choisir un arbre", true, "aucun arbre trouvé (pente)"),
            Step(3, "Choisir un arbre", true, "« Mature Pine Tree »"),
            Step(4, "Frapper « Mature Pine Tree »", false, "coup pas parti"),
            Step(5, "Frapper « Mature Pine Tree »", true, "récolte vue sur le serveur"),
            Step(6, "Couper « Mature Pine Tree »", true, HarvestWoodLoop.DepositTimeReason),
            Step(20, "Aller à Riverwood", false, "trajet figé"),
            Step(30, "Aller à Riverwood (reprise 2)", false, "marche bloquée"),
        ]);
        string State(string g) => rows.Single(r => r.Gesture.StartsWith(g, StringComparison.Ordinal)).State;
        Assert.Equal(TourCheck.Gestures.Count, rows.Count);
        Assert.Equal(TourCheck.Seen, State("Sortir le chariot"));
        // « aucun arbre trouvé » ne prouve pas le choix : l'étape suivante, si.
        Assert.Equal(T0.AddMinutes(3), rows.Single(r => r.Gesture.StartsWith("Choisir", StringComparison.Ordinal)).At);
        Assert.Equal(TourCheck.Seen, State("Premier coup"));
        var trip = rows.Single(r => r.Gesture.StartsWith("Tirer le chariot", StringComparison.Ordinal));
        Assert.Equal(TourCheck.Failed, trip.State);
        Assert.Equal("marche bloquée", trip.Detail);
        Assert.Equal(T0.AddMinutes(30), trip.At);
        Assert.Equal(TourCheck.NotTried, State("Déposer"));
        // 10 min de coupe ne prouvent pas la chute d'un T4 (relecture PR 106).
        var cut = rows.Single(r => r.Gesture.StartsWith("Couper", StringComparison.Ordinal));
        Assert.Equal(TourCheck.NotTried, cut.State);
        Assert.StartsWith("commencé, pas fini", cut.Detail);
        Assert.Equal(TourCheck.Seen, TourCheck.Rows([Step(1, "Couper « Pine »", true, "« Pine » abattu (santé à 0)")])
            .Single(r => r.Gesture.StartsWith("Couper", StringComparison.Ordinal)).State);
        // Le premier trajet vers la coupe n'est pas le retour : seul un trajet après le dépôt compte.
        Assert.Equal(TourCheck.NotTried, State("Retour à la coupe"));
        Assert.Contains(TourCheck.LogLines([]), l => l.EndsWith(": pas essayé", StringComparison.Ordinal));
    }

    [Fact]
    public void Le_controle_des_8_h_de_nourriture_ne_bloque_pas_un_essai_court()
    {
        var food = new FoodReserveResult(TimeSpan.FromHours(3), false, 12, 12, 600, 20, "Plat", false);
        var night = Preflight.Check(new PreflightInput(true, 80, 100, 200, false, true, true, Food: food));
        Assert.False(night.CanStart);
        var trial = Preflight.Check(new PreflightInput(true, 80, 100, 200, false, true, true, Food: food, ShortTrial: true));
        Assert.True(trial.CanStart);
    }

    // Relecture PR 106 : le gardien ne relance jamais un essai court (la case perdue en ferait une nuit de 8 h).
    [Fact]
    public void Le_gardien_ne_reprend_jamais_un_essai_court()
    {
        var cp = new TaskCheckpoint { SavedAt = T0, Cycle = "{\"ForestX\":1,\"ForestZ\":2,\"Zones\":null,\"MissPauses\":0,\"OneTour\":true}" };
        Assert.Contains("essai court", WoodCycleLoop.WhyNoGuardianResume(cp, T0.AddMinutes(5)));
        Assert.Null(WoodCycleLoop.WhyNoGuardianResume(cp with { Cycle = "{\"ForestX\":1,\"ForestZ\":2,\"Zones\":null,\"MissPauses\":0}" }, T0.AddMinutes(5)));
    }

    [Fact]
    public void La_carte_F3_annonce_l_essai_court()
    {
        var view = LaunchCard.Of(EngineStatus.Idle, true, HarvestKind.Bois, 4, oneTour: true);
        Assert.Equal("Essai court : un tour, bois T4", view.Title);
        Assert.Equal(LaunchTone.Cycle, view.Tone);
        Assert.Equal("Cycle complet, bois T4", LaunchCard.Of(EngineStatus.Idle, true, HarvestKind.Bois, 4).Title);
    }

    // Le vrai cycle dans le simulateur : un tour (coupe limitée à 10 min), dépôt, retour, puis fin normale.
    [Theory]
    [InlineData("realiste", 73001)]
    [InlineData("dur", 74004)]
    public async Task Le_cycle_fait_un_seul_tour_puis_s_arrete(string scenario, int seed)
    {
        var night = new NightRunner(SimConfig.Scenario(scenario, seed), assist: false) { EscapeAfter5Min = true, OneTour = true };
        await night.RunAsync().WaitAsync(TimeSpan.FromSeconds(120));
        Assert.True(night.TourDone, night.EndReason);
        Assert.Equal(1, night.Counters.GetValueOrDefault(WoodCycleLoop.Deposits));
        // 25/12 : marche à la vraie vitesse du jeu (1,04 case/s au lieu de 2) : le tour « dur » prend près d'une heure.
        Assert.True(night.EndedAt - SimConfig.Scenario(scenario, seed).Start < TimeSpan.FromHours(1.5));
        Assert.NotNull(night.TourBilan);
        Assert.DoesNotContain("**raté**", night.TourBilan);
    }
}
