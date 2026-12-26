using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using SkiaSharp;
namespace Panda.Core;

/// <summary>Writes a name the way a signature artist does: big looping initials drawn as pen strokes, a tiny quick scribble, and sweeps that grow out of the strokes. No font is used.</summary>
public static partial class Signature
{
    record Stroke(bool Out, bool Full, SKPoint[] P, bool[] Sharp);
    record Cap(SKPoint Join, List<Stroke> S);
    record Letter(float Next, List<(SKPoint[] P, bool[] Sharp)> S);
    /// <summary>One way to sign, in initials' units. Drop and Tuck place the next word, Climb tilts the whole line, Stretch widens the loops, Alt picks the other shape of some initials.</summary>
    record Look(float One, float Two, float Small, float Lean, float Stretch, float Drop, float Tuck, float Climb, string Sweep, string End, float Pen, bool Alt, float Bold = 1);
    static readonly Look[] Looks =
    [
        new(1.00f, 1.00f, .068f, .00f, 1.00f, .00f, .10f, 0, "", "over", 1.00f, false),
        new(1.02f, 1.00f, .068f, .00f, 1.04f, .06f, .02f, 0, "under", "long", 1.05f, false),
        new(1.00f, .96f, .070f, .00f, 1.00f, .35f, .62f, 0, "", "rise", 1.00f, true),
        new(1.00f, 1.00f, .070f, .00f, 1.00f, .02f, .04f, 0, "return", "rise", 1.08f, false),
        new(1.00f, 1.00f, .066f, .00f, 1.00f, -.02f, .04f, .13f, "embrace", "rise", 1.00f, true),
        new(.92f, .94f, .072f, .04f, 1.12f, .00f, -.08f, 0, "", "line", 1.10f, false),
        new(1.10f, 1.08f, .072f, -.04f, .90f, .00f, .00f, 0, "", "curl", 1.05f, false),
        new(1.00f, 1.00f, .072f, .00f, 1.00f, .00f, .04f, 0, "rule", "curl", 1.10f, true),
        new(.92f, .96f, .074f, .08f, 1.06f, .14f, .06f, 0, "return", "line", 1.45f, true),
        new(1.04f, 1.02f, .088f, .03f, 1.08f, .00f, .02f, .03f, "", "halo", 1.00f, false, 1.15f),
        new(1.00f, .98f, .092f, .06f, 1.12f, .12f, .10f, .05f, "return", "line", 1.00f, true, 1.15f),
        new(1.06f, 1.00f, .084f, .00f, 1.18f, .00f, .00f, 0, "under", "halo", 1.05f, false, 1.15f),
        new(.98f, .96f, .096f, .08f, 1.04f, .40f, .55f, .06f, "", "long", 1.00f, false, 1.15f),
        new(1.02f, 1.00f, .086f, .04f, 1.14f, .04f, .02f, .09f, "embrace", "curl", 1.00f, false, 1.10f),
        new(.96f, .96f, .100f, .10f, 1.10f, .00f, .02f, .05f, "mark", "rise", 1.05f, true, 1.20f),
        new(1.08f, .92f, .090f, .02f, 1.20f, .16f, .16f, 0, "embrace", "line", 1.05f, true, 1.10f),
        new(1.00f, 1.04f, .094f, .07f, .98f, .28f, .42f, .07f, "return", "rise", 1.00f, false, 1.15f),
        new(1.10f, 1.06f, .080f, .05f, 1.06f, .00f, .06f, .10f, "under", "rise", 1.00f, true, 1.10f),
        new(.94f, .96f, .098f, .12f, 1.16f, .08f, .04f, 0, "rule", "halo", 1.05f, false, 1.15f),
        new(1.04f, .98f, .090f, .09f, 1.08f, .46f, .62f, .10f, "embrace", "long", 1.00f, false, 1.10f),
    ];
    /// <summary>Ways to sign, as many for an English name as for an Arabic one.</summary>
    public const int Count = 20;
    /// <summary>How thick the pen is.</summary>
    public const float Thin = .72f, Medium = 1.12f, Bold = 1.75f;

