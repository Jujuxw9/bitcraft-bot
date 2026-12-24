using System.Collections.Immutable;
using BitcraftBot.Core.Overlay;
using BitcraftBot.Engine;
using BitcraftBot.Server;
using BitcraftBot.Server.World;

namespace BitcraftBot.Tests.EngineTests;

// v0.5.7 : branchement du moteur dans l'application. Logique pure des adaptateurs (traduction des issues des gestes,
// dernier « inventory is full », santé du lecteur), palier de F6, et texte du panneau de l'overlay (D-133).
public class EngineAppBridgeTests
{
    private static readonly DateTimeOffset T0 = new(2026, 12, 14, 14, 30, 0, TimeSpan.FromHours(1));

    // --- Traduction des issues des gestes. ---

    [Fact]
    public void GestureHaltedByControllerGivesHaltedEvenIfItSucceeded()
    {
        var r = SkillTranslation.FromGesture(true, "premier coup : M sans récolte, vérifier le jeu", "raté", durable: false, 42);
        Assert.Equal(SkillOutcome.Halted, r.Outcome);
        Assert.Equal("premier coup : M sans récolte, vérifier le jeu", r.Reason);
    }

    [Fact]
    public void SucceededGestureGivesOkWithTheStruckEntity()
    {
        var r = SkillTranslation.FromGesture(true, null, "raté", durable: false, 42);
        Assert.True(r.IsOk);
        Assert.Equal(42UL, r.HitEntityId);
    }

    [Fact]
    public void OrdinaryFailureCanBeRetriedDurableOneCannot()
    {
        var ordinary = SkillTranslation.FromGesture(false, null, "premier coup pas donné", durable: false);
        Assert.Equal(SkillOutcome.Failed, ordinary.Outcome);
        Assert.True(ordinary.CanRetry);
        Assert.Equal("premier coup pas donné", ordinary.Reason);

        var durable = SkillTranslation.FromGesture(false, "  ", "position du personnage inconnue", durable: true);
        Assert.Equal(SkillOutcome.Failed, durable.Outcome);
        Assert.False(durable.CanRetry);
    }

    [Fact]
    public void FailureWithoutReasonStillSaysSomething()
    {
        Assert.Equal("geste raté", SkillTranslation.FromGesture(false, null, "", durable: false).Reason);
    }

    [Fact]
    public void StruckEntityReadsTheHarvestActionFirst()
    {
        var s = new PlayerSnapshot
        {
            Action = new ActionInfo("Extract", 0, 1000, 7, null),
            LastExtract = new ExtractInfo(9, 3),
        };
        Assert.Equal(7UL, SkillTranslation.StruckEntity(s, null));
        // Action sans cible : le dernier coup donné.
        Assert.Equal(9UL, SkillTranslation.StruckEntity(s with { Action = new ActionInfo("Extract", 0, 1000, null, null) }, null));
    }

    [Fact]
    public void StruckEntityNeedsANewHitWhenNoHarvestIsRunning()
    {
        var before = new ExtractInfo(9, 3);
        var s = new PlayerSnapshot { Action = new ActionInfo("PlayerMove", 0, 0, null, null), LastExtract = before };
        Assert.Null(SkillTranslation.StruckEntity(s, before));
        Assert.Equal(11UL, SkillTranslation.StruckEntity(s with { LastExtract = new ExtractInfo(11, 3) }, before));
        Assert.Null(SkillTranslation.StruckEntity(null, before));
    }

    // --- Dernier « inventory is full ». ---

    [Fact]
    public void InventoryFullIsNotedFromTheGameMessageOnly()
    {
        var clock = new InventoryFullClock();
        Assert.False(clock.Note(new PlayerEvent(PlayerEventKind.Notification, "Not enough stamina", "Plus d'endurance", false), T0));
        Assert.Null(clock.Last);
        Assert.True(clock.Note(new PlayerEvent(PlayerEventKind.Notification, "Your Inventory is full", "Inventaire plein", false), T0));
        Assert.Equal(T0, clock.Last);
        // Un autre genre d'événement avec ce texte ne compte pas.
        Assert.False(clock.Note(new PlayerEvent(PlayerEventKind.SignedOut, "inventory is full", "x", true), T0.AddMinutes(1)));
        Assert.Equal(T0, clock.Last);
    }

