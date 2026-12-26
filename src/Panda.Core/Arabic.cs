using SkiaSharp;
namespace Panda.Core;

/// <summary>Arabic names signed with the same pen: every letter in its start, middle, end and lone form, written in one flow, with dots as quick dashes and long sweeps around the name.</summary>
public static partial class Signature
{
    /// <summary>One way to sign. Tall stretches alif and lam, Lean slants them, Up lifts each next word, Climb tilts the line, Long draws out the last join.</summary>
    record Hand(float Tall, float Lean, float Up, float Over, float Climb, float Long, string Sweep, float Pen);
    static readonly Hand[] Hands =
    [
        new(1.25f, .12f, .55f, 1.5f, .10f, 1.0f, "oval", 1.15f),
        new(1.55f, .20f, .45f, 1.4f, .08f, 1.6f, "blade", 1.40f),
        new(1.20f, .12f, 1.3f, 2.9f, .12f, .6f, "lines", 1.30f),
        new(1.65f, .08f, .60f, 1.6f, .00f, .8f, "bow", 1.15f),
        new(1.30f, .24f, .40f, 1.4f, .16f, 2.4f, "slash", 1.25f),
        new(1.40f, .04f, 1.7f, 3.4f, .05f, .5f, "ring", 1.20f),
        new(1.20f, .14f, .70f, 1.8f, .10f, 1.2f, "under", 1.70f),
        new(1.60f, .22f, .50f, 1.5f, .10f, 1.0f, "hook", 1.10f),
        new(1.30f, .10f, 1.1f, 2.6f, .00f, 1.6f, "ribbon", 1.25f),
    ];
    record Sign(float Wide, SKPoint[] P, bool[] Sharp, SKPoint[][] More);
    static readonly Lazy<Dictionary<string, Sign>> Letters = new(() => Lines("arabic.txt").ToDictionary(p => string.Join(' ', p[0].Split(' ')[..2]), p => { var m = p[1].Split(' '); return new Sign(F(p[0].Split(' ')[2]), [.. m.Select(Pt)], [.. m.Select(s => s.EndsWith('!'))], [.. p.Skip(2).Select(s => s.Split(' ').Select(Pt).ToArray())]); }));
    /// <summary>Letter, its shape at the start and middle, its shape at the end, and its dots: above when positive, below when negative.</summary>
    static readonly Dictionary<char, (string In, string End, int Dots)> Alphabet = new()
    {
        ['ا'] = (null, "alif", 0), ['أ'] = (null, "alif", 9), ['إ'] = (null, "alif", -9), ['آ'] = (null, "alif", 8), ['ٱ'] = (null, "alif", 0), ['ب'] = ("tooth", "beh", -1), ['پ'] = ("tooth", "beh", -3), ['ت'] = ("tooth", "beh", 2), ['ث'] = ("tooth", "beh", 3), ['ٹ'] = ("tooth", "beh", 9), ['ن'] = ("tooth", "noon", 1), ['ں'] = ("tooth", "noon", 0), ['ي'] = ("tooth", "yeh", -2), ['ی'] = ("tooth", "yeh", -2), ['ى'] = ("tooth", "yeh", 0), ['ے'] = ("tooth", "yeh", 0), ['ئ'] = ("tooth", "yeh", 9),
        ['ج'] = ("hah", "hah", -1), ['چ'] = ("hah", "hah", -3), ['ح'] = ("hah", "hah", 0), ['خ'] = ("hah", "hah", 1), ['د'] = (null, "dal", 0), ['ذ'] = (null, "dal", 1), ['ڈ'] = (null, "dal", 9), ['ر'] = (null, "reh", 0), ['ز'] = (null, "reh", 1), ['ژ'] = (null, "reh", 3), ['ڑ'] = (null, "reh", 9), ['س'] = ("seen", "seen", 0), ['ش'] = ("seen", "seen", 3), ['ص'] = ("sad", "sad", 0), ['ض'] = ("sad", "sad", 1), ['ط'] = ("tah", "tah", 0), ['ظ'] = ("tah", "tah", 1), ['ع'] = ("ain", "ain", 0), ['غ'] = ("ain", "ain", 1),
        ['ف'] = ("feh", "feh", 1), ['ڤ'] = ("feh", "feh", 3), ['ق'] = ("feh", "qaf", 2), ['ك'] = ("kaf", "kaf", 0), ['ک'] = ("kaf", "kaf", 0), ['گ'] = ("kaf", "kaf", 0), ['ل'] = ("lam", "lam", 0), ['م'] = ("meem", "meem", 0), ['ه'] = ("heh", "heh", 0), ['ہ'] = ("heh", "heh", 0), ['ھ'] = ("heh", "heh", 0), ['ة'] = (null, "heh", 2), ['و'] = (null, "waw", 0), ['ؤ'] = (null, "waw", 9), ['ء'] = ("", "hamza", 0),
    };
    public static bool IsArabic(string s) => s != null && s.Any(Alphabet.ContainsKey);

