using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Panda.Core;
namespace Panda.App;

/// <summary>Search for a picture online and save the full-size version with one click.</summary>
public class ImageSearchWindow : Floating
{
    static ImageSearchWindow open; readonly TextBox box = Ui.Field(); readonly UniformGrid grid = new() { Columns = 3, VerticalAlignment = VerticalAlignment.Top }; readonly TextBlock status = Ui.Text("Type what you want to see, such as \"Nairobi skyline\" or \"red rose\".", 13, "Sub", false, true); readonly Tap more; CancellationTokenSource cancel; string query; int page;
    public static void Open(string start = null) { if (open == null) { open = new(); var o = open; o.Closed += (_, _) => { if (open == o) open = null; o.cancel?.Cancel(); App.TrimSoon(); }; o.Beside(Settings.Now.Size / 2 + 8, 580); } open.Activate(); open.box.Focus(); if (start != null) { open.box.Text = start; open.Go(true); } }
    ImageSearchWindow() : base(520, "Download Image")
    {
        var head = Header("Download Image", () => Dismiss(), Icons.Of(Tools.Get("download"), 24)); var hint = Ui.Text("Search for a picture…", 13.5, "Sub").At(3); hint.IsHitTestVisible = false; box.TextChanged += (_, _) => hint.Visibility = box.Text == "" ? Visibility.Visible : Visibility.Collapsed; System.Windows.Automation.AutomationProperties.SetName(box, "Search for a picture");
        var go = Ui.Pill("Search", () => Go(true), true); go.Margin = new(8, 0, 0, 0); var bar = Ui.Dock(null, Ui.Frame(Ui.Dock(Ui.Glyph(I.Search, 15, "Sub").At(2, 0, 9), new Grid { Children = { hint, box } }, null), 38), go).At(18, 12, 18, 0); more = Ui.Pill("Show more", () => Go(false)); more.HorizontalAlignment = HorizontalAlignment.Center; more.Margin = new(0, 8, 0, 10); more.Visibility = Visibility.Collapsed;
        var foot = Ui.Text("Free pictures from Openverse and Wikimedia Commons. Click one to save it in full size.", 11.5, "Sub").At(18, 6, 18, 12); foot.HorizontalAlignment = HorizontalAlignment.Center; var d = new DockPanel(); foreach (var e in new UIElement[] { head, bar }) { DockPanel.SetDock(e, Dock.Top); d.Children.Add(e); } DockPanel.SetDock(foot, Dock.Bottom); d.Children.Add(foot);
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
    static BitmapImage Decode(byte[] d) { var x = new BitmapImage(); x.BeginInit(); x.CacheOption = BitmapCacheOption.OnLoad; x.DecodePixelWidth = 260; x.StreamSource = new MemoryStream(d); x.EndInit(); x.Freeze(); return x; }
    static readonly SemaphoreSlim Lanes = new(4);
    Tap Card(OnlineImage i, CancellationToken ct)
    {
        var pic = new Border { Height = 104, CornerRadius = new(9) }.Bg("Grey"); var size = Ui.Text(i.SizeText, 11.5, "Sub"); size.HorizontalAlignment = HorizontalAlignment.Center; var t = new Tap(Ui.Col(pic, size.At(0, 4)), $"Download {i.Title}, {i.SizeText}", () => { Dismiss(() => _ = Controller.Run(new ConvertJob { Tool = Tools.Get("download"), Extra = i })); }, null, "Hover", 11, new(5), $"{i.Title}\n{i.License}  •  {i.Source}\nClick to save") { Margin = new(2), Zoom = pic };
        Load(); return t;
        async void Load()
        {
            try { await Lanes.WaitAsync(ct); try { var d = await ImageSearch.Thumb(i.Thumb, ct); var b = await Task.Run(() => { try { return Decode(d); } catch (Exception e) when (e is NotSupportedException or IOException or System.Runtime.InteropServices.COMException) { using var m = new ImageMagick.MagickImage(d); m.Thumbnail(260, 260); return Decode(m.ToByteArray(ImageMagick.MagickFormat.Jpeg)); } }, ct); pic.Background = new ImageBrush(b) { Stretch = Stretch.UniformToFill }; Ui.Anim(pic, OpacityProperty, 1, 180, 0); } finally { Lanes.Release(); } }
            catch (OperationCanceledException) { } catch (Exception e) { Log.Write("Preview: " + e.Message); var n = Ui.Text(i.Title, 11.5, "Sub", false, true); n.Margin = new(6); n.TextAlignment = TextAlignment.Center; pic.Child = n; }
        }
    }
}
