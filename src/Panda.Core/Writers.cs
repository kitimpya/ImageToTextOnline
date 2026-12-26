using System.Globalization;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using ClosedXML.Excel;
using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Wordprocessing;
using ImageMagick;
using A = DocumentFormat.OpenXml.Drawing;
using DW = DocumentFormat.OpenXml.Drawing.Wordprocessing;
using PIC = DocumentFormat.OpenXml.Drawing.Pictures;
using WRun = DocumentFormat.OpenXml.Wordprocessing.Run;
using WTable = DocumentFormat.OpenXml.Wordprocessing.Table;
namespace Panda.Core;

public static class DocxWriter
{
    public static void Write(string path, IEnumerable<Block> blocks)
    {
        blocks = [.. blocks]; bool exact = blocks.Any(b => b is Sheet); var usual = blocks.OfType<Para>().SelectMany(p => p.Runs).Where(r => r.Font != null).GroupBy(r => (r.Font, r.Size)).OrderByDescending(g => g.Sum(r => r.Text.Length)).Select(g => g.Key).FirstOrDefault(); string font = exact && usual.Font != null ? usual.Font : "Calibri"; Sheet sheet = null; List<Float> waiting = []; Paragraph lastPar = null;
        using var d = WordprocessingDocument.Create(path, WordprocessingDocumentType.Document);
        var main = d.AddMainDocumentPart(); var body = new Body(); main.Document = new Document(body);
        var st = main.AddNewPart<StyleDefinitionsPart>(); var styles = new Styles(new DocDefaults(new RunPropertiesDefault(new RunPropertiesBaseStyle(new RunFonts { Ascii = font, HighAnsi = font, ComplexScript = "Arial" }, new FontSize { Val = exact && usual.Size > 0 ? ((int)(usual.Size * 2)).ToString() : "22" })), new ParagraphPropertiesDefault(new ParagraphPropertiesBaseStyle(exact ? new SpacingBetweenLines { After = "0", Line = "240", LineRule = LineSpacingRuleValues.Auto } : new SpacingBetweenLines { After = "140", Line = "264", LineRule = LineSpacingRuleValues.Auto }))));
        styles.Append(new Style(new StyleName { Val = "Normal" }) { Type = StyleValues.Paragraph, StyleId = "Normal", Default = true });
        for (int i = 1; i <= 3; i++)
            styles.Append(new Style(new StyleName { Val = "heading " + i }, new BasedOn { Val = "Normal" }, new NextParagraphStyle { Val = "Normal" }, new StyleParagraphProperties(new KeepNext(), new SpacingBetweenLines { Before = "240", After = "80" }, new OutlineLevel { Val = i - 1 }), new StyleRunProperties(new Bold(), new FontSize { Val = (40 - i * 5).ToString() })) { Type = StyleValues.Paragraph, StyleId = "Heading" + i });
        st.Styles = styles; uint id = 1; bool brk = false, turn = false, numbered = false; var made = new List<(int Side, double Tall, string Words, string Id)>();
        foreach (var b in blocks)
        {
            if (b is PageBreak) { brk = true; continue; }
            if (brk) { body.Append(new Paragraph(new WRun(new Break { Type = BreakValues.Page }))); brk = false; }
            switch (b)
            {
                case Sheet s: Close(); sheet = s; if (!s.Same) waiting = [.. s.Floats.Where(f => f.Band == 0)]; break;
                case ColumnBreak: turn = true; break;
                case Para { Exact: true } p: body.Append(lastPar = Exactly(p)); if (turn) { lastPar.InsertAfter(new WRun(new Break { Type = BreakValues.Column }), lastPar.ParagraphProperties); turn = false; } foreach (var f in p.Floats) lastPar.Append(Place(main, f)); Floating(lastPar); break;
                case Table { Exact: true } t: Gap(t.Before); body.Append(Grid(t)); lastPar = null; break;
                case Para p:
                    var pp = new ParagraphProperties(); if (p.Heading > 0) pp.ParagraphStyleId = new ParagraphStyleId { Val = "Heading" + p.Heading };
                    if (p.Before > 0 && p.Heading == 0) pp.SpacingBetweenLines = new SpacingBetweenLines { Before = ((int)(p.Before * 20)).ToString(), After = "60" }; if (p.Indent > 0) pp.Indentation = new Indentation { Left = ((int)(p.Indent * 20)).ToString() }; if (p.Align != Align.Left) pp.Justification = new Justification { Val = p.Align == Align.Center ? JustificationValues.Center : JustificationValues.Right };
                    var par = new Paragraph(pp); var runs = p.Runs.Count > 0 ? p.Runs : [new TextRun { Text = p.Text, Bold = p.Bold && p.Heading == 0 }];
                    foreach (var q in runs)
                    {
                        var rp = new RunProperties(); if (q.Font != null) rp.Append(new RunFonts { Ascii = q.Font, HighAnsi = q.Font, ComplexScript = q.Font }); if (q.Bold) rp.Append(new Bold()); else if (p.Heading > 0 && q.Size > 0) rp.Append(new Bold { Val = false }); if (q.Italic) rp.Append(new Italic()); if (q.Color != null) rp.Append(new Color { Val = q.Color }); if (q.Size > 0) rp.Append(new FontSize { Val = ((int)Math.Clamp(q.Size * 2, 8, 400)).ToString() });
                        var run = new WRun(); if (rp.HasChildren) run.RunProperties = rp; var ls = Clean(q.Text).Split('\n'); for (int i = 0; i < ls.Length; i++) { if (i > 0) run.Append(new Break()); run.Append(new Text(ls[i]) { Space = SpaceProcessingModeValues.Preserve }); } par.Append(run);
                    }
                    body.Append(par); break;
                case Table t:
                    int cols = t.Rows.Max(r => r.Length);
                    T Bd<T>() where T : BorderType, new() => new() { Val = BorderValues.Single, Size = 4, Color = "BFC5CE" };
                    double tw = t.Widths?.Sum() ?? 0; int W(int c) => tw > 0 && c < t.Widths.Length ? Math.Max(200, (int)(t.Widths[c] / tw * 9600)) : 9600 / cols;
                    var wt = new WTable(new TableProperties(new TableWidth { Width = "5000", Type = TableWidthUnitValues.Pct }, new TableBorders(Bd<TopBorder>(), Bd<LeftBorder>(), Bd<BottomBorder>(), Bd<RightBorder>(), Bd<InsideHorizontalBorder>(), Bd<InsideVerticalBorder>())), new TableGrid(Enumerable.Range(0, cols).Select(c => new GridColumn { Width = W(c).ToString() })));
                    var down = new Dictionary<int, (int Left, int Span)>();   // cells that continue from the row above
                    foreach (var r in t.Rows)
                    {
                        var tr = new TableRow(new TableRowProperties(new CantSplit()));
                        for (int c = 0; c < cols;)
                        {
                            var cell = c < r.Length ? r[c] : new Cell(); var tp = new TableCellProperties(); int span = Math.Max(1, cell.ColSpan); bool go = down.TryGetValue(c, out var d2); if (go) { span = d2.Span; if (d2.Left <= 1) down.Remove(c); else down[c] = (d2.Left - 1, span); } tp.Append(new TableCellWidth { Width = Enumerable.Range(c, Math.Min(span, cols - c)).Sum(W).ToString(), Type = TableWidthUnitValues.Dxa }); if (span > 1) tp.Append(new GridSpan { Val = span });
                            if (go) tp.Append(new VerticalMerge()); else if (cell.RowSpan > 1) { tp.Append(new VerticalMerge { Val = MergedCellValues.Restart }); down[c] = (cell.RowSpan - 1, span); }
                            var wr = new WRun(new Text(go ? "" : Clean(cell.Text)) { Space = SpaceProcessingModeValues.Preserve }); if (cell.Bold || cell.Font != null || cell.Size > 0) { var rp = new RunProperties(); if (cell.Font != null) rp.Append(new RunFonts { Ascii = cell.Font, HighAnsi = cell.Font, ComplexScript = cell.Font }); if (cell.Bold) rp.Append(new Bold()); if (cell.Size > 0) rp.Append(new FontSize { Val = ((int)Math.Clamp(cell.Size * 2, 8, 200)).ToString() }); wr.RunProperties = rp; } tr.Append(new TableCell(tp, new Paragraph(new ParagraphProperties(new SpacingBetweenLines { Before = "40", After = "40" }), wr))); c += span;
                        }
                        wt.Append(tr);
                    }
                    body.Append(wt, new Paragraph()); break;
                case Picture pic: Add(main, body, pic, id++); break;
            }
        }
        if (exact) { if (lastPar == null) body.Append(lastPar = Tiny()); Floating(lastPar); body.Append(Section(sheet)); main.Document.Save(); return; }
        body.Append(new SectionProperties(new PageSize { Width = 11906, Height = 16838 }, new PageMargin { Top = 1134, Bottom = 1134, Left = 1134, Right = 1134, Header = 600, Footer = 600, Gutter = 0 }));
        main.Document.Save();

        // ---------- pages that keep their look ----------
        static string Tw(double pt) => ((int)Math.Round(pt * 20)).ToString();
        Paragraph Tiny(double h = 1) => new(new ParagraphProperties(new SpacingBetweenLines { Before = "0", After = "0", Line = Tw(Math.Max(1, h)), LineRule = LineSpacingRuleValues.Exact }));
        void Gap(double h) { if (lastPar?.ParagraphProperties is { } q) { if (h > .5) (q.SpacingBetweenLines ??= new()).After = Tw(h); } else if (h > .5 || body.LastChild is WTable) body.Append(Tiny(h)); }
        static bool Alike(string a, string b) { if (a == b) return true; var x = a.ToLowerInvariant().Split(' ', StringSplitOptions.RemoveEmptyEntries); var y = b.ToLowerInvariant().Split(' ', StringSplitOptions.RemoveEmptyEntries); static string Digits(string[] v) => string.Join(' ', v.Where(t => t.Any(char.IsDigit)).Order()); return x.Length > 0 && y.Length > 0 && Digits(x) == Digits(y) && x.Intersect(y).Count() * 2.0 / (x.Distinct().Count() + y.Distinct().Count()) > .7; }
        WRun Place(OpenXmlPart to, Float f) { if (f.Data != null) return new WRun(new Drawing(Anchor(to, f, id++))); uint n = id; id += (uint)(f.Layers?.Count ?? 0) + 1; var pic = new DocumentFormat.OpenXml.Wordprocessing.Picture(Shape(f, n));
            // the paragraphs are added as they are: read back from text, their left indent would get a name that Word does not know
            if (f.Lines != null) { var into = pic.Descendants<TextBoxContent>().First(); foreach (var q in f.Lines) into.Append(Exactly(q)); } return new WRun(pic); }
        void Floating(Paragraph to) { foreach (var f in waiting) to.Append(Place(main, f)); waiting = []; }
        void Close() { if (sheet == null) return; if (lastPar == null) body.Append(lastPar = Tiny()); Floating(lastPar); (lastPar.ParagraphProperties ??= new()).Append(Section(sheet)); lastPar = null; }
        // the words of a letterhead stand in one real table, a column for each block of text, over the coloured ground and the logo
        WTable Letterhead(List<Float> fs)
        {
            if (fs.Sum(f => f.Lines.Count) < 2) return null; var cols = new List<List<Float>>(); foreach (var f in fs.OrderBy(f => f.X)) { var to = cols.LastOrDefault(); if (to != null && f.X < to.Max(q => q.X + q.W * .88)) to.Add(f); else cols.Add([f]); }
            double top = Math.Max(.1, fs.Min(f => f.Y)), left = cols[0].Min(f => f.X); var X = cols.Select(c => c.Min(f => f.X)).ToList(); X.Add(cols[^1].Max(f => f.X + f.W)); var row = new TableRow(new TableRowProperties(new CantSplit()));
            for (int c = 0; c < cols.Count; c++)
            {
                var cell = new TableCell(new TableCellProperties(new TableCellWidth { Width = Tw(X[c + 1] - X[c]), Type = TableWidthUnitValues.Dxa })); double at = top;
                foreach (var f in cols[c].OrderBy(f => f.Y))
                {
                    double y = f.Y; bool first = true; foreach (var q in f.Lines)
                    {   // the next words may begin inside the last line of the words above: then their line is made lower, never less than the letters need
                        double size = q.Runs.Max(r => r.Size), high = q.LineHeight, foot = y + high; if (first && y < at) high = foot - at; if (high < size * .82) { if (foot - at < -size) return null; high = size * .82; }
                        var p = Exactly(new Para { Exact = true, Runs = q.Runs, Text = q.Text, Tabs = q.Tabs, LineHeight = high, Before = first ? Math.Max(0, y - at) : 0, Indent = q.Indent + f.X - X[c] }); cell.Append(p); at = first ? Math.Max(at, y) + high : at + high; y = foot; first = false;
                    }
                }
                row.Append(cell);
            }
            return new WTable(new TableProperties(new TablePositionProperties { LeftFromText = 0, RightFromText = 0, VerticalAnchor = VerticalAnchorValues.Page, HorizontalAnchor = HorizontalAnchorValues.Page, TablePositionX = (int)Math.Max(1, left * 20), TablePositionY = (int)Math.Max(1, top * 20) }, new TableWidth { Width = Tw(X[^1] - left), Type = TableWidthUnitValues.Dxa }, new TableLayout { Type = TableLayoutValues.Fixed }, new TableCellMarginDefault(new TableCellLeftMargin { Width = 0, Type = TableWidthValues.Dxa }, new TableCellRightMargin { Width = 0, Type = TableWidthValues.Dxa })), new TableGrid(cols.Select((_, c) => new GridColumn { Width = Tw(X[c + 1] - X[c]) })), row);
        }
        SectionProperties Section(Sheet s)
        {
            var sp = new SectionProperties(); if (!s.Same)
            {   // letterheads go into the real header of the page, so typing never moves them
                foreach (int side in new[] { 1, 2 })
                {   // pages with the same letterhead share it: change it once and it changes everywhere
                    var fs = s.Floats.Where(f => f.Band == side).OrderBy(f => f.Fill != null ? 0 : f.Lines != null ? 2 : 1).ToList(); string words = string.Join(" ", fs.Where(f => f.Lines != null).SelectMany(f => f.Lines).Select(q => string.Concat(q.Runs.Select(r => r.PageNumber ? "#" : r.Text)))); double tall = fs.Count == 0 ? 0 : fs.Max(f => f.Y + f.H) - fs.Min(f => f.Y); var like = made.FirstOrDefault(q => q.Side == side && (fs.Count == 0 ? q.Tall == 0 : q.Tall > 0 && Math.Abs(q.Tall - tall) < tall * .12 && Alike(q.Words, words))); string rid = like.Id;
                    if (rid == null)
                    {
                        OpenXmlPart part = side == 1 ? main.AddNewPart<HeaderPart>() : main.AddNewPart<FooterPart>(); var par = Tiny(); var laid = side == 1 ? Letterhead([.. fs.Where(f => f.Lines != null)]) : null; foreach (var f in fs) if (laid == null || f.Lines == null) par.Append(Place(part, f)); if (part is HeaderPart hp) { hp.Header = laid == null ? new Header(par) : new Header(par, laid, Tiny()); hp.Header.Save(); } else { var fp = (FooterPart)part; fp.Footer = new Footer(par); fp.Footer.Save(); } rid = main.GetIdOfPart(part); made.Add((side, tall, words, rid));
                    }
                    sp.Append(side == 1 ? new HeaderReference { Type = HeaderFooterValues.Default, Id = rid } : new FooterReference { Type = HeaderFooterValues.Default, Id = rid });
                }
            }
            sp.Append(new SectionType { Val = s.Same ? SectionMarkValues.Continuous : SectionMarkValues.NextPage }, new PageSize { Width = (uint)Math.Clamp(s.W * 20, 1440, 31680), Height = (uint)Math.Clamp(s.H * 20, 1440, 31680), Orient = s.W > s.H ? PageOrientationValues.Landscape : PageOrientationValues.Portrait }, new PageMargin { Top = (int)(s.Top * 20), Bottom = (int)(s.Bottom * 20), Left = (uint)(s.Left * 20), Right = (uint)(s.Right * 20), Header = 0, Footer = 0, Gutter = 0 });
            if (!numbered && !s.Same && s.PageStart is > -1000 and < 5000 && s.PageStart != 1) { sp.Append(new PageNumberType { Start = s.PageStart }); } if (!s.Same) numbered = true; if (s.Columns > 1) sp.Append(new Columns { ColumnCount = (short)s.Columns, Space = Tw(s.Gap), EqualWidth = true }); return sp;
        }
        Paragraph Exactly(Para p)
        {
            var pp = new ParagraphProperties(); if (p.Tabs.Count > 0 || p.Hang > 0) pp.Append(new Tabs(p.Tabs.Append(p.Hang > 0 ? p.Indent : -1).Where(x => x > 0).Distinct().OrderBy(x => x).Select(x => new TabStop { Val = TabStopValues.Left, Position = (int)(x * 20) })));
            if (p.Rule != null) pp.PrependChild(new ParagraphBorders(new BottomBorder { Val = BorderValues.Single, Size = 10, Space = (uint)Math.Round(p.RuleGap), Color = p.Rule })); pp.Append(new SpacingBetweenLines { Before = Tw(p.Before), After = Tw(p.After), Line = Tw(p.LineHeight), LineRule = LineSpacingRuleValues.Exact }); if (p.Indent > .5 || p.Hang != 0 || p.RightIndent != 0) { var ind = new Indentation { Left = Tw(p.Indent) }; if (p.Hang > 0) ind.Hanging = Tw(p.Hang); else if (p.Hang < 0) ind.FirstLine = Tw(-p.Hang); if (p.RightIndent != 0) ind.Right = Tw(p.RightIndent); pp.Append(ind); }
            if (p.Justify || p.Align != Align.Left) pp.Append(new Justification { Val = p.Justify ? JustificationValues.Both : p.Align == Align.Center ? JustificationValues.Center : JustificationValues.Right }); if (p.Heading > 0) pp.Append(new OutlineLevel { Val = p.Heading - 1 });
            var par = new Paragraph(pp); foreach (var q in p.Runs)
            {
                var rp = new RunProperties(); if (q.Font != null && q.Font != font) rp.Append(new RunFonts { Ascii = q.Font, HighAnsi = q.Font, ComplexScript = q.Font }); if (q.Bold) rp.Append(new Bold()); if (q.Italic) rp.Append(new Italic()); if (q.Caps) rp.Append(new SmallCaps()); if (q.Color != null) rp.Append(new Color { Val = q.Color }); if ((int)Math.Round(q.Spread * 20) is not 0 and var sp) rp.Append(new Spacing { Val = sp }); if (q.Size > 0 && Math.Abs(q.Size - usual.Size) > .1) rp.Append(new FontSize { Val = ((int)Math.Clamp(q.Size * 2, 4, 400)).ToString() }); if (q.Underline) rp.Append(new Underline { Val = UnderlineValues.Single }); if (q.Super) rp.Append(new VerticalTextAlignment { Val = VerticalPositionValues.Superscript });
                if (q.PageNumber) { var fr = new WRun(new Text(q.Text)); if (rp.HasChildren) fr.RunProperties = rp; par.Append(new SimpleField(fr) { Instruction = " PAGE " }); continue; } var run = new WRun(); if (rp.HasChildren) run.RunProperties = rp; var bits = Clean(q.Text).Split('\t'); for (int i = 0; i < bits.Length; i++) { if (i > 0) run.Append(new TabChar()); if (bits[i] != "") run.Append(new Text(bits[i]) { Space = SpaceProcessingModeValues.Preserve }); } par.Append(run);
            }
            return par;
        }
        static ParagraphProperties Inside(Cell c) { var pp = new ParagraphProperties(new SpacingBetweenLines { Before = "0", After = "0" }); if (c.Before > 0 || c.After > 0) pp.Append(new Indentation { Left = Tw(c.Before), Right = Tw(c.After) }); if (c.Align != Align.Left) pp.Append(new Justification { Val = c.Align == Align.Center ? JustificationValues.Center : JustificationValues.Right }); if (c.Text == "") pp.Append(new ParagraphMarkRunProperties(new FontSize { Val = "8" })); return pp; }
        WTable Grid(Table t)
        {
            int cols = t.Rows.Max(r => r.Length); double pad = t.Ruled ? 4 : 0; int Wd(int c) => c < t.Widths.Length ? Math.Max(120, (int)(t.Widths[c] * 20)) : 1000; T Bd<T>() where T : BorderType, new() => new() { Val = t.Ruled ? BorderValues.Single : BorderValues.None, Size = 4, Color = t.Ruled ? "444444" : "auto" };
            var wt = new WTable(new TableProperties(new TableWidth { Width = Enumerable.Range(0, cols).Sum(Wd).ToString(), Type = TableWidthUnitValues.Dxa }, new TableIndentation { Width = (int)((t.X) * 20), Type = TableWidthUnitValues.Dxa }, new TableBorders(Bd<TopBorder>(), Bd<LeftBorder>(), Bd<BottomBorder>(), Bd<RightBorder>(), Bd<InsideHorizontalBorder>(), Bd<InsideVerticalBorder>()), new TableLayout { Type = TableLayoutValues.Fixed }, new TableCellMarginDefault(new TableCellLeftMargin { Width = (short)(pad * 20), Type = TableWidthValues.Dxa }, new TableCellRightMargin { Width = (short)(pad * 20), Type = TableWidthValues.Dxa })), new TableGrid(Enumerable.Range(0, cols).Select(c => new GridColumn { Width = Wd(c).ToString() }))); var down = new Dictionary<int, (int Left, int Span)>();
            bool same = t.Heights != null && t.Heights.Length == t.Rows.Count; for (int ri = 0; ri < t.Rows.Count; ri++)
            {
                var r = t.Rows[ri]; var trp = new TableRowProperties(new CantSplit()); if (same) trp.Append(new TableRowHeight { Val = (uint)Math.Max(20, t.Heights[ri] * 20), HeightType = HeightRuleValues.AtLeast }); var tr = new TableRow(trp);
                for (int c = 0; c < cols;)
                {
                    var cell = c < r.Length ? r[c] : new Cell(); var tp = new TableCellProperties(); int span = Math.Max(1, cell.ColSpan); bool go = down.TryGetValue(c, out var d2); if (go) { span = d2.Span; if (d2.Left <= 1) down.Remove(c); else down[c] = (d2.Left - 1, span); } tp.Append(new TableCellWidth { Width = Enumerable.Range(c, Math.Min(span, cols - c)).Sum(Wd).ToString(), Type = TableWidthUnitValues.Dxa }); if (span > 1) tp.Append(new GridSpan { Val = span });
                    if (go) tp.Append(new VerticalMerge()); else if (cell.RowSpan > 1) { tp.Append(new VerticalMerge { Val = MergedCellValues.Restart }); down[c] = (cell.RowSpan - 1, span); } if (cell.Fill != null) tp.Append(new Shading { Val = ShadingPatternValues.Clear, Color = "auto", Fill = cell.Fill }); if (t.Ruled) tp.Append(new TableCellVerticalAlignment { Val = TableVerticalAlignmentValues.Center });
                    var rp = new RunProperties(); if (cell.Font != null && cell.Font != font) rp.Append(new RunFonts { Ascii = cell.Font, HighAnsi = cell.Font, ComplexScript = cell.Font }); if (cell.Bold) rp.Append(new Bold()); if (cell.Italic) rp.Append(new Italic()); if (cell.Color != null) rp.Append(new Color { Val = cell.Color }); if (cell.Size > 0) rp.Append(new FontSize { Val = ((int)Math.Clamp(cell.Size * 2, 8, 200)).ToString() }); var wr = new WRun(); if (rp.HasChildren) wr.RunProperties = rp; wr.Append(new Text(go ? "" : Clean(cell.Text)) { Space = SpaceProcessingModeValues.Preserve }); tr.Append(new TableCell(tp, new Paragraph(Inside(cell), wr))); c += span;
                }
                wt.Append(tr);
            }
            return wt;
        }
    }
    static DW.Anchor Anchor(OpenXmlPart to, Float f, uint id)
    {
        bool jpg = f.Data[0] == 0xFF; var kind = jpg ? ImagePartType.Jpeg : ImagePartType.Png; var part = to is HeaderPart h ? h.AddImagePart(kind) : to is FooterPart ft ? ft.AddImagePart(kind) : ((MainDocumentPart)to).AddImagePart(kind); part.FeedData(new MemoryStream(f.Data)); long cx = Math.Max(1, (long)(f.W * 12700)), cy = Math.Max(1, (long)(f.H * 12700));
        return new DW.Anchor(new DW.SimplePosition { X = 0, Y = 0 }, new DW.HorizontalPosition(new DW.PositionOffset(((long)(f.X * 12700)).ToString())) { RelativeFrom = DW.HorizontalRelativePositionValues.Page }, new DW.VerticalPosition(new DW.PositionOffset(((long)((f.Line ?? f.Y) * 12700)).ToString())) { RelativeFrom = f.Line != null ? DW.VerticalRelativePositionValues.Line : DW.VerticalRelativePositionValues.Page }, new DW.Extent { Cx = cx, Cy = cy }, new DW.EffectExtent { LeftEdge = 0, TopEdge = 0, RightEdge = 0, BottomEdge = 0 }, new DW.WrapNone(), new DW.DocProperties { Id = id, Name = "Picture " + id, Description = Clean(f.Alt) }, new DW.NonVisualGraphicFrameDrawingProperties(new A.GraphicFrameLocks { NoChangeAspect = true }),
            new A.Graphic(new A.GraphicData(new PIC.Picture(new PIC.NonVisualPictureProperties(new PIC.NonVisualDrawingProperties { Id = id, Name = "Picture " + id }, new PIC.NonVisualPictureDrawingProperties()), new PIC.BlipFill(new A.Blip { Embed = to.GetIdOfPart(part) }, new A.Stretch(new A.FillRectangle())), new PIC.ShapeProperties(new A.Transform2D(new A.Offset { X = 0, Y = 0 }, new A.Extents { Cx = cx, Cy = cy }), new A.PresetGeometry(new A.AdjustValueList()) { Preset = A.ShapeTypeValues.Rectangle }))) { Uri = "http://schemas.openxmlformats.org/drawingml/2006/picture" }))
        { DistanceFromTop = 0, DistanceFromBottom = 0, DistanceFromLeft = 0, DistanceFromRight = 0, SimplePos = false, RelativeHeight = id, BehindDoc = true, Locked = false, LayoutInCell = true, AllowOverlap = true };
    }
    /// <summary>A Word shape: a coloured area, a text box, or a drawing whose colours are separate parts of one group.
    /// It is written in the classic format, which every version of Word opens. The newer format needs a second copy for older versions, and Word can refuse the whole file.</summary>
    static string Shape(Float f, uint id)
    {
        static string N(double v) => v.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture); bool behind = f.Fill != null || f.Band == 0 && f.W * f.H > 40000; string alt = System.Security.SecurityElement.Escape(Clean(f.Alt ?? "")), kind = f.Lines != null ? "Text" : f.Fill != null ? "Background" : "Drawing";
        string place = $"id=\"{kind}{id}\" alt=\"{alt}\" style=\"position:absolute;margin-left:{N(f.X)}pt;margin-top:{N(f.Y)}pt;width:{N(Math.Max(.1, f.W))}pt;height:{N(Math.Max(.1, f.H))}pt;z-index:{(behind ? (long)id - 100000 : id)};mso-position-horizontal-relative:page;mso-position-vertical-relative:page\"", body;
        static string Path(Shapes.Layer l) { var sb = new StringBuilder(); foreach (var r in l.Rings) { sb.Append($"m{r[0].X},{r[0].Y}l"); sb.AppendJoin(',', r.Skip(1).Select(p => $"{p.X},{p.Y}")); sb.Append('x'); } return sb.Append('e').ToString(); }
        if (f.Lines != null) body = $"<v:rect {place} filled=\"f\" stroked=\"f\"><v:textbox inset=\"0,0,0,0\"><w:txbxContent></w:txbxContent></v:textbox></v:rect>";
        else if (f.Fill != null) body = $"<v:rect {place} fillcolor=\"#{f.Fill}\" stroked=\"f\"/>";
        else if (f.Layers.Count == 1) body = $"<v:shape {place} coordsize=\"{f.Wide},{f.Tall}\" path=\"{Path(f.Layers[0])}\" fillcolor=\"#{f.Layers[0].Color}\" stroked=\"f\"/>";
        else { uint n = id; body = $"<v:group {place} coordorigin=\"0,0\" coordsize=\"{f.Wide},{f.Tall}\">{string.Concat(f.Layers.Select(l => $"<v:shape id=\"Part{++n}\" style=\"position:absolute;left:0;top:0;width:{f.Wide};height:{f.Tall}\" coordsize=\"{f.Wide},{f.Tall}\" path=\"{Path(l)}\" fillcolor=\"#{l.Color}\" stroked=\"f\"/>"))}</v:group>"; }
        return $"<w:pict xmlns:w=\"http://schemas.openxmlformats.org/wordprocessingml/2006/main\" xmlns:v=\"urn:schemas-microsoft-com:vml\">{body}</w:pict>";
    }
    /// <summary>Removes characters that are not allowed inside Word files.</summary>
    static string Clean(string s) => new((s ?? "").Where(c => c >= ' ' || c is '\n' or '\t').ToArray());
    static void Add(MainDocumentPart main, Body body, Picture p, uint id)
    {
        bool jpg = p.Data[0] == 0xFF; var part = main.AddImagePart(jpg ? ImagePartType.Jpeg : ImagePartType.Png); part.FeedData(new MemoryStream(p.Data));
        double k = Math.Min(1, 480 / p.W); long w = (long)(p.W * k * 12700), h = (long)(p.H * k * 12700); if (h > 690L * 12700) { w = w * (690L * 12700) / h; h = 690L * 12700; }
        body.Append(new Paragraph(new WRun(new Drawing(new DW.Inline(new DW.Extent { Cx = w, Cy = h }, new DW.DocProperties { Id = id, Name = "Picture " + id },
            new A.Graphic(new A.GraphicData(new PIC.Picture(new PIC.NonVisualPictureProperties(new PIC.NonVisualDrawingProperties { Id = id, Name = "Picture " + id }, new PIC.NonVisualPictureDrawingProperties()),
                new PIC.BlipFill(new A.Blip { Embed = main.GetIdOfPart(part) }, new A.Stretch(new A.FillRectangle())),
                new PIC.ShapeProperties(new A.Transform2D(new A.Offset { X = 0, Y = 0 }, new A.Extents { Cx = w, Cy = h }), new A.PresetGeometry(new A.AdjustValueList()) { Preset = A.ShapeTypeValues.Rectangle })))
            { Uri = "http://schemas.openxmlformats.org/drawingml/2006/picture" })) { DistanceFromTop = 0, DistanceFromBottom = 0, DistanceFromLeft = 0, DistanceFromRight = 0 }))));
    }
}

