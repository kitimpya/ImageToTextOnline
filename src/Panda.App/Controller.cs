using System.Windows;
using System.Windows.Threading;
using Microsoft.Win32;
using Panda.Core;
using Path = System.IO.Path;
namespace Panda.App;

/// <summary>Connects the circle, panel, shortcuts and Explorer menu to the one conversion runner.</summary>
public static class Controller
{
    public static List<string> Files = []; public static MoreToolsWindow More; static ResultWindow result; static CancellationTokenSource cancel; static bool busy; public static bool Busy => busy || Picker.Busy;
    /// <summary>The files Explorer is still telling us about. A quick click on a tool waits for them.</summary>
    public static Task<List<string>> Pending;
    public static void SetFiles(IEnumerable<string> f) { Pending = null; if (Text != null) { Text = null; PandaWindow.Me.Refresh(); } Files = [.. f.Where(File.Exists).Distinct(StringComparer.OrdinalIgnoreCase)]; More?.FilesChanged(); if (Files.Any(Tools.Get("image-text").Accepts)) Ocr.Warm(); }
    /// <summary>Text highlighted in a browser, ready to become a file. Choosing files clears it.</summary>
    public static string Text; public static Task<string> PendingText;
    public static void SetText(string s) { bool had = Text != null; Text = s; if (s != null) { Files = []; Pending = null; } else if (!had) return; More?.FilesChanged(); PandaWindow.Me.Refresh(); }
    /// <summary>A file name from the first words of the text.</summary>
    public static string NameOf(string s) { var n = System.Text.RegularExpressions.Regex.Replace(System.Text.RegularExpressions.Regex.Replace(s.Length > 300 ? s[..300] : s, @"[<>:""/\\|?*\x00-\x1F]", " "), @"\s+", " ").Trim(' ', '.', ',', ';'); if (n.Length > 48) { int cut = n.LastIndexOf(' ', 48); n = n[..(cut > 15 ? cut : 48)].Trim(' ', '.', ',', ';'); } return n == "" ? "Highlighted text" : n; }
    public static List<string> Dropped(IDataObject d) { if (d.GetData(DataFormats.FileDrop) is not string[] a) return []; var f = a.Where(File.Exists).ToList(); if (f.Count < a.Length) Toast.Show("Folders are skipped. Please choose the files inside them."); return f; }

