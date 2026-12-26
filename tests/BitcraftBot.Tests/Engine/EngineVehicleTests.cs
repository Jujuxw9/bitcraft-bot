using System.Text.Json;
using BitcraftBot.Core.Logging;
using BitcraftBot.Engine;
using BitcraftBot.Server.Protocol;
using BitcraftBot.Server.World;

namespace BitcraftBot.Tests.EngineTests;

// v0.5.11 : module chariot et chèvre (Deployables, VehicleRule, VehicleKeeper).
public sealed class EngineVehicleTests
{
    private const ulong Me = 7;
    private const ulong CartId = 500;
    private const ulong GoatId = 600;

    private static Row Json(object o) => Row.Parse(JsonSerializer.Serialize(o), null);

    private static ServerPosition P(double eastCases, double northCases = 0) => new(eastCases * 3, northCases * 3);

    private static CartInfo Cargo(ulong id, params (int? Item, int Qty)[] slots) =>
        new(id, default, false, slots.Count(s => s.Item is not null), slots.Length, slots.Count(s => s.Qty < 250))
        {
            Slots = slots.Select(s => new CargoSlot(s.Item, s.Qty, 250)).ToList(),
            ProvenEmpty = slots.All(s => s.Item is null),
        };

    private static VehicleInfo Cart(bool deployed = true, ServerPosition? at = null, bool held = false, CartInfo? cargo = null) =>
        new(CartId, 3, "", VehicleKind.Cart, deployed, deployed ? at ?? P(0) : null, held, false) { Cargo = cargo };

    private static VehicleInfo Goat(bool deployed = true, ServerPosition? at = null, bool? auto = true, CartInfo? cargo = null) =>
        new(GoatId, 9, "", VehicleKind.Goat, deployed, deployed ? at ?? P(1) : null, false, auto) { Cargo = cargo };

    [Theory]
    [InlineData(1, "", null, VehicleKind.Unknown)]
    [InlineData(1, "Cart (I)", null, VehicleKind.Cart)]
    [InlineData(1, "Ma chèvre", null, VehicleKind.Goat)]
    [InlineData(1, "", true, VehicleKind.Goat)]
    [InlineData(42, "", true, VehicleKind.Cart)]
    public void ClassifyUsesModelThenNameThenFollow(int desc, string nick, bool? auto, VehicleKind expected)
    {
        Assert.Equal(expected, Deployables.Classify(desc, nick, auto, cartModels: new HashSet<int> { 42 }));
    }

    [Fact]
    public void ReadSeesDeployedCartStoredGoatAndSetting()
    {
        var cache = new TableCache();
        cache.Apply(new TableChange("deployable_state_v2",
        [
            Json(new { entity_id = CartId, owner_id = Me, claim_entity_id = 0, direction = 0, deployable_description_id = 3, nickname = "", hidden = false, appearance_override_id = 0 }),
            Json(new { entity_id = 900, owner_id = 8, claim_entity_id = 0, direction = 0, deployable_description_id = 3, nickname = "", hidden = false, appearance_override_id = 0 }),
        ], []));
        cache.Apply(new TableChange("deployable_collectible_state",
        [
            Json(new { deployable_entity_id = CartId, owner_entity_id = Me, collectible_id = 1, deployable_desc_id = 3, location = (object?)null, auto_follow = false }),
            Json(new { deployable_entity_id = GoatId, owner_entity_id = Me, collectible_id = 2, deployable_desc_id = 9, location = (object?)null, auto_follow = true }),
        ], []));
        cache.Apply(new TableChange("mobile_entity_state",
        [
            Json(new { entity_id = CartId, location_x = 30000, location_z = 3000 }),
        ], []));
        var pockets = new object[] { new object[] { 6000 * 250, new { some = new object[] { 101, 12, new { Cargo = Array.Empty<int>() }, null! } }, false } };
        cache.Apply(new TableChange("inventory_state",
        [
            Json(new { entity_id = 1, pockets, inventory_index = 0, cargo_index = 0, owner_entity_id = CartId, player_owner_entity_id = 0 }),
        ], []));
        cache.Apply(new TableChange("player_settings_state",
        [
            Json(new { entity_id = Me, fill_player_inventory = true, fill_deployable_inventory_first = false }),
        ], []));

        var all = Deployables.Read(cache, Me, mountedOn: CartId);
        Assert.Equal(2, all.Count);
        var cart = Assert.Single(all, v => v.Kind == VehicleKind.Cart);
        Assert.True(cart.Deployed);
        Assert.True(cart.Held);
        Assert.Equal(30.0, cart.Position!.Value.X, 3);
        Assert.NotNull(cart.Cargo);
        var goat = Assert.Single(all, v => v.Kind == VehicleKind.Goat);
        Assert.False(goat.Deployed);
        Assert.False(Deployables.FillDeployableFirst(cache, Me));
        Assert.All(Deployables.Queries(Me), q => Assert.StartsWith("SELECT", q, StringComparison.Ordinal));
    }

    // Serveur : un chariot rangé garde sa ligne deployable_state_v2 (hidden = false) mais perd mobile_entity_state.
    [Fact]
    public void StoredCartKeepsItsDeployableRowButIsNotOut()
    {
        var cache = new TableCache();
        cache.Apply(new TableChange("deployable_state_v2",
        [
            Json(new { entity_id = CartId, owner_id = Me, claim_entity_id = 0, direction = 0, deployable_description_id = 3, nickname = "Julien's Wooden Cart", hidden = false, appearance_override_id = 0 }),
        ], []));
        cache.Apply(new TableChange("deployable_collectible_state",
        [
            Json(new { deployable_entity_id = CartId, owner_entity_id = Me, collectible_id = 1, deployable_desc_id = 3, location = (object?)null, auto_follow = false }),
        ], []));
        var cart = Assert.Single(Deployables.Read(cache, Me, mountedOn: null));
        Assert.Equal(VehicleKind.Cart, cart.Kind);
        Assert.False(cart.Deployed);
        Assert.Null(cart.Position);
    }

    [Fact]
    public void LonelyUnknownCargoDeployableIsTheCart()
    {
        var cache = new TableCache();
        cache.Apply(new TableChange("deployable_state_v2",
        [
            Json(new { entity_id = CartId, owner_id = Me, claim_entity_id = 0, direction = 0, deployable_description_id = 3, nickname = "", hidden = false, appearance_override_id = 0 }),
        ], []));
        cache.Apply(new TableChange("mobile_entity_state",
        [
            Json(new { entity_id = CartId, location_x = 30000, location_z = 3000 }),
        ], []));
        var pockets = new object[] { new object[] { 6000 * 250, null!, false } };
        cache.Apply(new TableChange("inventory_state",
        [
            Json(new { entity_id = 1, pockets, inventory_index = 0, cargo_index = 0, owner_entity_id = CartId, player_owner_entity_id = 0 }),
        ], []));
        Assert.Equal(VehicleKind.Cart, Assert.Single(Deployables.Read(cache, Me, null)).Kind);
    }

    [Fact]
    public void LoadIsFullOnOverflowOrWhenVehiclesFullAndBagFillsFirst()
    {
        var learned = new HashSet<int> { 101 };
        var full = Cart(cargo: Cargo(CartId, (101, 250), (101, 250)));
        var room = Cart(cargo: Cargo(CartId, (101, 250), (null, 0)));
        var goatFull = Goat(cargo: Cargo(GoatId, (101, 250)));
        Assert.True(VehicleRule.Load([room], learned, overflowSeen: true, fillVehicleFirst: null).Full);
        Assert.False(VehicleRule.Load([room, goatFull], learned, false, false).Full);
        Assert.True(VehicleRule.Load([full, goatFull], learned, false, false).Full);
        // Réglage « véhicule d'abord » allumé : le sac peut encore prendre.
        Assert.False(VehicleRule.Load([full, goatFull], learned, false, true).Full);
        Assert.True(VehicleRule.Load([full, goatFull], learned, false, true, inventoryFullSeen: true).Full);
        // Chèvre rangée : elle ne compte pas.
        Assert.True(VehicleRule.Load([full, Goat(deployed: false)], learned, false, false).Full);
    }

