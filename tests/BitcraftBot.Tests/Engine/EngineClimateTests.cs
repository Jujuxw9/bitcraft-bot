using BitcraftBot.Engine;
using BitcraftBot.Server.World;

namespace BitcraftBot.Tests.EngineTests;

// Froid ou ennemi : une baisse de vie due en entier au climat (dit par le serveur, jeu 1.1) ne fait plus fuir.
// Le moindre doute fait fuir, comme avant.
public sealed class EngineClimateTests
{
    private static readonly DateTimeOffset T0 = new(2026, 12, 22, 3, 0, 0, TimeSpan.Zero);

    // Ennemi agressif dans les parages (15 cases), sans poursuite : le cas où toute baisse de vie faisait fuir.
    private static readonly DangerAssessment EnemyAround = new(DangerLevel.Vigilance, "Jakyl est proche", []) { EnemiesRead = true, EnemyNear = true };

    private static GuardInput At(double seconds, double health, double climate, DangerAssessment? danger = null) => new()
    {
        Now = T0.AddSeconds(seconds),
        Health = health,
        MaxHealth = 100,
        Satiation = 50,
        ClimateDamage = climate,
        Danger = danger ?? EnemyAround,
    };

    private static bool Flees(Guards g, GuardInput i) => g.Evaluate(i) is { Action: GuardAction.Stop, End.Kind: StopKind.Attaque };

    [Fact]
    public void ColdAloneDoesNotFleeEvenWithAnEnemyAround()
    {
        var g = new Guards();
        Assert.False(Flees(g, At(0, 100, 0)));
        // Une perte de 1 toutes les 5 s, vie lue chaque seconde.
        for (var t = 1; t <= 200; t++)
        {
            Assert.False(Flees(g, At(t, 100 - t / 5, t / 5)));
        }
    }

    [Fact]
    public void ColdTicksWithRegenerationDoNotFlee()
    {
        var g = new Guards();
        g.Evaluate(At(0, 100, 0));
        // Dégâts comptés juste avant que la baisse soit visible, puis un peu de vie regagnée.
        Assert.False(Flees(g, At(1, 100, 2)));
        Assert.False(Flees(g, At(1.25, 98.25, 2)));
        Assert.False(Flees(g, At(3, 99, 2)));
        Assert.False(Flees(g, At(5, 97, 4)));
    }

    [Theory]
    // Coup d'un ennemi, sans aucun froid.
    [InlineData(90, 0)]
    // Coup et froid ensemble : le froid n'explique pas tout.
    [InlineData(90, 2)]
    public void AnythingColdDoesNotExplainFlees(double health, double climate)
    {
        var g = new Guards();
        g.Evaluate(At(0, 100, 0));
        Assert.True(Flees(g, At(1, health, climate)));
    }

    [Fact]
    public void OldColdNeverHidesALaterHit()
    {
        var g = new Guards();
        g.Evaluate(At(0, 100, 0));
        // Froid compensé par la vie regagnée : aucune baisse vue.
        Assert.False(Flees(g, At(1, 100, 5)));
        Assert.False(Flees(g, At(3, 100, 5)));
        Assert.False(Flees(g, At(5, 100, 5)));
        Assert.True(Flees(g, At(5.25, 95, 5)));

        // Même chose sans lecture entre les deux.
        g = new Guards();
        g.Evaluate(At(0, 100, 0));
        g.Evaluate(At(1, 100, 5));
        Assert.True(Flees(g, At(5, 95, 5)));
    }

    [Fact]
    public void ColdPiledUpWhileNobodyWasReadingGivesNoCredit()
    {
        var g = new Guards();
        g.Evaluate(At(0, 100, 0));
        Assert.True(Flees(g, At(60, 90, 40)));
    }

    // Froid chaque seconde, rendu par la nourriture : rien ne s'accumule, un coup d'ennemi fait toujours fuir.
    [Theory]
    [InlineData(5, 2)]
    [InlineData(30, 2)]
    [InlineData(30, 1)]
    public void SteadyColdWithFoodNeverHidesAHit(int seconds, int food)
    {
        var g = new Guards();
        var now = new DateTime(2026, 12, 22, 3, 0, 0);
        var trip = new TravelGuard(1000, 0, 600, now);
        TravelState Step(double s, double h, double c) => trip.Update(now.AddSeconds(s), s, 0, h, now.AddSeconds(s), c, 100);
        double health = 100, climate = 0;
        g.Evaluate(At(0, health, climate));
        Step(0, health, climate);
        for (var quarter = 1; quarter <= seconds * 4; quarter++)
        {
            if (quarter % 4 == 0)
            {
                (health, climate) = (health - 2 + food, climate + 2);
            }
            Assert.False(Flees(g, At(quarter / 4d, health, climate)));
            Assert.Equal(TravelState.EnRoute, Step(quarter / 4d, health, climate));
        }
        Assert.True(Flees(g, At(seconds + 0.25, health - 10, climate)));
        Assert.Equal(TravelState.Danger, Step(seconds + 0.25, health - 10, climate));
    }

    [Fact]
    public void ColdUsedOnceDoesNotExplainTheNextHit()
    {
        var g = new Guards();
        g.Evaluate(At(0, 100, 0));
        Assert.False(Flees(g, At(1, 95, 5)));
        Assert.True(Flees(g, At(1.25, 90, 5)));
    }

    [Fact]
    public void ChasingEnemyAndLowHealthStillFlee()
    {
        var chased = new DangerAssessment(DangerLevel.Fuite, "Jakyl me poursuit", []) { EnemiesRead = true, EnemyNear = true };
        var g = new Guards();
        g.Evaluate(At(0, 100, 0));
        Assert.True(Flees(g, At(1, 99, 1, chased)));

        g = new Guards();
        g.Evaluate(At(0, 51, 0));
        Assert.True(Flees(g, At(1, 49, 2)));
    }

    [Fact]
    public void ReaderRestartedFromZeroGivesNoCredit()
    {
        var g = new Guards();
        g.Evaluate(At(0, 100, 50));
        g.Evaluate(At(1, 100, 0));
        Assert.True(Flees(g, At(2, 90, 0)));
    }

    [Fact]
    public void TripGoesOnInTheColdAndStopsWhenHit()
    {
        var now = new DateTime(2026, 12, 22, 3, 0, 0);
        var trip = new TravelGuard(20, 0, 20, now);
        TravelState Step(double s, double health, double climate) => trip.Update(now.AddSeconds(s), s, 0, health, now.AddSeconds(s), climate, 100);
        Assert.Equal(TravelState.EnRoute, Step(0, 100, 0));
        Assert.Equal(TravelState.EnRoute, Step(1, 98, 2));
        Assert.Equal(TravelState.EnRoute, Step(2, 96, 4));
        Assert.Equal(TravelState.Danger, Step(3, 90, 4));
    }
}
