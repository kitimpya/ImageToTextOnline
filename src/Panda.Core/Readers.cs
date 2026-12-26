using ImageMagick;
using SkiaSharp;
using Microsoft.ML.OnnxRuntime;
using Microsoft.ML.OnnxRuntime.Tensors;
using RapidOcrNet;
using UglyToad.PdfPig;
using UglyToad.PdfPig.DocumentLayoutAnalysis.WordExtractor;
namespace Panda.Core;

/// <summary>Reads text in pictures with PP-OCRv6. The small fast model runs first; the larger one only re-reads pictures that were hard.</summary>
public static class Ocr
{
    // Latin-script languages, Chinese and Japanese share one model. These scripts have their own.
    public static readonly (string Code, string Name, string Model, string Sha)[] Scripts =
    [
        ("auto", "Automatic (English, Swahili, French, Spanish and 46 more)", null, null), ("ar", "Arabic", "arabic", "14aaedcd75825982689ecf5cd64ab33ee083215a"), ("ru", "Russian and Ukrainian", "eslav", "9a32171fc5718746875e1a261818884517975013"), ("hi", "Hindi and Marathi", "devanagari", "251aec19e36739540d35e2cc943f6aa7503b98e5"),
    ];
    public static string UserData => Path.Combine(Paths.Data, "ocr");
    static string Bundled(string f) => Path.Combine(Paths.Bundled, "ocr", f);
    public static bool Sharp => File.Exists(Path.Combine(UserData, "best.onnx"));
    public static bool Installed(string code) => code == "auto" || File.Exists(Path.Combine(UserData, code + ".onnx"));
    public static Task Download(string code, IProgress<(double, string)> p, CancellationToken ct)
    {
        var s = Scripts.FirstOrDefault(x => x.Code == code); Directory.CreateDirectory(UserData); var http = new HttpClient();
        return Translator.Fetch(http, code == "best" ? "https://huggingface.co/PaddlePaddle/PP-OCRv6_small_rec_onnx/resolve/b8f84f0b80c529de40b4fbb3544b84fa7233a513/inference.onnx" : $"https://huggingface.co/PaddlePaddle/{s.Model}_PP-OCRv5_mobile_rec_onnx/resolve/{s.Sha}/inference.onnx", Path.Combine(UserData, code + ".onnx"), n => p?.Report((Math.Min(1, n / (code == "best" ? 21e6 : 8e6)), "Downloading…")), ct);
    }

    static readonly object Gate = new(); static readonly Dictionary<string, RapidOcr> Engines = []; static InferenceSession page; static DateTime used; static Timer idle; static int active;
    static int Threads => Math.Clamp(Environment.ProcessorCount / 2, 2, 8);
    /// <summary>How many pages are read at the same time.</summary>
    public static int Together => Environment.GetEnvironmentVariable("PANDA_PAGES") is { } v && int.TryParse(v, out int n) ? n : Math.Clamp(Environment.ProcessorCount / 2, 1, 4);
    /// <summary>ONNX Runtime normally keeps every buffer it ever used. Turning that off keeps memory small.</summary>
    static SessionOptions Session() => new() { IntraOpNumThreads = Threads, InterOpNumThreads = 1, EnableCpuMemArena = false, EnableMemoryPattern = false, GraphOptimizationLevel = GraphOptimizationLevel.ORT_ENABLE_ALL, LogSeverityLevel = OrtLoggingLevel.ORT_LOGGING_LEVEL_ERROR };
    static RapidOcr Engine(string code)
    {
        lock (Gate)
        {
            used = DateTime.UtcNow; idle ??= new Timer(_ => Rest(), null, 15000, 15000); if (Engines.TryGetValue(code, out var e)) return e;
            var rec = code == "fast" ? Bundled("fast.onnx") : Path.Combine(UserData, code + ".onnx"); if (!File.Exists(rec)) throw new FriendlyException("This language has not been downloaded yet. You can add it in Settings.");
            e = new RapidOcr(); e.InitModels(RapidOcrModelSet.PPOCRv6Small with { DetModelPath = Bundled("det.onnx"), RecModelPath = rec, ClsModelPath = Bundled("line.onnx"), KeysPath = Bundled(code + ".txt") }, Session()); return Engines[code] = e;
        }
    }
    /// <summary>Loads the models early, once a picture is chosen, so the first conversion starts at once.</summary>
    public static void Warm() => new Thread(() => { try { Engine("fast"); lock (Gate) Page(); } catch (Exception e) { Log.Write(e); } }) { IsBackground = true, Priority = ThreadPriority.BelowNormal }.Start();
    public static void Unload() { used = DateTime.MinValue; Rest(); }
    /// <summary>Gives the memory back after one quiet minute.</summary>
    static void Rest() { lock (Gate) { if (active > 0 || Engines.Count == 0 || DateTime.UtcNow - used < TimeSpan.FromSeconds(60)) return; foreach (var e in Engines.Values) e.Dispose(); Engines.Clear(); page?.Dispose(); page = null; Second.Rest(); } Released?.Invoke(); }
    public static event Action Released;
    public static void ForgetSharp() { lock (Gate) { if (Engines.Remove("best", out var e)) e.Dispose(); } try { File.Delete(Path.Combine(UserData, "best.onnx")); } catch (IOException e) { Log.Write(e); } }
    static InferenceSession Page() => page ??= new InferenceSession(Bundled("page.onnx"), Session());

