using BitcraftBot.Engine;
using BitcraftBot.Server.Aim;
using BitcraftBot.Server.World;
using BitcraftBot.Tests.EngineTests;

namespace BitcraftBot.Tests;

// v0.5.8 (fiche E-001) : récolte en chaîne fiable autour du chariot. Rejoue l'essai de Julien du 18/12 au soir
// (Safe Meadows, arbres T1, chariot tiré) : un arbre collé à 0,5 case refusé 16 fois, un arbre à 2,5 cases sous la barre
// d'action, et la tâche finie après un seul arbre parce que les deux autres étaient en liste noire.
public class V0508Tests
{
    private static ServerPosition At(double east, double north) => new(east * 3, north * 3);

    private static NearbyResource Tree(ulong id, string name, double east, double north, int tier = 1) =>
        new(id, WildTrees.IdOf(name), name, tier, "Tree", At(east, north), 0) { Health = 100, MaxHealth = 100 };

    private const int Trunk = 250000;

    private static CartInfo Cart(ServerPosition at, int cases) =>
        new(77, at, false, 0, cases, cases) { Slots = Enumerable.Range(0, cases).Select(_ => new CargoSlot(null, 0, 1)).ToArray() };

    private static CartInfo AddTrunk(CartInfo c)
    {
        var slots = c.Slots.ToList();
        var i = slots.FindIndex(s => s.IsEmpty);
        if (i < 0)
        {
            return c;
        }
        slots[i] = slots[i] with { ItemId = Trunk, Quantity = 1 };
        return new CartInfo(c.EntityId, c.Position, false, slots.Count(s => !s.IsEmpty), slots.Count, slots.Count(s => s.IsEmpty)) { Slots = slots.ToArray() };
    }

    private sealed class ListSink : ITrialReportSink
    {
        public readonly List<string> Reports = [];

        public void Write(string taskName, DateTimeOffset startedAt, string markdown) => Reports.Add(markdown);
    }

    // Monde du 18/12 : personnage et chariot tiré au même endroit, un jeune hêtre collé (0,5 case) et un chêne mûr à 2,5 cases.
    // Premier coup factice : raté si l'arbre est à moins de 1,5 case (cime cachée) ou si le personnage n'a pas bougé
    // depuis le départ (chêne sous la barre d'action) ; réussi sinon, et l'arbre tombe 20 s plus tard.
    private static (EngineHarness H, ListSink Sink) Evening(bool canReposition)
    {
        var h = new EngineHarness();
        var start = At(100, 100);
        var beech = Tree(10, "Young Beech Tree", 100, 99.5);
        var oak = Tree(11, "Mature Oak Tree", 100.5, 102.45);
        h.World.Snapshot = new PlayerSnapshot { Position = start, Destination = start, Health = 100, Satiation = 50, Resources = [beech, oak] };
        h.World.Cart = Cart(start, 5);
        var sink = new ListSink();
        h.Runner.ReportSink = sink;
        h.Skills.Hit = (tree, _) =>
        {
            var me = h.World.Snapshot!.Position!.Value;
            if (me == start || me.ScreenDistanceTo(tree.Position) < 1.5)
            {
                return Task.FromResult(SkillResult.Failed("premier coup pas donné", canRetry: true));
            }
            h.World.Update(s => s with { Action = new ActionInfo("Extract", 0, 1000, tree.EntityId, null), LastExtract = new ExtractInfo(tree.EntityId, 10) });
            h.Clock.At(TimeSpan.FromSeconds(20), () =>
            {
                h.World.Update(s => s with { Resources = s.Resources.Where(r => r.EntityId != tree.EntityId).ToList(), Action = null });
                h.World.UpdateCart(AddTrunk);
            });
            return Task.FromResult(SkillResult.Ok(tree.EntityId));
        };
        if (canReposition)
        {
            // Replacement : le personnage finit à 2,5 cases de l'arbre, arrêté (chariot tiré : il suit).
            h.Skills.Reposition = (tree, _, _) =>
            {
                var me = h.World.Snapshot!.Position!.Value;
                var goal = StepPlanner.Goal(me, tree.Position, null, towing: true)!.Value;
                h.World.Update(s => s with { Position = goal, Destination = goal });
                h.World.UpdateCart(c => c with { Position = goal });
                return Task.FromResult(SkillResult.Ok());
            };
        }
        return (h, sink);
    }

    [Fact]
    public async Task Sans_replacement_la_tache_s_arrete_comme_le_18_12()
    {
        var (h, _) = Evening(canReposition: false);
        var stop = await h.RunAsync(new HarvestWoodLoop(1));
        // Comme le 18/12 : aucun arbre du bot, tout en liste noire, « plus d'arbre à portée du chariot ».
        Assert.Equal(StopKind.Fin, stop.Kind);
        Assert.False(h.Runner.Status.Counters.ContainsKey(HarvestWoodLoop.TreesCut));
        Assert.Contains("plus d'arbre", stop.Reason);
    }

