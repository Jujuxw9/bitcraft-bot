using BitcraftBot.Sim;
using BitcraftBot.Sim.Corses;

namespace BitcraftBot.Tests.SimTests;

// 25/12 : repas automatique de la fenêtre (MainWindow.Meals.cs, MealPlanner) imité par le simulateur (SimWorld.AppAutoEat). Avant,
// une faim vidée d'un coup pendant un trajet tuait le personnage dans le simulateur alors que la fenêtre aurait mangé
// (dangers dur 74016, toutes réaliste 73005 de la grande série v0.5.28). Un test vert ne prouve rien en jeu.
[Collection(DangerMemory.Name)]
public class RepasFenetreTests
{
    private static NightRunner Nuit(bool repasFenetre) =>
        new(NuitCalme.Pour(5) with { Duration = TimeSpan.FromHours(2), AppAutoEat = repasFenetre }, assist: false) { EscapeAfter5Min = true };

    // Faim mise à 0 pendant chaque trajet : la fenêtre mange, aucune mort de faim.
    private static void FaimVideeEnTrajet(NightRunner n)
    {
        var derniere = DateTimeOffset.MinValue;
        n.World.FaultHooks.Add(_ =>
        {
            if (n.World.Dest is not null && n.World.Cutting is null && n.World.Now - derniere > TimeSpan.FromMinutes(20))
            {
                derniere = n.World.Now;
                n.World.Drain(satiation: 0);
            }
        });
    }

    [Fact]
    public async Task FaimVideePendantUnTrajetLaFenetreMange()
    {
        var n = Nuit(repasFenetre: true);
        FaimVideeEnTrajet(n);
        await n.RunAsync().WaitAsync(TimeSpan.FromSeconds(120));
        Assert.True(n.World.Tally.AutoMeals > 0);
        Assert.DoesNotContain(n.World.Tally.Anomalies, a => a.Text.Contains("(faim)", StringComparison.Ordinal));
    }
}
