using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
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
using Path = System.Windows.Shapes.Path;
namespace PandaLauncher;

public class MainWindow : Window
{
    static Brush C(string s) { var b = (Brush)new BrushConverter().ConvertFromString(s); b.Freeze(); return b; }
    static readonly Brush Ink = C("#0B1437"), Soft = C("#4A5676"), Blue = C("#0B5CFF"), Pale = C("#EAF2FF"), Line = C("#DBE6F8"), Hot = new LinearGradientBrush(Color.FromRgb(0xFF, 0x8F, 0x1C), Color.FromRgb(0xE4, 0x65, 0x00), 90), HotDark = C("#D65C00"), Red = C("#B01030");
    static readonly FontFamily Face = new FontFamily(new Uri("pack://application:,,,/PandaLauncher;component/fonts/"), "./#Urbanist");
    readonly TextBlock title = T("", 38, Ink, 800), status = T("", 17, Soft, 500), small = T("", 14.5, Soft, 500), error = T("", 15.5, Red, 600), newer = T("", 14.5, Ink, 600);
    readonly Button main = Pill("", true), second = Pill("", false); readonly TextBox code = new TextBox(); readonly Border codeBox, bar, news, me; readonly Grid track; readonly ScaleTransform fill = new ScaleTransform(0, 1), head = new ScaleTransform(1, 1); readonly StackPanel notes = new StackPanel(), links = new StackPanel { Orientation = Orientation.Horizontal }; readonly TranslateTransform bob = new TranslateTransform();
    readonly CheckBox starts; string order; Release release; CancellationTokenSource stop; public bool Busy; public string State = "";

    static TextBlock T(string s, double z, Brush b, int w) => new TextBlock { Text = s, FontSize = z, Foreground = b, FontWeight = FontWeight.FromOpenTypeWeight(w), TextWrapping = TextWrapping.Wrap };
    static Style Look(double r, Brush bg, Brush over, Thickness pad, Brush edge = null)
    {
        var s = new Style(typeof(Button)); var t = new ControlTemplate(typeof(Button)); var b = new FrameworkElementFactory(typeof(Border), "b"); b.SetValue(Border.CornerRadiusProperty, new CornerRadius(r)); b.SetValue(Border.BackgroundProperty, bg); b.SetValue(Border.PaddingProperty, pad); if (edge != null) { b.SetValue(Border.BorderBrushProperty, edge); b.SetValue(Border.BorderThicknessProperty, new Thickness(1.8)); }
        var c = new FrameworkElementFactory(typeof(ContentPresenter)); c.SetValue(HorizontalAlignmentProperty, HorizontalAlignment.Center); c.SetValue(VerticalAlignmentProperty, VerticalAlignment.Center); b.AppendChild(c); t.VisualTree = b;
        var h = new Trigger { Property = IsMouseOverProperty, Value = true }; h.Setters.Add(new Setter(Border.BackgroundProperty, over, "b")); t.Triggers.Add(h); var f = new Trigger { Property = IsKeyboardFocusedProperty, Value = true }; f.Setters.Add(new Setter(Border.BorderBrushProperty, Ink, "b")); f.Setters.Add(new Setter(Border.BorderThicknessProperty, new Thickness(2.5), "b")); t.Triggers.Add(f);
        s.Setters.Add(new Setter(TemplateProperty, t)); s.Setters.Add(new Setter(CursorProperty, Cursors.Hand)); s.Setters.Add(new Setter(FocusVisualStyleProperty, null)); return s;
    }
    static readonly Style HotLook = Look(26, Hot, HotDark, new Thickness(34, 13, 34, 14)), LineLook = Look(26, Brushes.White, Pale, new Thickness(24, 12, 24, 13), C("#A9C1EE")), LinkLook = Look(8, Brushes.Transparent, Pale, new Thickness(9, 5, 9, 6));
    static Button Pill(string s, bool hot) => new Button { Content = s, Style = hot ? HotLook : LineLook, Foreground = hot ? Brushes.White : Ink, FontSize = hot ? 19 : 17, FontWeight = FontWeight.FromOpenTypeWeight(hot ? 800 : 600), Margin = new Thickness(0, 0, 12, 0) };
    static Button Link(string s, Action a) { var b = new Button { Content = s, Style = LinkLook, Foreground = Soft, FontSize = 15, FontWeight = FontWeight.FromOpenTypeWeight(600) }; b.Click += (_, __) => a(); return b; }

