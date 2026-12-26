using System.Security.Cryptography;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using Microsoft.Win32;
using Panda.Core;
using Path = System.IO.Path;
namespace Panda.App;

/// <summary>Signatures kept for next time. Windows encrypts them so only this Windows user can open them.</summary>
public static class SavedSignatures
{
    static string Dir => Path.Combine(Paths.Data, "signatures");
    public static List<(string File, byte[] Png)> All()
    {
        var r = new List<(string, byte[])>(); if (!Directory.Exists(Dir)) return r; foreach (var f in Directory.GetFiles(Dir, "*.bin").OrderByDescending(File.GetLastWriteTimeUtc).Take(6)) try { r.Add((f, ProtectedData.Unprotect(File.ReadAllBytes(f), null, DataProtectionScope.CurrentUser))); } catch (Exception e) when (e is CryptographicException or IOException) { Log.Write(e); } return r;
    }
    public static void Add(byte[] png) { try { if (All().Any(x => x.Png.AsSpan().SequenceEqual(png))) return; Directory.CreateDirectory(Dir); File.WriteAllBytes(Path.Combine(Dir, Guid.NewGuid().ToString("N") + ".bin"), ProtectedData.Protect(png, null, DataProtectionScope.CurrentUser)); } catch (Exception e) when (e is CryptographicException or IOException or UnauthorizedAccessException) { Log.Write(e); Toast.Show("The signature could not be saved for next time."); } }
    public static void Delete(string f) { try { File.Delete(f); } catch (IOException e) { Log.Write(e); } }
}

/// <summary>Draw, type or upload a signature.</summary>
public class SignatureDialog : Floating
{
    public byte[] Png; string color = "#111827"; int tab; bool keep = true; readonly Border body = new(); readonly StackPanel tabs = Ui.Row(), colors = Ui.Row();
    readonly List<List<Ink.Dot>> strokes = []; readonly Canvas pad = new() { Background = Brushes.Transparent, Cursor = Cursors.Pen, ClipToBounds = true }; readonly System.Diagnostics.Stopwatch clock = System.Diagnostics.Stopwatch.StartNew(); List<Ink.Dot> now; readonly TextBox name = Ui.Field(), arab = Ui.Field(); int font, turn, kind; Border spelled; readonly StackPanel kinds = Ui.Row(), weights = Ui.Row(); float weight = Signature.Medium; byte[] photo;

