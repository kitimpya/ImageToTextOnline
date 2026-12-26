using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using ClosedXML.Excel;
using CsvHelper;
using CsvHelper.Configuration;
using DocumentFormat.OpenXml.Packaging;
using ImageMagick;
using PdfSharp.Pdf.IO;
using QRCoder;
using SkiaSharp;
using W = DocumentFormat.OpenXml.Wordprocessing;
using ZXing;
using ZXing.Common;
namespace Panda.Core;

/// <summary>The central registry. The circle, panel, shortcuts and Explorer menu all read this list.</summary>
public static class Tools
{
    public const string Green = "#16A34A", Red = "#EF4444", Blue = "#2563EB", Emerald = "#059669", Orange = "#F97316", Sky = "#0EA5E9", Purple = "#8B5CF6", Dark = "#166534", Indigo = "#4F46E5";
    static readonly string[] Images = [".jpg", ".jpeg", ".png", ".webp", ".bmp", ".tif", ".tiff", ".gif", ".heic", ".heif", ".jfif"], Pdf = [".pdf"], WordX = [".docx", ".doc", ".docm"], Excel = [".xlsx", ".xls", ".xlsm"], Ppt = [".pptx", ".ppt", ".pptm"], Txt = [".txt", ".md", ".log"];
    public static readonly List<ToolDef> All = Build();
    public static ToolDef Get(string id) => All.FirstOrDefault(t => t.Id == id);
    public static void Note(ConvertResult r, string s) { if (!r.Notes.Contains(s)) r.Notes.Add(s); }
    const string CheckOcr = "The text was read from a picture, so please check the results.";

    static ToolDef T(string id, string name, string icon, string color, string desc, string[] cats, string[] keys, string[] ext, Action<ConvertJob, string, ConvertResult> run) => new() { Id = id, Name = name, Icon = icon, Color = color, Description = desc, Categories = cats, Keywords = keys, Extensions = ext, PerFile = run };

