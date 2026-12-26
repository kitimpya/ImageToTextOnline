using System.Text.RegularExpressions;
using ImageMagick;
using SkiaSharp;
namespace Panda.Core;

/// <summary>Something that stays at its place on the page: a photo (Data), a drawing (Layers, in a frame of Wide by Tall tenths of a pixel), a coloured area (Fill) or live text (Words, later Lines). Band: 1 is a letterhead, 2 is a footer, 0 is a signature, stamp or drawing.</summary>
public class Float { public byte[] Data; public List<Shapes.Layer> Layers; public int Wide, Tall; public string Fill; public List<Word> Words; public List<Para> Lines; public double X, Y, W, H; public int Band; public string Alt; public double? Line; }

/// <summary>Looks at the picture of a page the way a person would: which words are bold or underlined, which typeface it is, and what is a letterhead, a signature or a stamp rather than text.</summary>
public static class Scan
{
    // names on Windows, and fonts with the same letter widths on other systems
    static readonly (string Name, string Same)[] Faces = [("Times New Roman", "Liberation Serif"), ("Arial", "Liberation Sans"), ("Calibri", "Carlito"), ("Cambria", "Caladea"), ("Georgia", "Gelasio"), ("Bookman Old Style", ""), ("Century Schoolbook", ""), ("Book Antiqua", ""), ("Garamond", ""), ("Verdana", "DejaVu Sans"), ("Tahoma", ""), ("Trebuchet MS", ""), ("Segoe UI", ""), ("Courier New", "Liberation Mono")];
    /// <summary>Measures words in one typeface at 100 points, with the installed font or with a table of its widths.</summary>
    sealed class Face
    {
        readonly SKFont font; readonly int[][] table; public readonly double Cap;
        Face(SKTypeface t) { font = new SKFont(t, 100) { Hinting = SKFontHinting.None, Subpixel = true }; font.MeasureText("H", out var b); Cap = b.Height; }
        Face(double cap, string w) { Cap = cap; table = [.. w.Split(' ').Select(x => x.Split(',').Select(int.Parse).ToArray())]; }
        int[] At(char c) => table[c is >= ' ' and <= '~' ? c - ' ' : 'n' - ' '];
        public double Wide(string s) { if (table == null) lock (font) return font.MeasureText(s); return s.Sum(c => At(c)[0]) / 10.0; }
        public double Ink(string s) { if (s == "") return 0; if (table == null) lock (font) { font.MeasureText(s, out var b); return b.Width; } return Wide(s) - (At(s[0])[1] + At(s[^1])[2]) / 10.0; }
        static readonly Dictionary<(string, bool), Face> known = [];
        public static Face Get(string name, bool bold)
        {
            lock (known)
            {
                if (known.TryGetValue((name, bold), out var f)) return f; var same = Faces.FirstOrDefault(x => x.Name == name).Same;
                foreach (var n in new[] { name, same }) { if (string.IsNullOrEmpty(n)) continue; var t = SKTypeface.FromFamilyName(n, bold ? SKFontStyle.Bold : SKFontStyle.Normal); if (t != null && string.Equals(t.FamilyName, n, StringComparison.OrdinalIgnoreCase)) return known[(name, bold)] = new(t); t?.Dispose(); }
                return known[(name, bold)] = FaceWidths.All.TryGetValue((name, bold), out var w) ? new(w.Cap, w.Widths) : null;
            }
        }
    }

    /// <summary>The width of a piece of text in points, or 0 when the typeface is not known here.</summary>
    public static double Wide(string font, bool bold, double size, string s) { var f = font == null ? null : Face.Get(font, bold); return f == null ? 0 : f.Wide(s) * size / 100; }

    class Px
    {
        public int W, H; public byte[] C; public bool[] Ink, Hue, Soft; public double S;
        public Px(int w, int h, byte[] c) { W = w; H = h; C = c; }
        public bool Dark { get { if (paper == null) Tint(0, 0, W, H); return paper != null && paper[0] * .3 + paper[1] * .59 + paper[2] * .11 < 120; } }
        public Px(IMagickImage<byte> im)
        {
            W = (int)im.Width; H = (int)im.Height; C = im.ToByteArray(MagickFormat.Rgb); Ink = new bool[W * H]; Hue = new bool[W * H]; Soft = new bool[W * H]; var g = new byte[W * H]; for (int i = 0; i < g.Length; i++) g[i] = (byte)((C[i * 3] * 77 + C[i * 3 + 1] * 151 + C[i * 3 + 2] * 28) >> 8);
            var sum = new long[(W + 1) * (H + 1)]; for (int y = 0; y < H; y++) { long r = 0; for (int x = 0; x < W; x++) { r += g[y * W + x]; sum[(y + 1) * (W + 1) + x + 1] = sum[y * (W + 1) + x + 1] + r; } } const int R = 24;
            Parallel.For(0, H, y => { int y0 = Math.Max(0, y - R), y1 = Math.Min(H, y + R + 1); for (int x = 0; x < W; x++) { int x0 = Math.Max(0, x - R), x1 = Math.Min(W, x + R + 1), i = y * W + x; double m = (double)(sum[y1 * (W + 1) + x1] - sum[y0 * (W + 1) + x1] - sum[y1 * (W + 1) + x0] + sum[y0 * (W + 1) + x0]) / ((y1 - y0) * (x1 - x0)); bool night = m < 112; Ink[i] = night ? g[i] > m + 38 : g[i] < m - 38; Soft[i] = !night && g[i] < m - 9; Hue[i] = g[i] < m - 16 && Chroma(i) > 48; } });
            // a coloured stroke is often nearly black in the middle, so colour spreads to the ink it touches
            for (int pass = 0; pass < 2; pass++) { var add = new List<int>(); for (int y = 1; y < H - 1; y++) for (int x = 1; x < W - 1; x++) { int i = y * W + x; if (!Hue[i] && Ink[i] && Chroma(i) > 24 && (Hue[i - 1] || Hue[i + 1] || Hue[i - W] || Hue[i + W])) add.Add(i); } foreach (var i in add) Hue[i] = true; }
        }
        public int Chroma(int i) { int a = C[i * 3], b = C[i * 3 + 1], c = C[i * 3 + 2]; return Math.Max(a, Math.Max(b, c)) - Math.Min(a, Math.Min(b, c)); }
        public int Count(bool[] m, double x0, double y0, double x1, double y1) { int n = 0; for (int y = Math.Max(0, (int)y0); y < Math.Min(H, y1); y++) for (int x = Math.Max(0, (int)x0); x < Math.Min(W, x1); x++) if (m[y * W + x]) n++; return n; }
        /// <summary>The colour of the paper in a box, or nothing when it is white or nearly white.</summary>
        int[] paper;
        public int[] Page { get { if (paper == null) Tint(0, 0, W, H); return paper ?? [255, 255, 255]; } }
        public string Tint(double x0, double y0, double x1, double y1)
        {
            var v = new List<(int L, int I)>(); for (int y = Math.Max(0, (int)y0); y < Math.Min(H, y1); y += 2) for (int x = Math.Max(0, (int)x0); x < Math.Min(W, x1); x += 2) { int i = y * W + x; v.Add((C[i * 3] * 3 + C[i * 3 + 1] * 6 + C[i * 3 + 2], i)); } if (v.Count < 12) return null;
            var g = v.GroupBy(q => (C[q.I * 3] / 24, C[q.I * 3 + 1] / 24, C[q.I * 3 + 2] / 24)).MaxBy(q => q.Count()).ToList(); int r = (int)g.Average(q => C[q.I * 3]), a = (int)g.Average(q => C[q.I * 3 + 1]), b = (int)g.Average(q => C[q.I * 3 + 2]); if (y1 - y0 < H * .8 && paper == null) { Tint(0, 0, W, H); } if (y1 - y0 >= H * .8) { paper = [r, a, b]; return null; } return g.Count < v.Count * .3 || Math.Min(r, Math.Min(a, b)) > 246 || Math.Max(Math.Abs(r - paper[0]), Math.Max(Math.Abs(a - paper[1]), Math.Abs(b - paper[2]))) < 11 ? null : $"{r:X2}{a:X2}{b:X2}";
        }
        /// <summary>Groups marks that are close together.</summary>
        public List<(int X0, int Y0, int X1, int Y1, int N)> Groups(bool[] m, int cell)
        {
            int w = W / cell + 1, h = H / cell + 1; var n = new int[w * h]; for (int y = 0; y < H; y++) for (int x = 0; x < W; x++) if (m[y * W + x]) n[y / cell * w + x / cell]++;
            var seen = new bool[w * h]; var r = new List<(int, int, int, int, int)>(); var q = new Stack<int>();
            for (int s = 0; s < n.Length; s++)
            {
                if (seen[s] || n[s] < 3) continue; q.Push(s); seen[s] = true; int a = w, b = h, c = 0, d = 0, t = 0;
                while (q.Count > 0) { int i = q.Pop(), x = i % w, y = i / w; a = Math.Min(a, x); b = Math.Min(b, y); c = Math.Max(c, x); d = Math.Max(d, y); t += n[i]; for (int dy = -1; dy <= 1; dy++) for (int dx = -1; dx <= 1; dx++) { int u = x + dx, v = y + dy; if (u >= 0 && v >= 0 && u < w && v < h && !seen[v * w + u] && n[v * w + u] >= 3) { seen[v * w + u] = true; q.Push(v * w + u); } } }
                r.Add((a * cell, b * cell, Math.Min(W, (c + 1) * cell), Math.Min(H, (d + 1) * cell), t));
            }
            return r;
        }
    }

    /// <summary>Follows pen strokes from the clearly coloured parts to the pale and thin parts that belong to them.</summary>
    static void Grow(Px px, bool[] pen, double S)
    {
        int W = px.W, H = px.H; var q = new Queue<int>(); foreach (var g in px.Groups(pen, Math.Max(3, (int)(S * .4)))) if (g.N >= S * S * .1) for (int y = g.Y0; y < g.Y1; y++) for (int x = g.X0; x < g.X1; x++) if (pen[y * W + x]) q.Enqueue(y * W + x);
        while (q.Count > 0) { int i = q.Dequeue(), x = i % W, y = i / W; if (x < 2 || y < 2 || x > W - 3 || y > H - 3) continue; for (int d = -2; d <= 2; d++) for (int e = -2; e <= 2; e++) { int j = i + d * W + e; if (!pen[j] && px.Soft[j] && px.Chroma(j) > 20) { pen[j] = true; q.Enqueue(j); } } }
    }

