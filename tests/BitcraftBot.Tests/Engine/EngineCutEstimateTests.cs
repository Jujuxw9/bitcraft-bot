using BitcraftBot.Engine;
using BitcraftBot.Server.World;

namespace BitcraftBot.Tests.EngineTests;

// v0.5.9 (E-008) : estimation du temps de coupe (repos d'endurance et repas compris).
public class EngineCutEstimateTests
{
    private static ServerPosition At(double east, double north) => new(east * 3, north * 3);

    private static NearbyResource Pine(ulong id, bool mature, double east, double north, int? health = null) =>
        new(id, (mature ? 26 : 16), mature ? "Mature Pine Tree" : "Young Pine Tree", 4, "Tree", At(east, north), 0)
        {
            Health = health ?? (mature ? 80000 : 20000),
            MaxHealth = mature ? 80000 : 20000,
        };

    [Fact]
    public void OneMatureT4IsAboutSeventyFiveMinutesLikeThe19DecTrial()
    {
        var e = CutTimeEstimator.Estimate([Pine(1, true, 102, 100)], At(100, 100), null, satiation: 100, maxSatiation: 100);
        Assert.InRange(e.Total.TotalMinutes, 72, 80);
        Assert.InRange(e.Rest.TotalMinutes, 6, 8);
        // Faim 100, ~76 min à 1 par minute : premier repas sous 30 (après 70 min), un seul.
        Assert.Equal(CutTimeEstimator.MealPause, e.Meals);
        Assert.False(e.Rough);
        Assert.Contains("1 arbre T4 (1 mûr, 0 jeune)", e.Text(4));
    }

    [Fact]
    public void WithoutFoodBonusRestsAreMuchLonger()
    {
        var with = CutTimeEstimator.Estimate([Pine(1, false, 102, 100)], At(100, 100), null);
        var without = CutTimeEstimator.Estimate([Pine(1, false, 102, 100)], At(100, 100), null, foodBonus: false, satiation: 100, maxSatiation: 100);
        Assert.True(without.Rest > with.Rest * 20);
    }

    [Fact]
    public void WithoutFoodBonusLongRestsLastOnlyUntilTheFirstMeal()
    {
        // Faim 32 : premier repas presque tout de suite, puis repos courts : bien moins qu'avec des repos longs tout du long.
        var soon = CutTimeEstimator.Estimate([Pine(1, true, 102, 100)], At(100, 100), null, foodBonus: false, satiation: 32, maxSatiation: 100);
        var late = CutTimeEstimator.Estimate([Pine(1, true, 102, 100)], At(100, 100), null, foodBonus: false, satiation: 100, maxSatiation: 100);
        Assert.True(soon.Rest < late.Rest);
        Assert.True(soon.Rest < TimeSpan.FromMinutes(12));
        Assert.Equal("1 h 00", CutTimeEstimator.Format(TimeSpan.FromMinutes(59.7)));
    }

    [Fact]
    public void MeasuredRateIncludesRestsAndMealsOnce()
    {
        // Rythme mesuré de 1 000 points/min repos compris : 20 000 points = 20 min de coupe + repos, repas compris, pas en plus.
        var e = CutTimeEstimator.Estimate([Pine(1, false, 102, 100)], At(100, 100), 1000);
        Assert.Equal(20, (e.Cut + e.Rest).TotalMinutes, 3);
        Assert.Equal(TimeSpan.Zero, e.Meals);
        Assert.Contains("repas compris", e.Text(4));
        Assert.Contains("rythme mesuré", e.Text(4));
    }

    [Fact]
    public void OtherTierWithoutMeasureIsRough()
    {
        Assert.True(CutTimeEstimator.Estimate([Pine(1, false, 102, 100)], At(100, 100), null, tier: 2).Rough);
        Assert.Contains("aucun arbre T4", CutTimeEstimator.Estimate([], At(100, 100), null).Text(4));
    }

    [Fact]
    public void MealsStartUnderThirtyPercent()
    {
        Assert.Equal(0, CutTimeEstimator.Meals(30, 25, satiation: 80, maxSatiation: 100));
        Assert.Equal(1, CutTimeEstimator.Meals(60, 25, satiation: 80, maxSatiation: 100));
        Assert.Equal(3, CutTimeEstimator.Meals(110, 25, satiation: 80, maxSatiation: 100));
    }

    [Fact]
    public void PlanFollowsTheRealChoiceOrder()
    {
        var trees = new[] { Pine(1, true, 103, 100), Pine(2, false, 100, 103), Pine(3, true, 98, 100), Pine(4, true, 104, 103) };
        var me = At(100, 100);
        var cart = At(101, 101);
        var plan = TreePlan.Next(trees, 4, me, cart, new HashSet<ulong>(), 6);
        // Suite de TreeChooser.Choose depuis l'arbre précédent, sans le reprendre.
        var expected = new List<ulong>();
        var taken = new HashSet<ulong>();
        var at = me;
        while (TreeChooser.Choose(trees, 4, at, cart, taken) is { } next)
        {
            expected.Add(next.EntityId);
            taken.Add(next.EntityId);
            at = next.Position;
        }
        Assert.Equal(expected, plan.Select(t => t.EntityId));
        Assert.Equal(2, TreePlan.Next(trees, 4, me, cart, new HashSet<ulong>(), 2).Count);
        // Liste noire respectée.
        Assert.DoesNotContain(3UL, TreePlan.Next(trees, 4, me, cart, new HashSet<ulong> { 3 }, 6).Select(t => t.EntityId));
    }
}