    static List<ToolDef> Build()
    {
        var l = new List<ToolDef>
        {
            T("image-text", "Image to Text", "imagetext", Green, "Read the text in a picture so you can copy and edit it.", ["Image", "OCR and Text"], ["ocr", "photo", "picture", "scan", "extract", "read", "jpg", "png"], Images, ImageText),
            T("jpg-word", "JPG to Word", "W", Blue, "Turn a picture of text into an editable Word file.", ["Image", "Office", "OCR and Text"], ["ocr", "photo", "picture", "docx", "scan", "image", "png"], Images, (j, f, r) => { var p = Ocr.ReadPage(f, j); Need(p); PdfRead.Curly([p]); var o = Paths.Output(j, f, ".docx"); DocxWriter.Write(o, Exact.Page(p)); r.Files.Add(o); Note(r, CheckOcr); }),
            T("pdf-text", "PDF to Text", "TXT", Red, "Take all the text out of a PDF. Scanned pages work too.", ["PDF", "OCR and Text"], ["ocr", "extract", "read", "txt"], Pdf, (j, f, r) => { var ps = PdfRead.Read(f, j); if (ps.Any(p => p.Ocr)) Note(r, CheckOcr); var t = string.Join("\n\n", ps.Select(Layout.PlainText)).Trim(); if (t == "") throw new FriendlyException("No text was found in this PDF."); Text(j, f, r, t); }),
            T("pdf-word", "PDF to Word", "W", Blue, "Turn a PDF into an editable Word file.", ["PDF", "Office"], ["docx", "edit", "document"], Pdf, (j, f, r) => { var b = PdfRead.Exact(f, j, r); var o = Paths.Output(j, f, ".docx"); DocxWriter.Write(o, b); r.Files.Add(o); }),
            T("text-pdf", "Text to PDF", "PDF", Red, "Make a PDF from typed text or a text file.", ["PDF", "OCR and Text"], ["txt", "write", "notes"], Txt, null),
            T("text-word", "Text to Word", "W", Blue, "Make a Word file from typed text or a text file.", ["Office", "OCR and Text"], ["txt", "docx", "write", "notes"], Txt, null),
            T("invert", "Invert Image", "invert", Green, "Swap the colours of a picture, like a photo negative.", ["Image", "Batch Tools"], ["photo", "picture", "negative", "colour", "color", "dark"], Images, Invert),
            T("text-image", "Text to Image", "image", Indigo, "Make a clean picture of your text.", ["Image", "OCR and Text"], ["png", "photo", "picture", "quote", "txt"], Txt, null),
            T("image-pdf", "Image to PDF", "PDF", Red, "Put one or more pictures into a single PDF.", ["Image", "PDF", "Batch Tools"], ["photo", "picture", "jpg", "png", "scan", "combine"], Images, null),
            T("translate", "Image Translator", "translate", Sky, "Read the text in a picture and translate it.", ["Image", "Translation", "OCR and Text"], ["ocr", "photo", "picture", "language", "swahili", "french", "translate"], Images, Translate),
            T("qr-scan", "QR Code Scanner", "qr", Purple, "Read the QR code in a picture.", ["Image", "QR and Barcode"], ["photo", "scan", "read", "code", "link"], Images, (j, f, r) => Scan(j, f, r, true)),
            T("word-pdf", "Word to PDF", "PDF", Red, "Save a Word file as a PDF.", ["PDF", "Office"], ["docx", "doc", "document"], WordX, OfficePdf),
            T("pdf-jpg", "PDF to JPG", "JPG", Green, "Save every PDF page as a picture.", ["PDF", "Image"], ["photo", "picture", "image", "pages"], Pdf, (j, f, r) => PdfJpg(j, f, f, r)),
            T("merge", "Merge PDF", "merge", Red, "Join two or more PDFs into one.", ["PDF", "Batch Tools"], ["join", "combine", "together"], Pdf, null),
            T("jpg-excel", "JPG to Excel", "X", Emerald, "Turn a picture of a table into a spreadsheet.", ["Image", "Office", "Excel", "OCR and Text"], ["ocr", "photo", "picture", "spreadsheet", "table", "xlsx", "image", "receipt"], Images, JpgExcel),
            T("qr-make", "QR Code Generator", "qr", Purple, "Make a QR code for a link, text, Wi-Fi or contact.", ["QR and Barcode"], ["create", "code", "link", "wifi", "contact"], [], null),
            T("word-jpg", "Word to JPG", "JPG", Green, "Save every page of a Word file as a picture.", ["Office", "Image"], ["photo", "picture", "docx", "doc", "image"], WordX, OfficeJpg),
            T("pdf-excel", "PDF to Excel", "X", Emerald, "Move the tables in a PDF into a spreadsheet.", ["PDF", "Office", "Excel"], ["spreadsheet", "table", "xlsx"], Pdf, (j, f, r) => { var t = PdfTables(j, f, r); var o = Paths.Output(j, f, ".xlsx"); if (Xlsx.Tables(o, t)) Note(r, "Unclear cells are highlighted in yellow."); r.Files.Add(o); }),
            T("barcode", "Barcode Scanner", "barcode", Purple, "Read the barcode in a picture.", ["Image", "QR and Barcode"], ["photo", "scan", "read", "product", "ean"], Images, (j, f, r) => Scan(j, f, r, false)),
            T("excel-jpg", "Excel to JPG", "JPG", Green, "Save a spreadsheet as pictures.", ["Office", "Excel", "Image"], ["spreadsheet", "photo", "picture", "xlsx", "image"], Excel, OfficeJpg),
            T("pdf-csv", "PDF to CSV", "CSV", Emerald, "Move the tables in a PDF into CSV files.", ["PDF", "Excel"], ["spreadsheet", "table", "data"], Pdf, (j, f, r) => { var t = PdfTables(j, f, r); for (int i = 0; i < t.Count; i++) { var o = Paths.Output(j, f, ".csv", t.Count > 1 ? $" - table {i + 1}" : ""); Csv(o, t[i].Rows.Select(x => x.Select(c => c.Text))); r.Files.Add(o); } }),
            T("html-pdf", "HTML to PDF", "code", Orange, "Save a web page or HTML file as a PDF.", ["PDF"], ["web", "website", "page", "url", "link"], [".html", ".htm"], null),
            T("pdf-html", "PDF to HTML", "code", Orange, "Turn a PDF into a web page.", ["PDF"], ["web", "website", "page"], Pdf, (j, f, r) => { var b = PdfRead.Blocks(f, j, r, true); var o = Paths.Output(j, f, ".html"); HtmlWriter.Write(o, Path.GetFileNameWithoutExtension(f), b); r.Files.Add(o); }),
            T("batch-text", "Batch Image to Text", "TXT", Indigo, "Read the text in many pictures at once.", ["Image", "OCR and Text", "Batch Tools"], ["ocr", "photo", "picture", "many", "scan"], Images, ImageText),
            T("word-excel", "Word to Excel", "X", Emerald, "Move the tables in a Word file into a spreadsheet.", ["Office", "Excel"], ["spreadsheet", "table", "xlsx", "docx"], [".docx", ".docm"], WordExcel),
            T("ppt-pdf", "PPT to PDF", "P", Orange, "Save a PowerPoint as a PDF.", ["PDF", "Office"], ["powerpoint", "slides", "presentation", "pptx"], Ppt, OfficePdf),
            T("csv-excel", "CSV to Excel", "X", Emerald, "Turn a CSV file into a tidy spreadsheet.", ["Office", "Excel"], ["spreadsheet", "data", "xlsx"], [".csv", ".tsv"], CsvExcel),
            T("excel-csv", "Excel to CSV", "CSV", Emerald, "Save each sheet as a CSV file.", ["Office", "Excel"], ["spreadsheet", "data", "xlsx"], Excel, ExcelCsv),
            T("excel-pdf", "Excel to PDF", "PDF", Red, "Save a spreadsheet as a PDF.", ["PDF", "Office", "Excel"], ["spreadsheet", "xlsx", "print"], Excel, OfficePdf),
            T("bank", "Bank Statement Converter", "bank", Dark, "Turn a bank or M-PESA statement into a spreadsheet and check the balances.", ["Financial Tools", "Excel", "PDF"], ["statement", "mpesa", "m-pesa", "money", "transactions", "spreadsheet", "finance"], [.. Pdf, .. Images], Bank),
            T("heic-jpg", "HEIC to JPG", "HEIC", Green, "Turn iPhone photos into normal JPG pictures.", ["Image", "Batch Tools"], ["photo", "picture", "iphone", "apple", "heif"], [".heic", ".heif"], (j, f, r) => { j.Report(0.3, "Converting…"); using var im = Img.Load(f); im.Quality = 93; var o = Paths.Output(j, f, ".jpg"); im.Write(o, MagickFormat.Jpeg); r.Files.Add(o); }),
        };
        l.Add(T("sign", "Sign PDF", "sign", Purple, "Add your signature, name or date to a PDF. Draw it, type it or use a photo.", ["PDF", "Office"], ["signature", "esign", "e-sign", "sign", "write", "initials", "contract", "form", "date"], Pdf, SignPdf.Run));
        l.Add(new() { Id = "download", Name = "Download Image", Icon = "download", Color = Sky, Description = "Find a large, good quality picture online and save it.", Categories = ["Image"], Keywords = ["photo", "picture", "search", "online", "internet", "find", "wallpaper", "web"], Input = InputKind.OnlineSearch, All = ImageSearch.Run });
        l.Add(new() { Id = "screen", Name = "Copy Screen Text", Icon = "screen", Color = Green, Description = "Copy the words from a picture in your browser, WhatsApp or any other app on your screen.", Categories = ["Image", "OCR and Text"], Keywords = ["ocr", "browser", "whatsapp", "app", "photo", "picture", "image", "capture", "screenshot", "snip", "read", "video", "chrome"], Input = InputKind.Screen, All = Screen });
        void Txts(string id, Action<ConvertJob, string, string, ConvertResult> run) { var t = l.First(x => x.Id == id); t.Input = InputKind.FilesOrText; t.All = (j, r) => { if (!string.IsNullOrWhiteSpace(j.Text)) run(j, null, j.Text, r); else if (j.Files.Count == 0) throw new FriendlyException("Please type some text first."); else foreach (var f in j.Files) run(j, f, ReadText(f), r); }; }
        Txts("text-pdf", TextPdf); Txts("text-image", TextImage);
        Txts("text-word", (j, f, t, r) => { var o = Paths.Output(j, f, ".docx"); DocxWriter.Write(o, t.Replace("\r", "").Split("\n\n").Select(p => (Block)new Para { Text = p.Trim('\n') })); r.Files.Add(o); });
        l.First(x => x.Id == "image-pdf").All = ImagePdf; l.First(x => x.Id == "image-pdf").Combine = true;
        var m = l.First(x => x.Id == "merge"); m.All = Merge; m.Combine = true; m.MinFiles = 2;
        var q = l.First(x => x.Id == "qr-make"); q.Input = InputKind.QrForm; q.All = Qr;
        var h = l.First(x => x.Id == "html-pdf"); h.Input = InputKind.FilesOrUrl; h.All = (j, r) =>
        {
            if (j.Files.Count > 0) { foreach (var f in j.Files) { j.Report(0.3, "Creating the PDF…"); var o = Paths.Output(j, f, ".pdf"); ToPdf.Url(new Uri(Path.GetFullPath(f)).AbsoluteUri, o, j.Cancel); r.Files.Add(o); } return; }
            var u = (j.Text ?? "").Trim(); if (u != "" && !u.Contains("://")) u = "https://" + u; if (!Uri.TryCreate(u, UriKind.Absolute, out var uri) || uri.Scheme is not ("http" or "https")) throw new FriendlyException("Please enter a full web address, such as https://example.com.");
            j.Report(0.3, "Opening the page…"); j.Options["name"] = uri.Host; var op = Paths.Output(j, null, ".pdf"); ToPdf.Url(uri.AbsoluteUri, op, j.Cancel); r.Files.Add(op);
        };
        foreach (var x in l) x.OneAtATime = x.PerFile == OfficePdf || x.PerFile == OfficeJpg || x.Id is "translate" or "sign";
        return l;
    }