    [Fact]
    public void InventoryFullSeenSinceKeepsTheLatestTime()
    {
        var clock = new InventoryFullClock();
        var full = new PlayerEvent(PlayerEventKind.Notification, "inventory full", "Inventaire plein", false);
        Assert.False(clock.SeenSince(T0));
        clock.Note(full, T0.AddSeconds(10));
        clock.Note(full, T0.AddSeconds(5));
        Assert.Equal(T0.AddSeconds(10), clock.Last);
        Assert.True(clock.SeenSince(T0));
        Assert.True(clock.SeenSince(T0.AddSeconds(10)));
        Assert.False(clock.SeenSince(T0.AddSeconds(11)));
    }

    // --- Santé du lecteur vue par le moteur. ---

    [Fact]
    public void ReaderTroubleCoversAbsentAndConnectingReaders()
    {
        Assert.Equal("serveur pas connecté", ReaderTrouble.Describe(null, null));
        Assert.Equal("serveur pas connecté", ReaderTrouble.Describe(ReaderState.Deconnecte, null));
        Assert.Equal("connexion au serveur en cours", ReaderTrouble.Describe(ReaderState.Connexion, null));
        Assert.Null(ReaderTrouble.Describe(ReaderState.Connecte, null));
        Assert.Equal("serveur muet depuis 20 s", ReaderTrouble.Describe(ReaderState.Connecte, "serveur muet depuis 20 s"));
        Assert.Equal("lecteur du serveur arrêté", ReaderTrouble.Describe(ReaderState.Perdu, null));
    }

    // --- Palier de F6. ---

    [Fact]
    public void F6CyclesTiersUpToWhatTheAxeAllows()
    {
        Assert.Equal(3, OverlayKeys.NextTier(2, null));
        Assert.Equal(1, OverlayKeys.NextTier(10, null));
        // Hache de niveau 3 : T1 à T3 seulement.
        Assert.Equal(1, OverlayKeys.NextTier(3, 3));
        Assert.Equal(1, OverlayKeys.NextTier(5, 3));
        Assert.Equal(3, OverlayKeys.ClampTier(5, 3));
        Assert.Equal(1, OverlayKeys.ClampTier(0, null));
        Assert.Equal(10, OverlayKeys.ClampTier(12, null));
    }

    [Fact]
    public void OverlayKeyCodes()
    {
        Assert.Equal(OverlayKey.F1, OverlayKeys.FromVirtualKey(0x70));
        Assert.Equal(OverlayKey.F8, OverlayKeys.FromVirtualKey(0x77));
        Assert.Null(OverlayKeys.FromVirtualKey(0x78));
        Assert.True(OverlayKeys.IsOverlayScanCode(0x3B, false));
        Assert.True(OverlayKeys.IsOverlayScanCode(0x42, false));
        Assert.False(OverlayKeys.IsOverlayScanCode(0x43, false)); // F9
        Assert.False(OverlayKeys.IsOverlayScanCode(0x3B, true));
    }

    // --- Panneau de l'overlay. ---

    private static EngineStatus Running(EngineState state = EngineState.EnMarche) => new()
    {
        Version = 5,
        State = state,
        TaskName = "Récolter du bois T2",
        StepName = "Couper « Mature Spruce Tree »",
        Since = T0.AddMinutes(-12).AddSeconds(-40),
        StepSince = T0.AddSeconds(-31),
        Counters = ImmutableDictionary<string, int>.Empty
            .Add(HarvestWoodLoop.TreesCut, 7).Add(HarvestWoodLoop.Misses, 1),
        Cart = new CartInfo(1, new ServerPosition(0, 0), false, 12, 30, 18),
    };