    [Fact]
    public async Task Avec_replacement_les_deux_arbres_tombent()
    {
        var (h, _) = Evening(canReposition: true);
        var stop = await h.RunAsync(new HarvestWoodLoop(1));
        Assert.Equal(StopKind.Fin, stop.Kind);
        Assert.Equal(2, h.Runner.Status.Counters[HarvestWoodLoop.TreesCut]);
        Assert.True(h.Runner.Status.Counters[HarvestWoodLoop.Repositions] >= 1);
        Assert.False(h.Runner.Status.Counters.ContainsKey(HarvestWoodLoop.Misses));
        Assert.True(h.Log.Has(Core.Logging.LogLevel.Info, "le bot se replace face à lui"));
    }

    [Fact]
    public async Task Un_arbre_n_est_en_liste_noire_qu_apres_deux_echecs_depuis_deux_places()
    {
        var (h, _) = Evening(canReposition: true);
        // Premier coup toujours raté : chaque arbre est essayé deux fois (avant et après replacement), puis liste noire.
        h.Skills.Hit = (_, _) => Task.FromResult(SkillResult.Failed("aucun contour vert", canRetry: true));
        var stop = await h.RunAsync(new HarvestWoodLoop(1));
        Assert.Equal(2, h.Runner.Status.Counters[HarvestWoodLoop.Misses]);
        Assert.Equal(4, h.Skills.Hits.Count);
        Assert.Equal(2, h.Skills.Repositioned.Count);
        Assert.Contains("plus d'arbre", stop.Reason);
    }

    [Fact]
    public async Task Jamais_de_replacement_pendant_une_recolte()
    {
        var (h, _) = Evening(canReposition: true);
        // Le geste dit « raté » mais le serveur montre une récolte en cours sur un autre arbre : pas de pas au clavier.
        h.Skills.Hit = (_, _) =>
        {
            h.World.Update(s => s with { Action = new ActionInfo("Extract", 0, 1000, 999, null) });
            return Task.FromResult(SkillResult.Failed("premier coup pas donné", canRetry: true));
        };
        await h.RunAsync(new HarvestWoodLoop(1));
        Assert.Empty(h.Skills.Repositioned);
    }

    [Fact]
    public async Task Le_rapport_d_essai_est_ecrit_a_la_fin_de_la_tache()
    {
        var (h, sink) = Evening(canReposition: true);
        await h.RunAsync(new HarvestWoodLoop(1));
        var report = Assert.Single(sink.Reports);
        Assert.Contains("# Rapport d'essai : Récolter du bois T1", report);
        Assert.Contains("| Heure | Étape | Durée | Résultat | Preuve ou raison |", report);
        Assert.Contains("Se placer face à « Mature Oak Tree »", report);
        Assert.Contains("**ratée**", report);
        Assert.Contains("arbres coupés : 2", report);
        Assert.Contains("fin normale : plus d'arbre à portée du chariot", report);
    }

    [Fact]
    public async Task Un_rapport_qui_ne_s_ecrit_pas_ne_fait_pas_tomber_le_moteur()
    {
        var (h, _) = Evening(canReposition: true);
        h.Runner.ReportSink = new ThrowingSink();
        var stop = await h.RunAsync(new HarvestWoodLoop(1));
        Assert.Equal(StopKind.Fin, stop.Kind);
        Assert.True(h.Log.Has(Core.Logging.LogLevel.Alerte, "Rapport d'essai pas écrit"));
    }

    private sealed class ThrowingSink : ITrialReportSink
    {
        public void Write(string taskName, DateTimeOffset startedAt, string markdown) => throw new IOException("disque plein");
    }

    // --- Place face à l'arbre (StepPlanner). ---

    [Fact]
    public void Le_but_est_a_trois_cases_de_l_arbre_du_cote_du_personnage()
    {
        var me = At(100, 100);
        var tree = At(100, 99.5);
        var goal = StepPlanner.Goal(me, tree, null, towing: true)!.Value;
        Assert.InRange(goal.ScreenDistanceTo(tree), StepPlanner.IdealGap - 0.01, StepPlanner.IdealGap + 0.01);
        // Le personnage était au nord de l'arbre : il recule vers le nord, sans passer par-dessus l'arbre.
        Assert.True(goal.ScreenNorth > tree.ScreenNorth);
        Assert.True(StepPlanner.Placed(goal, tree, null, towing: true));
        Assert.False(StepPlanner.Placed(me, tree, null, towing: true));
    }

    [Fact]
    public void Chariot_lache_le_but_reste_a_moins_de_quatre_cases_et_demie_de_lui()
    {
        var me = At(100, 100);
        var tree = At(104, 100);
        var cart = At(100, 100);
        var goal = StepPlanner.Goal(me, tree, cart, towing: false)!.Value;
        Assert.True(goal.ScreenDistanceTo(cart) <= StepPlanner.CartLimit);
        Assert.InRange(goal.ScreenDistanceTo(tree), StepPlanner.MinGap - 0.01, StepPlanner.IdealGap + 0.01);
        // Chariot lâché bien trop loin de l'arbre : aucune place.
        Assert.Null(StepPlanner.Goal(me, At(120, 100), cart, towing: false));
    }