    static void Need(PageWords p) { if (p.Words.Count == 0) throw new FriendlyException("No text was found in this picture. Try a clearer or larger one."); }
    static string ReadText(string f)
    {
        var b = File.ReadAllBytes(f); if (b.Length > 1 && (b[0] == 0xFF && b[1] == 0xFE || b[0] == 0xFE && b[1] == 0xFF)) return File.ReadAllText(f);
        try { return new UTF8Encoding(false, true).GetString(b).TrimStart('\uFEFF'); } catch (DecoderFallbackException) { Encoding.RegisterProvider(CodePagesEncodingProvider.Instance); return Encoding.GetEncoding(1252).GetString(b); }
    }
    static void Text(ConvertJob j, string f, ConvertResult r, string t)
    {
        var o = Paths.Output(j, f, ".txt"); File.WriteAllText(o, t, new UTF8Encoding(true)); r.Files.Add(o); r.Text = t;
    }
    static void ImageText(ConvertJob j, string f, ConvertResult r) { var p = Ocr.Read(f, j); Need(p); Text(j, f, r, Layout.PlainText(p)); Note(r, CheckOcr); }
    /// <summary>Reads a part of the screen. Nothing is saved: the text only goes to the clipboard and the result window.</summary>
    static void Screen(ConvertJob j, ConvertResult r)
    {
        if (j.Extra is not byte[] b) throw new FriendlyException("Choose a part of the screen first."); using var im = new MagickImage(b); var p = Ocr.ReadScreen(im, j);
        if (p.Words.Count == 0) throw new FriendlyException("No words were found there. Drag a little wider around them, or zoom in first and try again."); r.Text = Layout.PlainText(p); Note(r, "The text was read from a picture, so please check names and numbers.");
    }
    static void Invert(ConvertJob j, string f, ConvertResult r)
    {
        j.Report(0.3, "Inverting…"); using var im = Img.Load(f); im.Negate(Channels.RGB); var ext = Path.GetExtension(f); if (ext.ToLowerInvariant() is ".heic" or ".heif") ext = ".jpg"; im.Quality = 95; var o = Paths.Output(j, f, ext, " - inverted"); im.Write(o); r.Files.Add(o);
    }
    static void JpgExcel(ConvertJob j, string f, ConvertResult r)
    {
        var p = Ocr.Read(f, j, true); Need(p); var t = Layout.Blocks(p);
        var o = Paths.Output(j, f, ".xlsx"); var all = new Table();
        foreach (var b in t) if (b is Table x) all.Rows.AddRange(x.Rows); else if (b is Para q) all.Rows.Add([new Cell { Text = q.Text }]);
        bool low = Xlsx.Tables(o, [all]); r.Files.Add(o); Note(r, low ? "Unclear cells are highlighted in yellow. Please check the results." : CheckOcr);
    }
    static List<Table> PdfTables(ConvertJob j, string f, ConvertResult r)
    {
        var ps = PdfRead.Read(f, j, false, true); if (ps.Any(p => p.Ocr)) Note(r, CheckOcr); var o = new List<Table>();
        foreach (var t in ps.SelectMany(Layout.Blocks).OfType<Table>())   // a table that continues on the next page stays together
            if (o.Count > 0 && o[^1].Rows[0].Length == t.Rows[0].Length) { bool rep = o[^1].Rows[0].Select(c => c.Text).SequenceEqual(t.Rows[0].Select(c => c.Text)); o[^1].Rows.AddRange(rep ? t.Rows.Skip(1) : t.Rows); } else o.Add(t);
        if (o.Count > 0) return o;
        var lines = ps.SelectMany(p => Layout.Lines(p.Words)).Select(x => new[] { new Cell { Text = x.Text } }).ToList(); if (lines.Count == 0) throw new FriendlyException("No text was found in this PDF.");
        Note(r, "No tables were found, so each line of text is on its own row."); return [new Table { Rows = lines }];
    }
    static void Bank(ConvertJob j, string f, ConvertResult r)
    {
        var pages = Path.GetExtension(f).Equals(".pdf", StringComparison.OrdinalIgnoreCase) ? PdfRead.Read(f, j, false, true) : [Ocr.Read(f, j, true)];
        var rows = BankStatement.Read(pages); if (rows.Count == 0) throw new FriendlyException("No transactions were found. This tool needs a statement with dates and amounts.");
        var o = Paths.Output(j, f, ".xlsx", " - transactions"); BankStatement.Write(o, rows); r.Files.Add(o); int bad = rows.Count(x => x.Problem != null);
        Note(r, bad == 0 ? $"{rows.Count} transactions found, and the balances add up." : $"{rows.Count} transactions found. {bad} need checking and are highlighted in yellow."); if (pages.Any(p => p.Ocr)) Note(r, CheckOcr);
    }
    static void OfficePdf(ConvertJob j, string f, ConvertResult r) { var o = Paths.Output(j, f, ".pdf"); ToPdf.Office(f, o, j, r); r.Files.Add(o); }
    static void OfficeJpg(ConvertJob j, string f, ConvertResult r) { var t = Paths.Temp(); try { var p = Path.Combine(t, "p.pdf"); ToPdf.Office(f, p, j, r); PdfJpg(j, p, f, r); } finally { try { Directory.Delete(t, true); } catch { } } }
    static void PdfJpg(ConvertJob j, string pdf, string named, ConvertResult r)
    {
        var b = File.ReadAllBytes(pdf); int n;
        try { lock (PdfGate) n = PDFtoImage.Conversion.GetPageCount(b, j.Password); } catch (Exception e) when (e.GetType().Name.Contains("Password")) { throw new PasswordNeededException(named); }
        var outs = new string[n]; for (int i = 0; i < n; i++) outs[i] = Paths.Output(j, named, ".jpg", n > 1 ? $" - page {(i + 1).ToString("D" + n.ToString().Length)}" : "");
        int dpi = int.Parse(j.Opt("dpi", "200")); using var slots = new SemaphoreSlim(Math.Clamp(Environment.ProcessorCount, 2, 6)); var saving = new List<Task>();
        for (int i = 0; i < n; i++)
        {   // PDFium draws one page at a time; saving the pictures runs alongside
            j.Report((double)i / n, $"Saving page {i + 1} of {n}…"); slots.Wait(j.Cancel); SKBitmap bmp; lock (PdfGate) bmp = PDFtoImage.Conversion.ToImage(b, i, j.Password, new(Dpi: dpi, BackgroundColor: SKColors.White)); var o = outs[i];
            saving.Add(Task.Run(() => { try { using (bmp) using (var s = File.Create(o)) bmp.Encode(s, SKEncodedImageFormat.Jpeg, 92); } finally { slots.Release(); } }));
        }
        Task.WaitAll([.. saving]); r.Files.AddRange(outs);
    }
    public static readonly object PdfGate = new();
    static void ImagePdf(ConvertJob j, ConvertResult r)
    {
        if (j.Files.Count == 0) throw new FriendlyException("Please choose a picture first."); var o = Paths.Output(j, j.Files[0], ".pdf");
        try
        {
            using (var s = new SKFileWStream(o))
            {
                using var doc = SKDocument.CreatePdf(s);
                for (int i = 0; i < j.Files.Count; i++)
                {
                    j.Report((double)i / j.Files.Count, $"Adding picture {i + 1} of {j.Files.Count}…"); var f = j.Files[i]; using var im = Img.Load(f); if (Math.Max(im.Width, im.Height) > 3500) im.Resize(3500, 3500);
                    bool alpha = im.HasAlpha && !im.IsOpaque; if (alpha) { im.BackgroundColor = MagickColors.White; im.Alpha(AlphaAction.Remove); } im.Quality = 92; im.ColorSpace = ColorSpace.sRGB;
                    using var img = SKImage.FromEncodedData(SKData.CreateCopy(im.ToByteArray(MagickFormat.Jpeg))); bool land = img.Width > img.Height; float w = land ? 842 : 595, h = land ? 595 : 842, k = Math.Min((w - 36) / img.Width, (h - 36) / img.Height); float iw = img.Width * k, ih = img.Height * k;
                    var c = doc.BeginPage(w, h); c.DrawImage(img, new SKRect((w - iw) / 2, (h - ih) / 2, (w + iw) / 2, (h + ih) / 2), new SKSamplingOptions(SKCubicResampler.Mitchell)); doc.EndPage();
                }
                doc.Close();
            }
        }
        catch { try { File.Delete(o); } catch { } throw; }
        r.Files.Add(o);
    }
    static void Merge(ConvertJob j, ConvertResult r)
    {
        if (j.Files.Count < 2) throw new FriendlyException("Merge PDF needs at least 2 PDF files."); var o = Paths.Output(j, j.Files[0], ".pdf", " - merged");
        try
        {
            using var d = new PdfSharp.Pdf.PdfDocument();
            for (int i = 0; i < j.Files.Count; i++)
            {
                j.Report((double)i / j.Files.Count, $"Adding file {i + 1} of {j.Files.Count}…"); PdfSharp.Pdf.PdfDocument s;
                try { s = string.IsNullOrEmpty(j.Password) ? PdfReader.Open(j.Files[i], PdfDocumentOpenMode.Import) : PdfReader.Open(j.Files[i], j.Password, PdfDocumentOpenMode.Import); }
                catch (PdfReaderException e) when (e.Message.Contains("password", StringComparison.OrdinalIgnoreCase)) { throw new PasswordNeededException(j.Files[i]); }
                using (s) foreach (var p in s.Pages) d.AddPage(p);
            }
            d.Save(o);
        }
        catch (Exception e) when (e is not PasswordNeededException and not OperationCanceledException and not IOException)
        {   // a second reader handles unusual files that the first one rejects
            Log.Write(e); try { File.Delete(o); } catch { }
            try { File.WriteAllBytes(o, UglyToad.PdfPig.Writer.PdfMerger.Merge(j.Files.Select(File.ReadAllBytes).ToList())); }
            catch (UglyToad.PdfPig.Exceptions.PdfDocumentEncryptedException) { throw new PasswordNeededException(j.Files[0]); }
        }
        r.Files.Add(o);
    }