    // Monde et touches factices : chaque touche change l'état lu après un délai, comme le serveur.
    private sealed class Rig : IVehicleView, IVehicleSkills
    {
        public FakeClock Clock { get; } = new();
        public List<VehicleInfo> List { get; set; } = [];
        public ServerPosition? Position { get; set; } = P(0);
        public List<string> Keys { get; } = [];
        public List<string> Logs { get; } = [];
        public bool CartKeyWorks { get; set; } = true;
        public bool WalkWorks { get; set; } = true;

        // Végétation absente du relief (cercle, en petites cases) : une marche droite qui la traverse s'arrête juste avant.
        public (ServerPosition Centre, double Radius)? Hidden { get; set; }
        public int Bumps { get; private set; }
        // Marches qui ratent sans raison (clic au sol perdu), avant les autres.
        public int LostWalks { get; set; }

        // La chèvre compte-t-elle pour Maj+B (capacité > 0 dans le jeu) ?
        public bool GoatBoards { get; set; } = true;

        public bool UseGoat { get; set; } = true;

        // Ce qui change pendant l'attente du geste (jusqu'à 60 s dans la fenêtre), avant le dernier contrôle.
        public Action<Rig>? WhileWaiting { get; set; }

        private SkillResult? Refused(Func<string?> whyNot)
        {
            WhileWaiting?.Invoke(this);
            WhileWaiting = null;
            return whyNot() is { } why ? SkillResult.Failed($"pas envoyé, {why}", canRetry: true) : null;
        }

        // Chèvre qui suit pendant les marches (null : immobile).
        public double? GoatTrail { get; set; }
        public bool GoatFollowsAfterDeploy { get; set; } = true;

        public IReadOnlyList<VehicleInfo> Vehicles => List.ToList();

        public bool? FillVehicleFirst => false;

        public bool Mounting { get; set; } = true;

        public bool MountingReadable => Mounting;

        public VehicleKeeper Keeper(bool requireGoat = false) => new(this, this, () => Position,
            (d, t) => { t.ThrowIfCancellationRequested(); Clock.Advance(d); return Task.CompletedTask; },
            () => Clock.Now, (_, m) => Logs.Add(m)) { RequireGoat = requireGoat, UseGoat = () => UseGoat };

        private void Later(Action act) => Clock.At(TimeSpan.FromSeconds(1), act);

        private void Replace(VehicleKind kind, Func<VehicleInfo, VehicleInfo> change)
        {
            var i = List.FindIndex(v => v.Kind == kind);
            if (i >= 0)
            {
                List[i] = change(List[i]);
            }
        }

        public Task<SkillResult> DeployCartAsync(Func<string?> whyNot, CancellationToken token)
        {
            if (Refused(whyNot) is { } no)
            {
                return Task.FromResult(no);
            }
            Keys.Add("Maj+V");
            DeployTries++;
            if (DeployTries > DeployMisses)
            {
                Later(() => Replace(VehicleKind.Cart, c => c with { Deployed = true, Position = Position }));
            }
            return Task.FromResult(CartIsDefault ? SkillResult.Ok() : SkillResult.Failed("véhicule par défaut", canRetry: false));
        }

        // Places refusées par le serveur (case encombrée) avant que le chariot sorte.
        public int DeployMisses { get; set; }
        public int DeployTries { get; private set; }
        public bool CartIsDefault { get; set; } = true;

        // Pour ranger, le jeu fait marcher le personnage vers le chariot : il peut finir sur la case de la chèvre.
        public bool StoreWalksOntoGoat { get; set; }

        // Retard de lecture du serveur après la touche qui range le chariot.
        public TimeSpan StoreDelay { get; set; } = TimeSpan.FromSeconds(1);

        public Task<SkillResult> StoreCartAsync(Func<string?> whyNot, CancellationToken token)
        {
            if (Refused(whyNot) is { } no)
            {
                return Task.FromResult(no);
            }
            if (!CartIsDefault)
            {
                return Task.FromResult(SkillResult.Failed("véhicule par défaut", canRetry: false));
            }
            Keys.Add("Maj+V (ranger)");
            if (StoreWalksOntoGoat)
            {
                Position = List.First(v => v.Kind == VehicleKind.Goat).Position;
            }
            Clock.At(StoreDelay, () => Replace(VehicleKind.Cart, c => c with { Deployed = false, Position = null }));
            return Task.FromResult(SkillResult.Ok());
        }

        public Task<SkillResult> DeployGoatAsync(CancellationToken token)
        {
            Keys.Add("0");
            Later(() => Replace(VehicleKind.Goat, g => g with { Deployed = true, Position = GoatFollowsAfterDeploy ? Position : P(50) }));
            return Task.FromResult(SkillResult.Ok());
        }

        public Task<SkillResult> StoreGoatAsync(Func<string?> whyNot, CancellationToken token)
        {
            if (Refused(whyNot) is { } no)
            {
                return Task.FromResult(no);
            }
            Keys.Add("0 (ranger)");
            Later(() => Replace(VehicleKind.Goat, g => g with { Deployed = false, Position = null, Held = false }));
            return Task.FromResult(SkillResult.Ok());
        }

        public Task<SkillResult> ToggleCartAsync(Func<string?> whyNot, CancellationToken token)
        {
            if (Refused(whyNot) is { } no)
            {
                return Task.FromResult(no);
            }
            Keys.Add("Maj+B");
            // Comme le client : Maj+B monte le véhicule à soi le plus proche (si la chèvre compte) ; monté : Maj+B en descend.
            var goat = List.FirstOrDefault(v => v.Kind == VehicleKind.Goat);
            var cartNow = List.FirstOrDefault(v => v.Kind == VehicleKind.Cart);
            if (GoatBoards && goat is { Deployed: true } && (goat.Held || cartNow is not { Held: true } && goat.Position is { } gp && Position is { } me
                && cartNow?.Position is { } cp && gp.DistanceTo(me) < cp.DistanceTo(me)))
            {
                Later(() => Replace(VehicleKind.Goat, g => g with { Held = !g.Held }));
            }
            else if (CartKeyWorks)
            {
                Later(() => Replace(VehicleKind.Cart, c => c with { Held = !c.Held }));
            }
            return Task.FromResult(SkillResult.Ok());
        }

        public Task<SkillResult> WalkToAsync(ServerPosition target, CancellationToken token)
        {
            Keys.Add($"marche {target.ScreenText}");
            if (LostWalks > 0)
            {
                // Clic au sol perdu : le personnage ne bouge pas.
                LostWalks--;
                return Task.FromResult(SkillResult.Failed("clic au sol perdu", canRetry: true));
            }
            if (!WalkWorks)
            {
                return Task.FromResult(SkillResult.Failed("trop près de son icône", canRetry: true));
            }
            var from = Position ?? target;
            if (Hidden is { } h && Crosses(from, target, h.Centre, h.Radius) is { } stop)
            {
                Bumps++;
                Position = stop;
                return Task.FromResult(SkillResult.Failed("bloqué contre un obstacle", canRetry: true));
            }
            Position = target;
            // La chèvre qui suit s'arrête à GoatTrail cases de l'écran derrière le personnage (sens de la marche).
            if (GoatTrail is { } trail && List.Any(v => v.Kind == VehicleKind.Goat && v.Deployed))
            {
                var dx = target.X - from.X;
                var dz = target.Z - from.Z;
                var l = Math.Sqrt(dx * dx + dz * dz);
                var (ux, uz) = l < 0.01 ? (1.0, 0.0) : (dx / l, dz / l);
                Replace(VehicleKind.Goat, g => g with { Position = new ServerPosition(target.X - ux * trail * 3, target.Z - uz * trail * 3) });
            }
            var cart = List.FirstOrDefault(v => v.Kind == VehicleKind.Cart);
            if (cart is { Held: true })
            {
                Replace(VehicleKind.Cart, c => c with { Position = target });
            }
            return Task.FromResult(SkillResult.Ok());
        }
    }

    [Fact]
    public async Task StoredCartAndGoatAreDeployedAndProven()
    {
        var rig = new Rig { List = [Cart(deployed: false), Goat(deployed: false)] };
        var r = await rig.Keeper().EnsureVehiclesOutAsync(CancellationToken.None);
        Assert.True(r.IsOk, r.Reason);
        // Chèvre d'abord (impossible une fois monté), quelques pas pour s'en écarter, puis chariot sorti aux pieds et pris.
        Assert.Equal(["0", "marche N 0, E 2", "Maj+V", "Maj+B"], rig.Keys);
        Assert.True(rig.List[0].Held);
    }

