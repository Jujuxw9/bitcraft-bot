using System.Diagnostics;
using System.Reflection;
using System.Text.Json;
using BitcraftBot.Core.Logging;
using BitcraftBot.Core.Safety;
using BitcraftBot.GameData;
using BitcraftBot.Input.Actions;
using BitcraftBot.Perception.Capture;
using BitcraftBot.Perception.Ocr;
using BitcraftBot.Perception.Screen;
using BitcraftBot.Server;
using BitcraftBot.Server.Aim;
using BitcraftBot.Server.Protocol;
using BitcraftBot.Server.World;
using Xunit;

namespace BitcraftBot.Tests;

// v0.5.0 (D-116) : le socle. Lecture du serveur sans retard, heure du serveur, barre d'action relue, écran prouvé,
// écrans appris, temps de jeu.
public class V0500Tests
{
    private const ulong Me = 7;

    private static Row Json(object o) => Row.Parse(JsonSerializer.Serialize(o), null);

    private static TableChange Insert(string table, params object[] rows) => new(table, rows.Select(Json).ToList(), []);

    // --- Retard de lecture (journaux du 08 et du 09/12 : 30 messages par seconde au plus, jusqu'à 8 min de retard) ---

    [Fact]
    public void Deux_mille_messages_avec_une_grande_zone_sont_lus_sans_retard()
    {
        var folder = Directory.CreateTempSubdirectory("bitcraft-v0500");
        var reader = new ServerReader(new SessionLog(folder.FullName, "test"), _ => null);
        var onMessage = typeof(ServerReader).GetMethod("OnMessage", BindingFlags.NonPublic | BindingFlags.Instance)!;
        void Receive(object message) => onMessage.Invoke(reader, [JsonSerializer.Serialize(message)]);
        object Table(string name, IEnumerable<object> rows, params object[] old) => new { table_name = name, updates = new[] { new { deletes = old.Select(r => JsonSerializer.Serialize(r)).ToArray(), inserts = rows.Select(r => JsonSerializer.Serialize(r)).ToArray() } } };

        Receive(new { IdentityToken = new { identity = "0xab" } });
        var first = new
        {
            InitialSubscription = new
            {
                database_update = new
                {
                    tables = new[]
                    {
                        Table("user_state", [new { identity = "0xab", entity_id = Me }]),
                        Table("mobile_entity_state", [new { entity_id = Me, location_x = 20000000, location_z = 27000000, destination_x = 20000000, destination_z = 27000000, dimension = 1 }]),
                        Table("location_state", Enumerable.Range(1000, 30000).Select(i => (object)new { entity_id = i, x = 20000 + i % 90, z = 27000 + i % 80 })),
                        Table("resource_state", Enumerable.Range(1000, 5000).Select(i => (object)new { entity_id = i, resource_id = 14 })),
                    },
                },
            },
        };
        Receive(first);
        Receive(first);
        var clock = Stopwatch.StartNew();
        for (var i = 0; i < 2000; i++)
        {
            Receive(new { TransactionUpdateLight = new { update = new { tables = new[] { Table("stamina_state", [new { entity_id = Me, stamina = i }], new { entity_id = Me, stamina = i - 1 }) } } } });
        }
        // Avant la v0.5.0 : environ 30 ms par message, soit une minute.
        Assert.True(clock.Elapsed < TimeSpan.FromSeconds(3), $"{clock.Elapsed.TotalSeconds:0.0} s pour 2 000 messages");
        Assert.Equal(1999, reader.Snapshot().Stamina);
    }

    // --- Heure du serveur ---

