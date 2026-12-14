using BitcraftBot.Server.Protocol;

namespace BitcraftBot.Tests;

// Copie locale des tables : remise à zéro atomique (un lecteur ne voit jamais un monde vide).
public class TableCacheTests
{
    private static List<TableChange> Content(int count) =>
    [
        new("resource_state", Enumerable.Range(1, count).Select(i => Row.Parse($$"""{"entity_id":{{i}}}""", null)).ToList(), []),
        new("location_state", Enumerable.Range(1, count).Select(i => Row.Parse($$"""{"entity_id":{{i}},"x":{{i}}}""", null)).ToList(), []),
    ];

    [Fact]
    public void Remise_a_zero_remplace_tout_le_contenu()
    {
        var cache = new TableCache();
        cache.Apply(new TableChange("vieille_table", [Row.Parse("""{"a":1}""", null)], []));
        cache.Reset(Content(3));
        Assert.Empty(cache.Rows("vieille_table"));
        Assert.Equal(3, cache.Rows("resource_state").Count);
        Assert.Equal(3, cache.Rows("location_state").Count);
    }

    [Fact]
    public async Task Lecteur_concurrent_ne_voit_jamais_un_etat_vide_ni_melange()
    {
        var cache = new TableCache();
        cache.Reset(Content(500));
        var bad = 0;
        var reads = 0;
        using var stop = new CancellationTokenSource();
        var reader = Task.Run(() =>
        {
            while (!stop.IsCancellationRequested)
            {
                var resources = cache.Rows("resource_state").Count;
                var locations = cache.Rows("location_state").Count;
                // Les deux tables sont toujours remises ensemble avec la même taille (500 ou 400) : jamais vide.
                if (resources == 0 || locations == 0)
                {
                    Interlocked.Increment(ref bad);
                }
                Interlocked.Increment(ref reads);
            }
        });
        SpinWait.SpinUntil(() => Volatile.Read(ref reads) > 0, TimeSpan.FromSeconds(5));
        for (var i = 0; i < 300; i++)
        {
            cache.Reset(Content(i % 2 == 0 ? 400 : 500));
        }
        stop.Cancel();
        await reader;
        Assert.True(reads > 0);
        Assert.Equal(0, bad);
    }

    [Fact]
    public async Task Instantane_coherent_entre_deux_tables_pendant_une_remise_a_zero()
    {
        // Un même verrou couvre l'échange : Counts() voit les deux tables du même état.
        var cache = new TableCache();
        cache.Reset(Content(10));
        var mixed = 0;
        using var stop = new CancellationTokenSource();
        var reader = Task.Run(() =>
        {
            while (!stop.IsCancellationRequested)
            {
                var counts = cache.Counts();
                if (counts.GetValueOrDefault("resource_state") != counts.GetValueOrDefault("location_state"))
                {
                    Interlocked.Increment(ref mixed);
                }
            }
        });
        for (var i = 0; i < 500; i++)
        {
            cache.Reset(Content(i % 2 == 0 ? 10 : 20));
        }
        stop.Cancel();
        await reader;
        Assert.Equal(0, mixed);
    }
}
