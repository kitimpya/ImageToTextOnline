using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
namespace PandaLauncher;

public class App : Application
{
    public static bool Testing;
    [STAThread] public static int Main(string[] a)
    {
        if (a.Length == 4 && a[0] == "--selftest") return new App().SelfTest(a[1], a[2], a[3]);
        using (var one = new Mutex(true, "ImageToTextPandaLauncher", out bool first))
        using (var wake = new EventWaitHandle(false, EventResetMode.AutoReset, "ImageToTextPandaLauncherShow"))
        {
            if (!first) { wake.Set(); return 0; }
            var app = new App(); app.DispatcherUnhandledException += (_, e) => { Log.Write(e.Exception); e.Handled = true; }; var w = new MainWindow(); var t = new Thread(() => { while (wake.WaitOne()) w.Dispatcher.BeginInvoke(new Action(() => { if (w.WindowState == WindowState.Minimized) w.WindowState = WindowState.Normal; w.Activate(); })); }) { IsBackground = true }; t.Start();
            app.Startup += async (_, __) => { w.Show(); await w.Begin(); }; return app.Run(w);
        }
    }
    /// <summary>Goes through a real purchase, install, repair and removal against a test shop, and saves pictures.</summary>
    int SelfTest(string dir, string site, string code)
    {
        Testing = true; Shop.Site = site; dir = Path.GetFullPath(dir); Directory.CreateDirectory(dir); var log = new List<string>(); int bad = 0; void Check(string n, bool ok, string more = "") { log.Add((ok ? "ok   " : "FAIL ") + n + (more == "" ? "" : ": " + more)); if (!ok) bad++; File.WriteAllLines(Path.Combine(dir, "launcher.txt"), log); }
        DispatcherUnhandledException += (_, e) => { Check("no errors", false, e.Exception.ToString()); e.Handled = true; }; RenderOptions.ProcessRenderMode = RenderMode.SoftwareOnly;
        void Shot(Window w, string n) { w.UpdateLayout(); var b = new RenderTargetBitmap((int)w.ActualWidth * 2, (int)w.ActualHeight * 2, 192, 192, PixelFormats.Pbgra32); b.Render((Visual)w.Content); var p = new PngBitmapEncoder(); p.Frames.Add(BitmapFrame.Create(b)); using (var f = File.Create(Path.Combine(dir, n + ".png"))) p.Save(f); }
        Startup += async (_, __) =>
        {
            try
            {
                var w = new MainWindow(); w.Show(); var fromName = Order.Load(); Check("reads the order from the name of the installed file", fromName == code); Order.Forget(); if (Place.Installed) await Shop.Uninstall(false);
                await w.Begin(); await Task.Delay(500); Check("asks for the order", w.State == "order" && w.Shows, w.State); Shot(w, "l-1-order"); w.Type("hello"); await w.Check(); Check("explains a wrong code", w.Problem != null, w.Problem); Shot(w, "l-2-wrong"); w.Type("panda-aaaaaaaaaaaaaaaaaaaa." + new string('b', 32)); await w.Check(); Check("refuses an unknown order", w.State == "order" && w.Problem != null, w.Problem);
                w.Type(site + "/launcher?order=" + code.Replace(".", "&key=")); await w.Check(); Check("accepts the link from the email", w.State == "ready", w.State + " " + w.Problem); Shot(w, "l-3-ready"); w.PretendProgress(); await Task.Delay(300); Shot(w, "l-4-download"); w.Refresh(); var s = System.Diagnostics.Stopwatch.StartNew(); await w.GetPanda(false); Check("downloads and installs", Place.Installed, $"version {Place.Version} in {s.Elapsed.TotalSeconds:0} s"); Shot(w, "l-5-home"); Check("no installer left behind", Directory.GetFiles(Path.Combine(Place.Data, "download")).Length == 0); Check("starts with Windows", Place.StartsWithWindows);
                Place.StartsWithWindows = false; await w.Begin(); await Task.Delay(300); Check("knows it is the newest", w.State == "installed", w.State); Shot(w, "l-6-installed"); var real = Place.Version; w.Pretend("99.0.0"); Check("offers an update", w.State == "update", w.State); Shot(w, "l-7-update"); w.Pretend(real); w.AskRemove(); Shot(w, "l-9-remove"); w.Refresh(); File.Delete(Path.Combine(Place.Panda, "PdfSharp.dll")); await w.GetPanda(true); Check("repair brings back a missing file", File.Exists(Path.Combine(Place.Panda, "PdfSharp.dll"))); Check("repair keeps the start-up choice", !Place.StartsWithWindows);
                var r = await Shop.Look(code); string half = null; try { await Shop.Fetch(r.Url, new string('0', 64), r.Size, "x.exe", null, CancellationToken.None); } catch (SayException e) { half = e.Message; } Check("deletes a damaged download", half != null && !File.Exists(Path.Combine(Place.Data, "download", "x.exe")), half); string far = null; try { await Shop.Fetch("https://example.com/x.exe", r.Sha256, 1, "x.exe", null, CancellationToken.None); } catch (SayException e) { far = e.Message; } Check("refuses another website", far != null);
                var cut = new CancellationTokenSource(); long got = 0; try { await Shop.Fetch(r.Url, r.Sha256, r.Size, "y.exe", new Sync(p => { got = p; if (p > r.Size / 3) cut.Cancel(); }), cut.Token); } catch (OperationCanceledException) { } var part = Path.Combine(Place.Data, "download", r.Sha256 + ".part"); long kept = File.Exists(part) ? new FileInfo(part).Length : 0; long first = -1; var y = await Shop.Fetch(r.Url, r.Sha256, r.Size, "y.exe", new Sync(p => { if (first < 0) first = p; }), CancellationToken.None); Check("carries on a stopped download", kept > 0 && first > kept, $"stopped at {kept / 1048576} MB"); File.Delete(y);
                await w.Remove(false); Check("uninstalls", !Place.Installed && w.State == "ready", w.State); Shop.Site = "http://127.0.0.1:9"; await w.Begin(); Check("says when there is no internet", w.Problem != null, w.Problem); Shot(w, "l-8-offline");
            }
            catch (Exception e) { Check("finished", false, e.ToString()); }
            Shutdown(bad);
        };
        return Run();
    }
    class Sync : IProgress<(long, long)> { readonly Action<long> a; public Sync(Action<long> a) { this.a = a; } public void Report((long, long) v) => a(v.Item1); }
}
