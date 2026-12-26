using System.Text.RegularExpressions;
namespace Panda.Core;

/// <summary>A word with its position, from a PDF or from OCR. Y grows downwards.</summary>
public class Word { public string Text; public double X, Y, R, B, Size; public float Conf = 100; public bool Bold, Italic; public string Font, Color; public bool Underline, Caps, Shaky; public string PageNumber; public int Raise, Row; public double Base; public double CY => (Y + B) / 2; }
public class PageWords { public double Width, Height, Angle, Points = 1; public bool Ocr, Exact, Dark; public string Face; internal double Usual; public int PageStart = int.MinValue; public double Stretch = 1; internal Dictionary<Word, double> Trace = []; public List<Float> Floats = []; public List<Word> Words = []; public List<Rule> Rules = []; internal double Slack; internal Func<double, double, double, double, string> Shade; public List<(byte[] Data, double Y, double W, double H)> Images = []; }
/// <summary>A straight line on the page. At is its fixed position; From and To are its ends.</summary>
public record Rule(bool Horizontal, double At, double From, double To);
public class Cell { public string Text = ""; public float Conf = 100; public int ColSpan = 1, RowSpan = 1; public bool Covered, Bold; public string Font, Color, Fill; public bool Italic; public double Size, L = double.NaN, R, Before, After; public Align Align; }
public class TextRun { public string Text, Font, Color; public bool Bold, Italic, Underline, Caps, Super, PageNumber; public double Size, Spread; }
public abstract class Block { public double Y; }
public enum Align { Left, Center, Right }
public class Para : Block { public List<string> Lines = []; public string Text; public int Heading; public bool Bold; public List<TextRun> Runs = []; public Align Align; public double Indent, Before, Hang, LineHeight, RightIndent; public bool Exact, Justify; public List<double> Tabs = []; public double Top, End, RuleGap, After; public string Rule; public bool Fitted; public List<Float> Floats = []; }
/// <summary>Starts a page, or a part of one with its own columns, at its real size and margins.</summary>
public class Sheet : Block { public int PageStart = int.MinValue; public double W, H, Left, Right, Top, Bottom, Gap; public int Columns = 1; public bool Same; public List<Float> Floats = []; }
public class ColumnBreak : Block;
public class Table : Block { public List<Cell[]> Rows = []; public double[] Widths, Heights; public bool Ruled, Exact; public double X, Before; }
public class Picture : Block { public byte[] Data; public double W, H; }
public class PageBreak : Block;

public class Line
{
    public List<Word> Words = [];
    public double X => Words.Min(w => w.X); public double R => Words.Max(w => w.R);
    public double Y => Words.Min(w => w.Y); public double B => Words.Max(w => w.B);
    public double Size => Words.Select(w => w.Size).OrderBy(x => x).ElementAt(Words.Count / 2);
    public string Text => string.Join(" ", Words.Select(w => w.Text));
    /// <summary>Splits the line wherever there is a wide gap.</summary>
    public List<Line> Cells()
    {
        var r = new List<Line> { new() }; double gap = Size * 1.05;
        foreach (var w in Words)
        {
            if (r[^1].Words.Count > 0 && w.X - r[^1].Words[^1].R > gap) r.Add(new());
            r[^1].Words.Add(w);
        }
        return r;
    }
}

public static class Layout
{
    public static List<Line> Lines(IEnumerable<Word> words)
    {
        var lines = new List<Line>();
        foreach (var w in words.OrderBy(w => w.CY))
        {
            Line best = null; double bd = double.MaxValue;
            for (int i = lines.Count - 1; i >= 0 && i >= lines.Count - 6; i--)
            {
                // compare with the horizontally closest word so slightly tilted scans stay on one line
                var near = lines[i].Words.MinBy(o => Math.Max(0, Math.Max(o.X - w.R, w.X - o.R)));
                double d = Math.Abs(near.CY - w.CY), h = Math.Max(near.B - near.Y, w.B - w.Y);
                bool overlaps = lines[i].Words.Any(o => Math.Min(o.R, w.R) - Math.Max(o.X, w.X) > 0.4 * Math.Min(o.R - o.X, w.R - w.X));
                if (d < h * 0.5 && !overlaps && d < bd) { best = lines[i]; bd = d; }
            }
            if (best == null) lines.Add(best = new());
            best.Words.Add(w);
        }
        foreach (var l in lines) l.Words.Sort((a, b) => a.X.CompareTo(b.X));
        return lines.OrderBy(l => l.Y).ToList();
    }