    [Fact]
    public async Task ReadyVehiclesNeedNoKey()
    {
        var rig = new Rig { List = [Cart(held: true, cargo: LoadedCart), Goat(at: P(1), cargo: LoadedGoat)] };
        Assert.True((await rig.Keeper().EnsureVehiclesOutAsync(CancellationToken.None)).IsOk);
        Assert.Empty(rig.Keys);
    }

    // Sans la chèvre : comme avant, chariot lâché près des arbres.
    [Fact]
    public async Task HeldCartIsDroppedAtTheTreeWithoutTheGoat()
    {
        var rig = new Rig { List = [Cart(held: true), Goat(deployed: false)], UseGoat = false };
        Assert.True((await rig.Keeper().EnsureVehiclesOutAsync(CancellationToken.None)).IsOk);
        Assert.Equal(["Maj+B"], rig.Keys);
        Assert.False(rig.List[0].Held);
    }

    [Fact]
    public async Task FarCartIsFetchedAndDroppedBackHereWithoutTheGoat()
    {
        var rig = new Rig { List = [Cart(at: P(20)), Goat(deployed: false)], UseGoat = false };
        var r = await rig.Keeper().EnsureVehiclesOutAsync(CancellationToken.None);
        Assert.True(r.IsOk, r.Reason);
        // v0.5.21 : marche à côté du chariot, jamais sur sa case.
        Assert.Equal(["marche N 0, E 19", "Maj+B", "marche N 0, E 0", "Maj+B"], rig.Keys);
        Assert.True(VehicleRule.IsNear(rig.List[0], rig.Position, VehicleRule.CartNear));
    }

    // Avec la chèvre : ramené, et gardé en main (Julien, 23/12).
    [Fact]
    public async Task FarCartIsFetchedAndKeptInHandWithTheGoat()
    {
        var rig = new Rig { List = [Cart(at: P(20)), Goat(at: P(0))] };
        var r = await rig.Keeper().EnsureVehiclesOutAsync(CancellationToken.None);
        Assert.True(r.IsOk, r.Reason);
        Assert.Equal(["marche N 0, E 20", "Maj+B", "marche N 0, E 0"], rig.Keys);
        Assert.True(rig.List[0].Held);
    }

    // Essai du 27/12 (v0.5.33) : le pas pour s'écarter de la chèvre ratait et le chariot sortait sur la même case qu'elle ; il était rangé,
    // ressorti, puis la chèvre rangée. Maintenant : autre direction, et le chariot ne sort qu'une fois écarté.
    [Theory]
    [InlineData(1)]
    [InlineData(3)]
    public async Task CartComesOutOnlyOnceClearOfTheGoat(int lost)
    {
        var rig = new Rig { List = [Cart(deployed: false, cargo: EmptyCart), Goat(deployed: false, cargo: EmptyGoat)], GoatTrail = 0.67, LostWalks = lost };
        var r = await rig.Keeper().EnsureVehiclesOutAsync(CancellationToken.None);
        Assert.True(r.IsOk, r.Reason);
        Assert.Equal(["0", "Maj+V", "Maj+B"], rig.Keys.Where(k => !k.StartsWith("marche", StringComparison.Ordinal)));
        var walks = rig.Keys.Where(k => k.StartsWith("marche", StringComparison.Ordinal)).ToList();
        Assert.Equal(lost + 1, walks.Count);
        Assert.Equal(walks.Count, walks.Distinct().Count()); // jamais deux fois le même pas
        Assert.True(rig.List[0].Held);
        Assert.True(rig.List[1].Deployed);
    }

    // Aucun pas possible : la chèvre est rangée AVANT de sortir le chariot, une touche chacun, et elle ressort une demi-heure après.
    [Fact]
    public async Task NoStepAtAllStoresTheGoatBeforeTheCart()
    {
        var rig = new Rig { List = [Cart(deployed: false, cargo: EmptyCart), Goat(deployed: false, cargo: EmptyGoat)], GoatTrail = 0.67, WalkWorks = false };
        var keeper = rig.Keeper();
        var r = await keeper.EnsureVehiclesOutAsync(CancellationToken.None);
        Assert.True(r.IsOk, r.Reason);
        Assert.Equal(["0", "0 (ranger)", "Maj+V", "Maj+B"], rig.Keys.Where(k => !k.StartsWith("marche", StringComparison.Ordinal)));
        Assert.True(rig.List[0].Held);
        rig.WalkWorks = true;
        rig.Clock.Advance(VehicleKeeper.LoadedRetry);
        Assert.True((await keeper.EnsureVehiclesOutAsync(CancellationToken.None)).IsOk);
        Assert.True(rig.List[0].Held);
        Assert.True(rig.List[1].Deployed);
    }

    // Chariot vide à côté, chèvre plus proche : marcher de l'autre côté de lui suffit, il n'est ni rangé ni ressorti.
    [Fact]
    public async Task EmptyCartNearbyIsTakenByWalkingToIt()
    {
        var rig = new Rig { List = [Cart(at: P(1), cargo: EmptyCart), Goat(at: P(-0.6), cargo: EmptyGoat)], GoatTrail = 0.67 };
        Assert.True((await rig.Keeper().EnsureVehiclesOutAsync(CancellationToken.None)).IsOk);
        Assert.Equal(["marche N 0, E 1", "Maj+B"], rig.Keys);
        Assert.True(rig.List[1].Deployed);
    }

    // Relecture : ranger le chariot a ramené le personnage sur la chèvre ; il s'écarte de nouveau avant de le ressortir.
    [Fact]
    public async Task StoringTheCartOntoTheGoatMeansAnotherStep()
    {
        var rig = new Rig { List = [Cart(at: P(1), cargo: EmptyCart), Goat(at: P(-0.6), cargo: EmptyGoat)], GoatTrail = 0.67, LostWalks = 1, StoreWalksOntoGoat = true };
        Assert.True((await rig.Keeper().TakeCartAsync(CancellationToken.None)).IsOk);
        var keys = rig.Keys.Select(k => k.StartsWith("marche", StringComparison.Ordinal) ? "marche" : k);
        Assert.Equal(["marche", "Maj+V (ranger)", "marche", "Maj+V", "Maj+B"], keys);
        Assert.True(rig.List[1].Deployed);
    }

    // Cette marche ratée : il est rangé, ressorti aux pieds, puis pris ; la chèvre reste sortie.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task EmptyCartComesBackUnderThePlayer(bool wholeStep)
    {
        var rig = new Rig { List = [Cart(at: P(1), cargo: EmptyCart), Goat(at: P(-0.6), cargo: EmptyGoat)], GoatTrail = 0.67, LostWalks = 1 };
        var keeper = rig.Keeper();
        var r = await (wholeStep ? keeper.EnsureVehiclesOutAsync(CancellationToken.None) : keeper.TakeCartAsync(CancellationToken.None));
        Assert.True(r.IsOk, r.Reason);
        Assert.Equal(["marche N 0, E 1", "Maj+V (ranger)", "Maj+V", "Maj+B"], rig.Keys);
        Assert.True(rig.List[0].Held);
        Assert.True(rig.List[1].Deployed);
    }

    // Case encombrée : autre place, sans jamais appuyer deux fois sur Maj+V au même endroit. Toujours refusée : échec réessayable.
    [Fact]
    public async Task RefusedPlaceMeansAnotherPlace()
    {
        var rig = new Rig { List = [Cart(at: P(1), cargo: EmptyCart), Goat(at: P(-0.6), cargo: EmptyGoat)], GoatTrail = 0.67, DeployMisses = 1, LostWalks = 1 };
        Assert.True((await rig.Keeper().TakeCartAsync(CancellationToken.None)).IsOk);
        Assert.Equal(2, rig.DeployTries);
        Assert.Contains(rig.Keys, k => k.StartsWith("marche", StringComparison.Ordinal));

        var never = new Rig { List = [Cart(at: P(1), cargo: EmptyCart), Goat(at: P(-0.6), cargo: EmptyGoat)], GoatTrail = 0.67, DeployMisses = 99, LostWalks = 1 };
        var r = await never.Keeper().TakeCartAsync(CancellationToken.None);
        Assert.True(!r.IsOk && r.CanRetry);
        Assert.Equal(VehicleRule.FreshTries, never.DeployTries);
    }