    // ---------- text drawing ----------
    static SKTypeface Face(string ch, bool bold = false) { var st = bold ? SKFontStyle.Bold : SKFontStyle.Normal; var f = SKTypeface.FromFamilyName("Segoe UI", st); int cp = char.ConvertToUtf32(ch, 0); return f.ContainsGlyph(cp) ? f : SKFontManager.Default.MatchCharacter("Segoe UI", st, null, cp) ?? f; }
    static readonly Dictionary<string, SKTypeface> Cache = [];
    static List<(string T, SKTypeface F)> Spans(string s)
    {
        var r = new List<(string, SKTypeface)>(); var e = StringInfo.GetTextElementEnumerator(s);
        while (e.MoveNext()) { var x = (string)e.Current; SKTypeface f; lock (Cache) if (!Cache.TryGetValue(x, out f)) Cache[x] = f = Face(char.IsSurrogate(x[0]) && x.Length < 2 ? "?" : x); if (r.Count > 0 && r[^1].Item2.FamilyName == f.FamilyName) r[^1] = (r[^1].Item1 + x, f); else r.Add((x, f)); }
        return r;
    }
    static float Width(string s, float size) => Spans(s).Sum(x => { using var f = new SKFont(x.F, size); return f.MeasureText(x.T); });
    static void Draw(SKCanvas c, string s, float x, float y, float size, SKPaint p) { foreach (var (t, face) in Spans(s)) { using var f = new SKFont(face, size) { Subpixel = true }; c.DrawText(t, x, y, SKTextAlign.Left, f, p); x += f.MeasureText(t); } }
    static List<string> Wrap(string text, float size, float max)
    {
        var o = new List<string>();
        foreach (var raw in text.Replace("\r", "").Replace("\t", "    ").Split('\n'))
        {
            var line = "";
            foreach (var tok in Regex.Split(raw, @"(?<= )"))
            {
                if (Width((line + tok).TrimEnd(), size) <= max) { line += tok; continue; } if (line.Trim() != "") { o.Add(line.TrimEnd()); line = ""; }
                var w = tok; while (Width(w.TrimEnd(), size) > max) { int k = w.Length - 1; while (k > 1 && Width(w[..k], size) > max) k--; if (char.IsHighSurrogate(w[k - 1]) && k > 1) k--; o.Add(w[..k]); w = w[k..]; } line = w;
            }
            o.Add(line.TrimEnd());
        }
        return o;
    }
    static bool Complex(string t) => t.Any(c => c is >= '\u0590' and <= '\u0DFF' or >= '\u0E00' and <= '\u0FFF' or >= '\u1780' and <= '\u17FF');
    static void TextPdf(ConvertJob j, string f, string t, ConvertResult r)
    {
        var o = Paths.Output(j, f, ".pdf"); j.Report(0.3, "Creating the PDF…");
        if (Complex(t)) ToPdf.Html(HtmlWriter.Doc("Text", $"<div dir=\"auto\" style=\"white-space:pre-wrap\">{HtmlWriter.E(t)}</div>", "@page{size:A4;margin:20mm}body{margin:0}"), o, j.Cancel);
        else
        {
            const float w = 595, h = 842, m = 57, size = 11, lh = 16.5f; using var s = new SKFileWStream(o); using var d = SKDocument.CreatePdf(s); using var p = new SKPaint { Color = SKColors.Black, IsAntialias = true }; SKCanvas c = null; float y = h;
            foreach (var l in Wrap(t, size, w - 2 * m)) { if (y + lh > h - m) { j.Cancel.ThrowIfCancellationRequested(); if (c != null) d.EndPage(); c = d.BeginPage(w, h); y = m + size; } Draw(c, l, m, y, size, p); y += lh; }
            d.EndPage(); d.Close();
        }
        r.Files.Add(o);
    }
    static void TextImage(ConvertJob j, string f, string t, ConvertResult r)
    {
        float size = float.Parse(j.Opt("size", "36"), CultureInfo.InvariantCulture), pad = 80; const int w = 1200; var fg = SKColor.Parse(j.Opt("color", "#111827")); var bg = SKColor.Parse(j.Opt("background", "#FFFFFF")); var o = Paths.Output(j, f, ".png"); j.Report(0.3, "Drawing the text…");
        var lines = Wrap(t, size, w - 2 * pad); float lh = size * 1.45f; if (lines.Count * lh > 15000) throw new FriendlyException("This text is too long for one picture. Try Text to PDF instead.");
        using var b = new SKBitmap(w, (int)Math.Max(400, lines.Count * lh + 2 * pad)); using var c = new SKCanvas(b); c.Clear(bg); using var p = new SKPaint { Color = fg, IsAntialias = true }; float y = (b.Height - lines.Count * lh) / 2 + size; foreach (var l in lines) { Draw(c, l, pad, y, size, p); y += lh; }
        c.Flush(); using var s = File.Create(o); b.Encode(s, SKEncodedImageFormat.Png, 100); r.Files.Add(o); if (Complex(t)) Note(r, "Arabic, Hindi and Thai letters may not join correctly in pictures. Text to PDF handles them better.");
    }

