using BitcraftBot.Engine;
using BitcraftBot.Engine.Deposit;
using BitcraftBot.Perception.Capture;
using BitcraftBot.Perception.Screen;
using BitcraftBot.Server.World;

namespace BitcraftBot.Tests.EngineTests;

// 22/12, relecture du dépôt avec le code du client : quels inventaires sont visés (cadres jaunes) après chaque clic, ce que range
// un Maj + clic, l'attente après M, et ce que devient le dépôt quand la fenêtre d'un véhicule manque.
public class DepositFocusTests
{
    private const string Bag = "INVENTORY", Stash = "SETTLEMENT STASH", Cart = "CHATGPT CART (I)", Goat = "GOAT (I)";

    // Copie de UIState.FocusInventory : les deux derniers sont jaunes ; un transfert va vers le premier des deux qui n'est pas la source.
    private sealed class Client(params string[] opened)
    {
        private readonly List<string> _focus = [.. opened];

        public void Click(string window)
        {
            _focus.Remove(window);
            _focus.Add(window);
        }

        public string Target(string source) => _focus.TakeLast(2).First(w => w != source);

        public IReadOnlyList<OpenWindow> Windows => _focus.Select((w, i) => new OpenWindow(WindowKind.Fenetre,
            new ScreenRect(100 * w.Length, 200, 314, 300), w, Dark: true, Active: _focus.TakeLast(2).Contains(w))).ToList();
    }

    // Les clics de MainWindow.FaceStashAsync, décidés par StashFacingSteps.
    private static int Face(Client c, Func<string?, bool> source, string title)
    {
        var steps = new StashFacingSteps(source);
        for (var clicks = 0; ; clicks++)
        {
            var step = steps.Next(c.Windows);
            if (step == FacingStep.Ready)
            {
                return clicks;
            }
            Assert.NotEqual(FacingStep.GiveUp, step);
            c.Click(step == FacingStep.ClickStash ? Stash : title);
        }
    }

    [Fact]
    public void After_the_cart_the_stash_title_alone_leaves_the_cart_targeted()
    {
        var c = new Client(Goat, Cart, Stash, Bag);
        c.Click(Stash);
        // Avant correction : TRANSFER cliqué dans cet état ; le contenu pouvait aller dans le sac.
        Assert.Equal(Bag, c.Target(Cart));
        c.Click(Cart);
        c.Click(Stash);
        // Avant correction : le sac était refusé ici, à chaque dépôt où le chariot avait été vidé.
        Assert.False(StashScreen.BagTargetIsStash(c.Windows));
        Assert.Equal(2, Face(c, StashScreen.IsInventory, Bag));
        Assert.Equal(Stash, c.Target(Bag));
    }

    public static TheoryData<string[]> Orders()
    {
        var data = new TheoryData<string[]>();
        string[] all = [Bag, Stash, Cart, Goat];
        foreach (var a in all)
        {
            foreach (var b in all.Where(x => x != a))
            {
                foreach (var c in all.Where(x => x != a && x != b))
                {
                    data.Add([a, b, c, all.First(x => x != a && x != b && x != c)]);
                }
            }
        }
        return data;
    }

    [Theory]
    [MemberData(nameof(Orders))]
    public void Whatever_the_opening_order_every_source_faces_the_stash(string[] opened)
    {
        var c = new Client(opened);
        foreach (var (title, rule) in new (string, Func<string?, bool>)[] { (Cart, StashScreen.IsCart), (Goat, StashScreen.IsGoat), (Bag, StashScreen.IsInventory) })
        {
            Face(c, rule, title);
            Assert.Equal(Stash, c.Target(title));
        }
    }

    [Fact]
    public void Only_a_window_over_the_button_itself_forbids_the_click()
    {
        var cart = new OpenWindow(WindowKind.Fenetre, new ScreenRect(600, 400, 368, 220), Cart, Dark: true, Active: true);
        var bag = new OpenWindow(WindowKind.Fenetre, new ScreenRect(400, 300, 314, 643), Bag, Dark: true);
        Assert.NotNull(StashScreen.Overlapping(cart, [cart, bag]));
        Assert.Null(StashScreen.Covering(new ScreenRect(790, 580, 150, 25), cart, [cart, bag]));
        Assert.Same(bag, StashScreen.Covering(new ScreenRect(620, 580, 150, 25), cart, [cart, bag]));
    }