    [Fact]
    public void RunningPanelShowsSixLinesInGreen()
    {
        var view = OverlayPanel.Lines(Running(), T0, new PanelContext(2));
        Assert.Equal(PanelTone.EnMarche, view.Tone);
        Assert.Equal(OverlayPanel.LineCount, view.Lines.Count);
        Assert.StartsWith("BOT   EN MARCHE", view.Lines[0]);
        Assert.EndsWith("00:12:40", view.Lines[0]);
        Assert.Equal("Tâche  Récolter du bois T2 (sans dépôt)", view.Lines[1]);
        Assert.Equal("Étape  Couper « Mature Spruce Tree » (0:31)", view.Lines[2]);
        Assert.StartsWith("Arbres 7 coupés · 1 raté · 0 voisin", view.Lines[3]);
        Assert.EndsWith("Chariot 12/30", view.Lines[3]);
        Assert.Equal("Serveur OK  Dernier arrêt : —", view.Lines[4]);
        Assert.Equal("F3 Démarrer  F6 Palier T2  F7 Pause  F8 Stop  F1 Masquer", view.Lines[5]);
        Assert.All(view.Lines, l => Assert.True(l.Length <= OverlayPanel.Width, l));
    }

    [Fact]
    public void PausedOrWaitingPanelIsOrangeAndShowsTheReason()
    {
        var paused = OverlayPanel.Lines(Running(EngineState.EnPause) with { WaitReason = "pause demandée (F7)" }, T0, new PanelContext(2));
        Assert.Equal(PanelTone.Attente, paused.Tone);
        Assert.StartsWith("BOT   EN PAUSE", paused.Lines[0]);
        Assert.Equal("Attente  pause demandée (F7)", paused.Lines[2]);
        Assert.Contains("F7 Reprendre", paused.Lines[5]);

        var waiting = OverlayPanel.Lines(Running(EngineState.EnAttente) with { WaitReason = "serveur en panne : serveur muet depuis 20 s" },
            T0, new PanelContext(2, ServerTrouble: "serveur muet depuis 20 s"));
        Assert.Equal(PanelTone.Attente, waiting.Tone);
        Assert.StartsWith("BOT   EN ATTENTE", waiting.Lines[0]);
        Assert.StartsWith("Serveur serveur muet", waiting.Lines[4]);
    }

    [Fact]
    public void PauseAskedButNotYetEffectiveAlreadyOffersResume()
    {
        var view = OverlayPanel.Lines(Running(), T0, new PanelContext(2, PauseRequested: true));
        Assert.Contains("F7 Reprendre", view.Lines[5]);
    }

    [Fact]
    public void StoppingPanelIsRed()
    {
        var view = OverlayPanel.Lines(Running(EngineState.Arrete), T0, new PanelContext(2));
        Assert.Equal(PanelTone.Arret, view.Tone);
        Assert.StartsWith("BOT   ARRÊT EN COURS", view.Lines[0]);
        Assert.Equal("Étape  arrêt en cours, fin du geste…", view.Lines[2]);
    }

    [Fact]
    public void FreePanelIsGreyAndKeepsTheLastStop()
    {
        var status = EngineStatus.Idle with
        {
            Version = 9,
            LastStop = new StopInfo(StopKind.Fin, "plus d'arbre à portée du chariot", "Récolter du bois T2", T0),
            Counters = ImmutableDictionary<string, int>.Empty.Add(HarvestWoodLoop.TreesCut, 1).Add(HarvestWoodLoop.Neighbours, 2),
        };
        var view = OverlayPanel.Lines(status, T0.AddMinutes(5), new PanelContext(3));
        Assert.Equal(PanelTone.Libre, view.Tone);
        Assert.Equal("BOT   LIBRE", view.Lines[0]);
        Assert.Equal("F3 lance : RÉCOLTE SEULE, bois T3, sans dépôt", view.Lines[1]);
        // Raison entière : la ligne du bas la coupe.
        Assert.Equal("Arrêté : plus d'arbre à portée du chariot", view.Lines[2]);
        Assert.StartsWith("Arbres 1 coupé · 0 raté · 2 voisins", view.Lines[3]);
        Assert.EndsWith("Chariot —", view.Lines[3]);
        Assert.Equal("Serveur OK  Dernier arrêt : plus d'arbre à portée… (14:30)", view.Lines[4]);
    }

