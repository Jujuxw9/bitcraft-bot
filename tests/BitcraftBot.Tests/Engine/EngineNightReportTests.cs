using System.Text;
using BitcraftBot.Engine;

namespace BitcraftBot.Tests.EngineTests;

// Bilan du matin : ce que Julien lit au réveil, et ce qu'il en reste après une relance, une fermeture ou une coupure.
public sealed class EngineNightReportTests : IDisposable
{
    private static readonly DateTimeOffset T0 = new(2026, 12, 22, 0, 30, 0, TimeSpan.Zero);
    private static readonly EngineStatus Cutting = new() { State = EngineState.EnMarche, StepName = "Couper « Mature Spruce Tree »" };

    private readonly string _folder = Directory.CreateTempSubdirectory("bilan").FullName;

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    private string JsonPath => Path.Combine(_folder, NightReportFile.FileName);

    private NightTracker Open() => new(new NightReportFile(JsonPath), at => Path.Combine(_folder, "journaux", $"bilan_{at:HH-mm}.md"),
        text => Assert.Fail(text));

    private static void Work(NightTracker n, DateTimeOffset from, TimeSpan during, EngineStatus? status = null)
    {
        for (var t = TimeSpan.Zero; t <= during; t += TimeSpan.FromSeconds(5))
        {
            n.Tick(from + t, status ?? Cutting);
        }
    }

    private static StopInfo Stop(StopKind kind, string reason, DateTimeOffset at, StopCause cause = StopCause.Aucune) =>
        new(kind, reason, "Cycle complet", at) { Cause = cause };

    [Fact]
    public void WholeNightWithARestartIsOneReport()
    {
        var n = Open();
        n.TaskStarted("Cycle complet", T0);
        Work(n, T0, TimeSpan.FromMinutes(60));
        n.Counted(HarvestWoodLoop.TreesCut, 1);
        n.Counted(HarvestWoodLoop.TreesCut, 1);
        n.TrunksStored(40);
        n.Counted(WoodCycleLoop.Deposits, 1);
        n.Counted(DangerRecovery.Flights, 1);
        n.TaskStopped(Stop(StopKind.ArretSecurite, "serveur en panne depuis 2 min", T0.AddHours(1), StopCause.ServeurEnPanne));
        n.RestartWaiting("serveur en panne ou lecteur muet");
        Assert.Contains("repart seul", NightText.Explain(n.Report!).What);

        // Panne de plus de 2 h : la relance continue quand même la même nuit.
        var again = T0.AddHours(3.5);
        n.ExpectRestart("serveur en panne ou lecteur muet");
        n.TaskStarted("Cycle complet", again);
        Work(n, again, TimeSpan.FromMinutes(30));
        n.TrunksStored(10);
        n.TaskStopped(Stop(StopKind.Fin, "heure de fin atteinte (07:00)", again.AddMinutes(30)));

        var r = n.Report!;
        Assert.Equal((2, 50, 1, 1, 0), (r.Trees, r.Trunks, r.Deposits, r.Flights, r.Deaths));
        Assert.Equal(T0, r.StartedAt);
        Assert.Equal(TimeSpan.FromMinutes(90), r.Worked);
        Assert.Equal("serveur en panne ou lecteur muet", Assert.Single(r.Restarts).Cause);
        Assert.Contains("Travail fini", NightText.Explain(r).What);
        var text = File.ReadAllText(r.MarkdownPath!, Encoding.UTF8);
        Assert.Contains("Troncs déposés : 50 en 1 dépôt", text);
        Assert.Contains("Temps de travail : 1 h 30 sur 4 h 00", text);
    }

    [Fact]
    public void CutInTheMiddleOfTheNightKeepsTheFigures()
    {
        var before = Open();
        before.TaskStarted("Cycle complet", T0);
        before.TrunksStored(120);
        Work(before, T0, TimeSpan.FromMinutes(10));

        // PC éteint d'un coup : personne n'a appelé TaskStopped.
        var after = Open();
        var r = after.Report!;
        Assert.True(r.Interrupted);
        Assert.Equal(120, r.Trunks);
        Assert.Equal(T0.AddMinutes(10), r.EndedAt);
        Assert.Contains("coupé d'un coup", NightText.Explain(r).What);
        Assert.Contains("coupé d'un coup", File.ReadAllText(r.MarkdownPath!, Encoding.UTF8));

        after.ExpectRestart("bot planté ou figé, relancé par le gardien");
        after.TaskStarted("Cycle complet", T0.AddMinutes(15));
        after.TrunksStored(5);
        Assert.False(after.Report!.Interrupted);
        Assert.Equal(125, after.Report.Trunks);
        Assert.Single(after.Report.Restarts);
    }

