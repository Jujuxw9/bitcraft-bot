using BitcraftBot.Engine;
using BitcraftBot.Perception.Screen;

namespace BitcraftBot.Tests;

// Jeu 1.1 : prévenir avant le départ si la neige est allumée (registre simulé, jamais le vrai registre).
public class SnowWarningTests
{
    private const string Weather = "EarlyAccess:SeasonalWeatherEffects";
    private const string Falling = "EarlyAccess:FallingSnow";
    private const string OnResources = "EarlyAccess:SnowOnResources";

    private static IReadOnlyList<string> SnowOn(Dictionary<string, string> values) =>
        GameSettingsNeeds.SnowOn(GameSettingsInventory.Build(n => values.GetValueOrDefault(n)));

    private static PreflightResult Check(IReadOnlyList<string>? snow) =>
        Preflight.Check(new PreflightInput(true, 80, 100, 200, false, true, true, SnowOn: snow));

    [Fact]
    public void Jamais_regle_la_neige_est_allumee_par_defaut() =>
        Assert.Equal(["Seasonal weather effects", "Falling snow", "Snow on resources"], SnowOn([]));

    [Fact]
    public void Tout_coupe_aucun_avertissement()
    {
        var snow = SnowOn(new() { [Weather] = "0", [Falling] = "0", [OnResources] = "0" });
        Assert.Empty(snow);
        Assert.Empty(Check(snow).Warnings);
    }

    // Le réglage principal coupe tout, même si les deux autres n'ont jamais été touchés (donc allumés).
    [Fact]
    public void Meteo_coupee_suffit() => Assert.Empty(SnowOn(new() { [Weather] = "0" }));

    [Theory]
    [InlineData("1", "0", "0", "Seasonal weather effects")]
    [InlineData("2", "0", "0", "Seasonal weather effects")]
    [InlineData("1", "1", "0", "Seasonal weather effects, Falling snow")]
    [InlineData("1", "0", "1", "Seasonal weather effects, Snow on resources")]
    public void Seuls_les_reglages_allumes_sont_nommes(string weather, string falling, string onResources, string expected) =>
        Assert.Equal(expected, string.Join(", ", SnowOn(new() { [Weather] = weather, [Falling] = falling, [OnResources] = onResources })));

    [Fact]
    public void Registre_introuvable_rien_n_est_affirme() =>
        Assert.Empty(GameSettingsNeeds.SnowOn(GameSettingsInventory.Build(_ => null) with { RegistryFound = false }));

    [Fact]
    public void Avertissement_sans_bloquer_le_depart()
    {
        var result = Check(["Falling snow"]);
        Assert.True(result.CanStart);
        Assert.Contains("Falling snow", Assert.Single(result.Warnings));
        Assert.Empty(Check(null).Warnings);
    }
}