    static IEnumerable<string[]> Lines(string f) => new StreamReader(typeof(Signature).Assembly.GetManifestResourceStream("sig." + f)).ReadToEnd().Split('\n').Select(x => x.Trim()).Where(x => x != "" && x[0] != '#').Select(x => x.Split('|'));
    static readonly Lazy<Dictionary<string, Cap>> Caps = new(() => Lines("capitals.txt").ToDictionary(p => p[0], p => new Cap(Pt(p[1]), [.. p.Skip(2).Select(s => { var c = s.Trim('>', ']').Split(' '); return new Stroke(s.EndsWith('>'), s.EndsWith(']'), [.. c.Select(Pt)], [.. c.Select(x => x.EndsWith('!'))]); })])));
    static readonly Lazy<Dictionary<string, Letter>> Small = new(() => Lines("scribble.txt").ToDictionary(p => p[0].Split(' ')[0], p => new Letter(F(p[0].Split(' ')[1]), [.. p.Skip(1).Select(s => { var c = s.Split(' '); return (c.Select(Pt).ToArray(), c.Select(x => x.EndsWith('!')).ToArray()); })])));
    /// <summary>Pairs of initials joined in one stroke: points left out of each, and whether the second initial is written first.</summary>
    static readonly Dictionary<string, (int From, int To, bool Second)> Pairs = new() { ["KB"] = (4, 2, true), ["YP"] = (3, 2, true), ["OE"] = (1, 1, false) };
    static SKPoint Pt(string s) { var q = s.TrimEnd('!').Split(','); return new(F(q[0]), F(q[1])); }
    static float F(string s) => float.Parse(s, CultureInfo.InvariantCulture);

    /// <summary>The finished ink as one filled shape, 100 units per initial, top left at 0,0.</summary>
    public static SKPath Write(string name, int look, float weight = Medium)
    {
        if (IsArabic(name)) return Arabic(name, (look % Count + Count) % Count, weight);
        var L = Looks[Math.Clamp(look, 0, Looks.Length - 1)]; var ink = new SKPath { FillType = SKPathFillType.Winding }; var words = Regex.Split(Plain(name ?? ""), @"[^\p{L}\p{N}]+").Where(w => w != "").ToArray(); if (words.Length == 0) return ink;
        if (words.Length > 3) words = [words[0], words[1][..1], words[^1]]; float x = 0, y = 0, pen = .042f * L.Pen * weight, x0 = 0; SKPoint end = default; var sweeps = new List<(Stroke K, SKPoint[] P, float S)>(); var rnd = new Random(Stable(name) + look); (Stroke K, SKPoint[] P, string Pair) held = default;
        for (int i = 0; i < words.Length; i++)
        {
            var w = words[i]; float s = i == 0 ? L.One : L.Two, many = words.Length == 3 ? .5f : 1; if (words.Length == 3 && i == 1) s *= .82f; char c = char.ToUpperInvariant(w[0]); string rest = w[1..].ToLowerInvariant(); bool last = i == words.Length - 1;
            if (L.Alt && Caps.Value.TryGetValue(c + "2", out var cap) || Caps.Value.TryGetValue(c.ToString(), out cap))
            {
                // the initial tucks in as close as the band where the small letters run allows
                float j = cap.Join.Y, low = cap.S.Min(k => Band(k.P, j)); if (i > 0) { x += (-low * L.Stretch - L.Tuck * many) * s + .10f; y -= L.Drop * many; } else x0 = low * s;
                foreach (var k in cap.S)
                {
                    var q = k.P.Select(z => new SKPoint(x + (z.X * L.Stretch + (z.Y - j) * L.Lean) * s, y + (z.Y - j) * s)).ToArray();
                    // some pairs of initials are written in one stroke: the first waits until the second is placed
                    var draw = k; string next = last ? "" : $"{c}{char.ToUpperInvariant(words[i + 1][0])}"; if (Pairs.ContainsKey(next) && !(L.Alt && Caps.Value.ContainsKey(next[..1] + "2")) && !(L.Alt && Caps.Value.ContainsKey(next[1..] + "2")) && k == cap.S.MaxBy(z => z.P.Length)) { held = (k, q, next); continue; }
                    if (held.Pair != null && k == cap.S.MaxBy(z => z.P.Length)) { var (from, to, second) = Pairs[held.Pair]; var (A, SA, B, SB) = (held.P, held.K.Sharp, q, k.Sharp); q = second ? [.. B[..^to], .. A[from..]] : [.. A[..^from], .. B[to..]]; draw = new(second && held.K.Out, false, q, second ? [.. SB[..^to], .. SA[from..]] : [.. SA[..^from], .. SB[to..]]); held = default; }
                    if (draw.Out && L.Sweep is "under" or "return" or "embrace" && (last || L.Sweep != "return")) sweeps.Add((draw, q, s)); else Pen(ink, q, draw.Sharp, pen * s, .24f, draw.Full ? .02f : draw.Out ? .55f : .32f);
                }
                x += cap.Join.X * s * L.Stretch; end = new(x, y); if (rest != "") { end = Scribble(ink, rest, L, x, y, pen, last, rnd); x = end.X; }
            }
            else { x += .1f; end = Scribble(ink, w.ToLowerInvariant(), L, x, y, pen, last, rnd); x = end.X; }
            if (!last) x += .04f;
        }
        Sweeps(ink, L, sweeps, x0, end.X, y, pen);
        if (L.Climb != 0) ink.Transform(SKMatrix.CreateRotation(L.Climb)); return Settle(ink);
    }
    static SKPath Settle(SKPath ink) { ink.Transform(SKMatrix.CreateScale(100, -100)); var r = ink.TightBounds; ink.Transform(SKMatrix.CreateTranslation(-r.Left, -r.Top)); return ink; }
    /// <summary>How far left a stroke reaches at the height of the small letters.</summary>
    static float Band(SKPoint[] p, float y) { var c = Spline(p); return c.Where(q => q.Y - y is > -.04f and < .16f).Select(q => q.X).DefaultIfEmpty(9).Min(); }