    // Serveur en retard : le rangement n'est pas prouvé. Plus aucune touche (Maj+B monterait la chèvre), échec réessayable.
    [Fact]
    public async Task UnprovenStoreStopsEveryOtherKey()
    {
        var rig = new Rig { List = [Cart(at: P(1), cargo: EmptyCart), Goat(at: P(-0.6), cargo: EmptyGoat)], GoatTrail = 0.67, StoreDelay = TimeSpan.FromMinutes(1), LostWalks = 1 };
        var r = await rig.Keeper().EnsureVehiclesOutAsync(CancellationToken.None);
        Assert.True(!r.IsOk && r.CanRetry);
        Assert.Equal(["marche N 0, E 1", "Maj+V (ranger)"], rig.Keys);
    }

    // Le chariot apparaît pendant l'attente du geste (preuve en retard) : Maj+V le rangerait, elle n'est pas envoyée.
    [Fact]
    public async Task CartThatShowsUpLateIsNotStoredAgain()
    {
        var rig = new Rig { List = [Cart(deployed: false), Goat(at: P(-0.7), cargo: EmptyGoat)], GoatTrail = 0.67 };
        rig.WhileWaiting = g => g.List[0] = g.List[0] with { Deployed = true, Position = g.Position };
        var r = await rig.Keeper().EnsureVehiclesOutAsync(CancellationToken.None);
        Assert.True(r.IsOk, r.Reason);
        Assert.Equal(["Maj+B"], rig.Keys);
        Assert.NotNull(VehicleRule.WhyNoCartDeploy([Cart(deployed: false), Goat() with { Held = true }]));
        Assert.Null(VehicleRule.WhyNoCartDeploy([Cart(deployed: false), Goat()]));
    }

    // La cargaison de la chèvre compte avec celle du chariot si elle suit et reste à portée du butin.
    [Fact]
    public void GoatCargoCountsOnlyWhenItFollowsClose()
    {
        Assert.NotNull(VehicleRule.WorldGoat([Goat(at: P(1), cargo: LoadedGoat)], P(0)));
        Assert.Null(VehicleRule.WorldGoat([Goat(at: P(8), cargo: LoadedGoat)], P(0)));
        Assert.Null(VehicleRule.WorldGoat([Goat(at: P(1), auto: false, cargo: LoadedGoat)], P(0)));
        Assert.Null(VehicleRule.WorldGoat([Goat(deployed: false)], P(0)));
    }

    // Chargé ou pas lu : jamais Maj+V sur un chariot sorti (son contenu tomberait au sol), même s'il se charge pendant l'attente du geste.
    [Fact]
    public async Task LoadedCartIsNeverStored()
    {
        foreach (var cargo in new[] { LoadedCart, null })
        {
            var rig = new Rig { List = [Cart(at: P(1), cargo: cargo), Goat(at: P(-0.2), cargo: LoadedGoat)], GoatTrail = 0.2 };
            Assert.False((await rig.Keeper().TakeCartAsync(CancellationToken.None)).IsOk);
            Assert.DoesNotContain(rig.Keys, k => k.StartsWith("Maj+V", StringComparison.Ordinal));
        }
        var late = new Rig { List = [Cart(at: P(1), cargo: EmptyCart), Goat(at: P(-0.2), cargo: LoadedGoat)], GoatTrail = 0.2 };
        late.WhileWaiting = g => g.List[0] = g.List[0] with { Cargo = LoadedCart };
        await late.Keeper().TakeCartAsync(CancellationToken.None);
        Assert.DoesNotContain(late.Keys, k => k.StartsWith("Maj+V", StringComparison.Ordinal));
    }

    // Chèvre chargée ET chariot chargé, lâché (après une mort) : s'éloigner puis revenir la laisse à 2 petites cases, le chariot à 1.
    [Fact]
    public async Task LoadedCartIsTakenAfterStepAndBack()
    {
        var rig = new Rig { List = [Cart(at: P(1), cargo: LoadedCart), Goat(at: P(0), cargo: LoadedGoat)], GoatTrail = 0.67 };
        var r = await rig.Keeper().TakeCartAsync(CancellationToken.None);
        Assert.True(r.IsOk, r.Reason);
        Assert.Equal("Maj+B", rig.Keys[^1]);
        Assert.Single(rig.Keys, k => k == "Maj+B");
    }

    // Essai du 24/12 : F3 avec le chariot déjà chargé (1/2), tiré. La chèvre sort quand même, le chariot est repris, jamais Maj+V.
    [Theory]
    [InlineData(0.67)]
    [InlineData(1.0)]
    public async Task GoatComesOutEvenWithALoadedCart(double trail)
    {
        var rig = new Rig { List = [Cart(at: P(0), held: true, cargo: LoadedCart), Goat(deployed: false, cargo: EmptyGoat)], GoatTrail = trail };
        var r = await rig.Keeper().EnsureVehiclesOutAsync(CancellationToken.None);
        Assert.True(r.IsOk, r.Reason);
        Assert.Equal(["Maj+B", "0"], rig.Keys.Take(2));
        Assert.True(rig.List[0].Held);
        Assert.True(rig.List[1].Deployed);
        Assert.False(rig.List[1].Held);
        Assert.DoesNotContain(rig.Keys, k => k.StartsWith("Maj+V", StringComparison.Ordinal));
    }

    // Elle reste collée au personnage : rangée de nouveau (vide, rien ne tombe), chariot repris, et pas de nouvel essai avec ce chargement.
    [Fact]
    public async Task GoatInTheWayOfALoadedCartGoesBackIn()
    {
        var rig = new Rig { List = [Cart(at: P(0.4), cargo: LoadedCart), Goat(deployed: false, cargo: EmptyGoat)], GoatTrail = 0.1 };
        var keeper = rig.Keeper();
        var r = await keeper.EnsureVehiclesOutAsync(CancellationToken.None);
        Assert.True(r.IsOk, r.Reason);
        Assert.True(rig.List[0].Held);
        Assert.False(rig.List[1].Deployed);
        Assert.Contains("0 (ranger)", rig.Keys);
        rig.Keys.Clear();
        Assert.True((await keeper.EnsureVehiclesOutAsync(CancellationToken.None)).IsOk);
        Assert.DoesNotContain("0", rig.Keys);
    }

    // Lâcher refusé (pente) : chariot gardé en main, départ sans la chèvre, pas d'arrêt.
    [Fact]
    public async Task LoadedCartThatCannotBeDroppedStartsWithoutTheGoat()
    {
        var rig = new Rig { List = [Cart(at: P(0), held: true, cargo: LoadedCart), Goat(deployed: false, cargo: EmptyGoat)], CartKeyWorks = false };
        var r = await rig.Keeper().EnsureVehiclesOutAsync(CancellationToken.None);
        Assert.True(r.IsOk, r.Reason);
        Assert.True(rig.List[0].Held);
        Assert.Equal(["Maj+B"], rig.Keys);
    }

    // Relecture : pas un seul pas possible ici : elle rentre, et l'essai suivant se fait dès qu'on peut marcher.
    [Fact]
    public async Task GoatTriesAgainWhenNoStepWasPossible()
    {
        var rig = new Rig { List = [Cart(at: P(0), held: true, cargo: LoadedCart), Goat(deployed: false, cargo: EmptyGoat)], GoatTrail = 0.67, WalkWorks = false };
        rig.List[0] = rig.List[0] with { Held = false, Position = P(0.4) };
        var keeper = rig.Keeper();
        Assert.True((await keeper.EnsureVehiclesOutAsync(CancellationToken.None)).IsOk);
        Assert.False(rig.List[1].Deployed);
        rig.WalkWorks = true;
        Assert.True((await keeper.EnsureVehiclesOutAsync(CancellationToken.None)).IsOk);
        Assert.True(rig.List[0].Held);
        Assert.True(rig.List[1].Deployed);
    }

