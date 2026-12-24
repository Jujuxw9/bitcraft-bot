using System.Windows;
using System.Windows.Media;
using BitcraftBot.Engine;
using BitcraftBot.Server.World;

namespace BitcraftBot.App;

// BRANCHE D'ESSAI SEULEMENT (claude/image-nuit, jamais fusionnée) : images de l'onglet Nuit avec des DONNÉES D'EXEMPLE
// (relief, arbres et ennemis inventés), pour montrer l'écran à Julien sans son PC.
public partial class MainWindow
{
    private async Task NightShots(string dir)
    {
        try
        {
            await Task.Delay(3000);
            Content = null;
            var canvas = new System.Windows.Controls.Canvas();
            canvas.Children.Add(Tabs);
            Content = canvas;
            Tabs.Width = 1920; Tabs.Height = 1010; Tabs.Background = (Brush)FindResource("Bg");
            Tabs.SelectedItem = NightTabItem;
            var stash = ZoneSettings.RiverwoodStash;
            var home = PathCheck.CellOf(stash.ScreenEast, stash.ScreenNorth);
            _nightTerrain = (e, n) =>
            {
                double de = e - home.E, dn = n - home.N;
                if (dn > 75 || de < -110)
                {
                    return null;
                }
                if ((de - 35) * (de - 35) + (dn + 30) * (dn + 30) < 160)
                {
                    return ((short)6, (short)(((de - 35) * (de - 35) + (dn + 30) * (dn + 30) < 60) ? 13 : 9));
                }
                var h = 12 + 4 * Math.Sin(de / 9) + 3 * Math.Cos(dn / 7) + (de > 45 + dn / 3 ? 9 : 0) + (dn > 40 && de < 10 ? 7 : 0);
                return ((short)Math.Round(h), (short)0);
            };
            NightMapView.SetGround(stash, _nightTerrain);
            var rng = new Random(2412);
            (int Id, string Name)[] kinds = [(21, "Mature Oak Tree"), (20, "Mature Birch Tree"), (27, "Mature Spruce Tree"), (26, "Mature Pine Tree"), (33, "Mature Cypress Tree")];
            var list = new List<NearbyResource>();
            for (var i = 0; i < 2600; i++)
            {
                var (de, dn) = (rng.NextDouble() * 220 - 110, rng.NextDouble() * 185 - 110);
                var t = Math.Clamp((int)(rng.NextDouble() * 5) + 1 + (dn > 0 ? 1 : 0), 1, 5);
                var name = rng.NextDouble() < 0.03 ? "Planted Pine Tree" : kinds[t - 1].Name;
                list.Add(new NearbyResource((ulong)(i + 1), kinds[t - 1].Id, name, t, "Tree", new ServerPosition(stash.X + de * 3, stash.Z + dn * 3), 0) { Health = 100, MaxHealth = 100 });
            }
            _nightResources = list;
            _nightEnemies = [new ServerPosition(stash.X - 60 * 3, stash.Z - 40 * 3), new ServerPosition(stash.X + 70 * 3, stash.Z + 20 * 3)];
            _nightPlayer = new ServerPosition(stash.X + 6 * 3, stash.Z + 4 * 3);
            ShowNightContent();
            NightProposeButton_Click(this, new RoutedEventArgs());
            NightMapView.ZoomTo(4.2, stash.ScreenEast, stash.ScreenNorth - 15);
            await Shot(dir, "nuit-1-vue-generale.png", Tabs);
            NightMapView.ZoomTo(18, stash.ScreenEast + 40, stash.ScreenNorth + 5);
            await Shot(dir, "nuit-2-zoom.png", Tabs);
        }
        catch (Exception ex) { System.IO.File.WriteAllText(System.IO.Path.Combine(dir, "erreur.txt"), ex.ToString()); }
        Environment.Exit(0);
    }

    private async Task Shot(string dir, string name, FrameworkElement e)
    {
        ApplyLayout(1920);
        await Task.Delay(1500);
        ApplyLayout(1920);
        e.UpdateLayout();
        var (w, h) = ((int)e.ActualWidth, (int)e.ActualHeight);
        var dv = new DrawingVisual();
        using (var dc = dv.RenderOpen())
        {
            dc.DrawRectangle((Brush)FindResource("Bg"), null, new Rect(0, 0, w, h));
            dc.DrawRectangle(new VisualBrush(e) { Stretch = Stretch.None, AlignmentX = AlignmentX.Left, AlignmentY = AlignmentY.Top }, null, new Rect(0, 0, w, h));
        }
        var rtb = new System.Windows.Media.Imaging.RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32);
        rtb.Render(dv);
        var enc = new System.Windows.Media.Imaging.PngBitmapEncoder();
        enc.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(rtb));
        using var f = System.IO.File.Create(System.IO.Path.Combine(dir, name));
        enc.Save(f);
    }
}
