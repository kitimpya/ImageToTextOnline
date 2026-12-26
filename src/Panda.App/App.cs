using System.Diagnostics;
using System.IO.Pipes;
using System.Windows;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Microsoft.Win32;
using Panda.Core;
using System.Windows.Media;
namespace Panda.App;

public static class Program
{
    const string Id = "ImageToTextPanda-7c1e";
    [STAThread]
    public static int Main(string[] args)
    {
        AppDomain.CurrentDomain.UnhandledException += (_, e) => { if (e.ExceptionObject is Exception x) Log.Write(x); };
        if (args.Length > 0 && args[0] == "--unregister") { App.StartsWithWindows = false; App.InExplorerMenu = false; return 0; }
        using var one = new Mutex(true, Id, out bool first); var files = args.Where(a => !a.StartsWith("--")).Select(Path.GetFullPath).ToArray();
        bool test = args.Length > 0 && args[0] is "--selftest" or "--speedtest" or "--picktest"; if (!first && !test) { Send(files); return 0; }
        var app = new App(); return test && args[0] == "--picktest" ? app.PickTest(args[1]) : test && args[0] == "--speedtest" ? app.SpeedTest(args[1], args.Contains("--before")) : test ? app.SelfTest(args.Length > 1 ? args[1] : "selftest") : app.Start(files);
    }
    static void Send(string[] files) { try { using var p = new NamedPipeClientStream(".", Id, PipeDirection.Out); p.Connect(4000); using var w = new StreamWriter(p); w.Write(files.Length == 0 ? "show" : string.Join("\n", files)); } catch (Exception e) { Log.Write(e); } }
    /// <summary>Receives files from the Explorer menu. Several files arrive one by one, so they are collected for a moment.</summary>
    public static async void Listen(Action<List<string>> got)
    {
        var all = new List<string>(); var t = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(180) }; t.Tick += (_, _) => { t.Stop(); var f = all.ToList(); all.Clear(); got(f); };
        while (true) try { using var p = new NamedPipeServerStream(Id, PipeDirection.In, 1, PipeTransmissionMode.Byte, PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly); await p.WaitForConnectionAsync(); using var r = new StreamReader(p); var s = await r.ReadToEndAsync(); if (s != "show") all.AddRange(s.Split('\n', StringSplitOptions.RemoveEmptyEntries)); t.Stop(); t.Start(); } catch (Exception e) { Log.Write(e); await Task.Delay(500); }
    }
}

public partial class App : Application
{
    static readonly List<int> keys = [];
    public App()
    {
        ShutdownMode = ShutdownMode.OnExplicitShutdown; Resources.MergedDictionaries.Add(new ResourceDictionary { Source = new Uri("pack://application:,,,/ImageToTextPanda;component/Styles.xaml") }); Theme.Apply();
        DispatcherUnhandledException += (_, e) => { Log.Write(e.Exception); e.Handled = true; try { Toast.Show("Something went wrong. Please try again."); } catch { } };
    }
    public int Start(string[] files)
    {
        Startup += async (_, _) =>
        {
            RenderOptions.ProcessRenderMode = System.Windows.Interop.RenderMode.SoftwareOnly; new PandaWindow().Show(); Tray.Add(Native.Handle(PandaWindow.Me)); Ocr.Released += () => { Translator.Release(); RestSoon(); }; Speed.Watch(); Ready.Soon(); Clicked.Start(); if (!BindShortcuts()) Log.Write("A shortcut is used by another program"); Program.Listen(OpenFiles); SystemEvents.UserPreferenceChanged += (_, e) => { if (e.Category == UserPreferenceCategory.General) Dispatcher.BeginInvoke(Theme.Apply); };
            if (files.Length > 0) OpenFiles([.. files]); else if (!Settings.Now.Welcomed) { Settings.Now.Welcomed = true; Settings.Now.Save(); await Task.Delay(700); Toast.Show("Hello! Select a file, then click me to convert it."); }
        };
        return Run();
    }
    static async void OpenFiles(List<string> f) { await PandaWindow.Me.Open(f.Count == 0); if (f.Count > 0) { Controller.SetFiles(f); if (Controller.More == null) PandaWindow.Me.ShowMore(); } }

