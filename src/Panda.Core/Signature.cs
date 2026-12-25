using System.Text.RegularExpressions;
using System.Globalization;
using System.Reflection;
using System.Text;
using SkiaSharp;
namespace Panda.Core;

/// <summary>Writes a name the way a signature artist does: big looping initials drawn as pen strokes, small tight letters, and sweeps that grow out of the strokes.</summary>
public static class Signature
{
    record Stroke(bool Out, SKPoint[] P, bool[] Sharp);
    record Cap(SKPoint Join, List<Stroke> S);
    record Letter(float Next, List<SKPoint[]> S);
    /// <summary>One way to sign, in initials' units. Drop and Tuck place the next word, Climb tilts the whole line, Stretch widens the loops.</summary>
    record Look(float One, float Two, float Small, float Lean, float Stretch, float Drop, float Tuck, float Climb, string Sweep, string End, float Pen);
    static readonly Look[] Looks =
    [
        new(1.00f, 1.00f, .118f, .06f, 1.05f, .02f, .06f, 0, "", "over", 1.0f),
        new(1.02f, 1.00f, .112f, .10f, 1.08f, .10f, .02f, 0, "under", "long", 1.1f),
        new(1.00f, .92f, .118f, .04f, 1.10f, .42f, .66f, 0, "", "rise", 1.0f),
        new(.96f, 1.04f, .118f, -.06f, .92f, .04f, .04f, 0, "return", "rise", 1.1f),
        new(.98f, 1.00f, .112f, .02f, 1.00f, .00f, .04f, .16f, "embrace", "rise", 1.0f),
        new(.90f, .92f, .110f, .06f, 1.32f, .00f, -.14f, 0, "", "line", 1.15f),
        new(1.12f, 1.10f, .110f, -.08f, .82f, .02f, -.10f, 0, "", "curl", 1.1f),
        new(1.04f, 1.02f, .115f, .02f, 1.00f, .00f, -.06f, 0, "rule", "curl", 1.1f),
        new(.98f, 1.04f, .110f, .20f, 1.12f, .20f, .10f, .03f, "return", "line", 1.5f),
    ];
    public static int Count => Looks.Length;
    static IEnumerable<string[]> Lines(string f) => new StreamReader(typeof(Signature).Assembly.GetManifestResourceStream("sig." + f)).ReadToEnd().Split('\n').Select(x => x.Trim()).Where(x => x != "" && x[0] != '#').Select(x => x.Split('|'));
    static readonly Lazy<Dictionary<char, Cap>> Caps = new(() => Lines("capitals.txt").ToDictionary(p => p[0][0], p => new Cap(Pt(p[1]), [.. p.Skip(2).Select(s => { var c = s.Trim('>').Split(' '); return new Stroke(s.EndsWith('>'), [.. c.Select(Pt)], [.. c.Select(x => x.EndsWith('!'))]); })])));
    static readonly Lazy<Dictionary<char, Letter>> Small = new(() => Lines("scribble.txt").ToDictionary(p => p[0][0], p => new Letter(F(p[0][2..]), [.. p.Skip(1).Select(s => s.Split(' ').Select(Pt).ToArray())])));
    static SKPoint Pt(string s) { var q = s.TrimEnd('!').Split(','); return new(F(q[0]), F(q[1])); }
    static float F(string s) => float.Parse(s, CultureInfo.InvariantCulture);

