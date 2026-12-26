using BitcraftBot.Engine;
using BitcraftBot.Server.World;

namespace BitcraftBot.Tests.EngineTests;

// 26/12 (Julien) : un ennemi en haut d'une falaise peut-il venir jusqu'au personnage ou à un arbre ?
public class EnemyReachTests
{
    private static readonly DateTimeOffset T0 = new(2026, 12, 26, 22, 0, 0, TimeSpan.Zero);

    private static ServerPosition At(double e, double n) => new(e * 3, n * 3);

    private static EnemyInfo Foe(double e, double n, int? step = 6) => new(7, "Jakyl", At(e, n)) { AggroCells = 6.7, MaxStep = step };

    // Plateau à l'est de la case 100, plus haut de « cliff », avec si demandé une rampe (marches de 5) loin au nord.
    private static Func<int, int, (short Elevation, short Water)?> Cliff(int cliff, bool ramp = false) => (e, n) =>
    {
        var h = e < 100 ? 0 : ramp && n is >= 120 and <= 122 ? Math.Min(cliff, (e - 99) * 5) : cliff;
        return ((short)h, (short)h);
    };

    private static bool Reach(EnemyInfo foe, ServerPosition to, Func<int, int, (short Elevation, short Water)?>? ground) =>
        new EnemyReach().MayReach(foe, to, () => ground, T0);

    [Fact]
    public void ACliffAllAroundStopsAWalkerInBothDirections()
    {
        Assert.False(Reach(Foe(105, 100), At(94, 100), Cliff(20)));
        Assert.False(Reach(Foe(94, 100), At(105, 100), Cliff(20)));
        // Même côté de la falaise : il vient.
        Assert.True(Reach(Foe(110, 100), At(104, 100), Cliff(20)));
    }

    [Fact]
    public void TheStepLimitIsTheOneOfTheGame()
    {
        Assert.True(Reach(Foe(105, 100), At(94, 100), Cliff(6)));
        Assert.False(Reach(Foe(105, 100), At(94, 100), Cliff(7)));
        // Volant : 20.
        Assert.True(Reach(Foe(105, 100, step: 20), At(94, 100), Cliff(20)));
        Assert.False(Reach(Foe(105, 100, step: 20), At(94, 100), Cliff(21)));
    }

    [Fact]
    public void ALongWayRoundCounts() => Assert.True(Reach(Foe(105, 100), At(94, 100), Cliff(20, ramp: true)));

    [Fact]
    public void InDoubtHeCanCome()
    {
        var foe = Foe(105, 100);
        var to = At(94, 100);
        Assert.True(Reach(foe with { MaxStep = null }, to, Cliff(20)));
        Assert.True(Reach(foe with { ChasingMe = true }, to, Cliff(20)));
        Assert.True(Reach(foe with { NoticedMe = true }, to, Cliff(20)));
        Assert.True(Reach(foe with { PositionUnknown = true }, to, Cliff(20)));
        Assert.True(Reach(foe, to, null));
        // Trou dans le relief lu, sur la falaise.
        Assert.True(Reach(foe, to, (e, n) => n == 110 ? null : Cliff(20)(e, n)));
        // Au pied de la falaise : il mord par-dessus le bord.
        Assert.True(Reach(foe, At(98, 100), Cliff(20)));
        // Ennemi au bord : il peut être sur l'une ou l'autre case.
        Assert.True(Reach(Foe(99.4, 100), to, Cliff(20)));
    }

    [Fact]
    public void WaterDeeperThanTwoStopsHim()
    {
        Func<int, int, (short Elevation, short Water)?> River(int depth) => (e, _) => (0, (short)(e is >= 97 and <= 99 ? depth : 0));
        Assert.True(Reach(Foe(105, 100), At(90, 100), River(2)));
        Assert.False(Reach(Foe(105, 100), At(90, 100), River(3)));
    }

