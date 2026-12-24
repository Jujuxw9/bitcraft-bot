using BitcraftBot.Sim;

namespace BitcraftBot.Tests.SimTests;

// 24/12 : pannes d'écran dans les nuits simulées (SimScreen). Les vraies règles d'écran du bot (ScreenGate, MapOpener, MapCloser,
// MapKeyOwner, ActionReadiness) sont jouées ; seul le jeu est simulé. Fréquences inventées : SimConfig, « pannes d'écran ».
[Collection(DangerMemory.Name)]
public class ScreenFaultSimTests
{
    private static async Task<NightRunner> Run(SimConfig cfg, double? zoomMisread = null, int legs = 1)
    {
        var night = new NightRunner(cfg) { EscapeAfter5Min = true };
        night.World.Screen!.ForcedZoomMisreadSeconds = zoomMisread;
        night.World.Screen.ForcedZoomMisreadLegs = legs;
        await night.RunAsync().WaitAsync(TimeSpan.FromSeconds(120));
        return night;
    }

    private static int Count(NightRunner night, string kind) => night.World.Tally.Events.Count(e => e.Kind == kind);

    // Essai du 24/12 à 1 h (v0.5.23) : vrai départ (graine 0 du scénario « depart »), la grande carte zoomée est prise pour « jeu sans ses
    // barres » au premier tronçon, plus longtemps que la fermeture n'attend (45 s). Avant la PR 74, la tâche s'arrêtait là, pour de bon.
    // Ici : carte refermée à l'aveugle après 5 s (PR 102 ; avant : dès qu'elle était revue), la nuit continue et le premier arbre est frappé.
    [Theory]
    [InlineData(1)]
    [InlineData(3)]
    public async Task EssaiDu24DecembreRejoueLaNuitContinue(int legs)
    {
        var night = await Run(SimConfig.Scenario("depart", 0), zoomMisread: 90, legs: legs);
        Assert.Null(night.LostKind);
        Assert.True(Count(night, "écran : carte zoomée mal lue") >= legs);
        // PR 102 : la carte du bot lue « jeu sans ses barres » est refermée à l'aveugle, sans attendre d'être revue.
        Assert.True(Count(night, "écran : touche de la carte à l'aveugle") >= legs);
        Assert.NotNull(night.World.Tally.FirstCutAt);
        Assert.True(night.World.Tally.LogsDeposited > 0);
        Assert.False(night.World.Screen!.MapOpen);
    }

    // Les pannes d'écran tirées au hasard arrivent bien, et la même graine rejoue la même nuit.
    [Fact]
    public async Task PannesDEcranTireesParLaGraine()
    {
        var cfg = SimConfig.Scenario("dur", 74001) with { Duration = TimeSpan.FromHours(2) };
        var a = await Run(cfg);
        var b = await Run(cfg);
        var kinds = a.World.Tally.Events.Where(e => e.Kind.StartsWith("écran :", StringComparison.Ordinal)).Select(e => e.Kind).Distinct().ToList();
        Assert.True(kinds.Count >= 4, string.Join(", ", kinds));
        Assert.Equal(a.World.Tally.Events.Count, b.World.Tally.Events.Count);
        Assert.Equal(a.World.Tally.LogsDeposited, b.World.Tally.LogsDeposited);
    }

    // Banc d'avant (objectif, gestes parfaits, --sans-pannes-ecran) : écran parfait, aucune panne d'écran.
    [Fact]
    public async Task SansPannesDEcranRienDeNouveau()
    {
        var night = await Run(SimConfig.Scenario("realiste", 73001).WithoutScreenFaults() with { Duration = TimeSpan.FromHours(1) });
        Assert.DoesNotContain(night.World.Tally.Events, e => e.Kind.StartsWith("écran :", StringComparison.Ordinal));
        Assert.False(SimConfig.Scenario("objectif", 1).ScreenFaults);
        Assert.False(SimConfig.Scenario("realiste", 1).PerfectGestures().ScreenFaults);
        Assert.True(SimConfig.Scenario("realiste", 1).ScreenFaults);
    }
}
