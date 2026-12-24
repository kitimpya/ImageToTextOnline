using System.Globalization;
using System.Text;
using ClosedXML.Excel;
using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Wordprocessing;
using A = DocumentFormat.OpenXml.Drawing;
using P = DocumentFormat.OpenXml.Presentation;
using WTable = DocumentFormat.OpenXml.Wordprocessing.Table;
namespace Panda.Core;

static class H
{
    public static string N(double d) => d.ToString("0.##", CultureInfo.InvariantCulture);
    public static bool On(OnOffType o) => o != null && (o.Val == null || o.Val.Value);
    public static byte[] Bytes(OpenXmlPart p) { using var s = p.GetStream(); var m = new MemoryStream(); s.CopyTo(m); return m.ToArray(); }
}

/// <summary>Built-in Word reader: text, styles, lists, tables, pictures and page size.</summary>
public static class DocxHtml
{
    class Ctx { public MainDocumentPart Main; public OpenXmlPart Part; public Dictionary<string, Style> Styles; public Dictionary<(int, int), int> Count = []; }
    public static string Convert(string file)
    {
        using var d = WordprocessingDocument.Open(File.OpenRead(file), false); var main = d.MainDocumentPart; var body = main.Document.Body;
        var c = new Ctx { Main = main, Part = main, Styles = main.StyleDefinitionsPart?.Styles?.Elements<Style>().Where(s => s.StyleId != null).GroupBy(s => s.StyleId.Value).ToDictionary(g => g.Key, g => g.First()) ?? [] };
        var sec = body.Descendants<SectionProperties>().LastOrDefault(); var sz = sec?.GetFirstChild<PageSize>(); var mg = sec?.GetFirstChild<PageMargin>();
        double Pt(double? v, double f) => (v ?? f) / 20; var def = Css(main.StyleDefinitionsPart?.Styles?.DocDefaults?.RunPropertiesDefault?.RunPropertiesBaseStyle);
        string css = $"@page{{size:{H.N(Pt(sz?.Width?.Value, 11906))}pt {H.N(Pt(sz?.Height?.Value, 16838))}pt;margin:{H.N(Pt(mg?.Top?.Value, 1440))}pt {H.N(Pt(mg?.Right?.Value, 1440))}pt {H.N(Pt(mg?.Bottom?.Value, 1440))}pt {H.N(Pt(mg?.Left?.Value, 1440))}pt}}body{{margin:0;font-size:10pt;line-height:1.2;{def}}}p{{margin:0;min-height:1em}}td{{vertical-align:top;padding:2pt 5pt}}table{{border-collapse:collapse}}img{{max-width:100%}}a{{color:#0563c1}}";
        var s = new StringBuilder();
        void HF(IEnumerable<OpenXmlPart> parts) { var hp = parts.FirstOrDefault(p => p.RootElement?.InnerText.Trim() != "" ); if (hp?.RootElement == null) return; c.Part = hp; s.Append("<div>"); Children(hp.RootElement, c, s); s.Append("</div>"); c.Part = main; }
        HF(main.HeaderParts); Children(body, c, s); HF(main.FooterParts.Where(f => !f.Footer.Descendants<FieldCode>().Any() && !f.Footer.Descendants<SimpleField>().Any()));
        return HtmlWriter.Doc(Path.GetFileName(file), s.ToString(), css);
    }
    static void Children(OpenXmlElement e, Ctx c, StringBuilder s)
    {
        foreach (var x in e.ChildElements)
            if (x is Paragraph p) Para(p, c, s); else if (x is WTable t) Tab(t, c, s);
            else if (x is SdtBlock sb && sb.SdtContentBlock != null) Children(sb.SdtContentBlock, c, s);
    }
    static IEnumerable<Style> Chain(string id, Ctx c) { var l = new List<Style>(); while (id != null && c.Styles.TryGetValue(id, out var st) && l.Count < 12) { l.Insert(0, st); id = st.BasedOn?.Val?.Value; } return l; }
    static void Para(Paragraph p, Ctx c, StringBuilder s)
    {
        var pp = p.ParagraphProperties; var id = pp?.ParagraphStyleId?.Val?.Value ?? c.Styles.Values.FirstOrDefault(x => x.Default?.Value == true && x.Type?.Value == StyleValues.Paragraph)?.StyleId?.Value;
        var css = new StringBuilder(); NumberingProperties num = pp?.NumberingProperties; css.Append(ParCss(c.Main.StyleDefinitionsPart?.Styles?.DocDefaults?.ParagraphPropertiesDefault?.ParagraphPropertiesBaseStyle));
        foreach (var st in Chain(id, c)) { css.Append(ParCss(st.StyleParagraphProperties)).Append(Css(st.StyleRunProperties)); num = pp?.NumberingProperties ?? st.StyleParagraphProperties?.NumberingProperties ?? num; }
        css.Append(ParCss(pp)); string mark = "";
        if (num?.NumberingId?.Val?.Value is int nid && nid != 0) mark = Mark(nid, num.NumberingLevelReference?.Val?.Value ?? 0, c, css);
        if (H.On(pp?.PageBreakBefore)) css.Append("break-before:page;");
        s.Append($"<p style=\"{css}\">{mark}"); Runs(p, c, s); s.Append("</p>\n");
    }
    static string Mark(int nid, int lvl, Ctx c, StringBuilder css)
    {
        var root = c.Main.NumberingDefinitionsPart?.Numbering; var inst = root?.Elements<NumberingInstance>().FirstOrDefault(n => n.NumberID?.Value == nid);
        var abs = root?.Elements<AbstractNum>().FirstOrDefault(a => a.AbstractNumberId?.Value == inst?.AbstractNumId?.Val?.Value); var lv = abs?.Elements<Level>().FirstOrDefault(l => l.LevelIndex?.Value == lvl); if (lv == null) return "";
        if (lv.PreviousParagraphProperties?.Indentation is { } ind) css.Append($"margin-left:{H.N(double.Parse(ind.Left?.Value ?? "720") / 20)}pt;"); else css.Append($"margin-left:{36 * (lvl + 1)}pt;");
        int k = abs.AbstractNumberId.Value; for (int i = lvl + 1; i < 9; i++) c.Count.Remove((k, i));
        c.Count[(k, lvl)] = c.Count.TryGetValue((k, lvl), out var n0) ? n0 + 1 : lv.StartNumberingValue?.Val?.Value ?? 1;
        string text; var fmt = lv.NumberingFormat?.Val?.Value;
        if (fmt == NumberFormatValues.Bullet) text = "•"; else if (fmt == NumberFormatValues.None) text = "";
        else { text = lv.LevelText?.Val?.Value ?? "%1."; for (int i = 0; i < 9; i++) if (text.Contains("%" + (i + 1))) text = text.Replace("%" + (i + 1), Fmt(c.Count.GetValueOrDefault((k, i), 1), abs.Elements<Level>().FirstOrDefault(l => l.LevelIndex?.Value == i)?.NumberingFormat?.Val?.Value)); }
        return $"<span style=\"display:inline-block;min-width:18pt;margin-left:-18pt\">{HtmlWriter.E(text)}</span>";
    }
    static string Fmt(int n, NumberFormatValues? f)
    {
        if (f == NumberFormatValues.LowerLetter) return ((char)('a' + (n - 1) % 26)).ToString(); if (f == NumberFormatValues.UpperLetter) return ((char)('A' + (n - 1) % 26)).ToString();
        if (f != NumberFormatValues.LowerRoman && f != NumberFormatValues.UpperRoman) return n.ToString();
        string r = ""; foreach (var (v, t) in new[] { (100, "C"), (90, "XC"), (50, "L"), (40, "XL"), (10, "X"), (9, "IX"), (5, "V"), (4, "IV"), (1, "I") }) while (n >= v) { r += t; n -= v; }
        return f == NumberFormatValues.LowerRoman ? r.ToLowerInvariant() : r;
    }
    static string ParCss(OpenXmlElement pp)
    {
        if (pp == null) return ""; var s = new StringBuilder();
        if (pp.GetFirstChild<Justification>()?.Val?.Value is { } j) s.Append("text-align:" + (j == JustificationValues.Center ? "center" : j == JustificationValues.Right || j == JustificationValues.End ? "right" : j == JustificationValues.Both ? "justify" : "left") + ";");
        if (pp.GetFirstChild<SpacingBetweenLines>() is { } sp)
        {
            if (double.TryParse(sp.Before?.Value, out var b)) s.Append($"margin-top:{H.N(b / 20)}pt;"); if (double.TryParse(sp.After?.Value, out var a)) s.Append($"margin-bottom:{H.N(a / 20)}pt;");
            if (double.TryParse(sp.Line?.Value, out var l)) s.Append(sp.LineRule?.Value is { } lr && lr != LineSpacingRuleValues.Auto ? $"line-height:{H.N(l / 20)}pt;" : $"line-height:{H.N(l / 240 * 1.2)};");
        }
        if (pp.GetFirstChild<Indentation>() is { } i)
        {
            if (double.TryParse(i.Left?.Value ?? i.Start?.Value, out var l)) s.Append($"margin-left:{H.N(l / 20)}pt;"); if (double.TryParse(i.Right?.Value ?? i.End?.Value, out var r)) s.Append($"margin-right:{H.N(r / 20)}pt;");
            if (double.TryParse(i.FirstLine?.Value, out var f)) s.Append($"text-indent:{H.N(f / 20)}pt;"); else if (double.TryParse(i.Hanging?.Value, out var h) && pp.GetFirstChild<NumberingProperties>() == null) s.Append($"text-indent:-{H.N(h / 20)}pt;");
        }
        if (pp.GetFirstChild<Shading>()?.Fill?.Value is { Length: 6 } sh) s.Append($"background:#{sh};");
        return s.ToString();
    }
    static string Css(OpenXmlElement rp)
    {
        if (rp == null) return ""; var s = new StringBuilder();
        if (rp.GetFirstChild<Bold>() is { } b) s.Append(H.On(b) ? "font-weight:bold;" : "font-weight:normal;"); if (rp.GetFirstChild<Italic>() is { } i) s.Append(H.On(i) ? "font-style:italic;" : "font-style:normal;");
        if (rp.GetFirstChild<Underline>()?.Val?.Value is { } u && u != UnderlineValues.None) s.Append("text-decoration:underline;"); if (H.On(rp.GetFirstChild<Strike>())) s.Append("text-decoration:line-through;"); if (H.On(rp.GetFirstChild<Caps>())) s.Append("text-transform:uppercase;");
        if (double.TryParse(rp.GetFirstChild<FontSize>()?.Val?.Value, out var z)) s.Append($"font-size:{H.N(z / 2)}pt;"); if (rp.GetFirstChild<Color>()?.Val?.Value is { Length: 6 } c) s.Append($"color:#{c};");
        if (rp.GetFirstChild<RunFonts>()?.Ascii?.Value is { } f) s.Append($"font-family:'{f.Replace("'", "")}',Calibri,Carlito,Arial,sans-serif;"); if (rp.GetFirstChild<Shading>()?.Fill?.Value is { Length: 6 } sh) s.Append($"background:#{sh};");
        if (rp.GetFirstChild<Highlight>()?.Val?.InnerText is { } hl && hl != "none") s.Append($"background:{hl};");
        if (rp.GetFirstChild<VerticalTextAlignment>()?.Val?.Value is { } v) s.Append(v == VerticalPositionValues.Superscript ? "vertical-align:super;font-size:70%;" : v == VerticalPositionValues.Subscript ? "vertical-align:sub;font-size:70%;" : "");
        return s.ToString();
    }
    static void Runs(OpenXmlElement e, Ctx c, StringBuilder s)
    {
        foreach (var x in e.ChildElements)
            switch (x)
            {
                case Run r:
                    var css = string.Concat(Chain(r.RunProperties?.RunStyle?.Val?.Value, c).Select(q => Css(q.StyleRunProperties))) + Css(r.RunProperties); if (H.On(r.RunProperties?.Vanish)) break;
                    s.Append($"<span style=\"{css.Replace("\"", "")}\">");
                    foreach (var y in r.ChildElements)
                        if (y is Text t) s.Append(HtmlWriter.E(t.Text).Replace("  ", "&nbsp; ")); else if (y is TabChar) s.Append("&emsp;"); else if (y is Break br) s.Append(br.Type?.Value == BreakValues.Page ? "<span style=\"display:block;break-after:page\"></span>" : "<br>");
                        else if (y is Drawing or AlternateContent or DocumentFormat.OpenXml.Wordprocessing.Picture) Draw(y, c, s);
                    s.Append("</span>"); break;
                case Hyperlink h: s.Append("<a>"); Runs(h, c, s); s.Append("</a>"); break;
                case InsertedRun or SimpleField: Runs(x, c, s); break;
                case SdtRun sr when sr.SdtContentRun != null: Runs(sr.SdtContentRun, c, s); break;
            }
    }
    static void Draw(OpenXmlElement d, Ctx c, StringBuilder s)
    {
        foreach (var blip in d.Descendants<A.Blip>().Take(1))
        {
            if (blip.Embed?.Value == null || !c.Part.TryGetPartById(blip.Embed.Value, out var part)) continue;
            var ext = d.Descendants<A.Extents>().FirstOrDefault(); s.Append($"<img src=\"{HtmlWriter.DataUri(H.Bytes(part))}\" style=\"{(ext != null ? $"width:{H.N(ext.Cx / 12700.0)}pt" : "")}\">");
        }
    }
    static void Tab(WTable t, Ctx c, StringBuilder s)
    {
        var tp = t.GetFirstChild<TableProperties>(); var bs = tp?.TableBorders ?? Chain(tp?.TableStyle?.Val?.Value, c).Select(x => x.StyleTableProperties?.TableBorders).LastOrDefault(x => x != null);
        string line = bs?.InsideHorizontalBorder?.Val?.Value is { } v && v != BorderValues.None && v != BorderValues.Nil ? $"border:0.75pt solid #{(bs.InsideHorizontalBorder.Color?.Value is { Length: 6 } q ? q : "000")};" : "";
        var grid = t.GetFirstChild<TableGrid>()?.Elements<GridColumn>().Select(g => double.TryParse(g.Width?.Value, out var w) ? w / 20 : 0).ToList() ?? [];
        s.Append($"<table style=\"margin:2pt 0;{(grid.Sum() > 0 ? $"width:{H.N(grid.Sum())}pt;max-width:100%;table-layout:fixed" : "")}\"><colgroup>" + string.Concat(grid.Select(g => $"<col style=\"width:{H.N(g)}pt\">")) + "</colgroup>");
        foreach (var r in t.Elements<TableRow>())
        {
            s.Append("<tr>");
            foreach (var cell in r.Elements<TableCell>())
            {
                var cp = cell.TableCellProperties; if (cp?.VerticalMerge != null && cp.VerticalMerge.Val?.Value != MergedCellValues.Restart) { s.Append($"<td colspan=\"{cp.GridSpan?.Val?.Value ?? 1}\" style=\"{line}border-top:0\"></td>"); continue; }
                string css = line; if (cp?.Shading?.Fill?.Value is { Length: 6 } f) css += $"background:#{f};"; if (cp?.TableCellBorders?.ChildElements.OfType<BorderType>().Any(b => b.Val?.Value != null && b.Val.Value != BorderValues.Nil && b.Val.Value != BorderValues.None) == true && line == "") css += "border:0.75pt solid #000;";
                s.Append($"<td colspan=\"{cp?.GridSpan?.Val?.Value ?? 1}\" style=\"{css}\">"); Children(cell, c, s); s.Append("</td>");
            }
            s.Append("</tr>");
        }
        s.Append("</table>");
    }
}

