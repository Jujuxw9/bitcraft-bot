using BitcraftBot.Core.Night;
using BitcraftBot.Engine;
using BitcraftBot.Server.World;
using BitcraftBot.Tests.EngineTests;

namespace BitcraftBot.Tests;

// v0.5.9 (E-006) : règle du gardien, signal de vie, reprise seule exigeant un point de reprise.
public class GuardianTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 20, 3, 0, 0, TimeSpan.Zero);

    // Garde allumée à 22 h, bot démarré à 22 h, signal écrit il y a 10 min (bot disparu), personne au PC depuis 2 h.
    private static Heartbeat Beat(Func<Heartbeat, Heartbeat>? change = null)
    {
        var b = new Heartbeat
        {
            Pid = 1234, ExePath = @"C:\bot\BitcraftBot-v0.5.9.exe", At = Now - TimeSpan.FromMinutes(10), UiAt = Now - TimeSpan.FromMinutes(10),
            Guarded = true, GuardedSince = Now - TimeSpan.FromHours(5), StartedAt = Now - TimeSpan.FromHours(5), EngineState = "EnMarche", GamePid = 99,
        };
        return change is null ? b : change(b);
    }

    private static GuardianView View(Heartbeat? beat = null, bool alive = false, bool otherBot = false, bool ourGame = true, bool otherGame = false,
        bool locked = false, double idleMinutes = 120, params DateTimeOffset[] relaunches) =>
        new(beat ?? Beat(), Now, alive, otherBot, ourGame, otherGame, locked, TimeSpan.FromMinutes(idleMinutes), new GuardianHistory { Relaunches = [.. relaunches] });

    [Fact]
    public void CrashedBotIsRelaunchedAndItsGameClosed()
    {
        var d = GuardianRule.Decide(View());
        Assert.Equal(GuardianAction.Relancer, d.Action);
        Assert.True(d.CloseGame);
        Assert.False(d.KillBot);
        Assert.Contains("disparu", d.Reason);
    }

    [Fact]
    public void FrozenBotOrFrozenWindowIsKilledThenRelaunched()
    {
        var stale = GuardianRule.Decide(View(alive: true));
        Assert.Equal(GuardianAction.Relancer, stale.Action);
        Assert.True(stale.KillBot);
        var frozenUi = GuardianRule.Decide(View(Beat(b => b with { At = Now - TimeSpan.FromSeconds(20) }), alive: true));
        Assert.Equal(GuardianAction.Relancer, frozenUi.Action);
        Assert.Contains("fenêtre du bot figée", frozenUi.Reason);
    }

    [Theory]
    [InlineData("vivant")]
    [InlineData("garde éteinte")]
    [InlineData("garde expirée")]
    [InlineData("fermé proprement")]
    [InlineData("bloqué")]
    [InlineData("verrouillée")]
    [InlineData("Julien au PC")]
    [InlineData("autre bot")]
    [InlineData("jeu de Julien")]
    [InlineData("démarrage")]
    [InlineData("pas de signal")]
    [InlineData("pas de tâche")]
    [InlineData("pause F7")]
    public void NeverRelaunchesInTheseCases(string situation)
    {
        var v = situation switch
        {
            "vivant" => View(Beat(b => b with { At = Now - TimeSpan.FromSeconds(20), UiAt = Now - TimeSpan.FromSeconds(4) }), alive: true),
            "garde éteinte" => View(Beat(b => b with { Guarded = false })),
            "garde expirée" => View(Beat(b => b with { GuardedSince = Now - TimeSpan.FromHours(13) })),
            "fermé proprement" => View(Beat(b => b with { ClosedCleanly = true })),
            "bloqué" => View(Beat(b => b with { Blocked = "connexion au serveur impossible" })),
            "verrouillée" => View(locked: true),
            "Julien au PC" => View(idleMinutes: 2),
            "autre bot" => View(otherBot: true),
            "jeu de Julien" => View(otherGame: true),
            "pas de tâche" => View(Beat(b => b with { EngineState = "Libre" })),
            "pause F7" => View(Beat(b => b with { EngineState = "EnPause" })),
            "démarrage" => View(Beat(b => b with { StartedAt = Now - TimeSpan.FromMinutes(2) }), alive: true),
            _ => new GuardianView(null, Now, false, false, false, false, false, TimeSpan.FromHours(2), new GuardianHistory()),
        };
        Assert.Equal(GuardianAction.Rien, GuardianRule.Decide(v).Action);
    }

    [Fact]
    public void BotRelaunchedByTheGuardianCanBeRelaunchedBeforeItsTask()
    {
        var d = GuardianRule.Decide(View(Beat(b => b with { EngineState = "Libre", RelaunchedByGuardian = true })));
        Assert.Equal(GuardianAction.Relancer, d.Action);
    }

    [Fact]
    public void WaitsGrowBetweenRelaunchesButNeverGiveUp()
    {
        // D-133 : 5, 10, puis 15 min entre deux relances ; jamais d'abandon.
        Assert.Equal(GuardianAction.Rien, GuardianRule.Decide(View(relaunches: Now - TimeSpan.FromMinutes(4))).Action);
        Assert.Equal(GuardianAction.Relancer, GuardianRule.Decide(View(relaunches: Now - TimeSpan.FromMinutes(6))).Action);
        Assert.Equal(GuardianAction.Rien, GuardianRule.Decide(View(relaunches: [Now - TimeSpan.FromMinutes(20), Now - TimeSpan.FromMinutes(8)])).Action);
        Assert.Equal(GuardianAction.Rien, GuardianRule.Decide(View(relaunches: [Now - TimeSpan.FromMinutes(60), Now - TimeSpan.FromMinutes(40), Now - TimeSpan.FromMinutes(12)])).Action);
        Assert.Equal(GuardianAction.Relancer, GuardianRule.Decide(View(relaunches: [Now - TimeSpan.FromMinutes(90), Now - TimeSpan.FromMinutes(60), Now - TimeSpan.FromMinutes(40), Now - TimeSpan.FromMinutes(16)])).Action);
    }

    [Fact]
    public void HeartbeatAndHistoryFilesRoundTrip()
    {
        var dir = Path.Combine(Path.GetTempPath(), "gardien-test-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            Assert.Null(HeartbeatFile.Read(dir));
            var beat = Beat();
            HeartbeatFile.Write(dir, beat);
            Assert.Equal(beat, HeartbeatFile.Read(dir));
            File.WriteAllText(Path.Combine(dir, HeartbeatFile.FileName), "{ abîmé");
            Assert.Null(HeartbeatFile.Read(dir));
            new GuardianHistory { Relaunches = [Now] }.Write(dir);
            Assert.Equal([Now], GuardianHistory.Read(dir).Relaunches);
            Assert.Empty(Directory.GetFiles(dir, "*.tmp"));
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }

    [Fact]
    public async Task GuardianResumeWithoutAValidPointDoesNotHarvest()
    {
        var h = new EngineHarness();
        var me = new ServerPosition(300, 300);
        h.World.Snapshot = new PlayerSnapshot
        {
            Position = me, Destination = me, Health = 100, Satiation = 100,
            Resources = [new NearbyResource(1, 27, "Mature Spruce Tree", 2, "Tree", new ServerPosition(306, 300), 0) { Health = 100, MaxHealth = 100 }],
        };
        h.World.Cart = new CartInfo(77, new ServerPosition(303, 300), false, 0, 1, 1) { Slots = [new CargoSlot(null, 0, 1)] };
        var stop = await h.RunAsync(new HarvestWoodLoop(2, new HarvestOptions(RequireCheckpoint: true)));
        Assert.Equal(StopKind.Echec, stop.Kind);
        Assert.Contains("pas de point de reprise valable", stop.Reason);
        Assert.Empty(h.Skills.Hits);
    }
}