    static void Sweeps(SKPath ink, Look L, List<(Stroke K, SKPoint[] P, float S)> sweeps, float x0, float e, float y, float pen)
    {
        float wide = Math.Max(1.4f, e - x0); void Free(float w, float a, float b, params SKPoint[] p) => Pen(ink, p, null, pen * w, a, b);
        if (sweeps.Count > 0)
        {
            int one = L.Sweep == "embrace" ? sweeps.Count - 1 : 0; var (k, q, s) = sweeps[one]; foreach (var o in sweeps.Where((_, n) => n != one)) Pen(ink, o.P, o.K.Sharp, pen * o.S, .16f, .5f); var a = q[^1]; float far = Math.Max(a.X + 1.0f, e + .75f), b = Math.Min(a.Y, y - .30f) - (L.Sweep == "embrace" && a.X - q[^2].X < .2f ? .24f : .06f), d = far - a.X;
            SKPoint[] more = L.Sweep switch
            {
                "under" => [new(a.X + d * .45f, b + .05f), new(a.X + d * .80f, b + .22f), new(far, b + .42f)],
                "return" => [new(a.X + d * .10f, b), new(a.X + d * .28f, b - .02f), new(a.X + d * .60f, b + .06f), new(far - .12f, b + .20f), new(far, b + .28f), new(far - .16f, b + .33f), new(far - .70f, b + .34f), new(Math.Max(x0 + .2f, a.X - .5f), b + .32f)],
                _ => [new(a.X + d * .16f, b + .00f), new(a.X + d * .46f, b + .06f), new(a.X + d * .78f, b + .28f), new(far - .02f, b + .54f), new(far, b + .68f), new(far - .18f, b + .71f), new(far - .70f, b + .56f), new(x0 + wide * .55f, b + .20f), new(x0 + wide * .20f, b + .00f), new(x0 - .16f, b - .02f), new(x0 - .46f, b + .13f), new(x0 - .54f, b + .36f), new(x0 - .40f, b + .53f), new(x0 - .12f, b + .52f)]
            };
            bool flat = a.X - q[^2].X > .2f; int keep = q.Length - (flat ? 1 : 0); if (flat && L.Sweep == "return") more = more[2..]; if (L.Sweep == "embrace" && one > 0 && sweeps[0].P is var f && Math.Abs(f[0].X - x0) < .45f && f[0].Y < f[3].Y) more = [.. more[..^6], new(x0 + wide * .42f, b + .14f), new(x0 + wide * .20f, b + .02f), new(f[1].X + .34f, b - .02f), new(f[1].X + .05f, b + .12f), new(f[1].X - .04f, f[1].Y), f[2], f[3]]; Pen(ink, [.. q[..keep], .. more], [.. k.Sharp[..keep], .. more.Select(_ => false)], pen * s, .10f, .34f, false, .09f);
        }
        else if (L.Sweep == "under") Free(1f, .14f, .45f, new(x0 + wide * .06f, y - .06f), new(x0 + wide * .28f, y - .26f), new(x0 + wide * .58f, y - .37f), new(e + .10f, y - .30f), new(e + .58f, y - .02f));
        else if (L.Sweep == "return") Free(1f, .10f, .45f, new(x0 + wide * .12f, y - .12f), new(x0 + wide * .34f, y - .33f), new(x0 + wide * .62f, y - .40f), new(e + .20f, y - .30f), new(e + .58f, y - .17f), new(e + .68f, y - .10f), new(e + .50f, y - .06f), new(e - .20f, y - .07f), new(x0 + wide * .40f, y - .10f));
        else if (L.Sweep == "embrace") Free(1f, .12f, .28f, new(x0 + wide * .60f, y - .36f), new(x0 + wide * .85f, y - .34f), new(e + .36f, y - .06f), new(e + .72f, y + .28f), new(e + .74f, y + .40f), new(e + .56f, y + .43f), new(e + .10f, y + .28f), new(x0 + wide * .48f, y - .16f), new(x0 + wide * .20f, y - .36f), new(x0 - .16f, y - .38f), new(x0 - .44f, y - .22f), new(x0 - .48f, y + .00f), new(x0 - .30f, y + .12f), new(x0 + .02f, y + .06f));
        else if (L.Sweep == "mark")
        {   // a quick line under the name that ends in two dots
            float far = e + .30f, u = y - .20f; Pen(ink, [new(x0 - .30f, u - .13f), new(x0 + wide * .30f, u - .09f), new(far, u + .02f)], null, pen * 1.5f, .04f, .45f); foreach (float d in new[] { .10f, .20f }) ink.AddCircle(far + d, u + .035f, pen * .46f, SKPathDirection.Clockwise);
        }
        else if (L.Sweep == "rule") Free(1.1f, .06f, .70f, new(x0 + wide * .32f, y - .17f), new(x0 + wide * .55f, y - .165f), new(e + .1f, y - .15f), new(e + .6f, y - .14f));
    }