    /// <summary>Text from a picture keeps its line breaks, because people compare it with the picture.</summary>
    public static string PlainText(PageWords page) => PlainText(page, page.Ocr);
    public static string PlainText(PageWords page, bool keepLines)
    {
        var sb = new System.Text.StringBuilder();
        foreach (var b in Blocks(page))
            if (b is Para p) sb.AppendLine(keepLines && p.Lines.Count > 0 ? string.Join(Environment.NewLine, p.Lines) : p.Text).AppendLine();
            else if (b is Table t) { foreach (var r in t.Rows) sb.AppendLine(string.Join("\t", r.Select(c => c.Text)).TrimEnd()); sb.AppendLine(); }
        return sb.ToString().TrimEnd();
    }

    public static List<Block> Blocks(PageWords page)
    {
        var grids = Grids(page, out var rest); if (grids.Count == 0) return Flow(page, page.Words, page.Images);
        // text above, between and below ruled tables is handled on its own
        var all = new List<Block>(); double top = double.MinValue;
        foreach (var g in grids.OrderBy(g => g.Y).Append(null))
        {
            double end = g?.Y ?? double.MaxValue; var w = rest.Where(x => x.CY >= top && x.CY < end).ToList(); var im = page.Images.Where(x => x.Y >= top && x.Y < end).ToList(); all.AddRange(Flow(page, w, im)); if (g != null) { all.Add(g); top = g.Y; }
        }
        return all;
    }