    public MainWindow()
    {
        Title = "ImageToText Panda Launcher"; Width = 960; Height = 600; WindowStyle = WindowStyle.None; AllowsTransparency = true; Background = Brushes.Transparent; ResizeMode = ResizeMode.CanMinimize; WindowStartupLocation = WindowStartupLocation.CenterScreen; FontFamily = Face; Icon = BitmapFrame.Create(new Uri("pack://application:,,,/PandaLauncher;component/panda.ico")); TextOptions.SetTextFormattingMode(this, TextFormattingMode.Ideal); UseLayoutRounding = true;
        var g = new Grid { Margin = new Thickness(18) }; g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(348) }); g.ColumnDefinitions.Add(new ColumnDefinition()); var back = new Border { CornerRadius = new CornerRadius(24), Background = Brushes.White, Effect = new DropShadowEffect { BlurRadius = 26, ShadowDepth = 6, Opacity = .28, Color = Color.FromRgb(6, 40, 107) } }; Grid.SetColumnSpan(back, 2); g.Children.Add(back);

        // left: the panda
        var left = new Grid { ClipToBounds = true, Clip = new PathGeometry { Figures = PathFigureCollection.Parse("M24,0 L348,0 L348,564 L24,564 A24,24 0 0 1 0,540 L0,24 A24,24 0 0 1 24,0 Z") }, Background = new LinearGradientBrush(Color.FromRgb(0x4D, 0x92, 0xFF), Color.FromRgb(0x0A, 0x3F, 0xC4), 70) };
        left.Children.Add(new Ellipse { Width = 420, Height = 420, Fill = C("#26FFFFFF"), Margin = new Thickness(-36, 40, -36, 0) });
        Path Leaf(string color, double x, double y, double r, double k) => new Path { Data = Geometry.Parse("M60,0 C110,50 120,130 60,200 C0,130 10,50 60,0 Z"), Fill = C(color), HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top, RenderTransform = new TransformGroup { Children = { new ScaleTransform(k, k), new RotateTransform(r), new TranslateTransform(x, y) } } };
        left.Children.Add(Leaf("#FF9D3D", 268, 432, -28, .95)); left.Children.Add(Leaf("#8AB8FF", 26, 470, 38, .8));
        var name = new StackPanel { Margin = new Thickness(30, 28, 20, 0), VerticalAlignment = VerticalAlignment.Top }; name.Children.Add(T("ImageToText Panda", 25, Brushes.White, 800)); name.Children.Add(T("33 file tools for Windows", 15.5, C("#DCE8FF"), 600)); left.Children.Add(name);
        var face = new Image { Source = new BitmapImage(new Uri("pack://application:,,,/PandaLauncher;component/head.png")), Width = 252, Margin = new Thickness(0, 44, 0, 0), RenderTransformOrigin = new Point(.5, .6), RenderTransform = new TransformGroup { Children = { head, bob } } }; RenderOptions.SetBitmapScalingMode(face, BitmapScalingMode.HighQuality); left.Children.Add(face); left.MouseLeftButtonDown += (_, e) => { if (e.ButtonState == MouseButtonState.Pressed) DragMove(); }; g.Children.Add(left);

        // right: one clear thing to do
        var right = new Grid { Margin = new Thickness(44, 20, 34, 24), Background = Brushes.Transparent }; right.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); right.RowDefinitions.Add(new RowDefinition()); right.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); Grid.SetColumn(right, 1); g.Children.Add(right); right.MouseLeftButtonDown += (_, e) => { if (e.ButtonState == MouseButtonState.Pressed && e.GetPosition(right).Y < 60) DragMove(); };
        Button Top(string d, string tip, Action a) { var b = new Button { Style = LinkLook, ToolTip = tip, Content = new Path { Data = Geometry.Parse(d), Stroke = Soft, StrokeThickness = 1.8, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round, Width = 14, Height = 14 } }; AutomationProperties.SetName(b, tip); b.Click += (_, __) => a(); return b; }
        var tops = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 0, -14, 0) }; tops.Children.Add(Top("M1,7 L13,7", "Minimise", () => WindowState = WindowState.Minimized)); tops.Children.Add(Top("M2,2 L12,12 M12,2 L2,12", "Close", Close)); right.Children.Add(tops);
        var mid = new StackPanel { VerticalAlignment = VerticalAlignment.Center }; Grid.SetRow(mid, 1); right.Children.Add(mid);
        code.FontSize = 15.5; code.BorderThickness = new Thickness(0); code.Background = Brushes.Transparent; code.Foreground = Ink; code.VerticalContentAlignment = VerticalAlignment.Center; code.TextChanged += (_, __) => { error.Visibility = Visibility.Collapsed; }; code.KeyDown += (_, e) => { if (e.Key == Key.Enter) main.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent)); }; AutomationProperties.SetName(code, "Order code");
        codeBox = new Border { CornerRadius = new CornerRadius(14), BorderBrush = C("#A9C1EE"), BorderThickness = new Thickness(1.8), Padding = new Thickness(15, 12, 15, 12), Child = code, Margin = new Thickness(0, 18, 0, 0) };
        track = new Grid { Height = 14, ClipToBounds = true }; track.Children.Add(new Border { Background = Hot, CornerRadius = new CornerRadius(7), RenderTransform = fill }); bar = new Border { Background = Pale, CornerRadius = new CornerRadius(7), Child = track, Margin = new Thickness(0, 22, 0, 8) }; track.SizeChanged += (_, __) => track.Clip = new RectangleGeometry(new Rect(track.RenderSize), 7, 7);
        news = new Border { Background = Pale, CornerRadius = new CornerRadius(16), Padding = new Thickness(20, 15, 20, 16), Margin = new Thickness(0, 28, 0, 0), Child = notes }; var buttons = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 24, 0, 0) }; buttons.Children.Add(main); buttons.Children.Add(second); status.Margin = new Thickness(0, 9, 0, 0); status.LineHeight = 25; error.Margin = new Thickness(0, 14, 0, 0); small.Margin = new Thickness(0, 2, 0, 0);
        foreach (UIElement e in new UIElement[] { title, status, codeBox, bar, small, error, buttons, news }) mid.Children.Add(e);
        var foot = new StackPanel(); Grid.SetRow(foot, 2); right.Children.Add(foot); var up = Link("Update launcher", () => Do(UpdateLauncher)); up.Foreground = Blue; var mr = new StackPanel { Orientation = Orientation.Horizontal }; newer.Text = "A newer launcher is ready."; newer.VerticalAlignment = VerticalAlignment.Center; mr.Children.Add(newer); mr.Children.Add(up); me = new Border { Child = mr, Margin = new Thickness(0, 0, 0, 6) }; foot.Children.Add(me);
        starts = new CheckBox { Content = "Start the panda with Windows", FontSize = 15.5, Foreground = Ink, FontWeight = FontWeight.FromOpenTypeWeight(600), VerticalContentAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 0, 10) }; starts.Click += (_, __) => Place.StartsWithWindows = starts.IsChecked == true; foot.Children.Add(starts); links.Margin = new Thickness(-9, 0, 0, 0); foot.Children.Add(links);
        Content = g; main.Click += (_, __) => action?.Invoke(); second.Click += (_, __) => other?.Invoke();
        if (SystemParameters.ClientAreaAnimation) bob.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(-5, 5, TimeSpan.FromSeconds(2.2)) { AutoReverse = true, RepeatBehavior = RepeatBehavior.Forever, EasingFunction = new SineEase { EasingMode = EasingMode.EaseInOut } });
        Closing += (_, e) => { if (Busy && State == "installing") { e.Cancel = true; return; } stop?.Cancel(); };
    }

    Action action, other;
    void Show(string state, string head_, string text, string go, Action a, string alt = null, Action b = null, bool ask = false, bool progress = false, string[] list = null, string listTitle = null)
    {
        State = state; title.Text = head_; status.Text = text; status.Visibility = Vis(text != null); action = a; other = b; main.Content = go; main.Visibility = Vis(go != null); second.Content = alt; second.Visibility = Vis(alt != null); codeBox.Visibility = Vis(ask); bar.Visibility = small.Visibility = Vis(progress); error.Visibility = Visibility.Collapsed; small.Text = "";
        notes.Children.Clear(); news.Visibility = Vis(list?.Length > 0); if (list?.Length > 0) { notes.Children.Add(T(listTitle, 15.5, Ink, 800)); foreach (var n in list.Take(4)) { var d = new DockPanel { Margin = new Thickness(0, 6, 0, 0) }; var dot = new Ellipse { Width = 7, Height = 7, Fill = Blue, Margin = new Thickness(2, 8, 11, 0), VerticalAlignment = VerticalAlignment.Top }; DockPanel.SetDock(dot, Dock.Left); d.Children.Add(dot); d.Children.Add(T(n, 15, Soft, 500)); notes.Children.Add(d); } }
        bool have = Place.Installed && !Busy; starts.Visibility = Vis(have); starts.IsChecked = have && Place.StartsWithWindows; me.Visibility = Vis(!Busy && release != null && Place.Newer(release.LauncherVersion, Shop.Mine)); links.Children.Clear(); if (Busy) return;
        if (have && order != null) links.Children.Add(Link("Repair", () => Do(() => GetPanda(true)))); if (have) links.Children.Add(Link("Uninstall", AskUninstall)); if (order != null) links.Children.Add(Link("Change order", () => { Order.Forget(); order = null; release = null; AskOrder(); })); links.Children.Add(Link("Help", () => Try(() => Shop.Open(Shop.Site + "/#faq")))); var v = T("Launcher " + Shop.Mine, 14, C("#5F6B8C"), 500); v.VerticalAlignment = VerticalAlignment.Center; v.Margin = new Thickness(9, 0, 0, 1); links.Children.Add(v);
    }
    static Visibility Vis(bool b) => b ? Visibility.Visible : Visibility.Collapsed;
    void Say(string s) { error.Text = s; error.Visibility = Visibility.Visible; }
    void Try(Action a) { try { a(); } catch (SayException e) { Say(e.Message); } }
    async void Do(Func<Task> f) { if (Busy) return; try { await f(); } catch (SayException e) { Busy = false; Home(); Say(e.Message); } catch (OperationCanceledException) { Busy = false; Home(); } catch (Exception e) { Log.Write(e); Busy = false; Home(); Say("Something went wrong. Please try again."); } }

    public async Task Begin()
    {
        order = Order.Load(); Show("looking", "Hello!", "Looking for your panda…", null, null); release = null; string problem = null;
        if (order != null || Place.Installed) try { release = await Shop.Look(order); } catch (SayException e) { problem = e.Message; } catch (Exception e) { Log.Write(e); problem = "Something went wrong. Please try again."; }
        if (order != null && release != null && !release.Paid) problem = "This order code was not found. Please copy it again from your email."; Home(); if (problem != null) Say(problem);
    }
    /// <summary>Shows the one screen that fits: enter the order, install, update or open.</summary>
    void Home()
    {
        var v = Place.Version; bool paid = release?.Paid == true;
        if (v == null && order == null) { AskOrder(); return; }
        if (v == null) Show("ready", "Your panda is waiting", paid ? $"Version {release.Version}, about {release.Size / 1048576} MB. It takes a minute or two." : "Click Try again to connect.", paid ? "Install" : "Try again", () => { if (paid) Do(() => GetPanda(false)); else Do(Begin); }, list: release?.Notes, listTitle: "New in this version");
        else if (release != null && Place.Newer(release.Version, v)) Show("update", "A new version is here", paid ? $"You have {v}. Version {release.Version} is ready." : $"You have {v}. Enter your order to get version {release.Version}.", paid ? "Update" : "Enter my order", () => { if (paid) Do(() => GetPanda(false)); else AskOrder(); }, "Open", OpenPanda, list: release.Notes, listTitle: "What is new");
        else Show("installed", "Your panda is ready", release != null ? $"Version {v}. You have the newest one." : $"Version {v}.", "Open", OpenPanda, "Check for updates", () => Do(Begin), list: new[] { "Select a file in File Explorer or on the desktop.", "Click the panda.", "Pick a tool. The result is saved beside your file." }, listTitle: "How to use him");
    }
    void AskOrder() { Show("order", "Welcome!", "Paste the order code or the download link from your email. We sent it to you when you paid.", "Continue", () => Do(CheckOrder), Place.Installed ? "Back" : "Buy the panda", () => { if (Place.Installed) Home(); else Try(() => Shop.Open(Shop.Site + "/#buy")); }, ask: true); code.Focus(); }
    async Task CheckOrder()
    {
        var c = Order.Read(code.Text); if (c == null) { Say("This does not look like an order code. It starts with panda- and is in your email."); return; }
        main.IsEnabled = false; try { var r = await Shop.Look(c); if (!r.Paid) { Say("This order was not found. Please copy the code again from your email."); return; } order = c; release = r; Order.Save(c); code.Text = ""; Home(); } catch (SayException e) { Say(e.Message); } finally { main.IsEnabled = true; }
    }
    public async Task GetPanda(bool again)
    {
        if (release?.Paid != true) release = await Shop.Look(order); if (!release.Paid) throw new SayException("This order was not found. Please enter it again."); Busy = true; bool had = Place.Installed; stop = new CancellationTokenSource(); fill.ScaleX = 0; Show("downloading", again ? "Repairing your panda" : had ? "Updating your panda" : "Bringing your panda home", "Downloading. You can keep working.", null, null, "Cancel", () => stop.Cancel(), progress: true);
        var w = Stopwatch.StartNew(); long start = -1; var file = await Shop.Fetch(release.Url, release.Sha256, release.Size, "PandaSetup.exe", new Progress<(long Done, long All)>(p => { if (State != "downloading") return; if (start < 0) { start = p.Done; w.Restart(); } fill.ScaleX = p.All > 0 ? (double)p.Done / p.All : 0; double s = w.Elapsed.TotalSeconds, rate = s > 1 ? (p.Done - start) / s : 0, left = rate > 0 ? (p.All - p.Done) / rate : 0; small.Text = $"{p.Done / 1048576} of {p.All / 1048576} MB" + (s > 2 && rate > 0 ? left < 60 ? $", {Math.Max(1, (int)left)} seconds left" : $", about {Math.Ceiling(left / 60)} minutes left" : ""); }), stop.Token);
        Show("installing", "Almost there", "The file is complete and safe. Setting up the panda now.", null, null, progress: true); fill.ScaleX = 1; if (SystemParameters.ClientAreaAnimation) track.BeginAnimation(OpacityProperty, new DoubleAnimation(1, .45, TimeSpan.FromSeconds(.7)) { AutoReverse = true, RepeatBehavior = RepeatBehavior.Forever });
        try { await Shop.Install(file); } finally { track.BeginAnimation(OpacityProperty, null); Busy = false; } Home(); title.Text = again ? "Your panda is repaired" : had ? "Your panda is up to date" : "Your panda is home"; if (SystemParameters.ClientAreaAnimation) foreach (var d in new[] { ScaleTransform.ScaleXProperty, ScaleTransform.ScaleYProperty }) head.BeginAnimation(d, new DoubleAnimation(1, 1.1, TimeSpan.FromSeconds(.18)) { AutoReverse = true, RepeatBehavior = new RepeatBehavior(2) }); if (!App.Testing) OpenPanda();
    }
    void OpenPanda() => Try(() => { Shop.Open(Place.Exe); });
    void AskUninstall() => Show("uninstall", "Remove the panda?", "Your converted files are always kept. You can install him again with the same order.", "Remove", () => Do(() => Remove(false)), "Keep him", Home);
    public async Task Remove(bool settings) { Busy = true; Show("installing", "Removing the panda", "This takes a few seconds.", null, null); await Shop.Uninstall(settings); Busy = false; if (order != null && release == null) try { release = await Shop.Look(order); } catch (SayException) { } Home(); }
    async Task UpdateLauncher() { Busy = true; stop = new CancellationTokenSource(); fill.ScaleX = 0; Show("downloading", "Updating the launcher", "It will close and open again by itself.", null, null, progress: true); var f = await Shop.Fetch(release.LauncherUrl, release.LauncherSha256, 0, "PandaLauncher.msi", null, stop.Token); Shop.UpdateMe(f); Busy = false; Application.Current.Shutdown(); }
    public void Type(string s) { code.Text = s; } public Task Check() => CheckOrder(); public void Pretend(string v) { release.Version = v; Home(); } public void PretendProgress() { Busy = true; Show("downloading", "Bringing your panda home", "Downloading. You can keep working.", null, null, "Cancel", () => { }, progress: true); fill.ScaleX = .64; small.Text = "55 of 86 MB, 21 seconds left"; Busy = false; } public string Problem => error.Visibility == Visibility.Visible ? error.Text : null; public string Heading => title.Text; public bool Shows => title.IsVisible && title.ActualWidth > 50 && (main.IsVisible || second.IsVisible); public void AskRemove() => AskUninstall(); public void Refresh() => Home();
}