    [Fact]
    public void Already_targeted_but_covered_the_source_title_is_clicked_once()
    {
        OpenWindow W(string title, int x, int y, bool active) => new(WindowKind.Fenetre, new ScreenRect(x, y, 314, 400), title, Dark: true, Active: active);
        OpenWindow[] covered = [W(Stash, 800, 300, true), W(Bag, 100, 300, true), W(Goat, 200, 500, false)];
        var steps = new StashFacingSteps(StashScreen.IsInventory);
        Assert.Equal(FacingStep.ClickSource, steps.Next(covered));
        Assert.Equal(FacingStep.Ready, steps.Next(covered));
        Assert.Equal(FacingStep.Ready, new StashFacingSteps(StashScreen.IsInventory).Next(covered[..2]));
        // Cadres jamais jaunes : quatre clics, puis abandon.
        OpenWindow[] grey = [W(Stash, 800, 300, false), W(Bag, 100, 300, false)];
        steps = new StashFacingSteps(StashScreen.IsInventory);
        Assert.Equal([FacingStep.ClickStash, FacingStep.ClickSource, FacingStep.ClickStash, FacingStep.ClickSource, FacingStep.GiveUp],
            Enumerable.Range(0, 5).Select(_ => steps.Next(grey)));
    }

    [Fact]
    public void A_touching_window_is_harmless_only_when_proven_behind()
    {
        var cart = new OpenWindow(WindowKind.Fenetre, new ScreenRect(600, 400, 368, 220), Cart, Dark: true, Active: true);
        var bag = new OpenWindow(WindowKind.Fenetre, new ScreenRect(400, 300, 314, 643), Bag, Dark: true);
        var button = new ScreenRect(620, 580, 150, 25);
        OpenWindow? Over(params WindowFrames.Line[] lines) => StashScreen.Covering(button, cart, [cart, bag], () => lines);
        WindowFrames.Line left = new(604, 400, 220, true), right = new(960, 400, 220, true), bagLeft = new(404, 300, 643, false);
        // Chariot devant : ses deux bords entiers, le bord droit du sac (x = 706) caché derrière lui.
        Assert.Null(Over(left, right, bagLeft));
        // Sac devant : son bord droit se voit dans le chariot, ou il cache le bord gauche du chariot.
        Assert.Same(bag, Over(left, right, bagLeft, new(706, 300, 643, false)));
        Assert.Same(bag, Over(right, bagLeft));
        Assert.Same(bag, Over(left with { Length = 150 }, right, bagLeft));
        // Un seul bord vu près du chariot : largeur inconnue, refus sauf preuve.
        var strip = new OpenWindow(WindowKind.Fenetre, new ScreenRect(700, 420, 12, 120), null, Dark: true, SizeMatches: false);
        Assert.Same(strip, StashScreen.Covering(new ScreenRect(790, 580, 150, 25), cart, [cart, strip]));
    }

    [Fact]
    public void A_light_window_is_never_proven_behind()
    {
        var cart = new OpenWindow(WindowKind.Fenetre, new ScreenRect(600, 400, 368, 220), Cart, Dark: true, Active: true);
        var light = new OpenWindow(WindowKind.Fenetre, new ScreenRect(700, 560, 100, 80), null, Dark: false);
        WindowFrames.Line[] lines = [new(604, 400, 220, true), new(960, 400, 220, true)];
        Assert.Same(light, StashScreen.Covering(new ScreenRect(720, 580, 60, 25), cart, [cart, light], () => lines));
    }

    [Fact]
    public void A_title_click_never_lands_on_a_bag_cell()
    {
        var cart = new OpenWindow(WindowKind.Fenetre, new ScreenRect(600, 400, 368, 220), Cart, Dark: true);
        var bag = new OpenWindow(WindowKind.Fenetre, new ScreenRect(750, 200, 314, 643), Bag, Dark: true);
        // Titre et quantités du sac lus comme une seule ligne : le milieu (794) est dans le sac, le début non.
        var joined = new ScreenRect(620, 340, 348, 20);
        Assert.Equal(new ScreenRect(620, 340, 40, 20), StashScreen.TitleClick(joined, cart, [cart, bag]));
        // Le sac posé sur le début du titre : aucun clic, même si un seul de ses bords est vu.
        Assert.Null(StashScreen.TitleClick(joined, cart, [cart, bag with { Area = new ScreenRect(400, 200, 314, 643) }]));
        OpenWindow edge = new(WindowKind.Fenetre, new ScreenRect(700, 200, 12, 643), null, Dark: true, SizeMatches: false);
        Assert.Null(StashScreen.TitleClick(joined, cart, [cart, edge]));
        // Petite zone claire à côté (décor) : ce n'est pas le sac.
        Assert.NotNull(StashScreen.TitleClick(joined, cart, [cart, edge with { Dark = false }]));
    }