    /// <summary>Rebuilds tables from their drawn lines, including merged cells and text that wraps inside a cell.</summary>
    internal static List<Table> Grids(PageWords page, out List<Word> rest)
    {
        rest = page.Words; var tables = new List<Table>(); if (page.Rules.Count < 4 || page.Words.Count == 0) return tables; double tol = Math.Max(2.5, page.Words.Select(w => w.Size).OrderBy(x => x).ElementAt(page.Words.Count / 2) * .3);
        var left = page.Rules.Take(6000).ToList(); var groups = new List<List<Rule>>();
        while (left.Count > 0)
        {   // lines that touch belong to the same table
            var g = new List<Rule> { left[^1] }; left.RemoveAt(left.Count - 1);
            for (int i = 0; i < g.Count; i++) { var a = g[i]; for (int j = left.Count - 1; j >= 0; j--) { var b = left[j]; bool hit = a.Horizontal != b.Horizontal ? b.At >= a.From - tol && b.At <= a.To + tol && a.At >= b.From - tol && a.At <= b.To + tol : Math.Abs(a.At - b.At) < tol && b.From <= a.To + tol && b.To >= a.From - tol; if (hit) { g.Add(b); left.RemoveAt(j); } } }
            groups.Add(g);
        }
        List<double> Snap(IEnumerable<double> v) { var r = new List<double>(); int n = 0; foreach (var x in v.OrderBy(x => x)) if (r.Count > 0 && x - r[^1] < tol * 1.6) { n++; r[^1] += (x - r[^1]) / n; } else { r.Add(x); n = 1; } return r; }
        var taken = new HashSet<Word>();
        foreach (var g in groups)
        {
            var hs = g.Where(r => r.Horizontal).ToList(); var vs = g.Where(r => !r.Horizontal).ToList(); var ys = Snap(hs.Select(r => r.At)); var xs = Snap(vs.Select(r => r.At)); int R = ys.Count - 1, C = xs.Count - 1; if (R < 1 || C < 2 || R * C < 4 || R > 2000 || C > 100) continue;
            // a real line runs from one row line to the next; the stem of a tall letter does not
            if (page.Ocr) { xs.RemoveAll(x => !Enumerable.Range(0, R).Any(r => vs.Where(v => Math.Abs(v.At - x) < tol * 1.6).Sum(v => Math.Max(0, Math.Min(v.To, ys[r + 1]) - Math.Max(v.From, ys[r]))) > (ys[r + 1] - ys[r]) * .7)); double Sum(double x) => vs.Where(v => Math.Abs(v.At - x) < tol * .8).Sum(v => v.To - v.From); for (int i = xs.Count - 1; i > 0; i--) if (xs[i] - xs[i - 1] < tol * 2.2 && Math.Max(Sum(xs[i]), Sum(xs[i - 1])) > Math.Min(Sum(xs[i]), Sum(xs[i - 1])) * 3) xs.RemoveAt(Sum(xs[i]) < Sum(xs[i - 1]) ? i : i - 1); C = xs.Count - 1; if (C < 1) continue; }
            // an outer line that is too faint shows where the other lines stop
            double Edge(IEnumerable<double> v) { var l = v.OrderBy(x => x).ToList(); return l[l.Count / 2]; } var wide = hs.Where(r => r.To - r.From > (xs[^1] - xs[0]) * .9).ToList(); if (wide.Count >= 3) { double a = Edge(wide.Select(r => r.From)), b = Edge(wide.Select(r => r.To)); if (xs[0] - a > tol * 3) xs.Insert(0, a); if (b - xs[^1] > tol * 3) xs.Add(b); C = xs.Count - 1; }
            bool Covers(List<Rule> l, double at, double a, double b) { double got = 0; foreach (var r in l) if (Math.Abs(r.At - at) < tol * 1.6) got += Math.Max(0, Math.Min(r.To, b) - Math.Max(r.From, a)); return got > (b - a) * .5; }
            var inside = page.Words.Where(w => !taken.Contains(w) && w.CY > ys[0] && w.CY < ys[^1] && (w.X + w.R) / 2 > xs[0] && (w.X + w.R) / 2 < xs[^1]).ToList(); if (inside.Count < 2) continue;
            var owner = new (int, int)[R, C]; for (int r = 0; r < R; r++) for (int c = 0; c < C; c++) owner[r, c] = (-1, -1); var cells = new Cell[R][]; for (int r = 0; r < R; r++) cells[r] = Enumerable.Range(0, C).Select(_ => new Cell()).ToArray();
            // coloured heading rows often hide the lines between the headings
            bool Apart(int r, int c) => (r + 1 < R && Covers(vs, xs[c], ys[r + 1], ys[r + 2]) || r > 0 && Covers(vs, xs[c], ys[r - 1], ys[r])) && inside.Where(w => w.CY > ys[r] && w.CY < ys[r + 1]).ToList() is var q && !q.Any(w => w.X < xs[c] - tol * .5 && w.R > xs[c] + tol * .5) && q.Any(w => w.X >= xs[c] - tol && w.X < xs[c + 1]) && q.Any(w => w.R <= xs[c] + tol && w.R > xs[c - 1]);
            for (int r = 0; r < R; r++) for (int c = 0; c < C; c++)
                {
                    if (owner[r, c].Item1 >= 0) continue; int c2 = c, r2 = r; while (c2 + 1 < C && owner[r, c2 + 1].Item1 < 0 && !Covers(vs, xs[c2 + 1], ys[r], ys[r + 1]) && !Apart(r, c2 + 1)) c2++;
                    while (r2 + 1 < R && Enumerable.Range(c, c2 - c + 1).All(q => owner[r2 + 1, q].Item1 < 0 && !Covers(hs, ys[r2 + 1], xs[q], xs[q + 1])) && Enumerable.Range(c + 1, c2 - c).All(q => !Covers(vs, xs[q], ys[r2 + 1], ys[r2 + 2]))) r2++;
                    for (int a = r; a <= r2; a++) for (int b = c; b <= c2; b++) { owner[a, b] = (r, c); if (a != r || b != c) cells[a][b].Covered = true; } cells[r][c].ColSpan = c2 - c + 1; cells[r][c].RowSpan = r2 - r + 1;
                }
            if (cells.SelectMany(x => x).Count(x => !x.Covered) < 4) continue;
            var put = new Dictionary<(int, int), List<Word>>(); foreach (var w in inside) { int r = ys.FindLastIndex(y => y <= w.CY), c = xs.FindLastIndex(x => x <= (w.X + w.R) / 2); var o = owner[Math.Clamp(r, 0, R - 1), Math.Clamp(c, 0, C - 1)]; if (!put.TryGetValue(o, out var l)) put[o] = l = []; l.Add(w); taken.Add(w); }
            var t = new Table { Y = ys[0], Ruled = true, X = xs[0], Widths = [.. Enumerable.Range(0, C).Select(i => xs[i + 1] - xs[i])], Heights = [.. Enumerable.Range(0, R).Select(i => ys[i + 1] - ys[i])] };
            for (int r = 0; r < R; r++)
            {
                var text = Enumerable.Range(0, C).Select(c => put.TryGetValue((r, c), out var l) ? Lines(l) : []).ToArray(); var full = text.Where(x => x.Count > 0).ToList(); int n = full.Count == 0 ? 1 : full[0].Count;
                // some tables only draw a frame: many lines per cell, equal in every column, are really separate rows
                if (n > 2 && full.Count >= 2 && full.All(f => f.Count == n) && cells[r].All(c => c.ColSpan == 1 && c.RowSpan == 1 && !c.Covered)) { for (int i = 0; i < n; i++) t.Rows.Add([.. text.Select(x => x.Count == 0 ? new Cell() : Make(new Cell(), [x[i]]))]); continue; }
                for (int c = 0; c < C; c++) if (text[c].Count > 0) Make(cells[r][c], text[c]); t.Rows.Add(cells[r]);
            }
            tables.Add(t);
        }
        if (taken.Count > 0) rest = page.Words.Where(w => !taken.Contains(w)).ToList(); return tables;
        static Cell Make(Cell c, List<Line> l) { c.Text = string.Join(" ", l.Select(x => x.Text)); c.Conf = l.SelectMany(x => x.Words).Min(w => w.Conf); c.Bold = l.All(x => x.Words.All(w => w.Bold)); c.Font = l[0].Words[0].Font; c.Size = c.Font == null ? 0 : Math.Round(l[0].Words[0].Size * 2) / 2; Look(c, l.SelectMany(x => x.Words).ToList()); return c; }
    }