    [Theory]
    [InlineData("")]
    [InlineData("{ \"Version\": 1, \"Trunks\": 12")]
    [InlineData("\0\0\0\0\0\0")]
    public void DamagedFileFallsBackToTheCopyAndNeverOverwritesIt(string damage)
    {
        var n = Open();
        n.TaskStarted("Cycle complet", T0);
        n.TrunksStored(30);
        n.TrunksStored(1);
        File.WriteAllText(JsonPath, damage);

        // La copie a une sauvegarde de retard ; elle survit à la première écriture qui suit.
        Assert.Equal(30, Open().Report!.Trunks);
        File.WriteAllText(JsonPath, damage);
        Assert.Equal(30, Open().Report!.Trunks);
    }

    [Fact]
    public void BothFilesDamagedStartsClean()
    {
        File.WriteAllText(JsonPath, "abc");
        File.WriteAllText(JsonPath + ".bak", "");
        var n = Open();
        Assert.Null(n.Report);
        n.TaskStarted("Cycle complet", T0);
        Assert.NotNull(Open().Report);
    }

    [Fact]
    public void CutWhileWaitingForARestartSaysSo()
    {
        var n = Open();
        n.TaskStarted("Cycle complet", T0);
        n.TaskStopped(Stop(StopKind.ArretSecurite, "serveur en panne", T0.AddMinutes(5), StopCause.ServeurEnPanne));
        n.RestartWaiting("serveur en panne ou lecteur muet");
        var end = NightText.Explain(Open().Report!);
        Assert.Contains("ne répondait plus", end.What);
        Assert.Contains("coupé pendant l'attente", end.What);
    }

    [Fact]
    public void ClosingWritesTheEndAtOnceAndTheLateStopDoesNotReplaceIt()
    {
        var n = Open();
        n.TaskStarted("Cycle complet", T0);
        n.Closing("arrêt de Windows", T0.AddMinutes(20));
        n.Closing("fermeture du bot", T0.AddMinutes(20));
        n.TaskStopped(Stop(StopKind.ArretDemande, "session arrêtée : arrêt demandé avec le bouton", T0.AddMinutes(21)));
        var r = Open().Report!;
        Assert.False(r.Interrupted);
        Assert.Contains("Windows", NightText.Explain(r).What);
    }

    [Fact]
    public void NewNightOnlyWhenSeenOrOld()
    {
        var n = Open();
        n.TaskStarted("Cycle complet", T0);
        n.TrunksStored(3);
        n.TaskStopped(Stop(StopKind.ArretDemande, "arrêt demandé (F8)", T0.AddMinutes(5)));
        n.TaskStarted("Cycle complet", T0.AddMinutes(30));
        Assert.Equal(3, n.Report!.Trunks);
        Assert.Empty(n.Report.Restarts);
        n.TaskStopped(Stop(StopKind.ArretDemande, "arrêt demandé (F8)", T0.AddMinutes(35)));

        n.MarkSeen();
        Assert.True(Open().Report!.Seen);
        n.TaskStarted("Cycle complet", T0.AddMinutes(40));
        Assert.Equal(0, n.Report.Trunks);
        n.TrunksStored(4);
        n.TaskStopped(Stop(StopKind.ArretDemande, "arrêt demandé (F8)", T0.AddMinutes(45)));

        n.TaskStarted("Cycle complet", T0.AddHours(15));
        Assert.Equal(0, n.Report.Trunks);
        Assert.Equal(T0.AddHours(15), n.Report.StartedAt);
    }

    [Fact]
    public void PausesRegrowthAndSleepAreNotWork()
    {
        var n = Open();
        n.TaskStarted("Cycle complet", T0);
        Work(n, T0, TimeSpan.FromMinutes(10));
        Work(n, T0.AddMinutes(10), TimeSpan.FromMinutes(20), Cutting with { StepName = $"{WoodCycleLoop.RegrowthStep} (jusqu'à 03:12)" });
        Work(n, T0.AddMinutes(30), TimeSpan.FromMinutes(10), Cutting with { State = EngineState.EnPause });
        n.Tick(T0.AddMinutes(40), Cutting);
        // PC en veille 3 h.
        n.Tick(T0.AddMinutes(220), Cutting);
        n.TaskStopped(Stop(StopKind.ArretDemande, "arrêt demandé (F8)", T0.AddMinutes(220)));
        Assert.Equal(TimeSpan.FromMinutes(10), n.Report!.Worked);
    }

    [Fact]
    public void OnlyTrunksFallenThisNightAreLostAndCountedOnce()
    {
        var n = Open();
        n.TaskStarted("Cycle complet", T0);
        n.GroundTrunks([(1, 6)], T0.AddSeconds(1));
        n.GroundTrunks([(1, 6), (2, 1)], T0.AddMinutes(1));
        n.GroundTrunks([(2, 3)], T0.AddMinutes(2));
        n.GroundTrunks([], T0.AddMinutes(3));
        n.GroundTrunks([(2, 3)], T0.AddMinutes(4));
        Assert.Equal(3, n.Report!.LostTrunks);
        n.TaskStopped(Stop(StopKind.Echec, "troncs au sol", T0.AddMinutes(5), StopCause.ObjetPerdu));
        n.GroundTrunks([(3, 2)], T0.AddMinutes(6));
        n.GroundTrunks([(4, 50)], T0.AddMinutes(60));
        Assert.Equal(5, n.Report.LostTrunks);
        Assert.Contains("Ramasser", NightText.Explain(n.Report).Todo);
    }