    public static void OpenMore() { result?.Dismiss(); result = null; var m = new MoreToolsWindow(); More = m; m.Closed += (_, _) => { if (More == m) { More = null; PandaWindow.Me.Glow(false); } }; PandaWindow.Me.ReleaseEscape(); More.Beside(154, 560); More.Activate(); }
    public static void CloseMore() { if (More == null) return; var m = More; More = null; PandaWindow.Me.Glow(false); PandaWindow.Me.WatchEscape(); m.Dismiss(); }
    public static void RefreshSelectionSoon()
    {
        var t = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(450) }; t.Tick += async (_, _) => { t.Stop(); var f = await ShellSelection.GetAsync(); if (f.Count > 0 && More is { Pinned: true }) SetFiles(f); }; t.Start();
    }

    public static Task<List<string>> Browse(ToolDef t)
    {
        if (t != null && (t.Categories.Contains("OCR and Text") || t.Id == "bank") && t.Accepts("a.jpg")) Ocr.Warm();   // loads while the person is choosing
        Window owner = Application.Current.Windows.OfType<Floating>().LastOrDefault(w => w.IsVisible && w.IsActive) ?? (Window)(More is { IsVisible: true } ? More : null) ?? PandaWindow.Me;
        return Picker.Open(t == null ? "Choose files" : $"Choose files for {t.Name}", t == null ? "All supported files" : t.Name + " files", t?.Extensions ?? Tools.All.SelectMany(x => x.Extensions).Distinct(), Native.Handle(owner));
    }

    public static async void Launch(ToolDef t, List<string> files = null)
    {
        if (Picker.Busy) return; if (busy) { Toast.Show("Please wait for the current conversion to finish."); return; } Speed.Click(t.Name);
        try
        {
            if (files == null && Pending is { } wait && !t.NoFiles) { Pending = null; SetFiles(await wait); } if (files == null && PendingText is { } soon && t.Input is InputKind.FilesOrText or InputKind.QrForm) { PendingText = null; if (await soon is { } words) SetText(words); }
            var use = files ?? Files; var job = new ConvertJob { Tool = t };
            if (files == null && Text is { } text && (t.Input == InputKind.FilesOrText || t.Input == InputKind.QrForm && text.Length <= 1200)) { SetText(null); CloseMoreUnlessPinned(); job.Text = text; job.Options["name"] = NameOf(text); if (t.Input == InputKind.QrForm) job.Options["type"] = "text"; await Run(job); return; }
            if (t.Input == InputKind.OnlineSearch) { PandaWindow.Me.Close_(); ImageSearchWindow.Open(); return; }
            if (t.Input == InputKind.Screen) { ScreenText.Start(); return; }
            if (t.Input == InputKind.QrForm) use = [];
            else if (use.Count > 0 && !use.All(t.Accepts)) { CloseMoreUnlessPinned(); Show().Message(t, "This tool needs a different file", $"{t.Name} works with {t.FormatsText} files.", () => Pick(t)); return; }
            else if (use.Count > 0 && use.Count < t.MinFiles) { CloseMoreUnlessPinned(); Show().Message(t, "Choose at least two files", $"{t.Name} joins several files. Choose them all together, or select them in the folder first.", () => Pick(t)); return; }
            else if (use.Count == 0 && t.Input == InputKind.Files) { Pick(t); return; }
            CloseMoreUnlessPinned();
            if (use.Count == 0) { if (!Dialogs.Input(t, job)) return; use = job.Files; }
            job.Files = [.. use];
            if (t.Id == "sign") { if (job.Files.Count > 1) Toast.Show("One PDF at a time. The first one is open."); SignWindow.Open(job.Files[0]); return; }
            if (t.Combine && job.Files.Count > 1) { job.Files = [.. job.Files.OrderBy(f => f, Natural.Instance)]; if (!Dialogs.Order(t, job.Files)) return; }
            if (t.Id == "translate" && !await Dialogs.Language(job)) return;
            await Run(job);
        }
        catch (Exception e) { busy = false; Log.Write(e); PandaWindow.Me.Working(false); Show().Failed(t, Runner.Explain(e), () => Launch(t, files)); }
    }
    static async void Pick(ToolDef t) { var f = await Browse(t); if (f.Count == 0) return; SetFiles(f); Launch(t, f); }
    static void CloseMoreUnlessPinned() { if (More is { Pinned: true }) return; PandaWindow.Me.Close_(); }
    public static void ClearResult() { result?.Close(); result = null; }
    static ResultWindow Show() { if (result is not { IsVisible: true }) { result = new ResultWindow(); var r = result; r.Closed += (_, _) => { if (result == r) result = null; }; } return result; }

    public static async Task Run(ConvertJob job)
    {
        var s = Settings.Now; if (job.Tool.Id != "download" || string.IsNullOrEmpty(job.OutputFolder)) job.OutputFolder = string.IsNullOrEmpty(s.OutputFolder) ? null : s.OutputFolder; if (job.Tool.Id != "translate") job.OcrLanguages = Ocr.Installed(s.Reading) ? s.Reading : "auto"; job.Options.TryAdd("dpi", s.Dpi.ToString()); if (s.ScanPdf && ReadsPdf(job.Tool)) job.Options["scan"] = "1";
        busy = true; cancel = new(); job.Cancel = cancel.Token; var w = Show(); w.Progress(job, cancel); PandaWindow.Me.Working(true); job.Progress = new Progress<(double, string)>(p => { if (busy) w.Update(p.Item1, p.Item2); });
        try
        {
            ConvertResult r; while (true) try { r = await Runner.RunAsync(job); break; } catch (PasswordNeededException e) { job.Password = Dialogs.Password(Path.GetFileName(e.File), job.Password != null); if (job.Password == null) throw new OperationCanceledException(); }
            busy = false; s.MarkUsed(job.Tool.Id); if (s.HistoryOn && job.Tool.Id != "screen") { s.History.Insert(0, new() { When = DateTime.Now, ToolId = job.Tool.Id, Sources = [.. job.Files], Outputs = [.. r.Files] }); if (s.History.Count > 100) s.History.RemoveRange(100, s.History.Count - 100); s.Save(); }
            PandaWindow.Me.Working(false); PandaWindow.Me.Happy(); w = Show(); w.Done(job, r); if (job.Tool.Id == "screen") Toast.Show(await ScreenText.Copy(r.Text) ? "Text copied. Press Ctrl+V to paste it." : "The clipboard is busy. Click Copy Text to try again.");
        }
        catch (OperationCanceledException) { busy = false; result?.Dismiss(); result = null; Toast.Show("Conversion cancelled"); }
        catch (Exception e) { busy = false; Log.Write(e); Show().Failed(job.Tool, Runner.Explain(e), () => _ = Run(Again(job))); }
        finally { busy = false; PandaWindow.Me.Working(false); }
    }
    /// <summary>Tools that take the text out of a PDF.</summary>
    public static bool ReadsPdf(ToolDef t) => t.Id is "pdf-word" or "pdf-text" or "pdf-excel" or "pdf-csv" or "pdf-html" or "bank";
    public static ConvertJob Again(ConvertJob j) => new() { Tool = j.Tool, Files = [.. j.Files], Text = j.Text, Options = new(j.Options), Extra = j.Extra, Password = j.Password, OcrLanguages = j.OcrLanguages, OutputFolder = j.Tool.Id == "download" ? j.OutputFolder : null };
    public static async void TryAnother(List<string> files) { result?.Dismiss(); await PandaWindow.Me.Open(false); SetFiles(files); if (More == null) PandaWindow.Me.ShowMore(); }

    /// <summary>Offers the PDF, Word and picture tools for text that was copied from the screen.</summary>
    public static async void UseText(string s) { result?.Dismiss(); await PandaWindow.Me.Open(false); SetText(s); if (More == null) PandaWindow.Me.ShowMore(); }

    public static void Paste()
    {
        try
        {
            if (Clipboard.ContainsFileDropList()) { SetFiles(Clipboard.GetFileDropList().Cast<string>()); return; }
            if (Clipboard.ContainsImage() && Clipboard.GetImage() is { } im) { SetFiles([SavePicture(im, "Pasted picture")]); return; }
        }
        catch (Exception e) { Log.Write(e); }
        Toast.Show("Copy a file or a picture first, then paste it here.");
    }
    static string SavePicture(System.Windows.Media.Imaging.BitmapSource im, string name)
    {
        var dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "Panda Converter"); Directory.CreateDirectory(dir); var p = Paths.Free(Path.Combine(dir, $"{name} {DateTime.Now:yyyy-MM-dd HH.mm.ss}.png"));
        // screenshots can arrive with an empty transparency channel, so save them without it
        var e = new System.Windows.Media.Imaging.PngBitmapEncoder(); e.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(new System.Windows.Media.Imaging.FormatConvertedBitmap(im, System.Windows.Media.PixelFormats.Bgr24, null, 0))); using var s = File.Create(p); e.Save(s); return p;
    }
    /// <summary>Uses the Windows snipping bar and picks the picture up from the clipboard.</summary>
    public static async void Capture()
    {
        uint n = Native.GetClipboardSequenceNumber(); PandaWindow.Me.Close_(); await Task.Delay(250); Native.Open("ms-screenclip:");
        for (int i = 0; i < 240; i++)
        {
            await Task.Delay(250); if (Native.GetClipboardSequenceNumber() == n) continue;
            try { if (Clipboard.ContainsImage() && Clipboard.GetImage() is { } im) { var f = SavePicture(im, "Screen"); await PandaWindow.Me.Open(false); SetFiles([f]); if (More == null) PandaWindow.Me.ShowMore(); return; } } catch (System.Runtime.InteropServices.COMException) { continue; }
            n = Native.GetClipboardSequenceNumber();
        }
    }
    class Natural : IComparer<string> { public static readonly Natural Instance = new(); [System.Runtime.InteropServices.DllImport("shlwapi.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode)] static extern int StrCmpLogicalW(string a, string b); public int Compare(string a, string b) => StrCmpLogicalW(Path.GetFileName(a), Path.GetFileName(b)); }
}

public static class Thumbs
{
    /// <summary>A small picture of an image or the first page of a PDF. Null when there is none.</summary>
    public static Task<System.Windows.Media.Imaging.BitmapImage> Get(string f, uint size) => Task.Run(() =>
    {
        try
        {
            var e = Path.GetExtension(f).ToLowerInvariant(); if (new FileInfo(f).Length > 80_000_000) return null;
            if (e == ".pdf") { SkiaSharp.SKBitmap pg; lock (Tools.PdfGate) pg = PDFtoImage.Conversion.ToImage(File.ReadAllBytes(f), 0, null, new(Dpi: 60)); using var b = pg; using var d = b.Encode(SkiaSharp.SKEncodedImageFormat.Png, 90); return Ui.Bitmap(d.ToArray()); }
            if (e != ".svg" && Tools.Get("image-text").Extensions.Contains(e)) { using var im = Img.Load(f); im.Thumbnail(size, size); return Ui.Bitmap(im.ToByteArray(ImageMagick.MagickFormat.Png)); }
        }
        catch (Exception) { }
        return null;
    });
}
