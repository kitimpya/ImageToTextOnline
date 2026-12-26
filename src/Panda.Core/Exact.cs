namespace Panda.Core;

/// <summary>Rebuilds a page so that it looks the same in Word: the same margins, indents, line spacing and alignment, but with normal paragraphs that are easy to edit.</summary>
public static class Exact
{
    static double Mid(IEnumerable<double> v) { var l = v.OrderBy(x => x).ToList(); return l.Count == 0 ? 0 : l[l.Count / 2]; }
    static double Base(Line l) => Mid(l.Words.Select(w => w.Base > 0 ? w.Base : w.B - w.Size * .2));

    public static List<Block> Page(PageWords p)
    {
        var o = new List<Block>(); var sheet = new Sheet { W = p.Width, H = p.Height, Left = 72, Right = 72, Top = 72, Bottom = 36, Floats = p.Floats, PageStart = p.PageStart }; foreach (var f in p.Floats.Where(f => f.Words != null)) Live(f, p); if (p.Ocr) Tidy(p); o.Add(sheet); if (p.Words.Count == 0) return o;
        if (!p.Ocr) foreach (var b in p.Words.ToList())
            {   // 1st, m2: small raised letters are separate words in a PDF
                if (b.Text.Length > 4) continue; var a = p.Words.FirstOrDefault(a => a != b && b.Size < a.Size * .95 && b.X - a.R < a.Size * .14 && b.X > a.R - a.Size * .1 && b.Base < a.Base - a.Size * .16 && b.Base > a.Base - a.Size * .7 && a.Raise == 0); if (a != null) { a.Raise = a.Text.Length; a.Text += b.Text; a.R = b.R; p.Words.Remove(b); }
            }
        // underlines that a PDF draws as separate lines
        if (!p.Ocr) foreach (var w in p.Words) { double end0 = p.Words.Where(q => Math.Abs(q.Base - w.Base) < 1).Max(q => q.R); var u = p.Rules.Where(r => r.Horizontal && r.To < end0 + w.Size * 2 && r.At > w.Base - .5 && r.At < w.Base + w.Size * .3 && r.From < w.R && r.To > w.X).ToList(); if (u.Count > 0 && u.Sum(r => Math.Min(r.To, w.R) - Math.Max(r.From, w.X)) > (w.R - w.X) * .7) w.Underline = true; }
        double S = Mid(p.Words.Select(w => w.Size)), L = Mid5(p.Words.Select(w => w.X), .0), R = p.Words.Max(w => w.R); if (p.Ocr) { var ends = Layout.Lines(p.Words).Select(l => l.R).Where(r => r > R - S * .7).ToList(); if (ends.Count >= 3 && R - Mid(ends) < S * .5) { R = Mid(ends); p.Slack = Math.Min(1.5, S * .15); } else p.Slack = S * 1.2; } else p.Slack = Math.Min(1.5, S * .15); var grids = Layout.Grids(p, out var rest); var lines = Layout.Lines(rest);
        foreach (var g in grids) { L = Math.Min(L, g.X); R = Math.Max(R, g.X + g.Widths.Sum()); }
        double first = Math.Min(lines.Count > 0 ? Base(lines[0]) - lines[0].Size * .95 : 1e9, grids.Count > 0 ? grids.Min(g => g.Y) : 1e9); sheet.Left = Math.Max(0, L); sheet.Right = Math.Max(0, p.Width - R - p.Slack); sheet.Top = Math.Max(0, first);
        double last = Math.Max(p.Words.Max(w => w.B), grids.Count > 0 ? grids.Max(g => g.Y + (g.Heights?.Sum() ?? 0)) : 0), end = p.Floats.Where(f => f.Band == 2).Select(f => f.Y).DefaultIfEmpty(p.Height - 12).Min(); sheet.Bottom = Math.Clamp(p.Height - Math.Max(end, last + 2), 12, p.Height * .4);
        double at = first; double Next(double y) => grids.Where(g => g.Y >= y).Select(g => g.Y).DefaultIfEmpty(double.MaxValue).Min();
        var todo = lines.ToList();
        foreach (var g in grids.OrderBy(g => g.Y).Append(null))
        {
            var part = todo.Where(l => g == null || Base(l) < g.Y + 1).ToList(); todo.RemoveAll(part.Contains); at = Text(part, p, S, L, R, at, o, sheet); if (g == null) break;
            g.Exact = true; Dress(g, p, g.X, g.Y, S); g.X -= L; g.Before = Math.Max(0, g.Y - at); o.Add(g); at = g.Y + (g.Heights?.Sum() ?? 0);
        }
        // the scan is often a little wider than the typeface at that size: a hair of space between the letters keeps the line breaks where they were
        if (p.Stretch is > 1.003 and < 1.05 or < .997 and > .96) foreach (var r in o.OfType<Para>().Where(q => !q.Fitted).SelectMany(q => q.Runs)) r.Spread = (p.Stretch - 1) * r.Size * .46;
        // lines under headings
        foreach (var r in p.Rules.Where(r => !p.Dark && !p.Floats.Any(f => f.Band == 0 && f.Data != null && r.At > f.Y - 4 && r.At < f.Y + f.H + 4) && r.Horizontal && r.To - r.From > Math.Max(S * 8, (R - L) * .35) && !grids.Any(g => r.At > g.Y - 4 && r.At < g.Y + (g.Heights?.Sum() ?? 0) + 4)))
        {
            var par = o.OfType<Para>().Where(q => r.At > q.End - S * .4 && r.At - q.End < S * 2.2).LastOrDefault(); if (par == null || par.Rule != null || par.Runs.All(q => q.Underline)) continue; int i = o.IndexOf(par); double gap = Math.Clamp(r.At - par.End, 0, 30); if (i + 1 < o.Count && o[i + 1] is Para next && next.Top < r.At - 1) continue;
            par.Rule = new[] { 0, -.4, .4, -.8, .8 }.Select(d => p.Shade?.Invoke(r.From + 2, r.At + d, r.To - 2, r.At + d + .3)).Where(q => q != null).MinBy(q => Convert.ToInt32(q[..2], 16) + Convert.ToInt32(q[2..4], 16) + Convert.ToInt32(q[4..], 16)) ?? "auto"; par.RuleGap = gap; if (i + 1 < o.Count) { if (o[i + 1] is Para n) n.Before = Math.Max(0, n.Before - gap - 1.5); else if (o[i + 1] is Table t) t.Before = Math.Max(0, t.Before - gap - 1.5); }
        }
        // a signature belongs to the line that it stands on, so it moves along when the text above it is edited
        if (o.OfType<Sheet>().Count() == 1) foreach (var f in p.Floats.Where(f => f.Band == 0 && f.Y + f.H < end - 3).ToList()) { var near = o.OfType<Para>().LastOrDefault(q => q.Top <= f.Y + f.H * .5); if (near == null) continue; near.Floats.Add(f); f.Line = f.Y - near.Top; sheet.Floats = [.. sheet.Floats.Where(x => x != f)]; }
        return o;
    }
    /// <summary>Finds which columns stand to the right or in the middle, as amounts and headings often do, and which cells are coloured.</summary>
    static void Dress(Table t, PageWords p, double left, double top, double S)
    {
        int n = t.Widths.Length; double pad = t.Ruled ? 4 : 0; var xs = new double[n + 1]; xs[0] = left; for (int i = 0; i < n; i++) xs[i + 1] = xs[i] + t.Widths[i];
        static double Span(List<double> v) { v.Sort(); int cut = v.Count / 8; return v[^(1 + cut)] - v[cut]; }
        for (int c = 0; c < n; c++)
        {
            var cells = t.Rows.Where(r => c < r.Length && !r[c].Covered && r[c].ColSpan == 1 && !double.IsNaN(r[c].L)).Select(r => r[c]).ToList(); if (cells.Count == 0) continue;
            // the heading of a column often stands differently from what is below it
            var head = cells.Count > 3 && t.Rows[0].Contains(cells[0]) ? cells[0] : null; if (head != null) cells.RemoveAt(0);
            double a = Span([.. cells.Select(x => x.L)]), b = Span([.. cells.Select(x => x.R)]), m = Span([.. cells.Select(x => (x.L + x.R) / 2)]); double near = S * .5; var al = Align.Left; if (cells.Count > 1 && a > near) { if (b < near && b <= m) al = Align.Right; else if (m < near) al = Align.Center; }
            else if (cells.Count > 1 && t.Ruled && Math.Abs(cells.Average(x => x.L - xs[c]) - cells.Average(x => xs[c + 1] - x.R)) < S * .3 && cells.Average(x => x.L - xs[c]) > S * .9) al = Align.Center;
            if (al == Align.Right && !t.Ruled && c + 1 < n) { double end = cells.Max(x => x.R) + 1, more = xs[c + 1] - end; if (more > 0) { t.Widths[c] -= more; t.Widths[c + 1] += more; xs[c + 1] = end; } }
            double left0 = Mid(cells.Select(x => x.L)), right0 = Mid(cells.Select(x => x.R)), edge = left0 - xs[c] - pad, back = xs[c + 1] - right0 - pad; void Put(Cell x, Align how, double before) { x.Align = how; if (how == Align.Left && before > 1.5 && before < t.Widths[c] * .6) x.Before = Math.Max(0, Math.Min(before, t.Widths[c] - (x.R - x.L) - pad * 2 - 3)); if (how == Align.Right && back > 1.5 && back < t.Widths[c] * .6) x.After = back; }
            foreach (var x in cells) Put(x, al, edge); if (head != null) { bool with = al == Align.Right ? Math.Abs(head.R - right0) < near : al == Align.Center ? Math.Abs(head.L + head.R - left0 - right0) < near * 2 : Math.Abs(head.L - left0) < near; double gapL = head.L - xs[c], gapR = xs[c + 1] - head.R; Put(head, with ? al : Math.Abs(gapL - gapR) < near ? Align.Center : gapL > gapR ? Align.Right : Align.Left, head.L - xs[c] - pad); }
        }
        foreach (var r in t.Rows) for (int c = 0; c < r.Length; c++) if (!r[c].Covered && r[c].ColSpan > 1 && c + r[c].ColSpan <= n && !double.IsNaN(r[c].L) && r[c].L - xs[c] > S * 1.5 && Math.Abs(r[c].L - xs[c] - (xs[c + r[c].ColSpan] - r[c].R)) < S) r[c].Align = Align.Center; else if (!r[c].Covered && r[c].ColSpan > 1 && c + r[c].ColSpan <= n && !double.IsNaN(r[c].L) && xs[c + r[c].ColSpan] - r[c].R < S * 1.4 && r[c].L - xs[c] > S * 3) r[c].Align = Align.Right;
        if (p.Shade == null || t.Heights == null || t.Heights.Length != t.Rows.Count) return; double y = top;
        for (int i = 0; i < t.Rows.Count; y += t.Heights[i++]) for (int c = 0; c < t.Rows[i].Length && c < n; c++) { var q = t.Rows[i][c]; if (q.Covered) continue; int e = Math.Min(n, c + q.ColSpan); q.Fill = p.Shade(xs[c] + 1.5, y + 1.5, xs[e] - 1.5, y + t.Heights[i] - 1.5); double Light(string h) => Convert.ToInt32(h[..2], 16) * .3 + Convert.ToInt32(h[2..4], 16) * .59 + Convert.ToInt32(h[4..], 16) * .11; if (q.Fill != null && Light(q.Fill) < 120 && (q.Color == null || Light(q.Color) < Light(q.Fill) + 90)) q.Color = "FFFFFF"; }
    }
    static double Mid5(IEnumerable<double> v, double q) { var l = v.OrderBy(x => x).ToList(); return l[(int)(l.Count * q)]; }

