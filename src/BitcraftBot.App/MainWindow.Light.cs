using BitcraftBot.Server;
using BitcraftBot.Server.World;

namespace BitcraftBot.App;

// v0.4.56 (P13, D-112) : heure du jeu (jour, nuit) et biome sous le personnage. Écrits dans le journal à chaque
// changement, et ajoutés aux échecs de lecture de l'écran (« nuit, forêt sombre »). Aucun seuil changé pour l'instant.
public partial class MainWindow
{
    private volatile GameLightState? _light;
    private string? _lightLogged;

    private DateTime _lightAt = DateTime.MinValue;

    // Au plus toutes les 10 s (la lecture des morceaux de terrain coûte un peu).
    private void RunLight(ServerReader reader, PlayerSnapshot s)
    {
        if (DateTime.Now - _lightAt < TimeSpan.FromSeconds(10))
        {
            return;
        }
        _lightAt = DateTime.Now;
        int? biome = null;
        if (s.Position is { } p)
        {
            var chunks = reader.TerrainChunks().AsEnumerable();
            if (reader.TerrainMemory is { } store)
            {
                chunks = chunks.Concat(store.Around(p.ScreenEast, p.ScreenNorth, 1));
            }
            biome = GameLight.BiomeAt(chunks, p.ScreenEast, p.ScreenNorth);
        }
        var light = GameLight.At(DateTimeOffset.UtcNow, biome);
        _light = light;
        var key = $"{light.Night}|{light.Biome}";
        if (key != _lightLogged)
        {
            _lightLogged = key;
            _log.Detail("Lumière", $"Lumière : {light.French}.");
        }
    }

    // Complément des échecs de lecture de l'écran : « , nuit du jeu » ou « , forêt sombre » (vide en plein jour).
    private string LightNote() => _light is { Dim: true } l
        ? $", lumière faible : {(l.Night ? "nuit du jeu" : "")}{(l.Night && l.DarkBiome ? ", " : "")}{(l.DarkBiome ? $"forêt sombre ({l.Biome})" : "")}"
        : "";
}
