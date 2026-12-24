using BitcraftBot.Perception.Capture;
using BitcraftBot.Perception.Screen;
using BitcraftBot.Sim;
using BitcraftBot.Sim.Corses;
using BitcraftBot.Sim.Depot;

namespace BitcraftBot.Tests.SimTests;

// 24/12, famille « depot » des tests corsés : le dépôt joué fenêtre par fenêtre par la vraie procédure du bot (Sim/Depot/).
[Collection(DangerMemory.Name)]
public class DepotSimTests
{
    private static OpenWindow W(string title, bool active = false) =>
        new(WindowKind.Fenetre, new ScreenRect(800, 300, 340, 520), title, Dark: true, Active: active);

    // Captures de Julien du 24/12 : le Sturdy Stockpile (troncs T3 et T4) est juste à côté du Settlement Stash. Le bot ne doit jamais le
    // prendre pour le stash : ni sa fenêtre (« TIER 3 STURDY STOCKPILE », coupé en « STURDY STOC… »), ni son étiquette au survol. Côté
    // serveur, seul un bâtiment de banque (bank_state) peut être le stash ; un stockpile n'en a pas (project_site_advance_project.rs).
    // Titres vus : « CHATGPT CART (I) » et « CHATGPT GOAT (I) », sur deux lignes.
    [Theory]
    [InlineData("TIER 3 STURDY STOCKPILE")]
    [InlineData("STURDY STOC...")]
    [InlineData("STURDY STOCKPILE")]
    public void TheStockpileIsNeverTakenForTheStash(string title)
    {
        Assert.False(StashScreen.IsStash(title));
        Assert.False(StashScreen.IsDepositWindow(W(title)));
        Assert.False(StashScreen.IsBuildingLabel("Sturdy Stockpile"));
        Assert.True(StashScreen.IsBuildingLabel("Settlement Stash"));
        Assert.True(StashScreen.IsStash("SETTLEMENT STASH"));
        Assert.True(StashScreen.IsCart("CART (I)"));
        Assert.True(StashScreen.IsGoat("GOAT (I)"));
        // Stockpile ouvert avec le stash : deux « coffres » ; la règle des cadres jaunes ne voit que le stash.
        Assert.False(StashScreen.StashFacing([W("SETTLEMENT STASH", true), W(title, true), W("CHATGPT CART (I)")], StashScreen.IsCart));
    }

    // Capture du 24/12 : juste après l'ouverture, le chariot et le stash sont jaunes, pas le sac. Un TRANSFER du sac irait au stash, mais
    // un Maj + clic dans le sac… aussi : le jeu prend celui des deux derniers inventaires touchés qui n'est pas la source. Le bot ne clique
    // le sac qu'avec le sac et le stash jaunes, et seulement eux (StashFacingSteps) : chaque clic de titre est rejoué ici.
    [Fact]
    public void TitleClicksMakeTheBagAndTheStashTheTwoYellowInventories()
    {
        var f = new SimDepotFenetres();
        for (var seed = 0; seed < 20; seed++)
        {
            f.Open(cart: true, goat: true, new Random(seed), overlap: false);
            var steps = new StashFacingSteps(StashScreen.IsInventory);
            for (var i = 0; i < 6; i++)
            {
                var step = steps.Next(f.Windows());
                if (step == FacingStep.Ready)
                {
                    break;
                }
                Assert.NotEqual(FacingStep.GiveUp, step);
                f.Touch(step == FacingStep.ClickStash ? SimDepotFenetres.Stash : SimDepotFenetres.Bag);
            }
            Assert.True(StashScreen.StashFacing(f.Windows(), StashScreen.IsInventory));
            Assert.Equal(SimDepotFenetres.Stash, f.Target(SimDepotFenetres.Bag));
        }
    }

    // Toutes les pannes du dépôt, profil dur, 3 h : rien de perdu, rien de la nourriture ni des outils rangé, aucun transfert vers le sac
    // ou un véhicule, des troncs déposés, et le dépôt est bien passé par les fenêtres.
    [Fact]
    public async Task HardDepositFaultsLoseNothing()
    {
        var (nuit, brut) = await Campagne.JouerAsync([new DepotStash()], Profil.Dur, 74001, heures: 3).WaitAsync(TimeSpan.FromSeconds(120));
        Assert.True(nuit.Ecarts.Count == 0, string.Join(" | ", nuit.Ecarts));
        var t = brut.Night.World.Tally;
        Assert.Equal(0, t.FoodOrToolsDeposited);
        Assert.Equal(0, t.ItemsLost + t.LogsLost);
        Assert.True(t.LogsDeposited > 300);
        Assert.Contains(t.Events, e => e.Kind.StartsWith("dépôt :", StringComparison.Ordinal) || e.Kind == "geste sans effet");
    }

    // Stash VRAIMENT plein de cargo : la nuit s'arrête (arrêt normal, expliqué), rien ne tombe au sol, les troncs restent dans le chariot.
    [Fact]
    public async Task AFullStashEndsTheNightWithoutLosingAnything()
    {
        var cfg = new DepotStash().Allumer(NuitCalme.Pour(74001), Profil.Realiste) with
        {
            Duration = TimeSpan.FromHours(3), StashNearlyFullChance = 0, StashCargoSlots = 1, StashCargoSlotCapacity = 600,
        };
        var night = new NightRunner(cfg, assist: false) { EscapeAfter5Min = true };
        await night.RunAsync().WaitAsync(TimeSpan.FromSeconds(120));
        var t = night.World.Tally;
        Assert.InRange(night.World.Stockpile.Values.Sum(), 1, 600);
        Assert.Equal(0, t.ItemsLost + t.LogsLost);
        Assert.Equal(0, t.FoodOrToolsDeposited);
        Assert.NotEqual("fin de la nuit simulée", night.EndReason);
        Assert.Contains("stash plein", night.Stops.Last().Reason, StringComparison.OrdinalIgnoreCase);
        Assert.True(night.World.Cart.Total > 0);
    }
}