    static readonly Lazy<Dictionary<string, string>> Names = new(() => Lines("names.txt").SelectMany(p => p[1].Split(' ').Select(n => (n, p[0]))).ToDictionary(p => p.n, p => p.Item2));
    static readonly (string From, string To)[] Sounds = [("sh", "ش"), ("ch", "تش"), ("kh", "خ"), ("gh", "غ"), ("th", "ث"), ("dh", "ذ"), ("ph", "ف"), ("ng'", "نغ"), ("ck", "ك"), ("ou", "و"), ("oo", "و"), ("ee", "ي"), ("ai", "اي"), ("ay", "اي"), ("aa", "ا"), ("b", "ب"), ("c", "ك"), ("d", "د"), ("f", "ف"), ("g", "ج"), ("h", "ه"), ("j", "ج"), ("k", "ك"), ("l", "ل"), ("m", "م"), ("n", "ن"), ("p", "ب"), ("q", "ق"), ("r", "ر"), ("s", "س"), ("t", "ت"), ("v", "ف"), ("w", "و"), ("x", "كس"), ("y", "ي"), ("z", "ز"), ("a", "ا"), ("e", "ي"), ("i", "ي"), ("o", "و"), ("u", "و")];
    /// <summary>A name in English letters spelled in Arabic: known names as people write them, others by sound.</summary>
    public static string InArabic(string name)
    {
        if (IsArabic(name)) return name; return string.Join(' ', System.Text.RegularExpressions.Regex.Split(Plain(name ?? "").ToLowerInvariant(), @"[^a-z']+").Where(w => w != "").Select(w =>
        {
            if (Names.Value.TryGetValue(w, out var known)) return known; if (w.StartsWith("al") && w.Length > 4 && Names.Value.TryGetValue(w[2..], out known)) return "ال" + known; var r = ""; for (int i = 0; i < w.Length;)
            {
                if (i > 0 && w[i] == w[i - 1] && !"aeiou".Contains(w[i])) { i++; continue; } if (i == 0 && w[0] is 'e' or 'i' && i == 0) { r = "إ"; i = 1; continue; } if (i == 0 && w[0] is 'o' or 'u' && i == 0) { r = "أو"; i = 1; continue; } if (i == w.Length - 1 && i > 1 && w[i] == 'e') break;
                var (from, to) = Sounds.FirstOrDefault(q => string.CompareOrdinal(w, i, q.From, 0, q.From.Length) == 0); if (from == null) { i++; continue; } if (from == "e" && i > 0) to = ""; r += to; i += from.Length;
            }
            return r;
        }).Where(w => w != ""));
    }