    public SignatureDialog() : base(600, "Your signature")
    {
        SizeToContent = SizeToContent.Height; var row = Ui.Row(Ui.Pill("Use signature", Use, true), Ui.Pill("Cancel", () => End(false))); row.HorizontalAlignment = HorizontalAlignment.Right; row.Margin = new(0, 6, -7, -7); var saved = new StackPanel(); Saved(saved);
        Panel.Child = Ui.Col(Header("Your signature", () => End(false), Icons.Of(Tools.Get("sign"), 24)), new Border { Padding = new(18, 12, 18, 16), Child = Ui.Col(saved, Ui.Dock(null, tabs, colors), body.At(0, 10, 0, 4), Ui.Toggle("Keep it for next time", keep, on => keep = on, "Encrypted, and only on this computer"), row) }); PreviewKeyDown += (_, e) => { if (e.Key == Key.Escape) { e.Handled = true; End(false); } else if (e.Key == Key.Enter && e.OriginalSource is not Button) { e.Handled = true; Use(); } else if (e.Key == Key.Z && Keyboard.Modifiers == ModifierKeys.Control && tab == 0) { e.Handled = true; Undo(); } };
        pad.PreviewStylusSystemGesture += (_, e) => e.Handled = true; Stylus.SetIsPressAndHoldEnabled(pad, false); pad.MouseLeftButtonDown += (_, e) => { pad.CaptureMouse(); now = []; strokes.Add(now); Dot(e); }; pad.MouseMove += (_, e) => { if (now != null) Dot(e); }; pad.MouseLeftButtonUp += (_, e) => { if (now == null) return; Dot(e); now = null; pad.ReleaseMouseCapture(); Redraw(); }; pad.LostMouseCapture += (_, _) => { if (now != null) { now = null; Redraw(); } };
        arab.FlowDirection = FlowDirection.RightToLeft; name.TextChanged += (_, _) => { arab.Text = Signature.InArabic(name.Text); if (tab == 1) Styles(); }; arab.TextChanged += (_, _) => { if (tab == 1 && kind == 1) Styles(); }; Loaded += (_, _) => { var (cx, cy) = PandaWindow.Me.Centre; var (w, k) = Native.Monitor(cx, cy); Native.MoveTo(this, (w.Left + w.Right - ActualWidth * k) / 2, (w.Top + w.Bottom - ActualHeight * k) / 2); Appear(); Activate(); }; Tabs();
    }
    bool modal; public byte[] Get() { modal = true; return ShowDialog() == true ? Png : null; }
    void End(bool ok) { if (modal) DialogResult = ok; else Close(); }
    void Saved(StackPanel p)
    {
        p.Children.Clear(); var all = SavedSignatures.All(); if (all.Count == 0) return; var w = new WrapPanel(); foreach (var (f, png) in all) { var x = Ui.IconButton(I.Close, "Delete this signature", () => { SavedSignatures.Delete(f); Saved(p); }, 7); x.HorizontalAlignment = HorizontalAlignment.Right; x.VerticalAlignment = VerticalAlignment.Top; w.Children.Add(new Grid { Margin = new(0, 0, 8, 8), Children = { new Tap(new Image { Source = Ui.Bitmap(png), Width = 104, Height = 40, Stretch = Stretch.Uniform }, "Use this saved signature", () => { Png = png; End(true); }, "#FFFFFF", "#F5F3FF", 10, new(8, 6, 8, 6), "Click to use", true), x } }); }
        p.Children.Add(Ui.Col(Ui.Text("Saved", 12, "Sub").At(2, 0, 0, 5), w)); p.Margin = new(0, 0, 0, 4);
    }
    void Tabs()
    {
        tabs.Children.Clear(); string[] n = ["Draw", "Type", "Photo"]; for (int i = 0; i < 3; i++) { int k = i; tabs.Children.Add(new Tap(Ui.Text(n[i], 13, i == tab ? "#FFFFFF" : "Text", i == tab), n[i], () => { tab = k; Tabs(); }, i == tab ? "#7C3AED" : "Pill", i == tab ? "#7C3AED" : "Hover", 10, new(16, 5, 16, 6)) { Margin = new(0, 0, 8, 0) }); }
        colors.Children.Clear(); if (tab < 2) foreach (var (c, t) in new[] { ("#111827", "Black"), ("#1D4ED8", "Blue"), ("#B91C1C", "Red") }) colors.Children.Add(new Tap(new Ellipse { Width = 18, Height = 18, Fill = Theme.B(c) }, t, () => { color = c; Tabs(); }, c == color ? "Pill" : null, "Hover", 14, new(5), t));
        pad.Children.Clear(); if (pad.Parent is Grid g) g.Children.Remove(pad); if (name.Parent is Border b) b.Child = null; if (arab.Parent is Border b2) b2.Child = null; if (kinds.Parent is Panel kp) kp.Children.Remove(kinds); if (weights.Parent is Panel wp) wp.Children.Remove(weights);
        if (tab == 0)
        {
            var clear = Ui.Row(new Tap(Ui.Text("Undo", 12, "#64748B"), "Undo", Undo, null, "#F1F5F9", 7, new(8, 3, 8, 4)), new Tap(Ui.Text("Clear", 12, "#64748B"), "Clear", () => { strokes.Clear(); Redraw(); }, null, "#F1F5F9", 7, new(8, 3, 8, 4))); clear.HorizontalAlignment = HorizontalAlignment.Right; clear.VerticalAlignment = VerticalAlignment.Top; clear.Margin = new(4);
            var line = new Rectangle { Height = 1, Fill = Theme.B("#CBD5E1"), VerticalAlignment = VerticalAlignment.Bottom, Margin = new(30, 0, 30, 44), IsHitTestVisible = false }; var tip = Ui.Text("Sign here with your mouse, pen or finger", 12, "#94A3B8"); tip.HorizontalAlignment = HorizontalAlignment.Center; tip.VerticalAlignment = VerticalAlignment.Bottom; tip.Margin = new(0, 0, 0, 18); tip.IsHitTestVisible = false; body.Child = Paper(new Grid { Height = 180, Children = { line, tip, pad, clear } }, 0); Redraw();
        }
        else if (tab == 1) { styles = new() { Columns = 3 }; spelled = new() { Child = Ui.Col(Ui.Text("In Arabic. Change the spelling here if it is not how you write it.", 12, "Sub").At(2, 0, 0, 4), Ui.Frame(arab)), Margin = new(0, 0, 0, 8) }; body.Child = Ui.Col(Ui.Frame(name).At(0, 0, 0, 8), Ui.Dock(null, kinds, weights).At(0, 0, 0, 8), spelled, new ScrollViewer { Content = styles, Height = 330, VerticalScrollBarVisibility = ScrollBarVisibility.Auto }); Kinds(); Styles(); name.Focus(); }
        else { var pic = new Grid { Height = 150 }; if (photo != null) pic.Children.Add(new Image { Source = Ui.Bitmap(photo), Margin = new(16), Stretch = Stretch.Uniform }); else { var t = Ui.Text("Sign white paper with a dark pen, take a photo and choose it here.\nThe paper is removed for you.", 13, "#64748B", false, true); t.TextAlignment = TextAlignment.Center; t.HorizontalAlignment = HorizontalAlignment.Center; pic.Children.Add(t); } var pick = Ui.Pill("Choose a photo", Pick); pick.HorizontalAlignment = HorizontalAlignment.Center; pick.Margin = new(0, 8, 0, 0); body.Child = Ui.Col(Paper(pic, 0), pick); }
    }
    static Border Paper(UIElement c, double pad) { var b = new Border { CornerRadius = new(12), Background = Brushes.White, BorderThickness = new(1), Padding = new(pad), Child = c }; b.Bd("FieldLine"); return b; }
    System.Windows.Controls.Primitives.UniformGrid styles;
    /// <summary>The alphabet on the left and the thickness of the pen on the right.</summary>
    void Kinds()
    {
        kinds.Children.Clear(); weights.Children.Clear(); void Add(StackPanel to, string t, bool on, Action go) => to.Children.Add(new Tap(Ui.Text(t, 12, on ? "Accent" : "Sub", on), t, () => { go(); Kinds(); Styles(); }, on ? "Pill" : null, "Hover", 9, new(12, 4, 12, 5)) { Margin = new(0, 0, 4, 0) });
        Add(kinds, "English", kind == 0, () => kind = 0); Add(kinds, "Arabic عربي", kind == 1, () => kind = 1); foreach (var (t, w) in new[] { ("Thin", Signature.Thin), ("Medium", Signature.Medium), ("Bold", Signature.Bold) }) Add(weights, t, weight == w, () => weight = w);
    }
    /// <summary>The name as it will be signed: in Arabic letters when that kind is chosen.</summary>
    string Signed => kind == 1 && !Signature.IsArabic(name.Text) ? arab.Text.Trim() : name.Text.Trim();
    /// <summary>Twenty ways to sign the typed name. They are drawn in the background so typing never waits.</summary>
    void Styles()
    {
        int me = ++turn; bool own = Signature.IsArabic(name.Text); kinds.Visibility = own ? Visibility.Hidden : Visibility.Visible; spelled.Visibility = kind == 1 && !own && name.Text.Trim() != "" ? Visibility.Visible : Visibility.Collapsed; float pen = weight; string n = Signed, show = n == "" ? kind == 1 ? "اسمك" : "Your Name" : n, ink = n == "" ? "#CBD5E1" : color; bool fresh = styles.Children.Count != Signature.Count;
        for (int i = 0; i < Signature.Count; i++)
        {
            int k = i; if (fresh) { var pic = new Image { Stretch = Stretch.Uniform, StretchDirection = StretchDirection.DownOnly, Height = 74 }; RenderOptions.SetBitmapScalingMode(pic, BitmapScalingMode.HighQuality); styles.Children.Add(new Tap(pic, "Signature " + (i + 1), () => { font = k; Mark(); }, "#FFFFFF", "#FAF8FF", 12, new(10, 7, 10, 7), null, true) { Margin = new(0, 0, i % 3 == 2 ? 0 : 7, 7), Tag = pic }); }
            var im = (Image)((Tap)styles.Children[k]).Tag; Task.Run(() => { var d = Signature.Png(show, k, ink, 460, pen); var b = d == null ? null : Ui.Bitmap(d); Dispatcher.BeginInvoke(() => { if (me == turn) im.Source = b; }); });
        }
        Mark();
    }
    void Mark() { for (int i = 0; i < styles.Children.Count; i++) { var b = ((Tap)styles.Children[i]).Box; b.BorderThickness = new(i == font ? 2 : 1); b.Bd(i == font ? "Accent" : "FieldLine"); } }
    void Pick() { var d = new OpenFileDialog { Title = "Choose a photo of your signature", Filter = "Pictures|" + string.Join(";", Tools.Get("image-text").Extensions.Select(e => "*" + e)) }; if (d.ShowDialog(this) != true) return; try { photo = Ink.CutOut(d.FileName); } catch (Exception e) { Toast.Show(Runner.Explain(e)); } Tabs(); }
    void Dot(MouseEventArgs e) { var p = e.GetPosition(pad); if (now.Count > 0 && Math.Abs(now[^1].X - p.X) + Math.Abs(now[^1].Y - p.Y) < 1.2) return; now.Add(new(p.X, p.Y, clock.Elapsed.TotalMilliseconds)); if (now.Count > 1) { var a = now[^2]; pad.Children.Add(new System.Windows.Shapes.Line { X1 = a.X, Y1 = a.Y, X2 = p.X, Y2 = p.Y, Stroke = Theme.B(color), StrokeThickness = 2.6, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round, IsHitTestVisible = false }); } }
    void Undo() { if (strokes.Count > 0) strokes.RemoveAt(strokes.Count - 1); Redraw(); }
    /// <summary>Shows the finished ink: the same smooth picture that goes on the page.</summary>
    void Redraw()
    {
        pad.Children.Clear(); var v = new DrawingVisual(); using (var c = v.RenderOpen()) foreach (var s in strokes) { var b = Ink.Smooth(s); if (b.Count > 0) c.DrawEllipse(Theme.B(color), null, new(b[0].X, b[0].Y), b[0].R, b[0].R); for (int i = 1; i < b.Count; i++) c.DrawLine(new Pen(Theme.B(color), b[i].R + b[i - 1].R) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round }, new(b[i - 1].X, b[i - 1].Y), new(b[i].X, b[i].Y)); } pad.Children.Add(new Host(v));
    }
    class Host : FrameworkElement { readonly Visual v; public Host(Visual v) { this.v = v; AddVisualChild(v); IsHitTestVisible = false; } protected override int VisualChildrenCount => 1; protected override Visual GetVisualChild(int i) => v; }
    void Use()
    {
        Png = tab == 0 ? strokes.Count == 0 ? null : Ink.ToPng(strokes, color) : tab == 1 ? Signed == "" ? null : Signature.Png(Signed, font, color, 1800, weight) : photo; if (Png == null) { Toast.Show(tab == 0 ? "Please draw your signature first." : tab == 1 ? name.Text.Trim() == "" ? "Please type your name first." : "Please type the name in English letters, or use Draw." : "Please choose a photo first."); return; } if (keep) SavedSignatures.Add(Png); End(true);
    }
    /// <summary>Text as a sharp, see-through picture, cut to the ink.</summary>
    public static byte[] Words(string s, FontFamily f, double size, string color)
    {
        var t = new FormattedText(s, System.Globalization.CultureInfo.CurrentCulture, FlowDirection.LeftToRight, new Typeface(f, FontStyles.Normal, FontWeights.Normal, FontStretches.Normal), size, Theme.B(color), 1); var g = t.BuildGeometry(new(0, 0)); var b = g.Bounds; if (b.IsEmpty) return null; double k = Math.Min(4, 3000 / Math.Max(b.Width, b.Height)); var v = new DrawingVisual(); using (var c = v.RenderOpen()) { c.PushTransform(new ScaleTransform(k, k)); c.PushTransform(new TranslateTransform(2 - b.X, 2 - b.Y)); c.DrawGeometry(Theme.B(color), null, g); }
        var r = new RenderTargetBitmap((int)Math.Ceiling((b.Width + 4) * k), (int)Math.Ceiling((b.Height + 4) * k), 96, 96, PixelFormats.Pbgra32); r.Render(v); return Encode(r);
    }
    static byte[] Encode(BitmapSource b) { var e = new PngBitmapEncoder(); e.Frames.Add(BitmapFrame.Create(b)); var m = new MemoryStream(); e.Save(m); return m.ToArray(); }
    public void Sample(int t) { if (t == 0) { strokes.Clear(); strokes.Add([.. Demo(1)]); } else { name.Text = "Ahmed Khalid"; kind = t == 3 ? 1 : 0; weight = t == 2 ? Signature.Bold : Signature.Medium; t = 1; } color = t == 1 ? "#111827" : "#1D4ED8"; tab = t; Tabs(); }
    public static IEnumerable<Ink.Dot> Demo(double k) => Enumerable.Range(0, 90).Select(i => new Ink.Dot((60 + i * 3.2 + 12 * Math.Sin(i / 3.0)) * k, (92 + Math.Sin(i / 4.0) * (38 - i * .28)) * k, i * (i % 20 < 10 ? 9 : 16)));
}

