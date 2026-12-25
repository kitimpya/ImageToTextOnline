using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Threading;
using Panda.Core;
namespace Panda.App;

/// <summary>Remembers the last picture clicked in a web browser, so Download Image can offer it. Only the latest one is kept, in memory, and nothing is sent anywhere.</summary>
public static class Clicked
{
    public class Hit { public string Url, Page, Name; public double W, H; public DateTime When = DateTime.UtcNow; }
    public static Hit Last; public static Action Changed; public static readonly List<string> Trail = [];   // the trail is only filled by the self-test
    static readonly HashSet<string> Browsers = new(StringComparer.OrdinalIgnoreCase) { "chrome", "msedge", "firefox", "brave", "opera", "vivaldi", "chromium", "browser", "arc", "waterfox", "librewolf" };
    [StructLayout(LayoutKind.Sequential)] struct MSLL { public Native.POINT Pt; public uint Data, Flags, Time; public IntPtr Extra; }
    delegate IntPtr HookProc(int code, IntPtr w, IntPtr l); static HookProc proc; static IntPtr hook; static Dispatcher loop; static int turn; static readonly Dictionary<uint, bool> known = [];
    [DllImport("user32.dll", SetLastError = true)] static extern IntPtr SetWindowsHookExW(int id, HookProc p, IntPtr mod, uint thread); [DllImport("user32.dll")] static extern bool UnhookWindowsHookEx(IntPtr h); [DllImport("user32.dll")] static extern IntPtr CallNextHookEx(IntPtr h, int c, IntPtr w, IntPtr l);
    [DllImport("user32.dll")] static extern IntPtr WindowFromPoint(Native.POINT p); [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid); [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern IntPtr GetModuleHandleW(string n);

    /// <summary>Listens on its own thread, so the mouse never waits for the app.</summary>
    public static void Start()
    {
        if (loop != null || !Settings.Now.NoticeClicks) return; var up = new ManualResetEventSlim(); var t = new Thread(() =>
        {
            loop = Dispatcher.CurrentDispatcher; proc = (c, w, l) => { if (c >= 0 && (int)w is 0x201 or 0x204) { var p = Marshal.PtrToStructure<MSLL>(l).Pt; ThreadPool.QueueUserWorkItem(_ => Look(p)); } return CallNextHookEx(hook, c, w, l); };
            hook = SetWindowsHookExW(14, proc, GetModuleHandleW(null), 0); up.Set(); Dispatcher.Run(); UnhookWindowsHookEx(hook); hook = 0;
        }) { IsBackground = true, Name = "Picture clicks" }; t.SetApartmentState(ApartmentState.STA); t.Start(); up.Wait(2000);
    }
    public static void Stop() { loop?.BeginInvokeShutdown(DispatcherPriority.Normal); loop = null; Last = null; }

    public static bool IsBrowser(uint pid)
    {
        lock (known) { if (known.TryGetValue(pid, out var yes)) return yes; if (known.Count > 200) known.Clear(); try { using var x = Process.GetProcessById((int)pid); yes = Browsers.Contains(x.ProcessName); } catch (ArgumentException) { } return known[pid] = yes; }
    }
    static void Look(Native.POINT p)
    {
        try
        {
            GetWindowThreadProcessId(WindowFromPoint(p), out var pid); if (!IsBrowser(pid)) return; int me = Interlocked.Increment(ref turn);
            // browsers wake their screen-reader support on the first question, so ask again if the first answer is empty
            foreach (int wait in new[] { 0, 250, 700, 1500 }) { if (wait > 0) Thread.Sleep(wait); if (me != Volatile.Read(ref turn)) return; if (Read(p) is { } h) { copied = Native.GetClipboardSequenceNumber(); fromCopy = null; Last = h; Changed?.Invoke(); return; } }
        }
        catch (Exception e) when (e is ElementNotAvailableException or COMException or InvalidOperationException or TimeoutException) { if (App.Testing) Trail.Add(e.Message); }
    }
    static string Value(AutomationElement e) { try { return e.TryGetCurrentPattern(ValuePattern.Pattern, out var v) ? ((ValuePattern)v).Current.Value : null; } catch (Exception x) when (x is ElementNotAvailableException or InvalidOperationException or COMException) { return null; } }
    /// <summary>The picture at this point, even when the website has put an invisible layer over it.</summary>
    static AutomationElement Under(AutomationElement e, Point at)
    {
        AutomationElement best = null; double small = double.MaxValue; var ask = new CacheRequest(); ask.Add(AutomationElement.BoundingRectangleProperty); using (ask.Activate()) foreach (AutomationElement x in e.FindAll(TreeScope.Descendants, new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Image))) if (x.Cached.BoundingRectangle is { IsEmpty: false } b && b.Contains(at) && b.Width > 40 && b.Height > 40 && b.Width * b.Height < small) { small = b.Width * b.Height; best = x; } return best;
    }
    static Hit Read(Native.POINT p)
    {
        var at = new Point(p.X, p.Y); var e = AutomationElement.FromPoint(at); AutomationElement image = null; string link = null, page = null; var walk = TreeWalker.ControlViewWalker;
        for (int up = 0; e != null && up < 60; up++, e = walk.GetParent(e))
        {
            var c = e.Current; var kind = c.ControlType; if (App.Testing) Trail.Add($"{up} {kind.ProgrammaticName.Replace("ControlType.", "")} '{c.Name}' {Value(e)}"); if (kind == ControlType.Document) { page = Value(e); if (image == null) image = Under(e, at); if (page?.StartsWith("http", StringComparison.OrdinalIgnoreCase) == true) break; continue; }
            if (image == null && kind == ControlType.Image) image = e; if (kind == ControlType.Hyperlink && link == null) link = Value(e);
            if (image == null && up < 4) { var r = c.BoundingRectangle; if (!r.IsEmpty && r.Width * r.Height < 4_000_000) image = Under(e, at); }
        }
        if (image == null) return null; var box = image.Current.BoundingRectangle; if (box.Width < 32 || box.Height < 32) return null; var url = WebPicture.FromLink(Value(image)) ?? WebPicture.FromLink(link); if (url == null && page == null) return null; return new Hit { Url = url, Page = page, Name = image.Current.Name, W = box.Width, H = box.Height };
    }

