using System.Diagnostics; using System.Runtime.InteropServices; using System.Text; using System.IO; using System.Windows; using System.Windows.Automation;
/// <summary>Uses the installed panda app like a person: it moves the real mouse, clicks and types, and writes down when everything happened.</summary>
static class Director
{
    [DllImport("user32")] static extern bool SetProcessDpiAwarenessContext(IntPtr v); [DllImport("user32")] static extern bool SetCursorPos(int x, int y); [DllImport("user32")] static extern bool GetCursorPos(out P p); [DllImport("user32")] static extern void mouse_event(uint f, int x, int y, int d, IntPtr e);
    [DllImport("user32")] static extern bool SetWindowPos(IntPtr h, IntPtr a, int x, int y, int w, int t, uint f); [DllImport("user32")] static extern bool ShowWindow(IntPtr h, int c); [DllImport("user32")] static extern bool SetForegroundWindow(IntPtr h); [DllImport("user32")] static extern bool PostMessageW(IntPtr h, uint m, IntPtr w, IntPtr l); [DllImport("user32")] static extern IntPtr GetForegroundWindow();
    delegate bool Each(IntPtr h, IntPtr l); [DllImport("user32")] static extern bool EnumWindows(Each e, IntPtr l); [DllImport("user32")] static extern bool IsWindowVisible(IntPtr h); [DllImport("user32", CharSet = CharSet.Unicode)] static extern int GetWindowTextW(IntPtr h, StringBuilder s, int n); [DllImport("user32", CharSet = CharSet.Unicode)] static extern int GetClassNameW(IntPtr h, StringBuilder s, int n); [DllImport("user32")] static extern uint GetWindowThreadProcessId(IntPtr h, out uint p);
    [StructLayout(LayoutKind.Sequential)] struct P { public int X, Y; } [StructLayout(LayoutKind.Sequential)] struct KI { public ushort Vk, Scan; public uint Flags, Time; public IntPtr Extra; } [StructLayout(LayoutKind.Explicit, Size = 40)] struct IN { [FieldOffset(0)] public uint Type; [FieldOffset(8)] public KI K; } [DllImport("user32")] static extern uint SendInput(uint n, IN[] i, int size);
    static readonly List<string> log = []; static readonly Random dice = new(5); static int panda; const double K = 1.25; const int PX = 1420, PY = 540;
    static readonly StreamWriter path = new("film-mouse.txt"); static void Put(double x, double y) { SetCursorPos((int)Math.Round(x), (int)Math.Round(y)); path.WriteLine($"{Now:0.000} {x:0.0} {y:0.0}"); }
    static double Now => DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() / 1000.0;
    static void Mark(string what, params object[] more) { var s = $"{Now:0.000}|{what}|{string.Join("|", more)}"; lock (log) log.Add(s); Console.WriteLine(s); File.WriteAllLines("film-log.txt", log); }
    static void Wait(double s) => Thread.Sleep((int)(s * 1000));

    // ---------- windows ----------
    static string Str(Func<StringBuilder, int> f) { var s = new StringBuilder(300); f(s); return s.ToString(); }
    static List<(IntPtr H, string Title, string Class, int Pid)> Tops() { var l = new List<(IntPtr, string, string, int)>(); EnumWindows((h, _) => { if (IsWindowVisible(h)) { GetWindowThreadProcessId(h, out var p); l.Add((h, Str(s => GetWindowTextW(h, s, 300)), Str(s => GetClassNameW(h, s, 300)), (int)p)); } return true; }, 0); return l; }
    static (IntPtr H, string Title) Until(Func<(IntPtr H, string Title, string Class, int Pid), bool> ok, double sec, string what) { var w = Stopwatch.StartNew(); while (w.Elapsed.TotalSeconds < sec) { foreach (var t in Tops()) if (ok(t)) return (t.H, t.Title); Wait(.05); } throw new Exception("not seen: " + what); }
    static void Place(IntPtr h, int x, int y, int w, int t) { ShowWindow(h, 9); SetWindowPos(h, 0, x, y, w, t, 0x40); SetForegroundWindow(h); }
    static void CloseIt(IntPtr h) { PostMessageW(h, 0x10, 0, 0); Wait(.6); }

