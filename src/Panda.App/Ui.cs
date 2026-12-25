using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Threading;
using Microsoft.Win32;
using Panda.Core;
using Path = System.Windows.Shapes.Path;
namespace Panda.App;

public static class Theme
{
    public static bool Dark { get; private set; }
    public static Color C(string h) => (Color)ColorConverter.ConvertFromString(h);
    public static SolidColorBrush B(string h) { var b = new SolidColorBrush(C(h)); b.Freeze(); return b; }
    public static void Apply()
    {
        var t = Settings.Now.Theme; Dark = t == "dark"; if (t == "system") try { Dark = Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", "AppsUseLightTheme", 1) is 0; } catch { }
        void S(string k, string light, string dark) => Application.Current.Resources[k] = B(Dark ? dark : light);
        S("Bg", "#FAFFFFFF", "#FA1B2030"); S("Head", "#F5F6FC", "#222839"); S("Text", "#111827", "#F1F5F9"); S("Sub", "#64748B", "#9AA7BD"); S("Border", "#E2E8F0", "#333C52"); S("Card", "#FDFDFF", "#232A3C"); S("Hover", "#F5F3FF", "#2E3550"); S("Pill", "#EEF0F7", "#2B3347"); S("Thumb", "#C4CAD6", "#4A556E"); S("TipBg", "#1F2937", "#0B0F1A"); S("Accent", "#7C3AED", "#A78BFA"); S("Field", "#FFFFFF", "#151A28"); S("FieldLine", "#CBD5E1", "#46516B");
        S("Mint", "#DCFCE7", "#173B2A"); S("Pink", "#FCE7F3", "#432236"); S("LightBlue", "#DBEAFE", "#1C3155"); S("LightGreen", "#D1FAE5", "#133C33"); S("LightOrange", "#FFEDD5", "#452C18"); S("Grey", "#F1F5F9", "#2A3245"); S("LightPurple", "#F3E8FF", "#33265A"); S("Warn", "#FEF3C7", "#463A16");
    }
    /// <summary>The pastel behind a tool or file of this colour.</summary>
    public static string Pastel(string color) => color switch { Tools.Red => "Pink", Tools.Blue or Tools.Sky => "LightBlue", Tools.Orange => "LightOrange", Tools.Purple or Tools.Indigo => "LightPurple", Tools.Green => "Mint", _ => "LightGreen" };
    public static string FilePastel(string f) => System.IO.Path.GetExtension(f).ToLowerInvariant() switch { ".pdf" => "Pink", ".doc" or ".docx" or ".docm" => "LightBlue", ".xls" or ".xlsx" or ".xlsm" or ".csv" or ".tsv" => "LightGreen", ".ppt" or ".pptx" or ".pptm" => "LightOrange", var e when Tools.Get("image-text").Extensions.Contains(e) => "Mint", _ => "Grey" };
}

/// <summary>A flat, rounded button used everywhere in the app.</summary>
public class Tap : Button
{
    public readonly Border Box; public string Normal, Hover_; public FrameworkElement Zoom;
    static readonly ControlTemplate Bare = MakeBare();
    static ControlTemplate MakeBare() { var f = new FrameworkElementFactory(typeof(ContentPresenter)); f.SetValue(ContentPresenter.ContentProperty, new TemplateBindingExtension(ContentControl.ContentProperty)); var t = new ControlTemplate(typeof(Button)) { VisualTree = f }; t.Seal(); return t; }
    public Tap(UIElement child, string name, Action click, string bg = null, string hover = "Hover", double radius = 9, Thickness? pad = null, string tip = null, bool border = false)
    {
        Template = Bare; Cursor = Cursors.Hand; Normal = bg; Hover_ = hover; HorizontalContentAlignment = HorizontalAlignment.Stretch; FocusVisualStyle = null; AutomationProperties.SetName(this, name);
        Box = new Border { CornerRadius = new(radius), Padding = pad ?? new(8, 5, 8, 5), Child = child, RenderTransformOrigin = new(.5, .5), RenderTransform = new ScaleTransform(1, 1), BorderThickness = new(border ? 1 : 1.5), BorderBrush = Brushes.Transparent }; if (border) Box.Bd("Border"); Paint(bg); Content = Box; if (tip != null) { ToolTip = tip; ToolTipService.SetInitialShowDelay(this, 450); }
        Click += (_, _) => click?.Invoke(); void Line(bool on) { if (on) Box.Bd("Accent"); else if (border) Box.Bd("Border"); else Box.BorderBrush = Brushes.Transparent; }
        MouseEnter += (_, _) => { if (Hover_ != null) Paint(Hover_); if (border) Line(true); Ui.Scale(Zoom, 1.09, 120); }; MouseLeave += (_, _) => { Paint(Normal); if (border && !IsKeyboardFocused) Line(false); Ui.Scale(Zoom, 1, 120); };
        PreviewMouseLeftButtonDown += (_, _) => Ui.Scale(Box, .97, 60); PreviewMouseLeftButtonUp += (_, _) => Ui.Scale(Box, 1, 90); MouseLeave += (_, _) => Ui.Scale(Box, 1, 90);
        GotKeyboardFocus += (_, _) => Line(true); LostKeyboardFocus += (_, _) => Line(false); IsEnabledChanged += (_, _) => Opacity = IsEnabled ? 1 : .45;
    }
    public void Paint(string key) { if (key == null) Box.Background = Brushes.Transparent; else if (key[0] == '#') Box.Background = Theme.B(key); else Box.SetResourceReference(Border.BackgroundProperty, key); }
}

public static class Ui
{
    public static readonly FontFamily Font = new(new Uri("pack://application:,,,/"), "./Assets/#Urbanist, Segoe UI");
    public static bool ForceMotion; public static bool Motion => ForceMotion || SystemParameters.ClientAreaAnimation;
    public static void Bd(this Border b, string key) => b.SetResourceReference(Border.BorderBrushProperty, key);
    public static Border Bg(this Border b, string key) { b.SetResourceReference(Border.BackgroundProperty, key); return b; }
    public static TextBlock Text(string s, double size = 13, string color = "Text", bool bold = false, bool wrap = false)
    {
        var t = new TextBlock { Text = s, FontSize = size, FontWeight = bold ? FontWeights.SemiBold : FontWeights.Normal, VerticalAlignment = VerticalAlignment.Center, TextTrimming = wrap ? TextTrimming.None : TextTrimming.CharacterEllipsis, TextWrapping = wrap ? TextWrapping.Wrap : TextWrapping.NoWrap };
        if (color[0] == '#') t.Foreground = Theme.B(color); else t.SetResourceReference(TextBlock.ForegroundProperty, color); return t;
    }
    public static T At<T>(this T e, double l = 0, double t = 0, double r = 0, double b = 0) where T : FrameworkElement { e.Margin = new(l, t, r, b); return e; }
    public static StackPanel Row(params UIElement[] c) { var p = new StackPanel { Orientation = Orientation.Horizontal }; foreach (var x in c) p.Children.Add(x); return p; }
    public static StackPanel Col(params UIElement[] c) { var p = new StackPanel(); foreach (var x in c) if (x != null) p.Children.Add(x); return p; }
    /// <summary>Left and right parts fixed, middle part stretches.</summary>
    public static DockPanel Dock(UIElement left, UIElement mid, UIElement right) { var d = new DockPanel(); if (left != null) { DockPanel.SetDock(left, System.Windows.Controls.Dock.Left); d.Children.Add(left); } if (right != null) { DockPanel.SetDock(right, System.Windows.Controls.Dock.Right); d.Children.Add(right); } d.Children.Add(mid ?? new Border()); return d; }
    public static Tap Pill(string s, Action a, bool primary = false, string tip = null)
    {
        var t = Text(s, 13, primary ? "#FFFFFF" : "Text", primary); t.HorizontalAlignment = HorizontalAlignment.Center; return new Tap(t, s, a, primary ? "#7C3AED" : "Pill", primary ? "#6D28D9" : "Hover", 9, new(13, 7, 13, 8), tip) { Margin = new(0, 0, 7, 7) };
    }
    public static Path Glyph(string data, double size = 18, string color = "Text", bool fill = false)
    {
        var p = new Path { Data = Geometry.Parse(data), Width = size, Height = size, Stretch = Stretch.Uniform, StrokeThickness = 1.6, StrokeLineJoin = PenLineJoin.Round, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round, SnapsToDevicePixels = false };
        if (color[0] == '#') p.Stroke = Theme.B(color); else p.SetResourceReference(Shape.StrokeProperty, color); if (fill) { if (color[0] == '#') p.Fill = Theme.B(color); else p.SetResourceReference(Shape.FillProperty, color); } return p;
    }
    public static Tap IconButton(string data, string tip, Action a, double size = 15) => new(Glyph(data, size), tip, a, null, "Hover", 8, new(8), tip);
    public static void Scale(FrameworkElement e, double to, int ms)
    {
        if (e == null) return; if (e.RenderTransform is not ScaleTransform s || s.IsFrozen) { e.RenderTransformOrigin = new(.5, .5); e.RenderTransform = s = new ScaleTransform(1, 1); }
        Anim(s, ScaleTransform.ScaleXProperty, to, ms); Anim(s, ScaleTransform.ScaleYProperty, to, ms);
    }
    public static void Anim(IAnimatable o, DependencyProperty p, double to, int ms, double? from = null, Action done = null)
    {
        var a = new DoubleAnimation(to, TimeSpan.FromMilliseconds(Motion ? ms : 1)) { From = from, EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } }; if (done != null) a.Completed += (_, _) => done(); o.BeginAnimation(p, a);
    }
    public static TextBox Field(string value = "", bool multi = false) { var t = new TextBox { Text = value, BorderThickness = new(0), Background = Brushes.Transparent, FontSize = 13.5, VerticalContentAlignment = multi ? VerticalAlignment.Top : VerticalAlignment.Center, AcceptsReturn = multi, TextWrapping = multi ? TextWrapping.Wrap : TextWrapping.NoWrap, VerticalScrollBarVisibility = multi ? ScrollBarVisibility.Auto : ScrollBarVisibility.Disabled }; t.SetResourceReference(Control.ForegroundProperty, "Text"); t.SetResourceReference(TextBoxBase.CaretBrushProperty, "Text"); return t; }
    public static Border Frame(UIElement c, double height = double.NaN) { var b = new Border { CornerRadius = new(10), BorderThickness = new(1), Padding = new(10, 6, 8, 6), Height = height, Child = c }.Bg("Field"); b.Bd("FieldLine"); return b; }
    public static StackPanel Labeled(string label, UIElement c) => Col(Text(label, 12, "Sub").At(2, 0, 0, 4), c).At(0, 0, 0, 10);

