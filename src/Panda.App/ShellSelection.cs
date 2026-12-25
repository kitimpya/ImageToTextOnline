using System.Runtime.InteropServices;
using System.Text;
using Panda.Core;
namespace Panda.App;

/// <summary>Reads the files selected in File Explorer or on the desktop, without touching the clipboard.</summary>
public static class ShellSelection
{
    [ComImport, Guid("6D5140C1-7436-11CE-8034-00AA006009FA"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IServiceProvider { [PreserveSig] int QueryService(ref Guid service, ref Guid riid, [MarshalAs(UnmanagedType.IUnknown)] out object o); }
    [ComImport, Guid("000214E2-0000-0000-C000-000000000046"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IShellBrowser
    {
        [PreserveSig] int GetWindow(out IntPtr h); [PreserveSig] int ContextSensitiveHelp(bool b);
        [PreserveSig] int InsertMenusSB(IntPtr a, IntPtr b); [PreserveSig] int SetMenuSB(IntPtr a, IntPtr b, IntPtr c); [PreserveSig] int RemoveMenusSB(IntPtr a); [PreserveSig] int SetStatusTextSB(IntPtr a); [PreserveSig] int EnableModelessSB(bool b);
        [PreserveSig] int TranslateAcceleratorSB(IntPtr a, ushort b); [PreserveSig] int BrowseObject(IntPtr a, uint b); [PreserveSig] int GetViewStateStream(uint a, out IntPtr b); [PreserveSig] int GetControlWindow(uint a, out IntPtr b); [PreserveSig] int SendControlMsg(uint a, uint b, IntPtr c, IntPtr d, out IntPtr e);
        [PreserveSig] int QueryActiveShellView([MarshalAs(UnmanagedType.IUnknown)] out object view);
    }
    [ComImport, Guid("CDE725B0-CCC9-4519-917E-325D72FAB4CE"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IFolderView
    {
        [PreserveSig] int GetCurrentViewMode(out uint m); [PreserveSig] int SetCurrentViewMode(uint m); [PreserveSig] int GetFolder(ref Guid riid, out IntPtr o); [PreserveSig] int Item(int i, out IntPtr pidl); [PreserveSig] int ItemCount(uint f, out int n);
        [PreserveSig] int Items(uint flags, ref Guid riid, [MarshalAs(UnmanagedType.IUnknown)] out object o);
    }
    [ComImport, Guid("B63EA76D-1F85-456F-A19C-48159EFA858B"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IShellItemArray
    {
        [PreserveSig] int BindToHandler(IntPtr a, ref Guid b, ref Guid c, out IntPtr d); [PreserveSig] int GetPropertyStore(int a, ref Guid b, out IntPtr c); [PreserveSig] int GetPropertyDescriptionList(IntPtr a, ref Guid b, out IntPtr c); [PreserveSig] int GetAttributes(int a, uint b, out uint c);
        [PreserveSig] int GetCount(out uint n); [PreserveSig] int GetItemAt(uint i, out IShellItem item);
    }
    [ComImport, Guid("43826D1E-E718-42EE-BC55-A1E261C37BFE"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IShellItem { [PreserveSig] int BindToHandler(IntPtr a, ref Guid b, ref Guid c, out IntPtr d); [PreserveSig] int GetParent(out IShellItem p); [PreserveSig] int GetDisplayName(uint kind, out IntPtr name); }
    [ComImport, Guid("85CB6900-4D95-11CF-960C-0080C7F4EE85"), InterfaceType(ComInterfaceType.InterfaceIsDual)]
    interface IShellWindows
    {
        int Count { get; } [return: MarshalAs(UnmanagedType.IDispatch)] object Item([MarshalAs(UnmanagedType.Struct)] object index); [return: MarshalAs(UnmanagedType.IUnknown)] object NewEnum(); void Register([MarshalAs(UnmanagedType.IDispatch)] object d, int h, int c, out int cookie); void RegisterPending(int t, ref object l, ref object r, int c, out int cookie); void Revoke(int c); void OnNavigate(int c, ref object l); void OnActivated(int c, [MarshalAs(UnmanagedType.VariantBool)] bool a);
        [return: MarshalAs(UnmanagedType.IDispatch)] object FindWindowSW(ref object loc, ref object root, int cls, out int hwnd, int options);
    }
    [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] static extern IntPtr GetTopWindow(IntPtr h);
    [DllImport("user32.dll")] static extern IntPtr GetWindow(IntPtr h, uint c);
    [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
    [DllImport("user32.dll")] static extern bool IsIconic(IntPtr h);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetClassNameW(IntPtr h, StringBuilder s, int n);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr FindWindowExW(IntPtr p, IntPtr after, string cls, string title);
    internal static string Class(IntPtr h) { var s = new StringBuilder(128); GetClassNameW(h, s, 128); return s.ToString(); }

    /// <summary>Runs on its own thread so a slow or frozen Explorer never freezes the panda.</summary>
    public static Task<List<string>> GetAsync()
    {
        var t = new TaskCompletionSource<List<string>>(); var fg = GetForegroundWindow();
        var th = new Thread(() => { try { t.TrySetResult(Read(fg)); } catch (Exception e) { Log.Write(e); t.TrySetResult([]); } }) { IsBackground = true }; th.SetApartmentState(ApartmentState.STA); th.Start();
        return Task.WhenAny(t.Task, Task.Delay(1500)).ContinueWith(x => t.Task.IsCompletedSuccessfully ? t.Task.Result : []);
    }

    static List<string> Read(IntPtr foreground)
    {
        var sw = (IShellWindows)Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("9BA05972-F6A8-11CF-A442-00A0C90A8F39"))); var cls = Class(foreground);
        if (cls is "Progman" or "WorkerW") return Desktop(sw);
        // the most recently used Explorer window is the first one from the top
        IntPtr top = cls == "CabinetWClass" ? foreground : IntPtr.Zero;
        for (var h = GetTopWindow(IntPtr.Zero); top == IntPtr.Zero && h != IntPtr.Zero; h = GetWindow(h, 2)) if (Class(h) == "CabinetWClass" && IsWindowVisible(h) && !IsIconic(h)) top = h;
        if (top != IntPtr.Zero)
        {
            // Windows 11: every tab reports the same window, so match the tab that is in front
            var tab = FindWindowExW(top, IntPtr.Zero, "ShellTabWindowClass", null); int n = sw.Count;
            for (int i = 0; i < n; i++)
                try
                {
                    var w = sw.Item(i); if (w == null) continue; if (new IntPtr((long)((dynamic)w).HWND) != top) continue; var b = Browser(w); if (b == null) continue;
                    if (tab != IntPtr.Zero && b.GetWindow(out var bh) == 0 && bh != tab) continue; var r = Selected(b); if (r.Count > 0) return r; break;
                }
                catch (Exception e) { Log.Write(e); }
        }
        return Desktop(sw);
    }
    static List<string> Desktop(IShellWindows sw)
    {
        object loc = 0, root = Type.Missing; var d = sw.FindWindowSW(ref loc, ref root, 8, out _, 1); var b = d == null ? null : Browser(d); return b == null ? [] : Selected(b);
    }
    static IShellBrowser Browser(object w)
    {
        if (w is not IServiceProvider sp) return null; var sid = new Guid("4C96BE40-915C-11CF-99D3-00AA004AE837"); var iid = typeof(IShellBrowser).GUID; return sp.QueryService(ref sid, ref iid, out var o) == 0 ? o as IShellBrowser : null;
    }
    static List<string> Selected(IShellBrowser b)
    {
        var r = new List<string>(); if (b.QueryActiveShellView(out var v) != 0 || v is not IFolderView fv) return r; var iid = typeof(IShellItemArray).GUID;
        return fv.Items(1, ref iid, out var o) != 0 || o is not IShellItemArray a ? r : Paths(a);
    }
    internal static List<string> Paths(IShellItemArray a)
    {
        var r = new List<string>(); if (a.GetCount(out var n) != 0) return r;
        for (uint i = 0; i < Math.Min(n, 1000); i++)
        {
            if (a.GetItemAt(i, out var it) != 0 || it.GetDisplayName(0x80058000, out var p) != 0) continue; var s = Marshal.PtrToStringUni(p); Marshal.FreeCoTaskMem(p); if (File.Exists(s)) r.Add(s);
        }
        return r;
    }
}