    static double Text(List<Line> lines, PageWords p, double S, double L, double R, double at, List<Block> o, Sheet sheet)
    {
        if (lines.Count == 0) return at;
        if (Gutter(lines, S, L, R) is { } c)
        {   // two columns of text, as in a newspaper
            var above = lines.Where(l => l.B <= c.Y0 + 1).ToList(); var below = lines.Where(l => l.Y >= c.Y1 - 1).ToList(); var mid = lines.Except(above).Except(below).SelectMany(l => l.Words).ToList(); at = Text(above, p, S, L, R, at, o, sheet);
            var a = Layout.Lines(mid.Where(w => (w.X + w.R) / 2 < c.X)); var b = Layout.Lines(mid.Where(w => (w.X + w.R) / 2 >= c.X)); double ar = a.Max(l => l.R), bl = b.Min(l => l.X), y = at; double wa = ar - L, wb = R - bl, gap = Math.Max(6, bl - ar), start = Math.Min(Base(a[0]) - a[0].Size * .98, Base(b[0]) - b[0].Size * .98), each = (sheet.W - sheet.Left - sheet.Right - gap) / 2;
            if (start > at && o.Count > 0 && o[^1] is Para head) { head.After = start - at; y = at = start; }
            o.Add(new Sheet { Same = true, W = sheet.W, H = sheet.H, Left = sheet.Left, Right = sheet.Right, Top = sheet.Top, Bottom = sheet.Bottom, Columns = 2, Gap = gap }); double e1 = Flow(a, p, S, L, Math.Max(ar, L + each - 1), y, o); o.Add(new ColumnBreak()); double e2 = Flow(b, p, S, bl, Math.Max(R, bl + each - 1), y, o); at = Math.Max(e1, e2);
            o.Add(new Sheet { Same = true, W = sheet.W, H = sheet.H, Left = sheet.Left, Right = sheet.Right, Top = sheet.Top, Bottom = sheet.Bottom }); return Text(below, p, S, L, R, at, o, sheet);
        }
        // runs of lines that share columns are tables without drawn lines
        var buf = new List<Line>();
        for (int i = 0; i < lines.Count;)
        {
            int j = i; if (Many(lines[i])) { while (j + 1 < lines.Count && lines[j + 1].Y - lines[j].B < Math.Max(S, lines[j].Size) * 2.2 && (Many(lines[j + 1]) || j + 2 < lines.Count && Many(lines[j + 2]))) j++; }
            var run = lines.GetRange(i, j - i + 1); var cols = run.Count >= 3 && run.Count(Many) >= 3 ? Layout.Columns(run) : [];
            if (cols.Count < 2) { buf.AddRange(run); i = j + 1; continue; }
            at = Flow(buf, p, S, L, R, at, o); buf.Clear(); var t = new Table { Rows = [.. run.Select(l => Layout.Row(l, cols))], Y = run[0].Y, X = cols[0].Item1 - L, Exact = true, Widths = [.. cols.Select((c, n) => (n + 1 < cols.Count ? cols[n + 1].Item1 : Math.Max(c.Item2 + S * .6, c.Item1 + S * 2)) - c.Item1)], Heights = [.. run.Select((l, n) => (n + 1 < run.Count ? Base(run[n + 1]) - Base(l) : l.Size * 1.3))] }; t.Before = Math.Max(0, Base(run[0]) - run[0].Size * 1.05 - at); Dress(t, p, cols[0].Item1, Base(run[0]) - run[0].Size, S); o.Add(t); at = Base(run[^1]) + S * .3; i = j + 1;
        }
        return Flow(buf, p, S, L, R, at, o);
    }
    /// <summary>A line with a wide gap in it. The gap after a number or bullet does not count, and neither do dotted lines.</summary>
    static bool Many(Line l) { var c = l.Cells(); if (c.Count > 1 && Layout.Bullet.IsMatch(c[0].Text + " ") && c[0].Words.Count == 1) c.RemoveAt(0); return c.Count > 1 && !l.Text.Contains("...."); }

