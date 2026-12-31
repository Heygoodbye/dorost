using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Dorost;

public static class Program
{
    [STAThread]
    public static int Main(string[] args)
    {
        string mode = args.Length > 0 ? args[0] : "";
        if (mode == "--unregister") { Settings.AtStartup = false; return 0; }
        bool test = mode is "--snapshot" or "--selftest";
        using var wake = new EventWaitHandle(false, EventResetMode.AutoReset, test ? null : "Dorost.Show", out bool first);
        if (!first) { if (mode != "--startup") wake.Set(); return 0; }

        var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        app.Resources.MergedDictionaries.Add(new ResourceDictionary { Source = new Uri("pack://application:,,,/Dorost;component/Theme.xaml") });
        app.DispatcherUnhandledException += (_, e) => { Settings.Log(e.Exception); e.Handled = !test; };
        Controller? c = null;
        app.Startup += async (_, _) =>
        {
            if (mode == "--snapshot") { await Pictures(args[1]); app.Shutdown(); return; }
            if (mode == "--selftest") { int bad = await SelfTest.Run(args[1]); app.Shutdown(bad); return; }
            var s = Settings.Load();
            bool fresh = !s.Welcomed;
            if (fresh) { s.Welcomed = true; s.Save(); Settings.AtStartup = true; }
            c = new Controller(s);
            ThreadPool.RegisterWaitForSingleObject(wake, (_, _) => app.Dispatcher.BeginInvoke(c.Open), null, -1, false);
            if (mode != "--startup") c.Open();
        };
        app.Exit += (_, _) => c?.Dispose();
        return app.Run();
    }

    /// <summary>Renders the windows to files, without showing them on screen.</summary>
    private static async Task Pictures(string folder)
    {
        var c = new Controller(new Settings { Total = 128, Words = { "Arshia", "gooya", "نرخو" } }, false);
        var r = await c.Correct("Yesterday I go to the gym and my brother dont come. I have many friend but she is teacher and I am interested to learn Pyhton");
        c.Recent.Add(r); c.Clips.Add("متن نمونه برای کلیپ‌بورد"); c.Clips.Add("https://github.com");
        var p = new Popup(); p.ShowFixes(r, 60); await Task.Delay(900); Save(p.Still(), Path.Combine(folder, "popup.png"), true);
        p.ShowMessage("همه‌چیز درست بود", null, true, 60); await Task.Delay(700); Save(p.Still(), Path.Combine(folder, "popup-ok.png"), true);
        p.ShowMessage("متنی پیدا نکردم", "روی نوشته کلیک کن یا انتخابش کن", false, 60); await Task.Delay(500); Save(p.Still(), Path.Combine(folder, "popup-none.png"), true); p.Hide();
        var w = new MainWindow(c) { ShowActivated = false, WindowStartupLocation = WindowStartupLocation.Manual, Left = -5000, Top = 0 }; w.Show(); await Task.Delay(900);
        int i = 0; foreach (var t in new[] { w.TabHome, w.TabOptions, w.TabFixes, w.TabClips, w.TabWords }) { t.IsChecked = true; await Task.Delay(250); Save((FrameworkElement)w.Content, Path.Combine(folder, $"window{++i}.png"), true); }
        w.Close();
    }

    private static void Save(FrameworkElement e, string file, bool dark)
    {
        var v = new DrawingVisual();
        using (var d = v.RenderOpen())
        {
            var box = new Rect(0, 0, e.ActualWidth + e.Margin.Left + e.Margin.Right, e.ActualHeight + e.Margin.Top + e.Margin.Bottom);
            d.DrawRectangle(new SolidColorBrush(dark ? Color.FromRgb(0x12, 0x15, 0x1B) : Colors.White), null, box);
            d.DrawRectangle(new VisualBrush(e) { Stretch = Stretch.None }, null, box);
        }
        var b = new RenderTargetBitmap((int)((e.ActualWidth + e.Margin.Left + e.Margin.Right) * 1.5), (int)((e.ActualHeight + e.Margin.Top + e.Margin.Bottom) * 1.5), 144, 144, PixelFormats.Pbgra32);
        b.Render(v);
        // a right-to-left visual is painted mirrored through a brush
        BitmapSource shot = e.FlowDirection == FlowDirection.RightToLeft ? new TransformedBitmap(b, new ScaleTransform(-1, 1)) : b;
        var png = new PngBitmapEncoder(); png.Frames.Add(BitmapFrame.Create(shot)); using var f = File.Create(file); png.Save(f);
    }
}
