namespace BitcraftBot.Server.World;

// Lumière du jeu à un instant et un endroit donnés.
// SecondsInCycle : 0 à 6 899 ; Night : nuit du jeu ; Biome : nom du biome sous le personnage (null s'il n'est pas connu) ;
// DarkBiome : forêt sombre (lumière réduite et brouillard).
public sealed record GameLightState(int SecondsInCycle, bool Night, string? Biome, bool DarkBiome)
{
    // Lumière faible : nuit ou forêt sombre. Les lectures de l'écran sont moins sûres.
    public bool Dim => Night || DarkBiome;

    public string French => $"{(Night ? "nuit" : "jour")} du jeu ({SecondsInCycle / 60} min dans le cycle de 115 min)" +
        (Biome is null ? ", biome inconnu" : $", {Biome}{(DarkBiome ? " (forêt sombre)" : "")}");
}

// v0.4.56 (P13, D-112) : heure du jeu et biome sous le personnage, pour savoir quand l'écran est sombre.
// Code du jeu (analyse du 06/12, resume-technique.md §13) : jour 5 700 s puis nuit 1 200 s, cycle de 6 900 s ;
// heure = (heure du serveur en secondes) mod 6 900 ; sous terre, toujours midi.
// Forêts sombres : Pine Woods (lumière 0,3, brouillard 0,6), Volcanic Crag (0,2), Tundra (0,4), Jungle, Tropical Canopy.
// Prudence (plan du 07/12) : aucun seuil de lecture n'est changé ici. Le bot écrit la lumière dans le journal et la
// joint aux échecs de lecture de l'écran ; les seuils seront ajustés sur ces journaux.
// À vérifier en jeu : la nuit commence bien à 5 700 s (ordre jour puis nuit) et l'heure de référence est l'heure Unix.
public static class GameLight
{
    public const int DaySeconds = 5700;
    public const int NightSeconds = 1200;
    public const int CycleSeconds = DaySeconds + NightSeconds;

    // Numéros des forêts sombres dans l'énumération Biome du serveur (même ordre que TerrainColors.BiomeNames) :
    // Bois de pins 2, Toundra 6, Jungle 13, Canopée tropicale 16, Crêtes volcaniques 17.
    public static readonly IReadOnlySet<int> DarkBiomes = new HashSet<int> { 2, 6, 13, 16, 17 };

    public static int SecondsInCycle(DateTimeOffset serverTime) =>
        (int)(((serverTime.ToUnixTimeSeconds() % CycleSeconds) + CycleSeconds) % CycleSeconds);

    public static bool IsNight(DateTimeOffset serverTime) => SecondsInCycle(serverTime) >= DaySeconds;

    // Biome principal de la grande case (E, N) : numéro, ou null si le morceau de terrain n'est pas connu.
    public static int? BiomeAt(IEnumerable<TerrainChunk> chunks, double east, double north)
    {
        var (cx, cz) = TerrainChunk.ChunkOf(east, north);
        var chunk = chunks.FirstOrDefault(c => c.ChunkX == cx && c.ChunkZ == cz && c.Dimension == TerrainChunk.Overworld);
        if (chunk is null)
        {
            return null;
        }
        var lx = Math.Clamp((int)Math.Floor(east) - cx * TerrainChunk.Size, 0, TerrainChunk.Size - 1);
        var lz = Math.Clamp((int)Math.Floor(north) - cz * TerrainChunk.Size, 0, TerrainChunk.Size - 1);
        return (int)(chunk.Biomes[chunk.CellIndex(lx, lz)] & 0xFF);
    }

    public static GameLightState At(DateTimeOffset serverTime, int? biome)
    {
        var seconds = SecondsInCycle(serverTime);
        var name = biome is { } b ? TerrainColors.BiomeName((uint)b) : null;
        return new GameLightState(seconds, seconds >= DaySeconds, name, biome is { } d && DarkBiomes.Contains(d));
    }
}