    // ---------- controls, found by the names people hear in a screen reader ----------
    static AutomationElement Find(int pid, Func<AutomationElement, bool> ok, double sec, string what)
    {
        var w = Stopwatch.StartNew(); while (w.Elapsed.TotalSeconds < sec) { try { foreach (AutomationElement top in AutomationElement.RootElement.FindAll(TreeScope.Children, new PropertyCondition(AutomationElement.ProcessIdProperty, pid))) foreach (AutomationElement e in top.FindAll(TreeScope.Descendants, System.Windows.Automation.Condition.TrueCondition)) if (!e.Current.BoundingRectangle.IsEmpty && !e.Current.IsOffscreen && ok(e)) return e; } catch (ElementNotAvailableException) { } catch (COMException) { } Wait(.08); } throw new Exception("not found: " + what);
    }
    static Rect App(string name, Func<Rect, bool> size = null, double sec = 12) => Find(panda, e => e.Current.Name == name && (size == null || size(e.Current.BoundingRectangle)), sec, name).Current.BoundingRectangle;
    static bool Has(string name) { try { App(name, null, .3); return true; } catch (Exception) { return false; } }

    // ---------- the hand ----------
    static void Glide(double x, double y, double speed = 1, bool drag = false)
    {
        GetCursorPos(out var a); double dx = x - a.X, dy = y - a.Y, d = Math.Sqrt(dx * dx + dy * dy); if (d < 2) return; double T = Math.Clamp(.30 + d / 1700, .34, 1.05) / speed, bow = Math.Min(38, d * .06) * (dice.Next(2) == 0 ? 1 : -1) * (drag ? .3 : 1); var w = Stopwatch.StartNew(); Mark(drag ? "drag" : "move", $"{x:0}", $"{y:0}", $"{T:0.00}");
        while (true) { double u = Math.Min(1, w.Elapsed.TotalSeconds / T), s = u * u * u * (10 + u * (-15 + 6 * u)), b = Math.Sin(Math.PI * s) * bow; Put(a.X + dx * s - dy / d * b, a.Y + dy * s + dx / d * b); if (u >= 1) break; Thread.Sleep(6); }
    }
    static void Down() => mouse_event(2, 0, 0, 0, 0); static void Up() => mouse_event(4, 0, 0, 0, 0);
    static void Click(double x, double y, string what, double before = .16) { Glide(x, y); Wait(before); Mark("click", $"{x:0}", $"{y:0}", what); Down(); Wait(.07); Up(); }
    static void Click(Rect r, string what) => Click(r.X + r.Width / 2, r.Y + r.Height / 2, what);
    static void Type(string s, double pace = .1) { Mark("type", s); foreach (char c in s) { SendInput(2, [new IN { Type = 1, K = new KI { Scan = c, Flags = 4 } }, new IN { Type = 1, K = new KI { Scan = c, Flags = 6 } }], Marshal.SizeOf<IN>()); Mark("key", c); Wait(pace * (.75 + dice.NextDouble() * .5)); } }
    static void OpenPanda() => Click(PX, PY, "panda"); static void Slot(int dx, int dy, string what) => Click(PX + dx * K, PY + dy * K, what);

    static IntPtr folder; static int folderPid;
    static void Pick(string file) { var e = Find(folderPid, x => x.Current.ControlType == ControlType.ListItem && x.Current.Name == file, 10, file); var r = e.Current.BoundingRectangle; SetForegroundWindow(folder); Click(r.X + r.Width / 2, r.Y + r.Height * .38, file); }
    /// <summary>Clicks Open File and puts the program that opens in the middle of the picture.</summary>
    static IntPtr OpenResult(string what, Func<string, bool> title, Func<string, bool> cls)
    {
        var old = Tops().Select(t => (t.H, t.Title)).ToHashSet(); Click(App("Open File"), "Open File"); var (h, t) = Until(x => cls(x.Class) && title(x.Title) && !old.Contains((x.H, x.Title)), 60, what); Place(h, 180, 40, 1180, 930); Wait(.4); Place(h, 180, 40, 1180, 930); Wait(1.3); Mark("opened", what, t); try { Click(App("Close", r => r.Width < 90, 2), "Close"); Wait(.3); Glide(1500, 800); } catch (Exception) { } SetForegroundWindow(h); Mark("shown"); return h;
    }
    static void Shot(string n) { try { using var b = new System.Drawing.Bitmap(1920, 1080); using (var g = System.Drawing.Graphics.FromImage(b)) g.CopyFromScreen(0, 0, 0, 0, b.Size); b.Save(n); } catch (Exception e) { Console.WriteLine(e.Message); } }
    static void Scene(string n, Action a) { Mark("scene", n); try { a(); Mark("end", n); } catch (Exception e) { Mark("FAIL", n, e.Message); Shot($"film-fail-{n}.png"); } }