    [Fact]
    public void AnUnreachableEnemyDoesNotMakeMeFleeUntilHeNoticesMe()
    {
        bool May(EnemyInfo e, ServerPosition p) => EnemyReach.MayReachNow(e, p, Cliff(20));
        PlayerSnapshot Snap(EnemyInfo e) => new() { Position = At(95, 100), Health = 100, MaxHealth = 100, Satiation = 50, NearbyEnemies = [e] };
        var foe = Foe(101, 100);

        Assert.Equal(DangerLevel.Fuite, DangerWatch.Assess(Snap(foe), T0).Level);
        Assert.Equal(DangerLevel.Vigilance, DangerWatch.Assess(Snap(foe), T0, mayReach: May).Level);
        Assert.Equal(DangerLevel.Fuite, DangerWatch.Assess(Snap(foe with { NoticedMe = true }), T0, mayReach: May).Level);
        Assert.Equal(DangerLevel.Fuite, DangerWatch.Assess(Snap(foe with { ChasingMe = true }), T0, mayReach: May).Level);
        // Vie qui baisse : la prudence d'avant.
        Assert.Equal(DangerLevel.Fuite, DangerWatch.Assess(Snap(foe) with { Health = 90 }, T0, 100, May).Level);
    }

    // Essai du 26/12 (v0.5.31) : le relief permet d'aller jusqu'au joueur, mais par un détour hors du couloir de recherche du jeu.
    [Fact]
    public void ALongDetourIsNoAttackNowButStillCountsForTheNight()
    {
        var foe = Foe(105, 100);
        var ramp = Cliff(20, ramp: true);
        Assert.True(Reach(foe, At(96, 100), ramp));
        Assert.False(EnemyReach.MayReachNow(foe, At(96, 100), ramp));
        // Près de la rampe, le détour est dans le couloir.
        Assert.True(EnemyReach.MayReachNow(Foe(105, 118), At(96, 118), ramp));
        // Terrain plat, relief pas lu, déjà remarqué, contact au pied de la falaise : il attaque.
        Assert.True(EnemyReach.MayReachNow(foe, At(96, 100), Cliff(0)));
        Assert.True(EnemyReach.MayReachNow(foe, At(96, 100), null));
        Assert.True(EnemyReach.MayReachNow(foe with { NoticedMe = true }, At(96, 100), ramp));
        Assert.True(EnemyReach.MayReachNow(foe, At(99, 100), ramp));
    }