    // ---------- codes ----------
    static void Scan(ConvertJob j, string f, ConvertResult r, bool qr)
    {
        BarcodeFormat[] fmts = qr ? [BarcodeFormat.QR_CODE, BarcodeFormat.DATA_MATRIX, BarcodeFormat.AZTEC] : [BarcodeFormat.EAN_13, BarcodeFormat.EAN_8, BarcodeFormat.UPC_A, BarcodeFormat.UPC_E, BarcodeFormat.CODE_128, BarcodeFormat.CODE_39, BarcodeFormat.CODE_93, BarcodeFormat.ITF, BarcodeFormat.CODABAR, BarcodeFormat.PDF_417]; Result[] hit = null;
        using var im = Img.Load(f); im.BackgroundColor = MagickColors.White; im.Alpha(AlphaAction.Remove);
        foreach (uint side in new uint[] { 1600, 900, 2800 })
        {
            j.Report(0.4, "Looking for a code…"); using var c = im.Clone(); if (Math.Max(c.Width, c.Height) > side) c.Resize(side, side); else if (side != 1600 && Math.Max(c.Width, c.Height) < 900) c.Resize(new Percentage(200)); if (side == 2800 && hit == null && Math.Max(im.Width, im.Height) < 1600) { c.BorderColor = MagickColors.White; c.Border(40); }
            var rd = new BarcodeReaderGeneric { AutoRotate = true, Options = new DecodingOptions { TryHarder = true, TryInverted = true, PossibleFormats = fmts } }; c.Depth = 8; c.ColorSpace = ColorSpace.sRGB; var lum = new RGBLuminanceSource(c.ToByteArray(MagickFormat.Rgb), (int)c.Width, (int)c.Height, RGBLuminanceSource.BitmapFormat.RGB24);
            try { hit = rd.DecodeMultiple(lum); } catch (Exception) { hit = null; } // some pictures make the multi-code search fail
            if (hit == null || hit.Length == 0) try { var one = rd.Decode(lum); hit = one == null ? null : [one]; } catch (Exception) { } if (hit?.Length > 0) break;
        }
        if (hit == null || hit.Length == 0) throw new FriendlyException(qr ? "No QR code was found in this picture." : "No barcode was found in this picture."); var t = string.Join("\n", hit.DistinctBy(h => h.Text).Select(h => qr ? h.Text : $"{h.Text}   ({h.BarcodeFormat.ToString().Replace('_', '-')})"));
        r.Text = t;
    }
    static void Qr(ConvertJob j, ConvertResult r)
    {
        string E(string s) => Regex.Replace(s ?? "", @"([\\;,:""])", @"\$1"); string payload = j.Opt("type", "text") switch
        {
            "wifi" => $"WIFI:T:{(j.Opt("password", "") == "" ? "nopass" : "WPA")};S:{E(j.Opt("ssid", ""))};P:{E(j.Opt("password", ""))};;",
            "contact" => $"BEGIN:VCARD\nVERSION:3.0\nFN:{j.Opt("fullname", "")}\nN:{j.Opt("fullname", "")}\nTEL:{j.Opt("phone", "")}\nEMAIL:{j.Opt("email", "")}\nEND:VCARD", _ => j.Text ?? ""
        };
        if (string.IsNullOrWhiteSpace(payload) || j.Opt("type", "") == "wifi" && j.Opt("ssid", "") == "" || j.Opt("type", "") == "contact" && j.Opt("fullname", "") == "") throw new FriendlyException("Please fill in the details first.");
        QRCodeData data; try { data = QRCodeGenerator.GenerateQrCode(payload, QRCodeGenerator.ECCLevel.M); } catch (Exception) { throw new FriendlyException("This text is too long for a QR code."); }
        using (data) { j.Options["name"] = "QR Code"; var p = Paths.Output(j, null, ".png"); File.WriteAllBytes(p, new PngByteQRCode(data).GetGraphic(20)); r.Files.Add(p); var s = Path.ChangeExtension(p, ".svg"); if (File.Exists(s)) s = Paths.Free(s); File.WriteAllText(s, new SvgQRCode(data).GetGraphic(20)); r.Files.Add(s); }
    }