    static string Plain(string s) { s = s.Replace("ł", "l").Replace("Ł", "L").Replace("ø", "o").Replace("Ø", "O").Replace("đ", "d").Replace("Đ", "D"); return new string([.. s.Normalize(NormalizationForm.FormD).Where(c => CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark)]); }
    static int Stable(string s) { int h = 17; foreach (char c in s ?? "") h = unchecked(h * 31 + c); return h; }

    /// <summary>The rest of a word as one quick zigzag that runs into its tail. Returns where the pen left the letters.</summary>
    static SKPoint Scribble(SKPath ink, string w, Look L, float x, float y, float pen, bool last, Random rnd)
    {
        var line = new List<SKPoint>(); var sharp = new List<bool>(); float at = x, h = L.Small; int n = w.Length; float N() => (float)(rnd.NextDouble() - .5); var extra = new List<(SKPoint[] P, float W, bool Dot)>();
        for (int i = 0; i < n; i++)
        {
            if (!(L.Alt || rnd.Next(3) == 0) || !Small.Value.TryGetValue(w[i] + "2", out var a)) if (!Small.Value.TryGetValue(w[i].ToString(), out a)) continue; float u = n < 3 ? 0 : i / (float)(n - 1), t = h * (1.10f - .22f * u) * (1 + N() * .20f), wide = h * (1.12f + .10f * u) * (1 + N() * .12f), tall = 1 + N() * .22f, up = h * N() * .14f;
            SKPoint M(SKPoint q, float jig) { bool far = q.Y is > 1.4f or < -.6f; return new(at + (far && q.Y < 0 ? .5f + (q.X - .5f) * tall : q.X) * wide + L.Lean * q.Y * t + N() * h * jig, y + up + q.Y * t * (far ? tall : 1) + N() * h * jig); }
            var (P, S) = a.S[0]; for (int j = 0; j < P.Length; j++) { line.Add(M(P[j], P[j].Y is > 1.4f or < -.6f ? 0 : .08f)); sharp.Add(S[j]); }
            foreach (var (q, _) in a.S.Skip(1)) { if (w[i] == 't' && w.IndexOf('t') != i) continue; bool dot = q.Length == 2 && w[i] != 'x'; extra.Add(([.. q.Select(z => M(z, .05f))], dot ? 1f : w[i] == 't' ? .50f : .6f, dot)); } at += a.Next * wide;
        }
        if (line.Count == 0) return new(x, y); var e = line[^1]; bool hang = w[^1] is 'g' or 'y' or 'j' or 'z' or 'f'; SKPoint O(float a, float b) => new(e.X + a, e.Y + b);
        SKPoint[] tail = !last ? [O(.05f, .012f), O(.16f, .005f), O(.32f, .01f)] : hang && L.End != "over" ? [O(.16f, .09f), O(.32f, .13f), O(.44f, .11f)] : L.End switch
        {
            "over" => [O(.06f, .05f), O(.10f, -.06f), O(.04f, -.21f), O(-.08f, -.26f), O(-.16f, -.21f), O(-.04f, -.12f), O(.22f, -.02f), O(.47f, .09f), O(.58f, .19f), O(.47f, .28f), O(.17f, .32f), O(-.16f, .28f), O(-.34f, .19f), O(-.22f, .15f), O(.08f, .15f), O(.42f, .165f), O(.76f, .155f)],
            "long" => [O(.05f, .02f), O(.13f, -.015f), O(.28f, -.015f), O(.52f, .02f), O(.82f, .05f)],
            "line" => [O(.05f, .025f), O(.14f, .00f), O(.40f, -.005f), O(.80f, -.02f), O(1.35f, -.05f)],
            "halo" => [O(.08f, .03f), O(.24f, .00f), O(.60f, .10f), O(.92f, .36f), O(.92f, .68f), O(.62f, .82f), O(.24f, .70f), O(.12f, .50f), O(.30f, .42f)],
            "curl" => [O(.06f, .03f), O(.16f, .00f), O(.30f, -.01f), O(.46f, .03f), O(.62f, .14f)],
            _ => [O(.05f, .03f), O(.13f, .00f), O(.24f, .00f), O(.42f, .06f), O(.62f, .14f)]
        };
        line.AddRange(tail); sharp.AddRange(tail.Select(_ => false)); Pen(ink, [.. line], [.. sharp], pen * .70f * L.Bold, .01f, last ? .34f : .18f, true, .055f, y, h); foreach (var (p, k, dot) in extra) Pen(ink, p, null, pen * k * L.Bold * (dot && L.Bold > 1 ? .8f : 1), dot ? .3f : .35f, dot ? .3f : .5f, true); return e;
    }