    // Relief réel de l'essai v0.5.31 (26/12, 21:42 et 21:48), lu sur le serveur : N 9378 à 9406 (une ligne par N), E 6790 à 6828,
    // « sol » ou « sol~niveau de l'eau ».
    private static readonly string[] RealGround =
    [
        "74~89 74~89 74~89 75~89 76~89 76~89 77~89 121 121 121 121 121 121 123 128 129 131 137 137 153 153 153 160 162 169 169 169 169 169 160 153 153 153 153 153 146 144 137 137",
        "74~89 74~89 75~89 76~89 76~89 77~89 77~89 121 121 121 121 121 123 125 127 129 131 137 137 153 153 153 153 161 169 169 169 169 169 169 160 153 153 153 153 153 153 153 146",
        "75~89 75~89 76~89 76~89 121 121 77~89 121 121 121 121 121 121 123 125 127 129 131 137 145 153 153 153 161 169 169 169 169 169 169 161 159 153 153 153 153 153 153 153",
        "75~89 75~89 76~89 76~89 121 121 121 121 121 121 121 121 121 123 125 127 129 137 137 144 153 153 153 161 169 169 169 169 169 169 169 161 160 153 153 153 153 153 153",
        "76~89 75~89 76~89 77~89 127 121 121 121 121 121 121 121 121 121 121 127 127 137 137 144 153 153 153 162 169 169 169 169 169 169 169 162 161 160 160 160 160 160 160",
        "75~89 75~89 76~89 76~89 77~89 121 121 121 121 121 121 121 121 127 127 127 127 137 137 144 153 153 153 162 169 169 169 169 169 169 169 169 169 162 161 161 161 162 162",
        "75~89 75~89 75~89 76~89 137 121 121 121 121 123 121 121 127 127 127 127 127 135 137 143 153 153 153 161 169 169 169 169 169 169 169 169 169 169 169 169 162 169 169",
        "75~89 75~89 75~89 76~89 77~89 121 121 121 123 125 127 127 127 127 127 127 129 133 137 144 153 153 153 161 169 169 169 169 169 169 169 169 162 161 162 161 161 161 162",
        "74~89 74~89 75~89 76~89 77~89 129 128 127 127 127 127 127 127 127 127 127 129 131 137 144 153 153 153 160 162 169 169 169 169 169 161 160 159 159 159 160 160 159 160",
        "75~89 75~89 75~89 75~89 76~89 76~89 77~89 127 127 127 127 127 127 127 127 129 129 137 137 144 153 153 153 159 161 169 169 169 161 160 153 153 153 153 153 153 153 153 153",
        "75~89 75~89 76~89 75~89 76~89 76~89 77~89 77~89 129 128 129 129 129 129 129 129 129 137 137 143 153 153 153 153 161 169 162 161 159 153 153 153 153 153 153 121 121 121 121",
        "76~89 76~89 76~89 76~89 76~89 77~89 77~89 77~89 77~89 130 130 129 131 129 129 137 137 137 137 144 153 153 153 160 161 161 160 153 153 153 153 153 153 153 121 127 128 121 121",
        "76~89 76~89 76~89 76~89 76~89 76~89 77~89 77~89 76~89 130 130 130 133 129 137 137 137 137 137 144 153 153 153 159 160 160 159 153 153 153 153 153 121 127 128 129 130 129 127",
        "76~89 77~89 76~89 76~89 76~89 76~89 77~89 76~89 76~89 130 130 135 137 137 137 137 137 137 137 145 153 153 153 159 160 160 153 153 153 153 128 129 129 130 137 137 137 137 137",
        "76~89 77~89 76~89 76~89 76~89 76~89 76~89 77~89 77~89 131 132 137 137 137 137 137 137 137 137 146 153 153 153 160 160 160 159 153 153 129 137 137 137 137 137 137 137 137 137",
        "76~89 76~89 76~89 76~89 76~89 76~89 76~89 77~89 77~89 132 137 137 137 137 137 137 137 137 137 153 153 153 153 160 162 161 160 153 129 137 137 137 137 137 137 137 137 137 137",
        "76~89 76~89 76~89 76~89 76~89 77~89 76~89 76~89 77~89 137 137 137 137 137 137 137 137 137 143 153 153 153 159 161 169 162 160 128 137 137 137 137 137 137 137 137 137 137 137",
        "77~89 76~89 76~89 76~89 77~89 77~89 77~89 77~89 137 137 137 137 137 137 137 137 137 137 145 153 153 153 159 162 169 169 161 129 137 137 137 137 137 137 137 137 137 137 137",
        "76~89 76~89 76~89 76~89 77~89 77~89 141 139 137 137 137 137 137 137 137 137 137 137 145 153 153 153 159 162 169 169 128 137 137 137 137 137 137 137 137 137 137 144 137",
        "77~89 77~89 77~89 77~89 145 143 137 137 137 137 137 137 137 137 137 137 137 137 145 153 153 153 159 162 169 169 129 137 137 137 137 137 137 137 137 137 137 144 137",
        "77~89 77~89 151 149 147 144 137 137 137 137 137 137 137 137 137 137 137 137 144 153 153 153 153 161 169 127 130 137 137 137 137 137 137 137 137 137 137 143 137",
        "153 153 153 153 153 153 145 137 137 137 137 137 137 137 137 137 137 137 137 146 153 153 153 153 161 128 130 137 137 137 137 137 137 137 137 137 137 137 137",
        "153 153 153 153 153 153 153 146 143 137 137 137 137 137 137 137 137 137 137 144 153 153 153 153 153 127 128 130 137 137 137 137 137 137 137 137 137 137 137",
        "153 160 160 153 153 153 153 153 153 145 137 137 137 137 137 137 137 137 137 137 144 153 153 153 153 121 128 129 130 137 137 137 137 137 137 137 137 137 137",
        "159 161 160 160 153 153 153 153 153 153 143 137 137 137 121 121 121 137 137 137 137 144 153 153 153 153 127 128 129 137 137 137 137 137 137 137 137 137 137",
        "159 160 160 159 153 153 153 153 153 153 144 137 137 121 127 127 121 121 137 121 127 128 128 127 121 153 153 153 128 129 137 137 137 137 137 137 137 137 137",
        "185 185 185 178 176 169 153 153 153 153 143 137 137 127 128 128 128 128 127 127 128 129 129 129 127 153 153 153 153 128 130 137 137 137 137 137 137 137 137",
        "185 185 185 185 185 169 169 153 153 145 137 137 137 127 128 129 128 128 128 128 130 137 130 129 128 144 153 153 153 153 128 130 137 137 137 137 137 137 137",
        "201 201 201 201 194 185 185 169 145 137 137 137 137 128 129 129 129 129 129 130 137 137 137 129 128 137 144 153 153 153 153 127 129 130 137 137 137 137 130",
    ];