    /// <summary>How many quarter turns the page needs to be upright.</summary>
    static int Turns(IMagickImage<byte> im)
    {
        using var s = im.Clone(); double k = 256.0 / Math.Min(s.Width, s.Height); s.Resize(new MagickGeometry((uint)Math.Max(224, Math.Round(s.Width * k)), (uint)Math.Max(224, Math.Round(s.Height * k))) { IgnoreAspectRatio = true }); s.Crop(224, 224, Gravity.Center); s.ResetPage(); var px = s.ToByteArray(MagickFormat.Bgr);
        var t = new DenseTensor<float>([1, 3, 224, 224]); float[] mean = [.485f, .456f, .406f], std = [.229f, .224f, .225f]; for (int i = 0; i < 224 * 224; i++) for (int c = 0; c < 3; c++) t[0, c, i / 224, i % 224] = (px[i * 3 + c] / 255f - mean[c]) / std[c];
        InferenceSession e; lock (Gate) e = Page(); using var r = e.Run([NamedOnnxValue.CreateFromTensor(e.InputMetadata.Keys.First(), t)]); var p = r[0].AsEnumerable<float>().ToArray(); int b = Array.IndexOf(p, p.Max()); return p[b] > .8f ? b : 0;
    }

    public static PageWords Read(string file, ConvertJob job, bool table = false) { using var im = Img.Load(file); return Read(im, job, table); }

    /// <summary>Reads a photo or scan of a page. A picture shaped like paper becomes a page of that size.</summary>
    public static PageWords ReadPage(string file, ConvertJob job)
    {
        using var im = Img.Load(file); im.BackgroundColor = MagickColors.White; im.Alpha(AlphaAction.Remove); im.ColorSpace = ColorSpace.sRGB; int turn = Turns(im); if (turn > 0) { im.Rotate(360 - 90 * turn); im.ResetPage(); }
        double r = (double)im.Height / im.Width, w = r < 1 ? r < .73 && r > .65 ? 842 : r <= .81 && r >= .73 ? 792 : 595 : r is >= 1.24 and < 1.35 ? 612 : 595; if (r * w > 1500) w = 1500 / r; return Read(im, job, false, w / im.Width, true, true);
    }

    /// <summary>Text on a screen is upright but small, so it is made larger and only turned when it cannot be read as it is.</summary>
    public static PageWords ReadScreen(IMagickImage<byte> im, ConvertJob job)
    {
        im.BackgroundColor = MagickColors.White; im.Alpha(AlphaAction.Remove); using (var px = im.GetPixels()) im.BorderColor = px.GetPixel(0, 0).ToColor(); im.Border(12); im.ResetPage(); double k = Math.Clamp(2400.0 / Math.Max(im.Width, im.Height), 1, 2); if (k > 1) im.Resize(new Percentage(k * 100)); return Read(im, job, false, 1 / k, true);
    }