    static SKPath Arabic(string name, int look)
    {
        var L = Hands[look]; var ink = new SKPath { FillType = SKPathFillType.Winding }; var words = (name ?? "").Split([' ', '-', '_', '.', '،', ','], StringSplitOptions.RemoveEmptyEntries).Select(w => new string([.. w.Where(Alphabet.ContainsKey)])).Where(w => w != "").ToArray(); if (words.Length == 0) return ink;
        if (words.Length > 3) words = [words[0], words[1], words[^1]]; const float h = .13f; float pen = .040f * L.Pen, x = 0; var lines = new List<(List<SKPoint> P, List<bool> S)>(); var marks = new List<(SKPoint[] P, float W)>(); float left = 0, right = 0; 
        for (int n = 0; n < words.Length; n++)
        {
            var w = words[n]; float y = n * L.Up * h * 1.6f; if (n > 0) x += .5f - L.Over; List<SKPoint> p = null; List<bool> s = null; bool joined = false;
            SKPoint At(float u, float v, float top) { if (v > 2) v = 2 + (v - 2) * top; return new(-(x + u) * h + Math.Max(0, v) * h * L.Lean, y + v * h); }
            for (int i = 0; i < w.Length; i++)
            {
                var a = Alphabet[w[i]]; bool next = i < w.Length - 1 && !string.IsNullOrEmpty(a.In) && w[i + 1] != 'ء'; string form = joined ? next ? "M" : "F" : next ? "I" : "S"; string shape = next ? a.In : a.End; if (!Letters.Value.TryGetValue(shape + " " + form, out var g)) g = Letters.Value[shape + " S"];
                // the first upright of the name stands tallest
                float top = L.Tall * (i == 0 && n == 0 ? 1.28f : 1f); if (!joined) { p = []; s = []; lines.Add((p, s)); }
                for (int k = joined ? 1 : 0; k < g.P.Length; k++) { p.Add(At(g.P[k].X, g.P[k].Y, top)); s.Add(g.Sharp[k]); }
                foreach (var m in g.More) marks.Add(([.. m.Select(q => At(q.X, q.Y, top))], 1f)); Dots(shape, form, g, a.Dots);
                float wide = g.Wide; if (next && i == w.Length - 2 && n == words.Length - 1) { wide += L.Long; p[^1] = At(wide, 0, 1); } x += wide + (next ? 0 : .25f); joined = next;
            }
            void Dots(string shape, string form, Sign g, int dots)
            {
                if (dots == 0) return; bool up = dots > 0; int d = Math.Abs(dots); float cx = shape switch { "beh" => 1.9f, "noon" => 1.25f, "yeh" => 1.6f, "seen" => .75f, "sad" => 1.1f, "tah" => 2.0f, "feh" or "qaf" => .65f, "hah" => form is "F" or "S" ? (up ? .9f : .7f) : 1.0f, "alif" => 0, "ain" => .8f, _ => .5f }, cy = up ? shape switch { "alif" => 3.2f, "feh" or "qaf" => 2.3f, "noon" => .9f, "ain" => form is "S" ? 3.0f : form is "I" ? 2.6f : 1.9f, "reh" => 1.8f, "tah" => 1.8f, "dal" => 2.5f, "hah" => 2.4f, _ => 1.9f } : shape switch { "hah" when form is "F" or "S" => -.75f, "yeh" => -2.6f, "alif" => -1.0f, _ => -.95f };
                void Mark(float w, params (float U, float V)[] q) => marks.Add(([.. q.Select(z => At(cx + z.U, cy + z.V, 1))], w));
                if (d == 1) Mark(1.25f, (-.16f, .12f), (.0f, .02f), (.16f, -.12f)); else if (d == 2) Mark(1.1f, (-.45f, .14f), (0, .02f), (.45f, -.08f)); else if (d == 3) Mark(1.0f, (-.45f, -.10f), (-.05f, .42f), (.05f, .40f), (.45f, -.12f)); else if (d == 8) Mark(.9f, (-.9f, 2.9f * L.Tall), (-.4f, 3.2f * L.Tall), (.1f, 2.9f * L.Tall), (.6f, 3.2f * L.Tall)); else { float o = shape == "alif" && up ? .55f : 0; Mark(.8f, (o - .05f, .30f), (o + .22f, .42f), (o + .32f, .16f), (o - .02f, .06f), (o + .45f, -.14f)); }
            }
        }
        left = lines.SelectMany(l => l.P).Min(q => q.X); right = lines.SelectMany(l => l.P).Max(q => q.X); Flow(ink, L, lines, pen, left, right);
        foreach (var (p, w) in marks) Brush(ink, p, null, pen * w, .12f, .35f);
        if (L.Climb != 0) ink.Transform(SKMatrix.CreateRotation(L.Climb)); return Settle(ink);
    }
    static void Brush(SKPath ink, SKPoint[] p, bool[] sharp, float w, float a, float b) => Pen(ink, p, sharp, w, a, b, true, .012f);