    // Relecture : chariot plein en main, lâcher refusé (pente) : pas un échec, il est en main pour le départ.
    [Fact]
    public async Task FullHeldCartThatCannotBeDroppedIsNotAFailure()
    {
        var rig = new Rig { List = [Cart(at: P(0), held: true, cargo: LoadedCart with { CargoFree = 0 }), Goat(deployed: false, cargo: EmptyGoat)], CartKeyWorks = false };
        Assert.True((await rig.Keeper().EnsureVehiclesOutAsync(CancellationToken.None)).IsOk);
        Assert.True(rig.List[0].Held);
    }

    // Relecture : chariot chargé jamais repris (touches perdues) : la chèvre, encore vide, rentre au lieu de se remplir à côté.
    [Fact]
    public async Task GoatGoesBackInWhenTheLoadedCartIsNeverTaken()
    {
        var rig = new Rig { List = [Cart(at: P(0.4), cargo: LoadedCart), Goat(at: P(-1), cargo: EmptyGoat)], CartKeyWorks = false, GoatTrail = 0.67 };
        Assert.True((await rig.Keeper().EnsureVehiclesOutAsync(CancellationToken.None)).IsOk);
        Assert.False(rig.List[1].Deployed);
        Assert.Equal(2, rig.Keys.Count(k => k == "Maj+B"));
    }

    // Chariot plein : elle attend le dépôt, qui vient tout de suite. Chariot vide en main : lâché, elle sort, il est repris.
    [Fact]
    public async Task StoredGoatWaitsForTheDepositOnlyWhenTheCartIsFull()
    {
        var full = new Rig { List = [Cart(at: P(1), cargo: LoadedCart with { CargoUsed = 2, CargoTotal = 2, CargoFree = 0 }), Goat(deployed: false)] };
        Assert.True((await full.Keeper().EnsureVehiclesOutAsync(CancellationToken.None)).IsOk);
        Assert.Empty(full.Keys);

        var empty = new Rig { List = [Cart(at: P(0), held: true, cargo: EmptyCart), Goat(deployed: false)] };
        var r = await empty.Keeper().EnsureVehiclesOutAsync(CancellationToken.None);
        Assert.True(r.IsOk, r.Reason);
        Assert.Equal(["Maj+B", "0"], empty.Keys.Take(2));
        Assert.True(empty.List[0].Held);
        Assert.True(empty.List[1].Deployed);
    }

    // Fuite : le chariot n'est lâché que s'il pourra être repris (lui ou la chèvre vide). Après une mort, il est repris sur place.
    [Theory]
    [InlineData(true, true, false)]
    [InlineData(true, false, true)]
    [InlineData(false, true, true)]
    [InlineData(false, false, true)]
    public async Task FleeingLetsGoOnlyOfACartThatCanBeTakenBack(bool cartLoaded, bool goatLoaded, bool dropped)
    {
        var rig = new Rig { List = [Cart(held: true, cargo: cartLoaded ? LoadedCart : EmptyCart), Goat(at: P(-0.7), cargo: goatLoaded ? LoadedGoat : EmptyGoat)] };
        var keeper = rig.Keeper();
        await keeper.LetGoToFleeAsync(CancellationToken.None);
        Assert.Equal(!dropped, rig.List[0].Held);

        rig.List[0] = rig.List[0] with { Held = false };
        await keeper.RegrabAfterDeathAsync(CancellationToken.None);
        Assert.True(rig.List[0].Held);
        // Chèvre plus proche : pas de touche.
        rig.List[0] = rig.List[0] with { Held = false, Position = P(1) };
        var keys = rig.Keys.Count;
        await keeper.RegrabAfterDeathAsync(CancellationToken.None);
        Assert.Equal(keys, rig.Keys.Count);
    }

    // Chèvre rangée : la fuite ne touche pas au chariot, comme avant.
    [Fact]
    public async Task FleeingWithoutTheGoatKeepsTheCart()
    {
        var rig = new Rig { List = [Cart(held: true, cargo: EmptyCart), Goat(deployed: false)] };
        await rig.Keeper().LetGoToFleeAsync(CancellationToken.None);
        Assert.Empty(rig.Keys);
    }

    private static readonly CartInfo EmptyCart = Cargo(CartId, (null, 0), (null, 0));
    private static readonly CartInfo LoadedCart = Cargo(CartId, (101, 40), (null, 0));

    [Fact]
    public async Task CartThatNeverComesOutFailsRetryable()
    {
        var rig = new Rig { List = [Cart(deployed: false)] };
        rig.List[0] = rig.List[0] with { Kind = VehicleKind.Unknown };
        var r = await rig.Keeper().EnsureVehiclesOutAsync(CancellationToken.None);
        Assert.False(r.IsOk);
        Assert.True(r.CanRetry);
        Assert.Contains("Maj+V", r.Reason);
    }

    [Fact]
    public async Task MissingOrStrayGoatDoesNotStopUnlessRequired()
    {
        var rig = new Rig { List = [Cart()], };
        var keeper = rig.Keeper();
        Assert.True((await keeper.EnsureVehiclesOutAsync(CancellationToken.None)).IsOk);
        Assert.Equal(1, keeper.GoatMisses);

        var stray = new Rig { List = [Cart(cargo: EmptyCart), Goat(deployed: false)], GoatFollowsAfterDeploy = false };
        var strict = await stray.Keeper(requireGoat: true).EnsureVehiclesOutAsync(CancellationToken.None);
        Assert.False(strict.IsOk);
        Assert.Contains("ne suit pas", strict.Reason);
        Assert.Equal(["0"], stray.Keys);
    }

    [Fact]
    public async Task TakeAndDropAreProvenByTheServer()
    {
        var rig = new Rig { List = [Cart(at: P(0.3)), Goat()] };
        var keeper = rig.Keeper();
        Assert.True((await keeper.TakeCartAsync(CancellationToken.None)).IsOk);
        Assert.True(rig.List[0].Held);
        Assert.True((await keeper.DropCartAsync(CancellationToken.None)).IsOk);
        Assert.False(rig.List[0].Held);
        Assert.Equal(["Maj+B", "Maj+B"], rig.Keys);

        rig.CartKeyWorks = false;
        var r = await keeper.TakeCartAsync(CancellationToken.None);
        Assert.False(r.IsOk);
        Assert.True(r.CanRetry);
    }

    [Fact]
    public async Task NoKeyWhenMountingIsUnreadable()
    {
        var rig = new Rig { List = [Cart(held: true), Goat()], Mounting = false };
        var r = await rig.Keeper().EnsureVehiclesOutAsync(CancellationToken.None);
        Assert.False(r.IsOk);
        Assert.False(r.CanRetry);
        Assert.Empty(rig.Keys);
    }

    [Fact]
    public async Task GoatFollowsChecksDistance()
    {
        var rig = new Rig { List = [Cart(), Goat(at: P(3))] };
        Assert.True((await rig.Keeper().GoatFollowsAsync(CancellationToken.None)).IsOk);
        rig.List[1] = rig.List[1] with { Position = P(30), AutoFollow = false };
        var r = await rig.Keeper().GoatFollowsAsync(CancellationToken.None);
        Assert.False(r.IsOk);
        Assert.Contains("éteint", r.Reason);
    }

    [Fact]
    public void CartCargoIsTheCartNotTheGoat()
    {
        var rig = new Rig { List = [Goat(cargo: Cargo(GoatId, (101, 1))), Cart(cargo: Cargo(CartId, (null, 0)))] };
        Assert.Equal(CartId, rig.Keeper().CartCargo!.EntityId);
    }

    // Point où le segment entre dans le cercle (un peu avant), ou null. Départ dans le cercle : il en sort.
    private static ServerPosition? Crosses(ServerPosition from, ServerPosition to, ServerPosition c, double r)
    {
        var (dx, dz) = (to.X - from.X, to.Z - from.Z);
        var len = Math.Sqrt(dx * dx + dz * dz);
        var (fx, fz) = (from.X - c.X, from.Z - c.Z);
        if (len < 0.01 || fx * fx + fz * fz <= r * r)
        {
            return null;
        }
        var b = 2 * (fx * dx + fz * dz);
        var disc = b * b - 4 * len * len * (fx * fx + fz * fz - r * r);
        if (disc < 0)
        {
            return null;
        }
        var t = (-b - Math.Sqrt(disc)) / (2 * len * len);
        if (t < 0 || t > 1)
        {
            return null;
        }
        var k = Math.Max(0, t - 0.3 / len);
        return new ServerPosition(from.X + dx * k, from.Z + dz * k);
    }