    /// <summary>For a PDF with real text: banners, drawn signatures, coloured blocks and lines that are not text become pictures behind the text.</summary>
    public static void Art(IMagickImage<byte> im, PageWords pg, double k)
    {
        im.BackgroundColor = MagickColors.White; im.Alpha(AlphaAction.Remove); im.ColorSpace = ColorSpace.sRGB; im.Depth = 8; int W = (int)im.Width, H = (int)im.Height; var c = im.ToByteArray(MagickFormat.Rgb); var m = new bool[W * H]; for (int i = 0; i < m.Length; i++) m[i] = c[i * 3] < 241 || c[i * 3 + 1] < 241 || c[i * 3 + 2] < 241; double S = Mid(pg.Words.Select(w => w.Size));
        foreach (var w in pg.Words)
        {   // the paper behind a word takes the colour of its surroundings, and the word itself is drawn by Word
            int x0 = Math.Max(0, (int)((w.X - S * .15) / k)), x1 = Math.Min(W, (int)((w.R + S * .15) / k) + 1), y0 = Math.Max(0, (int)((w.Base - w.Size * .95) / k)), y1 = Math.Min(H, (int)((w.Base + w.Size * .36) / k) + 1); if (x1 <= x0 || y1 <= y0) continue; var count = new Dictionary<int, (int N, int I)>(); for (int y = y0; y < y1; y++) for (int x = x0; x < x1; x++) { int i = y * W + x, key = (c[i * 3] >> 3) << 10 | (c[i * 3 + 1] >> 3) << 5 | c[i * 3 + 2] >> 3; count[key] = (count.TryGetValue(key, out var q) ? q.N + 1 : 1, i); }
            int at = count.Values.MaxBy(q => q.N).I; byte r = c[at * 3], g = c[at * 3 + 1], b = c[at * 3 + 2]; bool paper = r >= 241 && g >= 241 && b >= 241; if (!paper && r * .3 + g * .59 + b * .11 < 130 && w.Color == null) w.Color = "FFFFFF"; for (int y = y0; y < y1; y++) for (int x = x0; x < x1; x++) { int i = y * W + x; c[i * 3] = r; c[i * 3 + 1] = g; c[i * 3 + 2] = b; m[i] = !paper; }
        }
        foreach (var t in Layout.Grids(pg, out _)) Clear(m, W, H, (t.X - 2) / k, (t.Y - 2) / k, (t.X + t.Widths.Sum() + 2) / k, (t.Y + t.Heights.Sum() + 2) / k); foreach (var f in pg.Floats) Clear(m, W, H, f.X / k - 1, f.Y / k - 1, (f.X + f.W) / k + 1, (f.Y + f.H) / k + 1);
        var px = new Px(W, H, c); using var clean = new MagickImage(c, new MagickReadSettings { Width = (uint)W, Height = (uint)H, Depth = 8, Format = MagickFormat.Rgb });
        foreach (var g in px.Groups(m, 3))
        {
            double w = (g.X1 - g.X0) * k, h = (g.Y1 - g.Y0) * k, x = g.X0 * k, y = g.Y0 * k; if (g.N < 25 || w < 5 && h < 5) continue;
            if (h < 6 && w > S * 6 && g.N * k * k / w < 3.5) { double mid = y + h / 2; if (!pg.Rules.Any(r => r.Horizontal && Math.Abs(r.At - mid) < 3 && r.From < x + w && r.To > x)) pg.Rules.Add(new(true, mid, x, x + w)); continue; }
bool wide = w > pg.Width * .9; var shape = new Float { X = x, Y = y, W = w, H = h, Wide = (g.X1 - g.X0) * 10, Tall = (g.Y1 - g.Y0) * 10, Band = wide && y < 6 && h < pg.Height * .3 ? 1 : wide && y + h > pg.Height - 6 && h < pg.Height * .3 ? 2 : 0, Alt = "Drawing" }; shape.Layers = Shapes.Trace(c, W, g.X0, g.Y0, g.X1, g.Y1, [255, 255, 255]); if (shape.Layers?.Count == 0) continue; if (shape.Layers == null) { using var part = clean.Clone(); part.Crop(new MagickGeometry(g.X0, g.Y0, (uint)(g.X1 - g.X0), (uint)(g.Y1 - g.Y0))); part.ResetPage(); shape.Data = part.ToByteArray(MagickFormat.Png); } pg.Floats.Add(shape);
        }
        // the words on a banner go with it into the header or footer
        foreach (int band in new[] { 1, 2 })
        {
            var ground = pg.Floats.Where(f => f.Band == band).ToList(); if (ground.Count == 0) continue; double y0 = ground.Min(f => f.Y), y1 = ground.Max(f => f.Y + f.H); var on = pg.Words.Where(w => w.CY > y0 && w.CY < y1).ToList(); if (on.Count == 0 || on.Count == pg.Words.Count) continue; var blocks = new List<List<Line>>();
            foreach (var l in Pieces(Layout.Lines(on), S, 1.5).OrderBy(l => l.Y)) { var to = blocks.FirstOrDefault(b => l.Y - b[^1].B < l.Size * .7 && l.Y > b[^1].Y + 2 && Math.Abs(b[0].X - l.X) < S); if (to != null) to.Add(l); else blocks.Add([l]); }
            foreach (var b in blocks) { int row = 0; foreach (var l in b) { foreach (var w in l.Words) w.Row = row; row++; } var ws = b.SelectMany(l => l.Words).ToList(); pg.Words.RemoveAll(ws.Contains); pg.Floats.Add(new Float { Words = ws, Band = band, X = ws.Min(w => w.X), Y = ws.Min(w => w.Y), W = ws.Max(w => w.R) - ws.Min(w => w.X), H = ws.Max(w => w.B) - ws.Min(w => w.Y), Alt = string.Join(" ", ws.Select(w => w.Text)) }); }
        }
        var fills = pg.Shade; pg.Shade = (x0, y0, x1, y1) => fills?.Invoke(x0, y0, x1, y1) ?? (y1 - y0 < 2 ? px.Tint(x0 / k, y0 / k, x1 / k, y1 / k) : null);
    }
    /// <summary>Turns a slightly tilted page upright. Lines of text give the sharpest rows when the page is straight.</summary>
    public static void Straighten(IMagickImage<byte> im)
    {
        using var g = im.Clone(); g.ColorSpace = ColorSpace.Gray; if (g.Width > 1100) g.Resize(1100, 0); int W = (int)g.Width, H = (int)g.Height; var a = g.ToByteArray(MagickFormat.Gray); if (a.Length < W * H) return; var pts = new List<(int X, int Y)>(); const int R = 9;
        for (int y = R; y < H - R; y++) for (int x = R; x < W - R; x++) { int v = a[y * W + x]; if (v < a[(y - R) * W + x] - 45 || v < a[(y + R) * W + x] - 45) pts.Add((x, y)); } if (pts.Count < 1500) return;
        if (pts.Count > 60000) { int n = pts.Count / 60000 + 1; pts = [.. pts.Where((_, i) => i % n == 0)]; }
        double Score(double t) { var row = new int[H + 200]; foreach (var (x, y) in pts) { int r = (int)Math.Round((y - (x - W / 2.0) * t + 100) * 1.0); if (r >= 0 && r < row.Length) row[r]++; } double s = 0; for (int i = 1; i < row.Length; i++) { double d = row[i] - row[i - 1]; s += d * d; } return s; }
        double best = 0, most = Score(0), flat = most; for (int i = -30; i <= 30; i++) { double s = Score(i * .001); if (s > most) { most = s; best = i * .001; } } if (best == 0 || most < flat * 1.08) return; for (int i = -4; i <= 4; i++) { double s = Score(best + i * .0002); if (s > most) { most = s; best += i * .0002; break; } }
        if (Math.Abs(best) < .0015) return; im.BackgroundColor = MagickColors.White; im.VirtualPixelMethod = VirtualPixelMethod.Edge; im.Distort(DistortMethod.ScaleRotateTranslate, -Math.Atan(best) * 180 / Math.PI); im.ResetPage();
    }
    /// <summary>The middle of filled areas, such as the coloured heading row of a table. Pen strokes are too thin to have any.</summary>
    static bool[] Solid(bool[] m, int W, int H, int r)
    {
        var sum = new int[(W + 1) * (H + 1)]; for (int y = 0; y < H; y++) { int t = 0; for (int x = 0; x < W; x++) { if (m[y * W + x]) t++; sum[(y + 1) * (W + 1) + x + 1] = sum[y * (W + 1) + x + 1] + t; } }
        var o = new bool[W * H]; int n = (2 * r + 1) * (2 * r + 1); for (int y = r; y < H - r; y++) for (int x = r; x < W - r; x++) if (m[y * W + x]) o[y * W + x] = sum[(y + r + 1) * (W + 1) + x + r + 1] - sum[(y - r) * (W + 1) + x + r + 1] - sum[(y + r + 1) * (W + 1) + x - r] + sum[(y - r) * (W + 1) + x - r] > n * .9; return o;
    }
    /// <summary>Pieces of a line with a wide gap between them, such as two columns, can stand at slightly different heights.</summary>
    internal static List<Line> Pieces(IEnumerable<Line> lines, double S, double gap = .8)
    {
        var r = new List<Line>(); foreach (var l in lines) { int s = 0; for (int i = 1; i <= l.Words.Count; i++) if (i == l.Words.Count || l.Words[i].X - l.Words[i - 1].R > (gap > 1 ? Math.Max(S, Math.Min(l.Words[i].Size, l.Words[i - 1].Size)) : S) * gap) { r.AddRange(Layout.Lines(l.Words.GetRange(s, i - s))); s = i; } } return r;
    }
    /// <param name="read">Reads the picture again after pen marks and underlines were taken out.</param>
    public static PageWords Page(IMagickImage<byte> im, PageWords pg, double k, Func<IMagickImage<byte>, PageWords> read)
    {
        if (Math.Abs(pg.Angle) >= .003) { im.Distort(DistortMethod.ScaleRotateTranslate, -pg.Angle * 180 / Math.PI); im.ResetPage(); }
        if (pg.Words.Count == 0) return Scale(pg, k); var px = new Px(im); int W = px.W, H = px.H; double S = px.S = Mid(pg.Words.Select(w => w.Size)); var floats = new List<Float>();
        // ---- letterhead and footer: a tinted strip, or a long line with artwork beside it ----
        var (top, foot) = Bands(px, pg.Words, S); var all = pg.Words.ToList();
        if (top > 0) Small(px, im, pg, 0, top, read); if (foot < H) Small(px, im, pg, foot, H, read);
        bool Out(double y) => y < top || y > foot; var headText = top > 0 ? Blocks(px, pg, w => w.CY < top) : []; var footText = foot < H ? Blocks(px, pg, w => w.CY > foot) : []; var pen = new bool[W * H];
        void Strips() { if (top > 0) floats.AddRange(Live(px, im, 0, top, 1, headText, pen, S)); if (foot < H) floats.AddRange(Live(px, im, foot, H, 2, footText, pen, S)); }
        pg.Words.RemoveAll(w => Out(w.CY)); if (pg.Words.Count == 0) { Strips(); pg.Floats = floats; return Scale(pg, k); }
        for (int y = 0; y < H; y++) if (Out(y)) { Array.Clear(px.Ink, y * W, W); Array.Clear(px.Hue, y * W, W); Array.Clear(px.Soft, y * W, W); }
        S = px.S = Mid(pg.Words.Select(w => w.Size));

        // ---- pen: coloured strokes that are not coloured print ----
        bool Dyed(Word w) => px.Count(px.Hue, w.X, w.Y, w.R, w.B) > .55 * Math.Max(1, px.Count(px.Ink, w.X, w.Y, w.R, w.B)); var typed = Layout.Lines(pg.Words).Where(l => { int n = l.Words.Sum(w => w.Text.Length); return n > 5 && l.Words.Where(w => w.Conf >= 85 && Dyed(w)).Sum(w => w.Text.Length) > n * .6; }).SelectMany(l => l.Words).ToHashSet();
        var print = pg.Words.Where(w => typed.Contains(w) || w.Conf >= 94 && w.Text.Count(char.IsLetter) >= 3 && px.Count(px.Hue, w.X, w.Y, w.R, w.B) > .55 * Math.Max(1, px.Count(px.Ink, w.X, w.Y, w.R, w.B))).ToList(); bool pens = print.Count < pg.Words.Count * .3;
        if (pens) { Array.Copy(px.Hue, pen, pen.Length); foreach (var w in print) { double e = Math.Max(S * .4, (w.B - w.Y) * .35); Clear(pen, W, H, w.X - e, w.Y - e, w.R + e, w.B + e); }
            int far = (int)(S * 6); for (int y = 0; y < H; y++) for (int x = 0, s = -1; x <= W; x++) if (x < W && pen[y * W + x]) { if (s < 0) s = x; } else if (s >= 0) { if (x - s > far) for (int d = -2; d <= 2; d++) if (y + d >= 0 && y + d < H) Array.Clear(pen, (y + d) * W + s, x - s); s = -1; } Grow(px, pen, S); }
        var solid = pens ? Solid(pen, W, H, Math.Max(4, (int)(S * .3))) : null; var strokes = pens ? px.Groups(pen, Math.Max(3, (int)(S * .7))).Where(g => px.Count(solid, g.X0, g.Y0, g.X1, g.Y1) < g.N * .06 && g.X1 - g.X0 >= S * 1.2 && g.Y1 - g.Y0 >= S * .8 && g.N >= S * S * .3 && g.N < (g.X1 - g.X0) * (g.Y1 - g.Y0) * .6 && !(g.X1 - g.X0 > S * 8 && g.Y1 - g.Y0 < S * 1.6 && pg.Words.Any(w => w.Conf > 80 && w.CY > g.Y0 && w.CY < g.Y1 && w.X < g.X1 && w.R > g.X0 && w.Text.Length > 2))).ToList() : [];
        // small marks beside a stroke, such as the last figures of a written date, belong to it
        if (strokes.Count > 0) foreach (var g in px.Groups(pen, Math.Max(3, (int)(S * .4)))) if (g.N >= S * S * .015) for (int i = 0; i < strokes.Count; i++) { var t = strokes[i]; if (g.X0 >= t.X0 && g.X1 <= t.X1 && g.Y0 >= t.Y0 && g.Y1 <= t.Y1) break; if (g.X0 - t.X1 < S * 1.2 && t.X0 - g.X1 < S * 1.2 && Math.Min(g.Y1, t.Y1) - Math.Max(g.Y0, t.Y0) > (g.Y1 - g.Y0) * .5) { strokes[i] = (Math.Min(g.X0, t.X0), Math.Min(g.Y0, t.Y0), Math.Max(g.X1, t.X1), Math.Max(g.Y1, t.Y1), g.N + t.N); break; } }
        for (int i = 0; i < strokes.Count; i++) if (foot < H && strokes[i].Y1 >= foot - 6) strokes[i] = Down(px, pen, strokes[i], foot, S);
        var mine = new bool[W * H]; foreach (var g in strokes) for (int y = g.Y0; y < g.Y1; y++) for (int x = g.X0; x < g.X1; x++) mine[y * W + x] = pen[y * W + x]; pen = mine; Strips();
        var keep = new bool[W * H];
        foreach (var g in strokes) { floats.Add(Pen(px, pen, g)); }
        foreach (var g in strokes) for (int y = Math.Max(2, g.Y0); y < Math.Min(H - 2, g.Y1); y++) for (int x = Math.Max(2, g.X0); x < Math.Min(W - 2, g.X1); x++) if (pen[y * W + x]) for (int d = -2; d <= 2; d++) for (int e = -2; e <= 2; e++) { int i = (y + d) * W + x + e; if (px.Chroma(i) > 22) keep[i] = true; }

        // ---- underlines ----
        for (int i = 0; i < keep.Length; i++) if (keep[i]) px.Ink[i] = false;
        var under = Underlines(px, pg.Words, S);
        // short words that stand alone, such as Date before a dotted line, are easily missed: they get a second look
        var missed = Missed(px, pg.Words.Where(w => !(strokes.Any(g => g.X0 < w.R && g.X1 > w.X && g.Y0 < w.B && g.Y1 > w.Y) && w.Conf < 80)), S);
        if (under.Count > 0 || strokes.Count > 0 || missed.Count > 0)
        {
            for (int i = 0; i < keep.Length; i++) if (keep[i]) White(px.C, i);
            foreach (var u in under) for (int y = u.Y0 - 1; y <= u.Y1 + 1; y++) for (int x = u.X0; x <= u.X1; x++) { if (y < 3 || y >= H - 3 || x >= W) continue; bool letter = px.Ink[(u.Y0 - 3) * W + x] && u.Y1 + 3 < H && px.Ink[(u.Y1 + 3) * W + x]; if (!letter) { White(px.C, y * W + x); px.Ink[y * W + x] = false; } }
            // only the lines that were touched are read again, stacked in one small picture
            bool Crossed(Word w) => strokes.Any(g => g.X0 < w.R + 2 && g.X1 > w.X - 2 && g.Y0 < w.B && g.Y1 > w.Y) && Count(pen, W, w.X - S * .2, w.Y, w.R + S * .2, w.B) > S * .3;
            var hit = Layout.Lines(pg.Words).Where(l => l.Words.Any(w => Crossed(w) || (w.Conf < 90 || w.Text.Contains('_') || w.Text.Contains(' ')) && under.Any(u => u.Y0 > w.Y && u.Y0 < w.B + S * .5 && u.X0 < w.R && u.X1 > w.X))).ToList(); var cuts = new List<(int A, int B)>(); foreach (var l in hit.OrderBy(l => l.Y)) { int a = Math.Max(0, (int)(l.Y - S * .35)), b = Math.Min(H, (int)(l.B + S * .35)); if (cuts.Count > 0 && a <= cuts[^1].B) cuts[^1] = (cuts[^1].A, Math.Max(b, cuts[^1].B)); else cuts.Add((a, b)); }
            var p2 = new PageWords(); if (cuts.Count + missed.Count > 0)
            {
                int pad = (int)(S * .8), tall = cuts.Sum(c => c.B - c.A + pad) + missed.Sum(m => m.Y1 - m.Y0 + pad * 2) + pad, to = pad; var part = new byte[W * tall * 3]; Array.Fill(part, (byte)255); var from = new List<(int At, int A, int N)>(); foreach (var (a, b) in cuts) { Array.Copy(px.C, a * W * 3, part, to * W * 3, (b - a) * W * 3); from.Add((to, a, b - a)); to += b - a + pad; }
                foreach (var m in missed) { foreach (var i in m.Px) { int j = (to + i / W - m.Y0) * W + i % W; part[j * 3] = px.C[i * 3]; part[j * 3 + 1] = px.C[i * 3 + 1]; part[j * 3 + 2] = px.C[i * 3 + 2]; } from.Add((to, m.Y0, m.Y1 - m.Y0)); to += m.Y1 - m.Y0 + pad * 2; }
                using var some = new MagickImage(part, new MagickReadSettings { Width = (uint)W, Height = (uint)tall, Depth = 8, Format = MagickFormat.Rgb }); p2 = read(some); foreach (var w in p2.Words) { var c = from.MinBy(c => Math.Abs(c.At + c.N / 2.0 - w.CY)); w.Y += c.A - c.At; w.B += c.A - c.At; }
            }
            p2.Words.RemoveAll(w => Out(w.CY)); var found = p2.Words.Where(w => missed.Any(m => w.CY > m.Y0 && w.CY < m.Y1 && w.X < m.X1 && w.R > m.X0)).ToList(); int before = hit.Sum(l => l.Words.Count); if (p2.Words.Count - found.Count > before * .6 || hit.Count == 0) { var gone = hit.SelectMany(l => l.Words).ToHashSet(); gone.RemoveWhere(w => !strokes.Any(g => g.X0 < w.X + (w.R - w.X) * .4 && g.X1 > w.X && g.Y0 < w.CY && g.Y1 > w.CY) && w.Text.Any(char.IsLetter) && !p2.Words.Any(q => Math.Abs(q.CY - w.CY) < S * .6 && Math.Min(q.R, w.R) - Math.Max(q.X, w.X) > (w.R - w.X) * .2)); foreach (var n in p2.Words) { var o = gone.FirstOrDefault(w => w.Text.Length == n.Text.Length && w.Text != n.Text && Math.Abs(w.X - n.X) < S * .6 && Math.Abs(w.R - n.R) < S * .6 && Math.Abs(w.CY - n.CY) < S * .5); if (o != null && o.Conf >= 90 && n.Conf - o.Conf < 5) n.Text = o.Text; } pg.Words = [.. pg.Words.Where(w => !gone.Contains(w)), .. p2.Words.Where(w => !found.Contains(w) || w.Conf >= 80 && w.Text.Any(char.IsLetterOrDigit))]; pg.Words.RemoveAll(w => !found.Contains(w) && strokes.Any(g => (w.X + w.R) / 2 > g.X0 && (w.X + w.R) / 2 < g.X1 && w.CY > g.Y0 && w.CY < g.Y1) && (w.Conf < 80 && w.Text.Count(char.IsLetterOrDigit) < 4 || w.Text.Count(char.IsLetterOrDigit) < 3 && w.Text.Contains('.'))); foreach (var w in pg.Words) if (strokes.Any(g => g.X0 < w.R && g.X1 > w.X && g.Y0 < w.B && g.Y1 > w.Y)) { w.Text = Mend(w.Text); w.Shaky = true; } }
        }
        foreach (var l in Layout.Lines(pg.Words)) for (int i = 0; i < l.Words.Count; i++)
            {   // specks of dirt read as full stops, and commas read as points in amounts such as 40,000/=
                var w = l.Words[i]; if (Regex.IsMatch(w.Text, @"^[.,·:;'’`]\p{Ll}{5,}")) w.Text = w.Text[1..]; if (i + 1 < l.Words.Count && Regex.IsMatch(w.Text, @"^\p{Ll}{8,}\.$") && char.IsLower(l.Words[i + 1].Text[0])) w.Text = w.Text[..^1]; if (Regex.Match(w.Text, @"^(\p{L}{2,})\.(\p{Ll}{5,})$") is { Success: true } two && Common.Contains(two.Groups[1].Value.ToLowerInvariant())) w.Text = two.Groups[1].Value + " " + two.Groups[2].Value; w.Text = Regex.Replace(w.Text, @"(?<=\d)\.(?=\d{3}/[=\-])", ",");
            }

        // ---- drawings, stamps and black signatures ----
        var left = (bool[])px.Ink.Clone(); foreach (var w in pg.Words) if (w.Conf >= 60) Clear(left, W, H, w.X - S * .3, w.Y - S * .25, w.R + S * .3, w.B + S * .35); double bx0 = pg.Words.Min(w => w.X), bx1 = pg.Words.Max(w => w.R);
        foreach (var g in px.Groups(left, Math.Max(3, (int)(S * .6))))
        {
            double w = g.X1 - g.X0, h = g.Y1 - g.Y0; if (h < S * 2.4 || w < S * 2.4 || g.N < S * S * 1.6 || ((g.X1 < bx0 || g.X0 > bx1) && h < S * 6) || g.X0 < 4 && w < S * 4 || g.X1 > W - 4 && w < S * 4) continue;
            var inside = pg.Words.Where(q => (q.X + q.R) / 2 > g.X0 && (q.X + q.R) / 2 < g.X1 && q.CY > g.Y0 && q.CY < g.Y1).ToList(); if (inside.Count(q => q.Conf >= 85 && q.Text.Length > 2) > Math.Max(2, w * h / (S * S * 90))) continue;   // a frame or table around text
            pg.Words.RemoveAll(q => inside.Contains(q) && (q.Conf < 85 || q.Size < S * .75)); floats.Add(Drawing(px, im, g));
        }
        Lines(px, S); pg.Floats = floats; if (pg.Words.Count > 0) Style(px, pg, under, S); pg.Dark = px.Dark; pg.Shade = (x0, y0, x1, y1) => px.Tint(x0 / k, y0 / k, x1 / k, y1 / k); return Scale(pg, k);
    }
    static int Count(bool[] m, int W, double x0, double y0, double x1, double y1) { int n = 0, H = m.Length / W; for (int y = Math.Max(0, (int)y0); y < Math.Min(H, y1); y++) for (int x = Math.Max(0, (int)x0); x < Math.Min(W, x1); x++) if (m[y * W + x]) n++; return n; }
    /// <summary>Takes table lines out, so that they do not make the words beside them look bold.</summary>
    static void Lines(Px px, double S)
    {
        int W = px.W, H = px.H, min = (int)(S * 3); var o = new bool[W * H];
        for (int y = 0; y < H; y++) for (int x = 0, s = -1; x <= W; x++) if (x < W && px.Ink[y * W + x]) { if (s < 0) s = x; } else if (s >= 0) { if (x - s > min) Array.Fill(o, true, y * W + s, x - s); s = -1; }
        for (int x = 0; x < W; x++) for (int y = 0, s = -1; y <= H; y++) if (y < H && px.Ink[y * W + x]) { if (s < 0) s = y; } else if (s >= 0) { if (y - s > S * 2) for (int i = s; i < y; i++) o[i * W + x] = true; s = -1; }
        for (int i = 0; i < o.Length; i++) if (o[i]) { px.Ink[i] = false; if (i % W > 0) px.Ink[i - 1] = false; if (i % W < W - 1) px.Ink[i + 1] = false; if (i >= W) px.Ink[i - W] = false; if (i < o.Length - W) px.Ink[i + W] = false; }
    }
    /// <summary>Marks the size of letters that no word covers.</summary>
    static List<(int X0, int Y0, int X1, int Y1, List<int> Px)> Missed(Px px, IEnumerable<Word> words, double S)
    {
        int W = px.W, H = px.H; var m = (bool[])px.Ink.Clone(); var known = words.ToList(); foreach (var w in known) Clear(m, W, H, w.X - S * .3, w.Y - S * .3, w.R + S * .3, w.B + S * .3); var letters = new List<(int X0, int Y0, int X1, int Y1, List<int> Px)>(); var q = new Stack<int>();
        for (int s = 0; s < m.Length; s++)
        {
            if (!m[s]) continue; var at = new List<int>(); int a = W, b = H, c = 0, d = 0; m[s] = false; q.Push(s); while (q.Count > 0) { int i = q.Pop(), x = i % W, y = i / W; at.Add(i); a = Math.Min(a, x); b = Math.Min(b, y); c = Math.Max(c, x); d = Math.Max(d, y); for (int e = -1; e <= 1; e++) for (int f = -1; f <= 1; f++) { int u = x + f, v = y + e; if (u >= 0 && v >= 0 && u < W && v < H && m[v * W + u]) { m[v * W + u] = false; q.Push(v * W + u); } } }
            double w = c - a + 1, h = d - b + 1; if (h > S * .35 && h < S * 1.5 && w < S * 1.6 && at.Count > S * S * .03) letters.Add((a, b, c + 1, d + 1, at));
        }
        var r = new List<(int X0, int Y0, int X1, int Y1, List<int> Px)>(); foreach (var l in letters.OrderBy(l => l.X0)) { int i = r.FindIndex(g => l.X0 - g.X1 < S * .8 && Math.Min(l.Y1, g.Y1) - Math.Max(l.Y0, g.Y0) > (l.Y1 - l.Y0) * .5); if (i < 0) r.Add(l); else { var g = r[i]; r[i] = (g.X0, Math.Min(g.Y0, l.Y0), Math.Max(g.X1, l.X1), Math.Max(g.Y1, l.Y1), [.. g.Px, .. l.Px]); } }
        double x0 = known.Count > 0 ? known.Min(w => w.X) : 0, x1 = known.Count > 0 ? known.Max(w => w.R) : W; r.RemoveAll(g => g.X0 < x0 - S || g.X1 > x1 + S || g.Y1 - g.Y0 < S * .5 || g.X1 - g.X0 < S * .9); return r.Count > 25 ? [] : r;
    }
    static double Mid(IEnumerable<double> v) { var l = v.OrderBy(x => x).ToList(); return l.Count == 0 ? 0 : l[l.Count / 2]; }
    static void White(byte[] c, int i) => c[i * 3] = c[i * 3 + 1] = c[i * 3 + 2] = 255;
    static void Clear(bool[] m, int W, int H, double x0, double y0, double x1, double y1) { int a = Math.Max(0, (int)x0), n = Math.Min(W, (int)x1 + 1) - a; if (n > 0) for (int y = Math.Max(0, (int)y0); y < Math.Min(H, y1); y++) Array.Clear(m, y * W + a, n); }
    static PageWords Scale(PageWords p, double k)
    {
        foreach (var w in p.Words) { w.X *= k; w.R *= k; w.Y *= k; w.B *= k; w.Base *= k; if (w.Font == null) w.Size *= k; } foreach (var f in p.Floats) { if (f.Words != null) foreach (var w in f.Words) { w.X *= k; w.R *= k; w.Y *= k; w.B *= k; w.Base *= k; if (w.Font == null) w.Size *= k; } f.X *= k; f.Y *= k; f.W *= k; f.H *= k; }
        p.Width *= k; p.Height *= k; p.Exact = true; return p;
    }

