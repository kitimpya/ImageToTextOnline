using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using Panda.Core;
using Path = System.Windows.Shapes.Path;
namespace Panda.App;

/// <summary>Copies the words out of anything on the screen: a picture in a browser, a WhatsApp photo, a video or a program. The screen is held still while a part of it is chosen.</summary>
public static class ScreenText
{
    delegate bool EachMonitor(IntPtr m, IntPtr dc, ref Native.RECT r, IntPtr l); delegate bool EachWindow(IntPtr h, IntPtr l);
    [DllImport("user32.dll")] static extern bool EnumDisplayMonitors(IntPtr dc, IntPtr clip, EachMonitor f, IntPtr l); [DllImport("user32.dll")] static extern bool EnumWindows(EachWindow f, IntPtr l);
    [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h); [DllImport("user32.dll")] static extern bool IsIconic(IntPtr h); [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
    [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr h, int a, out Native.RECT r, int n); [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr h, int a, out int v, int n);

    static readonly List<Shade> shades = []; static int esc; static bool starting; public static bool Choosing => shades.Count > 0;

    public static async void Start()
    {
        if (starting || Choosing) return; if (Controller.Busy) { Toast.Show("Please wait for the current conversion to finish."); return; } starting = true;
        try
        {
            // the panda and his windows step aside so they are not in the picture
            Ocr.Warm(); PandaWindow.Me.Close_(); Controller.ClearResult(); Toast.Hide(); PandaWindow.Me.Away = true; await Task.Delay(200);
            var windows = Windows(); var screens = new List<Native.RECT>(); EnumDisplayMonitors(0, 0, (IntPtr _, IntPtr _, ref Native.RECT r, IntPtr _) => { screens.Add(r); return true; }, 0);
            foreach (var s in screens) shades.Add(new Shade(s, windows)); Native.GetCursorPos(out var p); foreach (var s in shades) s.Show();
            var here = shades.FirstOrDefault(s => s.Holds(p)) ?? shades.FirstOrDefault(); here?.Activate(); here?.Focus(); esc = HotKeys.Add("Escape", Cancel);
        }
        catch (Exception e) { Log.Write(e); Close(); Toast.Show("The screen could not be read. Please try again."); }
        finally { starting = false; }
    }
    /// <summary>Every open window from front to back, in real screen pixels.</summary>
    static List<Native.RECT> Windows()
    {
        var l = new List<Native.RECT>(); uint me = (uint)Environment.ProcessId;
        EnumWindows((h, _) => { if (IsWindowVisible(h) && !IsIconic(h) && (DwmGetWindowAttribute(h, 14, out int hidden, 4) != 0 || hidden == 0) && DwmGetWindowAttribute(h, 9, out Native.RECT r, 16) == 0 && r.Right - r.Left > 60 && r.Bottom - r.Top > 40) { GetWindowThreadProcessId(h, out var pid); if (pid != me || App.Testing) l.Add(r); } return true; }, 0); return l;
    }
    static void Close() { HotKeys.Remove(esc); esc = 0; foreach (var s in shades.ToList()) s.Close(); shades.Clear(); PandaWindow.Me.Away = false; App.RestSoon(); }
    public static void Cancel() { if (Choosing) Close(); }
    static void Read(byte[] picture) { Close(); _ = Controller.Run(new ConvertJob { Tool = Tools.Get("screen"), Extra = picture }); }

    /// <summary>Puts the text on the clipboard. False when another program is holding it.</summary>
    public static async Task<bool> Copy(string s) { for (int i = 0; i < 6; i++) try { Clipboard.SetText(s); return true; } catch (COMException) { await Task.Delay(60); } return false; }

    /// <summary>One still picture over each monitor. Works in the pixels of that picture, so different display scales do not matter.</summary>
    class Shade : Window
    {
        readonly Native.RECT at; readonly System.Drawing.Bitmap still; readonly List<Rect> windows; readonly Grid root = new() { Background = Brushes.Black }; readonly RectangleGeometry all = new(), hole = new(); readonly Rectangle frame = new() { Stroke = Theme.B("#8B5CF6"), StrokeThickness = 2.5, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top, IsHitTestVisible = false }; Point? from; bool dragging; Rect chosen;
        int W => at.Right - at.Left; int H => at.Bottom - at.Top;
        public bool Holds(Native.POINT p) => p.X >= at.Left && p.X < at.Right && p.Y >= at.Top && p.Y < at.Bottom;

        public Shade(Native.RECT r, List<Native.RECT> open)
        {
            at = r; still = new(W, H, System.Drawing.Imaging.PixelFormat.Format24bppRgb); using (var g = System.Drawing.Graphics.FromImage(still)) g.CopyFromScreen(r.Left, r.Top, 0, 0, still.Size);
            var mine = new Rect(0, 0, W, H); windows = [.. open.Select(w => Rect.Intersect(new Rect(w.Left - r.Left, w.Top - r.Top, w.Right - w.Left, w.Bottom - w.Top), mine)).Where(x => !x.IsEmpty && x.Width > 20 && x.Height > 20)];
            Title = "Copy Screen Text"; WindowStyle = WindowStyle.None; ResizeMode = ResizeMode.NoResize; ShowInTaskbar = false; Topmost = true; WindowStartupLocation = WindowStartupLocation.Manual; Width = Height = 200; FontFamily = Ui.Font; Cursor = Cursors.Cross; Background = Brushes.Black;
            var pic = new Image { Source = Picture(), Stretch = Stretch.Fill }; RenderOptions.SetBitmapScalingMode(pic, BitmapScalingMode.NearestNeighbor); root.Children.Add(pic);
            root.Children.Add(new Path { Fill = Theme.B("#73101018"), Data = new GeometryGroup { FillRule = FillRule.EvenOdd, Children = { all, hole } }, IsHitTestVisible = false }); root.Children.Add(frame);
            root.Children.Add(new Border { Background = Theme.B("#F01F2937"), CornerRadius = new(20), Padding = new(20, 10, 20, 11), Margin = new(12, 26, 12, 0), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Top, IsHitTestVisible = false, Child = Ui.Text("Drag over the words you want, or click a window to read all of it. Esc to cancel.", 15, "#FFFFFF", true, true) }); Content = root;
            SourceInitialized += (_, _) => { Native.ToolWindow(this, false); Fit(); }; Loaded += (_, _) => { Fit(); Native.GetCursorPos(out var p); if (Holds(p)) Hover(new(p.X - at.Left, p.Y - at.Top)); }; DpiChanged += (_, _) => Dispatcher.BeginInvoke(Fit); SizeChanged += (_, _) => { all.Rect = new(0, 0, ActualWidth, ActualHeight); Draw(); }; Closed += (_, _) => still.Dispose();
            MouseLeftButtonDown += (_, e) => { from = Pixel(e); dragging = false; CaptureMouse(); }; MouseMove += (_, e) => Moved(Pixel(e)); MouseLeave += (_, _) => { if (from == null) { chosen = Rect.Empty; Draw(); } }; MouseRightButtonUp += (_, _) => Cancel();
            MouseLeftButtonUp += (_, e) => { if (from == null) return; Moved(Pixel(e)); var area = chosen; from = null; ReleaseMouseCapture(); chosen = area;   /* letting go of the mouse reports one more move */ if (dragging && (chosen.Width < 12 || chosen.Height < 8)) { dragging = false; Hover(Pixel(e)); return; } Take(); };
            LostMouseCapture += (_, _) => { if (from != null) { from = null; dragging = false; } }; KeyDown += (_, e) => { if (e.Key == Key.Escape) Cancel(); else if (e.Key == Key.Enter) Take(); };
        }
        void Fit() => Native.Cover(this, at);
        BitmapSource Picture() { var d = still.LockBits(new(0, 0, W, H), System.Drawing.Imaging.ImageLockMode.ReadOnly, still.PixelFormat); try { var b = BitmapSource.Create(W, H, 96, 96, PixelFormats.Bgr24, null, d.Scan0, d.Stride * H, d.Stride); b.Freeze(); return b; } finally { still.UnlockBits(d); } }
        Point Pixel(MouseEventArgs e) { var p = e.GetPosition(root); return new(Math.Clamp(p.X / Math.Max(1, root.ActualWidth) * W, 0, W), Math.Clamp(p.Y / Math.Max(1, root.ActualHeight) * H, 0, H)); }
        void Moved(Point p) { if (from is not { } f) { Hover(p); return; } if (!dragging && Math.Abs(p.X - f.X) + Math.Abs(p.Y - f.Y) < 8) return; dragging = true; chosen = new Rect(f, p); Draw(); }
        void Hover(Point p) { var w = windows.FirstOrDefault(x => x.Contains(p)); if (w.Width == 0) w = new(0, 0, W, H); if (w == chosen) return; chosen = w; Draw(); }
        void Draw()
        {
            bool on = !chosen.IsEmpty && chosen.Width > 0; double kx = ActualWidth / W, ky = ActualHeight / H; var r = on ? new Rect(chosen.X * kx, chosen.Y * ky, chosen.Width * kx, chosen.Height * ky) : new Rect(0, 0, 0, 0); hole.Rect = r; frame.Visibility = on ? Visibility.Visible : Visibility.Collapsed; frame.Margin = new(r.X, r.Y, 0, 0); frame.Width = r.Width; frame.Height = r.Height;
        }
        void Take()
        {
            if (chosen.IsEmpty || chosen.Width < 1) return; var r = System.Drawing.Rectangle.Intersect(new((int)chosen.X, (int)chosen.Y, (int)Math.Ceiling(chosen.Width), (int)Math.Ceiling(chosen.Height)), new(0, 0, W, H)); if (r.Width < 4 || r.Height < 4) return;
            using var part = still.Clone(r, still.PixelFormat); using var m = new MemoryStream(); part.Save(m, System.Drawing.Imaging.ImageFormat.Png); ScreenText.Read(m.ToArray());
        }
    }
}