    [Fact]
    public void A_close_button_under_another_window_is_never_clicked()
    {
        var stash = new OpenWindow(WindowKind.Fenetre, new ScreenRect(450, 300, 908, 478), Stash, Dark: true);
        var bag = new OpenWindow(WindowKind.Fenetre, new ScreenRect(20, 120, 314, 643), Bag, Dark: true);
        Assert.Equal(stash, StashScreen.NextToClose([bag, stash])!.Value.Window);
        // Le sac posé sur la croix du stash : le sac d'abord.
        var over = bag with { Area = new ScreenRect(1200, 120, 314, 643) };
        Assert.Equal(over, StashScreen.NextToClose([stash, over])!.Value.Window);
    }

    private static PocketInfo P(int item, bool cargo = false) => new(0, new ItemStackInfo(item, 5, cargo), false);

    [Fact]
    public void Shift_click_is_replaced_when_it_would_take_more_than_the_pile()
    {
        var bag = new BagLayout([P(10), P(10), P(30), P(30, cargo: true)], 3);
        Assert.False(BagPick.OnlyThisPile(bag, 10, false, 0));
        Assert.True(BagPick.OnlyThisPile(bag, 10, false, 5));
        // Le tronc et un objet du sac portent le même numéro : Maj + clic emporterait les deux.
        Assert.True(BagPick.OnlyThisPile(bag, 30, true, 0));
    }

    // 24/12 : fenêtre d'un véhicule posée sur une autre (la chèvre n'a jamais été déplacée) : elle est fermée au lieu de bloquer le dépôt.
    [Fact]
    public void A_vehicle_window_in_the_way_is_closed_never_the_bag_nor_the_stash()
    {
        static OpenWindow At(string title, int x, int y) => new(WindowKind.Fenetre, new ScreenRect(x, y, 314, 300), title, Dark: true, SizeMatches: true);
        var (cart, stash, bag) = (At(Cart, 1300, 400), At(Stash, 800, 300), At(Bag, 100, 300));
        var goat = At(Goat, 1340, 420);
        OpenWindow[] all = [stash, bag, cart, goat];
        // La chèvre couvre le chariot : fermée, à sa croix.
        var way = StashScreen.VehicleToClose(all, StashScreen.IsCart, cart);
        Assert.Equal(Goat, way?.Window.Title);
        var (x, y) = WindowFrames.CloseButton(goat);
        Assert.True(way!.Value.Cross.X <= x && x <= way.Value.Cross.X + way.Value.Cross.Width && way.Value.Cross.Y <= y && y <= way.Value.Cross.Y + way.Value.Cross.Height);
        // Elle ne touche pas le stash : rien à fermer pour lui.
        Assert.Null(StashScreen.VehicleToClose(all, StashScreen.IsCart, stash));
        // Chariot pas vu, peut-être dessous.
        Assert.Equal(Goat, StashScreen.VehicleToClose([stash, bag, goat], StashScreen.IsCart, null)?.Window.Title);
        Assert.Null(StashScreen.VehicleToClose([stash, bag, cart], StashScreen.IsCart, null));
        // Sac sous le stash : ni l'un ni l'autre n'est fermé.
        Assert.Null(StashScreen.VehicleToClose([At(Stash, 120, 320), bag], StashScreen.IsInventory, bag));
        // Croix sous une autre fenêtre : pas de clic.
        Assert.Null(StashScreen.VehicleToClose([cart, goat, At(Bag, 1500, 340)], StashScreen.IsCart, cart));
    }

    [Fact]
    public void The_stash_label_is_looked_for_straight_up_first_then_on_both_sides()
    {
        Assert.Equal([(0, 60), (0, 120), (0, 180), (0, 240), (0, 30)], StashScreen.HoverPoints.Take(5));
        Assert.Contains(StashScreen.HoverPoints, p => p.Side < 0);
        Assert.Contains(StashScreen.HoverPoints, p => p.Side > 0);
        Assert.Equal(StashScreen.HoverPoints.Count, StashScreen.HoverPoints.Distinct().Count());
    }