    static (int Top, int Foot) Bands(Px px, List<Word> words, double S)
    {
        int W = px.W, H = px.H; var tint = new double[H]; var run = new int[H]; var hue = new int[H]; int band = Math.Max(6, (int)(S * .6)); var lines = new bool[W * H];
        Parallel.For(0, H, y => { int s = -1, miss = 0, min = (int)(S * 1.2); for (int x = 0; x <= W; x++) { bool on = x < W && (px.Ink[y * W + x] || px.Hue[y * W + x]); if (on) { if (s < 0) s = x; miss = 0; } else if (s >= 0 && (++miss > 2 || x == W)) { if (x - miss - s >= min) Array.Fill(lines, true, y * W + s, x - miss - s); s = -1; miss = 0; } } });
        Parallel.For(0, H, y => { int n = 0, c = 0; for (int x = 0; x < W; x++) { int i = y * W + x, m = Math.Max(px.C[i * 3], Math.Max(px.C[i * 3 + 1], px.C[i * 3 + 2])); int ch = px.Chroma(i); if (m > 140 && ch > 16) n++; if (px.Hue[i]) c++; } int best = 0; for (int x = 0; x < W; x++) for (int d = 0; d < band && y + d < H; d++) if (lines[(y + d) * W + x]) { best++; break; } tint[y] = (double)n / W; run[y] = best; hue[y] = c; });
        int top = 0, foot = H, gap = (int)(S * 1.2); if (tint.Count(t => t > .4) > H * .5) Array.Clear(tint);   // the paper itself is coloured, or the light was warm
        // real artwork: colour that is neither text nor just a line
        bool Artwork(int b) { var m = (bool[])px.Hue.Clone(); for (int i = 0; i < b * W; i++) if (lines[i]) m[i] = false; foreach (var w in words) Clear(m, W, H, w.X - S * .3, w.Y - S * .3, w.R + S * .3, w.B + S * .3); return px.Count(m, 0, 0, W, b) > S * S * 4; }
        for (int y = 0, last = -1; y < H * .3; y++) { if (tint[y] > .4) { if (last < 0 && y > H * .07) break; last = y; } if (last >= 0 && y - last > gap) break; if (last >= 0) top = last + 1; }
        for (int y = H - 1, last = -1; y > H * .72; y--) { if (tint[y] > .4) { if (last < 0 && y < H * .93) break; last = y; } if (last >= 0 && last - y > gap) break; if (last >= 0) foot = last; }
        bool Art(int a, int b) { if (words.Count(w => w.CY > a && w.CY < b) > words.Count * .45) return false; int c = 0, n = 0; for (int y = a; y < b; y++) { c += hue[y]; } n = px.Count(px.Ink, 0, a, W, b); return c > Math.Max(S * S * 3, n * .15); }
        if (top == 0) for (int y = (int)(H * .24); y > S; y--) if (run[y] > W * .55 && Art(0, y) && Artwork(y)) { top = y + band + 2; break; }
        if (foot == H) for (int y = (int)(H * .8); y < H - S; y++) if (run[y] > W * .55 && Art(y, H)) { foot = y - 2; break; }
        if (top < S * 2) top = 0; if (H - foot < S * 2) foot = H;
        // the strip also takes in artwork that hangs just below it
        if (top > 0) { int e = top; for (int y = top; y < Math.Min(H, top + S * 1.6); y++) { bool any = px.Count(px.Ink, 0, y, W, y + 1) > 3; if (!any) { e = y; break; } if (y + 1 >= top + S * 1.6) e = top; } if (e > top && !words.Any(w => w.Y > top - S * .2 && w.Y < e && w.CY > top)) top = e; }
        return (top, foot);
    }
    /// <summary>A signature or handwriting as an outline, in the colour of the ink.</summary>
    static Float Pen(Px px, bool[] pen, (int X0, int Y0, int X1, int Y1, int N) g)
    {
        int x0 = Math.Max(0, g.X0 - 2), y0 = Math.Max(0, g.Y0 - 2), w = Math.Min(px.W, g.X1 + 2) - x0, h = Math.Min(px.H, g.Y1 + 2) - y0; var f = new float[(w + 2) * (h + 2)]; var ink = new List<(int L, int I)>();
        for (int y = 0; y < h; y++) for (int x = 0; x < w; x++)
            {
                int i = (y + y0) * px.W + x + x0; bool near = pen[i]; for (int d = -1; d <= 1 && !near; d++) for (int e = -1; e <= 1 && !near; e++) { int q = i + d * px.W + e; near = q >= 0 && q < pen.Length && pen[q]; } if (!near || px.Chroma(i) < 14) continue;
                int lo = Math.Min(px.C[i * 3], Math.Min(px.C[i * 3 + 1], px.C[i * 3 + 2])); f[(y + 1) * (w + 2) + x + 1] = (float)Math.Clamp((250 - lo) / 170.0, 0, 1); ink.Add((px.C[i * 3] + px.C[i * 3 + 1] + px.C[i * 3 + 2], i));
            }
        ink.Sort(); var dark = ink.Take(Math.Max(1, ink.Count * 55 / 100)).OrderByDescending(q => px.Chroma(q.I)).Take(Math.Max(1, ink.Count / 4)).ToList(); int M(int c) => dark.Count == 0 ? 0 : (int)dark.Average(q => px.C[q.I * 3 + c]);
        return new Float { Layers = [new Shapes.Layer { Color = $"{M(0):X2}{M(1):X2}{M(2):X2}", Rings = Shapes.Rings(f, w + 2, h + 2, .3f, .3) }], Wide = w * 10, Tall = h * 10, X = x0, Y = y0, W = w, H = h, Alt = "Handwriting" };
    }
    /// <summary>Follows a pen stroke into the footer, so that initials that cross the footer line stay in one piece.</summary>
    static (int X0, int Y0, int X1, int Y1, int N) Down(Px px, bool[] pen, (int X0, int Y0, int X1, int Y1, int N) g, int foot, double S)
    {
        int W = px.W, H = px.H; double r = 0, a = 0, b = 0; int n = 0; var q = new Queue<int>(); for (int y = g.Y0; y < g.Y1; y++) for (int x = g.X0; x < g.X1; x++) { int i = y * W + x; if (!pen[i]) continue; r += px.C[i * 3]; a += px.C[i * 3 + 1]; b += px.C[i * 3 + 2]; n++; if (y >= foot - 8) q.Enqueue(i); } if (n == 0) return g; double m = (r + a + b) / 3; double[] v = [r - m, a - m, b - m]; double vl = Math.Sqrt(v.Sum(t => t * t)); if (vl < 1) return g;
        bool Same(int i) { if (px.Chroma(i) < 18) return false; double t = (px.C[i * 3] + px.C[i * 3 + 1] + px.C[i * 3 + 2]) / 3.0, x = px.C[i * 3] - t, y = px.C[i * 3 + 1] - t, z = px.C[i * 3 + 2] - t; return (x * v[0] + y * v[1] + z * v[2]) / vl / Math.Sqrt(x * x + y * y + z * z + .01) > .75; }
        while (q.Count > 0) { int i = q.Dequeue(), x = i % W, y = i / W; if (y > g.Y0 + (foot - g.Y0) + S * 5) continue; g = (Math.Min(g.X0, x), g.Y0, Math.Max(g.X1, x + 1), Math.Max(g.Y1, y + 1), g.N + 1); int far = Math.Abs(y - foot) < S * .6 ? 9 : 3; for (int d = -3; d <= far; d++) for (int e = -3; e <= 3; e++) { int c = x + e, u = y + d; if (c < 2 || u < foot - 8 || c > W - 3 || u > H - 3) continue; int j = u * W + c; if (!pen[j] && Same(j)) { pen[j] = true; q.Enqueue(j); } } }
        // loose strokes of the same ink beside it
        int l = Math.Max(2, (int)(g.X0 - S)), z = Math.Min(W - 2, (int)(g.X1 + S)), low = (int)Math.Min(H - 2, foot + S * 3.5); for (int y = Math.Max(2, foot - 8); y < low; y++) for (int x = l; x < z; x++) { int i = y * W + x; if (!pen[i] && Same(i)) { pen[i] = true; g = (Math.Min(g.X0, x), g.Y0, Math.Max(g.X1, x + 1), Math.Max(g.Y1, y + 1), g.N + 1); } } return g;
    }
    static int[] Rgb(string h) => [Convert.ToInt32(h[..2], 16), Convert.ToInt32(h[2..4], 16), Convert.ToInt32(h[4..], 16)];
    static byte[] Cut(IMagickImage<byte> im, int x0, int y0, int x1, int y1) { using var c = im.Clone(); c.Crop(new MagickGeometry(x0, y0, (uint)(x1 - x0), (uint)(y1 - y0))); c.ResetPage(); c.Quality = 88; return c.ToByteArray(MagickFormat.Jpeg); }
    static Float Drawing(Px px, IMagickImage<byte> im, (int X0, int Y0, int X1, int Y1, int N) g)
    {
        var f = new Float { X = g.X0, Y = g.Y0, W = g.X1 - g.X0, H = g.Y1 - g.Y0, Wide = (g.X1 - g.X0) * 10, Tall = (g.Y1 - g.Y0) * 10, Alt = "Drawing" }; f.Layers = Shapes.Trace(px.C, px.W, g.X0, g.Y0, g.X1, g.Y1, Paper(px)); if (f.Layers == null || f.Layers.Count == 0) { f.Layers = null; f.Data = Cut(im, g.X0, g.Y0, g.X1, g.Y1); f.Alt = "Picture"; } return f;
    }
    static int[] Paper(Px px) => px.Page;