public static class HtmlWriter
{
    public static string E(string s) => WebUtility.HtmlEncode(s ?? "");
    public static string Doc(string title, string body, string css = "") => $"<!DOCTYPE html>\n<html><head><meta charset=\"utf-8\"><meta name=\"viewport\" content=\"width=device-width\"><title>{E(title)}</title><style>body{{font:11pt/1.5 Calibri,Carlito,'Segoe UI',Arial,sans-serif;color:#111}}table{{border-collapse:collapse}}*{{-webkit-print-color-adjust:exact;print-color-adjust:exact}}{css}</style></head><body>{body}</body></html>";
    public static void Write(string path, string title, IEnumerable<Block> blocks)
    {
        var s = new StringBuilder();
        foreach (var b in blocks)
            switch (b)
            {
                case Para { Runs.Count: > 0 } p: string tg = p.Heading > 0 ? "h" + p.Heading : "p"; s.Append($"<{tg}{(p.Align == Align.Left ? p.Indent > 0 ? FormattableString.Invariant($" style=\"margin-left:{p.Indent:0}pt\"") : "" : p.Align == Align.Center ? " style=\"text-align:center\"" : " style=\"text-align:right\"")}>" + string.Concat(p.Runs.Select(q => { var h = E(q.Text); if (q.Italic) h = $"<i>{h}</i>"; if (q.Bold && p.Heading == 0) h = $"<b>{h}</b>"; return q.Color != null ? $"<span style=\"color:#{q.Color}\">{h}</span>" : h; })) + $"</{tg}>\n"); break;
                case Para p: string tag = p.Heading > 0 ? "h" + p.Heading : "p"; s.Append($"<{tag}>{(p.Bold && p.Heading == 0 ? $"<b>{E(p.Text)}</b>" : E(p.Text))}</{tag}>\n"); break;
                case Table t: s.Append("<table>"); foreach (var r in t.Rows) s.Append("<tr>" + string.Concat(r.Where(c => !c.Covered).Select(c => $"<td{(c.ColSpan > 1 ? $" colspan=\"{c.ColSpan}\"" : "")}{(c.RowSpan > 1 ? $" rowspan=\"{c.RowSpan}\"" : "")}>{E(c.Text)}</td>")) + "</tr>\n"); s.Append("</table>\n"); break;
                case Picture p: s.Append(FormattableString.Invariant($"<p><img alt=\"\" style=\"width:{p.W:0}pt;max-width:100%\" src=\"{DataUri(p.Data)}\"></p>\n")); break;
                case PageBreak: s.Append("<hr>\n"); break;
            }
        File.WriteAllText(path, Doc(title, s.ToString(), "body{max-width:820px;margin:40px auto;padding:0 20px}td{border:1px solid #cbd5e1;padding:5px 9px;vertical-align:top}hr{border:0;border-top:1px solid #e2e8f0;margin:32px 0}"));
    }
    public static string DataUri(byte[] d)
    {
        string m = d.Length > 4 && d[0] == 0xFF ? "image/jpeg" : d.Length > 4 && d[0] == 0x89 ? "image/png" : d.Length > 4 && d[0] == 'G' ? "image/gif" : null;
        if (m == null) try { using var im = new MagickImage(d); im.Format = MagickFormat.Png; d = im.ToByteArray(); m = "image/png"; } catch { return ""; }
        return $"data:{m};base64,{Convert.ToBase64String(d)}";
    }
}

