using ImageMagick;
using PdfSharp.Drawing;
using PdfSharp.Pdf.IO;
using SkiaSharp;
namespace Panda.Core;

/// <summary>A picture placed on a page. Position and size are fractions of the page as people see it.</summary>
public record Stamp(int Page, double X, double Y, double W, double H, byte[] Png);

/// <summary>Turns mouse, pen or finger movement into natural ink: slow strokes are thick and fast ones thin.</summary>
public static class Ink
{
    public record struct Dot(double X, double Y, double Ms);
    public record struct Bead(double X, double Y, double R);
    const double Thin = 0.7, Thick = 2.1;

    public static List<Bead> Smooth(IReadOnlyList<Dot> d)
    {
        var o = new List<Bead>(); if (d.Count == 0) return o; if (d.Count < 3) { foreach (var p in d) o.Add(new(p.X, p.Y, Thick * .85)); return o; }
        double speed = 0, width = (Thin + Thick) / 2; Dot Mid(Dot a, Dot b) => new((a.X + b.X) / 2, (a.Y + b.Y) / 2, 0);
        for (int i = 1; i < d.Count; i++)
        {
            Dot a = i == 1 ? d[0] : Mid(d[i - 2], d[i - 1]), c = d[i - 1], b = i == d.Count - 1 ? d[i] : Mid(d[i - 1], d[i]); double dist = Math.Sqrt(Math.Pow(d[i].X - d[i - 1].X, 2) + Math.Pow(d[i].Y - d[i - 1].Y, 2)); if (dist == 0) continue;
            speed = .7 * dist / Math.Max(1, d[i].Ms - d[i - 1].Ms) + .3 * speed; double next = Math.Max(Thin, Thick / (1 + speed)); int n = Math.Max(2, (int)Math.Ceiling(dist / .6));
            for (int k = 0; k <= n; k++) { double t = (double)k / n, u = 1 - t; o.Add(new(u * u * a.X + 2 * u * t * c.X + t * t * b.X, u * u * a.Y + 2 * u * t * c.Y + t * t * b.Y, width + (next - width) * t)); } width = next;
        }
        return o;
    }
    /// <summary>A sharp picture of the ink with a see-through background, cut to size.</summary>
    public static byte[] ToPng(IEnumerable<IReadOnlyList<Dot>> strokes, string color, double scale = 5)
    {
        var all = strokes.Select(Smooth).Where(s => s.Count > 0).ToList(); if (all.Count == 0) return null; var f = all.SelectMany(x => x).ToList(); double x0 = f.Min(b => b.X - b.R) - 2, y0 = f.Min(b => b.Y - b.R) - 2, x1 = f.Max(b => b.X + b.R) + 2, y1 = f.Max(b => b.Y + b.R) + 2; scale = Math.Min(scale, 3000 / Math.Max(x1 - x0, y1 - y0));
        using var bmp = new SKBitmap((int)Math.Ceiling((x1 - x0) * scale), (int)Math.Ceiling((y1 - y0) * scale), SKColorType.Bgra8888, SKAlphaType.Premul); using var c = new SKCanvas(bmp); c.Clear(SKColors.Transparent); using var p = new SKPaint { Color = SKColor.Parse(color), IsAntialias = true, StrokeCap = SKStrokeCap.Round };
        SKPoint P(Bead b) => new((float)((b.X - x0) * scale), (float)((b.Y - y0) * scale)); foreach (var s in all) { c.DrawCircle(P(s[0]), (float)(s[0].R * scale), p); for (int i = 1; i < s.Count; i++) { p.StrokeWidth = (float)((s[i].R + s[i - 1].R) * scale); c.DrawLine(P(s[i - 1]), P(s[i]), p); } }
        c.Flush(); using var d = bmp.Encode(SKEncodedImageFormat.Png, 100); return d.ToArray();
    }
    /// <summary>Lifts a signature off a photo of paper: the paper becomes see-through and the ink keeps its colour.</summary>
    public static byte[] CutOut(string file)
    {
        using var im = Img.Load(file); if (Math.Max(im.Width, im.Height) > 1800) im.Resize(1800, 1800); im.ColorSpace = ColorSpace.sRGB; im.Depth = 8; int w = (int)im.Width, h = (int)im.Height; var a = im.ToByteArray(MagickFormat.Rgba);
        bool clear = false; for (int i = 3; i < a.Length; i += 4) if (a[i] < 128) { clear = true; break; }
        if (!clear)
        {   // compare with the paper around each spot, so shadows across the photo do not matter
            using var paper = im.Clone(); paper.ColorSpace = ColorSpace.Gray; paper.Resize(new Percentage(100.0 * Math.Min(1, 160.0 / Math.Max(w, h)))); paper.Morphology(new MorphologySettings { Method = MorphologyMethod.Dilate, Kernel = Kernel.Disk, KernelArguments = "9" }); paper.Blur(0, 6); paper.Resize(new MagickGeometry((uint)w, (uint)h) { IgnoreAspectRatio = true }); paper.Depth = 8; var g = paper.ToByteArray(MagickFormat.Gray);
            for (int i = 0; i < w * h; i++) { double lum = .3 * a[i * 4] + .59 * a[i * 4 + 1] + .11 * a[i * 4 + 2], ink = (g[i] - lum) / Math.Max(60, (double)g[i]); a[i * 4 + 3] = (byte)(Math.Clamp((ink - .16) / .22, 0, 1) * 255); }
        }
        using var o = new MagickImage(a, new MagickReadSettings { Width = (uint)w, Height = (uint)h, Format = MagickFormat.Rgba, Depth = 8 });
        int l = w, t = h, r = -1, b = -1; for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) if (a[(y * w + x) * 4 + 3] > 100) { l = Math.Min(l, x); r = Math.Max(r, x); t = Math.Min(t, y); b = Math.Max(b, y); }
        if (r < 0) throw new FriendlyException("No signature was found in this picture. Sign with a dark pen on plain white paper and try again.");
        l = Math.Max(0, l - 6); t = Math.Max(0, t - 6); o.Crop(new MagickGeometry(l, t, (uint)Math.Min(w - l, r - l + 7), (uint)Math.Min(h - t, b - t + 7))); o.ResetPage(); return o.ToByteArray(MagickFormat.Png32);
    }
}