    private static readonly DateTimeOffset T0 = new(2026, 12, 12, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public void L_ecart_d_horloge_est_la_plus_petite_difference_et_le_reste_est_du_retard()
    {
        var clock = new ServerClock();
        // PC en avance de 1,2 s, réseau 0,1 à 0,3 s.
        clock.Observe(T0.ToUnixTimeMilliseconds(), T0.AddSeconds(1.5));
        clock.Observe(T0.AddSeconds(2).ToUnixTimeMilliseconds(), T0.AddSeconds(3.3));
        Assert.Equal(1.3, clock.Offset.TotalSeconds, 2);
        Assert.False(clock.IsLateAt(T0.AddSeconds(3.3)));
        // La file prend 10 s de retard : signalé, et l'écart d'horloge ne bouge pas.
        clock.Observe(T0.AddSeconds(10).ToUnixTimeMilliseconds(), T0.AddSeconds(21.3));
        Assert.Equal(10, clock.Lag.TotalSeconds, 2);
        Assert.True(clock.IsLateAt(T0.AddSeconds(21.3)));
        Assert.Equal(1.3, clock.Offset.TotalSeconds, 2);
        // Sans nouvelle mesure (personnage au repos), l'alerte ne dure pas.
        Assert.False(clock.IsLateAt(T0.AddSeconds(60)));
        Assert.Equal(0, (clock.ToServer(T0.AddSeconds(1.3)) - T0).TotalSeconds, 2);
    }

    [Fact]
    public void Une_heure_ancienne_ou_absurde_est_ignoree()
    {
        var clock = new ServerClock();
        clock.Observe(T0.AddHours(-2).ToUnixTimeMilliseconds(), T0);
        Assert.Equal(0, clock.Samples);
        clock.Observe(T0.ToUnixTimeMilliseconds(), T0.AddSeconds(1));
        clock.Observe(T0.AddSeconds(-5).ToUnixTimeMilliseconds(), T0.AddSeconds(2));
        Assert.Equal(1, clock.Samples);
        Assert.Equal(TimeSpan.Zero, clock.Lag);
    }

    [Fact]
    public void Les_heures_viennent_de_l_endurance_et_des_recharges_du_personnage()
    {
        // Deux formes vues en vrai : [microsecondes] et {"__timestamp_micros_since_unix_epoch__": …}.
        Assert.Equal(1795040387524, ServerStamps.Of(Insert("stamina_state", new { entity_id = Me, last_stamina_decrease_timestamp = new[] { 1795040387524669 } }), Me));
        Assert.Equal(1794599178638, ServerStamps.Of(Insert("stamina_state", new { entity_id = Me, last_stamina_decrease_timestamp = new { __timestamp_micros_since_unix_epoch__ = 1794599178638354 } }), Me));
        Assert.Null(ServerStamps.Of(Insert("stamina_state", new { entity_id = 8, last_stamina_decrease_timestamp = new[] { 1795040387524669 } }), Me));
        Assert.Equal(1795040000000, ServerStamps.Of(Insert("ability_state", new { entity_id = 1, owner_entity_id = Me, ability = new object[] { 4, 99 }, cooldown = new object[] { 1795040000000, 60.0 } }), Me));
        // Position : heure estimée par le jeu, jamais utilisée.
        Assert.Null(ServerStamps.Of(Insert("mobile_entity_state", new { entity_id = Me, timestamp = 1795040388671 }), Me));
    }

    // --- Capacités et barre d'action ---

    private const int Hewing = 100;

    private static AbilityInfo Special(int id, long start = 0, double cooldown = 60) => new((ulong)id, AbilityKind.Speciale, id, start, cooldown);

    private static AbilitySituation Harvest(IReadOnlyList<ActionBarSlot> bar, int? page) => new()
    {
        Enabled = true,
        Allowed = new HashSet<int> { Hewing },
        ActionType = "Extract",
        ActionSkill = 2,
        Bar = bar,
        Page = page,
        Buffs = [],
        Stamina = 200,
        MaxStamina = 250,
        Now = T0,
    };

    private static readonly Dictionary<int, AbilityDef> Book = new()
    {
        [Hewing] = new AbilityDef(Hewing, "Hewing Strikes", 0, 60, [1], 20, 2, "Forestry", ""),
    };

    [Fact]
    public void La_capacite_part_seulement_si_elle_est_sur_la_page_affichee()
    {
        var bar = new[] { new ActionBarSlot(1, 6, Special(Hewing)) };
        Assert.NotNull(AbilityPlanner.Decide(Harvest(bar, 1), Book).Press);
        Assert.Null(AbilityPlanner.Decide(Harvest(bar, 0), Book).Press);
        var unknown = AbilityPlanner.Decide(Harvest(bar, null), Book);
        Assert.Null(unknown.Press);
        Assert.Contains("page", unknown.Reason);
    }

    [Theory]
    [InlineData(59, false)]
    [InlineData(60, false)]
    [InlineData(61.2, false)]
    [InlineData(61.6, true)]
    public void Une_capacite_attend_la_fin_de_recharge_et_la_marge(double sinceStart, bool ready)
    {
        var bar = new[] { new ActionBarSlot(0, 6, Special(Hewing, T0.AddSeconds(-sinceStart).ToUnixTimeMilliseconds())) };
        Assert.Equal(ready, AbilityPlanner.Decide(Harvest(bar, 0), Book).Press is not null);
    }

    [Fact]
    public void Les_changements_de_la_barre_sont_vus_case_par_case()
    {
        var before = new[] { new ActionBarSlot(0, 6, Special(100)), new ActionBarSlot(0, 7, Special(200)) };
        // Une recharge qui avance n'est pas un changement de contenu.
        var after = new[] { new ActionBarSlot(0, 6, Special(100, 5)), new ActionBarSlot(0, 7, Special(300)), new ActionBarSlot(2, 0, Special(400)) };
        var changes = ActionBars.Changes(before, after);
        Assert.Equal(2, changes.Count);
        Assert.Equal((200, 300), (changes[0].Before!.Ability!.Value, changes[0].After!.Ability!.Value));
        Assert.Null(changes[1].Before);
        Assert.Equal(2, changes[1].After!.Bar);
    }

    [Fact]
    public void Un_vehicule_est_reconnu_ou_qu_il_soit_dans_la_barre()
    {
        Assert.True(ActionBars.IsVehicle(new AbilityInfo(1, AbilityKind.Deployable, 5, 0, 0)));
        Assert.True(ActionBars.IsVehicle(new AbilityInfo(1, AbilityKind.Deployer, 5, 0, 0)));
        Assert.False(ActionBars.IsVehicle(Special(Hewing)));
        Assert.False(ActionBars.IsVehicle(null));
        Assert.Equal(9, GameKeys.SlotOf(GameKeys.ActionBarKeys[9]));
        Assert.Null(GameKeys.SlotOf(GameKeys.Interact));
    }

    // --- Contrôleur d'actions ---

    private sealed class Keyboard : IInputDevice
    {
        public List<ushort> Pressed { get; } = [];
        public bool Modifier { get; set; }
        public (int X, int Y) CursorPosition() => (0, 0);
        public bool IsForeground(IntPtr window) => true;
        public void MoveTo(int x, int y) { }
        public void LeftDown() { }
        public void LeftUp() { }
        public void KeyDown(ushort scanCode) => Pressed.Add(scanCode);
        public void KeyUp(ushort scanCode) { }
        public bool ModifierHeld() => Modifier;
    }

    [Fact]
    public async Task Le_controleur_refuse_la_chevre_le_retard_et_une_touche_Maj_tenue()
    {
        var device = new Keyboard();
        string? refused = "la case 10 contient un véhicule ou une monture", blocked = null;
        var c = new ActionController(device, new ActionContext
        {
            GameWindow = () => new IntPtr(1),
            GameVisible = () => true,
            KeyRefused = k => k == GameKeys.ActionBarKeys[9] ? refused : null,
            Blocked = () => blocked,
        }, delay: (_, _) => Task.CompletedTask);

        Assert.Equal(refused, (await c.PressAsync("essai", GameKeys.ActionBarKeys[9])).Detail);
        device.Modifier = true;
        Assert.Contains("Maj", (await c.PressAsync("essai", GameKeys.W)).Detail);
        device.Modifier = false;
        blocked = "lecture du serveur en retard de 12 s";
        Assert.Equal(blocked, (await c.PressAsync("essai", GameKeys.W)).Detail);
        Assert.Empty(device.Pressed);
        blocked = null;
        Assert.True((await c.PressAsync("essai", GameKeys.W)).Done);
        Assert.Equal([GameKeys.W], device.Pressed);
    }

    // --- Personnage ---

    [Fact]
    public void En_marche_veut_dire_position_differente_de_la_destination()
    {
        static PlayerSnapshot At(int x, int destination)
        {
            var cache = new TableCache();
            cache.Apply(Insert("user_state", new { identity = "0xab", entity_id = Me }));
            cache.Apply(Insert("mobile_entity_state", new { entity_id = Me, location_x = x, location_z = 0, destination_x = destination, destination_z = 0, dimension = 1, is_walking = false }));
            return SnapshotBuilder.Build(cache, "0xab", _ => null);
        }
        Assert.True(At(1000, 4000).Walking);
        Assert.False(At(4000, 4000).Walking);
    }

    [Theory]
    [InlineData(0, "Extract")]
    [InlineData(3, null)]
    public void Une_action_annulee_par_Echap_est_finie(int result, string? expected)
    {
        var cache = new TableCache();
        var type = Array.IndexOf(PlayerActivity.ActionTypes, "Extract");
        cache.Apply(Insert("player_action_state", new { entity_id = Me, layer = new object[] { 0, 0 }, action_type = new object[] { type, 0 }, last_action_result = new object[] { result, 0 }, start_time = 1, duration = 1600 }));
        Assert.Equal(expected, PlayerActivity.CurrentAction(cache, Me)?.Type);
    }

    // --- Écran ---

    private static GateInput Seen(GameScreen screen, double age = 1, string? learned = null) =>
        new() { Reading = new ScreenReading(screen, "essai", Learned: learned), ReadingAge = TimeSpan.FromSeconds(age) };

    [Fact]
    public void Aucune_action_sans_preuve_recente_en_jeu()
    {
        Assert.Null(ScreenGate.WhyNot(Seen(GameScreen.EnJeu)));
        Assert.NotNull(ScreenGate.WhyNot(new GateInput()));
        Assert.NotNull(ScreenGate.WhyNot(Seen(GameScreen.EnJeu, age: 5)));
        foreach (var screen in Enum.GetValues<GameScreen>().Where(s => s != GameScreen.EnJeu))
        {
            Assert.NotNull(ScreenGate.WhyNot(Seen(screen)));
        }
        Assert.Contains("Boutique", ScreenGate.WhyNot(Seen(GameScreen.Appris, learned: "Boutique")));
        Assert.Equal("chat du jeu ouvert", ScreenGate.WhyNot(Seen(GameScreen.EnJeu) with { ChatOpen = true }));
        var window = new OpenWindow(WindowKind.Fenetre, new ScreenRect(1, 1, 314, 642), "INVENTORY");
        Assert.Contains("INVENTORY", ScreenGate.WhyNot(Seen(GameScreen.EnJeu) with { Windows = [window] }));
        // Grande carte : permise seulement quand le bot l'a ouverte.
        Assert.NotNull(ScreenGate.WhyNot(Seen(GameScreen.Carte)));
        Assert.Null(ScreenGate.WhyNot(Seen(GameScreen.Carte) with { MapAllowed = true }));
    }

    [Theory]
    [InlineData("KNOCKED OUT You were knocked out. GO HOME GET UP", GameScreen.Voile)]
    [InlineData("TELEPORT Are you sure you wish to teleport back? YES CANCEL", GameScreen.Confirmation)]
    [InlineData("STORE DEPLOYABLE YES CANCEL", GameScreen.Confirmation)]
    [InlineData("", GameScreen.Voile)]
    public void Le_texte_de_la_boite_dit_si_c_est_une_mort_ou_une_question(string text, GameScreen expected) =>
        Assert.Equal(expected, GameScreenClassifier.ClassifyVeiled(text, "voile").Screen);

    private static Frame Image(Func<int, int, (byte R, byte G, byte B)> color)
    {
        var pixels = new byte[1920 * 1080 * 4];
        for (var y = 0; y < 1080; y++)
        {
            for (var x = 0; x < 1920; x++)
            {
                var (r, g, b) = color(x, y);
                var i = (y * 1920 + x) * 4;
                (pixels[i], pixels[i + 1], pixels[i + 2]) = (b, g, r);
            }
        }
        return new Frame { Pixels = pixels, Width = 1920, Height = 1080, CapturedAt = DateTime.Now, Source = new ScreenRect(0, 0, 1920, 1080) };
    }

    // Fenêtre du thème sombre : fond #2E2B3B, cadre de 4 px à 4 px des bords.
    private static Frame WithWindow(int left, int width, (byte, byte, byte) line) => Image((x, y) =>
    {
        if (y is < 200 or >= 600 || x < left || x >= left + width)
        {
            return (70, 140, 60);
        }
        var from = x - left;
        return from is >= 4 and < 8 || from >= width - 8 && from < width - 4 ? line : ((byte)0x2E, (byte)0x2B, (byte)0x3B);
    });

    [Fact]
    public void Une_fenetre_est_reconnue_par_son_cadre()
    {
        var active = Assert.Single(WindowFrames.Detect(WithWindow(11, 314, WindowFrames.Yellow)));
        Assert.Equal((11, 314, true, true), (active.Area.X, active.Area.Width, active.Active, active.SizeMatches));
        Assert.Equal(319, WindowFrames.CloseButton(active).X);
        Assert.False(Assert.Single(WindowFrames.Detect(WithWindow(500, 908, WindowFrames.Grey))).Active);
        // Fenêtre qui sort de l'écran : une seule ligne visible, elle bloque quand même.
        Assert.False(Assert.Single(WindowFrames.Detect(WithWindow(1700, 368, WindowFrames.Grey))).SizeMatches);
        Assert.Empty(WindowFrames.Detect(Image((_, _) => (70, 140, 60))));
    }

    [Fact]
    public void Un_ecran_tout_blanc_ou_tout_noir_n_est_pas_une_page_de_barre()
    {
        Assert.Null(HudMarks.ActionBarPage(Image((_, _) => (255, 255, 255))));
        Assert.Null(HudMarks.ActionBarPage(Image((_, _) => (0, 0, 0))));
        Assert.Equal(HudSight.Absent, HudMarks.Read(Image((_, _) => (0, 0, 0))).State);
    }

    // Captures locales de Julien (jamais dans Git) : contrôle complet sur son PC, sauté ailleurs.
    [Fact]
    public async Task Les_captures_gardees_sont_bien_reconnues()
    {
        var folder = Path.Combine(HudReaderReferenceTests.FindRepoRoot(), "images", "analyse");
        (string File, GameScreen Screen, int? Page)[] known =
        [
            ("20261129_analyse_ecran-inconnu_115447.png", GameScreen.EnJeu, 0),
            ("20261123_analyse_ecran-inconnu_190804.png", GameScreen.EnJeu, 0),
            ("20261125_analyse_ecran-inconnu_235155.png", GameScreen.Voile, null),
            ("20261209_analyse_ecran-inconnu_201413.png", GameScreen.Voile, null),
            ("20261208_analyse_ecran-inconnu_193120.png", GameScreen.Confirmation, null),
            ("20261206_analyse_ecran-inconnu_141531.png", GameScreen.Confirmation, null),
            ("20261206_analyse_ecran-inconnu_131258.png", GameScreen.Carte, null),
            ("20261211_analyse_ecran-inconnu_225048.png", GameScreen.Construction, null),
            ("20261205_analyse_ecran-inconnu_142026.png", GameScreen.Couvert, null),
            ("20261128_analyse_ecran-inconnu_161147.png", GameScreen.InterfaceCachee, null),
            ("20261125_analyse_ecran-inconnu_234603.png", GameScreen.Inconnu, null),
        ];
        if (OcrReader.TryCreate() is not { } ocr)
        {
            return;
        }
        var classifier = new GameScreenClassifier(ocr);
        foreach (var (file, screen, page) in known.Where(k => File.Exists(Path.Combine(folder, k.File))))
        {
            var frame = await FrameLoader.LoadAsync(Path.Combine(folder, file));
            var reading = await classifier.ClassifyAsync(frame);
            Assert.True(screen == reading.Screen, $"{file} : {reading.Screen} ({reading.Evidence})");
            Assert.Equal(page, HudMarks.ActionBarPage(frame));
        }
    }

    // --- Écrans appris ---

    private static byte[] Print(int seed, int fixedCells)
    {
        var random = new Random(seed);
        var print = new byte[ScreenCatalog.Columns * ScreenCatalog.Rows * 3];
        random.NextBytes(print);
        for (var i = 0; i < fixedCells * 3; i++)
        {
            print[i] = (byte)(i % 97);
        }
        return print;
    }

    [Fact]
    public void Le_bot_apprend_un_ecran_classe_par_Julien()
    {
        var catalog = new ScreenCatalog();
        Assert.Null(catalog.Recognize(Print(1, 0)));
        catalog.Learn("Boutique", Print(1, 0), DateTime.Now);
        Assert.Equal("Boutique", catalog.Recognize(Print(1, 0))?.Category);
        Assert.Null(catalog.Recognize(Print(2, 0)));
        // Trois exemples avec la même interface et un paysage différent : une quatrième vue est reconnue.
        foreach (var seed in new[] { 10, 11, 12 })
        {
            catalog.Learn("Construction", Print(seed, 200), DateTime.Now);
        }
        Assert.Equal("Construction", catalog.Recognize(Print(13, 200))?.Category);
        Assert.Null(catalog.Recognize(Print(14, 0)));

        var path = Path.Combine(Directory.CreateTempSubdirectory("bitcraft-v0500").FullName, "ecrans", "appris.json");
        catalog.Save(path);
        var again = ScreenCatalog.Load(path);
        Assert.Equal(4, again.Count);
        Assert.Equal("Construction", again.Recognize(Print(15, 200))?.Category);
    }

    // --- Temps de jeu ---

    private static DateTimeOffset Local(int day, int hour, int minute = 0) => new(new DateTime(2026, 12, day, hour, minute, 0, DateTimeKind.Local));

    [Fact]
    public void Le_temps_du_jour_compte_Julien_et_le_bot_et_change_a_6_h()
    {
        var online = new OnlineTime();
        online.Update(Local(12, 20), true, Local(12, 19).ToUnixTimeSeconds(), 1000);
        Assert.Equal(TimeSpan.FromHours(1), online.Today(Local(12, 20)));
        // Session finie à 21 h : le total du serveur monte de 2 h, rien n'est compté deux fois.
        online.Update(Local(12, 21), true, Local(12, 19).ToUnixTimeSeconds(), 1000);
        online.Update(Local(12, 21, 1), false, Local(12, 19).ToUnixTimeSeconds(), 1000 + 7200);
        Assert.Equal(TimeSpan.FromHours(2), online.Today(Local(12, 21, 1)));
        // 3 h jouées sans le bot, puis une nouvelle session.
        online.Update(Local(13, 2), true, Local(13, 1).ToUnixTimeSeconds(), 1000 + 7200 + 10800);
        Assert.Equal(TimeSpan.FromHours(6), online.Today(Local(13, 2)));
        Assert.False(online.DayIsOver(Local(13, 2)));
        online.Update(Local(13, 4), true, Local(13, 1).ToUnixTimeSeconds(), 1000 + 7200 + 10800);
        Assert.True(online.DayIsOver(Local(13, 4)));
        // Après 6 h : nouvelle journée ; seul ce qui suit 6 h compte.
        online.Update(Local(13, 7), true, Local(13, 1).ToUnixTimeSeconds(), 1000 + 7200 + 10800);
        Assert.Equal(TimeSpan.FromHours(1), online.Today(Local(13, 7)));
        Assert.Equal(TimeSpan.FromHours(11), online.Last28Days(Local(13, 7)));
    }

    private sealed class Clock : BitcraftBot.Core.Time.IClock
    {
        public DateTime Now { get; set; } = new(2026, 12, 12, 12, 0, 0);
    }

    [Theory]
    [InlineData(false, 90, 480)]
    [InlineData(true, 90, 90)]
    [InlineData(true, 500, 480)]
    public void Une_session_s_arrete_a_8_h_au_plus(bool enabled, int minutes, int expected)
    {
        var clock = new Clock();
        var safety = new SafetyMonitor(new SafetyOptions { MaxDurationEnabled = enabled, MaxDuration = TimeSpan.FromMinutes(minutes) }, clock);
        safety.Start();
        clock.Now = clock.Now.AddMinutes(expected - 1);
        safety.Tick();
        Assert.True(safety.IsRunning);
        clock.Now = clock.Now.AddMinutes(1);
        safety.Tick();
        Assert.Equal(StopReason.DureeMaximale, safety.LastStopReason);
    }

    [Fact]
    public void Le_temps_du_jour_survit_a_un_redemarrage()
    {
        var path = Path.Combine(Directory.CreateTempSubdirectory("bitcraft-v0500").FullName, "temps.json");
        var online = new OnlineTime();
        online.Update(Local(12, 20), true, Local(12, 19).ToUnixTimeSeconds(), 1000);
        online.Save(path);
        var again = OnlineTime.Load(path);
        again.Update(Local(12, 21), true, Local(12, 19).ToUnixTimeSeconds(), 1000);
        Assert.Equal(TimeSpan.FromHours(2), again.Today(Local(12, 21)));
        Assert.Equal("2 h 00", OnlineTime.French(again.Today(Local(12, 21))));
    }
}

// v0.5.0, étape 2 : visée calculée. Valeurs de référence : fiche 4 de technique/client-profond (contrôlées sur captures).
public class V0500SightTests
{
    private static readonly GameCamera North = new(new WorldPoint(0, 24, 0), 0);