    static List<Block> Flow(PageWords page, List<Word> words, List<(byte[] Data, double Y, double W, double H)> images)
    {
        var outp = new List<Block>(); var lines = Lines(words);
        if (lines.Count > 0)
        {
            double body = lines.SelectMany(l => l.Words).Select(w => w.Size).OrderBy(x => x).ElementAt(words.Count / 2);
            var multi = lines.Select(l => l.Cells().Count > 1).ToArray(); var buf = new List<Line>(); int i = 0;
            while (i < lines.Count)
            {
                if (!multi[i]) { buf.Add(lines[i++]); continue; }
                int j = i, last = i;
                while (j + 1 < lines.Count && lines[j + 1].Y - lines[j].B < Math.Max(body, lines[j].Size) * 2.6)
                {
                    j++;
                    if (multi[j]) last = j; else if (j - last > 2) break;
                }
                var run = lines.GetRange(i, last - i + 1);
                var cols = run.Count(l => l.Cells().Count > 1) >= 2 ? Columns(run) : [];
                if (cols.Count < 2) { buf.AddRange(run); i = last + 1; continue; }
                Paragraphs(buf, body, outp, page); buf.Clear();
                var grid = Heads(run.Select(l => Row(l, cols)).ToList());
                double AvgLen(int c) => grid.Where(r => r[c].Text != "").Select(r => (double)r[c].Text.Length).DefaultIfEmpty(0).Average();
                if (cols.Count == 2 && grid[0].Length == 2 && AvgLen(0) > 28 && AvgLen(1) > 28)
                {   // newspaper-style text columns, not a table
                    for (int c = 0; c < 2; c++)
                    {
                        double mid = (cols[0].Item2 + cols[1].Item1) / 2; int cc = c;
                        Paragraphs(Lines(run.SelectMany(l => l.Words).Where(w => ((w.X + w.R) / 2 > mid) == (cc == 1))), body, outp, null);
                    }
                }
                else outp.Add(new Table { Rows = grid, Y = run[0].Y, Widths = grid[0].Length < cols.Count ? null : [.. cols.Select((c, n) => (n + 1 < cols.Count ? cols[n + 1].Item1 : c.Item2 + body) - c.Item1)] });
                i = last + 1;
            }
            Paragraphs(buf, body, outp, page);
        }
        foreach (var im in images)
        {
            int at = outp.FindIndex(b => b.Y > im.Y); var pic = new Picture { Data = im.Data, W = im.W, H = im.H, Y = im.Y };
            if (at < 0) outp.Add(pic); else outp.Insert(at, pic);
        }
        return outp;
    }