    static string Launcher => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs", "ImageToTextPanda Launcher", "PandaLauncher.exe");
    public static void ShowTrayMenu()
    {
        PandaWindow.Me.Close_(); bool hidden = PandaWindow.Me.HiddenByUser;
        Tray.Menu(Native.Handle(PandaWindow.Me), [("Open", false, () => _ = PandaWindow.Me.Open(true)), ("Copy screen text", false, ScreenText.Start), ("History", false, Dialogs.ShowHistory), ("Settings", false, Dialogs.ShowSettings), ("-", false, null), (hidden ? "Show panda" : "Move to the taskbar", false, () => { if (hidden) PandaWindow.Me.SetHidden(false); else PandaWindow.Me.Park(); }), ("Start with Windows" + (Native.Store ? "…" : ""), !Native.Store && StartsWithWindows, () => { if (Native.Store) Native.Open("ms-settings:startupapps"); else StartsWithWindows = !StartsWithWindows; }), .. File.Exists(Launcher) ? new (string, bool, Action)[] { ("Check for updates", false, () => Native.Open(Launcher)) } : [], ("-", false, null), ("Close completely", false, Quit)]);
    }
    public static int Code;
    /// <summary>Ends the app completely. Nothing keeps running in the background.</summary>
    public static void Quit() { Tray.Remove(); Native.StopWatching(); Clicked.Stop(); Current.Shutdown(Code); }

    public static bool Testing; static DispatcherTimer rest;
    /// <summary>After a quiet minute, memory that is no longer needed goes back to Windows. What the next click needs stays ready.</summary>
    public static void RestSoon() => Current?.Dispatcher.BeginInvoke(() => { rest ??= Timer(); rest.Stop(); rest.Start(); });
    static DispatcherTimer Timer() { var t = new DispatcherTimer { Interval = TimeSpan.FromSeconds(60) }; t.Tick += (_, _) => { if (PandaWindow.Me.IsOpen || Controller.Busy || Current.Windows.OfType<Floating>().Any(w => w.IsVisible)) return; t.Stop(); GC.Collect(2, GCCollectionMode.Aggressive, true, true); }; return t; }

    /// <summary>Registers every saved shortcut. False when at least one is already taken.</summary>
    public static bool BindShortcuts()
    {
        foreach (var k in keys) HotKeys.Remove(k); keys.Clear(); bool ok = true; void Bind(string k, Action a) { if (string.IsNullOrEmpty(k)) return; int id = HotKeys.Add(k, a); if (id == 0) ok = false; else keys.Add(id); }
        Bind(Settings.Now.HotKey, () => { if (PandaWindow.Me.IsOpen) PandaWindow.Me.Close_(); else _ = PandaWindow.Me.Open(true); }); Bind(Settings.Now.ScreenKey, ScreenText.Start); foreach (var (id, k) in Settings.Now.Shortcuts) if (Tools.Get(id) is { } t) Bind(k, async () => { Controller.SetFiles(await ShellSelection.GetAsync()); Controller.Launch(t); }); return ok;
    }

    const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run", MenuKey = @"Software\Classes\*\shell\PandaConvert";
    public static bool StartsWithWindows { get { using var k = Registry.CurrentUser.OpenSubKey(RunKey); return k?.GetValue("ImageToTextPanda") != null; } set { using var k = Registry.CurrentUser.CreateSubKey(RunKey); if (value) k.SetValue("ImageToTextPanda", $"\"{Environment.ProcessPath}\""); else k.DeleteValue("ImageToTextPanda", false); } }
    public static bool InExplorerMenu
    {
        get { using var k = Registry.CurrentUser.OpenSubKey(MenuKey); return k != null; }
        set { if (!value) { Registry.CurrentUser.DeleteSubKeyTree(MenuKey, false); return; } using var k = Registry.CurrentUser.CreateSubKey(MenuKey); k.SetValue("", "Convert with Panda"); k.SetValue("Icon", Environment.ProcessPath); k.SetValue("MultiSelectModel", "Player"); using var c = k.CreateSubKey("command"); c.SetValue("", $"\"{Environment.ProcessPath}\" \"%1\""); }
    }