    [Fact]
    public void The_stash_window_is_awaited_while_the_character_walks()
    {
        var t = DateTimeOffset.UnixEpoch;
        var w = new StashOpenWait(t, new ServerPosition(0, 0));
        for (var i = 1; i <= 8; i++)
        {
            Assert.True(w.Go(new ServerPosition(i, 0), t.AddSeconds(i)));
        }
        Assert.True(w.Go(new ServerPosition(8, 0), t.AddSeconds(11)));
        Assert.False(w.Go(new ServerPosition(8, 0), t.AddSeconds(12)));
        Assert.False(new StashOpenWait(t, null).Go(null, t.AddSeconds(4)));
        Assert.False(new StashOpenWait(t, new ServerPosition(0, 0)).Go(new ServerPosition(50, 0), t.AddSeconds(15)));
    }

    [Fact]
    public void Closed_vehicle_windows_setting_is_reported()
    {
        static IReadOnlyList<string> Problems(string? value) => GameSettingsNeeds.Problems(
            GameSettingsInventory.Build(n => n == GameSettingsCatalog.Prefix + "AutoOpenStoragesInRange" ? value : null, azerty: true));
        Assert.Contains(Problems("0"), p => p.Contains("Open nearby deploy storage"));
        Assert.DoesNotContain(Problems(null), p => p.Contains("Open nearby deploy storage"));
        Assert.DoesNotContain(Problems("1"), p => p.Contains("Open nearby deploy storage"));
    }

    private sealed class World : IDepositWorld
    {
        public readonly Dictionary<SourceKind, List<ItemStackInfo>> Inv = new() { [SourceKind.Sac] = [], [SourceKind.Chariot] = [], [SourceKind.Chevre] = [] };
        public readonly List<ItemStackInfo> Stored = [];
        public int GoatFarFor;
        public PlayerSnapshot? Snapshot => new() { EntityId = 7, Position = new ServerPosition(1, 0) };
        public StashSite? Stash => new(900, new ServerPosition(0, 0));
        public InventoryInfo? StashInventory => new(4, 900, 7, 0, 64, Stored.ToList());
        public IReadOnlyList<DepositSource> Sources => Inv.Where(e => e.Key != SourceKind.Chevre || GoatFarFor <= 0)
            .Select(e => new DepositSource(e.Key, new InventoryInfo((ulong)e.Key + 1, (ulong)e.Key + 500, 7, 0, 4, e.Value.ToList()))).ToList();
        public bool LoadedGoatOutOfReach => GoatFarFor-- > 0;
    }

    private sealed class Skills(World w, Func<DepositMove, SkillResult?> refuse) : IDepositSkills
    {
        public readonly List<DepositMove> Tries = [];
        public Task<SkillResult> GoToAsync(ServerPosition target, double within, CancellationToken token) => Task.FromResult(SkillResult.Ok());
        public Task<SkillResult> OpenStashAsync(StashSite site, CancellationToken token) => Task.FromResult(SkillResult.Ok());
        public Task<SkillResult> CloseAsync(CancellationToken token) => Task.FromResult(SkillResult.Ok());

        public Task<SkillResult> StoreAsync(DepositMove move, CancellationToken token)
        {
            Tries.Add(move);
            if (refuse(move) is { } no)
            {
                return Task.FromResult(no);
            }
            var pile = w.Inv[move.Source.Kind].First(s => s.ItemId == move.ItemId && s.IsCargo == move.IsCargo);
            w.Inv[move.Source.Kind].Remove(pile);
            w.Stored.Add(pile);
            return Task.FromResult(SkillResult.Ok());
        }
    }

    private static Task<SkillResult> Run(World w, Skills s, GoatDepositState? goat = null)
    {
        var clock = DateTimeOffset.UnixEpoch;
        return new DepositProcedure(w, s, new DepositPlanner(id => id == 60, id => id == 70), (d, _) => { clock += d; return Task.CompletedTask; },
            () => clock, goat: goat).RunAsync(default);
    }

    private static readonly SkillResult NoWindow = SkillResult.Failed("fenêtre pas vue", canRetry: false);