    /// <summary>Finds columns as the stretches between vertical gutters that almost no cell crosses.</summary>
    public static List<(double, double)> Columns(List<Line> run)
    {
        var cells = run.Select(l => l.Cells()).Where(c => c.Count > 1).ToList();
        int allow = cells.Count / 10; var iv = cells.SelectMany(c => c).Select(c => (A: c.X, B: c.R)).ToList();
        var ev = iv.Select(v => (X: v.A, D: 1)).Concat(iv.Select(v => (X: v.B, D: -1))).OrderBy(e => e.X).ThenBy(e => -e.D).ToList();
        double min = run.SelectMany(l => l.Words).Select(w => w.Size).Average() * 0.35;
        var cols = new List<(double, double)>(); int cov = 0; double start = double.NaN, end = 0;
        foreach (var e in ev)
        {
            int before = cov; cov += e.D;
            if (before <= allow && cov > allow)
            {
                if (double.IsNaN(start)) start = e.X;
                else if (e.X - end > min) { cols.Add((start, end)); start = e.X; }
            }
            else if (before > allow && cov <= allow) end = e.X;
        }
        if (!double.IsNaN(start)) cols.Add((start, end));
        return cols;
    }

    /// <summary>A heading that stands left of the amounts below it can look like a column of its own: it goes back above them.</summary>
    static List<Cell[]> Heads(List<Cell[]> rows)
    {
        if (rows.Count < 3) return rows; int first = rows.FindIndex(r => r.Count(c => c.Text != "") >= 3); if (first < 0 || rows.Count - first < 3) return rows; bool Has(int r, int c) => rows[r][c].Text != "";
        for (int c = rows[0].Length - 2; c >= 0; c--)
        {   // Debit and Credit both have a heading, so they are never joined
            if (Has(first, c) == Has(first, c + 1) || Enumerable.Range(0, rows.Count).Any(r => Has(r, c) && Has(r, c + 1))) continue; int q = Has(first, c) ? c : c + 1; if (rows[first][q].Text.Any(char.IsDigit)) continue;
            foreach (var r in rows) if (r[c].Text == "") r[c] = r[c + 1]; int gone = c + 1; rows = [.. rows.Select(r => r.Where((_, i) => i != gone).ToArray())];
        }
        return rows;
    }
    internal static Cell[] Row(Line l, List<(double A, double B)> cols)
    {
        var r = cols.Select(_ => new Cell()).ToArray();
        foreach (var c in l.Cells())
        {
            int k = 0; double best = double.MinValue;
            for (int i = 0; i < cols.Count; i++)
            {
                double ov = Math.Min(c.R, cols[i].B) - Math.Max(c.X, cols[i].A);
                if (ov > 0 && best > 0) continue;      // a wide cell belongs to the first column it touches
                if (ov > best) { best = ov; k = i; }
            }
            r[k].Text = (r[k].Text + " " + c.Text).Trim(); r[k].Conf = Math.Min(r[k].Conf, c.Words.Min(w => w.Conf)); r[k].Bold = c.Words.All(w => w.Bold); r[k].Font = c.Words[0].Font; r[k].Size = r[k].Font == null ? 0 : Math.Round(c.Words[0].Size * 2) / 2; Look(r[k], c.Words);
        }
        return r;
    }
    static void Look(Cell c, List<Word> w) { double a = w.Min(x => x.X), b = w.Max(x => x.R); if (double.IsNaN(c.L)) { c.L = a; c.R = b; c.Italic = w.All(x => x.Italic); c.Color = w.All(x => x.Color == w[0].Color) ? w[0].Color : null; } else { c.L = Math.Min(a, c.L); c.R = Math.Max(b, c.R); } }