    /// <summary>The strokes of the name with a sweep that grows out of its last letter or runs beneath it.</summary>
    static void Flow(SKPath ink, Hand L, List<(List<SKPoint> P, List<bool> S)> lines, float pen, float l, float r)
    {
        float W = Math.Max(.9f, r - l), top = lines.SelectMany(q => q.P).Max(q => q.Y), low = Math.Min(-.10f, lines.SelectMany(q => q.P).Min(q => q.Y)); var (last, turn) = lines[^1]; var e = last[^1]; if (l > r - W) l = r - W; float c = (l + r) / 2;
        SKPoint O(float x, float y) => new(x, y); void Free(float w, float a, float b, params SKPoint[] q) => Pen(ink, q, null, pen * 1.25f * w, a, b, false, .05f);
        // the last letter runs straight on into the sweep, unless it ends high up
        void On(float w, params SKPoint[] q) { bool high = e.Y > .30f; SKPoint[] from = high ? [] : [.. last.TakeLast(2)]; Pen(ink, [.. from, .. q], null, pen * 1.2f * w, high ? .12f : .02f, .30f, false, .045f); }
        switch (L.Sweep)
        {
            case "oval": On(.95f, O(l - .20f, .02f), O(l - .34f, .34f), O(l - .10f, .74f), O(l + W * .40f, .98f), O(r + .04f, .94f), O(r + .34f, .62f), O(r + .24f, .18f), O(r - W * .20f, low - .16f), O(l + W * .20f, low - .24f), O(l - .30f, low - .22f)); break;
            case "blade": Free(1.25f, .05f, .55f, O(l - .62f, low - .30f), O(l - .10f, low - .16f), O(c, low - .06f), O(r + .30f, low + .03f), O(r + .95f, low + .02f)); Free(.9f, .10f, .40f, O(l - .60f, low - .31f), O(l - .40f, low - .31f), O(l - .16f, low - .25f)); Free(1.05f, .06f, .45f, O(l + W * .34f, top + .16f), O(l + W * .12f, .36f), O(l - .28f, low - .12f), O(l - .44f, low - .30f)); break;
            case "lines": for (int k = 0; k < 3; k++) Free(1.35f - k * .22f, .05f, .30f, O(r + .16f - k * .12f, low + .02f - k * .085f), O(c, low - .08f - k * .085f), O(l - .16f + k * .14f, low - .16f - k * .080f)); On(.9f, O(l - .16f, .06f), O(l - .30f, .30f), O(l - .16f, .60f), O(l + W * .30f, .80f), O(r - W * .10f, .84f), O(r + .24f, .78f)); break;
            case "bow": On(.95f, O(l - .16f, low - .04f), O(l + .06f, low - .24f), O(c, low - .32f), O(r + .10f, low - .20f), O(r + .42f, .06f), O(r + .50f, .30f), O(r + .36f, .38f), O(r + .26f, .24f), O(r + .42f, .02f), O(r + .72f, -.06f)); break;
            case "slash": Free(1.0f, .06f, .55f, O(l - .55f, low - .02f), O(l + W * .10f, .12f), O(c, .30f), O(r + .50f, .52f)); Free(.95f, .08f, .30f, O(l - .54f, low - .03f), O(l - .30f, low - .12f), O(l + W * .30f, low - .12f), O(r + .12f, low - .02f)); break;
            case "ring": float R = Math.Max(W * .62f, .56f), y0 = .18f; Free(.95f, .10f, .22f, O(c + R * .70f, y0 - .52f), O(c + R * 1.02f, y0 - .05f), O(c + R * .72f, y0 + .54f), O(c, y0 + .76f), O(c - R * .78f, y0 + .52f), O(c - R * 1.05f, y0), O(c - R * .72f, y0 - .50f), O(c - R * .05f, y0 - .66f), O(c + R * .80f, y0 - .46f), O(c + R * 1.40f, y0 - .10f)); break;
            case "under": Free(1.0f, .06f, .34f, O(r + .22f, low - .05f), O(c, low - .12f), O(l - .26f, low - .22f)); Dash(c + .10f, low - .30f); break;
            case "hook": var a = lines[0].P[0]; Free(1f, .22f, .06f, O(l + W * .06f, top * .62f), O(l + W * .02f, top * 1.02f), O(l + W * .34f, top * 1.24f), O(r - W * .14f, top * 1.20f), O(r + .20f, top * .78f), O(r + .06f, .12f), O(c + .06f, low - .10f), O(l - .16f, low - .22f), O(l - .58f, low - .30f)); break;
            case "ribbon": On(.95f, O(l - .24f, .00f), O(l - .46f, -.06f), O(l - .54f, low - .06f), O(l - .30f, low - .16f), O(c, low - .10f), O(r + .30f, low + .06f), O(r + .52f, low + .02f), O(r + .40f, low - .10f), O(c + .10f, low - .20f), O(l + .10f, low - .24f)); Dash(c - .1f, low - .36f); break;
        }
        void Dash(float x, float y) { Brush(ink, [O(x + .10f, y + .015f), O(x, y), O(x - .10f, y - .015f)], null, pen * .9f, .1f, .3f); foreach (float d in new[] { .19f, .26f }) Brush(ink, [O(x - d + .012f, y - .01f), O(x - d, y - .02f), O(x - d - .012f, y - .03f)], null, pen * 1.2f, .1f, .3f); }
        foreach (var (p, s) in lines) Brush(ink, [.. p], [.. s], pen, .05f, .18f);
    }
}