    /// <summary>A small drop-down menu that matches the app.</summary>
    public static void Menu(FrameworkElement at, IEnumerable<(string Text, bool On, Action Do)> items, bool mouse = false)
    {
        var col = new StackPanel(); var pop = new Popup { PlacementTarget = at, Placement = mouse ? PlacementMode.MousePoint : PlacementMode.Bottom, VerticalOffset = 4, StaysOpen = false, AllowsTransparency = true };
        foreach (var (t, on, a) in items) { if (t == "-") { col.Children.Add(new Border { Height = 1, Margin = new(6, 4, 6, 4) }.Bg("Border")); continue; } col.Children.Add(new Tap(Text(t, 13, on ? "Accent" : "Text", on), t, () => { pop.IsOpen = false; a(); }, null, "Hover", 7, new(11, 6, 18, 7))); }
        var b = new Border { CornerRadius = new(12), BorderThickness = new(1), Padding = new(5), Margin = new(10), MinWidth = 150, Child = new ScrollViewer { MaxHeight = 380, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Content = col }, Effect = Shadow(14, .2) }.Bg("Bg"); b.Bd("Border"); System.Windows.Documents.TextElement.SetFontFamily(b, Font); pop.Child = b; pop.IsOpen = true;
    }
    public static Tap Choice(IList<(string Key, string Name)> items, string key, Action<string> set)
    {
        var label = Text(items.FirstOrDefault(i => i.Key == key).Name ?? "", 13); Tap b = null; b = new Tap(Dock(null, label, Glyph(I.Down, 9, "Sub").At(8)), "Choose", () => Menu(b, items.Select(i => (i.Name, i.Key == key, (Action)(() => { key = i.Key; label.Text = i.Name; set(key); })))), "Pill", "Hover", 9, new(12, 7, 12, 8)); return b;
    }
    public static Tap Toggle(string text, bool on, Action<bool> set, string sub = null)
    {
        var knob = new Border { Width = 14, Height = 14, CornerRadius = new(7), Background = Brushes.White, VerticalAlignment = VerticalAlignment.Center }; var track = new Border { Width = 36, Height = 20, CornerRadius = new(10), Padding = new(3, 0, 3, 0), Child = knob }; Tap b = null;
        void Draw() { knob.HorizontalAlignment = on ? HorizontalAlignment.Right : HorizontalAlignment.Left; track.Bg(on ? "Accent" : "Thumb"); if (b != null) AutomationProperties.SetItemStatus(b, on ? "On" : "Off"); }
        b = new Tap(Dock(null, Col(Text(text), sub == null ? null : Text(sub, 11.5, "Sub", false, true)), track), text, () => { on = !on; Draw(); set(on); }, null, "Hover", 9, new(6, 7, 6, 7)); Draw(); return b;
    }
    public static DropShadowEffect Shadow(double blur = 22, double op = .22) => new() { BlurRadius = blur, ShadowDepth = 3, Direction = 270, Opacity = op, Color = Theme.C("#1E1B4B") };
    public static string Size(long b) => b < 1024 ? $"{b} bytes" : b < 1048576 ? $"{b / 1024.0:0} KB" : $"{b / 1048576.0:0.0} MB";
    public static BitmapImage Bitmap(byte[] d) { var b = new BitmapImage(); b.BeginInit(); b.CacheOption = BitmapCacheOption.OnLoad; b.StreamSource = new MemoryStream(d); b.EndInit(); b.Freeze(); return b; }
    public static BitmapImage PandaPic { get; } = new(new Uri("pack://application:,,,/Assets/panda.png"));
}