    internal static readonly Regex Bullet = new(@"^([•●▪◦‣\-–*]|\(?\d{1,2}[.)]|\(?[a-z][.)])(\s|$)");
    static void Paragraphs(List<Line> lines, double body, List<Block> outp, PageWords page)
    {
        if (lines.Count == 0) return;
        double right = lines.Max(l => l.R), left = lines.Min(l => l.X); Line prev = null; Para cur = null; double pl = page == null ? left : Math.Min(left, page.Words.Min(w => w.X)), pr = page == null ? right : Math.Max(right, page.Words.Max(w => w.R)), mid = (pl + pr) / 2;
        foreach (var l in lines)
        {
            int h = l.Text.Length < 120 && l.Words.Count > 0 ? l.Size > body * 1.7 ? 1 : l.Size > body * 1.35 ? 2 : l.Size > body * 1.15 && l.Words.All(w => w.Bold) ? 3 : 0 : 0;
            var al = Align.Left; double lw = l.R - l.X; if (l.X - pl > body * 1.5 && lw < (pr - pl) * .9) { if (Math.Abs((l.X + l.R) / 2 - mid) < body) al = Align.Center; else if (page != null && pr - l.R < body * .5 && l.X > mid) al = Align.Right; }
            bool join = cur != null && cur.Heading == h && l.Y - prev.B < prev.Size * 0.85 && Math.Abs(l.Size - prev.Size) < body * 0.2
                && !Bullet.IsMatch(l.Text) && (h > 0 || prev.R > left + (right - left) * 0.72 || al == Align.Center && cur.Align == al && page is { Ocr: false }) && al == cur.Align && (l.Words[0].Bold == prev.Words[^1].Bold || prev.R > left + (right - left) * .9);
            if (join) cur.Text = cur.Text.EndsWith('-') && char.IsLower(l.Text[0]) ? cur.Text[..^1] + l.Text : cur.Text + " " + l.Text;
            else outp.Add(cur = new Para { Text = l.Text, Heading = h, Bold = l.Words.All(w => w.Bold), Y = l.Y, Align = al, Indent = al == Align.Left && l.X - pl > body * 1.2 ? l.X - pl : 0, Before = prev == null ? 0 : Math.Clamp(l.Y - prev.B - body * .35, 0, 60) });
            cur.Lines.Add(l.Text);
            if (join) { cur.Bold &= l.Words.All(w => w.Bold); if (cur.Runs.Count > 0) { var last = cur.Runs[^1]; last.Text = last.Text.EndsWith('-') && char.IsLower(l.Text[0]) ? last.Text[..^1] : last.Text + " "; } }
            if (page is not { Ocr: true }) for (int i = 0; i < l.Words.Count; i++)
                {
                    var w = l.Words[i]; double size = Math.Round(w.Size * 2) / 2; var r = cur.Runs.Count > 0 ? cur.Runs[^1] : null; string sp = i > 0 ? " " : "";
                    if (r != null && r.Bold == w.Bold && r.Italic == w.Italic && r.Color == w.Color && r.Font == w.Font && Math.Abs(r.Size - size) < 1) r.Text += sp + w.Text; else { if (r != null && sp != "") r.Text += sp; cur.Runs.Add(new TextRun { Text = w.Text, Bold = w.Bold, Italic = w.Italic, Color = w.Color, Font = w.Font, Size = size }); }
                }
            prev = l;
        }
    }
}
