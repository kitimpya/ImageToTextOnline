using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Panda.Core;
namespace Panda.App;

/// <summary>Gets every kind of window ready while nobody is waiting, so a click only has to show it.</summary>
public static class Ready
{
    static bool done; public static bool Quiet { get; private set; }
    public static void Soon() { var t = new DispatcherTimer(DispatcherPriority.ApplicationIdle) { Interval = TimeSpan.FromMilliseconds(900) }; t.Tick += (_, _) => { t.Stop(); Go(); }; t.Start(); }
    public static void Go()
    {
        if (done) return; done = true; Picker.Prepare(); var steps = new Queue<Action>();
        var sample = Tools.Get("text-pdf"); var gone = new ConvertJob { Tool = sample, Files = ["Example.pdf"] };
        steps.Enqueue(() => Draw(new Ask(sample.Name, Ui.Labeled("Text", Ui.Frame(Ui.Field("Aa", true))), "Create", null, 470, Ui.Choice([("a", "Aa")], "a", _ => { }))));
        steps.Enqueue(() => { var w = new ResultWindow(); w.Progress(gone, new()); Draw(w); }); steps.Enqueue(() => { var w = new ResultWindow(); w.Message(sample, "Aa", "Aa", () => { }); Draw(w); });
        steps.Enqueue(() => { var w = new ResultWindow(); w.Done(gone, new ConvertResult { Files = ["Example.docx"], Text = "Aa" }); Draw(w); }); steps.Enqueue(() => Draw(new MoreToolsWindow()));
        void Next() { if (steps.Count == 0) { App.RestSoon(); return; } var a = steps.Dequeue(); Quiet = true; try { a(); } catch (Exception e) { Log.Write(e); } finally { Quiet = false; } Application.Current?.Dispatcher.BeginInvoke(Next, DispatcherPriority.ApplicationIdle); }
        Next();
    }
    /// <summary>Lays the window out and paints it into a picture nobody sees. It never appears and never takes the focus.</summary>
    static void Draw(Window w)
    {
        var c = (FrameworkElement)w.Content; c.Measure(new(w.Width, 700)); c.Arrange(new(0, 0, w.Width, Math.Max(1, c.DesiredSize.Height))); c.UpdateLayout(); var b = new RenderTargetBitmap((int)Math.Max(1, c.ActualWidth), (int)Math.Max(1, c.ActualHeight), 96, 96, PixelFormats.Pbgra32); b.Render(c); w.Close();
    }
}

