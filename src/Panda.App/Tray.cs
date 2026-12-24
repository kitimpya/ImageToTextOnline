using System.Runtime.InteropServices;
using System.Windows.Interop;
using Panda.Core;
namespace Panda.App;

/// <summary>The icon beside the clock and its menu, made directly with Windows so no extra library is needed.</summary>
public static class Tray
{
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct NOTIFYICONDATA { public int Size; public IntPtr Hwnd; public int Id, Flags, Message; public IntPtr Icon; [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string Tip; public int State, StateMask; [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 256)] public string Info; public int Version; [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 64)] public string InfoTitle; public int InfoFlags; public Guid Item; public IntPtr Balloon; }
    [DllImport("shell32.dll", CharSet = CharSet.Unicode)] static extern bool Shell_NotifyIconW(int msg, ref NOTIFYICONDATA d);
    [DllImport("shell32.dll", CharSet = CharSet.Unicode)] static extern uint ExtractIconExW(string f, int i, IntPtr[] large, IntPtr[] small, uint n);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int RegisterWindowMessageW(string s);
    [DllImport("user32.dll")] static extern bool DestroyIcon(IntPtr h);
    [DllImport("user32.dll")] static extern IntPtr CreatePopupMenu();
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern bool AppendMenuW(IntPtr m, uint f, IntPtr id, string s);
    [DllImport("user32.dll")] static extern int TrackPopupMenuEx(IntPtr m, uint f, int x, int y, IntPtr h, IntPtr p);
    [DllImport("user32.dll")] static extern bool DestroyMenu(IntPtr m);
    [DllImport("user32.dll")] static extern bool PostMessageW(IntPtr h, int m, IntPtr w, IntPtr l);
    const int Msg = 0x8001; static NOTIFYICONDATA data; static bool on; static int restarted;

    public static void Add(IntPtr hwnd)
    {
        if (data.Size == 0)
        {
            var small = new IntPtr[1]; ExtractIconExW(Environment.ProcessPath, 0, null, small, 1); data = new() { Size = Marshal.SizeOf<NOTIFYICONDATA>(), Hwnd = hwnd, Id = 1, Flags = 7, Message = Msg, Icon = small[0], Tip = "ImageToText Panda", Info = "", InfoTitle = "" }; restarted = RegisterWindowMessageW("TaskbarCreated");
            HwndSource.FromHwnd(hwnd).AddHook((IntPtr h, int m, IntPtr w, IntPtr l, ref bool handled) =>
            {
                if (m == restarted && on) Shell_NotifyIconW(0, ref data);   // Explorer restarted
                if (m == Msg) { handled = true; int e = (int)l & 0xFFFF; if (e == 0x0202) _ = PandaWindow.Me.Open(true); else if (e == 0x0205) App.ShowTrayMenu(); }
                return IntPtr.Zero;
            });
        }
        on = Shell_NotifyIconW(0, ref data); if (!on) Log.Write("The tray icon could not be added");
    }
    public static void Remove() { if (!on) return; on = false; Shell_NotifyIconW(2, ref data); if (data.Icon != IntPtr.Zero) DestroyIcon(data.Icon); }
    public static void Menu(IntPtr hwnd, List<(string Text, bool Checked, Action Do)> items)
    {
        var m = CreatePopupMenu(); for (int i = 0; i < items.Count; i++) AppendMenuW(m, items[i].Text == "-" ? 0x800u : items[i].Checked ? 8u : 0u, new IntPtr(i + 1), items[i].Text == "-" ? null : items[i].Text);
        Native.GetCursorPos(out var p); Native.SetForegroundWindow(hwnd); int pick = TrackPopupMenuEx(m, 0x0100 | 0x0002, p.X, p.Y, hwnd, IntPtr.Zero); DestroyMenu(m); PostMessageW(hwnd, 0, IntPtr.Zero, IntPtr.Zero);
        if (pick > 0) System.Windows.Application.Current.Dispatcher.BeginInvoke(items[pick - 1].Do);
    }
}
