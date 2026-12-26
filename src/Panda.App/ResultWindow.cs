using System.Collections.Specialized;
using System.IO.Compression;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Microsoft.Win32;
using Panda.Core;
using Path = System.IO.Path;
namespace Panda.App;

/// <summary>Shows progress, then the finished files or a plain-language reason for a failure.</summary>
public class ResultWindow : Floating
{
    readonly ScaleTransform bar = new(0.02, 1); TextBlock status;
    public ResultWindow() : base(436, "Conversion") { SizeToContent = SizeToContent.Height; PreviewKeyDown += (_, e) => { if (e.Key == Key.Escape && closable) { e.Handled = true; Dismiss(); } }; }
    bool closable = true;
    void Set(string title, UIElement body, Action close, bool activate) { Panel.Child = Ui.Col(Header(title, close, Icons.Of("grid", Tools.Purple, 20)), new Border { Padding = new(18, 14, 18, 12), Child = body }); ShowActivated = activate; double r = PandaWindow.Me.IsOpen ? 154 : Settings.Now.Size / 2 + 6; Beside(r); if (activate) Activate(); }

    public void Progress(ConvertJob j, CancellationTokenSource c)
    {
        closable = false; status = Ui.Text("Starting…", 12.5, "Sub"); bar.BeginAnimation(ScaleTransform.ScaleXProperty, null); bar.ScaleX = .02; var fill = new Border { CornerRadius = new(4), Background = new LinearGradientBrush(Theme.C("#8B5CF6"), Theme.C("#7C3AED"), 0), RenderTransform = bar }; var track = new Border { Height = 8, CornerRadius = new(4), ClipToBounds = true, Child = fill }.Bg("Pill"); Tap stop = null; stop = Ui.Pill("Cancel", () => { c.Cancel(); stop.IsEnabled = false; status.Text = "Stopping…"; }); stop.HorizontalAlignment = HorizontalAlignment.Right; stop.Margin = new(0, 12, 0, 0);
        string name = j.Extra is OnlineImage oi ? oi.Title : j.Tool.Id == "screen" ? "Part of your screen" : j.Files.Count == 0 ? "Your text" : j.Files.Count == 1 ? Path.GetFileName(j.Files[0]) : $"{j.Files.Count} files"; Set(j.Tool.Name, Ui.Col(Ui.Dock(Icons.Of(j.Tool, 34), Ui.Col(Ui.Text(name, 14, "Text", true), status.At(0, 2)).At(12), null).At(0, 0, 0, 12), track, stop), () => { c.Cancel(); status.Text = "Stopping…"; }, false);
    }
    public void Update(double f, string m) { if (status == null || closable) return; status.Text = m; Ui.Anim(bar, ScaleTransform.ScaleXProperty, Math.Max(.02, f), 250); }

    public void Failed(ToolDef t, string why, Action again) => Notice(t.Name, "That did not work", why, "Try Again", again);
    public void Message(ToolDef t, string title, string why, Action pick) => Notice(t.Name, title, why, "Choose Another File", pick);
    void Notice(string head, string title, string why, string button, Action act)
    {
        closable = true; status = null; var badge = new Border { Width = 38, Height = 38, CornerRadius = new(19), Child = Ui.Glyph(I.Alert, 18, "#D97706") }.Bg("Warn"); badge.VerticalAlignment = VerticalAlignment.Top; var row = Ui.Row(Ui.Pill(button, () => Dismiss(act), true), Ui.Pill("Close", () => Dismiss())); Set(head, Ui.Col(Ui.Dock(badge, Ui.Col(Ui.Text(title, 15, "Text", true), Ui.Text(why, 13, "Sub", false, true).At(0, 3)).At(12), null), row.At(0, 14)), () => Dismiss(), true);
    }