    [Theory]
    [InlineData(0, 0, 0, 960, 625)]
    [InlineData(0, 11.5, 0, 960, 525)]
    [InlineData(0, 17.3, 8, 960, 387)]
    [InlineData(0, 34.6, 0, 960, 395)]
    [InlineData(11.5, 0, 0, 1152, 625)]
    public void Reperes_apres_W_sur_sol_plat(double right, double ahead, double up, double x, double y)
    {
        var p = North.Project(new WorldPoint(right, 24 + up, ahead), 1920, 1080)!.Value;
        Assert.InRange(p.X, x - 1.5, x + 1.5);
        Assert.InRange(p.Y, y - 1.5, y + 1.5);
    }

    private static TerrainChunk Flat(int east, int north, short ground) => new(TerrainChunk.IndexOf(east / 32, north / 32), east / 32, north / 32, 1,
        new uint[1024], new uint[1024], [.. Enumerable.Repeat(ground, 1024)], new short[1024]);

    [Fact]
    public void Exemple_chiffre_du_chene_mur()
    {
        // Personnage en (20400 ; 28149), cap 20°, sol 24 ; chêne mûr en (20402 ; 28152), direction 4, sol 25 → pixel (1075, 353).
        var me = new ServerPosition(20400, 28149);
        var (x, z) = WorldGeometry.OfMoving(me);
        var oak = new NearbyResource(1, 21, "Mature Oak Tree", 1, "Tree", new ServerPosition(20402, 28152), 3) { Direction12 = 4 };
        var cell = WorldGeometry.CellOfFixed(oak.Position);
        var points = TreeSight.Locate(new GameCamera(new WorldPoint(x, 24, z), 20), new GroundMap([Flat(cell.East, cell.North, 25)]), [oak], 1920, 1080, (_, _) => false);
        var p = Assert.Single(points);
        Assert.True(p.CanAim);
        Assert.InRange(p.X, 1073, 1077);
        Assert.InRange(p.Y, 351, 355);
        Assert.InRange(p.HalfWidth, 80, 110);
    }