    [Fact]
    public void FreePanelWithBlockedActionsIsRedAndSaysWhy()
    {
        var view = OverlayPanel.Lines(EngineStatus.Idle, T0, new PanelContext(2, Blocked: "arrêt demandé par F8"));
        Assert.Equal(PanelTone.Arret, view.Tone);
        Assert.StartsWith("BOT   ARRÊTÉ", view.Lines[0]);
        Assert.Equal("Bloqué : arrêt demandé par F8", view.Lines[2]);
    }

    [Fact]
    public void RefusalNoteIsShownWhileFree()
    {
        var view = OverlayPanel.Lines(EngineStatus.Idle, T0, new PanelContext(2, Note: "Refusé : serveur pas connecté"));
        Assert.Equal("Refusé : serveur pas connecté", view.Lines[2]);
    }

    [Fact]
    public void LongStopReasonIsCutCleanlyAndKeepsTheTime()
    {
        var reason = "3 échecs de suite : « Mature Spruce Tree » : le serveur ne montre aucune récolte sur un arbre T2 ; "
                     + "« Young Spruce Tree » : trajet raté ; « Mature Spruce Tree » : coupe bloquée";
        var status = EngineStatus.Idle with { LastStop = new StopInfo(StopKind.Echec, reason, "Récolter du bois T2", T0) };
        var line = OverlayPanel.Lines(status, T0, new PanelContext(2, ServerTrouble: "erreur de lecture (3 de suite) et bien plus encore")).Lines[4];
        Assert.True(line.Length <= OverlayPanel.Width, line);
        Assert.EndsWith("… (14:30)", line);
        Assert.Contains("Dernier arrêt : 3 échecs", line);
        Assert.StartsWith("Serveur erreur de", line);
        Assert.Contains("…", line[..OverlayPanel.ServerWidth]);
    }

    [Fact]
    public void LongStepNameKeepsItsDuration()
    {
        var status = Running() with { StepName = "Approcher « " + new string('x', 80) + " »" };
        var line = OverlayPanel.Lines(status, T0, new PanelContext(2)).Lines[2];
        Assert.True(line.Length <= OverlayPanel.Width, line);
        Assert.EndsWith("… (0:31)", line);
    }

    [Fact]
    public void DurationsAreFormatted()
    {
        Assert.Equal("00:00:00", OverlayPanel.Clock(TimeSpan.FromSeconds(-3)));
        Assert.Equal("02:05:09", OverlayPanel.Clock(new TimeSpan(2, 5, 9)));
        Assert.Equal("27:00:00", OverlayPanel.Clock(TimeSpan.FromHours(27)));
        Assert.Equal("0:31", OverlayPanel.Short(TimeSpan.FromSeconds(31)));
        Assert.Equal("12:05", OverlayPanel.Short(new TimeSpan(0, 12, 5)));
        Assert.Equal("1:02:03", OverlayPanel.Short(new TimeSpan(1, 2, 3)));
    }

    [Fact]
    public void FitNeverExceedsItsWidth()
    {
        Assert.Equal("court", OverlayPanel.Fit("court", 10));
        Assert.Equal("un texte…", OverlayPanel.Fit("un texte beaucoup trop long", 10));
        Assert.Equal("abcdefghi…", OverlayPanel.Fit("abcdefghijklmnop", 10));
        Assert.Equal("…", OverlayPanel.Fit("abc", 1));
        Assert.Equal("", OverlayPanel.Fit("abc", 0));
    }
}
