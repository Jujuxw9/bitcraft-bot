using BitcraftBot.GameData;
using BitcraftBot.Server;
using BitcraftBot.Server.World;
using Xunit;

namespace BitcraftBot.Tests;

// v0.4.54 (D-110, ligne 9 du 07/12) : P6 niveau de métier et bonus exigés ; P10 reprise après l'endurance ;
// P14 arbres qui repoussent sur place.
public class V0454Tests
{
    private const int Axe = 101;
    private const int Forestry = 2;

    // Hache niveau 3 ; arbres T1 à T3 : Foresterie 1, 20 et 30 (règle du serveur).
    private static readonly Dictionary<int, ToolInfo> Tools = new() { [Axe] = new ToolInfo(Axe, HarvestReach.Axe, 3) };

    private static readonly Dictionary<int, ExtractionInfo> Extractions = new()
    {
        [11] = new ExtractionInfo(11, 1, 1, HarvestReach.Axe, 1, Forestry, 1),
        [12] = new ExtractionInfo(12, 1, 2, HarvestReach.Axe, 2, Forestry, 20),
        [13] = new ExtractionInfo(13, 1, 3, HarvestReach.Axe, 3, Forestry, 30),
        [14] = new ExtractionInfo(14, 1, 1, HarvestReach.Axe, 1, Forestry, 1, [555]),
    };

    private static readonly ResourceInfo[] Resources =
    [
        new(11, "Mature Oak Tree", 1, "Tree", 12000, 600),
        new(12, "Mature Pine Tree", 2, "Tree", 12000),
        new(13, "Mature Spruce Tree", 3, "Tree", 12000),
    ];

    private static HarvestReach Reach(int forestry, params int[] buffs) =>
        HarvestReach.From([Axe], Tools).WithPlayer(new Dictionary<int, int> { [Forestry] = forestry }, buffs.ToHashSet());

    [Fact]
    public void SkillLevelLimitsTheTiers()
    {
        var reach = Reach(25);
        Assert.True(reach.CanHarvest(11, Extractions));
        Assert.True(reach.CanHarvest(12, Extractions));
        Assert.False(reach.CanHarvest(13, Extractions)); // hache niveau 3, mais Foresterie 25 < 30
        Assert.Equal(2, reach.MaxTier(HarvestReach.Axe, Extractions, Resources));
    }

    [Fact]
    public void UnknownSkillsDoNotFilter()
    {
        var reach = HarvestReach.From([Axe], Tools).WithPlayer(null, null);
        Assert.False(reach.SkillsKnown);
        Assert.True(reach.CanHarvest(13, Extractions));
        Assert.Equal(3, reach.MaxTier(HarvestReach.Axe, Extractions, Resources));
    }

    [Fact]
    public void SkillMissingFromServerCountsAsLevelOne()
    {
        var reach = HarvestReach.From([Axe], Tools).WithPlayer(new Dictionary<int, int>(), new HashSet<int>());
        Assert.True(reach.CanHarvest(11, Extractions));
        Assert.False(reach.CanHarvest(12, Extractions));
    }

    [Fact]
    public void RequiredBuffMustBeActive()
    {
        Assert.False(Reach(50).CanHarvest(14, Extractions));
        Assert.True(Reach(50, 555).CanHarvest(14, Extractions));
    }

    [Fact]
    public void ResumeWaitsForSeveralHits()
    {
        // Petit coût : 95 % du maximum suffit.
        Assert.Equal(95, HarvestResume.ResumeStamina(100, 2), 3);
        // Coût inconnu : comme avant (95 %).
        Assert.Equal(95, HarvestResume.ResumeStamina(100, null), 3);
        // Gros coût (5 coups = 150 > 100) : on attend le plein, jamais plus que le maximum.
        Assert.Equal(100, HarvestResume.ResumeStamina(100, 30), 3);
    }

    [Fact]
    public void ResumeDoesNotRelaunchBelowRequiredStamina()
    {
        var resume = new HarvestResume();
        var tree = new NearbyResource(7, 13, "Mature Spruce Tree", 3, "Tree", new ServerPosition(300, 300), 1) { Health = 5000 };
        var now = new DateTimeOffset(2026, 12, 7, 11, 0, 0, TimeSpan.Zero);
        ResumeInput Input(double stamina) => new()
        {
            Now = now,
            Enabled = true,
            Position = new ServerPosition(300, 300),
            Stamina = stamina,
            MaxStamina = 100,
            StaminaPerHit = 30,
            Resources = [tree],
        };
        resume.Update(Input(5) with { Action = new ActionInfo("Extract", 0, 1600, 7, null) });
        resume.Update(Input(5)); // arrêt faute d'endurance : attente
        Assert.Equal(ResumeStep.Rien, resume.Update(Input(96)).Step); // 96 < 100 (5 coups de 30, plafonné au maximum)
        Assert.Contains("attend l'endurance", resume.Update(Input(99)).State);
    }

