using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
namespace Panda.App;

public static class Native
{
    [StructLayout(LayoutKind.Sequential)] public struct POINT { public int X, Y; }
    [StructLayout(LayoutKind.Sequential)] public struct RECT { public int Left, Top, Right, Bottom; }
    [StructLayout(LayoutKind.Sequential)] struct MONITORINFO { public int Size; public RECT Monitor, Work; public uint Flags; }
    [StructLayout(LayoutKind.Sequential)] struct MSLL { public POINT Pt; public uint Data, Flags, Time; public IntPtr Extra; }
    delegate IntPtr HookProc(int code, IntPtr w, IntPtr l);
    [DllImport("user32.dll")] public static extern bool GetCursorPos(out POINT p);
    [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int cx, int cy, uint f);
    [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")] static extern IntPtr GetLong(IntPtr h, int i);
    [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW")] static extern IntPtr SetLong(IntPtr h, int i, IntPtr v);
    [DllImport("user32.dll")] static extern IntPtr MonitorFromPoint(POINT p, uint f);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern bool GetMonitorInfoW(IntPtr m, ref MONITORINFO i);
    [DllImport("shcore.dll")] static extern int GetDpiForMonitor(IntPtr m, int t, out uint x, out uint y);
    [DllImport("user32.dll", SetLastError = true)] static extern IntPtr SetWindowsHookExW(int id, HookProc p, IntPtr mod, uint thread);
    [DllImport("user32.dll")] static extern bool UnhookWindowsHookEx(IntPtr h);
    [DllImport("user32.dll")] static extern IntPtr CallNextHookEx(IntPtr h, int c, IntPtr w, IntPtr l);
    [DllImport("user32.dll")] static extern IntPtr WindowFromPoint(POINT p);
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern IntPtr GetModuleHandleW(string n);
    [DllImport("user32.dll")] public static extern bool RegisterHotKey(IntPtr h, int id, uint mod, uint vk);
    [DllImport("user32.dll")] public static extern bool UnregisterHotKey(IntPtr h, int id);
    [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h);
    [DllImport("user32.dll")] public static extern uint GetClipboardSequenceNumber();
    [DllImport("shell32.dll")] static extern int SHQueryUserNotificationState(out int s);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern int GetCurrentPackageFullName(ref int n, System.Text.StringBuilder s);
    /// <summary>True for the Microsoft Store version, where Windows itself looks after startup, file types and updates.</summary>
    public static readonly bool Store = IsStore(); static bool IsStore() { int n = 0; return GetCurrentPackageFullName(ref n, null) != 15700; }
    [DllImport("kernel32.dll")] static extern bool SetProcessWorkingSetSize(IntPtr p, IntPtr min, IntPtr max);
    public static void Trim() => SetProcessWorkingSetSize(new IntPtr(-1), new IntPtr(-1), new IntPtr(-1));

    public static IntPtr Handle(Window w) => new WindowInteropHelper(w).EnsureHandle();
    public static void MoveTo(Window w, double x, double y) => SetWindowPos(Handle(w), new IntPtr(-1), (int)Math.Round(x), (int)Math.Round(y), 0, 0, 0x0001 | 0x0010);  // topmost, no resize, no activate
    public static void Cover(Window w, RECT r) => SetWindowPos(Handle(w), new IntPtr(-1), r.Left, r.Top, r.Right - r.Left, r.Bottom - r.Top, 0x0010);
    public static void Raise(Window w) => SetWindowPos(Handle(w), new IntPtr(-1), 0, 0, 0, 0, 0x0001 | 0x0002 | 0x0010);

    /// <summary>Keeps the window out of Alt+Tab and, when asked, stops it taking focus from File Explorer.</summary>
    public static void ToolWindow(Window w, bool noActivate)
    {
        var h = Handle(w); SetLong(h, -20, new IntPtr(GetLong(h, -20).ToInt64() | 0x80 | (noActivate ? 0x08000000L : 0)));
        if (noActivate) HwndSource.FromHwnd(h).AddHook((IntPtr hw, int msg, IntPtr wp, IntPtr lp, ref bool handled) => { if (msg == 0x0021) { handled = true; return new IntPtr(3); } return IntPtr.Zero; });
    }
    public static (RECT Work, double Scale) Monitor(double x, double y)
    {
        var m = MonitorFromPoint(new POINT { X = (int)x, Y = (int)y }, 2); var i = new MONITORINFO { Size = Marshal.SizeOf<MONITORINFO>() }; GetMonitorInfoW(m, ref i);
        return (i.Work, GetDpiForMonitor(m, 0, out var dx, out _) == 0 && dx > 0 ? dx / 96.0 : 1);
    }
    public static bool FullScreenApp() => SHQueryUserNotificationState(out var s) == 0 && s is 3 or 4;

    static IntPtr hook; static HookProc proc;   // kept in a field so it is not garbage collected
    public static void WatchClicks(Action outside)
    {
        if (hook != IntPtr.Zero) return; uint me = (uint)Environment.ProcessId;
        proc = (c, w, l) =>
        {
            if (c >= 0 && (int)w is 0x201 or 0x204 or 0x207) { var p = Marshal.PtrToStructure<MSLL>(l).Pt; GetWindowThreadProcessId(WindowFromPoint(p), out var pid); if (pid != me) Application.Current?.Dispatcher.BeginInvoke(outside); }
            return CallNextHookEx(hook, c, w, l);
        };
        hook = SetWindowsHookExW(14, proc, GetModuleHandleW(null), 0);
    }
    public static void StopWatching() { if (hook != IntPtr.Zero) UnhookWindowsHookEx(hook); hook = IntPtr.Zero; }

    /// <summary>Opens a file or folder with Windows. Web links are limited to http and https.</summary>
    public static void Open(string path) { try { Process.Start(new ProcessStartInfo(path) { UseShellExecute = true }); } catch (Exception e) { Core.Log.Write(e); Toast.Show("Windows has no app to open this file."); } }
    public static void ShowInFolder(string file) { try { Process.Start(new ProcessStartInfo("explorer.exe", $"/select,\"{file}\"")); } catch (Exception e) { Core.Log.Write(e); } }
}

/// <summary>Global keyboard shortcuts such as Ctrl+Alt+P.</summary>
public static class HotKeys
{
    static readonly Dictionary<int, Action> Map = []; static int next = 100; static IntPtr hwnd;
    public static void Init(Window w) { hwnd = Native.Handle(w); HwndSource.FromHwnd(hwnd).AddHook((IntPtr h, int msg, IntPtr wp, IntPtr lp, ref bool handled) => { if (msg == 0x0312 && Map.TryGetValue((int)wp, out var a)) { handled = true; a(); } return IntPtr.Zero; }); }
    public static int Add(string keys, Action a)
    {
        if (!Parse(keys, out var mod, out var vk)) return 0; int id = next++; if (!Native.RegisterHotKey(hwnd, id, mod | 0x4000, vk)) return 0; Map[id] = a; return id;
    }
    public static void Remove(int id) { if (id != 0 && Map.Remove(id)) Native.UnregisterHotKey(hwnd, id); }
    public static bool Parse(string s, out uint mod, out uint vk)
    {
        mod = 0; vk = 0; if (string.IsNullOrWhiteSpace(s)) return false;
        foreach (var p in s.Split('+'))
            switch (p) { case "Ctrl": mod |= 2; break; case "Alt": mod |= 1; break; case "Shift": mod |= 4; break; case "Win": mod |= 8; break; default: if (!Enum.TryParse<System.Windows.Input.Key>(p, out var k)) return false; vk = (uint)System.Windows.Input.KeyInterop.VirtualKeyFromKey(k); break; }
        return vk != 0;
    }
}