    public void Done(ConvertJob j, ConvertResult r)
    {
        closable = true; status = null; var files = r.Files; var col = new StackPanel(); var tick = new Border { Width = 26, Height = 26, CornerRadius = new(13), Background = Theme.B("#16A34A"), Child = Ui.Glyph(I.Check, 12, "#FFFFFF") }; ((System.Windows.Shapes.Path)tick.Child).StrokeThickness = 2.4; tick.HorizontalAlignment = HorizontalAlignment.Right; tick.VerticalAlignment = VerticalAlignment.Bottom;
        var face = new Grid { Width = 58, Height = 58, Children = { new Image { Source = Ui.PandaPic }, tick } }; RenderOptions.SetBitmapScalingMode(face.Children[0], BitmapScalingMode.HighQuality); string from = j.Tool.Id == "download" ? "In your " + Path.GetFileName(Path.GetDirectoryName(r.Files[0])) + " folder" : j.Tool.Id == "screen" ? "From your screen" : j.Files.Count == 0 ? "From your text" : j.Files.Count == 1 ? "From " + Path.GetFileName(j.Files[0]) : $"From {j.Files.Count} files"; col.Children.Add(Ui.Dock(face, Ui.Col(Ui.Text(j.Tool.Id == "screen" ? "Text copied!" : files.Count == 0 ? "Found it!" : j.Tool.Id == "sign" ? "PDF signed!" : j.Tool.Id == "download" ? "Picture saved!" : "Conversion Successful!", 16, "Text", true), Ui.Text(from, 12.5, "Sub").At(0, 2)).At(12), null));
        TextBox edit = null; Border fileRow = null;
        void Row()
        {
            if (files.Count == 0) return; long size = files.Sum(f => File.Exists(f) ? new FileInfo(f).Length : 0); var (ic, c) = Icons.ForFile(files[0]); string n = files.Count == 1 ? Path.GetFileName(files[0]) : $"{files.Count} files"; var name = Ui.Text(n, 13.5, "Text", true); name.ToolTip = string.Join("\n", files.Take(15).Select(Path.GetFileName)); fileRow.Child = Ui.Dock(Icons.Of(ic, c, 30), Ui.Col(name, Ui.Text(Ui.Size(size), 12, "Sub")).At(10), null);
        }
        if (files.Count > 0) { fileRow = new Border { CornerRadius = new(11), Padding = new(10, 8, 10, 8), Margin = new(0, 12, 0, 0) }.Bg(Theme.FilePastel(files[0])); Row(); col.Children.Add(fileRow); }
        if (r.Text != null) { edit = Ui.Field(r.Text, true); System.Windows.Automation.AutomationProperties.SetName(edit, "Converted text"); edit.MaxHeight = edit.MinHeight = files.Count == 0 && j.Tool.Id != "screen" ? 60 : 150; col.Children.Add(Ui.Frame(edit).At(0, 10)); }
        else if (files.Count > 0) { var pic = new Image { MaxHeight = 170, Stretch = Stretch.Uniform, StretchDirection = StretchDirection.DownOnly }; var hold = new Border { CornerRadius = new(11), Padding = new(6), Margin = new(0, 10, 0, 0), Child = pic, Visibility = Visibility.Collapsed }.Bg("Grey"); col.Children.Add(hold); Preview(); async void Preview() { var b = await Thumbs.Get(files[0], 700); if (b == null || !IsVisible) return; pic.Source = b; hold.Visibility = Visibility.Visible; UpdateLayout(); Beside(PandaWindow.Me.IsOpen ? 154 : Settings.Now.Size / 2 + 6); } }
        foreach (var (f, why) in r.Failed.Take(4)) col.Children.Add(Ui.Text($"{f} was skipped. {why}", 12, "#D97706", false, true).At(2, 8)); foreach (var n in r.Notes) col.Children.Add(Ui.Text(n, 12, "Sub", false, true).At(2, 8));

        // the saved text file follows any edits made in the preview
        void SaveEdits() { if (edit != null && files.Count == 1 && files[0].EndsWith(".txt") && edit.Text != r.Text) try { File.WriteAllText(files[0], edit.Text, new System.Text.UTF8Encoding(true)); r.Text = edit.Text; } catch (Exception e) { Log.Write(e); Toast.Show("Your changes could not be saved."); } }
        var a = new WrapPanel { Margin = new(0, 14, -7, 0) }; void Add(string t, Action x, bool p = false, string tip = null) => a.Children.Add(Ui.Pill(t, x, p, tip));
        if (edit != null) Add("Copy Text", () => Copy(() => Clipboard.SetText(edit.Text), "Text copied"), true); if (files.Count > 0) Add("Open File", () => { SaveEdits(); OpenWith.File(files[0]); }, edit == null);
        if (j.Tool.Id == "screen") { Add("Copy Another", ScreenText.Start); Add("Make a File", () => Controller.UseText(edit.Text), false, "Turn the text into a PDF, Word file or picture"); }
        if (files.Count == 0 && Uri.TryCreate(r.Text.Trim(), UriKind.Absolute, out var u) && u.Scheme is "http" or "https") Add("Open Link", () => { if (Uri.TryCreate(r.Text.Trim(), UriKind.Absolute, out var x) && x.Scheme is "http" or "https") Native.Open(x.AbsoluteUri); }, false, "Only open links you trust");
        if (files.Count == 1) Add("Save As", () => { SaveEdits(); SaveAs(files[0]); }); if (files.Count > 1) { Add("Save All", () => SaveAll(files)); Add("Export ZIP", () => Zip(files)); } if (files.Count > 0) Add("Open Folder", () => Native.ShowInFolder(files[0])); col.Children.Add(a);
        if (r.Link != null && r.Link.StartsWith("http")) Add("Picture Details", () => Native.Open(r.Link), false, "Licence and creator, in your browser");
        var b2 = new WrapPanel { Margin = new(0, 0, -7, 0) }; void Add2(string t, Action x) { var l = Ui.Text(t, 12, "Sub"); b2.Children.Add(new Tap(l, t, x, null, "Hover", 7, new(8, 4, 8, 5))); }
        if (Controller.ReadsPdf(j.Tool) && j.Opt("scan") != "1" && j.Files.Any(f => f.EndsWith(".pdf", StringComparison.OrdinalIgnoreCase))) Add2("Text wrong? Read as scan", () => { var again = Controller.Again(j); again.Options["scan"] = "1"; _ = Controller.Run(again); });
        if (files.Count > 0) Add2("Copy", () => { SaveEdits(); Copy(() => { var s = new StringCollection(); s.AddRange([.. files]); Clipboard.SetFileDropList(s); }, files.Count == 1 ? "File copied" : "Files copied"); }); if (files.Count == 1) Add2("Rename", () => { SaveEdits(); var n = Dialogs.Ask("Rename file", "New name", Path.GetFileNameWithoutExtension(files[0])); if (string.IsNullOrWhiteSpace(n)) return; if (n.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0) { Toast.Show("A file name cannot contain \\ / : * ? \" < > |"); return; } var to = Path.Combine(Path.GetDirectoryName(files[0]), n.Trim() + Path.GetExtension(files[0])); if (to == files[0]) return; try { to = Paths.Free(to); File.Move(files[0], to); files[0] = to; Row(); } catch (Exception e) { Log.Write(e); Toast.Show(Runner.Explain(e)); } });
        if (j.Tool.Id != "screen") Add2("Convert Again", () => { if (j.Tool.Id == "sign") { Dismiss(); SignWindow.Open(j.Files[0]); } else _ = Controller.Run(Controller.Again(j)); }); if (j.Tool.Id != "screen") Add2("Try Another Tool", () => Controller.TryAnother(j.Files)); Add2("Close", () => { SaveEdits(); Dismiss(); }); col.Children.Add(b2); Closing += (_, _) => SaveEdits(); Set(j.Tool.Name, col, () => { SaveEdits(); Dismiss(); }, true);
    }
    static void Copy(Action a, string ok) { for (int i = 0; i < 4; i++) try { a(); Toast.Show(ok); return; } catch (System.Runtime.InteropServices.COMException) { System.Threading.Thread.Sleep(60); } Toast.Show("The clipboard is busy. Please try again."); }
    void SaveAs(string f) { var d = new SaveFileDialog { FileName = Path.GetFileName(f), DefaultExt = Path.GetExtension(f), Filter = $"{Path.GetExtension(f).TrimStart('.').ToUpperInvariant()} file|*{Path.GetExtension(f)}" }; if (d.ShowDialog(this) == true && !string.Equals(d.FileName, f, StringComparison.OrdinalIgnoreCase)) Try(() => File.Copy(f, d.FileName, true)); }
    void SaveAll(List<string> files) { var d = new OpenFolderDialog { Title = "Choose where to save the files" }; if (d.ShowDialog(this) == true) Try(() => { foreach (var f in files) File.Copy(f, Paths.Free(Path.Combine(d.FolderName, Path.GetFileName(f)))); }); }
    void Zip(List<string> files) { var d = new SaveFileDialog { FileName = "Converted files.zip", Filter = "ZIP file|*.zip" }; if (d.ShowDialog(this) == true) Try(() => { File.Delete(d.FileName); using var z = ZipFile.Open(d.FileName, ZipArchiveMode.Create); foreach (var g in files.GroupBy(Path.GetFileName)) { int i = 0; foreach (var f in g) z.CreateEntryFromFile(f, i++ == 0 ? g.Key : $"{Path.GetFileNameWithoutExtension(f)} ({i}){Path.GetExtension(f)}"); } }); }
    static void Try(Action a) { try { a(); Toast.Show("Saved"); } catch (Exception e) { Log.Write(e); Toast.Show(Runner.Explain(e)); } }
}