    [Fact]
    public void ResumeStopsWhenTreeHasNoHealthLeft()
    {
        var resume = new HarvestResume();
        var tree = new NearbyResource(7, 11, "Mature Oak Tree", 1, "Tree", new ServerPosition(300, 300), 1) { Health = 100 };
        var now = new DateTimeOffset(2026, 12, 7, 11, 0, 0, TimeSpan.Zero);
        ResumeInput Input(NearbyResource r) => new()
        {
            Now = now,
            Enabled = true,
            Position = new ServerPosition(300, 300),
            Stamina = 5,
            MaxStamina = 100,
            Resources = [r],
        };
        resume.Update(Input(tree) with { Action = new ActionInfo("Extract", 0, 1600, 7, null) });
        resume.Update(Input(tree));
        var d = resume.Update(Input(tree with { Health = 0 }));
        Assert.False(resume.Active);
        Assert.Contains("épuisée", d.Log);
    }

    private static NearbyResource Oak(ulong id, double x, double z) =>
        new(id, 11, "Mature Oak Tree", 1, "Tree", new ServerPosition(x, z), 0);

    private static readonly Area Zone = new(0, 1000, 0, 1000);

    [Fact]
    public void FelledOakIsKeptAsRegrowing()
    {
        var now = new DateTime(2026, 12, 7, 10, 0, 0, DateTimeKind.Utc);
        var memory = new ResourceMemory(() => now) { RespawnSeconds = id => id == 11 ? 600 : 0 };
        memory.Update([Oak(1, 300, 300), new NearbyResource(2, 12, "Mature Pine Tree", 2, "Tree", new ServerPosition(330, 330), 0)], Zone);
        now = now.AddMinutes(1);
        memory.Update([], Zone); // les deux sont abattus
        var regrowing = Assert.Single(memory.Regrowing); // le pin ne repousse pas sur place : oublié
        Assert.Equal(1UL, regrowing.Resource.EntityId);
        Assert.Equal(now.AddSeconds(600), regrowing.ReturnsAt);
        Assert.StartsWith("abattue, revient vers", memory.SeenText(1));
        Assert.Null(memory.LastSeen(2));
    }

    [Fact]
    public void RegrowingIsForgottenWhenTheTreeIsBack()
    {
        var now = new DateTime(2026, 12, 7, 10, 0, 0, DateTimeKind.Utc);
        var memory = new ResourceMemory(() => now) { RespawnSeconds = _ => 600 };
        memory.Update([Oak(1, 300, 300)], Zone);
        memory.Update([], Zone);
        now = now.AddMinutes(10);
        memory.Update([Oak(9, 301, 300)], Zone); // nouvel arbre (autre id) au même endroit
        Assert.Empty(memory.Regrowing);
    }

    [Fact]
    public void RegrowingIsForgottenAfterTheGrace()
    {
        var now = new DateTime(2026, 12, 7, 10, 0, 0, DateTimeKind.Utc);
        var memory = new ResourceMemory(() => now) { RespawnSeconds = _ => 600 };
        memory.Update([Oak(1, 300, 300)], Zone);
        memory.Update([], Zone);
        now = now.AddSeconds(600) + ResourceMemory.RegrowGrace + TimeSpan.FromMinutes(1);
        memory.Update([Oak(9, 900, 900)], Zone); // repoussé ailleurs, loin : oubli après la marge
        Assert.Empty(memory.Regrowing);
    }

    [Fact]
    public void RegrowingIsNotOfferedAsATarget()
    {
        var now = new DateTime(2026, 12, 7, 10, 0, 0, DateTimeKind.Utc);
        var memory = new ResourceMemory(() => now) { RespawnSeconds = _ => 600 };
        memory.Update([Oak(1, 300, 300)], Zone);
        var remembered = memory.Update([], Zone);
        Assert.Empty(remembered); // la carte le dessine à part ; le bot ne le vise pas
    }
}