    public static PageWords Read(IMagickImage<byte> im, ConvertJob job, bool table = false, double scale = 1, bool upright = false, bool layout = false)
    {
        Interlocked.Increment(ref active);
        try
        {
            job.Report(0.1, "Preparing the picture…"); im.BackgroundColor = MagickColors.White; im.Alpha(AlphaAction.Remove); im.ColorSpace = ColorSpace.sRGB; im.Depth = 8; double k = scale;
            if (Math.Max(im.Width, im.Height) > 3200) { double d = 3200.0 / Math.Max(im.Width, im.Height); im.Resize(new Percentage(d * 100)); k /= d; }
            var code = job.OcrLanguages is "ar" or "ru" or "hi" ? job.OcrLanguages : "fast"; int turn = upright ? 0 : Turns(im); if (turn > 0) { im.Rotate(360 - 90 * turn); im.ResetPage(); }
            if (layout || table) Scan.Straighten(im); var res = Run(code); double q = Quality(res);
            if (turn > 0 && q < .8) { im.Rotate(90 * turn); im.ResetPage(); var r0 = Run(code); if (Quality(r0) >= q) (res, q) = (r0, Quality(r0)); else { im.Rotate(360 - 90 * turn); im.ResetPage(); } }
            if (upright && q < .8 && (turn = Turns(im)) > 0) { im.Rotate(360 - 90 * turn); im.ResetPage(); var r0 = Run(code); if (Quality(r0) > q) (res, q) = (r0, Quality(r0)); else { im.Rotate(90 * turn); im.ResetPage(); } }
            if (code == "fast" && Sharp && q < .93 && res.Count > 0) { job.Report(0.55, "Taking a closer look…"); var r1 = Run("best"); if (Quality(r1) > q) res = r1; }
            job.Report(0.9, "Arranging the text…"); if (layout) { var pg = Words(res, im, 1, false); pg.Points = k; pg = Scan.Page(im, pg, k, part => Words(Run(code, part), part, 1, false)); if (pg.Words.Count > 0) pg.Rules = Rules(im, k, pg.Words.Select(w => w.B - w.Y).OrderBy(x => x).ElementAt(pg.Words.Count / 2) / k); if (code == "fast") Second.Check(im, pg.Words.Concat(pg.Floats.Where(f => f.Words != null).SelectMany(f => f.Words)), k); return pg; }
            var plain = Words(res, im, k, table); if (code == "fast" && !job.Quick) Second.Check(im, plain.Words, k); return plain;
        }
        finally { Interlocked.Decrement(ref active); lock (Gate) used = DateTime.UtcNow; }

        List<TextBlock> Run(string code, IMagickImage<byte> of = null)
        {
            var e = Engine(code); job.Report(0.25, "Reading the text…"); using var b = Bitmap(of ?? im);
            var r = e.DetectAsync(b, RapidOcrOptions.PPOCRv6 with { LimitSideLen = 448, MaxSideLen = 1600, ReturnWordBox = true, DoAngle = false }, new Step(p => job.Progress?.Report((.3 + .5 * p.Item1 / Math.Max(1, p.Item2), "Reading the text…"))), job.Cancel).GetAwaiter().GetResult(); return [.. r.TextBlocks.Where(t => !string.IsNullOrWhiteSpace(t.Text))];
        }
    }
    class Step(Action<(int, int)> a) : IProgress<(int, int)> { public void Report((int, int) v) => a(v); }
    static double Quality(List<TextBlock> r) { int n = r.Sum(t => t.CharScores?.Length ?? 0); return n == 0 ? 0 : r.Sum(t => t.CharScores?.Sum(c => (double)c) ?? 0) / n; }
    static SKBitmap Bitmap(IMagickImage<byte> im) { var b = new SKBitmap(new SKImageInfo((int)im.Width, (int)im.Height, SKColorType.Bgra8888, SKAlphaType.Opaque)); var a = im.ToByteArray(MagickFormat.Bgra); System.Runtime.InteropServices.Marshal.Copy(a, 0, b.GetPixels(), a.Length); return b; }
    static bool Joined(string s) => s.Any(c => c is >= '\u2E80' and <= '\u9FFF' or >= '\uF900' and <= '\uFAFF' or >= '\u0600' and <= '\u06FF');