/// <summary>The Windows file picker on its own thread, so the panda keeps moving while Windows loads it.</summary>
public static class Picker
{
    [ComImport, Guid("D57C7288-D4AD-4768-BE02-9D969532D960"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IFileOpenDialog
    {
        [PreserveSig] int Show(IntPtr owner); void SetFileTypes(uint n, [MarshalAs(UnmanagedType.LPArray, SizeParamIndex = 0)] Spec[] s); void SetFileTypeIndex(uint i); void GetFileTypeIndex(out uint i); void Advise(IntPtr e, out uint c); void Unadvise(uint c);
        void SetOptions(uint o); void GetOptions(out uint o); void SetDefaultFolder(IntPtr f); void SetFolder(IntPtr f); void GetFolder(out IntPtr f); void GetCurrentSelection(out IntPtr f); void SetFileName([MarshalAs(UnmanagedType.LPWStr)] string s); void GetFileName(out IntPtr s); void SetTitle([MarshalAs(UnmanagedType.LPWStr)] string s);
        void SetOkButtonLabel([MarshalAs(UnmanagedType.LPWStr)] string s); void SetFileNameLabel([MarshalAs(UnmanagedType.LPWStr)] string s); void GetResult(out IntPtr f); void AddPlace(IntPtr f, int where); void SetDefaultExtension([MarshalAs(UnmanagedType.LPWStr)] string s); void Close(int hr); void SetClientGuid(ref Guid g); void ClearClientData(); void SetFilter(IntPtr f);
        void GetResults(out ShellSelection.IShellItemArray a); void GetSelectedItems(out ShellSelection.IShellItemArray a);
    }
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)] struct Spec { [MarshalAs(UnmanagedType.LPWStr)] public string Name, Pattern; }
    delegate bool Each(IntPtr h, IntPtr l); [DllImport("user32.dll")] static extern bool EnumThreadWindows(uint thread, Each e, IntPtr l); [DllImport("kernel32.dll")] static extern uint GetCurrentThreadId();
    static IntPtr Shown(uint thread) { IntPtr hit = 0; if (thread != 0) EnumThreadWindows(thread, (h, _) => { if (!IsWindowVisible(h) || ShellSelection.Class(h) != "#32770") return true; hit = h; return false; }, 0); return hit; }
    [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
    [DllImport("user32.dll")] static extern bool PostMessageW(IntPtr h, uint m, IntPtr w, IntPtr l);
    static IFileOpenDialog Make() => (IFileOpenDialog)Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("DC1C5A9C-E88A-4dde-A5A1-60F82A20AEF7")));
    static Thread Sta(Action a) { var t = new Thread(() => a()) { IsBackground = true }; t.SetApartmentState(ApartmentState.STA); t.Start(); return t; }

    /// <summary>Loads the Windows parts behind the picker ahead of time and keeps them loaded.</summary>
    public static void Prepare() => Sta(() =>
    {
        Thread.CurrentThread.Priority = ThreadPriority.BelowNormal; foreach (var d in new[] { "comdlg32.dll", "windows.storage.dll", "propsys.dll", "explorerframe.dll", "dui70.dll", "duser.dll", "thumbcache.dll" }) NativeLibrary.TryLoad(System.IO.Path.Combine(Environment.SystemDirectory, d), out _);
        try { var x = Make(); x.GetOptions(out _); Marshal.ReleaseComObject(x); } catch (Exception e) { Log.Write(e); }
    });
    public static bool Busy { get; private set; }
    public static bool CloseWhenShown; public static double LastMs;   // used by the speed test
    public static async Task<List<string>> Open(string title, string name, IEnumerable<string> extensions, IntPtr owner)
    {
        if (Busy) return []; Busy = true; PandaWindow.Me.Working(true); var done = new TaskCompletionSource<List<string>>(); uint thread = 0; var watch = Stopwatch.StartNew(); var pattern = string.Join(";", extensions.Select(e => "*" + e));
        // the turning ring shows at once and stops as soon as Windows has the picker on the screen
        var t = new DispatcherTimer(DispatcherPriority.Normal) { Interval = TimeSpan.FromMilliseconds(30) }; t.Tick += (_, _) => { var p = Shown(Volatile.Read(ref thread)); if (p == 0) return; t.Stop(); Native.SetForegroundWindow(p); LastMs = watch.ElapsedMilliseconds; Speed.Slow("file picker", LastMs); PandaWindow.Me.Working(false); if (CloseWhenShown) PostMessageW(p, 0x10, 0, 0); }; t.Start();
        Sta(() =>
        {
            try
            {
                Volatile.Write(ref thread, GetCurrentThreadId()); var d = Make(); d.GetOptions(out var o); d.SetOptions(o | 0x200 | 0x1000 | 0x800 | 0x40 | 0x8 | 0x2000000); d.SetTitle(title); d.SetFileTypes(1, [new Spec { Name = name, Pattern = pattern }]); var r = new List<string>();
                int hr = d.Show(owner); if (hr == 0) { d.GetResults(out var a); r = ShellSelection.Paths(a); } else if (hr != unchecked((int)0x800704C7)) Marshal.ThrowExceptionForHR(hr); Marshal.ReleaseComObject(d); done.TrySetResult(r);
            }
            catch (Exception e) { done.TrySetException(e); }
        });
        try { return await done.Task; }
        catch (Exception e) { Log.Write(e); var d = new Microsoft.Win32.OpenFileDialog { Multiselect = true, Title = title, Filter = $"{name}|{pattern}" }; return d.ShowDialog() == true ? [.. d.FileNames] : []; }
        finally { t.Stop(); Busy = false; PandaWindow.Me.Working(false); }
    }
}

/// <summary>Times how long a click takes to become a window. Slow ones are written to the log.</summary>
public static class Speed
{
    static Stopwatch watch; static string what; public static readonly List<(string What, double Ms)> Seen = [];
    public static void Click(string tool) { watch = Stopwatch.StartNew(); what = tool; }
    public static void Slow(string w, double ms) { if (ms > 600) Log.Write($"Slow to open: {w} took {ms:0} ms"); }
    public static void Watch() => EventManager.RegisterClassHandler(typeof(Window), FrameworkElement.LoadedEvent, new RoutedEventHandler((s, _) =>
    {
        if (watch == null || s is not Floating) return; var (w, n) = (watch, what); watch = null; ((Window)s).Dispatcher.BeginInvoke(() => { double ms = w.Elapsed.TotalMilliseconds; if (App.Testing) Seen.Add((n, ms)); Slow(n, ms); }, DispatcherPriority.Loaded);
    }));
}