    [Fact]
    public void Un_arbre_derriere_un_autre_est_signale()
    {
        NearbyResource Tree(ulong id, int z) => new(id, 14, "Young Oak Tree", 1, "Tree", new ServerPosition(300, z), z - 300) { Direction12 = null };
        var (x, z0) = WorldGeometry.OfMoving(new ServerPosition(300, 300));
        var ground = new GroundMap([Flat(100, 100, 24)]);
        var points = TreeSight.Locate(new GameCamera(new WorldPoint(x, 24, z0), 0), ground, [Tree(1, 304), Tree(2, 310)], 1920, 1080, (_, _) => false);
        Assert.True(points[0].CanAim);
        Assert.Contains("caché", points[1].Reason);
    }

    [Fact]
    public void Grande_case_d_une_ressource()
    {
        // Exemple de la fiche 10 : x = 100, z = 101 → E 34, N 34 (le HUD affiche 33, 33).
        Assert.Equal(new LargeCell(34, 34), WorldGeometry.CellOfFixed(new ServerPosition(100, 101)));
        // Au centre d'une grande case, les deux formules donnent la même.
        Assert.Equal(WorldGeometry.CellOfFixed(new ServerPosition(300, 300)), WorldGeometry.CellOfMoving(new ServerPosition(300, 300)));
    }