    /// <summary>A pen stroke through the points: hair thin where the hand flies, swelling in the turns, tapered at both ends.</summary>
    static void Pen(SKPath ink, SKPoint[] p, bool[] sharp, float w, float start = .16f, float finish = .32f, bool small = false, float soft = .055f, float baseline = 0, float high = 0)
    {
        float step = small ? .003f : .010f; var c = Curve(p, sharp, step, small ? .0035f : soft, out var pins); int n = c.Length; if (n < 4) return; var r = new float[n]; int g = small ? 4 : 5; float[] body = high > 0 ? [.. c.Select(q => q.Y < baseline - high * .8f ? .30f : q.Y > baseline + high * 1.6f ? .72f : 1f)] : null; if (body != null) Blur(body, 8);
        for (int i = 0; i < n; i++)
        {
            var a = c[Math.Max(0, i - g)]; var b = c[Math.Min(n - 1, i + g)]; var m = c[i]; float dx = b.X - a.X, dy = b.Y - a.Y, l = Math.Max(1e-5f, MathF.Sqrt(dx * dx + dy * dy)), bend = Math.Abs(MathF.IEEERemainder(MathF.Atan2(b.Y - m.Y, b.X - m.X) - MathF.Atan2(m.Y - a.Y, m.X - a.X), 2 * MathF.PI)) / (g * step), u = i / (float)(n - 1);
            r[i] = small ? .30f + (body?[i] ?? 1) * .62f * MathF.Pow(Math.Max(0, -dy / l), .8f) + .34f * Math.Max(0, 1 - Math.Abs(dy) / l) : .38f + .12f * Math.Max(0, -dy / l) + .56f * MathF.Min(1, MathF.Pow(bend * .15f, 1.15f)) + .05f * MathF.Sin(u * 7 + 1);
        }
        foreach (int k in pins) r[Math.Min(n - 1, k)] = small ? .55f : .7f; Blur(r, (int)((small ? .006f : .085f) / step));
        for (int i = 0; i < n; i++) { float u = i / (float)(n - 1), v = r[i]; if (u < start) v *= .10f + .90f * MathF.Sin(u / start * MathF.PI / 2); if (u > 1 - finish) v *= .05f + .95f * MathF.Sin((1 - u) / finish * MathF.PI / 2); r[i] = v * w / 2; }
        var A = new SKPoint[n]; var B = new SKPoint[n]; for (int i = 0; i < n; i++) { var a = c[Math.Max(0, i - 1)]; var b = c[Math.Min(n - 1, i + 1)]; float dx = b.X - a.X, dy = b.Y - a.Y, l = Math.Max(1e-6f, MathF.Sqrt(dx * dx + dy * dy)); float nx = -dy / l * r[i], ny = dx / l * r[i]; A[i] = new(c[i].X + nx, c[i].Y + ny); B[i] = new(c[i].X - nx, c[i].Y - ny); }
        ink.MoveTo(B[0]); for (int i = 1; i < n; i++) ink.LineTo(B[i]); for (int i = n - 1; i >= 0; i--) ink.LineTo(A[i]); ink.Close(); foreach (int k in pins.Append(0).Append(n - 1)) if (k < n) ink.AddCircle(c[k].X, c[k].Y, r[k], SKPathDirection.Clockwise);
    }
    static void Blur(float[] v, int k) { if (k < 1) return; int n = v.Length; for (int pass = 0; pass < 3; pass++) { var o = (float[])v.Clone(); for (int i = 0; i < n; i++) { float t = 0; int c = 0; for (int j = Math.Max(0, i - k); j <= Math.Min(n - 1, i + k); j++) { t += o[j]; c++; } v[i] = t / c; } } }