    [STAThread] static int Main(string[] args)
    {
        SetProcessDpiAwarenessContext(-4); panda = Process.GetProcessesByName("ImageToTextPanda").First().Id; foreach (var t in Tops()) if (t.Class.Contains("CASCADIA") || t.Class == "ConsoleWindowClass") ShowWindow(t.H, 0);
        Process.Start(new ProcessStartInfo("explorer.exe", "shell:Personal")); (folder, _) = Until(t => t.Class == "CabinetWClass", 20, "the Documents window"); GetWindowThreadProcessId(folder, out var fp); folderPid = (int)fp; Place(folder, 60, 40, 1190, 930); Wait(1.5);
        dynamic shell = Activator.CreateInstance(System.Type.GetTypeFromProgID("Shell.Application")); foreach (dynamic w in shell.Windows()) try { w.Document.CurrentViewMode = 1; w.Document.IconSize = 96; w.Document.SortColumns = "prop:System.ItemNameDisplay;"; } catch (Exception e) { Console.WriteLine(e.Message); } Wait(5); foreach (dynamic w in shell.Windows()) try { w.Document.IconSize = 48; Wait(1.5); w.Document.IconSize = 96; Wait(1); w.Refresh(); } catch (Exception e) { Console.WriteLine(e.Message); } Wait(4); Put(1500, 860); Wait(.5); Shot("film-start.png");
        var rec = Process.Start(new ProcessStartInfo("ffmpeg", "-hide_banner -loglevel warning -y -f gdigrab -framerate 30 -draw_mouse 1 -i desktop -copyts -c:v libx264 -preset ultrafast -crf 9 -pix_fmt yuv420p film.mkv") { UseShellExecute = false, RedirectStandardInput = true }); Wait(3);

        // film/scene.txt holds "file|name|signature|drop below the line": only that contract is signed
        var only = File.Exists("film/scene.txt") ? File.ReadAllText("film/scene.txt").Trim().Split('|') : null; string deed = only?[0] ?? "Rental agreement.pdf", name = only?[1] ?? "Wanjiku Kamau", style = only?[2] ?? "5"; double drop = only == null ? 16 : double.Parse(only[3]);
        if (only == null) Scene("excel", () => { Wait(1.2); Pick("Prices.jpg"); Wait(.7); OpenPanda(); Wait(1.0); Slot(-72, 72, "More Tools"); var b = App("JPG to Excel", r => r.Height > 70); Wait(1.0); Click(b, "JPG to Excel"); App("Open File", null, 60); Mark("result"); Wait(1.6); var h = OpenResult("Prices.xlsx", t => t.Contains("Prices"), c => c.StartsWith("SAL")); Wait(3.2); Mark("cut"); CloseIt(h); Wait(1); });
        if (only == null) Scene("text", () =>
        {
            Process.Start(new ProcessStartInfo(@"C:\Program Files\Google\Chrome\Application\chrome.exe", "--no-first-run --no-default-browser-check --disable-features=PrivacySandboxSettings4 --new-window https://imagetotextonline.co.ke/guides/what-is-ocr") { UseShellExecute = false }); var (h, _) = Until(t => t.Class == "Chrome_WidgetWin_1" && t.Title.Contains("OCR"), 40, "the web page"); Place(h, 60, 40, 1190, 930); GetWindowThreadProcessId(h, out var cp); Put(1500, 860); Wait(3); Shot("film-page.png");
            var p = Find((int)cp, e => e.Current.ControlType == ControlType.Text && e.Current.Name.StartsWith("OCR stands") || e.Current.ControlType == ControlType.Text && e.Current.Name.Length > 150, 15, "the paragraph").Current.BoundingRectangle; Mark("page", $"{p.X:0}", $"{p.Y:0}", $"{p.Width:0}", $"{p.Height:0}"); Wait(1);
            Glide(p.X + 2, p.Y + 14); Wait(.25); Mark("click", $"{p.X:0}", $"{p.Y:0}", "highlight"); Down(); Glide(p.Right - 12, p.Bottom - 10, .55, true); Wait(.1); Up(); Wait(.8); OpenPanda(); Wait(1.6); Slot(72, -62, "Text to Word"); App("Open File", null, 40); Mark("result"); Wait(1.6); var d = OpenResult("the Word file", t => t.Contains(".docx"), c => c.StartsWith("SAL")); Wait(3.2); Mark("cut"); CloseIt(d); CloseIt(h); Wait(1);
        });
        Scene("sign", () =>
        {
            SetForegroundWindow(folder); Wait(1); Pick(deed); Wait(.7); OpenPanda(); Wait(.9); Slot(-72, 72, "More Tools"); App("JPG to Excel"); Wait(.9); Type("sign", .13); Wait(.7); Click(App("Sign PDF", r => r.Width > 150), "Sign PDF"); App("Add signature"); Wait(2.0);
            var sheet = Find(panda, e => e.Current.ControlType == ControlType.Image && e.Current.BoundingRectangle.Width > 700, 10, "the page").Current.BoundingRectangle; Mark("sheet", $"{sheet.X:0}", $"{sheet.Y:0}", $"{sheet.Width:0}", $"{sheet.Height:0}"); double LineY(double f) => sheet.Y + 750 * 1.41428 * f;
            Click(App("Add signature"), "Add signature"); var type = App("Type"); Wait(.8); Click(type, "Type"); Wait(.5); Type(name, .12); Wait(1.9); Shot("film-names.png"); var pick = App("Signature " + style); Click(pick, "a signature"); Wait(1.0); Click(App("Use signature"), "Use signature"); Wait(1.2);
            Rect Item() => Find(panda, e => e.Current.ControlType == ControlType.Image && e.Current.BoundingRectangle is { Width: > 60 and < 500, Height: > 8 and < 200 } r && r.Y > sheet.Y && r.X > sheet.X && r.Right < sheet.Right, 8, "the item").Current.BoundingRectangle;
            void Drag(Rect i, double left, double bottom) { double gx = i.X + i.Width * .5, gy = i.Y + i.Height * .5; Glide(gx, gy); Wait(.2); Mark("click", $"{gx:0}", $"{gy:0}", "drag"); Down(); Wait(.12); Glide(gx + left - i.X, gy + bottom - i.Bottom, .8, true); Wait(.15); Up(); }
            var s = Item(); Mark("item", $"{s.X:0}", $"{s.Y:0}", $"{s.Width:0}", $"{s.Height:0}"); Drag(s, sheet.X + 750 * .27, LineY(.525) + drop); Wait(.7); Click(App("Date", r => r.Y < 400), "Date"); Wait(.7);
            var all = new List<Rect>(); foreach (AutomationElement top in AutomationElement.RootElement.FindAll(TreeScope.Children, new PropertyCondition(AutomationElement.ProcessIdProperty, panda))) foreach (AutomationElement e in top.FindAll(TreeScope.Descendants, new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Image))) { var r = e.Current.BoundingRectangle; if (!r.IsEmpty && r.X > sheet.X && r.Right < sheet.Right && r.Y > sheet.Y && r.Height is > 8 and < 30 && r.Width is > 60 and < 330) all.Add(r); }
            if (all.Count > 0) { var d = all[^1]; Mark("item", $"{d.X:0}", $"{d.Y:0}", $"{d.Width:0}", $"{d.Height:0}"); Drag(d, sheet.X + 750 * .27, LineY(.5915) - 5); Wait(.6); } Click(sheet.X + 660, sheet.Y + 560, "empty paper"); Wait(1.4); Shot("film-signed.png");
            Click(App("Save signed PDF"), "Save signed PDF"); App("Open File", null, 40); Mark("result"); Wait(1.8); var h = OpenResult("the signed PDF", t => t.Contains("signed"), c => c == "Chrome_WidgetWin_1"); Wait(3.4); Mark("cut"); CloseIt(h); Wait(1);
        });
        if (only == null) Scene("taskbar", () => { Wait(.6); OpenPanda(); Wait(1.0); Slot(113, -113, "X"); Wait(3.5); });
        Mark("stop"); path.Flush(); Wait(.5); rec.StandardInput.Write('q'); rec.StandardInput.Flush(); rec.WaitForExit(30000); return log.Any(l => l.Contains("|FAIL|")) ? 1 : 0;
    }
}