    [Fact]
    public void Les_places_sont_rangees_de_la_meilleure_a_la_moins_bonne()
    {
        var me = At(100, 100);
        var tree = At(100, 99.5);
        var goals = StepPlanner.Goals(me, tree, null, towing: true);
        Assert.Equal(72, goals.Count);
        Assert.InRange(goals[0].ScreenDistanceTo(tree), StepPlanner.IdealGap - 0.01, StepPlanner.IdealGap + 0.01);
        Assert.InRange(goals[^1].ScreenDistanceTo(tree), 2.39, 2.41);
        Assert.All(goals, g => Assert.True(g.ScreenDistanceTo(me) <= StepPlanner.MaxTravel));
    }

    [Fact]
    public void Se_tourner_vers_l_arbre_clique_juste_devant_le_personnage()
    {
        var me = At(100, 100);
        var tree = At(103, 100);
        var face = StepPlanner.Toward(me, tree, 0.8);
        Assert.InRange(face.ScreenDistanceTo(me), 0.79, 0.81);
        Assert.Equal(90, StepPlanner.BearingTo(me, face), 1);
    }

    [Theory]
    [InlineData(10, 350, 20)]
    [InlineData(350, 10, -20)]
    [InlineData(180, 0, 180)]
    [InlineData(90, 270, 180)]
    public void Ecart_entre_deux_caps(double a, double b, double expected) =>
        Assert.Equal(expected, StepPlanner.Gap(a, b), 6);

    [Fact]
    public void Direction_vers_le_nord_et_vers_l_est()
    {
        Assert.Equal(0, StepPlanner.BearingTo(At(100, 100), At(100, 105)), 1);
        Assert.Equal(90, StepPlanner.BearingTo(At(100, 100), At(105, 100)), 1);
    }

    // Une place à 2,5 cases devant le personnage, caméra après W : bien à l'écran, au-dessus de la barre d'action (1920×1080).
    // Le même point derrière le personnage tombe plus bas, mais reste devant la caméra (elle est 53 unités en arrière).
    [Fact]
    public void Une_place_devant_le_personnage_se_clique_au_dessus_de_l_interface()
    {
        var me = At(100, 100);
        var (fx, fz) = WorldGeometry.OfMoving(me);
        var camera = new GameCamera(new WorldPoint(fx, 0, fz), Heading: 0);
        var (ax, az) = WorldGeometry.OfMoving(At(100, 102.5));
        var ahead = camera.Project(new WorldPoint(ax, 0, az), 1920, 1080)!.Value;
        Assert.InRange(ahead.X, 955, 965);
        Assert.True(ahead.Y < 540, $"y = {ahead.Y}");
        var (bx, bz) = WorldGeometry.OfMoving(At(100, 97.5));
        var behind = camera.Project(new WorldPoint(bx, 0, bz), 1920, 1080)!.Value;
        Assert.True(behind.Y > ahead.Y);
    }

    // --- Arbre collé (CloseTree). ---

    private static PlayerSnapshot Near(params NearbyResource[] resources) =>
        new() { Position = At(100, 100), Resources = resources };

    [Fact]
    public void Arbre_colle_seul_contour_court_accepte()
    {
        var beech = Tree(10, "Young Beech Tree", 100, 99.5);
        Assert.Null(CloseTree.WhyNot(Near(beech), beech));
    }

    [Fact]
    public void Arbre_colle_avec_le_chariot_a_cote_refuse()
    {
        var beech = Tree(10, "Young Beech Tree", 100, 99.5);
        var s = Near(beech) with { Vehicles = [At(100, 100)] };
        Assert.Contains("chariot", CloseTree.WhyNot(s, beech));
    }

    [Fact]
    public void Arbre_colle_avec_une_souche_a_cote_refuse()
    {
        var beech = Tree(10, "Young Beech Tree", 100, 99.5);
        var stump = new NearbyResource(12, 1, "Oak Stump", 1, "Stump", At(100.4, 99.5), 0) { Health = 10, MaxHealth = 10 };
        Assert.Contains("Oak Stump", CloseTree.WhyNot(Near(beech, stump), beech));
    }

    [Fact]
    public void Arbre_loin_ou_abattu_refuse()
    {
        var far = Tree(10, "Young Beech Tree", 100, 97);
        Assert.NotNull(CloseTree.WhyNot(Near(far), far));
        var dead = Tree(11, "Young Beech Tree", 100, 99.5) with { Health = 0 };
        Assert.NotNull(CloseTree.WhyNot(Near(dead), dead));
    }
}