    // Vraies raisons du moteur, chacune avec le bon conseil.
    [Theory]
    [InlineData(StopKind.ArretDemande, "arrêt demandé (F8)", "F8")]
    [InlineData(StopKind.ArretDemande, "session arrêtée : durée maximale de session atteinte", "durée de session")]
    [InlineData(StopKind.ArretDemande, "session arrêtée : souris bougée à la main", "souris")]
    [InlineData(StopKind.ArretSecurite, "arrêt de sécurité : écran : compte connecté ailleurs (voile du jeu)", "ailleurs")]
    [InlineData(StopKind.ArretSecurite, "arrêt de sécurité : écran : personnage mort (voile du jeu)", "est mort")]
    [InlineData(StopKind.ArretSecurite, "danger : 5 morts : arrêt du bot (règle de Julien). Personnage laissé à terre.", "trop dangereux")]
    [InlineData(StopKind.ArretSecurite, "danger : 10 fuites en moins d'une heure : coin trop dangereux", "danger")]
    [InlineData(StopKind.ArretSecurite, "arrêt de sécurité : serveur : déconnecté par le jeu : inactivité (30 min sans action)", "déconnecté")]
    [InlineData(StopKind.Echec, "Déposer à Riverwood : dépôt partiel : 3 × Trunk (chariot)", "dépôt a raté")]
    [InlineData(StopKind.Echec, "Aller à Riverwood : pas arrivé au dépôt", "marcher")]
    [InlineData(StopKind.Echec, "Sortir le chariot et la chèvre : pas disponible", "chariot")]
    [InlineData(StopKind.Fin, "plus aucun arbre connu : rien", "arbre")]
    [InlineData(StopKind.Fin, "chariot plein (4/4 cases occupées)", "Plus de place")]
    [InlineData(StopKind.Echec, "raison jamais vue", "raison jamais vue")]
    [InlineData(StopKind.Erreur, "arrêtée par une erreur : fuite du chariot", "erreur du bot")]
    public void EveryStopIsSaidInPlainWords(StopKind kind, string reason, string expected)
    {
        var end = NightText.Explain(new NightReport { StartedAt = T0, EndedAt = T0, StopKind = kind, StopReason = reason });
        Assert.Contains(expected, end.What, StringComparison.OrdinalIgnoreCase);
        Assert.NotEmpty(end.Todo);
    }

    [Fact]
    public void DayLimitIsNormalButNeverHidesADeadCharacter()
    {
        var r = new NightReport { StartedAt = T0, EndedAt = T0, DayOver = true, StopKind = StopKind.Echec, StopReason = "3 échecs de suite : geste refusé" };
        Assert.Contains("8 h", NightText.Explain(r).What);
        Assert.True(NightText.Explain(r).Good);
        Assert.False(NightText.Explain(r with { StopReason = "écran : personnage mort (voile du jeu)" }).Good);
    }

    [Fact]
    public async Task EngineFeedsTheReportAndRestoredCountersAreNotCountedTwice()
    {
        var h = new EngineHarness();
        var n = Open();
        h.Runner.Observer = n;
        await h.RunAsync(new ScriptTask("Essai", ctx =>
        {
            ctx.RestoreCount(HarvestWoodLoop.TreesCut, 50);
            ctx.Count(HarvestWoodLoop.TreesCut);
            return Task.FromResult(TaskEnd.Failed("raison du moteur"));
        }));
        Assert.Equal(51, h.Runner.Status.Counters[HarvestWoodLoop.TreesCut]);
        Assert.Equal(1, n.Report!.Trees);
        Assert.Equal("raison du moteur", n.Report.StopReason);
        Assert.NotNull(n.Report.EndedAt);
    }

    private sealed class BrokenStore : INightStore
    {
        public NightReport? Load() => throw new IOException("disque");

        public void Save(NightReport report) => throw new IOException("disque plein");
    }

    [Fact]
    public async Task BrokenDiskNeverStopsTheEngine()
    {
        var problems = new List<string>();
        var h = new EngineHarness();
        h.Runner.Observer = new NightTracker(new BrokenStore(), _ => null, problems.Add);
        var stop = await h.RunAsync(new ScriptTask("Essai", ctx =>
        {
            ctx.Count(HarvestWoodLoop.TreesCut);
            return Task.FromResult(TaskEnd.Finished("fini"));
        }));
        Assert.Equal(StopKind.Fin, stop.Kind);
        // Une fois à la lecture, une fois à l'écriture : pas une ligne par sauvegarde.
        Assert.Equal(2, problems.Count);
    }
}