/// <summary>Shows the PDF and lets people put signatures, dates and words anywhere on it.</summary>
public class SignWindow : Floating
{
    static SignWindow open; readonly string file; readonly Canvas over = new() { ClipToBounds = true }; readonly Image view = new() { Stretch = Stretch.Fill }; readonly Grid sheet = new() { Background = Brushes.White, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Top, Margin = new(0, 14, 0, 14) }; readonly TextBlock where = Ui.Text("", 12.5, "Sub"); readonly Tap back, next, everywhere; readonly ScrollViewer scroll; int page, pages; string password; byte[] bytes; int loading;
    class Item { public int Page; public byte[] Png; public double X, Y, W, H; public Grid Box; }
    readonly List<Item> items = []; Item chosen; const double Wide = 600;

    public static void Open(string f) { open?.Close(); var w = new SignWindow(f); if (!w.Start()) { w.Close(); return; } open = w; w.Closed += (_, _) => { if (open == w) open = null; App.RestSoon(); }; w.Beside(Settings.Now.Size / 2 + 8, 700); w.Activate(); w.Page(0); if (SignPdf.HasDigitalSignature(f)) Toast.Show("This PDF already has a digital signature. Changing it will make that signature show as invalid."); }
    SignWindow(string f) : base(690, "Sign PDF")
    {
        file = f; Tap B(string t, string tip, Action a, bool main = false) { var b = Ui.Pill(t, a, main, tip); b.Margin = new(0, 0, 7, 0); return b; }
        var bar = Ui.Dock(null, Ui.Row(B("Add signature", "Draw, type or upload it", AddSignature, true), B("Date", "Add today's date", () => Words(DateTime.Now.ToString("d MMMM yyyy"))), B("Text", "Add a name, initials or any words", AddText)), B("Change PDF", "Open a different PDF", async () => { var x = await Controller.Browse(Tools.Get("sign")); if (x.Count > 0) Open(x[0]); })).At(18, 10, 11, 10);
        everywhere = B("Put on every page", "Copies the selected item to the same place on every page", Everywhere); everywhere.Visibility = Visibility.Collapsed; back = Ui.IconButton("M7,0 L1,6 L7,12", "Previous page", () => Page(page - 1), 11); next = Ui.IconButton("M1,0 L7,6 L1,12", "Next page", () => Page(page + 1), 11);
        var foot = new Border { BorderThickness = new(0, 1, 0, 0), Padding = new(18, 8, 11, 10), Child = Ui.Dock(null, Ui.Row(back, where.At(6, 0, 6), next, everywhere.At(12)), B("Save signed PDF", "Your original is kept", Save, true)) }; foot.Bd("Border");
        sheet.Children.Add(view); sheet.Children.Add(over); sheet.Effect = Ui.Shadow(12, .18); scroll = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Focusable = false, Content = sheet }; var desk = new Border { Child = scroll }.Bg("Grey"); var head = Header("Sign PDF", Leave, Icons.Of(Tools.Get("sign"), 24)); var d = new DockPanel(); foreach (var e in new UIElement[] { head, bar }) { DockPanel.SetDock(e, Dock.Top); d.Children.Add(e); } DockPanel.SetDock(foot, Dock.Bottom); d.Children.Add(foot); d.Children.Add(desk); Panel.Child = d;
        over.Background = Brushes.Transparent; over.MouseLeftButtonDown += (_, e) => { if (e.OriginalSource == over) Choose(null); }; AllowDrop = true; Drop += (_, e) => { if (Controller.Dropped(e.Data).FirstOrDefault(Tools.Get("sign").Accepts) is { } x) Open(x); };
        PreviewKeyDown += (_, e) => { double s = Keyboard.Modifiers == ModifierKeys.Shift ? 10 : 1; if (e.Key == Key.Escape) { e.Handled = true; if (chosen != null) Choose(null); else Leave(); } else if (chosen != null && e.Key is Key.Delete or Key.Back) { e.Handled = true; Remove(chosen); } else if (chosen != null && e.Key is Key.Left or Key.Right or Key.Up or Key.Down) { e.Handled = true; Move(chosen, chosen.X + (e.Key == Key.Left ? -s : e.Key == Key.Right ? s : 0), chosen.Y + (e.Key == Key.Up ? -s : e.Key == Key.Down ? s : 0)); } else if (e.Key == Key.PageDown) Page(page + 1); else if (e.Key == Key.PageUp) Page(page - 1); };
    }
    bool Start()
    {
        try { bytes = File.ReadAllBytes(file); } catch (Exception e) { Toast.Show(Runner.Explain(e)); return false; }
        while (true) try { lock (Tools.PdfGate) pages = PDFtoImage.Conversion.GetPageCount(bytes, password); return pages > 0; } catch (Exception e) when (e.GetType().Name.Contains("Password")) { password = Dialogs.Password(Path.GetFileName(file), password != null); if (password == null) return false; } catch (Exception e) { Log.Write(e); Toast.Show("This PDF is damaged and could not be opened."); return false; }
    }
    async void Page(int p)
    {
        if (p < 0 || p >= pages) return; page = p; int me = ++loading; Choose(null); where.Text = $"Page {p + 1} of {pages}"; back.IsEnabled = p > 0; next.IsEnabled = p < pages - 1;
        try
        {
            var (b, w, h) = await Task.Run(() => { SkiaSharp.SKBitmap m; lock (Tools.PdfGate) { var z = PDFtoImage.Conversion.GetPageSize(bytes, p, password); m = PDFtoImage.Conversion.ToImage(bytes, p, password, new(Dpi: (int)Math.Clamp(Wide * 1.7 / Math.Max(1, z.Width) * 72, 40, 220), BackgroundColor: SkiaSharp.SKColors.White)); } using (m) { using var d = m.Encode(SkiaSharp.SKEncodedImageFormat.Png, 80); return (Ui.Bitmap(d.ToArray()), m.Width, m.Height); } });
            if (me != loading) return; view.Source = b; sheet.Width = Wide; sheet.Height = Wide * h / w; over.Children.Clear(); foreach (var i in items.Where(i => i.Page == p)) Show(i); scroll.ScrollToTop();
        }
        catch (Exception e) { Log.Write(e); Toast.Show("This page could not be shown."); }
    }
    void AddSignature() { var png = new SignatureDialog().Get(); if (png != null) Add(png, 200, 84); }
    void AddText() { var t = Dialogs.Ask("Add text", "Name, initials or other words", ""); if (!string.IsNullOrWhiteSpace(t)) Words(t.Trim()); }
    void Words(string s) { var p = SignatureDialog.Words(s, new FontFamily("Arial"), 40, "#111827"); if (p != null) Add(p, 320, 13); }
    void Add(byte[] png, double maxW, double maxH)
    {
        if (view.Source == null) return; var b = Ui.Bitmap(png); double k = Math.Min(maxW / b.PixelWidth, maxH / b.PixelHeight), w = b.PixelWidth * k, h = b.PixelHeight * k; double y = scroll.VerticalOffset + scroll.ViewportHeight * .55; int n = items.Count(i => i.Page == page) % 5;
        var it = new Item { Page = page, Png = png, W = w, H = h, X = Math.Clamp(Wide * .5 - w / 2 + n * 14, 0, Math.Max(0, Wide - w)), Y = Math.Clamp(y - h / 2 + n * 14, 0, Math.Max(0, sheet.Height - h)) }; items.Add(it); Show(it); Choose(it);
    }
    void Show(Item i)
    {
        var frame = new Rectangle { Stroke = Theme.B("#7C3AED"), StrokeThickness = 1.4, StrokeDashArray = [4, 3], RadiusX = 4, RadiusY = 4, Margin = new(-5), Visibility = Visibility.Collapsed, IsHitTestVisible = false }; var pic = new Image { Source = Ui.Bitmap(i.Png), Stretch = Stretch.Fill }; RenderOptions.SetBitmapScalingMode(pic, BitmapScalingMode.HighQuality);
        var size = new Ellipse { Width = 15, Height = 15, Fill = Theme.B("#7C3AED"), Stroke = Brushes.White, StrokeThickness = 2, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Bottom, Margin = new(0, 0, -12, -12), Cursor = Cursors.SizeNWSE, Visibility = Visibility.Collapsed, ToolTip = "Drag to resize" }; var gone = new Border { Width = 20, Height = 20, CornerRadius = new(10), Background = Theme.B("#EF4444"), HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Top, Margin = new(0, -15, -15, 0), Cursor = Cursors.Hand, Visibility = Visibility.Collapsed, ToolTip = "Remove", Child = Ui.Glyph(I.Close, 7, "#FFFFFF") };
        var g = i.Box = new Grid { Background = Brushes.Transparent, Width = i.W, Height = i.H, Cursor = Cursors.SizeAll, Children = { pic, frame, size, gone } }; Canvas.SetLeft(g, i.X); Canvas.SetTop(g, i.Y); over.Children.Add(g); Point from = default; (double X, double Y, double W) was = default; int mode = 0;
        g.MouseLeftButtonDown += (_, e) => { e.Handled = true; Choose(i); from = e.GetPosition(over); was = (i.X, i.Y, i.W); mode = ReferenceEquals(e.OriginalSource, size) ? 2 : 1; g.CaptureMouse(); }; g.MouseMove += (_, e) => { if (mode == 0) return; var p = e.GetPosition(over); if (mode == 1) Move(i, was.X + p.X - from.X, was.Y + p.Y - from.Y); else { double r = i.H / i.W, w = Math.Clamp(was.W + Math.Max(p.X - from.X, (p.Y - from.Y) / r), 16, Math.Max(16, Math.Min(Wide - i.X, (sheet.Height - i.Y) / r))); i.W = g.Width = w; i.H = g.Height = w * r; } }; g.MouseLeftButtonUp += (_, _) => { mode = 0; g.ReleaseMouseCapture(); };
        gone.MouseLeftButtonDown += (_, e) => { e.Handled = true; Remove(i); };
    }
    void Move(Item i, double x, double y) { i.X = Math.Clamp(x, 0, Math.Max(0, Wide - i.W)); i.Y = Math.Clamp(y, 0, Math.Max(0, sheet.Height - i.H)); Canvas.SetLeft(i.Box, i.X); Canvas.SetTop(i.Box, i.Y); }
    void Remove(Item i) { items.Remove(i); over.Children.Remove(i.Box); if (chosen == i) Choose(null); }
    void Choose(Item i) { chosen = i; foreach (var x in items) if (x.Box != null) foreach (var c in x.Box.Children.OfType<FrameworkElement>().Skip(1)) c.Visibility = x == i ? Visibility.Visible : Visibility.Collapsed; everywhere.Visibility = i != null && pages > 1 ? Visibility.Visible : Visibility.Collapsed; }
    void Everywhere() { if (chosen == null) return; for (int p = 0; p < pages; p++) if (p != chosen.Page && !items.Any(x => x.Page == p && ReferenceEquals(x.Png, chosen.Png))) items.Add(new Item { Page = p, Png = chosen.Png, X = chosen.X, Y = chosen.Y, W = chosen.W, H = chosen.H }); Toast.Show($"Added to all {pages} pages"); }
    /// <summary>Page heights can differ, so positions become fractions of each page.</summary>
    public List<Stamp> Stamps() { var r = new List<Stamp>(); foreach (var i in items) { double tall; lock (Tools.PdfGate) { var z = PDFtoImage.Conversion.GetPageSize(bytes, i.Page, password); tall = Wide * z.Height / z.Width; } r.Add(new(i.Page, i.X / Wide, Math.Min(i.Y, Math.Max(0, tall - i.H)) / tall, i.W / Wide, i.H / tall, i.Png)); } return r; }
    void Save() { if (items.Count == 0) { Toast.Show("Add your signature first."); return; } var j = new ConvertJob { Tool = Tools.Get("sign"), Files = [file], Extra = Stamps(), Password = password }; items.Clear(); Dismiss(() => _ = Controller.Run(j)); }
    void Leave() { if (items.Count == 0 || new Ask("Close without saving?", Ui.Text("What you added to this PDF will be lost.", 13, "Sub", false, true), "Close", null, 340).ShowDialog() == true) Dismiss(); }
    public void Sample() { Add(Ink.ToPng([SignatureDialog.Demo(1).ToList()], "#1D4ED8"), 150, 48); Move(chosen, 165, 172); Words("25 December 2026"); Move(chosen, 95, 268); }
}