    static PageWords Words(List<TextBlock> res, IMagickImage<byte> im, double k, bool table)
    {
        // straighten a tilted picture by turning the positions, not the pixels
        var tilt = res.Select(t => (A: Math.Atan2(t.BoxPoints[1].Y - t.BoxPoints[0].Y, t.BoxPoints[1].X - t.BoxPoints[0].X), L: Len(t.BoxPoints[0], t.BoxPoints[1]))).Where(x => Math.Abs(x.A) < .6).OrderBy(x => x.A).ToList(); double half = tilt.Sum(x => x.L) / 2, sum = 0, ang = 0; foreach (var x in tilt) { sum += x.L; if (sum >= half) { ang = x.A; break; } }
        if (Math.Abs(ang) < .003) ang = 0; double cx = im.Width / 2.0, cy = im.Height / 2.0, co = Math.Cos(-ang), si = Math.Sin(-ang); var pg = new PageWords { Ocr = true, Width = im.Width * k, Height = im.Height * k, Angle = ang };
        foreach (var t in res)
        {
            double line = Len(t.BoxPoints[0], t.BoxPoints[3]); var parts = Joined(t.Text) || t.WordResults is not { Length: > 0 } ? [(t.Text, t.BoxPoints, t.CharScores is { Length: > 0 } cs ? cs.Average() : .9f)] : t.WordResults.Select(w => (w.Text, w.BoxPoints, w.Score)).ToList();
            foreach (var (text, b, score) in parts)
            {
                if (string.IsNullOrWhiteSpace(text)) continue; var show = Scan.Neat(RightToLeft(text.Trim())); double x = b.Average(p => p.X) - cx, y = b.Average(p => p.Y) - cy, w = Len(b[0], b[1]) / 2, h = line * .4; (x, y) = (cx + x * co - y * si, cy + x * si + y * co);
                pg.Words.Add(new Word { Text = show, X = (x - w) * k, R = (x + w) * k, Y = (y - h) * k, B = (y + h) * k, Size = line * .74 * k, Conf = score * 100 });
            }
        }
        if (table) { if (ang != 0) { im.Distort(DistortMethod.ScaleRotateTranslate, -ang * 180 / Math.PI); im.ResetPage(); } double med = pg.Words.Count == 0 ? 20 : pg.Words.Select(w => (w.B - w.Y) / k).OrderBy(x => x).ElementAt(pg.Words.Count / 2); pg.Rules = Rules(im, k, med); }
        return pg;
    }
    /// <summary>The Arabic model reads letters from left to right, so its lines are put back in reading order. Numbers keep theirs.</summary>
    static string RightToLeft(string s)
    {
        if (!s.Any(c => c is >= '\u0600' and <= '\u06FF')) return s; var a = s.ToCharArray(); Array.Reverse(a);
        return System.Text.RegularExpressions.Regex.Replace(new string(a), @"[A-Za-z0-9\u0660-\u0669](?:[A-Za-z0-9\u0660-\u0669 .,:/@+-]*[A-Za-z0-9\u0660-\u0669])?", m => { var b = m.Value.ToCharArray(); Array.Reverse(b); return new string(b); });
    }
    static double Len(SKPointI a, SKPointI b) => Math.Sqrt(Math.Pow(a.X - b.X, 2) + Math.Pow(a.Y - b.Y, 2));