    [Fact]
    public async Task A_goat_window_that_never_shows_blocks_neither_the_bag_nor_the_night()
    {
        var w = new World();
        w.Inv[SourceKind.Chevre].AddRange([new(1, 1, false), new(2, 1, false), new(3, 1, false), new(4, 1, true)]);
        w.Inv[SourceKind.Sac].AddRange([new(60, 9, false), new(70, 1, false), new(10, 5, false)]);
        var s = new Skills(w, m => m.Source.Kind == SourceKind.Chevre ? NoWindow : null);
        var goat = new GoatDepositState();
        var first = await Run(w, s, goat);
        Assert.False(first.IsOk);
        Assert.True(first.CanRetry);
        // Un seul geste pour la chèvre, et le sac est vidé ; nourriture et outil restent.
        Assert.Equal(2, s.Tries.Count);
        Assert.Equal([60, 70], w.Inv[SourceKind.Sac].Select(x => x.ItemId));
        Assert.True((await Run(w, s, goat)).IsOk);
        Assert.Equal(4, w.Inv[SourceKind.Chevre].Count);
    }

    [Fact]
    public async Task A_goat_title_never_read_is_not_a_full_stash()
    {
        var w = new World();
        w.Inv[SourceKind.Chevre].AddRange([new(1, 1, false), new(2, 1, false), new(3, 1, false)]);
        w.Inv[SourceKind.Sac].Add(new(10, 5, false));
        var s = new Skills(w, m => m.Source.Kind == SourceKind.Chevre ? SkillResult.Failed("titre pas lu", canRetry: true) : null);
        var goat = new GoatDepositState();
        Assert.False((await Run(w, s, goat)).IsOk);
        Assert.Empty(w.Inv[SourceKind.Sac]);
        Assert.True((await Run(w, s, goat)).IsOk);
    }

    [Fact]
    public async Task A_goat_that_leaves_during_its_transfer_does_not_end_the_night()
    {
        var w = new World();
        w.Inv[SourceKind.Chevre].AddRange([new(1, 1, false), new(2, 1, false)]);
        var s = new Skills(w, m =>
        {
            w.GoatFarFor = 1000;
            return SkillResult.Ok();
        });
        var goat = new GoatDepositState();
        Assert.False((await Run(w, s, goat)).IsOk);
        Assert.Equal(1, goat.Misses);
        Assert.Single(s.Tries);
        // Partie encore pendant le deuxième dépôt, avec trois objets : pas un stash plein, le dépôt est accepté sans elle.
        w.GoatFarFor = 0;
        w.Inv[SourceKind.Chevre].Add(new(3, 1, false));
        Assert.True((await Run(w, s, goat)).IsOk);
    }

    [Fact]
    public async Task A_loaded_goat_out_of_reach_is_a_miss_then_accepted()
    {
        foreach (var bag in new[] { false, true })
        {
            var w = new World { GoatFarFor = 100000 };
            w.Inv[SourceKind.Chevre].Add(new(4, 50, true));
            if (bag)
            {
                w.Inv[SourceKind.Sac].Add(new(10, 5, false));
            }
            var s = new Skills(w, _ => null);
            var goat = new GoatDepositState();
            var first = await Run(w, s, goat);
            Assert.False(first.IsOk);
            Assert.True(first.CanRetry);
            Assert.True((await Run(w, s, goat)).IsOk);
            Assert.Equal(2, goat.Misses);
        }
    }

    [Fact]
    public async Task A_cart_that_cannot_be_emptied_is_never_accepted()
    {
        var w = new World();
        w.Inv[SourceKind.Chariot].Add(new(4, 250, true));
        w.Inv[SourceKind.Chevre].Add(new(1, 1, false));
        var s = new Skills(w, _ => NoWindow);
        var goat = new GoatDepositState();
        for (var i = 0; i < 3; i++)
        {
            Assert.False((await Run(w, s, goat)).IsOk);
        }
    }

    [Fact]
    public async Task Full_item_slots_do_not_stop_the_trunks()
    {
        var w = new World();
        w.Inv[SourceKind.Sac].AddRange([new(11, 1, false), new(12, 1, false), new(13, 1, false), new(14, 1, false), new(4, 1, true)]);
        var s = new Skills(w, m => m.IsCargo ? null : SkillResult.Failed("stash plein", canRetry: true));
        var r = await Run(w, s);
        Assert.False(r.IsOk);
        Assert.Equal([4], w.Stored.Select(x => x.ItemId));
        Assert.DoesNotContain(s.Tries, m => m.ItemId == 14);
    }

    [Fact]
    public async Task A_loaded_goat_still_walking_is_awaited()
    {
        var w = new World { GoatFarFor = 10 };
        w.Inv[SourceKind.Chevre].Add(new(4, 50, true));
        Assert.True((await Run(w, new Skills(w, _ => null))).IsOk);
        Assert.Empty(w.Inv[SourceKind.Chevre]);
    }
}