    // Nuit simulée « toutes » dur 74015 (25/12) : chariot lâché au bord d'une végétation absente du relief, personnage de l'autre
    // côté, à 5,8 petites cases. Les marches droites vers les places à côté du chariot butaient toutes (113 fois dans la nuit) :
    // le bot contourne maintenant le chariot, puis appuie.
    [Fact]
    public async Task CartBehindHiddenVegetationIsReachedByGoingAround()
    {
        // Mêmes positions que la nuit 74015 (cases de l'écran, E puis N) : chariot E 24,05 N 6,82 ; personnage E 25,86 N 6,57 ;
        // végétation E 25,23 N 8,03, rayon 1,58 case.
        var rig = new Rig
        {
            List = [Cart(at: P(24.05, 6.82)), Goat(deployed: false)],
            Position = P(25.86, 6.57),
            Hidden = (P(25.23, 8.03), 1.58 * 3),
        };
        var r = await rig.Keeper().TakeCartAsync(CancellationToken.None);
        Assert.True(r.IsOk, r.Reason);
        Assert.True(rig.List[0].Held);
        Assert.True(rig.Bumps <= 4, $"{rig.Bumps} butées");
        Assert.Contains(rig.Logs, l => l.Contains("détour autour du chariot"));
    }

    // Relecture croisée PR 109-115 (25/12) : seuil de détour à 2. Une seule marche ratée (clic au sol perdu) ne déclenche jamais le
    // détour : l'autre côté du chariot, comme avant la PR 115.
    [Fact]
    public async Task OneLostClickDoesNotStartTheDetour()
    {
        var rig = new Rig
        {
            List = [Cart(at: P(24.05, 6.82)), Goat(deployed: false)],
            Position = P(25.86, 6.57),
            LostWalks = 1,
        };
        var r = await rig.Keeper().TakeCartAsync(CancellationToken.None);
        Assert.True(r.IsOk, r.Reason);
        Assert.True(rig.List[0].Held);
        Assert.DoesNotContain(rig.Logs, l => l.Contains("détour", StringComparison.Ordinal));
        Assert.Contains(rig.Logs, l => l.Contains("autre côté du chariot", StringComparison.Ordinal));
    }

    // Les deux sens du détour butent : le bot s'arrête (réessayable) au lieu de tourner en rond.
    [Fact]
    public async Task DetourStopsWhenBothWaysAreBlocked()
    {
        var rig = new Rig
        {
            List = [Cart(at: P(0)), Goat(deployed: false)],
            Position = P(4),
            // Cercle qui couvre le chariot et tout le tour à 2,5 cases : rien n'est joignable.
            Hidden = (P(0), 3.2 * 3),
        };
        var r = await rig.Keeper().TakeCartAsync(CancellationToken.None);
        Assert.False(r.IsOk);
        Assert.False(rig.List[0].Held);
        Assert.DoesNotContain("Maj+B", rig.Keys);
        // Un sens, puis l'autre, puis arrêt.
        Assert.Contains(rig.Logs, l => l.Contains("dans l'autre sens"));
        Assert.Equal(2, rig.Logs.Count(l => l.StartsWith("Détour autour du chariot pas fini", StringComparison.Ordinal)));
        Assert.True(rig.Keys.Count(k => k.StartsWith("marche", StringComparison.Ordinal)) <= VehicleRule.GrabTries + VehicleRule.DetourSteps);
    }

    // Relecture du 22/12 : chariot à 1,5 case de l'écran : la marche par la carte est impossible (trop près), Maj+B suffit.
    [Fact]
    public async Task CartBesideThePlayerIsTakenWithoutWalking()
    {
        var rig = new Rig { List = [Cart(at: P(1.2)), Goat(at: P(-10))] };
        var r = await rig.Keeper().TakeCartAsync(CancellationToken.None);
        Assert.True(r.IsOk, r.Reason);
        Assert.Equal(["Maj+B"], rig.Keys);
    }

    // Essai du 22/12 (v0.5.20) : chèvre sortie sous le personnage, plus près que le chariot. Le client prendrait la chèvre avec
    // Maj+B : le bot passe de l'autre côté du chariot, puis appuie.
    [Fact]
    public async Task GoatCloserThanTheCartMakesTheBotWalkToTheOtherSideFirst()
    {
        var rig = new Rig { List = [Cart(at: P(1)), Goat(at: P(0))] };
        var r = await rig.Keeper().TakeCartAsync(CancellationToken.None);
        Assert.True(r.IsOk, r.Reason);
        Assert.Equal(["marche N 0, E 1", "Maj+B"], rig.Keys);
    }

    // Relecture : la chèvre SUIT le personnage et peut être montée par Maj+B. Posée loin derrière lui : chariot pris ; collée à
    // lui : jamais monté sur elle à la fin, et au plus un essai (plus la descente).
    [Theory]
    [InlineData(3.0)]
    [InlineData(0.3)]
    public async Task GoatFollowingThePlayerIsCheckedAfterItSettles(double trail)
    {
        var rig = new Rig { List = [Cart(at: P(1)), Goat(at: P(0))], GoatTrail = trail, GoatBoards = true };
        var r = await rig.Keeper().TakeCartAsync(CancellationToken.None);
        Assert.False(rig.List.First(v => v.Kind == VehicleKind.Goat).Held);
        Assert.Equal(r.IsOk, rig.List.First(v => v.Kind == VehicleKind.Cart).Held);
        Assert.True(rig.Keys.Count(k => k == "Maj+B") <= 2);
        if (trail >= 3)
        {
            Assert.True(r.IsOk, r.Reason);
        }
    }

    // Chèvre sortie sans position lue : le client la voit peut-être plus près : pas de touche.
    [Fact]
    public async Task GoatWithoutPositionBlocksTheKey()
    {
        var rig = new Rig { List = [Cart(at: P(1)), Goat(at: P(0)) with { Position = null }] };
        var r = await rig.Keeper().TakeCartAsync(CancellationToken.None);
        Assert.False(r.IsOk);
        Assert.DoesNotContain("Maj+B", rig.Keys);
    }

    // L'état change pendant l'attente du geste : le dernier contrôle, juste avant la touche, la retient.
    [Fact]
    public async Task StateIsCheckedAgainRightBeforeTheKey()
    {
        // La chèvre vide reçoit des troncs : pas rangée.
        var store = new Rig { List = [Cart(at: P(1)), Goat(at: P(-1), cargo: EmptyGoat)], UseGoat = false };
        store.WhileWaiting = g => g.List[1] = g.List[1] with { Cargo = LoadedGoat };
        Assert.True((await store.Keeper().EnsureVehiclesOutAsync(CancellationToken.None)).IsOk);
        Assert.Empty(store.Keys);

        // La chèvre vient sous le personnage : pas de Maj+B.
        var take = new Rig { List = [Cart(at: P(1)), Goat(at: P(-3))] };
        take.WhileWaiting = g => g.List[1] = g.List[1] with { Position = P(0) };
        Assert.False((await take.Keeper().TakeCartAsync(CancellationToken.None)).IsOk);
        Assert.DoesNotContain("Maj+B", take.Keys);

        // Julien a lâché le chariot lui-même : une touche monterait le plus proche.
        var drop = new Rig { List = [Cart(at: P(0), held: true), Goat(at: P(0))] };
        drop.WhileWaiting = g => g.List[0] = g.List[0] with { Held = false };
        await drop.Keeper().DropCartAsync(CancellationToken.None);
        Assert.Empty(drop.Keys);

        // Descendu de la chèvre tout seul : rien à faire.
        var off = new Rig { List = [Cart(at: P(1)), Goat(at: P(0)) with { Held = true }] };
        off.WhileWaiting = g => g.List[1] = g.List[1] with { Held = false };
        Assert.True((await off.Keeper().EnsureCartNearAsync(CancellationToken.None)).IsOk);
        Assert.Empty(off.Keys);
    }