    /// <summary>Finds the long straight lines of a table.</summary>
    static List<Rule> Rules(IMagickImage<byte> im, double k, double text)
    {
        using var g = im.Clone(); g.ColorSpace = ColorSpace.Gray; int w = (int)g.Width, h = (int)g.Height; var a = g.ToByteArray(MagickFormat.Gray); var r = new List<Rule>(); if (a.Length < w * h) return r;
        // a pixel counts as ink when it is darker than its surroundings, so shadows and coloured cells do not matter
        var sum = new long[(w + 1) * (h + 1)]; for (int y = 0; y < h; y++) { long row = 0; for (int x = 0; x < w; x++) { row += a[y * w + x]; sum[(y + 1) * (w + 1) + x + 1] = sum[y * (w + 1) + x + 1] + row; } }
        var ink = new bool[w * h]; const int R = 12; Parallel.For(0, h, y => { int y0 = Math.Max(0, y - R), y1 = Math.Min(h, y + R + 1); for (int x = 0; x < w; x++) { int x0 = Math.Max(0, x - R), x1 = Math.Min(w, x + R + 1); long t = sum[y1 * (w + 1) + x1] - sum[y0 * (w + 1) + x1] - sum[y1 * (w + 1) + x0] + sum[y0 * (w + 1) + x0]; ink[y * w + x] = a[y * w + x] < (double)t / ((y1 - y0) * (x1 - x0)) - 14; } });
        void Scan(int n, int m, bool horizontal)
        {
            int min = (int)Math.Max(24, text * (horizontal ? 3 : 1.7)); var open = new List<(int From, int To, int First, int Last)>();
            for (int i = 0; i <= n; i++)
            {
                var runs = new List<(int, int)>(); if (i < n) { int s = -1, miss = 0; for (int j = 0; j <= m; j++) { bool dark = j < m && ink[horizontal ? i * w + j : j * w + i]; if (dark) { if (s < 0) s = j; miss = 0; } else if (s >= 0 && (++miss > 1 || j == m)) { if (j - miss - s >= min) runs.Add((s, j - miss)); s = -1; miss = 0; } } }
                for (int q = open.Count - 1; q >= 0; q--) { var o = open[q]; int f = runs.FindIndex(x => x.Item1 < o.To && x.Item2 > o.From); if (f >= 0) { open[q] = (Math.Min(o.From, runs[f].Item1), Math.Max(o.To, runs[f].Item2), o.First, i); runs.RemoveAt(f); } else if (i - o.Last > 2 || i == n) { if (o.Last - o.First < 12) { double mid = (o.First + o.Last) / 2.0 * k; r.Add(new(horizontal, mid, o.From * k, o.To * k)); } open.RemoveAt(q); } }
                foreach (var (f, t) in runs) open.Add((f, t, i, i));
            }
        }
        Scan(h, w, true); Scan(w, h, false); return r;
    }
}

