using System.Text;
using BitcraftBot.Engine;
using BitcraftBot.Server.World;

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
        Assert.Contains("Troncs déposés : 50 en 1 dépôt complet", text);
        Assert.Contains("Temps de travail : 1 h 30 sur 4 h 00", text);
    }

    // Pierre et cueillette : les noms des vraies tâches donnent les bons mots.
    [Theory]
    [InlineData(HarvestKind.Pierre, "Pierres déposées", "Roches cassées", "roche")]
    [InlineData(HarvestKind.Cueillette, "Cueillette déposée", "Plantes cueillies", "plante")]
    [InlineData(HarvestKind.Bois, "Troncs déposés", "Arbres coupés", "arbre")]
    public void WordsFollowWhatIsHarvested(HarvestKind kind, string stored, string cut, string noun)
    {
        foreach (var name in new[] { new HarvestWoodLoop(2, new HarvestOptions { Kind = kind }).Name, $"Cycle complet : {HarvestTargets.Word(kind)} T2, dépôt à Riverwood" })
        {
            Assert.Equal(kind, HarvestTargets.KindOfTask(name));
        }
        var n = Open();
        n.TaskStarted($"Cycle complet : {HarvestTargets.Word(kind)} T2, dépôt à Riverwood", T0);
        n.TaskStopped(Stop(StopKind.Fin, $"plus {HarvestTargets.None(kind)} connu : rien à portée", T0.AddHours(1)));
        // Relu du disque : les mots tiennent.
        var r = Open().Report!;
        Assert.Equal([stored, cut], NightText.Rows(r).Take(2).Select(x => x.Label));
        Assert.Contains($"Plus {HarvestTargets.None(kind)} à", NightText.Explain(r).What);
        foreach (var cause in Enum.GetValues<StopCause>())
        {
            var end = NightText.Explain(r with { StopCause = cause });
            var other = kind == HarvestKind.Bois ? ["roche", "plante", "pierre"] : new[] { "tronc", "cet arbre" };
            Assert.DoesNotContain(other, w => (end.What + end.Todo).Contains(w, StringComparison.OrdinalIgnoreCase));
        }
        Assert.Contains($"{noun}s", NightText.Explain(r with { StopKind = StopKind.Echec, StopReason = "6 échecs de suite : trajet raté" }).What);
    }

    [Fact]
    public void MixedNightHasNeutralWordsAndAdviceForTheLastHarvest()
    {
        var n = Open();
        n.TaskStarted("Cycle complet : bois T4, dépôt à Riverwood", T0);
        n.TaskStopped(Stop(StopKind.Echec, "raison", T0.AddHours(1)));
        n.TaskStarted("Cycle complet : pierre T2, dépôt à Riverwood", T0.AddHours(1.5));
        n.TaskStopped(Stop(StopKind.Echec, "6 échecs de suite : trajet raté", T0.AddHours(2)));
        Assert.Equal("Récolte déposée", NightText.Rows(n.Report!)[0].Label);
        // Bilan écrit par une version d'avant, sans genre : le nom de sa tâche suffit.
        new NightReportFile(JsonPath).Save(new NightReport { StartedAt = T0, LastAliveAt = T0, TaskName = "Cycle complet : bois T4, dépôt à Riverwood" });
        n = Open();
        n.TaskStarted("Cycle complet : pierre T2, dépôt à Riverwood", T0.AddHours(1));
        n.TaskStopped(Stop(StopKind.Echec, "6 échecs de suite : trajet raté", T0.AddHours(2)));
        Assert.Equal("Récolte déposée", NightText.Rows(n.Report!)[0].Label);
        Assert.Contains("roches", NightText.Explain(n.Report!).What);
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
    public void EveningTrialStoppedOnPurposeIsNotMixedWithTheNight()
    {
        var n = Open();
        n.TaskStarted("Cycle complet", T0);
        n.TrunksStored(3);
        n.TaskStopped(Stop(StopKind.ArretDemande, "arrêt demandé (F8)", T0.AddMinutes(5)));
        n.TaskStarted("Cycle complet", T0.AddMinutes(30));
        Assert.Equal((0, T0.AddMinutes(30)), (n.Report!.Trunks, n.Report.StartedAt));
        Assert.Empty(n.Report.Restarts);
    }

    [Theory]
    [InlineData("session arrêtée : anomalie détectée")]
    [InlineData("session arrêtée : durée maximale de session atteinte")]
    public void StopThatJulienDidNotAskForKeepsTheSameNight(string reason)
    {
        var n = Open();
        n.TaskStarted("Cycle complet", T0);
        n.TrunksStored(500);
        n.TaskStopped(Stop(StopKind.ArretDemande, reason, T0.AddHours(4)));
        n.TaskStarted("Cycle complet", T0.AddHours(4.2));
        Assert.Equal((500, T0), (n.Report!.Trunks, n.Report.StartedAt));
        Assert.Single(n.Report.Restarts);
    }

    [Fact]
    public void HandRestartAfterACutContinuesTheNightAndSaysIt()
    {
        var before = Open();
        before.TaskStarted("Cycle complet", T0);
        before.TrunksStored(3);
        var n = Open();
        n.TaskStarted("Cycle complet", T0.AddHours(1));
        Assert.Equal(3, n.Report!.Trunks);
        Assert.Contains("coupé d'un coup", Assert.Single(n.Report.Restarts).Cause);

        // Windows qui redémarre : même nuit aussi.
        n.Closing(NightTracker.WindowsStop, T0.AddHours(1.1));
        n.TaskStarted("Cycle complet", T0.AddHours(1.2));
        Assert.Equal(3, n.Report.Trunks);

        // « VU », ou plus de 2 h : nouveau bilan.
        n.TaskStopped(Stop(StopKind.Echec, "panne", T0.AddHours(1.3)));
        n.MarkSeen();
        Assert.True(Open().Report!.Seen);
        n.TaskStarted("Cycle complet", T0.AddHours(1.4));
        Assert.Equal(0, n.Report.Trunks);
        n.TrunksStored(4);
        n.TaskStopped(Stop(StopKind.Echec, "panne", T0.AddHours(1.5)));
        n.TaskStarted("Cycle complet", T0.AddHours(15));
        Assert.Equal(0, n.Report.Trunks);
    }

    // Conseil juste selon l'état du bot : F3 est refusé tant que les actions sont bloquées ou la session arrêtée.
    [Theory]
    [InlineData(NightGo.F3, "puis F3.")]
    [InlineData(NightGo.F7PuisF3, "puis F7 puis F3.")]
    [InlineData(NightGo.DemarrerPuisF3, "puis « Démarrer » puis F3.")]
    public void AdviceFollowsTheStateOfTheBot(NightGo go, string expected)
    {
        var n = Open();
        n.Go = () => go;
        n.TaskStarted("Cycle complet", T0);
        n.TaskStopped(Stop(StopKind.ArretSecurite, "arrêt de sécurité : serveur : mort (à terre)", T0.AddMinutes(1)));
        Assert.EndsWith(expected, NightText.Explain(n.Report!).Todo);
        // Bot relancé depuis : ses blocages sont partis.
        Assert.DoesNotContain("{go}", NightText.Explain(Open().Report!).Todo);
    }

    // Jamais deux bots : un compte pris ailleurs pendant l'attente ne doit pas donner « F3 » tout court.
    [Fact]
    public void VeilDuringTheWaitComesBeforeTheFirstBreakdown()
    {
        var n = Open();
        n.TaskStarted("Cycle complet", T0);
        n.TaskStopped(Stop(StopKind.ArretSecurite, "serveur en panne", T0.AddMinutes(5), StopCause.ServeurEnPanne));
        n.RestartWaiting("serveur en panne ou lecteur muet");
        n.RestartAbandoned(CycleRestart.GiveUp(new RestartWatch { VeilSeen = true }, T0, T0)!);
        Assert.Contains("l'autre bot est éteint", NightText.Explain(n.Report!).Todo);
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
        var old = T0.AddMinutes(-2);
        n.TaskStarted("Cycle complet", T0);
        // Tas d'avant le départ, lu tard ; minuterie pas lue : rien de prouvé.
        n.GroundTrunks([(1, 6, old), (9, 4, null)], T0.AddMinutes(1));
        Assert.Equal(0, n.Report!.LostTrunks);
        // Un nouveau tas grossit, est ramassé, revient dans la zone lue ; l'ancien grossit de 2.
        n.GroundTrunks([(1, 6, old), (2, 1, T0.AddMinutes(1))], T0.AddMinutes(1));
        n.GroundTrunks([(2, 3, T0.AddMinutes(2))], T0.AddMinutes(2));
        n.GroundTrunks([], T0.AddMinutes(3));
        n.GroundTrunks([(1, 8, T0.AddMinutes(3)), (2, 3, T0.AddMinutes(2))], T0.AddMinutes(4));
        Assert.Equal(5, n.Report.LostTrunks);
        n.TaskStopped(Stop(StopKind.Echec, "troncs au sol", T0.AddMinutes(5), StopCause.ObjetPerdu));
        n.GroundTrunks([(3, 2, T0.AddMinutes(6))], T0.AddMinutes(6));
        n.GroundTrunks([(4, 50, T0.AddMinutes(60))], T0.AddMinutes(60));
        Assert.Equal(7, n.Report.LostTrunks);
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
    [InlineData(StopKind.ArretDemande, "session arrêtée : anomalie détectée", "mémoire")]
    [InlineData(StopKind.ArretDemande, "session arrêtée : arrêt demandé avec le bouton", "bouton")]
    [InlineData(StopKind.ArretSecurite, "arrêt de sécurité : écran : voile du jeu (mort ou connexion ailleurs)", "ou le compte")]
    [InlineData(StopKind.ArretSecurite, "danger : 10 fuites en moins d'une heure : coin trop dangereux", "trop de fuites")]
    [InlineData(StopKind.Echec, "geste figé (trajet) : il ne s'est pas arrêté après son délai ; F8 puis relancer le bot", "resté bloqué")]
    [InlineData(StopKind.ArretSecurite, "danger : fuite ratée (vie sous 50 %) : personnage déconnecté par le menu", "pour le protéger")]
    [InlineData(StopKind.ArretSecurite, "danger : fuite ratée (vie sous 50 %) : déconnexion par le menu impossible (à calibrer)", "pas pu fuir")]
    [InlineData(StopKind.Echec, "6 échecs de suite : trajet raté ; trajet raté", "ratés de suite")]
    [InlineData(StopKind.Echec, "Reprendre le chariot et la chèvre avant le départ : geste trop long (trajet)", "avec le chariot")]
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