    [Fact]
    public void Le_cap_suit_la_marche_puis_l_arbre_frappe()
    {
        var heading = new HeadingTracker();
        heading.Update(new PlayerSnapshot { Position = new ServerPosition(300, 300), Destination = new ServerPosition(303, 300) });
        Assert.Equal(90, heading.Heading!.Value, 3);
        // Arrêt : le cap reste.
        heading.Update(new PlayerSnapshot { Position = new ServerPosition(303, 300), Destination = new ServerPosition(303, 300) });
        Assert.Equal(90, heading.Heading!.Value, 3);
        var tree = new NearbyResource(5, 14, "Young Oak Tree", 1, "Tree", new ServerPosition(303, 304), 4);
        heading.Update(new PlayerSnapshot
        {
            Position = new ServerPosition(303, 300),
            Destination = new ServerPosition(303, 300),
            Resources = [tree],
            Action = new ActionInfo("Extract", 1, 1600, 5, null),
        });
        // v0.5.1 : le jeu arrête de tourner à 0,1 radian de l'arbre, du côté d'où vient le personnage.
        Assert.Equal(5.73, heading.Heading!.Value, 2);
        heading.Update(new PlayerSnapshot { Position = new ServerPosition(303, 300), Destination = new ServerPosition(303, 300), Action = new ActionInfo("Craft", 2, 1600, null, 1) });
        Assert.Null(heading.Heading);
    }
}