public static class SignPdf
{
    public static bool HasDigitalSignature(string file) { try { return File.ReadAllBytes(file).AsSpan().IndexOf("/ByteRange"u8) >= 0; } catch (IOException) { return false; } }

    public static void Run(ConvertJob j, string file, ConvertResult r)
    {
        if (j.Extra is not List<Stamp> { Count: > 0 } stamps) throw new FriendlyException("Add your signature to the page first."); PdfSharp.Pdf.PdfDocument d; j.Report(.2, "Adding your signature…");
        try { d = string.IsNullOrEmpty(j.Password) ? PdfReader.Open(file, PdfDocumentOpenMode.Modify) : PdfReader.Open(file, j.Password, PdfDocumentOpenMode.Modify); }
        catch (PdfReaderException e) when (e.Message.Contains("password", StringComparison.OrdinalIgnoreCase)) { if (string.IsNullOrEmpty(j.Password)) throw new PasswordNeededException(file); throw new FriendlyException("This PDF can be read but not changed. Ask its owner for a copy that allows changes."); }
        catch (Exception e) when (e is not IOException and not UnauthorizedAccessException) { Log.Write(e); throw new FriendlyException("This PDF uses an unusual format and could not be signed. Print it to a new PDF first, then sign that one."); }
        using (d)
        {
            if (d.Version < 14) d.Version = 14;   // see-through pictures came with PDF 1.4; in an older file they would turn into black boxes
            foreach (var g in stamps.GroupBy(s => s.Page))
            {
                j.Cancel.ThrowIfCancellationRequested(); if (g.Key < 0 || g.Key >= d.PageCount) continue; var page = d.Pages[g.Key]; Place(page, g);
            }
            var o = Paths.Output(j, file, ".pdf", " - signed"); try { d.Save(o); } catch { try { File.Delete(o); } catch { } throw; } r.Files.Add(o);
        }
        Tools.Note(r, "Your original PDF was not changed."); 
    }

    static void Place(PdfSharp.Pdf.PdfPage page, IEnumerable<Stamp> stamps)
    {
        // People see the crop area, turned by the page's rotation. The drawing happens on the unturned page.
        int turn = ((page.Rotate % 360) + 360) % 360; page.Rotate = 0; var m = page.MediaBox; var c = page.Elements.ContainsKey("/CropBox") ? page.CropBox : m; if (c.Width <= 0 || c.Height <= 0) c = m; double x0 = Math.Max(Math.Min(c.X1, c.X2), Math.Min(m.X1, m.X2)), y1 = Math.Min(Math.Max(c.Y1, c.Y2), Math.Max(m.Y1, m.Y2)), w = Math.Min(Math.Max(c.X1, c.X2), Math.Max(m.X1, m.X2)) - x0, h = y1 - Math.Max(Math.Min(c.Y1, c.Y2), Math.Min(m.Y1, m.Y2)); double left = x0, top = Math.Abs(m.Y2 - m.Y1) - y1;   // PDFsharp measures from the zero point, not from the page corner
        bool side = turn is 90 or 270; double vw = side ? h : w, vh = side ? w : h;
        using (var g = XGraphics.FromPdfPage(page, XGraphicsPdfPageOptions.Append))
            foreach (var s in stamps)
            {
                using var im = XImage.FromStream(new MemoryStream(s.Png)); double sw = s.W * vw, sh = s.H * vh, cx = (s.X + s.W / 2) * vw, cy = (s.Y + s.H / 2) * vh; var (px, py) = turn switch { 90 => (cy, h - cx), 180 => (w - cx, h - cy), 270 => (w - cy, cx), _ => (cx, cy) };
                var st = g.Save(); g.TranslateTransform(left + px, top + py); g.RotateTransform(-turn); g.DrawImage(im, -sw / 2, -sh / 2, sw, sh); g.Restore(st);
            }
        page.Rotate = turn;
    }
}