    static uint copied; static OnlineImage fromCopy;
    /// <summary>The picture to offer: one just copied in the browser, or else the last one clicked. Null when there is none.</summary>
    public static async Task<OnlineImage> Offer(CancellationToken ct)
    {
        uint n = Native.GetClipboardSequenceNumber(); if (n != copied) { copied = n; fromCopy = null; try { fromCopy = From(Clipboard.GetDataObject()); } catch (Exception e) when (e is COMException or ExternalException) { } if (fromCopy != null) { Last = null; return fromCopy; } }
        if (Last is { } h && DateTime.UtcNow - h.When < TimeSpan.FromMinutes(30))
        {
            if (h.Url == null) { using var stop = CancellationTokenSource.CreateLinkedTokenSource(ct); stop.CancelAfter(9000); try { h.Url = await WebPicture.Find(h.Page, h.Name, h.W, h.H, stop.Token); } catch (Exception e) when (e is HttpRequestException or IOException or OperationCanceledException or InvalidOperationException) { ct.ThrowIfCancellationRequested(); Log.Write("Clicked picture: " + e.Message); } }
            return h.Url == null ? null : WebPicture.Make(h.Url, h.Page, h.Name);
        }
        return fromCopy;
    }
    /// <summary>A picture that was copied in a browser or dragged out of one.</summary>
    public static OnlineImage From(IDataObject d)
    {
        if (d == null) return null; string T(string f) { try { return d.GetDataPresent(f) ? d.GetData(f) switch { string s => s, MemoryStream m => System.Text.Encoding.UTF8.GetString(m.ToArray()), _ => null } : null; } catch (COMException) { return null; } }
        var (url, page, alt) = WebPicture.FromHtml(T(DataFormats.Html)); if (url != null) return WebPicture.Make(url, page, alt); var text = T(DataFormats.UnicodeText); return text is { Length: < 4000 } && WebPicture.FromLink(text) is { } u ? WebPicture.Make(u, null, null) : null;
    }
}