    /// <summary>The finished ink as one filled shape, 100 units per initial, top left at 0,0.</summary>
    public static SKPath Write(string name, int look)
    {
        var L = Looks[Math.Clamp(look, 0, Looks.Length - 1)]; var ink = new SKPath { FillType = SKPathFillType.Winding }; var words = Regex.Split(Plain(name ?? ""), @"[^\p{L}\p{N}]+").Where(w => w != "").ToArray(); if (words.Length == 0) return ink;
        if (words.Length > 3) words = [words[0], words[1][..1], words[^1]]; float x = 0, y = 0, pen = .032f * L.Pen, x0 = 0; SKPoint end = default; var sweeps = new List<(Stroke K, SKPoint[] P, float S)>(); int seed = Stable(name) + look; var rnd = new Random(seed);
        for (int i = 0; i < words.Length; i++)
        {
            var w = words[i]; float s = i == 0 ? L.One : L.Two, many = words.Length == 3 ? .5f : 1; if (words.Length == 3 && i == 1) s *= .82f; char c = char.ToUpperInvariant(w[0]); string rest = w[1..].ToLowerInvariant(); bool last = i == words.Length - 1;
            if (Caps.Value.TryGetValue(c, out var cap))
            {
                float low = cap.S.Min(k => k.P.Where(q => q.Y is < .34f and > -.3f).Select(q => q.X).DefaultIfEmpty(0).Min()); if (i > 0) { x += (-low * .9f - L.Tuck * many) * s; y -= L.Drop * many; } else x0 = low * s;
                foreach (var k in cap.S) { var q = k.P.Select(z => new SKPoint(x + z.X * s * L.Stretch + z.Y * s * L.Lean, y + z.Y * s)).ToArray(); if (k.Out && L.Sweep is "under" or "return" or "embrace" && k.Out && (last || L.Sweep != "return")) sweeps.Add((k, q, s)); else Pen(ink, q, k.Sharp, pen * s); }
                x += cap.Join.X * s * L.Stretch; float lift = cap.Join.Y * s; end = new(x, y + lift); if (rest != "") { end = Scribble(ink, rest, L, x, y + lift, pen, last, rnd); x = end.X; }
            }
            else { x += .1f; end = Scribble(ink, w.ToLowerInvariant(), L, x, y, pen, last, rnd); x = end.X; }
            if (!last) x += .10f;
        }
        float e = end.X, wide = Math.Max(1.4f, e - x0);
        void Free(float w, float a, float b, params SKPoint[] p) => Pen(ink, p, null, pen * w, a, b);
        if (sweeps.Count > 0) { var (k, q, s) = sweeps[0]; foreach (var o in sweeps.Skip(1)) Pen(ink, o.P, o.K.Sharp, pen * o.S); var a = q[^1]; float far = Math.Max(a.X + 1.0f, e + .75f), b = Math.Min(a.Y, y - .30f) - .10f; SKPoint[] more = L.Sweep switch
            {
                "under" => [new(a.X + (far - a.X) * .40f, b - .02f), new(a.X + (far - a.X) * .76f, b + .12f), new(far - .10f, b + .46f)],
                "return" => [new(a.X + (far - a.X) * .30f, b - .02f), new(a.X + (far - a.X) * .74f, b + .08f), new(far, b + .22f), new(far - .16f, b + .32f), new(far - .8f, b + .34f), new(Math.Max(x0, a.X - 1.0f), b + .32f)],
                _ => [new(a.X + (far - a.X) * .28f, b), new(a.X + (far - a.X) * .70f, b + .14f), new(far + .06f, b + .52f), new(far + .02f, b + .70f), new(far - .30f, b + .68f), new(e - .5f, b + .40f), new(x0 + wide * .36f, b + .04f), new(x0 - .02f, b - .04f), new(x0 - .50f, b + .14f), new(x0 - .62f, b + .42f), new(x0 - .30f, b + .58f), new(x0 + .3f, b + .44f)]
            }; int keep = q.Length - (a.X - q[^2].X > .2f ? 1 : 0); Pen(ink, [.. q[..keep], .. more], [.. k.Sharp[..keep], .. more.Select(_ => false)], pen * s, .06f, .30f); }
        else if (L.Sweep == "under") Free(1.1f, .10f, .45f, new(e + .50f, y + .30f), new(e + .55f, y + .02f), new(e + .10f, y - .26f), new(x0 + wide * .55f, y - .42f), new(x0 + wide * .22f, y - .32f), new(x0 - .10f, y - .02f));
        else if (L.Sweep == "return") Free(1.1f, .08f, .40f, new(x0 + wide * .10f, y - .18f), new(x0 + wide * .35f, y - .40f), new(x0 + wide * .70f, y - .46f), new(e + .45f, y - .30f), new(e + .62f, y - .16f), new(e + .40f, y - .10f), new(e - .40f, y - .12f), new(x0 + wide * .30f, y - .14f));
        else if (L.Sweep == "embrace") Free(1.05f, .12f, .30f, new(x0 + wide * .62f, y - .46f), new(x0 + wide * .85f, y - .40f), new(e + .50f, y - .02f), new(e + .78f, y + .30f), new(e + .60f, y + .42f), new(e + .10f, y + .24f), new(x0 + wide * .45f, y - .26f), new(x0 + .1f, y - .50f), new(x0 - .45f, y - .42f), new(x0 - .62f, y - .12f), new(x0 - .34f, y + .08f), new(x0 + .2f, y - .04f));
        if (L.Sweep == "rule") Free(1.0f, .04f, .75f, new(x0 + wide * .34f, y - .20f), new(x0 + wide * .55f, y - .205f), new(e + .1f, y - .18f), new(e + .55f, y - .17f));
        if (L.Climb != 0) ink.Transform(SKMatrix.CreateRotation(L.Climb)); ink.Transform(SKMatrix.CreateScale(100, -100)); var r = ink.TightBounds; ink.Transform(SKMatrix.CreateTranslation(-r.Left, -r.Top)); return ink;
    }
    /// <summary>The rest of a word as one quick zigzag that flattens out and runs into its tail. Returns where the pen left the letters.</summary>
    static SKPoint Scribble(SKPath ink, string w, Look L, float x, float y, float pen, bool last, Random rnd)
    {
        var line = new List<SKPoint>(); var sharp = new List<bool>(); float at = x, h = L.Small, lean = .50f + L.Lean; int n = w.Length; float N() => (float)(rnd.NextDouble() - .5); var extra = new List<(SKPoint[] P, float W)>();
        for (int i = 0; i < n; i++)
        {
            if (!Small.Value.TryGetValue(w[i], out var a)) continue; float u = n < 3 ? 0 : i / (float)(n - 1), t = h * (.98f - .42f * MathF.Pow(u, .8f)) * (1 + N() * .34f), wide = h * (1.46f + .34f * u) * (1 + N() * .14f), up = h * N() * .16f;
            SKPoint M(SKPoint q, float jig) => new(at + q.X * wide + q.Y * t * (lean + .12f) * (q.Y is > 1.2f or < -.2f ? .82f : 1) + N() * h * jig, y + up + q.Y * t * (q.Y > 1.2f || q.Y < -.2f ? .95f + N() * .3f : 1) + N() * h * jig);
            for (int j = 0; j < a.S[0].Length; j++) { line.Add(M(a.S[0][j], .07f)); sharp.Add(a.S[0][j].Y is > .7f and < 1.3f || a.S[0][j].Y is > -.1f and < .15f); } foreach (var q in a.S.Skip(1)) { bool dot = q.Length == 2 && w[i] != 'x'; extra.Add(([.. q.Select(z => M(z, .05f))], dot ? .9f : .62f)); } at += a.Next * wide;
        }
        if (line.Count == 0) return new(x, y); var e = line[^1]; float z = h; SKPoint[] tail = !last ? [new(e.X + z * 1.0f, e.Y + z * .10f), new(e.X + z * 2.4f, e.Y + z * .16f)] : L.End switch
        {
            "over" => [new(e.X + .16f, e.Y - .02f), new(e.X + .52f, e.Y + .10f), new(e.X + .72f, e.Y + .28f), new(e.X + .50f, e.Y + .40f), new(e.X + .02f, e.Y + .38f), new(e.X - .30f, e.Y + .28f), new(e.X - .10f, e.Y + .22f), new(e.X + .40f, e.Y + .23f), new(e.X + .95f, e.Y + .24f)],
            "long" => [new(e.X + .16f, e.Y - .01f), new(e.X + .50f, e.Y + .03f), new(e.X + 1.0f, e.Y + .08f)], "line" => [new(e.X + .20f, e.Y), new(e.X + .70f, e.Y - .01f), new(e.X + 1.5f, e.Y - .03f)],
            "curl" => [new(e.X + .14f, e.Y - .01f), new(e.X + .36f, e.Y + .03f), new(e.X + .54f, e.Y + .16f)], _ => [new(e.X + .14f, e.Y - .01f), new(e.X + .36f, e.Y + .06f), new(e.X + .62f, e.Y + .18f)]
        };
        line.AddRange(tail); sharp.AddRange(tail.Select(_ => false)); Pen(ink, [.. line], [.. sharp], pen * .74f, .01f, last ? .34f : .16f, 5, 1.1f); foreach (var (p, k) in extra) Pen(ink, p, null, pen * k * .7f, .25f, .5f, 3); return e;
    }
    static string Plain(string s) { s = s.Replace("ł", "l").Replace("Ł", "L").Replace("ø", "o").Replace("Ø", "O").Replace("đ", "d").Replace("Đ", "D"); return new string([.. s.Normalize(NormalizationForm.FormD).Where(c => CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark)]); }
    static int Stable(string s) { int h = 17; foreach (char c in s ?? "") h = unchecked(h * 31 + c); return h; }

