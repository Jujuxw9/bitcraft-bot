using BitcraftBot.Engine;
using BitcraftBot.GameData;
using BitcraftBot.Server.World;

namespace BitcraftBot.Tests.EngineTests;

// Nourriture pour la nuit (Julien, 24/12) : 8 h complètes au lancement, sinon départ annulé avec ce qu'il y a et ce qu'il manque.
// Aliments copiés des vraies données (food_desc du 24/12) : Plain Roasted Fish 25 de faim, bonus 900 s ; Plain Bulb Rolls 75, 1800 s ;
// Zesty Deluxe Fish and Bulbs 75, 3600 s.
public class FoodReserveTests
{
    private const int Fish = 1, Rolls = 2, Deluxe = 3, Potion = 4, Berry = 5;

    private static readonly Dictionary<int, FoodInfo> Foods = new()
    {
        [Fish] = new(Fish, "Plain Roasted Fish", 25, 0, 0, [10], true, 900),
        [Rolls] = new(Rolls, "Plain Bulb Rolls", 75, 0, 0, [10, 20], true, 1800),
        [Deluxe] = new(Deluxe, "Zesty Deluxe Fish and Bulbs", 75, 0, 0, [11, 21], true, 3600),
        [Potion] = new(Potion, "Healing Potion", 0, 50, 0, [9], false),
        [Berry] = new(Berry, "Basic Berry", 1, 0, 0, [], false),
    };

    private static ItemStackInfo S(int id, int n) => new(id, n, false);

    private static FoodReserveResult Check(double sat, params ItemStackInfo[] sac) =>
        FoodReserve.Check(sat, 100, 0, sac, Foods)!;

    [Fact]
    public void UnknownWhenHungerOrBagNotRead()
    {
        Assert.Null(FoodReserve.Check(null, 100, 0, [S(Fish, 50)], Foods));
        Assert.Null(FoodReserve.Check(80, 100, 0, null, Foods));
        Assert.Null(FoodReserve.Check(80, 100, 0, [S(Fish, 50)], null));
    }

    [Fact]
    public void EmptyBagLastsOnlyTheCurrentHunger()
    {
        var r = Check(100);
        Assert.False(r.Enough);
        Assert.Equal(100, r.Lasts.TotalMinutes, 1);
        Assert.Equal(0, r.MealsInBag);
        Assert.NotNull(r.MissingCount);
        Assert.Contains("il manque environ", r.Text);
        Assert.Contains("Plain Roasted Fish", r.Text);
    }

    // Le bonus de 15 min fait manger un poisson toutes les 15 min, même ventre plein : c'est lui qui vide le sac.
    [Fact]
    public void BonusMealsAreCounted()
    {
        var many = Check(100, S(Fish, 40));
        Assert.True(many.Enough);
        Assert.Equal(32, many.Eaten);
        // 480 min de faim / 25 = 19 poissons suffiraient sans le bonus ; avec lui il en faut plus.
        var few = Check(100, S(Fish, 20));
        Assert.False(few.Enough);
        Assert.True(few.Lasts < FoodReserve.Night);
        Assert.Equal(Fish, Foods.Single(f => f.Value.Name == few.MissingName).Key);
        var fixedBag = Check(100, S(Fish, 20 + few.MissingCount!.Value));
        Assert.True(fixedBag.Enough);
        Assert.False(Check(100, S(Fish, 19 + few.MissingCount.Value)).Enough);
    }

    [Fact]
    public void LongerBonusNeedsFewerMeals()
    {
        var r = Check(100, S(Deluxe, 8));
        Assert.True(r.Enough);
        Assert.True(r.Eaten <= 8);
        Assert.False(Check(100, S(Deluxe, 3)).Enough);
    }

    [Fact]
    public void PotionBeforeFoodMeansNoMealAtAll()
    {
        var r = Check(100, S(Potion, 1), S(Fish, 50));
        Assert.True(r.Blocked);
        Assert.False(r.Enough);
        Assert.Null(r.MissingCount);
        Assert.Contains("potion", r.Text);
        // Potion après 5 poissons : une fois les 5 mangés, Maj+E prendrait la potion : les 50 suivants ne comptent pas.
        Assert.False(Check(100, S(Fish, 5), S(Potion, 1), S(Fish, 50)).Enough);
        Assert.True(Check(100, S(Fish, 50), S(Potion, 1)).Enough);
    }

    [Fact]
    public void CargoAndNonFoodAreIgnored()
    {
        var r = FoodReserve.Check(100, 100, 0, [new ItemStackInfo(Fish, 50, true), S(99, 10)], Foods)!;
        Assert.Equal(0, r.MealsInBag);
        Assert.False(r.Enough);
    }

    [Fact]
    public void BonusStillRunningIsUsed()
    {
        // Bonus encore actif au départ : pas de repas tout de suite, la nourriture tient au moins aussi longtemps.
        var a = FoodReserve.Check(100, 100, 0, [S(Rolls, 4)], Foods)!;
        var b = FoodReserve.Check(100, 100, 1800, [S(Rolls, 4)], Foods)!;
        Assert.True(b.Lasts >= a.Lasts);
    }

    [Fact]
    public void PreflightBlocksOnlyTheRealLaunch()
    {
        var short_ = Check(100, S(Fish, 5));
        var input = new PreflightInput(true, 100, 100, 125, false, true, true, Food: short_);
        var f3 = Preflight.Check(input);
        Assert.False(f3.CanStart);
        Assert.Contains(f3.Blocking, b => b.Contains("il en faut 8"));
        // Relance seule (gardien, reprise) : pas d'arrêt de la nuit pour ça.
        Assert.True(Preflight.Check(input with { Relaunch = true }).CanStart);
        Assert.True(Preflight.Check(input with { Food = Check(100, S(Fish, 40)) }).CanStart);
        // Sac pas lu : départ (la fenêtre l'écrit au journal).
        Assert.True(Preflight.Check(input with { Food = null }).CanStart);
    }

    // Durée du bonus lue comme le serveur : celle de l'effet de l'aliment, sinon celle du bonus (format réel de food_desc).
    [Fact]
    public void FoodBookReadsBonusDuration()
    {
        var dir = Directory.CreateTempSubdirectory().FullName;
        File.WriteAllText(Path.Combine(dir, "buff_type_desc.json"), """[{"id":5,"name":"Food Regen"},{"id":6,"name":"Food Buffs"}]""");
        File.WriteAllText(Path.Combine(dir, "buff_desc.json"), """[{"id":10,"buff_type_id":5,"description":"r","duration":900},{"id":20,"buff_type_id":6,"description":"b","duration":180}]""");
        File.WriteAllText(Path.Combine(dir, "item_desc.json"), """[{"id":1,"name":"Fish"},{"id":2,"name":"Rolls"},{"id":3,"name":"Berry"}]""");
        File.WriteAllText(Path.Combine(dir, "food_desc.json"), """
            [{"item_id":1,"hunger":25.0,"hp":0,"stamina":0,"buffs":[{"buff_id":10,"duration":null}]},
             {"item_id":2,"hunger":75.0,"hp":0,"stamina":0,"buffs":[{"buff_id":10,"duration":1800},{"buff_id":20,"duration":1800}]},
             {"item_id":3,"hunger":1.0,"hp":0,"stamina":0,"buffs":[]}]
            """);
        var book = FoodBook.Load(dir);
        Assert.Equal(900, book.Foods[1].RegenSeconds);
        Assert.Equal(1800, book.Foods[2].RegenSeconds);
        Assert.Null(book.Foods[3].RegenSeconds);
        Directory.Delete(dir, true);
    }
}