    // État réel rendu par la lecture : chèvre sortie sans mobile_entity_state = Elsewhere. Pas de Maj+B ; un radeau laissé ailleurs ne gêne pas.
    [Fact]
    public void GoatElsewhereBlocksTheKeyButNotARaft()
    {
        Assert.NotNull(VehicleRule.WhyNoBoard([Cart(at: P(1)), Goat(deployed: false) with { Elsewhere = true }], P(0)));
        Assert.Null(VehicleRule.WhyNoBoard([Cart(at: P(1)), Goat(deployed: false)], P(0)));
        var raft = new VehicleInfo(900, 3, "", VehicleKind.Unknown, false, null, false, false) { Elsewhere = true };
        Assert.Null(VehicleRule.WhyNoBoard([Cart(at: P(1)), raft], P(0)));
    }

    // Une pile illisible n'est pas une case vide : la chèvre n'est alors jamais rangée.
    [Theory]
    [InlineData("""[[600000,{"none":[]},false],[600000,{"none":[]},false]]""", true)]
    [InlineData("""[[600000,{"some":[101,40,1,null]},false],[600000,{"none":[]},false]]""", false)]
    [InlineData("""[[600000,{"some":["?","?"]},false],[600000,{"none":[]},false]]""", false)]
    [InlineData("[]", false)]
    public void OnlyFullyReadPocketsProveEmpty(string pockets, bool empty)
    {
        var cargo = Carts.Summarize(GoatId, P(0), false, Inventories.ParsePocketDetails(System.Text.Json.JsonDocument.Parse(pockets).RootElement), 0);
        Assert.Equal(empty, VehicleRule.IsEmpty(Goat(cargo: cargo)));
    }

    // Chargée ou pas lue, sans suivre, à toute distance : refus au départ. Vide mais loin et qui suit : attendue puis rangée.
    [Fact]
    public async Task FarGoatIsWaitedOrRefused()
    {
        var loaded = new Rig { List = [Cart(at: P(1)), Goat(at: P(12), auto: false, cargo: LoadedGoat)], UseGoat = false };
        Assert.False((await loaded.Keeper().EnsureVehiclesOutAsync(CancellationToken.None)).IsOk);
        var unread = new Rig { List = [Cart(at: P(1)), Goat(at: P(1), auto: false)], UseGoat = false };
        var r = await unread.Keeper().EnsureVehiclesOutAsync(CancellationToken.None);
        Assert.True(!r.IsOk && r.CanRetry);
        var coming = new Rig { List = [Cart(at: P(1)), Goat(at: P(12), cargo: EmptyGoat)], UseGoat = false };
        coming.Clock.At(TimeSpan.FromSeconds(3), () => coming.List[1] = coming.List[1] with { Position = P(1) });
        Assert.True((await coming.Keeper().EnsureVehiclesOutAsync(CancellationToken.None)).IsOk);
        Assert.Equal(["0 (ranger)"], coming.Keys);
    }

    private static readonly CartInfo EmptyGoat = Cargo(GoatId, (null, 0), (null, 0)) with { CargoUsed = 0 };
    private static readonly CartInfo LoadedGoat = Cargo(GoatId, (101, 40), (null, 0));

    // Chèvre toujours plus proche, chargée ou inventaire pas lu : jamais de Maj+B (elle serait montée), jamais rangée (le jeu
    // demanderait confirmation et les troncs tomberaient au sol).
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task LoadedGoatInTheWayMeansNoKeyAtAll(bool read)
    {
        var rig = new Rig { List = [Cart(at: P(1)), Goat(at: P(0), cargo: read ? LoadedGoat : null)], GoatTrail = 0.3 };
        var r = await rig.Keeper().TakeCartAsync(CancellationToken.None);
        Assert.False(r.IsOk);
        Assert.True(r.CanRetry);
        Assert.Contains("la chèvre est à", r.Reason);
        Assert.DoesNotContain(rig.Keys, k => k is "Maj+B" or "0 (ranger)");
    }

    // Chèvre vide qui suit de trop près. Chariot chargé : elle est rangée, et ressortira quand il sera vide. Chariot vide que Maj+V ne peut
    // pas ressortir (pas le véhicule par défaut) : rangée une demi-heure.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task EmptyGoatInTheWayIsStored(bool cartLoaded)
    {
        var rig = new Rig
        {
            List = [Cart(at: P(1), cargo: cartLoaded ? LoadedCart : EmptyCart), Goat(at: P(0), cargo: EmptyGoat)], GoatTrail = 0.3, CartIsDefault = cartLoaded,
        };
        var keeper = rig.Keeper();
        var r = await keeper.TakeCartAsync(CancellationToken.None);
        Assert.True(r.IsOk, r.Reason);
        Assert.Equal(["0 (ranger)", "Maj+B"], rig.Keys.Where(k => !k.StartsWith("marche", StringComparison.Ordinal)));
        rig.List[0] = rig.List[0] with { Cargo = EmptyCart };
        rig.GoatTrail = 0.67;
        Assert.True((await keeper.EnsureVehiclesOutAsync(CancellationToken.None)).IsOk);
        Assert.Equal(cartLoaded, rig.Keys.Contains("0"));
    }

    // Réglage « Sortir la chèvre » éteint : jamais sortie ; sortie et vide, rangée AVANT de toucher au chariot ; chargée ou pas
    // lue, laissée avec une alerte.
    [Fact]
    public async Task GoatSettingOffLeavesTheCartAlone()
    {
        var stored = new Rig { List = [Cart(deployed: false), Goat(deployed: false)], UseGoat = false };
        Assert.True((await stored.Keeper().EnsureVehiclesOutAsync(CancellationToken.None)).IsOk);
        Assert.Equal(["Maj+V"], stored.Keys);

        var empty = new Rig { List = [Cart(at: P(1)), Goat(at: P(0), cargo: EmptyGoat)], UseGoat = false };
        Assert.True((await empty.Keeper().EnsureVehiclesOutAsync(CancellationToken.None)).IsOk);
        Assert.Equal(["0 (ranger)"], empty.Keys);

        foreach (var cargo in new[] { LoadedGoat, null })
        {
            var loaded = new Rig { List = [Cart(at: P(1)), Goat(at: P(-3), cargo: cargo)], UseGoat = false };
            Assert.True((await loaded.Keeper().EnsureVehiclesOutAsync(CancellationToken.None)).IsOk);
            Assert.Empty(loaded.Keys);
            Assert.Contains(loaded.Logs, l => l.Contains("la vider et la ranger", StringComparison.Ordinal));
        }
    }

    // « Suivre » éteint, chèvre déjà sortie : vide, rangée et la nuit se fait sans elle ; chargée, refus clair au départ.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task GoatOutThatDoesNotFollowIsStoredOrRefused(bool useGoat)
    {
        var empty = new Rig { List = [Cart(at: P(1)), Goat(at: P(-1), auto: false, cargo: EmptyGoat)], UseGoat = useGoat };
        Assert.True((await empty.Keeper().EnsureVehiclesOutAsync(CancellationToken.None)).IsOk);
        Assert.Equal(["0 (ranger)"], empty.Keys);

        var loaded = new Rig { List = [Cart(at: P(1)), Goat(at: P(-1), auto: false, cargo: LoadedGoat)], UseGoat = useGoat };
        var r = await loaded.Keeper().EnsureVehiclesOutAsync(CancellationToken.None);
        Assert.False(r.IsOk);
        Assert.False(r.CanRetry);
        Assert.Contains("Enable Auto-Follow", r.Reason);
        Assert.Empty(loaded.Keys);
    }

    // Chèvre vide restée loin : pas de touche 0 (le jeu y marcherait seul, ou ouvrirait « Recover » à plus de 100 petites cases).
    [Theory]
    [InlineData(17)]
    [InlineData(50)]
    public async Task FarEmptyGoatIsLeftThere(int cases)
    {
        var rig = new Rig { List = [Cart(at: P(1)), Goat(at: P(cases), auto: false, cargo: EmptyGoat)], UseGoat = false };
        Assert.True((await rig.Keeper().EnsureVehiclesOutAsync(CancellationToken.None)).IsOk);
        Assert.Empty(rig.Keys);
        Assert.Contains(rig.Logs, l => l.Contains("laissée là-bas", StringComparison.Ordinal));
        // Sa place ne compte pas pour décider du départ.
        var fullCart = Cart(at: P(1)) with { Cargo = Cargo(CartId, (101, 250), (101, 250)) };
        var far = Goat(at: P(cases), cargo: EmptyGoat);
        Assert.True(VehicleRule.Load([fullCart, far], new HashSet<int> { 101 }, false, false, me: P(0)).Full);
        Assert.False(VehicleRule.Load([fullCart, Goat(at: P(2), cargo: EmptyGoat)], new HashSet<int> { 101 }, false, false, me: P(0)).Full);
    }