    private static (short Elevation, short Water)? RealCell(int e, int n)
    {
        if (n is < 9378 or > 9406 || e is < 6790 or > 6828)
        {
            return null;
        }
        var parts = RealGround[n - 9378].Split(' ')[e - 6790].Split('~');
        return (short.Parse(parts[0]), short.Parse(parts[^1]));
    }

    // Les deux fuites pour rien : Alpha Jakyl sur la butte (place d'après la carte de la fenêtre et les directions de fuite), joueur sur
    // le plateau d'en bas. Il ne l'a jamais remarqué ni poursuivi.
    [Theory]
    [InlineData(6815.5, 9388.8, 6806, 9389, false)]
    [InlineData(6813, 9394, 6804, 9391, false)]
    [InlineData(6813, 9394, 6806, 9389, false)]
    // Même butte, joueur monté sur la pente du sud : il vient.
    [InlineData(6813, 9394, 6812, 9388, true)]
    public void TheAlphaJakylOfTheRealTrial(double foeE, double foeN, double e, double n, bool comes) =>
        Assert.Equal(comes, EnemyReach.MayReachNow(Foe(foeE, foeN), At(e, n), RealCell));

    // Le serveur ne donne que le début du pas : l'ennemi peut déjà être en bas.
    [Fact]
    public void AWalkingEnemyCountsFromBothEndsOfHisStep()
    {
        var foe = Foe(105, 100);
        Assert.False(EnemyReach.MayReachNow(foe with { Destination = At(103, 100) }, At(94, 100), Cliff(20)));
        Assert.True(EnemyReach.MayReachNow(foe with { Destination = At(97, 100) }, At(94, 100), Cliff(20)));
    }

    [Fact]
    public void TheMapShowsOnlyWhereHeCanCome()
    {
        var cells = new EnemyReach().Threatened(Foe(105, 100), 15, Cliff(20), T0);
        Assert.Contains((104, 100), cells);
        Assert.DoesNotContain((94, 100), cells);
        Assert.DoesNotContain((125, 100), cells);
    }

    [Fact]
    public void AnEnemyWhoChangedSideIsComputedAgain()
    {
        var reach = new EnemyReach();
        Assert.False(reach.MayReach(Foe(105, 100), At(94, 100), () => Cliff(20), T0));
        Assert.True(reach.MayReach(Foe(97, 100), At(94, 100), () => Cliff(20), T0.AddSeconds(1)));
    }

    [Theory]
    [InlineData(769231106, 6)]
    [InlineData(690229665, 20)]
    [InlineData(12345, null)]
    [InlineData(null, null)]
    public void StepComesFromTheSpecies(int? pathfinding, int? step) => Assert.Equal(step, Enemies.MaxStepOf(pathfinding));
}