/// <summary>Line icons drawn for this app.</summary>
public static class I
{
    public const string Close = "M0,0 L10,10 M10,0 L0,10", Search = "M7,1 A6,6 0 1 1 6.99,1 M11.4,11.4 L16,16", Down = "M0,0 L5,5 L10,0", Star = "M9,0.8 L11.5,6 L17.2,6.8 L13,10.7 L14.1,16.4 L9,13.6 L3.9,16.4 L5,10.7 L0.8,6.8 L6.5,6 Z",
        Pin = "M10,1 L16,7 L13.6,7.8 L10.6,10.8 L10.2,14 L3,6.8 L6.2,6.4 L9.2,3.4 Z M6.4,10.6 L1,16", History = "M2.2,5 A7.2,7.2 0 1 1 1.4,9 M2,1.4 L2,5.2 L5.8,5.2 M8.6,4.8 L8.6,9 L11.4,10.8", Gear = "M8.5,5.6 A2.9,2.9 0 1 1 8.49,5.6 M8.5,0.8 L8.5,3 M8.5,14 L8.5,16.2 M0.8,8.5 L3,8.5 M14,8.5 L16.2,8.5 M3.05,3.05 L4.6,4.6 M12.4,12.4 L13.95,13.95 M3.05,13.95 L4.6,12.4 M12.4,4.6 L13.95,3.05 M8.5,3 A5.5,5.5 0 1 1 8.49,3",
        Check = "M0,6 L5,11 L14,0", Up = "M0,5 L5,0 L10,5", Drop = "M8,0 L8,10 M4,6 L8,10 L12,6 M0,11 L0,15 L16,15 L16,11", Sort = "M0,1 L12,1 M0,6 L8,6 M0,11 L4,11", Alert = "M8,1 L16,15 L0,15 Z M8,6 L8,10 M8,12.4 L8,12.5";
}

