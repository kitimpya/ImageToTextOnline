using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using Panda.Core;
namespace Panda.App;

public class MoreToolsWindow : Floating
{
    public bool Pinned { get; private set; }
    readonly Border fileCard = new() { CornerRadius = new(13), Margin = new(18, 11, 18, 0) }, suggest = new() { Margin = new(18, 10, 18, 0) }; readonly TextBox search = Ui.Field(); readonly TextBlock hint = Ui.Text("Search tools...", 13.5, "Sub"); readonly StackPanel pills = Ui.Row().At(18, 10, 18, 0); readonly UniformGrid grid = new() { Columns = 2, VerticalAlignment = VerticalAlignment.Top, Margin = new(14, 0, 8, 8) }; readonly TextBlock gridTitle = Ui.Text("All Tools", 15, "Text", true); readonly ScrollViewer scroll; readonly Tap clear, sort;
    string cat = "All"; int pick = -1; bool expanded; List<ToolDef> shown = []; readonly List<Tap> cards = []; static readonly string[] Main = ["All", "Image", "PDF", "Office"], Extra = ["OCR and Text", "Excel", "Translation", "QR and Barcode", "Financial Tools", "Favourites", "Recently Used", "Batch Tools"];

    public MoreToolsWindow() : base(480, "More Tools")
    {
        Tap pin = null; var pinIcon = Ui.Glyph(I.Pin, 15); pin = new Tap(pinIcon, "Keep this panel open", () => { Pinned = !Pinned; pinIcon.SetResourceReference(Shape.StrokeProperty, Pinned ? "Accent" : "Text"); if (Pinned) pinIcon.SetResourceReference(Shape.FillProperty, "Accent"); else pinIcon.Fill = null; pin.Normal = Pinned ? "LightPurple" : null; pin.Paint(pin.Normal); }, null, "Hover", 8, new(8), "Keep this panel open") { Margin = new(0, 0, 4, 0) };
        var head = Header("More Tools", () => PandaWindow.Me.Close_(), Icons.Of("grid", Tools.Purple, 22), pin);
        clear = Ui.IconButton(I.Close, "Clear search", () => { search.Clear(); search.Focus(); }, 9); clear.Visibility = Visibility.Collapsed; hint.IsHitTestVisible = false; hint.Margin = new(3, 0, 0, 0); var glass = Ui.Glyph(I.Search, 15, "Sub"); glass.Margin = new(2, 0, 9, 0);
        var box = Ui.Frame(Ui.Dock(glass, new Grid { Children = { hint, search } }, clear), 38).At(18, 10, 18, 0); System.Windows.Automation.AutomationProperties.SetName(search, "Search tools"); search.TextChanged += (_, _) => { hint.Visibility = clear.Visibility = Visibility.Visible; if (search.Text == "") clear.Visibility = Visibility.Collapsed; else hint.Visibility = Visibility.Collapsed; Fill(); }; search.GotKeyboardFocus += (_, _) => box.Bd("Accent"); search.LostKeyboardFocus += (_, _) => box.Bd("FieldLine");
        sort = new Tap(Ui.Row(Ui.Glyph(I.Sort, 11, "Sub").At(0, 0, 6), Ui.Text("Sort", 12, "Sub")), "Sort tools", Sort, null, "Hover", 7, new(8, 3, 8, 3), "Sort the tools");
        scroll = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Focusable = false, Margin = new(0, 0, 5, 0), Content = Ui.Col(suggest, Ui.Dock(null, gridTitle, sort).At(18, 10, 14, 5), grid) };
        var foot = new Border { BorderThickness = new(0, 1, 0, 0), Margin = new(18, 0, 18, 0), Padding = new(0, 6, 0, 8) }; foot.Bd("Border"); var esc = new Border { CornerRadius = new(5), BorderThickness = new(1), Padding = new(7, 1, 7, 2), Child = Ui.Text("Esc", 11.5) }.Bg("Pill"); esc.Bd("Border");
        foot.Child = Ui.Dock(null, Ui.Row(esc, Ui.Text("to close", 12.5, "Sub").At(8)), Ui.Row(Ui.IconButton(I.History, "Conversion history", () => { PandaWindow.Me.Close_(); Dialogs.ShowHistory(); }), Ui.IconButton(I.Gear, "Settings", () => { PandaWindow.Me.Close_(); Dialogs.ShowSettings(); })));
        var d = new DockPanel(); foreach (var e in new UIElement[] { head, fileCard, box, pills }) { DockPanel.SetDock(e, Dock.Top); d.Children.Add(e); } DockPanel.SetDock(foot, Dock.Bottom); d.Children.Add(foot); d.Children.Add(scroll); Panel.Child = d;
        AllowDrop = true; DragOver += (_, e) => { e.Effects = e.Data.GetDataPresent(DataFormats.FileDrop) ? DragDropEffects.Copy : DragDropEffects.None; e.Handled = true; }; Drop += (_, e) => { if (Controller.Dropped(e.Data) is { Count: > 0 } f) Controller.SetFiles(f); }; search.PreviewDragOver += (_, e) => { if (e.Data.GetDataPresent(DataFormats.FileDrop)) { e.Effects = DragDropEffects.Copy; e.Handled = true; } };
        PreviewKeyDown += Keys; Loaded += (_, _) => search.Focus(); FilesChanged();
    }

    /// <summary>First press clears the search, the next one closes the panel.</summary>
    public bool Escape() { if (search.Text != "") { search.Clear(); return true; } return false; }
    void Keys(object s, KeyEventArgs e)
    {
        if (e.Key == Key.Escape) { e.Handled = true; if (!Escape()) PandaWindow.Me.Close_(); }
        else if (e.Key is Key.Down or Key.Up && shown.Count > 0) { e.Handled = true; Highlight(Math.Clamp(pick + (e.Key == Key.Down ? 1 : -1), 0, shown.Count - 1)); }
        else if (e.Key == Key.Enter && search.IsKeyboardFocused && shown.Count > 0 && (pick >= 0 || search.Text != "")) { e.Handled = true; Controller.Launch(shown[Math.Max(0, pick)]); }
        else if (e.Key == Key.V && Keyboard.Modifiers == ModifierKeys.Control && !Clipboard.ContainsText()) { e.Handled = true; Controller.Paste(); }
    }
    void Highlight(int i) { if (pick >= 0 && pick < cards.Count) { cards[pick].Normal = "Card"; cards[pick].Paint("Card"); cards[pick].Box.Bd("Border"); } pick = i; if (i < 0 || i >= cards.Count) return; cards[i].Normal = "Hover"; cards[i].Paint("Hover"); cards[i].Box.Bd("Accent"); cards[i].BringIntoView(); }

    public void FilesChanged() { FileCard(); Suggest(); Pills(); Fill(); }

    void FileCard()
    {
        var f = Controller.Files; fileCard.BorderThickness = new(0); fileCard.Padding = new(8);
        if (Controller.Text is { } words)
        {
            fileCard.Bg("LightPurple"); int n = words.Split((char[])null, StringSplitOptions.RemoveEmptyEntries).Length; var line = Ui.Text(System.Text.RegularExpressions.Regex.Replace(words.Length > 200 ? words[..200] : words, @"\s+", " "), 12, "Sub"); line.TextTrimming = TextTrimming.CharacterEllipsis; var w = Ui.Col(Ui.Text("Highlighted text", 14, "Text", true), line.At(0, 1)); w.VerticalAlignment = VerticalAlignment.Center; w.Margin = new(12, 0, 6, 0);
            fileCard.Child = Ui.Dock(new Border { Width = 42, Height = 42, Child = Icons.Of(Tools.Get("text-word"), 34) }, w, Ui.Row(Ui.Text(n == 1 ? "1 word" : $"{n:N0} words", 12, "Sub").At(0, 4, 4), Ui.IconButton(I.Close, "Remove the text", () => Controller.SetText(null), 11))); return;
        }
        if (f.Count == 0)
        {
            fileCard.Bg("Grey"); Tap B(string t, Action a) => new(Ui.Text(t, 12, "Accent", true), t, a, "Field", "Hover", 8, new(10, 4, 10, 5)) { Margin = new(3, 0, 3, 0) };
            var row = Ui.Row(B("Browse Files", async () => { var x = await Controller.Browse(null); if (x.Count > 0) Controller.SetFiles(x); }), B("Paste from Clipboard", Controller.Paste), B("Capture Screen", Controller.Capture)); row.HorizontalAlignment = HorizontalAlignment.Center;
            var top = Ui.Row(Ui.Glyph(I.Drop, 14, "Sub").At(0, 0, 8), Ui.Text("Drop files here or browse", 13, "Sub")); top.HorizontalAlignment = HorizontalAlignment.Center; fileCard.Child = Ui.Col(top.At(0, 2, 0, 7), row); return;
        }
        string pastel = Theme.FilePastel(f[0]); fileCard.Bg(pastel); long size = 0; foreach (var x in f) try { size += new FileInfo(x).Length; } catch { }
        var pic = new Border { Width = 66, Height = 42, CornerRadius = new(8), ClipToBounds = true }; var (ic, col) = Icons.ForFile(f[0]); pic.Child = Icons.Of(ic, col, 34);
        async void Load() { var b = await Thumbs.Get(f[0], 200); if (b != null) { pic.Child = null; pic.Background = new ImageBrush(b) { Stretch = Stretch.UniformToFill, AlignmentY = AlignmentY.Top }; } } Load();
        string ext = System.IO.Path.GetExtension(f[0]).TrimStart('.').ToUpperInvariant(); string kind = pastel switch { "Mint" => ext + " Image", "Pink" => "PDF Document", "LightBlue" => "Word Document", "LightGreen" => ext == "CSV" ? "CSV Data" : "Excel Spreadsheet", "LightOrange" => "PowerPoint Slides", _ => ext + " File" };
        var name = Ui.Text(f.Count == 1 ? System.IO.Path.GetFileName(f[0]) : $"{f.Count} files selected", 14, "Text", true); name.ToolTip = f.Count == 1 ? f[0] : null; var info = Ui.Text(f.Count == 1 ? $"{Ui.Size(size)} • {kind}" : $"Total size: {Ui.Size(size)}", 12, "Sub");
        var act = Ui.Row(); if (f.Count > 1) act.Children.Add(Ui.IconButton(expanded ? I.Up : I.Down, expanded ? "Hide the files" : "Show the files", () => { expanded = !expanded; FileCard(); }, 10)); act.Children.Add(new Tap(Ui.Text("Change", 12, "Accent", true), "Change file", async () => { var x = await Controller.Browse(null); if (x.Count > 0) Controller.SetFiles(x); }, null, "Hover", 7, new(7, 4, 7, 5))); act.Children.Add(Ui.IconButton(I.Close, "Remove selection", () => Controller.SetFiles([]), 11));
        var mid = Ui.Col(name, info.At(0, 1)); mid.VerticalAlignment = VerticalAlignment.Center; mid.Margin = new(12, 0, 6, 0); var main = Ui.Dock(pic, mid, act);
        if (f.Count > 1 && expanded) { var list = new StackPanel(); foreach (var x in f) list.Children.Add(Ui.Dock(null, Ui.Text(System.IO.Path.GetFileName(x), 12).At(4), Ui.IconButton(I.Close, "Remove " + System.IO.Path.GetFileName(x), () => Controller.SetFiles(Controller.Files.Where(y => y != x)), 8))); fileCard.Child = Ui.Col(main, new ScrollViewer { MaxHeight = 96, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Content = list }.At(0, 6)); } else fileCard.Child = main;
    }

    void Suggest()
    {
        var (title, tools) = Tools.Suggest(Controller.Files, Settings.Now.MostUsed); if (Controller.Text != null) (title, tools) = ("Turn this text into", [Tools.Get("text-pdf"), Tools.Get("text-word"), Tools.Get("text-image")]); var g = new UniformGrid { Rows = 1, Columns = 3, Margin = new(-4, 6, -4, 0) };
        foreach (var t in tools) { var ic = Icons.Of(t, 34); var n = Ui.Text(t.Name, 12.5, "Text", true); n.HorizontalAlignment = HorizontalAlignment.Center; var p = Theme.Pastel(t.Color); g.Children.Add(new Tap(Ui.Col(ic, n.At(0, 5)), t.Name, () => Controller.Launch(t), p, p, 12, new(6, 9, 6, 9), t.Description) { Margin = new(4, 0, 4, 0), Zoom = ic }); }
        suggest.Child = Ui.Col(Ui.Text(title, 15, "Text", true), g); Ui.Anim(suggest, OpacityProperty, 1, 200, 0);
    }

    void Pills()
    {
        pills.Children.Clear(); void Add(string text, bool on, Action a, UIElement tail = null) { var tb = Ui.Text(text, 13, on ? "#FFFFFF" : "Text", on); var b = new Tap(tail == null ? tb : Ui.Row(tb, tail), text, a, "Pill", "Hover", 10, new(14, 5, 14, 6)) { Margin = new(0, 0, 8, 0) }; if (on) { b.Hover_ = null; b.Normal = "Accent"; b.Box.Background = new LinearGradientBrush(Theme.C("#8B5CF6"), Theme.C("#7C3AED"), 0); b.MouseLeave += (_, _) => b.Box.Background = new LinearGradientBrush(Theme.C("#8B5CF6"), Theme.C("#7C3AED"), 0); } pills.Children.Add(b); }
        foreach (var c in Main) Add(c, cat == c, () => Choose(c)); bool ex = Extra.Contains(cat); Add(ex ? cat : "More", ex, () => Ui.Menu(pills.Children[^1] as FrameworkElement, Extra.Select(c => (c, c == cat, (Action)(() => Choose(c))))), Ui.Glyph(I.Down, 8, ex ? "#FFFFFF" : "Text").At(8, 2));
    }
    void Choose(string c) { cat = c; Pills(); Fill(); scroll.ScrollToTop(); Ui.Anim(grid, OpacityProperty, 1, 150, .2); }
    void Sort() => Ui.Menu(sort, new[] { "Alphabetical", "Most Used", "Recently Used", "Favourites", "Compatible Tools" }.Select(s => (s, Settings.Now.Sort == s, (Action)(() => { Settings.Now.Sort = s; Settings.Now.Save(); Fill(); }))));

    void Fill()
    {
        var s = Settings.Now; bool q = search.Text.Trim() != ""; suggest.Visibility = q ? Visibility.Collapsed : Visibility.Visible; IEnumerable<ToolDef> l = Tools.Search(search.Text);
        int Recent(ToolDef t) { int i = s.Recent.IndexOf(t.Id); return i < 0 ? 999 : i; } bool Fits(ToolDef t) => Controller.Files.Count > 0 && t.Compatible(Controller.Files);
        if (!q) { l = cat switch { "All" => l, "Favourites" => l.Where(t => s.Favourites.Contains(t.Id)), "Recently Used" => l.Where(t => s.Recent.Contains(t.Id)).OrderBy(Recent), _ => l.Where(t => t.Categories.Contains(cat)) }; l = s.Sort switch { "Most Used" => l.OrderByDescending(t => s.Used.GetValueOrDefault(t.Id)), "Recently Used" => l.OrderBy(Recent), "Favourites" => l.OrderByDescending(t => s.Favourites.Contains(t.Id)), "Compatible Tools" => l.OrderByDescending(Fits), _ => l }; }
        shown = [.. l]; cards.Clear(); grid.Children.Clear(); pick = -1; gridTitle.Text = q ? shown.Count == 0 ? "No tools found" : "Search results" : cat == "All" ? "All Tools" : cat == "Favourites" && shown.Count == 0 ? "Tap a star to add favourites" : cat == "Recently Used" && shown.Count == 0 ? "Nothing used yet" : cat;
        foreach (var t in shown) { var c = Card(t); if (Controller.Text != null && t.Input is not (InputKind.FilesOrText or InputKind.QrForm or InputKind.OnlineSearch)) c.Opacity = .55; if (Controller.Files.Count > 0 && t.Input is not (InputKind.QrForm or InputKind.OnlineSearch) && !Fits(t)) c.Opacity = .55; cards.Add(c); grid.Children.Add(c); } if (q && shown.Count > 0) Highlight(0);
    }
    Tap Card(ToolDef t)
    {
        bool fav = Settings.Now.Favourites.Contains(t.Id); var star = Ui.Glyph(I.Star, 14, fav ? "#F59E0B" : "Sub", fav); Tap st = null;
        st = new Tap(star, fav ? $"Remove {t.Name} from favourites" : $"Add {t.Name} to favourites", () => { fav = !fav; ToggleFavourite(t); star.Stroke = fav ? Theme.B("#F59E0B") : null; if (!fav) star.SetResourceReference(Shape.StrokeProperty, "Sub"); star.Fill = fav ? Theme.B("#F59E0B") : null; Ui.Scale(star, 1.35, 90); var tm = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(90) }; tm.Tick += (_, _) => { tm.Stop(); Ui.Scale(star, 1, 90); }; tm.Start(); }, null, "LightPurple", 7, new(6), "Favourite");
        var ic = Icons.Of(t, 24); var name = Ui.Text(t.Name, t.Name.Length > 21 ? 11 : 13).At(t.Name.Length > 21 ? 6 : 10, 0, 0); var c = new Tap(Ui.Dock(ic, name, st), t.Name, () => Controller.Launch(t), "Card", "Hover", 10, new(9, 3, 4, 3), t.Description, true) { Margin = new(4, 0, 4, 7), Height = 39, Zoom = ic };
        c.MouseRightButtonUp += (_, e) => { e.Handled = true; Ui.Menu(c, [(fav ? "Remove from Favourites" : "Add to Favourites", false, () => { ToggleFavourite(t); Fill(); }), .. new[] { "top left", "top right", "bottom right" }.Select((p, i) => ($"Pin to Circular Menu ({p})", Settings.Now.Wheel[i] == t.Id, (Action)(() => { Settings.Now.Wheel[i] = t.Id; Settings.Now.Save(); PandaWindow.Me.Refresh(); Toast.Show($"{t.Name} is now on the circle"); }))), ("Assign Keyboard Shortcut", false, () => Dialogs.Shortcut(t.Name, Settings.Now.Shortcuts.GetValueOrDefault(t.Id), k => { if (k == null) Settings.Now.Shortcuts.Remove(t.Id); else Settings.Now.Shortcuts[t.Id] = k; Settings.Now.Save(); return App.BindShortcuts(); })), ("View Supported Formats", false, () => Toast.Show($"{t.Name}: {t.FormatsText}")), ("Tool Settings", false, () => { PandaWindow.Me.Close_(); Dialogs.ShowSettings(); })], true); };
        return c;
    }
    static void ToggleFavourite(ToolDef t) { var f = Settings.Now.Favourites; bool had = f.Remove(t.Id); if (!had) f.Add(t.Id); Settings.Now.Save(); Toast.Show(had ? $"{t.Name} removed from favourites" : $"{t.Name} added to favourites"); }
}