    /// <summary>A pen stroke through the points: fuller going down and round turns, hair thin when it flies, tapered at both ends.</summary>
    static void Pen(SKPath ink, SKPoint[] p, bool[] sharp, float w, float start = .12f, float finish = .26f, int soft = 90, float press = 1)
    {
        var c = Curve(p, sharp, soft); int n = c.Length; if (n < 3) return; var d = new float[n]; for (int i = 1; i < n; i++) d[i] = d[i - 1] + SKPoint.Distance(c[i], c[i - 1]); float all = Math.Max(1e-4f, d[^1]); var r = new float[n]; int g = soft < 20 ? 3 : 9;
        for (int i = 0; i < n; i++)
        {
            var a = c[Math.Max(0, i - g)]; var b = c[Math.Min(n - 1, i + g)]; var m = c[i]; float dx = b.X - a.X, dy = b.Y - a.Y, l = Math.Max(1e-5f, MathF.Sqrt(dx * dx + dy * dy)), u = d[i] / all; float t1 = MathF.Atan2(m.Y - a.Y, m.X - a.X), t2 = MathF.Atan2(b.Y - m.Y, b.X - m.X), turn = Math.Abs(MathF.IEEERemainder(t2 - t1, 2 * MathF.PI));
            float v = (.34f + .46f * Math.Max(0, -dy / l) + .52f * Math.Min(1, turn / .55f) + .10f * MathF.Sin(u * 9 + 1)) * press; if (u < start) v *= .08f + .92f * MathF.Pow(u / start, .8f); if (u > 1 - finish) v *= .03f + .97f * MathF.Pow((1 - u) / finish, .9f); r[i] = v * w / 2;
        }
        for (int k = 0; k < (soft < 20 ? 5 : 40); k++) { var o = (float[])r.Clone(); for (int i = 1; i < n - 1; i++) r[i] = (o[i - 1] + 2 * o[i] + o[i + 1]) / 4; }
        var A = new SKPoint[n]; var B = new SKPoint[n]; for (int i = 0; i < n; i++) { var a = c[Math.Max(0, i - 1)]; var b = c[Math.Min(n - 1, i + 1)]; float dx = b.X - a.X, dy = b.Y - a.Y, l = Math.Max(1e-6f, MathF.Sqrt(dx * dx + dy * dy)); float nx = -dy / l * r[i], ny = dx / l * r[i]; A[i] = new(c[i].X + nx, c[i].Y + ny); B[i] = new(c[i].X - nx, c[i].Y - ny); }
        ink.MoveTo(A[0]); for (int i = 1; i < n; i++) ink.LineTo(A[i]); for (int i = n - 1; i >= 0; i--) ink.LineTo(B[i]); ink.Close(); for (int i = 1; i < n - 1; i++) { var a = c[i - 1]; var b = c[i + 1]; var m = c[i]; if ((m.X - a.X) * (b.X - m.X) + (m.Y - a.Y) * (b.Y - m.Y) <= .3f * SKPoint.Distance(a, m) * SKPoint.Distance(m, b)) ink.AddCircle(m.X, m.Y, r[i], SKPathDirection.CounterClockwise); }
    }
    static SKPoint[] Curve(SKPoint[] p, bool[] sharp, int soft)
    {
        var q = new List<SKPoint> { new(2 * p[0].X - p[1].X, 2 * p[0].Y - p[1].Y) }; q.AddRange(p); q.Add(new(2 * p[^1].X - p[^2].X, 2 * p[^1].Y - p[^2].Y)); var o1 = new List<SKPoint>(); var pin = new HashSet<int>(); float step = soft < 20 ? .004f : .012f;
        for (int i = 1; i < q.Count - 2; i++)
        {
            var t = new float[4]; for (int k = 1; k < 4; k++) t[k] = t[k - 1] + MathF.Max(1e-3f, MathF.Sqrt(SKPoint.Distance(q[i + k - 2], q[i + k - 1]))); if (sharp != null && sharp[i - 1]) pin.Add(o1.Count); int m = Math.Max(2, (int)(SKPoint.Distance(q[i], q[i + 1]) * 1.05f / step));
            for (int j = 0; j < m; j++) { float u = t[1] + (t[2] - t[1]) * j / m; SKPoint M(SKPoint a, SKPoint b, float ta, float tb) => new(((tb - u) * a.X + (u - ta) * b.X) / (tb - ta), ((tb - u) * a.Y + (u - ta) * b.Y) / (tb - ta)); var a1 = M(q[i - 1], q[i], t[0], t[1]); var a2 = M(q[i], q[i + 1], t[1], t[2]); var a3 = M(q[i + 1], q[i + 2], t[2], t[3]); o1.Add(M(M(a1, a2, t[0], t[2]), M(a2, a3, t[1], t[3]), t[1], t[2])); }
        }
        o1.Add(p[^1]); var r = o1.ToArray(); int n = r.Length; for (int k = 0; k < soft; k++) { var o = (SKPoint[])r.Clone(); for (int i = 1; i < n - 1; i++) if (!pin.Contains(i)) r[i] = new((o[i - 1].X + 2 * o[i].X + o[i + 1].X) / 4, (o[i - 1].Y + 2 * o[i].Y + o[i + 1].Y) / 4); } return r;
    }
    /// <summary>The signature as a sharp, see-through picture cut to the ink.</summary>
    public static byte[] Png(string name, int look, string color, int size = 1800)
    {
        using var p = Write(name, look); var b = p.TightBounds; if (b.Width < 1) return null; float k = Math.Min(size / b.Width, size * .6f / b.Height); using var s = SKSurface.Create(new SKImageInfo((int)(b.Width * k) + 9, (int)(b.Height * k) + 9)); s.Canvas.Clear(SKColors.Transparent); s.Canvas.Translate(4, 4); s.Canvas.Scale(k); using var paint = new SKPaint { IsAntialias = true, Color = SKColor.Parse(color) }; s.Canvas.DrawPath(p, paint); using var i = s.Snapshot(); using var d = i.Encode(SKEncodedImageFormat.Png, 100); return d.ToArray();
    }
}