    // Maj+V sans chariot lu : refusée si le véhicule par défaut est la chèvre ou aucun.
    [Fact]
    public void DeployKeyWithoutCartReadChecksTheGoat()
    {
        Assert.NotNull(VehicleRule.WhyNoDeploy(0, null));
        Assert.NotNull(VehicleRule.WhyNoDeploy(537052696, null, 537052696));
        Assert.Null(VehicleRule.WhyNoDeploy(128, null, 537052696));
    }

    // Déjà monté sur la chèvre (essai du 22/12) : descendre d'abord, puis sortir ou prendre le chariot.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task MountedOnTheGoatGetsOffFirst(bool cartOut)
    {
        var rig = new Rig { List = [Cart(deployed: cartOut, at: P(1)), Goat(at: P(0)) with { Held = true }] };
        var r = await rig.Keeper().EnsureCartNearAsync(CancellationToken.None);
        Assert.True(r.IsOk, r.Reason);
        Assert.Equal(cartOut ? ["Maj+B"] : ["Maj+B", "Maj+V"], rig.Keys);
        Assert.DoesNotContain(rig.List, v => v.Held);
    }

    // « Suivre » éteint : jamais sortie, dit clairement, et les trajets ne l'attendent pas.
    [Fact]
    public async Task GoatThatDoesNotFollowStaysInAndIsNeverAwaited()
    {
        var rig = new Rig { List = [Cart(), Goat(deployed: false, auto: false)] };
        Assert.True((await rig.Keeper().EnsureVehiclesOutAsync(CancellationToken.None)).IsOk);
        Assert.Empty(rig.Keys);
        Assert.Contains(rig.Logs, l => l.Contains("Enable Auto-Follow", StringComparison.Ordinal));
        Assert.Null(VehicleRule.Follower([Goat(auto: false)]));
        Assert.NotNull(VehicleRule.Follower([Goat(auto: null)]));
        Assert.Contains("« suivre » éteint", Goat(auto: false).Text);
        Assert.Contains(", suit", Goat().Text);
    }

    // Sorti d'après le serveur, position pas lue : ni Maj+V ni 0.
    [Fact]
    public async Task VehicleElsewhereGetsNoKey()
    {
        var rig = new Rig { List = [Cart(deployed: false) with { Elsewhere = true }] };
        Assert.False((await rig.Keeper().EnsureVehiclesOutAsync(CancellationToken.None)).IsOk);
        var goat = new Rig { List = [Cart(), Goat(deployed: false) with { Elsewhere = true }] };
        Assert.True((await goat.Keeper().EnsureVehiclesOutAsync(CancellationToken.None)).IsOk);
        Assert.Empty(rig.Keys);
        Assert.Empty(goat.Keys);
    }

    [Fact]
    public void ReadTellsStoredFromPlacedWithoutPosition()
    {
        var cache = new TableCache();
        cache.Apply(new TableChange("deployable_collectible_state",
        [
            Json(new { deployable_entity_id = CartId, owner_entity_id = Me, collectible_id = 128, deployable_desc_id = 1, location = new { some = new { x = 10, z = 20, dimension = 1 } }, auto_follow = false }),
            Json(new { deployable_entity_id = GoatId, owner_entity_id = Me, collectible_id = 2, deployable_desc_id = 1125730891, location = new { none = Array.Empty<int>() }, auto_follow = false }),
            Json(new { deployable_entity_id = 700, owner_entity_id = Me, collectible_id = 3, deployable_desc_id = 1026286338, location = new object[] { 0, new object[] { 1, 2, 1 } }, auto_follow = false }),
            Json(new { deployable_entity_id = 701, owner_entity_id = Me, collectible_id = 4, deployable_desc_id = 3, location = new object[] { 1, Array.Empty<int>() }, auto_follow = false }),
        ], []));
        cache.Apply(new TableChange("player_prefs_state", [Json(new { entity_id = Me, default_deployable_collectible_id = 128 })], []));
        var all = Deployables.Read(cache, Me, null);
        Assert.True(all.Single(v => v.EntityId == CartId) is { Kind: VehicleKind.Cart, Elsewhere: true, Deployed: false });
        Assert.True(all.Single(v => v.EntityId == GoatId) is { Kind: VehicleKind.Goat, Elsewhere: false });
        Assert.True(all.Single(v => v.EntityId == 700) is { CanBoard: false, Elsewhere: true });
        Assert.True(all.Single(v => v.EntityId == 701) is { CanBoard: true, Elsewhere: false });
        Assert.Equal(128, Deployables.DefaultCollectible(cache, Me));
        Assert.Null(Deployables.DefaultCollectible(cache, 8));
    }

    // Maj+V ne sort que le véhicule par défaut du coffre.
    [Theory]
    [InlineData(128, 128, true)]
    [InlineData(null, 128, true)]
    [InlineData(0, 128, false)]
    [InlineData(537052696, 128, false)]
    public void DeployKeyNeedsTheCartAsDefault(int? byDefault, int? cart, bool allowed) =>
        Assert.Equal(allowed, VehicleRule.WhyNoDeploy(byDefault, cart) is null);

    // Distance du jeu : hexagonale. Un coffre personnel (sans place) plus proche ne gêne pas Maj+B ; un autre véhicule, si.
    [Fact]
    public void BoardRuleUsesTheGameDistanceAndSeats()
    {
        Assert.Equal(3, new ServerPosition(0, 0).HexDistanceTo(new(3, 0)), 6);
        Assert.Equal(2, new ServerPosition(0, 0).HexDistanceTo(new(1, 2)), 6);
        Assert.Equal(4, new ServerPosition(0, 0).HexDistanceTo(new(-3, 2)), 6);
        VehicleInfo Other(int desc) => new(900, desc, "", VehicleKind.Unknown, true, new ServerPosition(0, 0), false, false);
        Assert.Null(VehicleRule.WhyNoBoard([Cart(at: P(1)), Other(1026286338)], P(0)));
        Assert.NotNull(VehicleRule.WhyNoBoard([Cart(at: P(1)), Other(3)], P(0)));
        // 4,4 à vol d'oiseau mais 5 en hexagones : hors de portée.
        Assert.NotNull(VehicleRule.WhyNoBoard([Cart(at: new ServerPosition(3.5, 3))], new ServerPosition(0, 0)));
    }

    // Marche refusée : Maj+B seulement si le chariot est à portée (5 petites cases). Essai du 22/12 : à 2,8 cases de l'écran
    // (8 petites), la touche ne prenait rien : plus jamais de Maj+B hors de portée.
    [Theory]
    [InlineData(1.2, true)]
    [InlineData(2.8, false)]
    [InlineData(12, false)]
    public async Task FailedWalkStillTriesTheKeyWhenTheCartIsClose(double cases, bool taken)
    {
        var rig = new Rig { List = [Cart(at: P(cases)), Goat(at: P(-10))], WalkWorks = false };
        var r = await rig.Keeper().TakeCartAsync(CancellationToken.None);
        Assert.Equal(taken, r.IsOk);
        Assert.Equal(taken, rig.Keys.Contains("Maj+B"));
    }

    [Theory]
    [InlineData(0.5, WalkMeans.SurPlace)]
    [InlineData(2, WalkMeans.ClicAuSol)]
    [InlineData(3, WalkMeans.ClicAuSol)]
    [InlineData(4, WalkMeans.LongTrajet)]
    [InlineData(80, WalkMeans.LongTrajet)]
    public void WalkMeansFollowTheDistance(double cases, WalkMeans expected)
    {
        Assert.Equal(expected, WalkRule.For(cases));
        Assert.All(WalkRule.GroundSteps(cases), d => Assert.InRange(d, 0.5, cases));
    }
}
