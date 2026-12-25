using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Shapes;
using System.Windows.Threading;
using Panda.Core;
using Path = System.Windows.Shapes.Path;
namespace Panda.App;

/// <summary>The panda and its circular menu share one see-through window. Clicks outside the visible shapes pass through.</summary>
public class PandaWindow : Window
{
    public static PandaWindow Me; const double Half = 175, R = 150, Hub = 56;
    readonly Canvas root = new() { Width = Half * 2, Height = Half * 2 }; readonly Canvas wheel = new() { Width = Half * 2, Height = Half * 2, Opacity = 0, Visibility = Visibility.Collapsed };
    readonly Grid hub; readonly Path ring; readonly RotateTransform spin = new(); readonly TranslateTransform hop = new(); readonly RotateTransform sway = new() { CenterX = 56, CenterY = 80 }; readonly TransformGroup move = new(); readonly ScaleTransform wheelScale = new(.7, .7, Half, Half); Path moreGlow;
    public bool IsOpen { get; private set; } public (double X, double Y) Centre { get; private set; } = (400, 400); int escKey; bool hiddenByUser;
    double Idle => Settings.Now.Size / (Hub * 2);

    public PandaWindow()
    {
        Me = this; move.Children.Add(sway); move.Children.Add(hop); Title = "ImageToText Panda"; WindowStyle = WindowStyle.None; AllowsTransparency = true; Background = Brushes.Transparent; ShowInTaskbar = false; Topmost = true; ResizeMode = ResizeMode.NoResize; Width = Height = Half * 2; ShowActivated = false; FontFamily = Ui.Font; WindowStartupLocation = WindowStartupLocation.Manual; Content = root; wheel.RenderTransform = wheelScale; BuildWheel(); root.Children.Add(wheel);
        hub = new Grid { Width = Hub * 2, Height = Hub * 2, Cursor = Cursors.Hand, RenderTransformOrigin = new(.5, .5), RenderTransform = new ScaleTransform(Idle, Idle), Background = null };
        hub.Children.Add(new Ellipse { Fill = Brushes.White, Effect = new DropShadowEffect { BlurRadius = 14, ShadowDepth = 3, Direction = 270, Opacity = .3, Color = Theme.C("#1E1B4B") } });
        var pic = new Image { Source = Ui.PandaPic, RenderTransform = move, Margin = new(.5) }; RenderOptions.SetBitmapScalingMode(pic, BitmapScalingMode.HighQuality); hub.Children.Add(pic); BuildEyes();
        ring = new Path { Data = Geometry.Parse("M56,3 A53,53 0 0 1 109,56"), Width = 112, Height = 112, Stroke = Theme.B("#8B5CF6"), StrokeThickness = 5, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round, RenderTransformOrigin = new(.5, .5), RenderTransform = spin, Visibility = Visibility.Collapsed }; hub.Children.Add(ring);
        AutomationProperties.SetName(hub, "Panda. Click to open the tools"); Canvas.SetLeft(hub, Half - Hub); Canvas.SetTop(hub, Half - Hub); root.Children.Add(hub);
        hub.MouseLeftButtonDown += Down; hub.MouseMove += Move; hub.MouseLeftButtonUp += Up; hub.MouseRightButtonUp += (_, e) => { e.Handled = true; App.ShowTrayMenu(); }; hub.MouseEnter += (_, _) => { if (!IsOpen) { Ui.Scale(hub, Idle * 1.08, 140); LookAround(); } }; hub.MouseLeave += (_, _) => { if (!IsOpen) Ui.Scale(hub, Idle, 140); };
        AllowDrop = true; DragEnter += (_, e) => { if (e.Data.GetDataPresent(DataFormats.FileDrop) && !Online(e.Data)) _ = Open(false); }; DragOver += (_, e) => { e.Effects = e.Data.GetDataPresent(DataFormats.FileDrop) || Online(e.Data) ? DragDropEffects.Copy : DragDropEffects.None; e.Handled = true; };
        Drop += (_, e) => { if (Online(e.Data) && Clicked.From(e.Data) is { } web) { Close_(); ImageSearchWindow.Open(null, web); return; } if (!e.Data.GetDataPresent(DataFormats.FileDrop) && Highlight.From(e.Data) is { } words) { _ = Open(false); Controller.SetText(words); return; } if (Controller.Dropped(e.Data) is { Count: > 0 } f) { Controller.SetFiles(f); var hit = (e.OriginalSource as FrameworkElement)?.Tag as string; if (hit is not null and not "more") { Close_(); Controller.Launch(Tools.Get(hit)); } else { _ = Open(false); ShowMore(); } } };
        SourceInitialized += (_, _) => { Native.ToolWindow(this, true); HotKeys.Init(this); }; Loaded += (_, _) => Restore(); DpiChanged += (_, _) => Dispatcher.BeginInvoke(Reposition, DispatcherPriority.Loaded);
        var t = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2) }; t.Tick += (_, _) => { bool hide = away || hiddenByUser || Native.FullScreenApp(); if (hide == IsVisible) { if (hide) Hide(); else { Show(); Reposition(); } } else if (IsVisible) Native.Raise(this); }; t.Start();
        Microsoft.Win32.SystemEvents.DisplaySettingsChanged += (_, _) => Dispatcher.BeginInvoke(() => Snap(false));
    }

    // ---------- position (always in real screen pixels) ----------
    void Restore() { var a = Native.Monitor(0, 0); Centre = Settings.Now is { X: { } x, Y: { } y } ? (x, y) : (a.Work.Right - 90 * a.Scale, a.Work.Bottom - 110 * a.Scale); Snap(false); }
    public void Reposition() { var k = Native.Monitor(Centre.X, Centre.Y).Scale; Native.MoveTo(this, Centre.X - Half * k, Centre.Y - Half * k); }
    void Snap(bool open)
    {
        var (w, k) = Native.Monitor(Centre.X, Centre.Y); double m = (open ? R + 6 : Settings.Now.Size / 2 + 4) * k; Centre = (Math.Clamp(Centre.X, w.Left + m, Math.Max(w.Left + m, w.Right - m)), Math.Clamp(Centre.Y, w.Top + m, Math.Max(w.Top + m, w.Bottom - m))); Reposition();
    }

    // ---------- click and drag ----------
    Native.POINT start; (double X, double Y) from; bool down, dragged; Task<List<string>> picked;
    void Down(object s, MouseButtonEventArgs e) { Native.GetCursorPos(out start); from = Centre; down = true; dragged = false; picked = IsOpen ? null : ShellSelection.GetAsync(); hub.CaptureMouse(); e.Handled = true; }
    void Move(object s, MouseEventArgs e)
    {
        if (!down) return; Native.GetCursorPos(out var p); double dx = p.X - start.X, dy = p.Y - start.Y; if (!dragged && dx * dx + dy * dy < 49) return; if (!dragged) { dragged = true; Controller.CloseMore(); }
        Centre = (from.X + dx, from.Y + dy); Reposition();
    }
    async void Up(object s, MouseButtonEventArgs e)
    {
        if (!down) return; down = false; hub.ReleaseMouseCapture(); e.Handled = true; if (dragged) { Snap(IsOpen); home = null; Remember(); return; }
        if (IsOpen) { Close_(); return; } var p = picked; await Open(true, p);
    }
    void Remember() { Settings.Now.X = Centre.X; Settings.Now.Y = Centre.Y; Settings.Now.Save(); }

    // ---------- menu ----------
    (double, double)? home;
    /// <summary>True for a picture dragged out of a browser.</summary>
    static bool Online(IDataObject d) => d.GetDataPresent(DataFormats.Html) || d.GetDataPresent("UniformResourceLocatorW") || d.GetDataPresent("text/x-moz-url") || d.GetDataPresent(DataFormats.UnicodeText);
    public async Task Open(bool detect, Task<List<string>> selection = null)
    {
        if (hiddenByUser) SetHidden(false);
        if (!IsOpen)
        {
            IsOpen = true; if (detect) Controller.SetText(null); home = Centre; Snap(true); if (home == Centre) home = null; Refresh(); wheel.Visibility = Visibility.Visible; Ui.Anim(wheel, OpacityProperty, 1, 110, 0); foreach (var p in new[] { ScaleTransform.ScaleXProperty, ScaleTransform.ScaleYProperty }) Ui.Anim(wheelScale, p, 1, 130, .8); Ui.Scale(hub, 1, 130); Native.WatchClicks(Outside); WatchEscape();
        }
        if (!detect) return; Text = Controller.PendingText = Highlight.Get(); _ = ShowText(Text); var p2 = Controller.Pending = selection ?? ShellSelection.GetAsync(); var got = await p2; if (Controller.Pending == p2) { if (Controller.Text == null) Controller.SetFiles(got); else Controller.Pending = null; }
    }
    Task<string> Text;
    /// <summary>When text is highlighted in the browser, the circle turns into its PDF, Word and picture tools.</summary>
    async Task ShowText(Task<string> t) { try { var s = await t; if (Controller.PendingText != t) return; Controller.PendingText = null; if (s != null && IsOpen) Controller.SetText(s); } catch (Exception e) { Log.Write(e); } }
    void Outside() { if (Controller.More is { Pinned: true }) { Controller.RefreshSelectionSoon(); return; } Close_(); }
    public void Close_()
    {
        Controller.CloseMore(); if (!IsOpen) return; IsOpen = false; Native.StopWatching(); HotKeys.Remove(escKey); escKey = 0; Glow(false); Ui.Anim(wheel, OpacityProperty, 0, 90, null, () => { if (!IsOpen) { wheel.Visibility = Visibility.Collapsed; App.RestSoon(); } }); foreach (var p in new[] { ScaleTransform.ScaleXProperty, ScaleTransform.ScaleYProperty }) Ui.Anim(wheelScale, p, .75, 150); Ui.Scale(hub, Idle, 160);
        if (home is { } h) { Centre = h; home = null; Dispatcher.BeginInvoke(() => { if (!IsOpen) Snap(false); }, DispatcherPriority.Background); }
    }
    public void WatchEscape() { if (IsOpen && escKey == 0) escKey = HotKeys.Add("Escape", Close_); }
    public void ReleaseEscape() { HotKeys.Remove(escKey); escKey = 0; }   // the More Tools panel handles Escape itself while it is open
    public void ShowMore() { if (Controller.More != null) { Controller.CloseMore(); return; } Glow(true); Controller.OpenMore(); }
    public void Glow(bool on) { if (moreGlow != null) Ui.Anim(moreGlow, OpacityProperty, on ? 1 : 0, 160); }
    public void Resize() => Ui.Scale(hub, IsOpen ? 1 : Idle, 160);
    bool away; /// <summary>Steps aside for a moment while a part of the screen is chosen.</summary>
    public bool Away { set { away = value; if (value) Hide(); else if (!hiddenByUser) { Show(); Reposition(); } } }
    public void SetHidden(bool h) { hiddenByUser = h; if (h) { Close_(); Hide(); } else { TaskbarHome.Leave(); Show(); Reposition(); } }
    /// <summary>The X sends the panda to the taskbar. Closing him there ends the app.</summary>
    public void Park() { SetHidden(true); TaskbarHome.Go(); if (Settings.Now.Parked) return; Settings.Now.Parked = true; Settings.Now.Save(); Toast.Show("I am on your taskbar. Click me there to come back, or right-click and choose Close window to close me completely."); }
    public bool HiddenByUser => hiddenByUser;
    public void Working(bool on)
    {
        ring.Visibility = on ? Visibility.Visible : Visibility.Collapsed; if (on) spin.BeginAnimation(RotateTransform.AngleProperty, new DoubleAnimation(0, 360, TimeSpan.FromSeconds(1.1)) { RepeatBehavior = RepeatBehavior.Forever }); else spin.BeginAnimation(RotateTransform.AngleProperty, null);
    }
    public void Happy() { if (!Ui.Motion) return; var a = new DoubleAnimationUsingKeyFrames(); int t = 0; foreach (var y in new double[] { 0, -7, 0, -4, 0 }) { a.KeyFrames.Add(new EasingDoubleKeyFrame(y, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(t)), new QuadraticEase { EasingMode = y == 0 ? EasingMode.EaseIn : EasingMode.EaseOut })); t += 130; } hop.BeginAnimation(TranslateTransform.YProperty, a); }

    // ---------- eyes ----------
    // Positions come from the panda picture. At rest the drawn, smiling eyes show; now and then real eyes open and look around.
    readonly Canvas eyes = new() { Width = 112, Height = 112, Opacity = 0, IsHitTestVisible = false }; readonly ScaleTransform lids = new(1, 0, 56, 60); readonly TranslateTransform look = new(); readonly DispatcherTimer blink = new(); static readonly Random Dice = new();
    void BuildEyes()
    {
        const double k = 111 / 444.0; eyes.RenderTransform = move; Ellipse E(double cx, double cy, double rx, double ry, Brush f, Canvas on) { var e = new Ellipse { Width = rx * 2 * k, Height = ry * 2 * k, Fill = f }; Canvas.SetLeft(e, .5 + (cx - rx) * k); Canvas.SetTop(e, .5 + (cy - ry) * k); on.Children.Add(e); return e; }
        foreach (var x in new[] { 156.0, 290 }) E(x, 238, 37, 26, Theme.B("#141418"), eyes); var open = new Canvas { Width = 112, Height = 112, RenderTransform = lids }; var pupils = new Canvas { Width = 112, Height = 112, RenderTransform = look };
        foreach (var x in new[] { 156.0, 290 }) { E(x, 238, 23, 25, Brushes.White, open); E(x, 238, 13, 14, Theme.B("#111114"), pupils); E(x + 3, 233, 4, 4, Brushes.White, pupils); } open.Children.Add(pupils); eyes.Children.Add(open); hub.Children.Add(eyes);
        blink.Tick += (_, _) => { blink.Interval = TimeSpan.FromSeconds(Dice.Next(7, 14)); LookAround(); }; blink.Interval = TimeSpan.FromSeconds(3); IsVisibleChanged += (_, _) => { if (IsVisible && Ui.Motion) blink.Start(); else blink.Stop(); };
    }
    static DoubleAnimationUsingKeyFrames Keys(params (int Ms, double V)[] f) { var a = new DoubleAnimationUsingKeyFrames { FillBehavior = FillBehavior.Stop }; foreach (var (ms, v) in f) a.KeyFrames.Add(new EasingDoubleKeyFrame(v, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(ms)), new SineEase { EasingMode = EasingMode.EaseInOut })); Timeline.SetDesiredFrameRate(a, 24); return a; }
    /// <summary>About three seconds of movement at 24 frames a second, then nothing runs until the next time.</summary>
    public void LookAround()
    {
        if (!Ui.Motion || down) return; int side = Dice.Next(2) == 0 ? 1 : -1;
        eyes.BeginAnimation(OpacityProperty, Keys((0, 0), (90, 1), (3050, 1), (3150, 0))); lids.BeginAnimation(ScaleTransform.ScaleYProperty, Keys((0, 0), (220, 1), (1500, 1), (1580, .08), (1680, 1), (2900, 1), (3100, 0)));
        look.BeginAnimation(TranslateTransform.XProperty, Keys((0, 0), (350, 0), (600, 2.3 * side), (1000, 2.3 * side), (1300, 0), (1750, -2.3 * side), (2100, -2.3 * side), (2500, 0), (3100, 0))); look.BeginAnimation(TranslateTransform.YProperty, Keys((0, 0), (600, 0), (1000, -1.6), (1300, -2), (1750, -.6), (2100, 1.4), (2500, 1), (2800, 0), (3100, 0)));
        sway.BeginAnimation(RotateTransform.AngleProperty, Keys((0, 0), (700, 3.5 * side), (1500, 0), (2000, -3.5 * side), (2900, 0)));
    }

    // ---------- drawing ----------
    static Geometry Sector(int sx, int sy, double inset)
    {
        double g = 2.6 + inset, r = R - 4.5 - inset, e = Math.Sqrt(r * r - g * g); Point P(double x, double y) => new(Half + sx * x, Half + sy * y); var s = new StreamGeometry();
        using (var c = s.Open()) { c.BeginFigure(P(g, g), true, true); c.LineTo(P(g, e), true, true); c.ArcTo(P(e, g), new(r, r), 0, false, sx * sy > 0 ? SweepDirection.Counterclockwise : SweepDirection.Clockwise, true, true); }
        return new CombinedGeometry(GeometryCombineMode.Exclude, s, new EllipseGeometry(new Point(Half, Half), Hub + 1 + inset, Hub + 1 + inset));
    }
    static Geometry Rounded(int sx, int sy) { const double r = 6; var b = Sector(sx, sy, r); var g = Geometry.Combine(b, b.GetWidenedPathGeometry(new Pen(Brushes.Black, r * 2) { LineJoin = PenLineJoin.Round }), GeometryCombineMode.Union, null); g.Freeze(); return g; }
    readonly List<(Path Shape, StackPanel Text, Border Icon, int Slot)> parts = [];
    void BuildWheel()
    {
        wheel.Children.Add(Put(new Ellipse { Width = R * 2, Height = R * 2, Fill = Theme.B("#F8F9FD"), Stroke = Theme.B("#E3E6F0"), StrokeThickness = 1, Effect = new DropShadowEffect { BlurRadius = 20, ShadowDepth = 4, Direction = 270, Opacity = .28, Color = Theme.C("#1E1B4B") } }, Half - R, Half - R));
        // slot, side, colours, icon centre and text centre measured from the design
        Add(0, -1, -1, "#D9FBDD", "#BDF3C6", -62, -84, -80, -40); Add(1, 1, -1, "#CFE8FE", "#AED8FB", 63, -84, 82, -38); Add(2, 1, 1, "#FFD9E6", "#FDC0D4", 83, 48, 62, 92); Add(3, -1, 1, "#E9DBFE", "#D6C0FC", -83, 48, -60, 92);
    }
    static T Put<T>(T e, double x, double y) where T : UIElement { Canvas.SetLeft(e, x); Canvas.SetTop(e, y); return e; }
    void Add(int slot, int sx, int sy, string a, string b, double ix, double iy, double tx, double ty)
    {
        var geo = Rounded(sx, sy); var fill = new LinearGradientBrush(Theme.C(a), Theme.C(b), new Point(sx < 0 ? 1 : 0, sy < 0 ? 1 : 0), new Point(sx < 0 ? 0 : 1, sy < 0 ? 0 : 1)); var p = new Path { Data = geo, Fill = fill, Cursor = Cursors.Hand }; wheel.Children.Add(p);
        if (slot == 3) { moreGlow = new Path { Data = geo, Stroke = Theme.B("#7C3AED"), StrokeThickness = 2.6, Opacity = 0, IsHitTestVisible = false, Effect = new DropShadowEffect { BlurRadius = 16, ShadowDepth = 0, Color = Theme.C("#8B5CF6"), Opacity = .95 } }; wheel.Children.Add(moreGlow); }
        if (slot == 3) AddClose();
        var icon = new Border { Width = 50, Height = 50, IsHitTestVisible = false }; var text = new StackPanel { Width = 108, IsHitTestVisible = false }; wheel.Children.Add(Put(icon, Half + ix - 25, Half + iy - 25)); wheel.Children.Add(Put(text, Half + tx - 54, Half + ty - 19)); parts.Add((p, text, icon, slot));
        p.MouseEnter += (_, _) => { Ui.Anim(p, OpacityProperty, .8, 120); Ui.Scale(icon, 1.12, 140); Ui.Scale(text, 1.04, 140); }; p.MouseLeave += (_, _) => { Ui.Anim(p, OpacityProperty, 1, 140); Ui.Scale(icon, 1, 140); Ui.Scale(text, 1, 140); };
        p.MouseLeftButtonUp += (_, e) => { e.Handled = true; Ui.Scale(icon, 1, 100); if (slot == 3) { ShowMore(); return; } var t = Tools.Get((string)p.Tag); Close_(); Controller.Launch(t); };
        p.MouseRightButtonUp += (_, e) => { e.Handled = true; App.ShowTrayMenu(); };
    }
    /// <summary>A round X on the rim that sends the panda to the taskbar.</summary>
    void AddClose()
    {
        var x = Ui.Glyph(I.Close, 10, "#475569"); x.StrokeThickness = 2.2; var c = new Border { Width = 30, Height = 30, CornerRadius = new(15), Background = Brushes.White, BorderBrush = Theme.B("#E3E6F0"), BorderThickness = new(1), Cursor = Cursors.Hand, Child = x, ToolTip = "Move to the taskbar", Effect = new DropShadowEffect { BlurRadius = 8, ShadowDepth = 1, Direction = 270, Opacity = .25 } }; AutomationProperties.SetName(c, "Move to the taskbar");
        c.MouseEnter += (_, _) => { c.Background = Theme.B("#EF4444"); x.Stroke = Brushes.White; Ui.Scale(c, 1.12, 120); }; c.MouseLeave += (_, _) => { c.Background = Brushes.White; x.Stroke = Theme.B("#475569"); Ui.Scale(c, 1, 120); }; c.MouseLeftButtonUp += (_, e) => { e.Handled = true; Park(); }; wheel.Children.Add(Put(c, Half + 113 - 15, Half - 113 - 15));
    }
    /// <summary>What the circle offers while text is highlighted in a browser.</summary>
    static readonly string[] ForText = ["text-pdf", "text-word", "text-image"];
    public void Refresh()
    {
        foreach (var (shape, text, icon, slot) in parts)
        {
            var t = slot < 3 ? Tools.Get((Controller.Text != null ? ForText : Settings.Now.Wheel)[slot]) : null; string name = t?.Name ?? "More Tools"; shape.Tag = t?.Id ?? "more"; AutomationProperties.SetName(shape, name); shape.ToolTip = t?.Description ?? $"See all {Tools.All.Count} tools";
            icon.Child = t == null ? Icons.Of("grid", Tools.Purple, 46) : Icons.Of(t.Id == "pdf-text" ? "pdftext" : t.Icon, t.Color, 50); text.Children.Clear();
            var w = name.Split(' '); var l1 = w[0]; int i = 1; while (i < w.Length - 1 && (l1 + " " + w[i]).Length <= 11) l1 += " " + w[i++]; string l2 = string.Join(" ", w.Skip(i)); double size = Math.Max(l1.Length, l2.Length) > 11 ? 13 : 16.5;
            foreach (var l in new[] { l1, l2 }) if (l != "") { var tb = Ui.Text(l, size, "#0F1117"); tb.FontWeight = FontWeights.ExtraBold; tb.HorizontalAlignment = HorizontalAlignment.Center; tb.LineHeight = size * 1.12; tb.LineStackingStrategy = LineStackingStrategy.BlockLineHeight; text.Children.Add(tb); }
        }
    }
}