    /// <summary>Very small print, such as the labels of a map, is read again from an enlarged picture.</summary>
    static void Small(Px px, IMagickImage<byte> im, PageWords pg, int a, int b, Func<IMagickImage<byte>, PageWords> read)
    {
        var tiny = pg.Words.Where(w => w.CY > a && w.CY < b && w.Y > 6 && w.B < px.H - 6 && w.Size * pg.Points < 8.6).ToList(); if (tiny.Count < 2) return; double s = Mid(tiny.Select(w => w.Size)); tiny.RemoveAll(w => tiny.Min(q => q == w ? 1e9 : Math.Abs(q.CY - w.CY) + Math.Max(0, Math.Max(q.X - w.R, w.X - q.R))) > s * 14); if (tiny.Count < 2) return;
        int x0 = (int)Math.Max(0, tiny.Min(w => w.X) - s * 3), x1 = (int)Math.Min(px.W, tiny.Max(w => w.R) + s * 3), y0 = (int)Math.Max(a, tiny.Min(w => w.Y) - s * 3), y1 = (int)Math.Min(b, tiny.Max(w => w.B) + s * 3); double up = Math.Clamp(1500.0 / Math.Max(x1 - x0, y1 - y0), 1, 3.2); if (up < 1.4 || pg.Words.Count(w => !tiny.Contains(w) && w.Size > s * 1.6 && w.Conf >= 90 && w.R > x0 && w.X < x1 && w.B > y0 && w.Y < y1 && w.Text.Length > 3) > 1) return;
        using var c = im.Clone(); c.Crop(new MagickGeometry(x0, y0, (uint)(x1 - x0), (uint)(y1 - y0))); c.ResetPage(); c.Resize((uint)((x1 - x0) * up), 0); c.BorderColor = MagickColors.White; c.Border(20); var p = read(c); if (p.Words.Sum(w => w.Conf * w.Text.Length) < tiny.Sum(w => w.Conf * w.Text.Length) * .8) return;
        foreach (var w in p.Words) { w.X = (w.X - 20) / up + x0; w.R = (w.R - 20) / up + x0; w.Y = (w.Y - 20) / up + y0; w.B = (w.B - 20) / up + y0; w.Size /= up; } pg.Words.RemoveAll(w => w.CY > y0 && w.CY < y1 && (w.X + w.R) / 2 > x0 && (w.X + w.R) / 2 < x1); pg.Words.AddRange(p.Words);
    }
    /// <summary>The text of a letterhead or footer, in blocks that belong together. Every block gets its own typeface.</summary>
    static List<List<Word>> Blocks(Px px, PageWords pg, Func<Word, bool> here)
    {
        var words = pg.Words.Where(w => here(w) && w.Conf >= (w.Size * pg.Points < 8.6 ? 86 : 80) && w.Y > 1 && w.B < px.H - 1).ToList(); if (words.Count == 0) return []; double S = Mid(words.Select(w => w.Size)); var o = new List<List<Line>>();
        foreach (var l in Pieces(Layout.Lines(words), S, 1.5).OrderBy(l => l.Y))
        {
            if (l.Text.Count(char.IsLetterOrDigit) < 3) continue; var to = o.Where(b => { var p = b[^1]; double d = (l.Y + l.B - p.Y - p.B) / 2, h = Math.Max(p.Size, l.Size); return d > h * .5 && d < h * 1.9 && Math.Min(p.Size, l.Size) > h * .72 && Math.Min(b.Max(q => q.R), l.R) > Math.Max(b.Min(q => q.X), l.X); }).OrderBy(b => Math.Abs(b[^1].X - l.X)).FirstOrDefault(); if (to != null) to.Add(l); else o.Add([l]);
        }
        // letters are told from the ground by their own contrast, which also works inside very thick letters
        foreach (var w in words)
        {
            int x0 = Math.Max(0, (int)w.X - 2), x1 = Math.Min(px.W, (int)w.R + 3), y0 = Math.Max(0, (int)w.Y - 2), y1 = Math.Min(px.H, (int)w.B + 3); int Lum(int i) => (px.C[i * 3] * 3 + px.C[i * 3 + 1] * 6 + px.C[i * 3 + 2]) / 10; var v = new List<int>(); for (int y = y0; y < y1; y++) for (int x = x0; x < x1; x++) v.Add(Lum(y * px.W + x)); if (v.Count < 20) continue; v.Sort(); int dark = v[v.Count / 25], light = v[v.Count * 9 / 10]; if (light - dark < 30) continue; int cut = (int)(dark + (light - dark) * .55); for (int y = y0; y < y1; y++) for (int x = x0; x < x1; x++) px.Ink[y * px.W + x] = Lum(y * px.W + x) < cut;
        }
        // all very small labels share one typeface and size
        var r = new List<List<Word>>(); double was = px.S; var small = o.Where(b => Mid(b.SelectMany(l => l.Words).Select(w => w.Size)) * pg.Points < 8.6).ToList(); if (small.Count > 1)
        {
            var part = new PageWords { Ocr = true, Points = pg.Points, Width = pg.Width, Height = pg.Height, Words = [.. small.SelectMany(b => b).SelectMany(l => l.Words)] }; px.S = Mid(part.Words.Select(w => w.Size)); try { Style(px, part, [], px.S); Dye(px, part.Words); double z = Mid(part.Words.Select(w => w.Size)); string face = part.Words[0].Font; int row = 0; foreach (var b in small) { foreach (var l in b) { foreach (var w in l.Words) { w.Size = z; w.Font = face; w.Bold = w.Italic = false; w.Row = row; w.Base = Mid(l.Words.Select(q => q.Base)); } row++; } r.Add([.. b.SelectMany(l => l.Words)]); o.Remove(b); } } catch (Exception e) { Log.Write(e); }
        }
        foreach (var b in o) { var part = new PageWords { Ocr = true, Points = pg.Points, Width = pg.Width, Height = pg.Height, Words = [.. b.SelectMany(l => l.Words)] }; px.S = Mid(part.Words.Select(w => w.Size)); try
                {   // a letterhead is often bold all over, so boldness is judged by the thickness that the typeface normally has
                    var copy = part.Words.Select(w => new Word { Text = w.Text, X = w.X, R = w.R, Y = w.Y, B = w.B, Size = w.Size, Conf = w.Conf }).ToList(); Style(px, part, [], px.S); double em = Mid(part.Words.Select(w => w.Size / pg.Points)), stem = part.Usual * px.S / Math.Max(1, em); 
                    var caps = part.Words.Where(w => w.Text.Any(q => char.IsUpper(q) || char.IsDigit(q))).Select(w => { int n = 0; double h = w.B - w.Y; for (int y = (int)w.Base - 2; y > Math.Max(1, w.Y - h * .05) && px.Count(px.Ink, w.X, y, w.X + h * .4, y + 1) > 0; y--) n++; return Math.Min(n, h * .74); }).Where(n => n > 6).ToList(); bool thick = caps.Count > 0 ? part.Usual * px.S / Math.Max(1, Mid(caps)) > .172 : stem > .118; if (thick && em > 14) { part.Words = copy; part.Trace = []; part.Usual = (caps.Count > 0 ? .13 * Mid(caps) : .088 * em) / px.S; Style(px, part, [], px.S); } if (em * pg.Points < 5.5) foreach (var w in part.Words) w.Bold = w.Italic = false; Dye(px, part.Words); r.Add(part.Words);
                } catch (Exception e) { Log.Write(e); } } px.S = was; return r;
    }
    /// <summary>The real colour of thin letters is in their darkest parts; the rest is the soft edge.</summary>
    static void Dye(Px px, List<Word> words)
    {
        var all = words.Select(w => { var v = new List<(int L, int I)>(); for (int y = Math.Max(0, (int)w.Y); y < Math.Min(px.H, w.B); y++) for (int x = Math.Max(0, (int)w.X); x < Math.Min(px.W, w.R); x++) { int i = y * px.W + x; if (px.Ink[i]) v.Add((px.C[i * 3] * 3 + px.C[i * 3 + 1] * 6 + px.C[i * 3 + 2], i)); } v.Sort(); return v.Take(Math.Max(1, v.Count / 3)).Select(q => q.I).ToList(); }).ToList();
        int[] Mean(IEnumerable<int> at) { var l = at.ToList(); return l.Count == 0 ? [0, 0, 0] : [(int)l.Average(i => px.C[i * 3]), (int)l.Average(i => px.C[i * 3 + 1]), (int)l.Average(i => px.C[i * 3 + 2])]; } var main = Mean(all.SelectMany(l => l));
        for (int i = 0; i < words.Count; i++) { var c = Mean(all[i]); if (all[i].Count < 12 || Enumerable.Range(0, 3).Max(k => Math.Abs(c[k] - main[k])) < 60) c = main; words[i].Color = c.Max() < 95 && c.Max() - c.Min() < 30 ? null : $"{c[0]:X2}{c[1]:X2}{c[2]:X2}"; }
    }
    /// <summary>A letterhead or footer in parts that can be edited: the coloured ground, the drawings and the text.</summary>
    static List<Float> Live(Px px, IMagickImage<byte> im, int a, int b, int band, List<List<Word>> text, bool[] pen, double S)
    {
        int W = px.W; var o = new List<Float>(); var paper = Paper(px); var tint = px.Tint(0, a, W, b); var ground = tint == null ? paper : Rgb(tint); int gx0 = 0, gx1 = W, gy0 = a, gy1 = b; bool Near(int i, int[] q, int far) => Math.Abs(px.C[i * 3] - q[0]) < far && Math.Abs(px.C[i * 3 + 1] - q[1]) < far && Math.Abs(px.C[i * 3 + 2] - q[2]) < far;
        if (tint != null)
        {   // where the coloured ground begins and ends
            bool Col(int x) { int n = 0; for (int y = a; y < b; y++) if (Near(y * W + x, ground, 14)) n++; return n > (b - a) * .3; } bool Row(int y) { int n = 0; for (int x = 0; x < W; x++) if (Near(y * W + x, ground, 14)) n++; return n > W * .25; }
            while (gx0 < W / 2 && !Col(gx0)) gx0++; while (gx1 > W / 2 && !Col(gx1 - 1)) gx1--; while (gy0 < b - 2 && !Row(gy0)) gy0++; while (gy1 > gy0 + 2 && !Row(gy1 - 1)) gy1--; if (gx0 < S * .4) gx0 = 0; if (gx1 > W - S * .4) gx1 = W; if (gy0 < S * .4) gy0 = 0; o.Add(new Float { Fill = tint, X = gx0, Y = gy0, W = gx1 - gx0, H = gy1 - gy0, Band = band, Alt = "Background" });
        }
        var skip = new bool[W * px.H]; for (int y = Math.Max(1, a); y < Math.Min(px.H - 1, b); y++) for (int x = 1; x < W - 1; x++) if (pen[y * W + x]) for (int d = -1; d <= 1; d++) for (int e = -1; e <= 1; e++) skip[(y + d) * W + x + e] = true;
        foreach (var w in text.SelectMany(t => t)) { double h = w.B - w.Y; for (int y = Math.Max(0, (int)(w.Y - h * .06)); y < Math.Min(px.H, w.B + h * .1); y++) for (int x = Math.Max(0, (int)(w.X - h * .12)); x < Math.Min(W, w.R + h * .12); x++) skip[y * W + x] = true; }
        var m = new bool[W * px.H]; for (int y = a; y < b; y++) for (int x = 0; x < W; x++) { int i = y * W + x; if (skip[i]) continue; bool inside = y >= gy0 && y < gy1 && x >= gx0 && x < gx1; if (inside ? !Near(i, ground, 30) && (tint == null || !Near(i, paper, 12)) : !Near(i, paper, 34) && (tint == null || !Near(i, ground, 30))) m[i] = true; }
        foreach (var g in px.Groups(m, Math.Max(4, (int)(S * .55))))
        {
            int y0 = Math.Max(a, g.Y0), y1 = Math.Min(b, g.Y1); if (g.N < S * S * .25 || y1 - y0 < 2) continue; var f = new Float { X = g.X0, Y = y0, W = g.X1 - g.X0, H = y1 - y0, Wide = (g.X1 - g.X0) * 10, Tall = (y1 - y0) * 10, Band = band, Alt = "Drawing" }; int mid = (y0 + y1) / 2; var under = tint != null && mid >= gy0 && mid < gy1 ? ground : paper;
            f.Layers = Shapes.Trace(px.C, W, g.X0, y0, g.X1, y1, under, i => !m[i]); if (f.Layers == null) { f.Data = Cut(im, g.X0, y0, g.X1, y1); f.Alt = "Picture"; } else if (f.Layers.Count == 0) continue; o.Add(f);
        }
        // thin letters and lines look paler than the ink they were printed with: they take the full colour of the same hue
        var inks = text.SelectMany(t => t).Where(w => w.Color != null).Select(w => w.Color).Concat(o.Where(f => f.Layers != null).SelectMany(f => f.Layers).Select(l => l.Color)).Distinct().Select(Rgb).ToList(); double Deep(int[] c) => Math.Sqrt(c.Select((v, i) => (double)(ground[i] - v) * (ground[i] - v)).Sum());
        string Full(string h) { if (h == null) return null; var c = Rgb(h); if (c.Max() - c.Min() < 22) return Deep(c) < 200 ? "505050" : h; double d = Deep(c); var best = inks.Where(q => q.Max() - q.Min() >= 22 && Deep(q) > d && Enumerable.Range(0, 3).Sum(i => (double)(ground[i] - c[i]) * (ground[i] - q[i])) / d / Deep(q) > .95).MaxBy(Deep); return best == null ? h : $"{best[0]:X2}{best[1]:X2}{best[2]:X2}"; }
        foreach (var w in text.SelectMany(t => t)) w.Color = Full(w.Color); foreach (var f in o.Where(f => f.Layers?.Count == 1)) f.Layers[0].Color = Full(f.Layers[0].Color);
        foreach (var t in text) { double x = t.Min(w => w.X), y = t.Min(w => w.Y); o.Add(new Float { Words = t, X = x, Y = y, W = t.Max(w => w.R) - x, H = t.Max(w => w.B) - y, Band = band, Alt = string.Join(" ", t.Select(w => w.Text)) }); }
        return o;
    }