public static class XlsxHtml
{
    public static string Convert(string file)
    {
        using var wb = Xlsx.Open(file); var s = new StringBuilder(); var css = new StringBuilder("body{margin:0;font-size:11pt;line-height:1.25}td{padding:1pt 4pt;overflow:hidden;vertical-align:bottom}table{table-layout:fixed}"); int k = 0;
        foreach (var ws in wb.Worksheets.Where(w => w.Visibility == XLWorksheetVisibility.Visible))
        {
            var u = ws.RangeUsed(XLCellsUsedOptions.All & ~XLCellsUsedOptions.DataValidation) ; if (u == null || ws.LastCellUsed() == null) continue; k++;
            int r1 = 1, c1 = 1, r2 = Math.Min(u.RangeAddress.LastAddress.RowNumber, ws.LastRowUsed().RowNumber() + 1), c2 = Math.Min(u.RangeAddress.LastAddress.ColumnNumber, ws.LastColumnUsed().ColumnNumber() + 1);
            if (r2 > 20000) throw new FriendlyException("This sheet is too large to print. It has more than 20,000 rows.");
            double W(int c) => ws.Column(c).IsHidden ? 0 : ws.Column(c).Width * 5.4 + 4; double total = Enumerable.Range(c1, c2 - c1 + 1).Sum(W);
            bool land = ws.PageSetup.PageOrientation == XLPageOrientation.Landscape || total > 520; double avail = land ? 785 : 540, z = Math.Max(0.35, Math.Min(1, avail / total));
            css.Append($"@page s{k}{{size:A4 {(land ? "landscape" : "portrait")};margin:10mm}}.s{k}{{page:s{k};break-after:page}}.s{k}:last-child{{break-after:auto}}");
            s.Append($"<div class=\"s{k}\"><table style=\"zoom:{H.N(z)};width:{H.N(total)}pt\"><colgroup>"); for (int c = c1; c <= c2; c++) if (!ws.Column(c).IsHidden) s.Append($"<col style=\"width:{H.N(W(c))}pt\">"); s.Append("</colgroup>");
            for (int r = r1; r <= r2; r++)
            {
                if (ws.Row(r).IsHidden) continue; s.Append($"<tr style=\"height:{H.N(ws.Row(r).Height)}pt\">");
                for (int c = c1; c <= c2; c++)
                {
                    if (ws.Column(c).IsHidden) continue; var cell = ws.Cell(r, c); string span = "";
                    if (cell.IsMerged()) { var m = cell.MergedRange().RangeAddress; if (m.FirstAddress.RowNumber != r || m.FirstAddress.ColumnNumber != c) continue; span = $" colspan=\"{Enumerable.Range(c, m.ColumnSpan).Count(q => !ws.Column(q).IsHidden)}\" rowspan=\"{m.RowSpan}\""; }
                    var st = cell.Style; var q2 = new StringBuilder(); string text; try { text = cell.GetFormattedString(); } catch { text = cell.CachedValue.ToString(); }
                    if (st.Font.Bold) q2.Append("font-weight:bold;"); if (st.Font.Italic) q2.Append("font-style:italic;"); if (st.Font.FontSize != 11) q2.Append($"font-size:{H.N(st.Font.FontSize)}pt;");
                    if (Col(st.Font.FontColor, wb) is { } fc && fc != "#000000") q2.Append($"color:{fc};"); if (st.Fill.PatternType == XLFillPatternValues.Solid && Col(st.Fill.BackgroundColor, wb) is { } bg) q2.Append($"background:{bg};");
                    void Bd(string side, XLBorderStyleValues v, XLColor col) { if (v != XLBorderStyleValues.None) q2.Append($"border-{side}:{(v is XLBorderStyleValues.Medium or XLBorderStyleValues.Thick ? "1.5" : ".6")}pt solid {Col(col, wb) ?? "#000"};"); }
                    Bd("left", st.Border.LeftBorder, st.Border.LeftBorderColor); Bd("right", st.Border.RightBorder, st.Border.RightBorderColor); Bd("top", st.Border.TopBorder, st.Border.TopBorderColor); Bd("bottom", st.Border.BottomBorder, st.Border.BottomBorderColor);
                    var h = st.Alignment.Horizontal; q2.Append("text-align:" + (h == XLAlignmentHorizontalValues.Center ? "center" : h == XLAlignmentHorizontalValues.Right || h == XLAlignmentHorizontalValues.General && (cell.CachedValue.IsNumber || cell.CachedValue.IsDateTime) ? "right" : "left") + ";");
                    if (!st.Alignment.WrapText) q2.Append(c < c2 && text.Length > 0 && !cell.CachedValue.IsNumber && ws.Cell(r, c + 1).IsEmpty() ? "white-space:nowrap;overflow:visible;" : "white-space:nowrap;");
                    s.Append($"<td{span} style=\"{q2}\">{HtmlWriter.E(text).Replace("\n", "<br>")}</td>");
                }
                s.Append("</tr>");
            }
            s.Append("</table></div>");
        }
        if (k == 0) throw new FriendlyException("This workbook is empty.");
        return HtmlWriter.Doc(Path.GetFileName(file), s.ToString(), css.ToString());
    }
    static string Col(XLColor c, XLWorkbook wb)
    {
        try
        {
            if (c.ColorType == XLColorType.Theme)
            {
                var b = wb.Theme.ResolveThemeColor(c.ThemeColor).Color; double t = c.ThemeTint; int F(int v) => (int)Math.Clamp(t < 0 ? v * (1 + t) : v + (255 - v) * t, 0, 255); return $"#{F(b.R):x2}{F(b.G):x2}{F(b.B):x2}";
            }
            var k = c.Color; return k.A == 0 ? null : $"#{k.R:x2}{k.G:x2}{k.B:x2}";
        }
        catch { return null; }
    }
}

public static class PptxHtml
{
    public static string Convert(string file)
    {
        using var d = PresentationDocument.Open(File.OpenRead(file), false); var pp = d.PresentationPart; var sz = pp.Presentation.SlideSize; double w = sz.Cx / 12700.0, h = sz.Cy / 12700.0; var s = new StringBuilder();
        foreach (var id in pp.Presentation.SlideIdList.Elements<P.SlideId>())
        {
            var sp = (SlidePart)pp.GetPartById(id.RelationshipId); if (sp.Slide.Show?.Value == false) continue; var lay = sp.SlideLayoutPart; var mas = lay?.SlideMasterPart; var th = mas?.ThemePart?.Theme?.ThemeElements?.ColorScheme;
            var bg = new[] { (OpenXmlPart)sp, lay, mas }.Select(p => p?.RootElement?.Descendants<P.Background>().FirstOrDefault()).FirstOrDefault(b => b != null); string back = "background:#fff;";
            if (bg != null)
            {
                var blip = bg.Descendants<A.Blip>().FirstOrDefault(); var owner = new[] { (OpenXmlPart)sp, lay, mas }.First(p => p?.RootElement?.Descendants<P.Background>().Any() == true);
                if (blip?.Embed != null && owner.TryGetPartById(blip.Embed, out var ip)) back = $"background:url({HtmlWriter.DataUri(H.Bytes(ip))}) center/100% 100%;"; else if (Color(bg, th) is { } bc) back = $"background:{bc};";
            }
            s.Append($"<section style=\"{back}\">");
            foreach (var p in new OpenXmlPart[] { mas, lay }) if (p != null) Tree(p.RootElement.Descendants<P.ShapeTree>().First(), p, sp, th, s, true);
            Tree(sp.Slide.CommonSlideData.ShapeTree, sp, sp, th, s, false); s.Append("</section>");
        }
        return HtmlWriter.Doc(Path.GetFileName(file), s.ToString(), $"@page{{size:{H.N(w)}pt {H.N(h)}pt;margin:0}}body{{margin:0;-webkit-print-color-adjust:exact;print-color-adjust:exact}}section{{position:relative;width:{H.N(w)}pt;height:{H.N(h - 0.5)}pt;overflow:hidden;break-after:page}}section:last-child{{break-after:auto}}section>div,section>img,section>table{{position:absolute;box-sizing:border-box}}p{{margin:0}}td{{border:.75pt solid #94a3b8;padding:3pt 6pt;vertical-align:top}}");
    }
    static void Tree(OpenXmlCompositeElement tree, OpenXmlPart part, SlidePart sp, A.ColorScheme th, StringBuilder s, bool template, Func<double[], double[]> map = null)
    {
        map ??= x => x;
        foreach (var e in tree.ChildElements)
        {
            if (e is P.GroupShape g)
            {
                var t = g.GroupShapeProperties?.TransformGroup; var m = map;
                if (t?.Extents != null && t.ChildExtents != null && t.ChildExtents.Cx > 0 && t.ChildExtents.Cy > 0)
                { double sx = (double)t.Extents.Cx / t.ChildExtents.Cx, sy = (double)t.Extents.Cy / t.ChildExtents.Cy, ox = t.Offset.X, oy = t.Offset.Y, cx = t.ChildOffset.X, cy = t.ChildOffset.Y; var outer = map; m = b => outer([ox + (b[0] - cx) * sx, oy + (b[1] - cy) * sy, b[2] * sx, b[3] * sy]); }
                Tree(g, part, sp, th, s, template, m); continue;
            }
            var ph = e.Descendants<P.PlaceholderShape>().FirstOrDefault(); if (template && ph != null) continue;
            if (e is P.Shape sh)
            {
                var tmpl = ph == null ? [] : Match(ph, sp); var b = Box(sh.ShapeProperties?.Transform2D) ?? tmpl.Select(t => Box(t.ShapeProperties?.Transform2D)).FirstOrDefault(x => x != null); if (b == null) continue; b = map(b);
                string css = Pos(b); var pr = sh.ShapeProperties; if (Color(pr?.GetFirstChild<A.SolidFill>(), th) is { } f) css += $"background:{f};"; else if (pr?.GetFirstChild<A.GradientFill>() is { } gf && Color(gf, th) is { } g1) css += $"background:{g1};"; else if (pr?.GetFirstChild<A.NoFill>() == null && sh.ShapeStyle?.FillReference is { Index.Value: > 0 } fr && Color(fr, th) is { } fs) css += $"background:{fs};";
                if (pr?.GetFirstChild<A.Outline>() is { } ol && Color(ol, th) is { } lc) css += $"border:{H.N((ol.Width?.Value ?? 9525) / 12700.0)}pt solid {lc};"; var geo = pr?.GetFirstChild<A.PresetGeometry>()?.Preset?.Value; if (geo == A.ShapeTypeValues.Ellipse) css += "border-radius:50%;"; else if (geo == A.ShapeTypeValues.RoundRectangle) css += "border-radius:8pt;";
                var bp = sh.TextBody?.BodyProperties; var anchor = bp?.Anchor?.Value ?? tmpl.Select(t => t.TextBody?.BodyProperties?.Anchor?.Value).FirstOrDefault(x => x != null); css += "display:flex;flex-direction:column;justify-content:" + (anchor == A.TextAnchoringTypeValues.Center ? "center" : anchor == A.TextAnchoringTypeValues.Bottom ? "flex-end" : "flex-start") + ";padding:3.6pt 7.2pt;";
                string type = ph?.Type?.InnerText ?? (ph != null ? "body" : ""); bool title = type is "title" or "ctrTitle";
                double scale = (bp?.GetFirstChild<A.NormalAutoFit>()?.FontScale?.Value ?? 100000) / 100000.0; var fontRef = sh.ShapeStyle?.FontReference; string col = Color(fontRef, th) ?? Theme("tx1", th) ?? "#000";
                s.Append($"<div style=\"{css}color:{col}\">"); Text(sh.TextBody, tmpl, sp, th, s, title, type != "" && !title && type != "subTitle", scale); s.Append("</div>");
            }
            else if (e is P.Picture pic && pic.BlipFill?.Blip?.Embed != null && part.TryGetPartById(pic.BlipFill.Blip.Embed, out var ip) && Box(pic.ShapeProperties?.Transform2D) is { } pb) s.Append($"<img style=\"{Pos(map(pb))}\" src=\"{HtmlWriter.DataUri(H.Bytes(ip))}\">");
            else if (e is P.GraphicFrame gfm && gfm.Descendants<A.Table>().FirstOrDefault() is { } tb && gfm.Transform is { } tx)
            {
                var b = map([tx.Offset.X, tx.Offset.Y, tx.Extents.Cx, tx.Extents.Cy]); s.Append($"<table style=\"{Pos(b)}\">");
                foreach (var r in tb.Elements<A.TableRow>()) { s.Append("<tr>"); foreach (var c in r.Elements<A.TableCell>().Where(c => c.HorizontalMerge?.Value != true)) { s.Append($"<td colspan=\"{c.GridSpan?.Value ?? 1}\" style=\"{(Color(c.TableCellProperties?.GetFirstChild<A.SolidFill>(), th) is { } cf ? "background:" + cf : "")}\">"); Text(c.TextBody, [], sp, th, s, false, false, 1); s.Append("</td>"); } s.Append("</tr>"); }
                s.Append("</table>");
            }
            else if (e is P.ConnectionShape cn && Box(cn.ShapeProperties?.Transform2D) is { } cb) { var b = map(cb); s.Append($"<div style=\"{Pos(b)}border-{(b[2] >= b[3] ? "top" : "left")}:1pt solid {Color(cn.ShapeProperties.GetFirstChild<A.Outline>(), th) ?? Color(cn.ShapeStyle?.LineReference, th) ?? "#000"}\"></div>"); }
        }
    }
    static List<P.Shape> Match(P.PlaceholderShape ph, SlidePart sp)
    {
        var r = new List<P.Shape>(); string T(P.PlaceholderShape p) => (p.Type?.InnerText ?? "body") switch { "ctrTitle" => "title", "subTitle" => "body", "obj" => "body", var x => x };
        foreach (var p in new OpenXmlPart[] { sp.SlideLayoutPart, sp.SlideLayoutPart?.SlideMasterPart })
        {
            if (p == null) continue; var all = p.RootElement.Descendants<P.Shape>().Select(x => (x, x.Descendants<P.PlaceholderShape>().FirstOrDefault())).Where(x => x.Item2 != null).ToList();
            var hit = all.FirstOrDefault(x => ph.Index != null && x.Item2.Index?.Value == ph.Index.Value).x ?? all.FirstOrDefault(x => T(x.Item2) == T(ph)).x; if (hit != null) r.Add(hit);
        }
        return r;
    }
    static void Text(OpenXmlCompositeElement tb, List<P.Shape> tmpl, SlidePart sp, A.ColorScheme th, StringBuilder s, bool title, bool body, double scale)
    {
        if (tb == null) return; var ms = sp.SlideLayoutPart?.SlideMasterPart?.SlideMaster?.TextStyles; int num = 0;
        foreach (var p in tb.Elements<A.Paragraph>())
        {
            int lv = p.ParagraphProperties?.Level?.Value ?? 0; string tag = $"lvl{lv + 1}pPr";
            var chain = new List<OpenXmlElement> { p.ParagraphProperties, tb.GetFirstChild<A.ListStyle>()?.ChildElements.FirstOrDefault(x => x.LocalName == tag) };
            chain.AddRange(tmpl.Select(t => t.TextBody?.ListStyle?.ChildElements.FirstOrDefault(x => x.LocalName == tag))); OpenXmlElement mst = title ? ms?.TitleStyle : body || tmpl.Count > 0 ? ms?.BodyStyle : null; chain.Add(mst?.ChildElements.FirstOrDefault(x => x.LocalName == tag));
            chain = chain.Where(x => x != null).ToList(); string Attr(string n) => chain.Select(x => x.GetAttributes().FirstOrDefault(a => a.LocalName == n).Value).FirstOrDefault(v => v != null); var defs = chain.Select(x => x.GetFirstChild<A.DefaultRunProperties>()).Where(x => x != null).ToList();
            string al = Attr("algn") switch { "ctr" => "center", "r" => "right", "just" => "justify", _ => "left" }; double mar = double.TryParse(Attr("marL"), out var ml) ? ml / 12700 : lv * 27;
            string bul = ""; bool has = p.Descendants<A.Run>().Any(r => r.Text?.Text.Trim() != ""); var bel = chain.SelectMany(x => x.ChildElements).FirstOrDefault(x => x is A.NoBullet or A.CharacterBullet or A.AutoNumberedBullet); if (has) bul = bel switch { A.CharacterBullet => "• ", A.AutoNumberedBullet => ++num + ". ", _ => "" };
            s.Append($"<p style=\"text-align:{al};margin-left:{H.N(mar)}pt;{(bul != "" ? "text-indent:-14pt;" : "")}margin-top:{(body ? 4 : 0)}pt\">" + (bul != "" ? $"<span style=\"font-size:{H.N(Size(null, defs) * scale)}pt\">{bul}</span>" : "")); if (!has) s.Append("&nbsp;");
            foreach (var r in p.ChildElements)
            {
                if (r is A.Break) s.Append("<br>"); string text = r is A.Run ar ? ar.Text?.Text : r is A.Field af ? af.Text?.Text : null; if (text == null) continue; var rp = r.GetFirstChild<A.RunProperties>();
                bool B(Func<OpenXmlElement, bool?> f) => f(rp) ?? defs.Select(f).FirstOrDefault(x => x != null) ?? false; string col = Color(rp?.GetFirstChild<A.SolidFill>(), th) ?? defs.Select(x => Color(x.GetFirstChild<A.SolidFill>(), th)).FirstOrDefault(x => x != null);
                bool? At(OpenXmlElement x, string n) => x?.GetAttributes().Where(a => a.LocalName == n).Select(a => (bool?)(a.Value is "1" or "true")).FirstOrDefault();
                s.Append($"<span style=\"font-size:{H.N(Size(rp, defs) * scale)}pt;{(B(x => At(x, "b")) ? "font-weight:bold;" : "")}{(B(x => At(x, "i")) ? "font-style:italic;" : "")}{(col != null ? $"color:{col};" : "")}\">{HtmlWriter.E(text)}</span>");
            }
            s.Append("</p>");
        }
    }
    static double Size(A.RunProperties rp, List<A.DefaultRunProperties> defs) => (rp?.FontSize?.Value ?? defs.Select(d => d.FontSize?.Value).FirstOrDefault(v => v != null) ?? 1800) / 100.0;
    static double[] Box(A.Transform2D t) => t?.Offset == null || t.Extents == null ? null : [t.Offset.X, t.Offset.Y, t.Extents.Cx, t.Extents.Cy];
    static string Pos(double[] b) => $"left:{H.N(b[0] / 12700)}pt;top:{H.N(b[1] / 12700)}pt;width:{H.N(b[2] / 12700)}pt;height:{H.N(b[3] / 12700)}pt;";
    static string Theme(string n, A.ColorScheme th)
    {
        n = n switch { "tx1" => "dk1", "bg1" => "lt1", "tx2" => "dk2", "bg2" => "lt2", _ => n }; var c = th?.ChildElements.FirstOrDefault(x => x.LocalName == n);
        var v = c?.GetFirstChild<A.RgbColorModelHex>()?.Val?.Value ?? c?.GetFirstChild<A.SystemColor>()?.LastColor?.Value; return v == null ? null : "#" + v;
    }
    static string Color(OpenXmlElement e, A.ColorScheme th)
    {
        if (e == null) return null; var x = e.Descendants().FirstOrDefault(q => q is A.RgbColorModelHex or A.SchemeColor or A.SystemColor); string c = x switch { A.RgbColorModelHex r => "#" + r.Val?.Value, A.SchemeColor q => Theme(q.Val?.InnerText ?? "", th), A.SystemColor y => "#" + (y.LastColor?.Value ?? "000000"), _ => null }; if (c == null || c.Length != 7) return null;
        double mod = (x.GetFirstChild<A.LuminanceModulation>()?.Val?.Value ?? 100000) / 100000.0, off = (x.GetFirstChild<A.LuminanceOffset>()?.Val?.Value ?? 0) / 100000.0; if (mod == 1 && off == 0) return c;
        string F(int i) { double v = System.Convert.ToInt32(c.Substring(i, 2), 16) / 255.0; return ((int)(Math.Clamp(v * mod + off, 0, 1) * 255)).ToString("x2"); } return "#" + F(1) + F(3) + F(5);
    }
}