    /// <summary>One even curve through the points. Its bend changes gradually, as a hand moves, and only breaks at the sharp turns.</summary>
    static SKPoint[] Curve(SKPoint[] p, bool[] sharp, float step, float soft, out List<int> pins)
    {
        var all = new List<SKPoint>(); pins = []; int from = 0;
        for (int to = 1; to < p.Length; to++)
        {
            if (to < p.Length - 1 && !(sharp != null && sharp[to])) continue; var part = Even(Spline(p[from..(to + 1)]), step); Smooth(part, (int)(soft * soft / (step * step) * 2)); if (all.Count > 0) { pins.Add(all.Count - 1); all.AddRange(part.Skip(1)); } else all.AddRange(part); from = to;
        }
        return [.. all];
    }
    static void Smooth(SKPoint[] r, int times) { int n = r.Length; for (int k = 0; k < times; k++) { var was = r[0]; for (int i = 1; i < n - 1; i++) { var now = r[i]; r[i] = new((was.X + 2 * now.X + r[i + 1].X) / 4, (was.Y + 2 * now.Y + r[i + 1].Y) / 4); was = now; } } }
    static List<SKPoint> Spline(SKPoint[] p)
    {
        int n = p.Length; if (n == 2) return [p[0], p[1]]; var t = new double[n]; for (int i = 1; i < n; i++) t[i] = t[i - 1] + Math.Pow(Math.Max(1e-4, SKPoint.Distance(p[i], p[i - 1])), .7);
        double[] Second(Func<SKPoint, double> f) { var m = new double[n]; var u = new double[n]; for (int i = 1; i < n - 1; i++) { double q = (t[i] - t[i - 1]) / (t[i + 1] - t[i - 1]), z = q * m[i - 1] + 2; m[i] = (q - 1) / z; double d = (f(p[i + 1]) - f(p[i])) / (t[i + 1] - t[i]) - (f(p[i]) - f(p[i - 1])) / (t[i] - t[i - 1]); u[i] = (6 * d / (t[i + 1] - t[i - 1]) - q * u[i - 1]) / z; } for (int i = n - 2; i >= 0; i--) m[i] = m[i] * m[i + 1] + u[i]; return m; }
        var X = Second(q => q.X); var Y = Second(q => q.Y); var r = new List<SKPoint>();
        for (int i = 0; i < n - 1; i++) { double h = t[i + 1] - t[i]; for (int j = 0; j < 40; j++) { double b = j / 40.0, a = 1 - b, k = (a * a * a - a) * h * h / 6, l = (b * b * b - b) * h * h / 6; r.Add(new((float)(a * p[i].X + b * p[i + 1].X + k * X[i] + l * X[i + 1]), (float)(a * p[i].Y + b * p[i + 1].Y + k * Y[i] + l * Y[i + 1]))); } }
        r.Add(p[^1]); return r;
    }
    /// <summary>The same curve with points at even distances.</summary>
    static SKPoint[] Even(List<SKPoint> q, float step)
    {
        float all = 0; for (int i = 1; i < q.Count; i++) all += SKPoint.Distance(q[i], q[i - 1]); int n = Math.Max(3, (int)Math.Round(all / step) + 1); var r = new SKPoint[n]; r[0] = q[0]; r[^1] = q[^1]; float gap = all / (n - 1), walked = 0; int k = 1;
        for (int i = 1; i < q.Count && k < n - 1; i++) { float l = SKPoint.Distance(q[i], q[i - 1]); while (k < n - 1 && walked + l >= k * gap) { float z = l > 0 ? (k * gap - walked) / l : 0; r[k++] = new(q[i - 1].X + (q[i].X - q[i - 1].X) * z, q[i - 1].Y + (q[i].Y - q[i - 1].Y) * z); } walked += l; }
        while (k < n - 1) r[k++] = q[^1]; return r;
    }

    /// <summary>The signature as a sharp, see-through picture cut to the ink.</summary>
    public static byte[] Png(string name, int look, string color, int size = 1800, float weight = Medium)
    {
        using var p = Write(name, look, weight); var b = p.TightBounds; if (b.Width < 1) return null; float k = Math.Min(size / b.Width, size * .6f / b.Height); using var s = SKSurface.Create(new SKImageInfo((int)(b.Width * k) + 9, (int)(b.Height * k) + 9)); s.Canvas.Clear(SKColors.Transparent); s.Canvas.Translate(4, 4); s.Canvas.Scale(k); using var paint = new SKPaint { IsAntialias = true, Color = SKColor.Parse(color) }; s.Canvas.DrawPath(p, paint); using var i = s.Snapshot(); using var d = i.Encode(SKEncodedImageFormat.Png, 100); return d.ToArray();
    }
}
