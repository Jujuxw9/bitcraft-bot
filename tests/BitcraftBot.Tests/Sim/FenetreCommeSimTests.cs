using BitcraftBot.Engine;
using BitcraftBot.Sim;

namespace BitcraftBot.Tests.SimTests;

// 25/12 (fenêtre contre simulateur) : ce que la fenêtre fait autrement que le simulateur, rapproché ici.
[Collection(DangerMemory.Name)]
public class FenetreCommeSimTests
{
    // La fenêtre écrit le point de reprise en JSON (CheckpointFile) ; le simulateur relit maintenant le même texte.
    [Fact]
    public void LePointDeReprisePasseParLeMemeJsonQueLaFenetre()
    {
        var cp = new TaskCheckpoint
        {
            Tier = 4,
            SavedAt = new DateTimeOffset(2026, 12, 25, 3, 0, 0, TimeSpan.FromHours(1)),
            TaskStartedAt = new DateTimeOffset(2026, 12, 24, 22, 0, 0, TimeSpan.FromHours(1)),
            Counters = new() { [WoodCycleLoop.Deposits] = 3, [WoodCycleLoop.Cycles] = 2 },
            Blacklist = new() { [18446744073709551000UL] = new DateTimeOffset(2026, 12, 25, 3, 20, 0, TimeSpan.Zero) },
            LearnedCargo = [7, 9],
            Failures = ["arbre raté"],
            StopAt = new DateTimeOffset(2026, 12, 25, 7, 0, 0, TimeSpan.FromHours(1)),
            CartEntityId = 42,
            CartX = 20400.5,
            CartZ = 28128.25,
            TreeId = 99,
            TreeName = "Mature Pine Tree",
            Cycle = "{\"Zones\":\"x\"}",
            HeldBy = "cycle",
        };
        var store = new MemoryCheckpoints();
        store.Save(cp);
        var back = store.Load()!;
        Assert.NotSame(cp, back);
        Assert.Equal(CheckpointJson.Write(cp), CheckpointJson.Write(back));
        Assert.Equal(cp.Blacklist, back.Blacklist);
        Assert.Equal(cp.Counters, back.Counters);
        Assert.Equal(cp.Cycle, back.Cycle);
        Assert.Equal(cp.StopAt, back.StopAt);
        Assert.Equal(cp.CartPosition, back.CartPosition);
        store.Clear();
        Assert.Null(store.Load());
    }

    // La fenêtre passe au cycle les cases choisies dans l'onglet Nuit (ZoneSettings.Cells) ; aucune nuit simulée ne les avait.
    [Fact]
    public async Task UneNuitAvecLesCasesDeLOngletNuitNeCoupeQueDedans()
    {
        var cfg = SimConfig.Scenario("rapide", 1) with { Duration = TimeSpan.FromHours(2), GoatOwned = false, CutCells = true };
        var night = new NightRunner(cfg);
        await night.RunAsync().WaitAsync(TimeSpan.FromSeconds(60));
        Assert.NotNull(night.ChosenCells);
        Assert.NotEmpty(night.ChosenCells!);
        Assert.True(night.World.Tally.TreesFelled >= 1, $"{night.World.Tally.TreesFelled} arbre(s)");
        Assert.True(night.World.Tally.LogsDeposited > 0);
        var felled = night.World.Trees.Where(t => !t.Alive).ToList();
        Assert.NotEmpty(felled);
        Assert.All(felled, t => Assert.Contains(CutArea.CellOf(t.Pos.Server), night.ChosenCells!));
    }

    // Premier coup « bloquant » de la fenêtre : arrêt définitif (BlockHalt), jamais relancé. Éteint d'office.
    [Fact]
    public async Task UnPremierCoupBloquantFinitLaNuitCommeLaFenetre()
    {
        Assert.Equal(0, SimConfig.Scenario("realiste", 1).FirstHitBlockChance);
        var cfg = SimConfig.Scenario("rapide", 1) with { Duration = TimeSpan.FromHours(2), GoatOwned = false, FirstHitBlockChance = 1 };
        var night = new NightRunner(cfg, assist: false);
        await night.RunAsync().WaitAsync(TimeSpan.FromSeconds(60));
        Assert.Equal(0, night.World.Tally.TreesFelled);
        Assert.Contains("actions bloquées par un contrôle", night.EndReason, StringComparison.Ordinal);
        Assert.Single(night.Stops);
    }

    // Touche 0 refusée par la fenêtre (barre d'action pas lue) : la coupe continue sans la chèvre. Éteint d'office.
    [Fact]
    public async Task UneToucheZeroRefuseeNArretePasLaNuit()
    {
        Assert.Equal(0, SimConfig.Scenario("dur", 1).GoatKeyRefusedChance);
        var cfg = SimConfig.Scenario("rapide", 1) with { Duration = TimeSpan.FromHours(2), GoatKeyRefusedChance = 1 };
        var night = new NightRunner(cfg, assist: false);
        await night.RunAsync().WaitAsync(TimeSpan.FromSeconds(60));
        Assert.True(night.World.Tally.LogsDeposited > 0);
    }

    // La grande série (réaliste, dur, base des tests corsés) joue la vraie procédure du dépôt, sans panne de fenêtre inventée.
    [Fact]
    public void LaGrandeSerieJoueLaVraieProcedureDuDepot()
    {
        foreach (var cfg in new[] { SimConfig.Scenario("realiste", 1), SimConfig.Scenario("dur", 1), BitcraftBot.Sim.Corses.NuitCalme.Pour(1) })
        {
            Assert.True(cfg.DepositWindows);
            Assert.Equal(0, cfg.WindowOverlapChance);
            Assert.Equal(0, cfg.DepositHangChance);
        }
    }
}