/// <summary>Base for every floating window: rounded, shadowed, no title bar, draggable, fades in.</summary>
public class Floating : Window
{
    protected readonly Border Panel; readonly TranslateTransform slide = new(); public const double Edge = 18; bool closing;
    public Floating(double width, string title)
    {
        Title = title; WindowStyle = WindowStyle.None; AllowsTransparency = true; Background = Brushes.Transparent; ShowInTaskbar = false; Topmost = true; ResizeMode = ResizeMode.NoResize; Width = width + Edge * 2; FontFamily = Ui.Font; FontSize = 13; UseLayoutRounding = true; WindowStartupLocation = WindowStartupLocation.Manual; TextOptions.SetTextFormattingMode(this, TextFormattingMode.Ideal);
        Panel = new Border { CornerRadius = new(20), BorderThickness = new(1), Margin = new(Edge), RenderTransform = slide, Opacity = 0 }.Bg("Bg"); Panel.Bd("Border");
        var back = new Grid { Opacity = 0, CacheMode = new BitmapCache(), Children = { new Border { CornerRadius = new(20), Margin = new(Edge), Effect = Ui.Shadow() }.Bg("Bg") } }; back.SetBinding(OpacityProperty, new System.Windows.Data.Binding("Opacity") { Source = Panel }); back.RenderTransform = slide; Content = new Grid { Children = { back, Panel } };  // the shadow is drawn once on its own layer, which keeps text sharp and movement smooth
        SourceInitialized += (_, _) => Native.ToolWindow(this, false);
    }
    protected UIElement Header(string title, Action close, UIElement icon = null, UIElement extra = null)
    {
        var right = Ui.Row(); if (extra != null) right.Children.Add(extra); right.Children.Add(Ui.IconButton(I.Close, "Close", close, 12)); var t = Ui.Text(title, 18, "Text", true); var h = new Border { Padding = new(18, 9, 12, 9), CornerRadius = new(19, 19, 0, 0), BorderThickness = new(0, 0, 0, 1), Child = Ui.Dock(icon, icon == null ? t : t.At(12), right) }.Bg("Head"); h.Bd("Border");
        h.MouseLeftButtonDown += (_, e) => { if (e.ButtonState == MouseButtonState.Pressed) try { DragMove(); } catch (InvalidOperationException) { } }; return h;
    }
    public void Appear(int ms = 110, double from = 14) { Ui.Anim(Panel, OpacityProperty, 1, ms, 0); Ui.Anim(slide, TranslateTransform.XProperty, 0, ms, from); }
    public void Dismiss(Action then = null) { if (closing) return; closing = true; IsHitTestVisible = false; Ui.Anim(Panel, OpacityProperty, 0, 80, null, () => { Close(); then?.Invoke(); }); }
    /// <summary>Places the window beside the panda on the panda's own monitor.</summary>
    public void Beside(double radius, double height = 0)
    {
        if (Ready.Quiet) return; var (cx, cy) = PandaWindow.Me.Centre; var (wk, k) = Native.Monitor(cx, cy); MaxHeight = Math.Max(300, (wk.Bottom - wk.Top) / k + Edge * 2 - 8); if (height > 0) Height = Math.Min(height + Edge * 2, MaxHeight);
        void Put() { double h = (height > 0 ? Height : ActualHeight) * k, w = Width * k, e = Edge * k; var (x, y) = Place.Beside(wk.Left, wk.Top, wk.Right, wk.Bottom, cx, cy, radius * k, w - 2 * e, h - 2 * e); Native.MoveTo(this, x - e, y - e); }
        Native.Handle(this); Put(); if (!IsVisible) Show(); UpdateLayout(); Put(); if (Panel.Opacity < .5) Appear(110, Place.Beside(wk.Left, wk.Top, wk.Right, wk.Bottom, cx, cy, radius * k, (Width - 2 * Edge) * k, 100).X > cx ? -14 : 14);
    }
}