    // ---------- tables ----------
    static void Csv(string path, IEnumerable<IEnumerable<string>> rows) { using var w = new StreamWriter(path, false, new UTF8Encoding(true)); using var c = new CsvWriter(w, CultureInfo.InvariantCulture); foreach (var r in rows) { foreach (var v in r) c.WriteField(v); c.NextRecord(); } }
    static void CsvExcel(ConvertJob j, string f, ConvertResult r)
    {
        j.Report(0.3, "Reading the data…"); var text = ReadText(f); var head = text.Split('\n').Take(20).ToList(); char d = new[] { ',', ';', '\t', '|' }.OrderByDescending(c => { var n = head.Where(x => x.Trim() != "").Select(x => Regex.Replace(x, "\"[^\"]*\"", "").Count(q => q == c)).ToList(); return n.Count == 0 ? 0 : n.Min() * 100 + n.Average(); }).First();
        using var rd = new CsvReader(new StringReader(text), new CsvConfiguration(CultureInfo.InvariantCulture) { Delimiter = d.ToString(), HasHeaderRecord = false, BadDataFound = null }); using var wb = new XLWorkbook(); var ws = Xlsx.Sheet(wb, Path.GetFileNameWithoutExtension(f)); int n = 0;
        while (rd.Read()) { if (++n > 1048576) throw new FriendlyException("This file has more rows than an Excel sheet can hold."); if (n % 500 == 0) j.Report(0.5, $"Reading row {n:N0}…"); for (int c = 0; c < rd.Parser.Count; c++) if (rd.GetField(c) is { Length: > 0 } v) Xlsx.Set(ws.Cell(n, c + 1), v); }
        if (n == 0) throw new FriendlyException("This file is empty."); Xlsx.Finish(ws); var o = Paths.Output(j, f, ".xlsx"); wb.SaveAs(o); r.Files.Add(o);
    }
    static void ExcelCsv(ConvertJob j, string f, ConvertResult r)
    {
        j.Report(0.3, "Reading the workbook…"); using var wb = Xlsx.Open(f); var sh = wb.Worksheets.Where(w => w.LastCellUsed() != null).ToList(); if (sh.Count == 0) throw new FriendlyException("This workbook is empty.");
        string V(IXLCell c) { XLCellValue v; try { v = c.Value; } catch { v = c.CachedValue; } return v.IsNumber ? v.GetNumber().ToString("R", CultureInfo.InvariantCulture) : v.IsDateTime ? v.GetDateTime().ToString(v.GetDateTime().TimeOfDay == TimeSpan.Zero ? "yyyy-MM-dd" : "yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture) : v.ToString(CultureInfo.InvariantCulture); }
        foreach (var ws in sh) { var o = Paths.Output(j, f, ".csv", sh.Count > 1 ? " - " + Regex.Replace(ws.Name, @"[<>:""/\\|?*]", "_") : ""); int cs = ws.LastColumnUsed().ColumnNumber(); Csv(o, Enumerable.Range(1, ws.LastRowUsed().RowNumber()).Select(i => Enumerable.Range(1, cs).Select(c => V(ws.Cell(i, c))))); r.Files.Add(o); }
    }
    static void WordExcel(ConvertJob j, string f, ConvertResult r)
    {
        j.Report(0.3, "Reading the document…"); WordprocessingDocument d; try { d = WordprocessingDocument.Open(File.OpenRead(f), false); } catch (Exception e) when (e is not IOException) { throw new FriendlyException("This Word file is damaged or protected by a password."); }
        using (d)
        {
            var body = d.MainDocumentPart.Document.Body; var ts = body.Descendants<W.Table>().Where(t => !t.Ancestors<W.Table>().Any()).Select(t => new Table { Rows = t.Elements<W.TableRow>().Select(x => x.Elements<W.TableCell>().SelectMany(c => Enumerable.Repeat(new Cell(), Math.Max(0, (c.TableCellProperties?.GridSpan?.Val?.Value ?? 1) - 1)).Prepend(new Cell { Text = string.Join("\n", c.Descendants<W.Paragraph>().Select(p => p.InnerText)) })).ToArray()).ToList() }).ToList();
            if (ts.Count == 0) { ts.Add(new Table { Rows = body.Descendants<W.Paragraph>().Select(p => p.InnerText).Where(t => t.Trim() != "").Select(t => new[] { new Cell { Text = t } }).ToList() }); if (ts[0].Rows.Count == 0) throw new FriendlyException("This document is empty."); Note(r, "No tables were found, so each paragraph is on its own row."); }
            var o = Paths.Output(j, f, ".xlsx"); Xlsx.Tables(o, ts); r.Files.Add(o);
        }
    }
    static void Translate(ConvertJob j, string f, ConvertResult r)
    {
        string from = j.Opt("from", "en"), to = j.Opt("to", "sw"); j.OcrLanguages = from is "ar" or "ru" or "hi" ? from : "auto"; var p = Ocr.Read(f, j); Need(p);
        var src = Layout.PlainText(p, false).Replace("\r", "").Split("\n\n", StringSplitOptions.RemoveEmptyEntries).Select(x => x.Trim()).Where(x => x != "").ToList(); var dst = Translator.Translate(src, from, to, j); var o = Paths.Output(j, f, ".docx", " - " + Translator.Name(to));
        var t = new Table { Rows = [[new Cell { Text = Translator.Name(from) }, new Cell { Text = Translator.Name(to) }]] }; for (int i = 0; i < src.Count; i++) t.Rows.Add([new Cell { Text = src[i] }, new Cell { Text = dst[i] }]);
        DocxWriter.Write(o, [t]); r.Files.Add(o); var x = string.Join("\n\n", dst); r.Text = x; Note(r, "This is a machine translation. Ask a person to check anything important.");
    }

    // ---------- search and suggestions ----------
    public static List<ToolDef> Search(string q)
    {
        var words = q.ToLowerInvariant().Split(' ', StringSplitOptions.RemoveEmptyEntries); if (words.Length == 0) return [.. All.OrderBy(t => t.Name)];
        return [.. All.Select(t => (t, s: words.Select(w => Score(t, w)).DefaultIfEmpty(0).Min())).Where(x => x.s > 0).OrderByDescending(x => x.s).ThenBy(x => x.t.Name).Select(x => x.t)];
        static int Score(ToolDef t, string w) => t.Name.ToLowerInvariant().Split(' ').Any(n => n.StartsWith(w)) ? 3 : t.Keywords.Any(k => k.StartsWith(w)) ? 2 : t.Name.Contains(w, StringComparison.OrdinalIgnoreCase) ? 1 : 0;
    }
    public static (string Title, List<ToolDef> Tools) Suggest(IReadOnlyList<string> files, IEnumerable<string> mostUsed)
    {
        List<ToolDef> L(params string[] ids) => [.. ids.Select(Get)];
        if (files.Count == 0) { var u = mostUsed.Select(Get).Where(t => t != null).ToList(); return (u.Count > 0 ? "Your most used tools" : "Popular tools", [.. u.Concat(L("image-text", "pdf-word", "image-pdf")).Distinct().Take(3)]); }
        bool many = files.Count > 1; bool A(string[] e) => files.All(f => e.Contains(Path.GetExtension(f).ToLowerInvariant()));
        var (title, ids) = A([".heic", ".heif"]) ? (many ? "these photos" : "this photo", L("heic-jpg", "image-pdf", "image-text")) : A(Images) ? many ? ("these images", L("batch-text", "image-pdf", "invert")) : ("this image", L("image-pdf", "jpg-excel", "translate"))
            : A(Pdf) ? many ? ("these PDFs", L("merge", "pdf-text", "pdf-jpg")) : ("this PDF", L("pdf-word", "pdf-excel", "pdf-jpg")) : A(WordX) ? ("this document", L("word-pdf", "word-jpg", "word-excel")) : A(Excel) ? ("this spreadsheet", L("excel-pdf", "excel-csv", "excel-jpg"))
            : A(Ppt) ? ("this presentation", L("ppt-pdf")) : A([".csv", ".tsv"]) ? ("this data", L("csv-excel")) : A(Txt) ? ("this text", L("text-pdf", "text-word", "text-image")) : A([".html", ".htm"]) ? ("this page", L("html-pdf")) : ("", []);
        ids = [.. ids.Where(t => t.Compatible([.. files]))]; return (ids.Count == 0 ? "No tool fits this selection" : "Suggested for " + title, ids);
    }
}