    static List<(int X0, int X1, int Y0, int Y1)> Underlines(Px px, List<Word> words, double S)
    {
        var r = new List<(int X0, int X1, int Y0, int Y1)>(); int W = px.W, min = (int)(S * 1.25);
        foreach (var l in Pieces(Layout.Lines(words), S))
        {
            var runs = new List<(int X0, int X1, int Y)>(); double cy = l.Words.Average(w => w.CY), h = l.Size; int a = Math.Max(0, (int)(l.X - S * .5)), b = Math.Min(W - 1, (int)(l.R + S * .5));
            for (int y = (int)(cy + h * .22); y < Math.Min(px.H, cy + h * .95); y++) { int s = -1, miss = 0; for (int x = a; x <= b + 1; x++) { bool on = x <= b && px.Ink[y * W + x]; if (on) { if (s < 0) s = x; miss = 0; } else if (s >= 0 && (++miss > (S < 20 ? 0 : 2) || x > b)) { if (x - miss - s >= min) runs.Add((s, x - miss, y)); s = -1; miss = 0; } } }
            while (runs.Count > 0) { var u = (runs[0].X0, runs[0].X1, runs[0].Y, runs[0].Y); runs.RemoveAt(0); for (bool more = true; more;) { more = false; for (int i = runs.Count - 1; i >= 0; i--) { var q = runs[i]; if (q.Y >= u.Item3 - 2 && q.Y <= u.Item4 + 2 && q.X0 <= u.Item2 + S && q.X1 >= u.Item1 - S) { u = (Math.Min(u.Item1, q.X0), Math.Max(u.Item2, q.X1), Math.Min(u.Item3, q.Y), Math.Max(u.Item4, q.Y)); runs.RemoveAt(i); more = true; } } } bool On(int x) => x >= 0 && x < W && Enumerable.Range(u.Item3 - 1, u.Item4 - u.Item3 + 3).Any(y => y >= 0 && y < px.H && px.Ink[y * W + x]); bool beyond = Enumerable.Range((int)(l.X - S * 1.6), (int)S).Count(On) > S * .8 || Enumerable.Range((int)(l.R + S * .6), (int)S).Count(On) > S * .8; bool letters = Enumerable.Range(u.Item3, u.Item4 - u.Item3 + 1).Max(y => px.Count(px.Ink, u.Item1, y, u.Item2, y + 1)) < (u.Item2 - u.Item1) * .9; if (!beyond && !letters && u.Item4 - u.Item3 < Math.Max(S < 20 ? 3 : 5, S * .28)) r.Add(u); }
        }
        return r;
    }