public static class Toast
{
    static Window last;
    public static void Hide() => last?.Close();
    public static void Show(string text)
    {
        last?.Close(); var b = new Border { CornerRadius = new(18), Background = Theme.B("#F01F2937"), Padding = new(16, 8, 16, 9), Margin = new(12), Opacity = 0, Child = Ui.Text(text, 13, "#FFFFFF", false, true) }; var w = new Window { WindowStyle = WindowStyle.None, AllowsTransparency = true, Background = Brushes.Transparent, ShowInTaskbar = false, Topmost = true, ShowActivated = false, SizeToContent = SizeToContent.WidthAndHeight, MaxWidth = 380, FontFamily = Ui.Font, Content = b, IsHitTestVisible = false }; last = w; w.Closed += (_, _) => { if (last == w) last = null; };
        Native.ToolWindow(w, true); var (cx, cy) = PandaWindow.Me.Centre; var (wk, k) = Native.Monitor(cx, cy); w.Show(); w.UpdateLayout(); Native.MoveTo(w, Math.Clamp(cx - w.ActualWidth * k / 2, wk.Left, wk.Right - w.ActualWidth * k), Math.Clamp(cy + (PandaWindow.Me.IsOpen ? 155 : 46) * k, wk.Top, wk.Bottom - w.ActualHeight * k));
        Ui.Anim(b, UIElement.OpacityProperty, 1, 150, 0); var t = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2.6) }; t.Tick += (_, _) => { t.Stop(); Ui.Anim(b, UIElement.OpacityProperty, 0, 200, null, () => { if (last == w) w.Close(); }); }; t.Start();
    }
}