public static class PdfRead
{
    public static List<PageWords> Read(string file, ConvertJob job, bool images = false, bool table = false, bool layout = false)
    {
        var pages = new List<PageWords>(); byte[] bytes = null; bool scan0 = job.Opt("scan") == "1"; int done = 0; var room = new SemaphoreSlim(Ocr.Together); var work = new List<Task>();
        using var doc = Open(file, job); int n = doc.NumberOfPages;
        for (int i = 1; i <= n; i++)
        {
            job.Cancel.ThrowIfCancellationRequested(); if (work.Count == 0) job.Report(0.05 + 0.8 * (i - 1) / n, $"Reading page {i} of {n}…");
            var p = doc.GetPage(i); var pw = new PageWords { Width = p.Width, Height = p.Height };
            foreach (var w in p.GetWords(NearestNeighbourWordExtractor.Instance))
            {
                if (string.IsNullOrWhiteSpace(w.Text)) continue;
                var b = w.BoundingBox; var l = w.Letters[0]; double size = l.PointSize > 1 ? l.PointSize : Math.Max(4, b.Height);
                double x0 = Math.Min(b.Left, b.Right), x1 = Math.Max(b.Left, b.Right), bottom = p.Height - w.Letters.Min(q => q.StartBaseLine.Y);
                pw.Words.Add(new Word { Text = w.Text, X = x0, R = x1, Y = bottom - size * 0.75, B = bottom + size * 0.2, Size = size, Base = bottom, Bold = Has(l.FontName, "bold", "black", "heavy", "semibold"), Italic = Has(l.FontName, "italic", "oblique"), Font = Family(l.FontName), Color = Hex(l.Color) });
            }
            pw.Rules = Rules(p); if (layout) pw.Shade = Fills(p);
            // a scan with an invisible text layer looks best when the picture itself is read
            bool hidden = layout && p.Letters.Count > 0 && p.Letters.Count(l => l.RenderingMode == UglyToad.PdfPig.Core.TextRenderingMode.Neither) > p.Letters.Count * .8 && p.GetImages().Any();
            // text that comes out as signs without a meaning, or that the person does not trust
            bool garbled = p.Letters.Count > 20 && p.Letters.Count(l => l.Value is { Length: > 0 } v && (v[0] == '\uFFFD' || v[0] < ' ' || v[0] >= '\uE000' && v[0] < '\uF900')) > p.Letters.Count * .3;
            if (scan0 || garbled || (hidden || pw.Words.Sum(w => w.Text.Length) < 12) && p.GetImages().Any())
            {
                // scanned pages take the longest, so several are read side by side
                bytes ??= File.ReadAllBytes(file); int at = pages.Count, no = i; pages.Add(pw); var all = bytes; room.Wait(job.Cancel); if (work.FirstOrDefault(t => t.IsFaulted) is { } bad) { try { Task.WaitAll([.. work]); } catch (AggregateException) { } System.Runtime.ExceptionServices.ExceptionDispatchInfo.Throw(bad.Exception.InnerException); }
                work.Add(Task.Run(() =>
                {
                    try
                    {
                        SKBitmap scan; lock (Tools.PdfGate) scan = PDFtoImage.Conversion.ToImage(all, no - 1, job.Password, new(Dpi: 220)); using var bmp = scan; using var im = Img.From(bmp); var sub = new ConvertJob { OcrLanguages = job.OcrLanguages, Cancel = job.Cancel };
                        var read = Ocr.Read(im, sub, table, 72.0 / 220, false, layout); lock (pages) pages[at] = read; int k = Interlocked.Increment(ref done); job.Report(0.05 + 0.8 * k / n, $"Read {k} of {n} pages…");
                    }
                    finally { room.Release(); }
                }));
                continue;
            }
            else if (images)
                foreach (var im in p.GetImages())
                {
                    if (im.BoundingBox.Width < 24 || im.BoundingBox.Height < 24) continue;
                    byte[] d = null; if (im.TryGetPng(out var png)) d = png; else { var raw = im.RawBytes.ToArray(); if (raw.Length > 3 && raw[0] == 0xFF && raw[1] == 0xD8) d = raw; }
                    if (d != null) pw.Images.Add((d, p.Height - im.BoundingBox.Top, im.BoundingBox.Width, im.BoundingBox.Height)); if (d != null && layout) pw.Floats.Add(new Float { Data = d, X = im.BoundingBox.Left, Y = p.Height - im.BoundingBox.Top, W = im.BoundingBox.Width, H = im.BoundingBox.Height, Alt = "Picture" });
                }
            if (layout && !pw.Ocr && pw.Words.Count > 0 && p.Paths.Any(q => !q.IsClipping))
            {
                try { bytes ??= File.ReadAllBytes(file); SKBitmap shot; lock (Tools.PdfGate) shot = PDFtoImage.Conversion.ToImage(bytes, i - 1, job.Password, new(Dpi: 150)); using var b2 = shot; using var im2 = Img.From(b2); Scan.Art(im2, pw, 72.0 / 150); } catch (Exception e) { Log.Write(e); }
            }
            lock (pages) pages.Add(pw);
        }
        try { Task.WaitAll([.. work]); } catch (AggregateException e) { System.Runtime.ExceptionServices.ExceptionDispatchInfo.Throw(e.InnerExceptions.FirstOrDefault(x => x is OperationCanceledException) ?? e.InnerExceptions[0]); }
        return pages;
    }
    /// <summary>The whole document as it looks: page sizes, letterheads, typefaces, spacing and tables.</summary>
    /// <summary>Print uses curved apostrophes; the reader gives straight ones.</summary>
    public static void Curly(IEnumerable<PageWords> pages) { foreach (var w in pages.Where(p => p.Ocr).SelectMany(p => p.Words.Concat(p.Floats.Where(f => f.Words != null).SelectMany(f => f.Words)))) if (w.Text.Contains('\'')) w.Text = System.Text.RegularExpressions.Regex.Replace(w.Text, @"(?<=\p{L})'(?=\p{L}|$)", "’"); }
    public static List<Block> Exact(string file, ConvertJob job, ConvertResult r)
    {
        var pages = Read(file, job, true, false, true); Scan.Agree(pages); Curly(pages); if (pages.Any(p => p.Ocr)) Tools.Note(r, "Some pages are scans, so the text was read from the picture. Please check names and numbers."); if (pages.Any(p => p.Floats.Count > 0)) Tools.Note(r, "Logos and signatures are Word shapes: click one to move, recolour or delete it. Letterheads are in the header, so double-click there to edit them."); if (pages.All(p => p.Words.Count == 0 && p.Images.Count == 0)) throw new FriendlyException("No text was found in this PDF."); return [.. Panda.Core.Exact.Running(pages).SelectMany(Panda.Core.Exact.Page)];
    }
    static bool Has(string n, params string[] k) => n != null && k.Any(x => n.Contains(x, StringComparison.OrdinalIgnoreCase));
    static readonly (string, string)[] Known = [("liberationserif", "Times New Roman"), ("tinos", "Times New Roman"), ("nimbusrom", "Times New Roman"), ("liberationsansnarrow", "Arial Narrow"), ("arialnarrow", "Arial Narrow"), ("liberationsans", "Arial"), ("arimo", "Arial"), ("nimbussan", "Arial"), ("liberationmono", "Courier New"), ("nimbusmon", "Courier New"), ("cousine", "Courier New"), ("carlito", "Calibri"), ("caladea", "Cambria"), ("gelasio", "Georgia"), ("dejavusans", "Verdana"), ("timesnewroman", "Times New Roman"), ("bookmanoldstyle", "Bookman Old Style"), ("segoeui", "Segoe UI"), ("comicsans", "Comic Sans MS"), ("trebuchet", "Trebuchet MS")];
    static string Family(string n)
    {
        if (n == null) return null; n = n.Contains('+') ? n[(n.IndexOf('+') + 1)..] : n; var flat = n.Replace("-", "").Replace(" ", "").ToLowerInvariant(); foreach (var (key, name) in Known) if (flat.StartsWith(key)) return name; n = System.Text.RegularExpressions.Regex.Replace(n.Split(',', '-')[0], "(PSMT|PS|MT)$", "");
        n = System.Text.RegularExpressions.Regex.Replace(n, "(Bold|Italic|Regular|Oblique)+$", "", System.Text.RegularExpressions.RegexOptions.IgnoreCase); return n switch { "Helvetica" => "Arial", "Times" or "TimesNewRoman" => "Times New Roman", "Courier" or "CourierNew" => "Courier New", "" => null, _ => System.Text.RegularExpressions.Regex.Replace(n, "(?<=[a-z])(?=[A-Z])", " ") };
    }
    static string Hex(UglyToad.PdfPig.Graphics.Colors.IColor c) { try { if (c == null) return null; var (r, g, b) = c.ToRGBValues(); string h = $"{(int)Math.Round(r * 255):X2}{(int)Math.Round(g * 255):X2}{(int)Math.Round(b * 255):X2}"; return h is "000000" or "FFFFFF" ? null : h; } catch { return null; } }
    /// <summary>Coloured boxes behind the text.</summary>
    static Func<double, double, double, double, string> Fills(UglyToad.PdfPig.Content.Page p)
    {
        var f = new List<(double X0, double Y0, double X1, double Y1, string C)>(); try { foreach (var path in p.Paths) if (!path.IsClipping && path.IsFilled && f.Count < 5000 && path.GetBoundingRectangle() is { } b && b.Height > 5 && b.Width > 8 && (Hex(path.FillColor) ?? (path.FillColor?.ToRGBValues() is (0, 0, 0) ? "000000" : "FFFFFF")) is var c) f.Add((b.Left, p.Height - b.Top, b.Right, p.Height - b.Bottom, c)); } catch (Exception e) { Log.Write(e); }
        return (x0, y0, x1, y1) => { double x = (x0 + x1) / 2, y = (y0 + y1) / 2; int i = f.FindLastIndex(b => x > b.X0 && x < b.X1 && y > b.Y0 && y < b.Y1 && (b.X1 - b.X0) * (b.Y1 - b.Y0) < p.Width * p.Height * .8); return i < 0 || f[i].C == "FFFFFF" ? null : f[i].C; };
    }
    /// <summary>Drawn lines and box edges, which show where table cells are.</summary>
    static List<Rule> Rules(UglyToad.PdfPig.Content.Page p)
    {
        var r = new List<Rule>(); double H = p.Height;
        void Edge(double x0, double y0, double x1, double y1) { if (Math.Abs(y0 - y1) < 1 && Math.Abs(x1 - x0) > 8) r.Add(new(true, H - (y0 + y1) / 2, Math.Min(x0, x1), Math.Max(x0, x1))); else if (Math.Abs(x0 - x1) < 1 && Math.Abs(y1 - y0) > 5) r.Add(new(false, (x0 + x1) / 2, H - Math.Max(y0, y1), H - Math.Min(y0, y1))); }
        try
        {
            foreach (var path in p.Paths)
            {
                if (path.IsClipping || r.Count > 20000) continue;
                foreach (var s in path)
                {
                    if (s.GetBoundingRectangle() is not { } b) continue; bool thinH = b.Height < 2.5 && b.Width > 8, thinV = b.Width < 2.5 && b.Height > 5;
                    if (thinH) Edge(b.Left, (b.Top + b.Bottom) / 2, b.Right, (b.Top + b.Bottom) / 2); else if (thinV) Edge((b.Left + b.Right) / 2, b.Bottom, (b.Left + b.Right) / 2, b.Top);
                    else if (path.IsStroked) { if (s.IsDrawnAsRectangle) { Edge(b.Left, b.Bottom, b.Right, b.Bottom); Edge(b.Left, b.Top, b.Right, b.Top); Edge(b.Left, b.Bottom, b.Left, b.Top); Edge(b.Right, b.Bottom, b.Right, b.Top); } else foreach (var c in s.Commands.OfType<UglyToad.PdfPig.Core.PdfSubpath.Line>()) Edge(c.From.X, c.From.Y, c.To.X, c.To.Y); }
                }
            }
        }
        catch (Exception e) { Log.Write(e); }
        return r;
    }
    static PdfDocument Open(string file, ConvertJob job)
    {
        try { return PdfDocument.Open(file, new ParsingOptions { Password = job.Password ?? "", UseLenientParsing = true }); }
        catch (UglyToad.PdfPig.Exceptions.PdfDocumentEncryptedException) { throw new PasswordNeededException(file); }
    }
    public static List<Block> Blocks(string file, ConvertJob job, ConvertResult r, bool images)
    {
        var pages = Read(file, job, images); if (pages.Any(p => p.Ocr)) Tools.Note(r, "Some pages are scans, so the text was read from the picture. Please check the results.");
        var all = new List<Block>();
        for (int i = 0; i < pages.Count; i++) { if (i > 0) all.Add(new PageBreak()); all.AddRange(Layout.Blocks(pages[i])); }
        if (!all.Any(b => b is Para or Table or Picture)) throw new FriendlyException("No text was found in this PDF.");
        return all;
    }
}

public static class Img
{
    public static MagickImage Load(string file)
    {
        try { var im = new MagickImage(file); im.AutoOrient(); return im; }
        catch (MagickException) { throw new FriendlyException($"\"{Path.GetFileName(file)}\" is not an image that can be opened."); }
    }
    public static MagickImage From(SKBitmap b) { using var d = b.Encode(SKEncodedImageFormat.Png, 90); return new MagickImage(d.ToArray()); }
}
