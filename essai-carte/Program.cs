using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using BitcraftBot.App;
using BitcraftBot.Engine;
using BitcraftBot.Server.World;

static class P
{
    static readonly StreamWriter Out = new("mesures.txt") { AutoFlush = true };
    [STAThread]
    static void Main()
    {
        var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        app.DispatcherUnhandledException += (_, e) => { Out.WriteLine(e.Exception); Environment.Exit(1); };
        app.Dispatcher.InvokeAsync(async () => { try { await Run(); } catch (Exception ex) { Out.WriteLine(ex); } app.Shutdown(); });
        app.Run();
    }
    static async Task Run()
    {
        var st = ZoneSettings.RiverwoodStash; var home = PathCheck.CellOf(st.ScreenEast, st.ScreenNorth); var rnd = new Random(1);
        var chunks = new List<TerrainChunk>();
        foreach (var (cx, cz) in TerrainChunk.ChunksAround(st.ScreenEast, st.ScreenNorth, 185))
        {
            var el = new short[1024]; var wa = new short[1024]; var bi = new uint[1024]; var de = new uint[1024];
            var c0 = new TerrainChunk(TerrainChunk.IndexOf(cx, cz), cx, cz, 1, bi, de, el, wa);
            for (var x = 0; x < 32; x++) for (var z = 0; z < 32; z++)
            {
                double e = cx * 32 + x, n = cz * 32 + z; var i = c0.CellIndex(x, z);
                el[i] = (short)(24 + 14 * Math.Sin(e / 19) + 12 * Math.Cos(n / 23) + 3 * Math.Sin(e * 1.3 + n)); wa[i] = 8; bi[i] = 1; 
            }
            chunks.Add(c0);
        }
        var ground = new NightGround(chunks, null);
        var trees = new Dictionary<(int E, int N), IReadOnlyList<NightTree>>();
        for (var i = 0; i < 15000; i++)
        {
            var a = rnd.NextDouble() * 6.283; var r = 143 * Math.Sqrt(rnd.NextDouble());
            var c = PathCheck.CellOf(st.ScreenEast + r * Math.Cos(a), st.ScreenNorth + r * Math.Sin(a));
            if (ground.Terrain(c.E, c.N) is not { } t || t.Water > t.Elevation) continue;
            var t4 = i % 10 < 6; var v = (TreeVerdict)(i % 17 == 0 ? 0 : i % 13 == 0 ? 2 : i % 7 == 0 ? 3 : 7);
            trees[c] = [.. trees.GetValueOrDefault(c, []), new NightTree(t4 ? 4 : i % 10 == 9 ? 1 : 3, "Arbre", t4 ? v : null)];
        }
        var claimed = new HashSet<(int E, int N)>(); for (var e = -12; e < 12; e++) for (var n = -9; n < 10; n++) claimed.Add((home.E + e, home.N + n));
        var paved = claimed.Where(c => (c.E + c.N) % 3 == 0).ToHashSet();
        var builds = claimed.Where(c => c.E % 4 == 0 && c.N % 2 == 0).Select(c => ("Sturdy Large Chest", new ServerPosition(c.E * 3, c.N * 3))).ToList();
        var chosen = trees.Keys.Where(c => c.E - home.E is > 14 and < 24 && Math.Abs(c.N - home.N) < 7).ToHashSet();
        var foes = new List<ServerPosition> { new(st.X + 60, st.Z + 90), new(st.X - 80, st.Z + 40), new(st.X + 110, st.Z - 20) };
        foreach (var cell in new[] { 5.0, 36.0 })
        {
            var old = new OldNightMap(); old.SetBase(claimed, paved, builds); old.SetGround(st, ground); old.SetContent(4, trees, chosen, foes, [("Riverwood", st)], [], st, 15);
            await Measure("ancienne", old, cell, (c, e, n) => old.ZoomTo(c, e, n), st);
            var now = new NightMap(); now.SetBase(claimed, paved, builds); now.SetGround(st, ground); now.SetContent(4, trees, chosen, foes, [("Riverwood", st)], [], st, 15);
            now.Failed += ex => Out.WriteLine(ex);
            await Measure("nouvelle", now, cell, (c, e, n) => now.ZoomTo(c, e, n), st);
        }
    }
    static async Task Measure(string name, FrameworkElement map, double cell, Action<double, double, double> view, ServerPosition st)
    {
        var w = new Window { Content = map, Width = 1540, Height = 930, Left = 0, Top = 0, WindowStyle = WindowStyle.None, ResizeMode = ResizeMode.NoResize };
        w.Show(); view(cell, st.ScreenEast + 8, st.ScreenNorth); await Task.Delay(2500);
        var bmp = new RenderTargetBitmap(1540, 930, 96, 96, PixelFormats.Pbgra32); bmp.Render(map);
        var enc = new PngBitmapEncoder(); enc.Frames.Add(BitmapFrame.Create(bmp)); using (var f = File.Create($"{name}-{cell:0}.png")) enc.Save(f);
        // Comme un glissement de souris : 900 pixels par seconde, va-et-vient.
        var frames = 0; double worst = 0; TimeSpan last = default; var sw = Stopwatch.StartNew(); double prev = 0;
        void Tick(object? s, EventArgs e)
        {
            var at = ((RenderingEventArgs)e).RenderingTime; if (at == last) return; last = at;
            var t = sw.Elapsed.TotalSeconds; if (frames > 1) worst = Math.Max(worst, t - prev); prev = t; frames++;
            var shift = Math.Abs((t * 900 % 2400) - 1200) - 600;
            view(cell, st.ScreenEast + 8 + shift / cell, st.ScreenNorth);
        }
        CompositionTarget.Rendering += Tick; await Task.Delay(6000); CompositionTarget.Rendering -= Tick;
        Out.WriteLine($"{name}, case de {cell:0} px : {frames / sw.Elapsed.TotalSeconds:0.0} images/s, pire attente {worst * 1000:0} ms (rendu matériel {RenderCapability.Tier >> 16})");
        w.Close();
    }
}