    /// <summary>Specks of dust read as accents, and underlines read as part of the text.</summary>
    internal static string Neat(string s)
    {
        if (s is "P.0" or "P.0." or "P0" or "P.O" or "PO") return s.Replace('0', 'O');
        if (s.Any(c => c > 0xBF && c < 0x250) && Plain(s) is var bare && Common.Contains(bare.Trim('.', ',', ';', ':').ToLowerInvariant())) s = bare; if (s.Contains('_') && s.Any(char.IsLetterOrDigit)) s = Regex.Replace(s, @"(?<=[\]\)=,;:])_+|_+(?=[\[\(])", " ").Trim(); return s;
    }
    /// <summary>A word that a pen stroke crossed often has a stray mark in it.</summary>
    internal static void Agree(List<PageWords> pages)
    {   // a name under a signature is compared with the same name elsewhere, when one letter differs
        var all = pages.SelectMany(p => p.Words).ToList(); foreach (var w in all.Where(w => w.Shaky && w.Conf < 97 && w.Text.Length >= 5 && w.Text.All(char.IsLetter)))
        {
            string a = w.Text.ToLowerInvariant(); if (all.Any(q => q != w && !q.Shaky && q.Text.Equals(w.Text, StringComparison.OrdinalIgnoreCase))) continue; var o = all.Where(q => q != w && q.Text.Length == a.Length && q.Conf > w.Conf && q.Text.All(char.IsLetter) && q.Text.ToLowerInvariant().Zip(a).Count(z => z.First != z.Second) == 1).MaxBy(q => q.Conf); o ??= all.Where(q => q != w && q.Text.Length == a.Length && w.Conf - q.Conf < 8 && q.Text.All(char.IsUpper) && !w.Text.All(char.IsUpper) && q.Text.ToLowerInvariant().Zip(a).Count(z => z.First != z.Second) == 1).FirstOrDefault(); if (o == null) continue; w.Text = new string([.. o.Text.Select((c, i) => char.IsUpper(w.Text[i]) ? char.ToUpperInvariant(c) : char.ToLowerInvariant(c))]);
        }
    }
    static string Mend(string s) { s = Plain(s); if (s.Length > 3) { s = s.TrimStart('.', ',', '-', '_', '\''); s = Regex.Replace(s, @"(?<=\p{Ll})[-~](?=\p{Lu})", " "); } return s; }
    static readonly HashSet<string> Common = [.. "a an and any are as at be been but by can do for from had has have he her his how i if in is it its may me my no not of on one or our out she so than that the their them then there these they this to under up us was we were what when which who will with would you your shall should such".Split(' ')];
    internal static string Plain(string s) { var d = s.Normalize(System.Text.NormalizationForm.FormD); return new([.. d.Where(c => System.Globalization.CharUnicodeInfo.GetUnicodeCategory(c) != System.Globalization.UnicodeCategory.NonSpacingMark)]); }
    static void Style(Px px, PageWords pg, List<(int X0, int X1, int Y0, int Y1)> under, double S)
    {
        int W = px.W; Split(px, pg); var lines = Layout.Lines(pg.Words); var stroke = new Dictionary<Word, double>(); for (int i = 0; i < lines.Count; i++) foreach (var w in lines[i].Words) w.Row = i;
        foreach (var l in Pieces(lines, S))
        {
            // the baseline is where the ink suddenly stops
            double cy = l.Words.Average(w => w.CY), h = l.Size; int a = (int)(cy + h * .05), b = Math.Min(px.H - 3, (int)(cy + h * .75)); var row = new int[Math.Max(1, b - a + 3)]; for (int i = 0; i < row.Length; i++) row[i] = l.Words.Sum(w => px.Count(px.Ink, w.X, a + i, w.R, a + i + 1)); int at = 0, drop = -1; for (int i = 0; i + 2 < row.Length; i++) if (row[i] - row[i + 2] > drop) { drop = row[i] - row[i + 2]; at = i; } double bas = a + at + 1; int y0 = Math.Max(0, (int)(bas - h * 1.0)), y1 = Math.Min(px.H, (int)(bas + h * .3));
            // word edges move to the real gaps between the letters
            var ink = new int[W]; for (int x = Math.Max(0, (int)(l.X - S)); x < Math.Min(W, l.R + S); x++) ink[x] = px.Count(px.Ink, x, y0, x + 1, y1);
            for (int i = 0; i + 1 < l.Words.Count; i++)
            {
                var p = l.Words[i]; var q = l.Words[i + 1]; if (q.X - p.R > S * 1.2) { while (q.X < q.R - S * .3 && ink[(int)q.X] == 0) q.X++; continue; } double mid = (p.R + q.X) / 2; int best = 0, bs = -1; for (int x = Math.Max(1, (int)(mid - Math.Max(S, h) * .9)), s = -1; x < Math.Min(W, mid + Math.Max(S, h) * .9); x++) { if (ink[x] == 0) { if (s < 0) s = x; int len = x - s + 1; double c = s + len / 2.0; if (len - Math.Abs(c - mid) * .25 > best) { best = (int)(len - Math.Abs(c - mid) * .25); bs = s; } } else s = -1; }
                if (bs < 0) continue; int e = bs; while (e < W && ink[e] == 0) e++; while (bs > 0 && ink[bs - 1] == 0) bs--; if (bs > p.X + 1 && e < q.R - 1) { p.R = bs; q.X = e; }
            }
            var f = l.Words[0]; var z = l.Words[^1]; int fx = (int)Math.Max(0, f.X - S * .4); while (fx < f.R && ink[fx] == 0) fx++; f.X = fx; int zx = (int)Math.Min(W - 1, z.R + S * .4); while (zx > z.X && ink[zx] == 0) zx--; z.R = zx + 1;
            foreach (var w in l.Words)
            {
                w.Base = bas; var runs = new List<int>(); for (int y = (int)(bas - h * .55); y < bas - 1; y++) { int n = 0; for (int x = (int)w.X; x <= Math.Min(W - 1, w.R); x++) if (y >= 0 && x < w.R && px.Ink[y * W + x]) n++; else { if (n > 0 && n < h * .6) runs.Add(n); n = 0; } }
                if (runs.Count > 4) { runs.Sort(); int n = Math.Max(1, runs.Count * 6 / 10); stroke[w] = Math.Max(.5, runs.Skip(runs.Count / 5).Take(n).Average() - (S < 20 ? 0 : .9)) / (Math.Abs(h / S - 1) < .3 ? S : h); } double cover = under.Where(u => u.Y0 > bas - h * .12 && u.Y1 < bas + h * .6).Sum(u => Math.Max(0, Math.Min(u.X1, w.R) - Math.Max(u.X0, w.X))); w.Underline = cover > (w.R - w.X) * .65;
                if (w.Underline) w.Text = w.Text.Trim('_') is { Length: > 0 } t ? t : w.Text; int cn = 0, hn = 0; double r = 0, g = 0, bl = 0; for (int y = y0; y < y1; y++) for (int x = (int)w.X; x < Math.Min(W, w.R); x++) { int i = y * W + x; if (!px.Ink[i]) continue; cn++; if (px.Chroma(i) > 38) { hn++; r += px.C[i * 3]; g += px.C[i * 3 + 1]; bl += px.C[i * 3 + 2]; } }
                if (cn > 20 && hn > cn * .5 && !(px.Tint(w.X, w.Y, w.R, w.B) is { } back && Convert.ToInt32(back[2..4], 16) < 130)) w.Color = $"{(int)(r / hn) / 17 * 17:X2}{(int)(g / hn) / 17 * 17:X2}{(int)(bl / hn) / 17 * 17:X2}";
            }
        }
        // ---- bold: strokes clearly thicker than most of the page, and usually for a whole line or phrase ----
        var letters = stroke.Where(x => x.Key.Text.Count(char.IsLetterOrDigit) >= 3).ToList(); double usual = letters.Count > 0 ? Mid(letters.SelectMany(x => Enumerable.Repeat(x.Value, x.Key.Text.Length))) : 0; if (pg.Usual > 0) usual = pg.Usual; else pg.Usual = usual; pg.Trace = stroke.ToDictionary(x => x.Key, x => usual > 0 ? x.Value / usual : 1); double Thick(Word w) => pg.Trace.TryGetValue(w, out var v) ? v : 1;
        var pieces = Pieces(lines, S); foreach (var l in pieces)
        {
            foreach (var w in l.Words) w.Bold = Thick(w) > (S < 20 ? 1.32 : 1.2); var real = l.Words.Where(w => w.Text.Count(char.IsLetterOrDigit) >= 3).ToList(); double all = real.Sum(w => w.Text.Length); if (all == 0) { if (!Layout.Bullet.IsMatch(l.Text + " ")) foreach (var w in l.Words) w.Bold = Thick(w) > 1.6; continue; } double dark = real.Where(w => w.Bold).Sum(w => w.Text.Length) / all, mean = real.Sum(w => Thick(w) * w.Text.Length) / all;
            if (l.Size > S * 1.25 && mean > 1.17 || l.Size > S * 1.12 && mean > 1.12 && l.Words.Count < 9 || dark > .45 && mean > 1.2 && real.All(w => Thick(w) > (l.Size > S * 1.25 ? .9 : 1.02))) foreach (var w in l.Words) w.Bold = true; else if (real.Count >= 4 && dark < .25) foreach (var w in real) if (w.Bold && Thick(w) < (S < 20 ? 1.3 : 1.4) && !w.Underline) w.Bold = false;
            if (l.Words.Count is > 1 and < 9 && l.Words[0].Text.Any(char.IsDigit) && Thick(l.Words[0]) > 1.2 && mean > 1.1 && !real.Any(w => w.Text.Any(char.IsLower))) foreach (var w in l.Words) w.Bold = true;
            for (int i = 0; i < l.Words.Count; i++) { var w = l.Words[i]; if (real.Contains(w)) continue; if (i == 0 && l.Words.Count > 1 && w.Text.Any(char.IsDigit) && w.Text[^1] is '.' or ')' && Thick(w) > 1.2) { w.Bold = true; continue; } var near = new[] { i > 0 ? l.Words[i - 1] : null, i + 1 < l.Words.Count ? l.Words[i + 1] : null }.Where(x => x != null).ToList(); if (near.Count > 0 && near.All(x => x.Bold == near[0].Bold)) w.Bold = near[0].Bold; }
        }
        foreach (var l in lines) if (l.Words.Count > 1 && !l.Words[0].Bold && l.Words[1].Bold && l.Words.Skip(1).All(w => w.Bold) && Layout.Bullet.IsMatch(l.Words[0].Text + " ")) l.Words[0].Bold = true;
        foreach (var l in lines) for (int i = 0; i < l.Words.Count;)
            {   // words that share one underline are all bold or all plain
                if (!l.Words[i].Underline) { i++; continue; } int j = i; while (j + 1 < l.Words.Count && l.Words[j + 1].Underline) j++; var part = l.Words.GetRange(i, j - i + 1); double n = part.Sum(w => w.Text.Length); bool heavyPart = part.Sum(w => Thick(w) * w.Text.Length) / n > 1.16; foreach (var w in part) w.Bold = heavyPart; i = j + 1;
            }
        // ---- italic: letters line up better when they are pushed upright ----
        foreach (var l in pieces)
        {
            double Sharp(Word w, double lean) { int h = (int)(w.Size * .8), x0 = (int)w.X, n = (int)(w.R - w.X); var col = new int[n + h + 2]; for (int y = 0; y < h; y++) for (int x = 0; x < n; x++) { int yy = (int)w.Base - y - 1; if (yy >= 0 && x0 + x < W && px.Ink[yy * W + x0 + x]) col[Math.Clamp((int)(x - y * lean) + h / 2, 0, col.Length - 1)]++; } double t = 0; foreach (var c in col) t += (double)c * c; return t; }
            var ws = l.Words.Where(w => w.Text.Count(char.IsLetterOrDigit) >= 4).ToList(); if (ws.Count == 0) continue; double up = ws.Sum(w => Sharp(w, 0)), slant = ws.Sum(w => Sharp(w, .22)); if (slant > up * 1.02) foreach (var w in l.Words) w.Italic = true;
        }
        foreach (var w in lines.SelectMany(l => l.Words))
        {   // dots that touch a word are not part of it
            double h = w.Size; if (Regex.Match(w.Text, @"^(.*[\p{L}\d:)])[.…]{2,}$|^(.*[\p{L}\d:)])…$") is { Success: true } d) w.Text = d.Groups[1].Value + d.Groups[2].Value; else if (w.Text[^1] is ',' or '_' or '…') continue; if (w.Text[^1] == '.') { int c = (int)w.R, tail = 0; for (int x = c - 1; x > w.X && px.Count(px.Ink, x, w.Base - h * .8, x + 1, w.Base - h * .16) == 0; x--) tail++; if (tail < h * .55) continue; w.Text = w.Text.TrimEnd('.'); if (w.Text == "Signe") w.Text = "Signed"; if (w.Text == "") { w.Text = "."; continue; } } if (!w.Text.Any(char.IsLetter)) continue; int e = (int)w.R; while (e > w.X + h * .3 && px.Count(px.Ink, e - 1, w.Base - h * .8, e, w.Base - h * .16) == 0) e--; w.R = e;
        }
        // ---- typeface: every typeface has its own pattern of word widths ----
        string best2 = null; double err = 9; var test = lines.Select(l => l.Words.Where(w => !w.Bold && w.Conf > 88 && w.Text.Length >= 3 && w.Text.Count(char.IsLetter) >= w.Text.Length - 1).ToList()).Where(l => l.Count >= 3).ToList(); if (test.Sum(l => l.Count) < 8) test = [.. lines.Select(l => l.Words.Where(w => w.Conf > 80 && w.Text.Length >= 3).ToList()).Where(l => l.Count >= 2)];
        foreach (var (name, _) in Faces)
        {
            var f = Face.Get(name, false); if (f == null || test.Count == 0) continue; var dev = new List<double>(); foreach (var l in test) { var s = l.Select(w => (w.R - w.X) / Math.Max(1, f.Ink(w.Text))).ToList(); double m = Mid(s); dev.AddRange(s.Select(x => Math.Abs(x / m - 1))); }
            dev.Sort(); double e = dev.Take(dev.Count * 8 / 10 + 1).Average() + (name is "Times New Roman" or "Arial" ? 0 : .0015 + .06 / Math.Max(4, dev.Count)); if (e < err) { err = e; best2 = name; }
        }
        best2 ??= "Calibri"; pg.Face = $"{best2} {err:0.0000}"; var plain = Face.Get(best2, false) ?? Face.Get("Arial", false) ?? Face.Get("Bookman Old Style", false); var heavy = Face.Get(best2, true) ?? plain; var size = new double[lines.Count]; var small = new bool[lines.Count]; var own = new Dictionary<Word, double>();
        for (int i = 0; i < lines.Count; i++)
        {
            var l = lines[i]; var up = l.Words.Where(w => w.Text.Count(char.IsLetter) >= 3 && !w.Text.Any(char.IsLower)).ToList(); var tall = new List<(double First, double Others)>(); foreach (var w in up) { var g = Letters(px, w, l.Size); if (g.Count >= 3) tall.Add((g[0], Mid(g.Skip(1)))); }
            if (tall.Count > 0 && tall.Count(t => t.First > t.Others * 1.13 && t.First < t.Others * 1.6) > tall.Count * .5) { small[i] = true; size[i] = (Mid(tall.Select(t => t.First)) - 1.5) / plain.Cap * 100; foreach (var w in l.Words.Where(w => w.Text.Any(char.IsLetter) && !w.Text.Any(char.IsLower))) { w.Caps = true; int first = w.Text.IndexOf(w.Text.First(char.IsLetter)); w.Text = w.Text[..(first + 1)] + w.Text[(first + 1)..].ToLowerInvariant(); } foreach (var w in l.Words.Where(w => !w.Text.Any(char.IsLetter) && w.Text.Any(char.IsDigit))) { var g = Letters(px, w, l.Size); if (g.Count > 0) own[w] = (g.Max() - 1.5) / plain.Cap * 100; } continue; }
            var s = l.Words.Where(w => w.Text.Length >= 3 && w.Conf > 70 && !w.Text.Contains("..")).Select(w => (w.R - w.X - 1) / Math.Max(1, (w.Bold ? heavy : plain).Ink(w.Text)) * 100).ToList(); size[i] = s.Count > 0 && Mid(s) is var z && z > l.Size * .55 && z < l.Size * 1.8 ? Mid(s) : l.Size;
        }
        double k = pg.Points; var pts = size.Select(x => x * k).ToArray(); double body = Mid(lines.SelectMany((l, i) => Enumerable.Repeat(pts[i], l.Text.Length))); double snapped = Math.Round(body * 2) / 2; pg.Stretch = body / snapped;
        for (int i = 0; i < lines.Count; i++)
        {
            double p = Math.Abs(pts[i] / body - 1) < (small[i] || lines[i].Text.Length < 12 || lines[i].Words.Count(w => w.Text.Count(char.IsLetter) > 2) < 3 ? lines[i].Words.All(w => w.Bold) ? .08 : .13 : .07) ? snapped : Math.Clamp(Math.Round(pts[i] * 2) / 2, 5, 96);
            foreach (var w in lines[i].Words) { w.Font = best2; w.Size = own.TryGetValue(w, out var z) ? Math.Abs(z * k / body - 1) < .13 ? snapped : Math.Min(p, Math.Round(z * k * 2) / 2) : p; }
            Tidy(px, lines[i], plain, heavy, p / k, pg); var row = pg.Words.Where(w => w.Row == i).ToList(); if (row.Any(w => w.Text.StartsWith("....")) && p > snapped * .7 && p < snapped * 1.4) foreach (var w in row) { if (w.Text[0] == '.') w.Text = new string('.', (int)Math.Max(3, w.Text.Length * p / snapped)); w.Size = snapped; }
        }
    }
    static readonly Regex Month = new(@"^(Jan|Feb|Mar|Apr|May|Jun|Jul|Aug|Sep|Oct|Nov|Dec)", RegexOptions.IgnoreCase);
    /// <summary>Numbers that stick to the first word, as in 12.TERMINATION, become words of their own.</summary>
    static void Split(Px px, PageWords pg)
    {
        for (int i = pg.Words.Count - 1; i >= 0; i--)
        {
            var w = pg.Words[i]; var m = Regex.Match(w.Text, @"^(\(?\d{1,2}[.)])(\p{L}.*)$"); if (!m.Success) continue; double guess = w.X + (w.R - w.X) * m.Groups[1].Length * .8 / w.Text.Length, best = -1, at = guess; int s = -1;
            for (int x = (int)w.X + 3; x < guess + w.Size * 1.2; x++) { bool any = px.Count(px.Ink, x, w.Y, x + 1, w.B) > 0; if (!any) { if (s < 0) s = x; } else { if (s > 0 && x - s > best) { best = x - s; at = (s + x) / 2.0; } s = -1; } }
            pg.Words.Insert(i + 1, new Word { Text = m.Groups[2].Value, X = at, R = w.R, Y = w.Y, B = w.B, Size = w.Size, Conf = w.Conf }); w.Text = m.Groups[1].Value; w.R = at;
        }
    }
    /// <summary>The heights of the separate letters of a word.</summary>
    static List<double> Letters(Px px, Word w, double h)
    {
        var r = new List<double>(); int s = -1, top = int.MaxValue; for (int x = (int)w.X; x <= w.R + 1; x++) { int t = int.MaxValue; for (int y = Math.Max(0, (int)(w.Base - h * 1.15)); y < w.Base; y++) if (x < px.W && x < w.R && px.Ink[y * px.W + x]) { t = y; break; } if (t < int.MaxValue) { if (s < 0) { s = x; top = t; } top = Math.Min(top, t); } else if (s >= 0) { if (x - s > h * .12) r.Add(w.Base - top); s = -1; top = int.MaxValue; } } return r;
    }
    /// <summary>Puts back spaces the reader missed, small raised letters such as 1st, and dotted lines.</summary>
    static void Tidy(Px px, Line l, Face plain, Face heavy, double em, PageWords pg)
    {
        foreach (var w in l.Words.ToList())
        {
            if (w.Text.Any(c => c > 0xBF) && Plain(w.Text) is var bare && Common.Contains(bare.Trim('.', ',', ';').ToLowerInvariant())) w.Text = bare;
            int ix = l.Words.IndexOf(w); bool month = ix + 1 < l.Words.Count && Month.IsMatch(l.Words[ix + 1].Text); var m = Regex.Match(w.Text, month ? @"^['’`‘]?(\d{1,2})(\D{1,3}?)([.,]?)$" : @"^['’`‘]?(\d{1,2})(st|nd|rd|th|s[^\w\s,.]|t[^\w\s,.]|\D?[⁺*]{1,2})([.,]?)$"); if (m.Success && int.TryParse(m.Groups[1].Value, out int no) && no < 32) { string end = no % 100 is >= 11 and <= 13 ? "th" : (no % 10) switch { 1 => "st", 2 => "nd", 3 => "rd", _ => "th" }; w.Text = m.Groups[1].Value + end + m.Groups[3].Value; double tail = w.R - (w.R - w.X) * .3; if (px.Count(px.Ink, tail, w.Base - em * .16, w.R, w.Base + 1) < em * em * .008 + 3) w.Raise = m.Groups[1].Length; }
            // a wide gap inside a word is a space
            if (w.Text.Length < 4 || w.Raise > 0 || Regex.IsMatch(w.Text, @"[.…]{2}|…")) continue; var gaps = new List<(double At, double Len)>(); int s = -1; for (int x = (int)w.X; x < w.R; x++) { bool any = px.Count(px.Ink, x, w.Base - em * .8, x + 1, w.Base + em * .2) > 0; if (!any) { if (s < 0) s = x; } else { if (s > w.X) gaps.Add(((s + x) / 2.0, x - s)); s = -1; } }
            if (gaps.Count == 0) continue; double usual = Mid(gaps.Select(g => g.Len)); var wide = gaps.Where(g => g.Len > em * .2 && g.Len > usual * 2.4).ToList(); if (wide.Count is 0 or > 3) continue; var f = w.Bold ? heavy : plain; double full = f.Wide(w.Text); var cuts = new List<(int I, double At)>();
            foreach (var g in wide) { double want = (g.At - w.X) / (w.R - w.X) * full; int at = 1; double bd = 1e9; for (int i = 1; i < w.Text.Length; i++) { double d = Math.Abs(f.Wide(w.Text[..i]) - want); if (char.IsPunctuation(w.Text[i - 1]) != char.IsPunctuation(w.Text[i])) d *= .5; if (char.IsLower(w.Text[i - 1]) && char.IsUpper(w.Text[i])) d *= .3; if (w.Text[i - 1] == ' ' || w.Text[i] == ' ') d *= .05; if (d < bd) { bd = d; at = i; } } if (bd < 45 && !(at == w.Text.Length - 1 && char.IsLower(w.Text[^1])) && !(at == 1 && char.IsLetter(w.Text[0]) && !Common.Contains(w.Text[1..].ToLowerInvariant())) && !(char.IsDigit(w.Text[at - 1]) && (char.IsDigit(w.Text[at]) || w.Text[at] is '.' or ',')) && !(at == w.Text.Length - 1 && !char.IsLetterOrDigit(w.Text[at])) && (cuts.Count == 0 || at > cuts[^1].I)) cuts.Add((at, g.At)); }
            if (cuts.Count == 0) continue; int from = 0; double x0 = w.X; var made = new List<Word>(); foreach (var (i, at) in cuts.Append((w.Text.Length, w.R))) { made.Add(new Word { Text = w.Text[from..i].Trim(), X = x0, R = at, Y = w.Y, B = w.B, Base = w.Base, Size = w.Size, Font = w.Font, Bold = w.Bold, Italic = w.Italic, Underline = w.Underline, Caps = w.Caps, Color = w.Color, Conf = w.Conf, Row = w.Row }); from = i; x0 = at; }
            int pos = pg.Words.IndexOf(w); if (pos >= 0) { pg.Words.RemoveAt(pos); pg.Words.InsertRange(pos, made); }
        }
        // dots that lead to a space for writing
        var on = l.Words.MaxBy(w => w.Text.Count(char.IsLetter)); double y0 = on.Base - em * .16, y1 = on.Base + em * .1; var dots = new List<double>(); int st = -1; double lim0 = pg.Words.Min(w => w.X), lim1 = Math.Min(px.W - 1, pg.Words.Max(w => w.R) + em);
        for (int x = (int)lim0; x < lim1; x++) { bool any = px.Count(px.Ink, x, y0, x + 1, y1) > 0 && px.Count(px.Ink, x, on.Base - em * .6, x + 1, y0) == 0; if (any) { if (st < 0) st = x; } else if (st >= 0) { if (x - st < em * .22 && px.Count(px.Ink, st - 2, on.Base - em * .6, x + 2, y0) == 0 && !pg.Words.Any(w => w.Row == on.Row && w.X <= st && w.R >= x && w.Text.Any(char.IsLetterOrDigit) && !w.Text.Contains(".."))) dots.Add((st + x) / 2.0); st = -1; } }
        for (int i = 0; i < dots.Count;) { int j = i; while (j + 1 < dots.Count && (dots[j + 1] - dots[j] < em * .9 || !l.Words.Any(w => w.Text.Any(char.IsLetter) && w.X > dots[j] && w.X < dots[j + 1]) && pg.Floats.Any(f => f.Band == 0 && f.X < dots[j] + em * 1.2 && f.X + f.W > dots[j + 1] - em * 1.2 && f.Y < on.Base && f.Y + f.H > on.Base - em))) j++; if (j - i >= 6) { double a = dots[i] - 1, b = dots[j] + 1;
                // a lone I in front of the dots, as in "I ........ of P.O. Box ........"
                int e = (int)a - 1; while (e > a - em && px.Count(px.Ink, e, on.Base - em * .55, e + 1, on.Base - em * .1) < em * .3) e--; int g = e; while (g > e - em && g > 0 && px.Count(px.Ink, g, on.Base - em * .7, g + 1, on.Base) > 0) g--; if (e > a - em && e - g < em * .42 && !pg.Words.Any(w => w.Row == on.Row && w.X < e && w.R > g && w.Text.Any(char.IsLetterOrDigit) && w.Conf >= 80)) pg.Words.Add(new Word { Text = "I", X = g, R = e + 1, Y = on.Y, B = on.B, Base = on.Base, Size = on.Size, Font = on.Font, Conf = 100, Row = on.Row }); pg.Words.RemoveAll(w => w.Row == on.Row && (w.Text.Count(char.IsLetterOrDigit) < 3 || w.Conf < 70) && w.CY > y0 - em && (w.X + w.R) / 2 >= a - em * .2 && (w.X + w.R) / 2 <= b + em * .5); foreach (var w in pg.Words.Where(w => w.Row == on.Row && w.R > a - em && w.X < a)) { int dd = w.Text.IndexOf(".."); w.Text = dd > 0 ? w.Text[..dd] : w.Text.TrimEnd('…', '.') is { Length: > 0 } cut ? cut : w.Text; if (w.Text == "Signe") w.Text = "Signed"; w.R = Math.Min(w.R, a); } pg.Words.Add(new Word { Text = new string('.', Math.Max(3, (int)((b - a) / (plain.Wide(".") / 100 * em)))), X = a, R = b, Y = on.Y, B = on.B, Base = on.Base, Size = on.Size, Font = on.Font, Conf = 100, Row = on.Row }); } i = j + 1; }
    }
}
