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
        using var d = WordprocessingDocument.Create(path, WordprocessingDocumentType.Document);
        var main = d.AddMainDocumentPart(); var body = new Body(); main.Document = new Document(body);
        var st = main.AddNewPart<StyleDefinitionsPart>(); var styles = new Styles(new DocDefaults(new RunPropertiesDefault(new RunPropertiesBaseStyle(new RunFonts { Ascii = "Calibri", HighAnsi = "Calibri", ComplexScript = "Arial" }, new FontSize { Val = "22" })), new ParagraphPropertiesDefault(new ParagraphPropertiesBaseStyle(new SpacingBetweenLines { After = "140", Line = "264", LineRule = LineSpacingRuleValues.Auto }))));
        styles.Append(new Style(new StyleName { Val = "Normal" }) { Type = StyleValues.Paragraph, StyleId = "Normal", Default = true });
        for (int i = 1; i <= 3; i++)
            styles.Append(new Style(new StyleName { Val = "heading " + i }, new BasedOn { Val = "Normal" }, new NextParagraphStyle { Val = "Normal" }, new StyleParagraphProperties(new KeepNext(), new SpacingBetweenLines { Before = "240", After = "80" }, new OutlineLevel { Val = i - 1 }), new StyleRunProperties(new Bold(), new FontSize { Val = (40 - i * 5).ToString() })) { Type = StyleValues.Paragraph, StyleId = "Heading" + i });
        st.Styles = styles; uint id = 1; bool brk = false;
        foreach (var b in blocks)
        {
            if (b is PageBreak) { brk = true; continue; }
            if (brk) { body.Append(new Paragraph(new WRun(new Break { Type = BreakValues.Page }))); brk = false; }
            switch (b)
            {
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
        body.Append(new SectionProperties(new PageSize { Width = 11906, Height = 16838 }, new PageMargin { Top = 1134, Bottom = 1134, Left = 1134, Right = 1134, Header = 600, Footer = 600, Gutter = 0 }));
        main.Document.Save();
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
