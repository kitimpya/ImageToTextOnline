using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Panda.Core;
using Path = System.IO.Path;
namespace Panda.App;

/// <summary>Search for a picture online and save the full-size version with one click.</summary>
public class ImageSearchWindow : Floating
{
    static ImageSearchWindow open; readonly TextBox box = Ui.Field(); readonly UniformGrid grid = new() { Columns = 3, VerticalAlignment = VerticalAlignment.Top }; readonly TextBlock status = Ui.Text("Type what you want to see, such as \"Nairobi skyline\" or \"red rose\".", 13, "Sub", false, true); readonly Tap more; CancellationTokenSource cancel; string query; int page; readonly StackPanel picked = new() { Margin = new(18, 12, 18, 0) }; readonly Border where = new(); int asked;
    /// <summary>Opens the window. A picture dropped on the panda is shown at once.</summary>
    public static void Open(string start = null, OnlineImage drop = null) { if (open == null) { open = new(); var o = open; o.Closed += (_, _) => { if (open == o) open = null; o.cancel?.Cancel(); o.asked++; Clicked.Changed = null; App.RestSoon(); }; o.Activated += (_, _) => { if (o.IsLoaded) o.Look(); }; Clicked.Changed = () => o.Dispatcher.BeginInvoke(() => o.Look()); o.Beside(Settings.Now.Size / 2 + 8, 580); } open.Activate(); open.box.Focus(); if (drop != null) open.Show(drop); else open.Look(); if (start != null) { open.box.Text = start; open.Go(true); } }
    ImageSearchWindow() : base(520, "Download Image")
    {
        var head = Header("Download Image", () => Dismiss(), Icons.Of(Tools.Get("download"), 24)); var hint = Ui.Text("Or search for a free picture…", 13.5, "Sub").At(3); hint.IsHitTestVisible = false; box.TextChanged += (_, _) => hint.Visibility = box.Text == "" ? Visibility.Visible : Visibility.Collapsed; System.Windows.Automation.AutomationProperties.SetName(box, "Search for a picture");
        var go = Ui.Pill("Search", () => Go(true), true); go.Margin = new(8, 0, 0, 0); var bar = Ui.Dock(null, Ui.Frame(Ui.Dock(Ui.Glyph(I.Search, 15, "Sub").At(2, 0, 9), new Grid { Children = { hint, box } }, null), 38), go).At(18, 12, 18, 0); more = Ui.Pill("Show more", () => Go(false)); more.HorizontalAlignment = HorizontalAlignment.Center; more.Margin = new(0, 8, 0, 10); more.Visibility = Visibility.Collapsed;
        var foot = Ui.Text("Free pictures from Openverse and Wikimedia Commons. Click one to save it in full size.", 11.5, "Sub").At(18, 6, 18, 12); foot.HorizontalAlignment = HorizontalAlignment.Center; var d = new DockPanel(); Folder(); foreach (var e in new UIElement[] { head, picked, where, bar }) { DockPanel.SetDock(e, Dock.Top); d.Children.Add(e); } DockPanel.SetDock(foot, Dock.Bottom); d.Children.Add(foot);
        d.Children.Add(new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Focusable = false, Margin = new(14, 10, 6, 0), Content = Ui.Col(status.At(4, 0, 4, 8), grid, more) }); Panel.Child = d; PreviewKeyDown += (_, e) => { if (e.Key == Key.Enter && box.IsKeyboardFocused) { e.Handled = true; Go(true); } else if (e.Key == Key.Escape) { e.Handled = true; Dismiss(); } };
    }
    async void Go(bool fresh)
    {
        if (fresh) { if (box.Text.Trim() == "") return; query = box.Text.Trim(); page = 0; grid.Children.Clear(); } cancel?.Cancel(); var c = cancel = new(); page++; more.Visibility = Visibility.Collapsed; status.Text = "Searching for large pictures…"; status.Visibility = Visibility.Visible;
        try
        {
            var r = await ImageSearch.Search(query, page, c.Token); if (c.IsCancellationRequested) return; if (r.Count == 0) { status.Text = grid.Children.Count == 0 ? "No large pictures were found. Try simpler words, in English if you can." : "There are no more pictures."; return; }
            status.Visibility = Visibility.Collapsed; foreach (var i in r) grid.Children.Add(Card(i, c.Token)); more.Visibility = Visibility.Visible;
        }
        catch (OperationCanceledException) { }
        catch (Exception e) { if (!c.IsCancellationRequested) status.Text = Runner.Explain(e); }
    }
    string shown;
    /// <summary>Looks for the picture clicked or copied in the browser and shows it on top.</summary>
    async void Look()
    {
        int me = ++asked; if (shown == null) Tip(Clicked.Last != null ? "Finding the picture you clicked…" : null); try { var i = await Clicked.Offer(CancellationToken.None); if (me != asked) return; if (i != null) { if (i.Url != shown) Show(i); } else if (shown == null) Tip(null, Clicked.Last != null); } catch (Exception e) { Log.Write(e); if (me == asked && shown == null) Tip(null); }
    }
    void Tip(string s, bool hidden = false)
    {
        picked.Children.Clear(); var t = Ui.Text(s ?? (hidden ? "This website hides the picture's address. Right-click the picture, choose Copy image, then come back here." : "Click a picture in your browser and it shows up here, ready to save. You can also drag it onto the panda."), 12.5, "Sub", false, true); picked.Children.Add(new Border { CornerRadius = new(11), Padding = new(13, 11, 13, 12), Child = t }.Bg("Grey"));
    }
    void Show(OnlineImage i)
    {
        asked++; shown = i.Url; picked.Children.Clear(); var pic = new Border { Width = 132, Height = 96, CornerRadius = new(9) }.Bg("Pill"); var size = Ui.Text("", 12, "Sub"); var name = Ui.Text(i.Title, 14, "Text", true); name.TextTrimming = TextTrimming.CharacterEllipsis; name.MaxHeight = 38; var site = i.Page == null ? "From your browser" : "From " + new Uri(i.Page).Host.Replace("www.", "");
        var save = Ui.Pill("Download Image", () => Save(i), true); picked.Children.Add(new Border { CornerRadius = new(12), Padding = new(10), Child = Ui.Dock(pic, Ui.Col(Ui.Text("Your picture", 11.5, "Accent", true), name.At(0, 1), Ui.Row(Ui.Text(site, 12, "Sub"), size).At(0, 1), save.At(0, 8)).At(13), null) }.Bg("Grey")); Fill();
        async void Fill()
        {
            try { var d = await WebPicture.Get(i.Url, i.Page, CancellationToken.None); var (b, w, h) = await Task.Run(() => { using var m = new ImageMagick.MagickImage(d); var (x, y) = (m.Width, m.Height); m.Thumbnail(300, 300); return (Ui.Bitmap(m.ToByteArray(ImageMagick.MagickFormat.Png)), x, y); }); if (shown != i.Url) return; i.Width = (int)w; i.Height = (int)h; size.Text = $"  •  {i.SizeText}"; pic.Background = new ImageBrush(b) { Stretch = Stretch.UniformToFill }; }
            catch (Exception e) { Log.Write("Picture preview: " + e.Message); if (shown == i.Url) { shown = null; Clicked.Last = null; Tip(null, true); } }
        }
    }
    static string Downloads => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads"); static string Kept => Settings.Now.PictureFolder is { Length: > 0 } f && Directory.Exists(f) ? f : null;
    void Folder() { where.Margin = new(20, 8, 18, 0); where.Child = Ui.Dock(null, Ui.Text(Kept == null ? "You choose the folder when you save the first picture" : "Saves to " + Path.GetFileName(Kept.TrimEnd('\\')), 12, "Sub").At(0, 3), new Tap(Ui.Text(Kept == null ? "Choose folder" : "Change folder", 12, "Accent", true), "Change folder", () => { if (Ask()) Folder(); }, null, "Hover", 7, new(8, 3, 8, 4), Kept)); }
    bool Ask() { var d = new Microsoft.Win32.OpenFolderDialog { Title = "Where should pictures be saved?", InitialDirectory = Kept ?? Downloads }; if (d.ShowDialog(this) != true) return false; Settings.Now.PictureFolder = d.FolderName; Settings.Now.Save(); return true; }
    /// <summary>Asks for a folder the first time and uses the same one after that.</summary>
    void Save(OnlineImage i) { if (Kept == null && !Ask()) return; Clicked.Last = null; Dismiss(() => _ = Controller.Run(new ConvertJob { Tool = Tools.Get("download"), Extra = i, OutputFolder = Kept })); }
    public void Sample(OnlineImage i) => Show(i);
    static BitmapImage Decode(byte[] d) { var x = new BitmapImage(); x.BeginInit(); x.CacheOption = BitmapCacheOption.OnLoad; x.DecodePixelWidth = 260; x.StreamSource = new MemoryStream(d); x.EndInit(); x.Freeze(); return x; }
    static readonly SemaphoreSlim Lanes = new(4);
    Tap Card(OnlineImage i, CancellationToken ct)
    {
        var pic = new Border { Height = 104, CornerRadius = new(9) }.Bg("Grey"); var size = Ui.Text(i.SizeText, 11.5, "Sub"); size.HorizontalAlignment = HorizontalAlignment.Center; var t = new Tap(Ui.Col(pic, size.At(0, 4)), $"Download {i.Title}, {i.SizeText}", () => Save(i), null, "Hover", 11, new(5), $"{i.Title}\n{i.License}  •  {i.Source}\nClick to save") { Margin = new(2), Zoom = pic };
        Load(); return t;
        async void Load()
        {
            try { await Lanes.WaitAsync(ct); try { var d = await ImageSearch.Preview(i, ct); var b = await Task.Run(() => { try { return Decode(d); } catch (Exception e) when (e is NotSupportedException or IOException or System.Runtime.InteropServices.COMException) { using var m = new ImageMagick.MagickImage(d); m.Thumbnail(260, 260); return Decode(m.ToByteArray(ImageMagick.MagickFormat.Jpeg)); } }, ct); pic.Background = new ImageBrush(b) { Stretch = Stretch.UniformToFill }; Ui.Anim(pic, OpacityProperty, 1, 180, 0); } finally { Lanes.Release(); } }
            catch (OperationCanceledException) { } catch (Exception e) { Log.Write("Preview: " + e.Message); var n = Ui.Text(i.Title, 11.5, "Sub", false, true); n.Margin = new(6); n.TextAlignment = TextAlignment.Center; pic.Child = n; }
        }
    }
}