public static class Xlsx
{
    static readonly Regex Num = new(@"^\(?-?[\d,]*\.?\d+\)?%?$");
    /// <summary>Turns "1,234.50" into a real number but leaves phone numbers, codes and leading zeros as text.</summary>
    public static bool TryNumber(string s, out double v)
    {
        v = 0; s = s.Trim(); if (!Num.IsMatch(s)) return false;
        bool neg = s.StartsWith('('), pct = s.EndsWith('%'); if (neg != s.TrimEnd('%').EndsWith(')')) return false;
        var c = s.Trim('(', ')', '%').TrimEnd(')'); var digits = c.TrimStart('-');
        if (digits.Count(char.IsDigit) > 15 || (digits.Length > 1 && digits[0] == '0' && digits[1] != '.')) return false;
        if (c.Contains(',') && !Regex.IsMatch(digits, @"^\d{1,3}(,\d{2,3})*(\.\d+)?$")) return false;
        if (!double.TryParse(c.Replace(",", ""), NumberStyles.Float, CultureInfo.InvariantCulture, out v)) return false;
        if (neg) v = -v; if (pct) v /= 100; return true;
    }
    public static void Set(IXLCell c, string s)
    {
        s ??= ""; if (s.Length > 32767) s = s[..32767];
        if (TryNumber(s, out var v)) { c.Value = v; int dot = s.IndexOf('.'); int dec = dot < 0 ? 0 : s[(dot + 1)..].Count(char.IsDigit); c.Style.NumberFormat.Format = (s.Contains(',') ? "#,##0" : "0") + (dec > 0 ? "." + new string('0', dec) : "") + (s.EndsWith('%') ? "%" : ""); }
        else { c.Style.NumberFormat.Format = "@"; c.Value = new string(s.Where(ch => ch >= ' ' || ch is '\n' or '\t').ToArray()); }
    }
    public static IXLWorksheet Sheet(XLWorkbook wb, string name)
    {
        name = Regex.Replace(name, @"[\[\]:*?/\\']", " ").Trim(); if (name == "") name = "Sheet"; if (name.Length > 28) name = name[..28];
        var n = name; for (int i = 2; wb.Worksheets.Contains(n); i++) n = name[..Math.Min(name.Length, 25)] + " " + i; return wb.AddWorksheet(n);
    }
    public static void Finish(IXLWorksheet ws, bool header = true)
    {
        if (header && ws.LastRowUsed() is { } l && l.RowNumber() > 1) { ws.Row(1).Style.Font.Bold = true; ws.SheetView.FreezeRows(1); }
        for (int c = 1; c <= (ws.LastColumnUsed()?.ColumnNumber() ?? 0); c++)
            ws.Column(c).Width = Math.Clamp(ws.Column(c).CellsUsed().Take(500).Select(x => x.GetFormattedString().Split('\n').Max(q => q.Length)).DefaultIfEmpty(8).Max() + 2, 9, 60);
    }
    /// <summary>Writes one sheet per table and highlights cells that OCR was unsure about.</summary>
    public static bool Tables(string path, List<Table> tables)
    {
        using var wb = new XLWorkbook(); bool low = false; int k = 1;
        foreach (var t in tables)
        {
            var ws = Sheet(wb, "Table " + k++);
            for (int r = 0; r < t.Rows.Count; r++) for (int c = 0; c < t.Rows[r].Length; c++)
                { var cell = t.Rows[r][c]; if (!cell.Covered && (cell.ColSpan > 1 || cell.RowSpan > 1) && c + cell.ColSpan <= t.Rows[r].Length && r + cell.RowSpan <= t.Rows.Count) ws.Range(r + 1, c + 1, r + cell.RowSpan, c + cell.ColSpan).Merge(); if (cell.Text == "") continue; if (cell.Bold) ws.Cell(r + 1, c + 1).Style.Font.Bold = true; Set(ws.Cell(r + 1, c + 1), cell.Text); if (cell.Conf < 65) { ws.Cell(r + 1, c + 1).Style.Fill.BackgroundColor = XLColor.FromHtml("#FEF3C7"); low = true; } }
            Finish(ws);
        }
        wb.SaveAs(path); return low;
    }
    public static XLWorkbook Open(string file)
    {
        if (!file.EndsWith(".xls", StringComparison.OrdinalIgnoreCase)) 
        {
            var x = new XLWorkbook(file);
            // files made by other programs may not store formula results
            try { if (x.Worksheets.Any(w => w.CellsUsed(c => c.HasFormula).Any(c => c.CachedValue.IsBlank || c.NeedsRecalculation))) x.RecalculateAllFormulas(); } catch (Exception e) { Log.Write(e); }
            return x;
        }
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
        using var s = File.OpenRead(file); using var rd = ExcelDataReader.ExcelReaderFactory.CreateReader(s); var wb = new XLWorkbook();
        do
        {
            var ws = Sheet(wb, rd.Name); int r = 0;
            while (rd.Read())
            {
                r++;
                for (int c = 0; c < rd.FieldCount; c++)
                {
                    var v = rd.GetValue(c); if (v == null) continue; var cell = ws.Cell(r, c + 1);
                    cell.Value = v switch { double x => x, int x => x, bool x => x, DateTime x => x, TimeSpan x => x, _ => v.ToString() };
                    var f = rd.GetNumberFormatString(c); if (!string.IsNullOrEmpty(f) && f != "General") try { cell.Style.NumberFormat.Format = f; } catch { }
                }
            }
            Finish(ws, false);
        } while (rd.NextResult());
        return wb;
    }
}