    /// <summary>Times every kind of click. With "before" it copies the old behaviour: nothing prepared and memory emptied between clicks.</summary>
    public int SpeedTest(string dir, bool before)
    {
        Directory.CreateDirectory(dir); dir = Path.GetFullPath(dir); Testing = true; Speed.Watch(); var log = new List<string>(); int bad = 0; DispatcherUnhandledException += (_, e) => { bad++; log.Add("ERROR " + e.Exception); };
        Startup += async (_, _) =>
        {
            RenderOptions.ProcessRenderMode = System.Windows.Interop.RenderMode.SoftwareOnly; Ui.ForceMotion = true; new PandaWindow().Show(); await Task.Delay(1500); long Mb() { using var p = Process.GetCurrentProcess(); return p.PrivateMemorySize64 / 1048576; }
            var pdf = Path.Combine(dir, "Page.pdf"); var img = Path.Combine(dir, "Page.png"); var csv = Path.Combine(dir, "Prices.csv"); File.WriteAllText(csv, "Item,Price\nHammer,350\nNails,20\n"); foreach (var (id, f) in new[] { ("text-pdf", pdf), ("text-image", img) }) { var r = await Runner.RunAsync(new ConvertJob { Tool = Tools.Get(id), Text = "Invoice number 1042\nThank you for your order.", OutputFolder = dir, Options = { ["name"] = "Page" } }); if (r.Files[0] != f) File.Move(r.Files[0], f, true); }
            if (!before) { Ready.Go(); await Task.Delay(4000); } async Task Rest() { foreach (var w in Windows.OfType<Floating>().Where(w => w.IsVisible).ToList()) w.Close(); await Task.Delay(700); if (before) { GC.Collect(2, GCCollectionMode.Aggressive, true, true); Native.Trim(); await Task.Delay(300); } }
            foreach (var round in new[] { "first click", "next click" })
            {
                foreach (var id in new[] { "text-pdf", "qr-make", "download", "sign", "pdf-word" })
                {
                    await Rest(); var t = Tools.Get(id); int n = Speed.Seen.Count; Controller.SetFiles(id == "sign" ? [pdf] : id == "pdf-word" ? [img] : []); var closer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(50) }; closer.Tick += (_, _) => { if (Speed.Seen.Count == n) return; closer.Stop(); foreach (var w in Windows.OfType<Ask>().ToList()) w.Close(); }; closer.Start(); Speed.Click(t.Name); Controller.Launch(t); for (int i = 0; i < 100 && Speed.Seen.Count == n; i++) await Task.Delay(50); log.Add(Speed.Seen.Count == n ? $"FAIL {t.Name} never opened" : $"{round}: {t.Name} window {Speed.Seen[^1].Ms:0} ms");
                }
                await Rest(); Speed.Click("More Tools"); int m = Speed.Seen.Count; await PandaWindow.Me.Open(false); PandaWindow.Me.ShowMore(); await Task.Delay(1500); log.Add(Speed.Seen.Count == m ? "FAIL More Tools" : $"{round}: More Tools window {Speed.Seen[^1].Ms:0} ms"); PandaWindow.Me.Close_(); await Task.Delay(300);
                await Rest(); Picker.CloseWhenShown = true; Picker.LastMs = 0; var pick = Controller.Browse(Tools.Get("image-text")); await Task.WhenAny(pick, Task.Delay(15000)); log.Add(Picker.LastMs == 0 ? "FAIL file picker was not seen" : !pick.IsCompleted ? "FAIL file picker did not close" : $"{round}: file picker {Picker.LastMs:0} ms"); Picker.CloseWhenShown = false;
                foreach (var (id, f) in new[] { ("image-text", img), ("pdf-word", pdf), ("csv-excel", csv), ("word-pdf", null) }) { if (f == null) continue; await Rest(); var s = Stopwatch.StartNew(); await Runner.RunAsync(new ConvertJob { Tool = Tools.Get(id), Files = [f], OutputFolder = dir }); log.Add($"{round}: {Tools.Get(id).Name} finished in {s.ElapsedMilliseconds} ms"); }
            }
            if (File.Exists(Path.Combine(Paths.Data, "log.txt"))) File.Copy(Path.Combine(Paths.Data, "log.txt"), Path.Combine(dir, "log.txt"), true); await Rest(); Ocr.Unload(); GC.Collect(2, GCCollectionMode.Aggressive, true, true); await Task.Delay(500); log.Add($"memory at rest {Mb()} MB"); File.WriteAllLines(Path.Combine(dir, "speed.txt"), log); Shutdown(bad + log.Count(l => l.StartsWith("FAIL")));
        };
        return Run();
    }

    /// <summary>Opens every window, saves pictures of them and checks that conversions work. Used by the build on GitHub.</summary>
    public int SelfTest(string dir)
    {
        Directory.CreateDirectory(dir); int bad = 0; var log = new List<string>(); DispatcherUnhandledException += (_, e) => { bad++; log.Add("ERROR " + e.Exception); };
        Startup += async (_, _) =>
        {
            log.Add($"     Store version: {Native.Store}"); RenderOptions.ProcessRenderMode = System.Windows.Interop.RenderMode.SoftwareOnly; Ui.ForceMotion = true; long Mb() { using var p = Process.GetCurrentProcess(); return p.PrivateMemorySize64 / 1048576; }
            void Shot(Window w, string n) { w.UpdateLayout(); var b = new RenderTargetBitmap((int)(w.ActualWidth * 2), (int)(w.ActualHeight * 2), 192, 192, System.Windows.Media.PixelFormats.Pbgra32); b.Render(w); var e = new PngBitmapEncoder(); e.Frames.Add(BitmapFrame.Create(b)); using var s = File.Create(Path.Combine(dir, n + ".png")); e.Save(s); }
            async Task Step(string n, Func<Task> a) { try { await a(); log.Add("PASS " + n); } catch (Exception e) { bad++; log.Add($"FAIL {n}: {e}"); } }
            var img = Path.Combine(Path.GetFullPath(dir), "Invoice.png"); await Step("Text to Image", async () => { var r = await Runner.RunAsync(new ConvertJob { Tool = Tools.Get("text-image"), Text = "Invoice number 1042\nThank you for your order.", OutputFolder = Path.GetFullPath(dir), Options = { ["name"] = "Invoice" } }); if (r.Files[0] != img) File.Move(r.Files[0], img, true); });
            await Step("Panda", async () => { new PandaWindow().Show(); await Task.Delay(500); Shot(PandaWindow.Me, "1-panda"); log.Add($"     memory at rest {Mb()} MB"); PandaWindow.Me.LookAround(); await Task.Delay(850); Shot(PandaWindow.Me, "1-panda-eyes"); Tray.Add(Native.Handle(PandaWindow.Me)); }); await Step("Read selection", async () => log.Add("     " + (await ShellSelection.GetAsync()).Count + " files selected")); await Step("Circle", async () => { await PandaWindow.Me.Open(false); Controller.SetFiles([img]); await Task.Delay(500); Shot(PandaWindow.Me, "2-circle"); });
            await Step("More Tools", async () => { PandaWindow.Me.ShowMore(); await Task.Delay(900); Shot(PandaWindow.Me, "3-circle-active"); Shot(Controller.More, "4-more-tools"); Controller.SetFiles([]); await Task.Delay(500); Shot(Controller.More, "5-no-file"); }); await Step("Dark mode", async () => { Settings.Now.Theme = "dark"; Theme.Apply(); Controller.SetFiles([img]); await Task.Delay(500); Shot(Controller.More, "6-dark"); Settings.Now.Theme = "light"; Theme.Apply(); PandaWindow.Me.Close_(); await Task.Delay(300); });
            await Step("Image to Text and result", async () => { await Controller.Run(new ConvertJob { Tool = Tools.Get("image-text"), Files = [img] }); await Task.Delay(700); var w = Windows.OfType<ResultWindow>().First(); Shot(w, "7-result"); var t = Path.ChangeExtension(img, ".txt"); if (!File.Exists(t) || !File.ReadAllText(t).Contains("1042")) throw new Exception("text was not read"); w.Close(); });
            await Step("Copy screen text", async () =>
            {
                // a plain window with a picture in it stands in for WhatsApp or any other program
                var app = new Window { Title = "Another app", Left = 40, Top = 40, Width = 640, Height = 420, Topmost = true, Content = new System.Windows.Controls.Image { Source = Ui.Bitmap(File.ReadAllBytes(img)) } }; app.Show(); await Task.Delay(700); Clipboard.SetText("before"); Testing = true;
                ScreenText.Start(); for (int i = 0; i < 30 && !ScreenText.Choosing; i++) await Task.Delay(100); await Task.Delay(500); if (!ScreenText.Choosing) throw new Exception("the screen was not held still"); SetCursorPos(200, 200); await Task.Delay(400); using (var b = new System.Drawing.Bitmap((int)SystemParameters.PrimaryScreenWidth, (int)SystemParameters.PrimaryScreenHeight)) { using (var g = System.Drawing.Graphics.FromImage(b)) g.CopyFromScreen(0, 0, 0, 0, b.Size); b.Save(Path.Combine(dir, "18-copy-screen-text.png")); }
                mouse_event(2, 0, 0, 0, 0); await Task.Delay(80); mouse_event(4, 0, 0, 0, 0); for (int i = 0; i < 100 && !Clipboard.GetText().Contains("1042"); i++) await Task.Delay(150); var got = Clipboard.GetText(); app.Close(); if (!got.Contains("1042")) throw new Exception("the text was not copied: " + got); await Task.Delay(400); var w = Windows.OfType<ResultWindow>().First(); Shot(w, "19-screen-result"); w.Close();
                ScreenText.Start(); for (int i = 0; i < 30 && !ScreenText.Choosing; i++) await Task.Delay(100); await Task.Delay(300); keybd_event(0x1B, 0, 0, 0); keybd_event(0x1B, 0, 2, 0); await Task.Delay(500); Testing = false; if (ScreenText.Choosing || !PandaWindow.Me.IsVisible) throw new Exception("Esc did not bring him back");
            });
            log.Add($"     memory after reading {Mb()} MB"); await Step("Right app for each file", async () => { foreach (var x in new[] { ".docx", ".xlsx", ".pptx", ".pdf", ".txt", ".jpg", ".csv", ".html" }) log.Add($"     {x} opens with {OpenWith.Describe("a" + x)}"); await Task.CompletedTask; });
            foreach (var src in new[] { "Download Image" }) try { ImageSearchWindow.Open("lion"); await Task.Delay(1000); Windows.OfType<ImageSearchWindow>().First().Sample(WebPicture.Make("https://upload.wikimedia.org/wikipedia/commons/thumb/0/0f/Grosser_Panda.JPG/960px-Grosser_Panda.JPG", "https://en.wikipedia.org/wiki/Giant_panda", "Giant panda eating bamboo")); await Task.Delay(13000); Shot(Windows.OfType<ImageSearchWindow>().First(), "10-download-image"); Windows.OfType<ImageSearchWindow>().First().Close(); var r = await Runner.RunAsync(new ConvertJob { Tool = Tools.Get("download"), Text = "mountain lake", OutputFolder = Path.GetFullPath(dir) }); log.Add($"PASS {src}: {Path.GetFileName(r.Files[0])} {new FileInfo(r.Files[0]).Length / 1024} KB. {r.Notes[0]}"); File.Delete(r.Files[0]); } catch (Exception e) { log.Add($"NOTE {src}: {e.Message}"); }
            await Step("Sign PDF", async () =>
            {
                var r = await Runner.RunAsync(new ConvertJob { Tool = Tools.Get("text-pdf"), Text = "Rental agreement\n\nThe tenant agrees to pay the rent on the first day of every month.\nThe landlord agrees to keep the house in good repair.\n\n\n\nTenant signature:\n\n\n\nDate:", OutputFolder = Path.GetFullPath(dir), Options = { ["name"] = "Agreement" } }); SignWindow.Open(r.Files[0]); await Task.Delay(1500); var w = Windows.OfType<SignWindow>().First(); w.Sample(); await Task.Delay(600); Shot(w, "11-sign"); var o = await Runner.RunAsync(new ConvertJob { Tool = Tools.Get("sign"), Files = [r.Files[0]], Extra = w.Stamps(), OutputFolder = Path.GetFullPath(dir) }); w.Close(); if ((await Thumbs.Get(o.Files[0], 900)) is { } t) { var e = new PngBitmapEncoder(); e.Frames.Add(BitmapFrame.Create(t)); using var s = File.Create(Path.Combine(dir, "12-signed-page.png")); e.Save(s); }
                var pad = new SignatureDialog(); pad.Show(); pad.Sample(0); await Task.Delay(500); Shot(pad, "13-draw"); pad.Sample(1); await Task.Delay(400); Shot(pad, "14-type"); pad.Sample(2); await Task.Delay(900); Shot(pad, "14-type-bold"); pad.Sample(3); await Task.Delay(900); Shot(pad, "14-type-arabic"); pad.Close();
            });
            await Step("Highlighted text", async () =>
            {
                const string s = "Nairobi is the capital and largest city of Kenya.\n\nThe name comes from the Maasai phrase Enkare Nairobi, which means cool water."; await PandaWindow.Me.Open(false); Controller.SetText(s); await Task.Delay(500); Shot(PandaWindow.Me, "15-text-circle"); PandaWindow.Me.ShowMore(); await Task.Delay(800); Shot(Controller.More, "16-text-tools"); PandaWindow.Me.Close_(); await Task.Delay(300);
                foreach (var id in new[] { "text-pdf", "text-word", "text-image" }) { var r = await Runner.RunAsync(new ConvertJob { Tool = Tools.Get(id), Text = s, OutputFolder = Path.GetFullPath(dir), Options = { ["name"] = Controller.NameOf(s) } }); log.Add("     " + Path.GetFileName(r.Files[0])); }
            });
            await Step("Taskbar", async () =>
            {
                PandaWindow.Me.Park(); await Task.Delay(1500); if (PandaWindow.Me.IsVisible || TaskbarHome.Me is not { ShowInTaskbar: true, WindowState: WindowState.Minimized }) throw new Exception("he is not on the taskbar"); using (var b = new System.Drawing.Bitmap((int)SystemParameters.PrimaryScreenWidth, 60)) { using (var g = System.Drawing.Graphics.FromImage(b)) g.CopyFromScreen(0, (int)SystemParameters.PrimaryScreenHeight - 60, 0, 0, b.Size); b.Save(Path.Combine(dir, "17-taskbar.png")); }
                TaskbarHome.Me.WindowState = WindowState.Normal; await Task.Delay(900); if (!PandaWindow.Me.IsVisible || TaskbarHome.Used) throw new Exception("he did not come back");
            });
            // pictures for the how-to videos
            await Step("Video pictures", async () =>
            {
                static T Find<T>(DependencyObject o) where T : DependencyObject { for (int i = 0; i < VisualTreeHelper.GetChildrenCount(o); i++) { var c = VisualTreeHelper.GetChild(o, i); if (c is T t || (t = Find<T>(c)) != null) return t; } return null; }
                var full = Path.GetFullPath(dir); var pdf = Path.Combine(full, "Agreement.pdf"); const string link = "https://imagetotextonline.co.ke"; await PandaWindow.Me.Open(false); Controller.SetFiles([pdf]); await Task.Delay(400); Shot(PandaWindow.Me, "v-circle"); PandaWindow.Me.ShowMore(); await Task.Delay(700); Shot(PandaWindow.Me, "v-circle-more"); Shot(Controller.More, "v-more-pdf"); Find<System.Windows.Controls.TextBox>(Controller.More).Text = "sign"; await Task.Delay(400); Shot(Controller.More, "v-more-sign"); Controller.SetFiles([]); Find<System.Windows.Controls.TextBox>(Controller.More).Text = "qr"; await Task.Delay(400); Shot(Controller.More, "v-more-qr"); PandaWindow.Me.Close_(); await Task.Delay(300);
                int n = 0; var t = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(500) }; t.Tick += (_, _) => { if (Windows.OfType<Ask>().FirstOrDefault() is not { } w) return; if (n++ == 0) { Shot(w, "v-qr-empty"); Find<System.Windows.Controls.TextBox>(w).Text = link; } else { Shot(w, "v-qr-filled"); t.Stop(); w.Close(); } }; t.Start(); Dialogs.Input(Tools.Get("qr-make"), new ConvertJob { Tool = Tools.Get("qr-make") });
                await Controller.Run(new ConvertJob { Tool = Tools.Get("qr-make"), Text = link, Options = { ["type"] = "text" } }); await Task.Delay(1200); var q = Windows.OfType<ResultWindow>().First(); Shot(q, "v-qr-result"); q.Close(); await Task.Delay(200);
                SignWindow.Open(pdf); await Task.Delay(1500); var g = Windows.OfType<SignWindow>().First(); Shot(g, "v-sign-empty"); g.Close(); var pad = new SignatureDialog(); pad.Show(); await Task.Delay(400); Shot(pad, "v-pad-empty"); pad.Close();
                var signed = Path.Combine(full, "Agreement - signed.pdf"); if (File.Exists(signed)) { var rw = new ResultWindow(); rw.Done(new ConvertJob { Tool = Tools.Get("sign"), Files = [pdf] }, new ConvertResult { Files = [signed] }); await Task.Delay(1500); Shot(rw, "v-sign-result"); rw.Close(); }
                var photo = Path.Combine("web", "public", "img", "table-photo.webp"); if (File.Exists(photo)) { var jpg = Path.Combine(full, "Prices.jpg"); using (var m = new ImageMagick.MagickImage(photo)) m.Write(jpg); await PandaWindow.Me.Open(false); Settings.Now.Wheel[1] = "jpg-excel"; Controller.SetFiles([jpg]); PandaWindow.Me.Refresh(); await Task.Delay(400); Shot(PandaWindow.Me, "v-circle-excel"); PandaWindow.Me.Close_(); await Controller.Run(new ConvertJob { Tool = Tools.Get("jpg-excel"), Files = [jpg] }); await Task.Delay(900); var x = Windows.OfType<ResultWindow>().First(); Shot(x, "v-excel-result"); x.Close(); Settings.Now.Wheel[1] = "jpg-word"; Settings.Now.Save(); }
            });
            await Step("Settings", async () => { Dialogs.ShowSettings(); await Task.Delay(500); Shot(Windows.OfType<Sheet>().Last(), "8-settings"); }); await Step("History", async () => { Dialogs.ShowHistory(); await Task.Delay(500); Shot(Windows.OfType<Sheet>().Last(), "9-history"); }); await Step("Toast", async () => { Toast.Show("Test"); await Task.Delay(200); });
            Tray.Remove(); var lg = Path.Combine(Paths.Data, "log.txt"); if (File.Exists(lg)) File.Copy(lg, Path.Combine(dir, "log.txt"), true); log.Add("PASS Closing him on the taskbar ended the app"); File.WriteAllLines(Path.Combine(dir, "selftest.txt"), log); Code = bad; PandaWindow.Me.Park(); await Task.Delay(600); TaskbarHome.Me.Close();
            await Task.Delay(8000); log[^1] = "FAIL Closing him on the taskbar did not end the app"; File.WriteAllLines(Path.Combine(dir, "selftest.txt"), log); Environment.Exit(bad + 1);
        };
        return Run();
    }
}