    static (double X, double Y0, double Y1)? Gutter(List<Line> lines, double S, double L, double R)
    {
        var words = lines.SelectMany(l => l.Words).ToList(); (double, double, double)? best = null; double most = 0;
        for (double x = L + (R - L) * .3; x < L + (R - L) * .7; x += Math.Max(2, S * .3))
        {
            double y0 = double.NaN, y1 = 0; void End()
            {
                if (double.IsNaN(y0)) return; var a = words.Where(w => w.Y >= y0 - 1 && w.B <= y1 + 1).ToList(); var l = Layout.Lines(a.Where(w => w.R <= x)); var r = Layout.Lines(a.Where(w => w.X >= x)); if (l.Count < 6 || r.Count < 6) return;
                double lw = l.Max(q => q.R) - l.Min(q => q.X), rw = r.Max(q => q.R) - r.Min(q => q.X); if (r.Min(q => q.X) - l.Max(q => q.R) < S * .9) return; bool Dense(List<Line> z, double w) => z.Average(q => q.R - q.X) > w * .68 && z.Average(q => q.Text.Length) > 18; if (Dense(l, lw) && Dense(r, rw) && lw > (R - L) * .3 && rw > (R - L) * .3 && y1 - y0 > most) { most = y1 - y0; best = (x, y0, y1); }
            }
            foreach (var l in lines) { if (l.Words.Any(w => w.X < x && w.R > x)) { End(); y0 = double.NaN; } else { if (double.IsNaN(y0)) y0 = l.Y; y1 = Math.Max(y1, l.B); } } End();
        }
        return best;
    }

