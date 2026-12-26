namespace Panda.Core;

/// <summary>Turns drawings into outlines, so that Word shows shapes that can be recoloured, resized and taken apart instead of a picture.</summary>
public static class Shapes
{
    /// <summary>One colour of a drawing. The rings are outlines in tenths of a pixel; a ring inside another is a hole.</summary>
    public class Layer { public string Color; public List<List<(int X, int Y)>> Rings = []; }

    /// <summary>Traces a part of a page. Gives nothing when the part is a photo, which has to stay a picture.</summary>
    /// <param name="c">The page, three bytes for each pixel.</param>
    /// <param name="skip">Pixels that belong to something else, such as text.</param>
    public static List<Layer> Trace(byte[] c, int W, int x0, int y0, int x1, int y1, int[] back, Func<int, bool> skip = null)
    {
        int w = x1 - x0, h = y1 - y0; if (w < 2 || h < 2 || (long)w * h > 12_000_000) return null; int At(int x, int y) => (y + y0) * W + x + x0;
        static double Far(int r, int g, int b, double[] q) => Math.Sqrt((r - q[0]) * (r - q[0]) + (g - q[1]) * (g - q[1]) + (b - q[2]) * (b - q[2])); double[] paper = [back[0], back[1], back[2]];
        // ---- the main colours ----
        var bins = new Dictionary<int, (int N, long R, long G, long B)>(); int art = 0;
        for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) { int i = At(x, y); if (skip != null && skip(i)) continue; int r = c[i * 3], g = c[i * 3 + 1], b = c[i * 3 + 2]; if (Far(r, g, b, paper) < 34) continue; art++; int key = r / 26 * 100 + g / 26 * 10 + b / 26; var q = bins.TryGetValue(key, out var v) ? v : default; bins[key] = (q.N + 1, q.R + r, q.G + g, q.B + b); }
        if (art < 10) return []; var main = new List<double[]>();
        // the far colours count for more: the pale ones are often only the soft edge of a line
        foreach (var b in bins.Values.OrderByDescending(v => v.N * Math.Min(160, Far((int)(v.R / v.N), (int)(v.G / v.N), (int)(v.B / v.N), paper)))) { double[] q = [(double)b.R / b.N, (double)b.G / b.N, (double)b.B / b.N]; if (main.Count > 0 && b.N < art * (main.All(m => Far((int)q[0], (int)q[1], (int)q[2], m) > 150) ? .008 : .04)) continue; if (main.Any(m => Far((int)q[0], (int)q[1], (int)q[2], m) < 74 || Between(q, m, paper))) continue; main.Add(q); if (main.Count == 5) break; }
        double miss = 0; int seen = 0; var name = new byte[w * h]; var sums = new double[main.Count, 4]; var hist = main.Select(_ => new int[450]).ToArray(); var near = new List<(int I, int K, int D)>();
        for (int y = 0; y < h; y++) for (int x = 0; x < w; x++)
            {
                int i = At(x, y); if (skip != null && skip(i)) continue; int r = c[i * 3], g = c[i * 3 + 1], b = c[i * 3 + 2]; double best = Far(r, g, b, paper); int n = 0; if (main.Count == 1) { if (best >= 34) { n = 1; double t = Along([r, g, b], paper, main[0]); miss += Math.Min(best, Math.Abs(Far(r, g, b, Mix(paper, main[0], Math.Clamp(t, 0, 1.3))))); seen++; } }
                else { bool on = best >= 34; for (int k = 0; k < main.Count; k++) { double f = Far(r, g, b, main[k]); if (f < best) { best = f; n = k + 1; } } if (on) { miss += best; seen++; } }
                name[y * w + x] = (byte)n; if (n > 0 && Far(r, g, b, main[n - 1]) < 110) { int d = (int)Far(r, g, b, paper); hist[n - 1][d]++; near.Add((i, n - 1, d)); }
            }
        // the true colour is in the part of a line that is farthest from the paper
        var deep = hist.Select(q => { int all = q.Sum(), t = 0; for (int d = 449; d > 0; d--) if ((t += q[d]) > all * .4) return d; return 0; }).ToArray(); foreach (var (i, k, d) in near) if (d >= deep[k]) { sums[k, 0] += c[i * 3]; sums[k, 1] += c[i * 3 + 1]; sums[k, 2] += c[i * 3 + 2]; sums[k, 3]++; }
        if (seen > 6000 && miss / seen > 46) return null;   // a photo
        var o = new List<Layer>(); int points = 0;
        for (int k = 0; k < main.Count; k++)
        {
            var f = new float[(w + 2) * (h + 2)]; int fw = w + 2; double[] ink = sums[k, 3] > 0 ? [sums[k, 0] / sums[k, 3], sums[k, 1] / sums[k, 3], sums[k, 2] / sums[k, 3]] : main[k];
            for (int y = 0; y < h; y++) for (int x = 0; x < w; x++)
                {
                    int i = At(x, y); if (skip != null && skip(i)) continue; if (main.Count == 1) f[(y + 1) * fw + x + 1] = (float)Math.Clamp(Along([c[i * 3], c[i * 3 + 1], c[i * 3 + 2]], paper, ink), 0, 1);
                    else { double t = 0; for (int d = -1; d <= 1; d++) for (int e = -1; e <= 1; e++) { int u = x + e, v = y + d; if (u >= 0 && v >= 0 && u < w && v < h && name[v * w + u] == k + 1) t += (d == 0 ? 2 : 1) * (e == 0 ? 2 : 1); } f[(y + 1) * fw + x + 1] = (float)(t / 16); }
                }
            var rings = Rings(f, fw, h + 2, main.Count == 1 ? .42f : .5f, .32); if (rings.Count == 0) continue; points += rings.Sum(r => r.Count); if (rings.Count > 900 || points > 14000) return null;
            o.Add(new Layer { Color = $"{(int)ink[0]:X2}{(int)ink[1]:X2}{(int)ink[2]:X2}", Rings = rings });
        }
        return o;
    }
    static double Along(double[] p, double[] a, double[] b) { double x = 0, y = 0; for (int i = 0; i < 3; i++) { x += (p[i] - a[i]) * (b[i] - a[i]); y += (b[i] - a[i]) * (b[i] - a[i]); } return y < 1 ? 0 : x / y; }
    static double[] Mix(double[] a, double[] b, double t) => [a[0] + (b[0] - a[0]) * t, a[1] + (b[1] - a[1]) * t, a[2] + (b[2] - a[2]) * t];
    static bool Between(double[] q, double[] m, double[] paper) { double t = Along(q, paper, m); if (t is < .05 or > 1) return false; var x = Mix(paper, m, t); return Math.Abs(x[0] - q[0]) + Math.Abs(x[1] - q[1]) + Math.Abs(x[2] - q[2]) < 42; }

    /// <summary>Follows the outline of everything above a level. The place between two pixels is worked out, so slanted lines stay smooth.</summary>
    public static List<List<(int X, int Y)>> Rings(float[] f, int w, int h, float level, double loose)
    {
        var next = new Dictionary<int, int>(); int Top(int x, int y) => (y * w + x) * 2; int Left(int x, int y) => (y * w + x) * 2 + 1;
        for (int y = 0; y + 1 < h; y++) for (int x = 0; x + 1 < w; x++)
            {
                int k = (f[y * w + x] > level ? 1 : 0) | (f[y * w + x + 1] > level ? 2 : 0) | (f[(y + 1) * w + x + 1] > level ? 4 : 0) | (f[(y + 1) * w + x] > level ? 8 : 0); if (k is 0 or 15) continue; int T = Top(x, y), B = Top(x, y + 1), L = Left(x, y), R = Left(x + 1, y);
                switch (k) { case 1: next[L] = T; break; case 2: next[T] = R; break; case 3: next[L] = R; break; case 4: next[R] = B; break; case 5: next[L] = T; next[R] = B; break; case 6: next[T] = B; break; case 7: next[L] = B; break; case 8: next[B] = L; break; case 9: next[B] = T; break; case 10: next[T] = R; next[B] = L; break; case 11: next[B] = R; break; case 12: next[R] = L; break; case 13: next[R] = T; break; case 14: next[T] = L; break; }
            }
        (double, double) Place(int e) { int i = e / 2, x = i % w, y = i / w; float a = f[i], b = (e & 1) == 0 ? f[i + 1] : f[i + w]; double t = Math.Abs(b - a) < 1e-6 ? .5 : Math.Clamp((level - a) / (b - a), 0, 1); return (e & 1) == 0 ? (x + t, y) : (x, y + t); }
        var o = new List<List<(int, int)>>();
        while (next.Count > 0)
        {
            int s = next.Keys.First(), e = s; var p = new List<(double X, double Y)>(); do { p.Add(Place(e)); if (!next.Remove(e, out int n)) break; e = n; } while (e != s); if (p.Count < 4) continue; double area = 0; for (int i = 0; i < p.Count; i++) { var a = p[i]; var b = p[(i + 1) % p.Count]; area += a.X * b.Y - b.X * a.Y; } if (Math.Abs(area) < 5) continue;
            var q = Thin(p, loose); if (q.Count >= 3) o.Add([.. q.Select(v => ((int)Math.Round((v.X - .5) * 10), (int)Math.Round((v.Y - .5) * 10)))]);
        }
        return o;
    }
    static List<(double X, double Y)> Thin(List<(double X, double Y)> p, double loose)
    {
        int far = 0; double best = -1; for (int i = 1; i < p.Count; i++) { double d = (p[i].X - p[0].X) * (p[i].X - p[0].X) + (p[i].Y - p[0].Y) * (p[i].Y - p[0].Y); if (d > best) { best = d; far = i; } } var keep = new bool[p.Count]; keep[0] = keep[far] = true; var todo = new Stack<(int, int)>(); todo.Push((0, far)); todo.Push((far, p.Count));
        while (todo.Count > 0) { var (a, b) = todo.Pop(); var A = p[a]; var B = p[b % p.Count]; double dx = B.X - A.X, dy = B.Y - A.Y, len = Math.Sqrt(dx * dx + dy * dy), m = loose; int at = -1; for (int i = a + 1; i < b; i++) { double d = len < 1e-9 ? Math.Sqrt((p[i].X - A.X) * (p[i].X - A.X) + (p[i].Y - A.Y) * (p[i].Y - A.Y)) : Math.Abs((p[i].X - A.X) * dy - (p[i].Y - A.Y) * dx) / len; if (d > m) { m = d; at = i; } } if (at > 0) { keep[at] = true; todo.Push((a, at)); todo.Push((at, b)); } }
        return [.. p.Where((_, i) => keep[i])];
    }
}