    static double Flow(List<Line> lines, PageWords p, double S, double L, double R, double at, List<Block> o)
    {
        if (lines.Count == 0) return at;
        // left edges that nearly agree are the same edge
        var edges = new List<List<double>>(); foreach (var x in lines.Select(l => l.X).Concat(lines.Where(l => Num(l)).Select(l => l.Words[1].X)).OrderBy(x => x)) if (edges.Count > 0 && x - edges[^1][^1] < S * .4) edges[^1].Add(x); else edges.Add([x]); double Snap(double x) => Mid(edges.MinBy(e => Math.Abs(Mid(e) - x))); int Used(double x) => edges.Where(e => Math.Abs(Mid(e) - x) < S * .4).Sum(e => e.Count);
        double right = Mid(lines.Select(l => l.R).Where(r => r > R - (R - L) * .06).DefaultIfEmpty(R)); if (right < R - S * 2) right = R; bool even = lines.Count(l => Math.Abs(l.R - right) < S * .55) >= Math.Max(3, lines.Count * .3); double mid = (L + right) / 2; var pitches = new List<double>(); for (int i = 1; i < lines.Count; i++) { double d = (Base(lines[i]) - Base(lines[i - 1])) / lines[i].Size; if (d is > .9 and < 1.75) pitches.Add(d); } double usual = pitches.Count > 2 ? pitches.OrderBy(x => x).ElementAt(pitches.Count / 4) : 1.18;
        var groups = new List<List<Line>>(); var aligns = new List<Align>();
        foreach (var l in lines)
        {
            var al = Align.Left; double w = l.R - l.X; bool common = Used(Snap(l.X)) >= 3 || l.X - L < S;
            if (!common && w < (right - L) * .92) { if (Math.Abs((l.X + l.R) / 2 - mid) < S * .8) al = Align.Center; else if (Math.Abs(l.R - right) < S * .5 && l.X > mid) al = Align.Right; }
            bool join = false; if (groups.Count > 0)
            {
                var g = groups[^1]; var q = g[^1]; double d = Base(l) - Base(q), room = right - q.R - q.Size * .25; bool full = room < l.Words[0].R - l.Words[0].X; double text = Num(g[0]) ? g[0].Words[1].X : g.Count > 1 ? g[1].X : l.X; bool place = al == Align.Center ? aligns[^1] == al : Math.Abs(l.X - text) < S * .7 && (g.Count > 1 || Num(g[0]) || l.X < g[0].X + S * .5 && g[0].X - l.X < S * 5);
                bool heavy = q.Words.All(x => x.Bold) != l.Words.All(x => x.Bold) && g.All(z => z.Words.All(x => x.Bold)); join = full && place && !heavy && !Bulleted(l) && Math.Abs(l.Size - q.Size) < S * .16 && d < l.Size * Math.Max(1.42, usual * 1.22) && aligns[^1] == al && (g.Count < 2 || d < (Base(g[1]) - Base(g[0])) * 1.25) && !q.Text.Contains("....");
            }
            if (join) groups[^1].Add(l); else { groups.Add([l]); aligns.Add(al); }
        }
        for (int i = 0; i < groups.Count; i++)
        {
            var g = groups[i]; var a = aligns[i]; double size = g.Max(l => l.Size), lead = g.Count > 1 ? (Base(g[^1]) - Base(g[0])) / (g.Count - 1) : size * Math.Clamp(usual, 1.08, 1.4); bool num = Num(g[0]); double x = Snap(g[0].X), t = num ? Snap(g[0].Words[1].X) : g.Count > 1 ? Snap(g[1].X) : x;
            var para = new Para { Exact = true, Y = g[0].Y, Align = a, LineHeight = lead, Top = Base(g[0]) - lead * .8, Before = Math.Max(0, Base(g[0]) - lead * .8 - at), Text = "" }; if (g.Count == 1 && g[0].Size > S * 1.3 && g[0].Text.Length < 100) para.Heading = g[0].Size > S * 1.7 ? 1 : 2;
            if (a == Align.Left) { para.Indent = Math.Max(0, t - L); para.Hang = t - x; if (Math.Abs(para.Hang) < .6) para.Hang = 0; if (!num && para.Hang > 0 && para.Indent < 1) { } }
            if (g.Count > 1 && a == Align.Left) { double r = g.Take(g.Count - 1).Max(l => l.R); if (r < right - S * 2.5 && Math.Abs(g[0].R - r) < S) para.RightIndent = right - r; para.Justify = (even || g.Count > 2) && g.Take(g.Count - 1).All(l => Math.Abs(l.R - (right - para.RightIndent)) < S * .6); }
            if (g.Count == 1 && a == Align.Left && g[0].R > right + p.Slack - 2) para.RightIndent = right + p.Slack - g[0].R - 3;
            foreach (var l in g)
            {
                para.Lines.Add(l.Text); bool one = g.Count == 1;
                for (int n = 0; n < l.Words.Count; n++)
                {
                    var w = l.Words[n]; string sp = ""; if (n > 0) { double gap = w.X - l.Words[n - 1].R; if (n == 1 && num && l == g[0]) sp = w.X - l.Words[0].X - (l.Words[0].R - l.Words[0].X) < w.Size * .12 ? " " : "\t"; else if (one && a == Align.Left && gap > l.Size * 1.5) { sp = "\t"; para.Tabs.Add(w.X - L); } else sp = " "; } else if (para.Runs.Count > 0) sp = " ";
                    if (n == 0 && para.Runs.Count > 0 && para.Runs[^1].Text.EndsWith('-') && char.IsLower(w.Text[0]) && para.Runs[^1].Text.Length > 2 && char.IsLetter(para.Runs[^1].Text[^2])) { para.Runs[^1].Text = para.Runs[^1].Text[..^1]; sp = ""; }
                    if (w.Raise > 0 && w.Raise < w.Text.Length) { int e = w.Text.Length; while (e > w.Raise && !char.IsLetter(w.Text[e - 1])) e--; Add(para, w, sp + w.Text[..w.Raise], false); Add(para, w, w.Text[w.Raise..e], true); if (e < w.Text.Length) Add(para, w, w.Text[e..], false); } else Add(para, w, sp + w.Text, false);
                }
            }
            if (g.Count > 1 && a == Align.Left) Fit(para, g, right - para.RightIndent + p.Slack, t, x, (p.Stretch - 1) * size * .46);
            para.Text = string.Concat(para.Runs.Select(r => r.Text)); para.Bold = para.Runs.All(r => r.Bold); o.Add(para); at = para.End = Base(g[^1]) + lead * .2;
        }
        return at;
        static bool Bulleted(Line l) => Layout.Bullet.IsMatch(l.Text);
        static bool Num(Line l) => l.Words.Count > 1 && Layout.Bullet.IsMatch(l.Words[0].Text + " ") && l.Words[0].Text.Length <= 5 && l.Words[1].X - l.Words[0].X < l.Size * 4.5;
    }
    /// <summary>Finds a hair of letter spacing that makes every line end at the same word as on the page.</summary>
    static void Fit(Para para, List<Line> g, double end, double text, double first, double usual)
    {
        double lo = -9, hi = 9; string Shown(Word w) => w.Caps ? w.Text.ToUpperInvariant() : w.Text; double Wide(Word w) => Scan.Wide(w.Font, w.Bold, w.Size, Shown(w)) * (w.Caps ? .85 : 1);
        for (int i = 0; i + 1 < g.Count; i++)
        {
            var l = g[i]; if (l.Words.Concat(g[i + 1].Words.Take(1)).Any(w => Wide(w) <= 0)) return; double space = Scan.Wide(l.Words[0].Font, false, l.Size, " "), room = end - (i == 0 && l.Words.Count > 1 && text > first + 1 && Layout.Bullet.IsMatch(l.Words[0].Text + " ") ? text : i == 0 ? first : text); var ws = room < end - first - .1 && i == 0 ? l.Words.Skip(1).ToList() : l.Words; if (ws.Count < 2) return;
            double wide = ws.Sum(Wide) + space * (ws.Count - 1), give = para.Justify ? space * (ws.Count - 1) * .2 : 0; int n = ws.Sum(w => w.Text.Length + 1); var next = g[i + 1].Words[0]; hi = Math.Min(hi, (room + give * .5 - wide) / n); lo = Math.Max(lo, (room + give + space * .2 + .3 - wide - space - Wide(next)) / (n + next.Text.Length));
        }
        double want = lo > hi ? hi : Math.Clamp(usual, lo, hi), step = Math.Round(want * 20) / 20; if (step < lo && step + .05 <= hi) step += .05; if (step > hi + .001) step -= .05; if (Math.Abs(step) > .35) return; foreach (var r in para.Runs) r.Spread = step; para.Fitted = true;
    }
    /// <summary>Lines that come back at the top or bottom of the pages, and page numbers, belong in the header and footer of Word.</summary>
    public static List<PageWords> Running(List<PageWords> pages)
    {
        var use = pages.Where(p => p.Words.Count > 0).ToList(); if (use.Count < 2) return pages; string Key(string s, int page) => System.Text.RegularExpressions.Regex.Replace(s.ToLowerInvariant(), @"\d+", m => "#").Trim();
        foreach (int band in new[] { 1, 2 })
        {
            var at = new Dictionary<PageWords, List<Line>>(); foreach (var p in use) { double body = Mid(p.Words.Select(w => w.Size)); if (p.Floats.Any(f => f.Band == band)) continue; at[p] = [.. Scan.Pieces(Layout.Lines(p.Words), body, 1.5).Where(l => band == 1 ? l.B < p.Height * .12 : l.Y > p.Height * .88).Where(l => l.Size < body * 1.2)]; }
            var moved = new List<(PageWords P, Line L, string Key)>(); foreach (var (p, ls) in at) foreach (var l in ls)
                {
                    int same = at.Count(q => q.Key != p && q.Value.Any(o => Math.Abs((band == 1 ? o.Y : q.Key.Height - o.B) - (band == 1 ? l.Y : p.Height - l.B)) < 7 && Math.Abs(o.Size - l.Size) < l.Size * .25 && Key(o.Text, 0) == Key(l.Text, 0))); if (same + 1 < Math.Max(2, at.Count * .4)) continue; moved.Add((p, l, Key(l.Text, 0)));
                }
            // a number that grows by one from page to page is the page number
            int off = int.MinValue; var nums = moved.SelectMany(m => m.L.Words.SelectMany(w => System.Text.RegularExpressions.Regex.Matches(w.Text, @"\d+").Where(x => x.Length < 5).Select(x => int.Parse(x.Value) - pages.IndexOf(m.P)))).GroupBy(x => x).OrderByDescending(g => g.Count()).FirstOrDefault(); if (nums != null && nums.Count() >= 2 && nums.Count() >= moved.Select(m => m.P).Distinct().Count() * .6) off = nums.Key;
            // apart from the page number, the words must be exactly the same: anything else is text of the page itself
            string Mask(PageWords p, string s) => off == int.MinValue ? s : System.Text.RegularExpressions.Regex.Replace(s, $@"(?<!\d){pages.IndexOf(p) + off}(?!\d)", "#"); moved = [.. moved.Where(m => moved.Any(o => o.P != m.P && Mask(o.P, o.L.Text) == Mask(m.P, m.L.Text)))];
            foreach (var g in moved.GroupBy(m => m.P))
            {
                var p = g.Key; string no = off == int.MinValue ? null : (pages.IndexOf(p) + off).ToString(); var blocks = new List<List<Line>>(); foreach (var m in g.OrderBy(m => m.L.Y)) { var to = blocks.FirstOrDefault(b => m.L.Y - b[^1].B < m.L.Size && m.L.Y > b[^1].Y + 2 && Math.Abs(b[0].X - m.L.X) < 3); if (to != null) to.Add(m.L); else blocks.Add([m.L]); }
                foreach (var b in blocks) { int row = 0; foreach (var l in b) { foreach (var w in l.Words) { w.Row = row; if (w.Base == 0) w.Base = w.B - w.Size * .2; if (no != null && System.Text.RegularExpressions.Regex.IsMatch(w.Text, $@"(?<!\d){no}(?!\d)")) w.PageNumber = no; } row++; } var ws = b.SelectMany(l => l.Words).ToList(); p.Words.RemoveAll(ws.Contains); p.Floats.Add(new Float { Words = ws, Band = band, X = ws.Min(w => w.X), Y = ws.Min(w => w.Y), W = ws.Max(w => w.R) - ws.Min(w => w.X), H = ws.Max(w => w.B) - ws.Min(w => w.Y), Alt = string.Join(" ", ws.Select(w => w.Text)) }); }
                p.PageStart = off;
            }
        }
        return pages;
    }
    /// <summary>A scanner often cuts a letterhead off at the edge of the glass. The coloured ground gets its margins back, and slivers of what was cut away are left out.</summary>
    static void Tidy(PageWords p)
    {
        var head = p.Floats.Where(f => f.Band == 1).ToList(); var ground = head.FirstOrDefault(f => f.Fill != null); if (ground == null) return; bool cut0 = head.Any(f => f != ground && f.Y <= 3 && f.H > 4); foreach (var f in head.Where(f => f.Layers != null && f.Y <= 1.5 && f.H < ground.H * .12).ToList()) { p.Floats.Remove(f); head.Remove(f); }
        foreach (var f in head.Where(f => f.Layers != null)) foreach (var l in f.Layers) l.Rings.RemoveAll(r => { int a = r.Min(q => q.Y), h = r.Max(q => q.Y) - a, w = r.Max(q => q.X) - r.Min(q => q.X); return f.Y <= 1.5 && a <= f.Tall * .02 && h < f.Tall * .14 || Math.Max(w, h) < f.Tall * .05; });
        p.Floats.RemoveAll(f => f.Band == 1 && f.Layers != null && f.Layers.All(l => l.Rings.Count == 0)); head.RemoveAll(f => !p.Floats.Contains(f));
        // a slogan in slanted small letters under a name is set in a face with serifs
        foreach (var r in head.Where(f => f.Lines?.Count == 1 && !f.Lines[0].Text.Any(c => char.IsUpper(c) || char.IsDigit(c)) && f.Lines[0].Text.Contains(' ')).SelectMany(f => f.Lines[0].Runs).Where(r => r.Italic && r.Font is "Arial" or "Calibri" && r.Size > 13)) { r.Font = "Georgia"; r.Size = Math.Round(r.Size * 1.88) / 2; }
        // "Phone: 123": the label is bold as a whole, and lines without a label are plain
        foreach (var f in head.Where(f => f.Lines?.Count > 0)) { int labels = f.Lines.Count(q => q.Runs[0].Bold && q.Text.IndexOf(':') is > 0 and < 26 && !q.Runs[^1].Bold); if (labels < 3) continue; foreach (var q in f.Lines) { int cut = q.Text.IndexOf(':'); var r = q.Runs[0]; if (cut is < 1 or > 25 || !char.IsLetter(q.Text[0])) continue; TextRun Like(string t, bool b) => new() { Text = t, Bold = b, Italic = r.Italic, Color = r.Color, Font = r.Font, Size = r.Size }; q.Runs = [Like(q.Text[..(cut + 1)], true), Like(q.Text[(cut + 1)..], false)]; } var block = f; foreach (var o in head.Where(o => o != f && o.Lines?.Count == 1 && Math.Abs(o.X - f.X) < 6 && Math.Abs(o.Y + o.H - f.Y) < 12)) foreach (var r in o.Lines[0].Runs) { r.Bold = false; r.Size = f.Lines[0].Runs[0].Size; } }
        double body = p.Words.Count == 0 ? p.Height : p.Words.Min(w => w.Y), foot = head.Max(f => f.Y + f.H), left = ground.X; if (!cut0 || ground.Y > 1.5 || body - foot < 20) return; double down = Math.Min(15, body - foot - 6); foreach (var f in head) f.Y += down;
        double first = head.Where(f => f.Lines?.Count > 0).Select(f => f.Y + f.Lines[0].LineHeight * .8 - f.Lines[0].Runs.Max(r => r.Size) * .72).DefaultIfEmpty(ground.Y).Min(); if (first < ground.Y + 5) { double more = Math.Min(ground.Y - 4, ground.Y + 5 - first); if (more > 0) { ground.Y -= more; ground.H += more; } }
        double end0 = Math.Min(body - 3, head.Where(f => f != ground).Max(f => f.Y + f.H - (f.Lines != null ? 3 : 0)) + 2); if (end0 > ground.Y + ground.H && end0 < ground.Y + ground.H + 14) ground.H = end0 - ground.Y;
        if (left > 10 && ground.X + ground.W > p.Width - 2) { double end = Math.Max(p.Width - left, head.Where(f => f != ground).Max(f => f.X + (f.Lines != null ? (f.W - 8) / 1.12 : f.W)) + 4); ground.W = Math.Min(p.Width, end) - ground.X; }
    }
    /// <summary>The live text of a letterhead, line by line.</summary>
    static void Live(Float f, PageWords p)
    {
        var lines = f.Words.GroupBy(w => w.Row).Select(g => new Line { Words = [.. g.OrderBy(w => w.X)] }).OrderBy(Base).ToList(); if (lines.Count == 0) return; f.Lines = []; double x = lines.Min(l => l.X), pitch = lines.Count > 1 ? (Base(lines[^1]) - Base(lines[0])) / (lines.Count - 1) : 0; double first = 0, at = 0;
        for (int i = 0; i < lines.Count; i++)
        {
            var l = lines[i]; double size = l.Words.Max(w => w.Size), lead = i > 0 ? Base(l) - at : Math.Max(size * 1.15, pitch); if (i == 0) first = Base(l) - lead * .8; at = Base(l); var q = new Para { Exact = true, LineHeight = Math.Max(size * .8, lead), Indent = l.X - x > 1.5 ? l.X - x : 0 }; for (int n = 0; n < l.Words.Count; n++) { var w = l.Words[n]; string lead0 = n > 0 ? " " : ""; int cut = w.PageNumber == null ? -1 : w.Text.IndexOf(w.PageNumber); if (cut < 0) { Add(q, w, lead0 + w.Text, false); continue; } if (lead0 + w.Text[..cut] != "") Add(q, w, lead0 + w.Text[..cut], false); q.Runs.Add(new TextRun { Text = w.PageNumber, PageNumber = true, Bold = w.Bold, Italic = w.Italic, Color = w.Color, Font = w.Font, Size = Math.Round(w.Size * 2) / 2 }); if (cut + w.PageNumber.Length < w.Text.Length) q.Runs.Add(new TextRun { Text = w.Text[(cut + w.PageNumber.Length)..], Bold = w.Bold, Italic = w.Italic, Color = w.Color, Font = w.Font, Size = Math.Round(w.Size * 2) / 2 }); } q.Text = string.Concat(q.Runs.Select(r => r.Text)); f.Lines.Add(q);
        }
        double wide = lines.Max(l => l.R) - x; f.X = x; f.Y = first; f.W = Math.Min(p.Width - x, wide * 1.12 + 8); f.H = f.Lines.Sum(q => q.LineHeight) + 3;
    }
    static void Add(Para p, Word w, string s, bool super)
    {
        double size = Math.Round(w.Size * 2) / 2; var r = p.Runs.Count > 0 ? p.Runs[^1] : null; bool same = r != null && r.PageNumber == false && r.Bold == w.Bold && r.Italic == w.Italic && r.Color == w.Color && r.Font == w.Font && r.Caps == w.Caps && r.Super == super && Math.Abs(r.Size - size) < 1;
        if (same && r.Underline == w.Underline) { r.Text += s; return; }
        // the space between two looks belongs to the plain one
        if (r != null && s.Length > 1 && s[0] is ' ' or '\t' && r != null) { if (r.PageNumber || r.Super && !w.Underline && !super) { } else if (r.Underline || w.Underline) { if (!r.Underline) r.Text += s[0]; else if (w.Underline) { r.Text += s[0]; } else { p.Runs.Add(new TextRun { Text = s, Bold = w.Bold, Italic = w.Italic, Color = w.Color, Font = w.Font, Size = size, Caps = w.Caps, Super = super }); return; } s = s[1..]; } else { r.Text += s[0]; s = s[1..]; } }
        p.Runs.Add(new TextRun { Text = s, Bold = w.Bold, Italic = w.Italic, Underline = w.Underline, Color = w.Color, Font = w.Font, Size = size, Caps = w.Caps, Super = super });
    }
}
