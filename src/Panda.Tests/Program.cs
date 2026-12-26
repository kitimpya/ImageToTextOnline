using ClosedXML.Excel;
using DocumentFormat.OpenXml.Packaging;
using ImageMagick;
using Panda.Core;
using UglyToad.PdfPig;

// Runs every tool on real sample files and checks what is inside the result.
string S = Path.Combine(AppContext.BaseDirectory, "samples"), Out = args.Length > 0 ? args[0] : Path.Combine(Path.GetTempPath(), "panda-tests"); if (Directory.Exists(Out)) Directory.Delete(Out, true); Directory.CreateDirectory(Out);
int ok = 0, bad = 0;
string Pdf(string f) { using var d = PdfDocument.Open(f); return string.Join(" ", d.GetPages().Select(p => string.Join(" ", p.GetWords().Select(w => w.Text)))); }
int Pages(string f) { using var d = PdfDocument.Open(f); return d.NumberOfPages; }
string Docx(string f) { using var d = WordprocessingDocument.Open(f, false); var e = new DocumentFormat.OpenXml.Validation.OpenXmlValidator().Validate(d).ToList(); if (e.Count > 0) throw new Exception("invalid docx: " + e[0].Description); return string.Join("\n", d.MainDocumentPart.Document.Body.Descendants<DocumentFormat.OpenXml.Wordprocessing.Paragraph>().Select(p => p.InnerText)); }
string Cell(string f, string a, int s = 1) { using var w = new XLWorkbook(f); return w.Worksheet(s).Cell(a).GetFormattedString(); }
void Is(bool c, string what) { if (!c) throw new Exception(what); }
async Task<ConvertResult> Run(string id, string[] files, Action<ConvertJob> set = null)
{
    var j = new ConvertJob { Tool = Tools.Get(id), Files = files.Select(f => Path.Combine(S, f)).ToList(), OutputFolder = Path.Combine(Out, id) }; set?.Invoke(j); return await Runner.RunAsync(j);
}
async Task T(string id, string[] files, Action<ConvertResult> check, Action<ConvertJob> set = null, string label = null)
{
    var sw = System.Diagnostics.Stopwatch.StartNew(); label ??= Tools.Get(id)?.Name ?? id;
    try { var r = await Run(id, files, set); Is(r.Failed.Count == 0, "failed: " + string.Join(";", r.Failed)); check(r); foreach (var f in r.Files.Where(f => f.EndsWith(".docx"))) OpensInWord(f); ok++; Console.WriteLine($"PASS {label} ({sw.ElapsedMilliseconds} ms)"); }
    catch (Exception e) { bad++; Console.WriteLine($"FAIL {label}: {e.GetType().Name} {e.Message.Split('\n')[0]} {(e is FriendlyException ? "" : e.StackTrace?.Split('\n').FirstOrDefault(x => x.Contains("Panda.Core"))?.Trim())}"); }
}
async Task Fails<E>(string label, Func<Task> a) where E : Exception { try { await a(); bad++; Console.WriteLine("FAIL " + label + ": no error"); } catch (E) { ok++; Console.WriteLine("PASS " + label); } catch (Exception e) { bad++; Console.WriteLine($"FAIL {label}: {e.GetType().Name} {e.Message}"); } }

// every Word file must open in every Word: nothing in it may be unknown to an older version
void OpensInWord(string f)
{
    using (var z = System.IO.Compression.ZipFile.OpenRead(f)) foreach (var e in z.Entries.Where(e => e.FullName.EndsWith(".xml"))) { using var r = new StreamReader(e.Open()); var t = r.ReadToEnd(); foreach (var no in new[] { "AlternateContent", "schemas.microsoft.com/office/word/2010", " w:start=", " w:end=" }) if (e.FullName.StartsWith("word/") && !(no[1] == 'w' && !System.Text.RegularExpressions.Regex.IsMatch(t, @"<w:ind\b[^>]*" + no)) && t.Contains(no)) throw new Exception($"{e.FullName} has{no}, which some versions of Word refuse"); }
    foreach (var v in new[] { DocumentFormat.OpenXml.FileFormatVersions.Office2007, DocumentFormat.OpenXml.FileFormatVersions.Office2010, DocumentFormat.OpenXml.FileFormatVersions.Microsoft365 }) { using var d = WordprocessingDocument.Open(f, false, new OpenSettings { MarkupCompatibilityProcessSettings = new(MarkupCompatibilityProcessMode.ProcessAllParts, v) }); var bad = new DocumentFormat.OpenXml.Validation.OpenXmlValidator(v).Validate(d).FirstOrDefault(); if (bad != null) throw new Exception($"not valid for {v}: {bad.Description} at {bad.Node?.LocalName}"); }
}
void Check(string n, bool c) { if (c) { ok++; Console.WriteLine("PASS " + n); } else { bad++; Console.WriteLine("FAIL " + n); } }
await T("image-text", ["note.jpg"], r => Is(r.Text.Contains("The delivery arrives on Monday morning at nine.") && r.Text.StartsWith("Meeting Notes") && r.Text.Contains("at nine." + Environment.NewLine + "Please bring") && File.ReadAllText(r.Files[0]) == r.Text, r.Text));
foreach (var turned in new[] { false, true })   // a chat with a light poster on a dark page, at the size it has on a screen
    await T("screen", [], r => Is(r.Files.Count == 0 && new[] { "Family meeting", "Saturday 9 January", "1,500 per person", "0712 345 678", "Thank you, I will be there" }.All(r.Text.Contains), r.Text), j => { using var m = new MagickImage(Path.Combine(S, "chat.png")); if (turned) m.Rotate(90); j.Extra = m.ToByteArray(MagickFormat.Png); }, "Copy Screen Text" + (turned ? " (sideways picture)" : ""));
await T("screen", [], r => Is(r.Text.Trim() == "Contribution: Ksh 1,500 per person", r.Text), j => { using var m = new MagickImage(Path.Combine(S, "chat.png")); m.Crop(new MagickGeometry(28, 127, 290, 15)); m.ResetPage(); j.Extra = m.ToByteArray(MagickFormat.Png); }, "Copy Screen Text (one short line)");
await T("jpg-word", ["note.jpg"], r => { var t = Docx(r.Files[0]); Is(t.Contains("signed contract"), t); });
await T("pdf-text", ["report.pdf"], r => Is(r.Text.Contains("Annual Report") && r.Text.Contains("Drill bits\t12\t85.50\t1,026.00") && r.Text.Contains("Second page"), r.Text));
await T("pdf-text", ["scan.pdf"], r => Is(r.Text.Contains("signed contract") && r.Notes.Count > 0, r.Text), label: "PDF to Text (scanned)");
await T("pdf-text", ["locked.pdf"], r => Is(r.Text.Contains("Secret words"), r.Text), j => j.Password = "panda", "PDF to Text (password)");
await T("pdf-word", ["report.pdf"], r => { var t = Docx(r.Files[0]); Is(t.Contains("Annual Report") && t.Contains("Safety gloves") && t.Contains("Closing words"), t); using var d = WordprocessingDocument.Open(r.Files[0], false); Is(d.MainDocumentPart.Document.Descendants<DocumentFormat.OpenXml.Wordprocessing.Table>().Single().Elements<DocumentFormat.OpenXml.Wordprocessing.TableRow>().Count() == 5, "table rows"); });
await T("pdf-word", ["letter_scan.pdf"], r =>
{   // a slightly tilted scan of a letter must come out looking like the letter
    using var d = WordprocessingDocument.Open(r.Files[0], false); var m = d.MainDocumentPart; var b = m.Document.Body; var runs = b.Descendants<DocumentFormat.OpenXml.Wordprocessing.Run>().ToList(); var t = b.InnerText; bool Run(string x, Func<DocumentFormat.OpenXml.Wordprocessing.RunProperties, bool> f) => runs.Any(q => q.InnerText.Contains(x) && q.RunProperties != null && f(q.RunProperties));
    Is(t.Contains("Dear Amina,") && t.Contains("Yours faithfully,"), t); Is(b.Descendants<DocumentFormat.OpenXml.Wordprocessing.SectionProperties>().Count() == 1, "one page"); Is(m.HeaderParts.Any(h => h.Header.InnerText.Contains("Riverside Traders")), "letterhead text can be edited"); Is(m.HeaderParts.Any(h => h.Header.Descendants<DocumentFormat.OpenXml.Wordprocessing.Table>().Any()), "letterhead words stand in a table"); Is(!m.ImageParts.Any() && !m.HeaderParts.Any(h => h.ImageParts.Any()), "no pictures, only shapes"); Is(Run("OFFER OF EMPLOYMENT", p => p.Bold != null && p.Underline != null), "bold underlined heading"); Is(Run("Managing Director", p => p.Italic != null), "italic");
    Is(m.StyleDefinitionsPart.Styles.OuterXml.Contains("Times New Roman") || m.Document.OuterXml.Contains("Times New Roman"), "typeface"); Is(b.Descendants<DocumentFormat.OpenXml.Wordprocessing.Picture>().Any(), "signature"); Is(b.Descendants<DocumentFormat.OpenXml.Wordprocessing.Indentation>().Any(x => x.Hanging != null), "numbered paragraphs"); Is(!new DocumentFormat.OpenXml.Validation.OpenXmlValidator().Validate(d).Any(), "valid file");
}, label: "PDF to Word (scanned letter keeps its look)");
await T("pdf-word", ["running.pdf"], r =>
{   // repeated lines go into the header and footer; headings of the page stay in the text
    using var d = WordprocessingDocument.Open(r.Files[0], false); var m = d.MainDocumentPart; var t = m.Document.Body.InnerText; for (int i = 1; i <= 18; i++) Is(t.Contains("Section " + i), "Section " + i); Is(!t.Contains("Village Water") && m.HeaderParts.Any(h => h.Header.InnerText.Contains("Village Water Project")), "header"); Is(m.FooterParts.Any(f => f.Footer.Descendants<DocumentFormat.OpenXml.Wordprocessing.SimpleField>().Any(x => x.Instruction.Value.Contains("PAGE"))), "page number"); Is(!new DocumentFormat.OpenXml.Validation.OpenXmlValidator().Validate(d).Any(), "valid file");
}, label: "PDF to Word (header, footer and page numbers)");
Is(Second.Works, "the second reader starts");
await T("pdf-text", ["rough_scan.pdf"], r => { var t = r.Text ?? File.ReadAllText(r.Files[0]); foreach (var w in new[] { "possession", "convey", "selling" }) Is(t.Contains(w), w); int a = t.IndexOf("Pages two begins"), b = t.IndexOf("Pages three begins"), c = t.IndexOf("Pages four begins"); Is(a > 0 && b > a && c > b, "page order"); foreach (var w in new[] { "Wanjiru", "Otieno", "Kipchoge" }) Is(t.Contains(w), "name " + w); }, label: "PDF to Text (rough scan, second reader, pages in order)");
await T("pdf-text", ["report.pdf"], r => Is((r.Text ?? File.ReadAllText(r.Files[0])).Contains("Annual Report") && r.Notes.Count > 0, "read as a scan"), j => j.Options["scan"] = "1", "PDF to Text (read as scan)");
await T("pdf-word", ["photo_scan.pdf"], r => { using var d = WordprocessingDocument.Open(r.Files[0], false); Is(d.MainDocumentPart.ImageParts.Count() == 1 && d.MainDocumentPart.Document.Body.InnerText.Contains("second photo"), "photo"); }, label: "PDF to Word (a photo stays a photo)");
await T("pdf-word", ["invoice_scan.pdf"], r => { using var d = WordprocessingDocument.Open(r.Files[0], false); var t = d.MainDocumentPart.Document.Body.Descendants<DocumentFormat.OpenXml.Wordprocessing.Table>().Single(); Is(t.InnerText.StartsWith("ItemDescriptionQtyPriceTotal1Cement bags20750.0015,000.00") && t.Descendants<DocumentFormat.OpenXml.Wordprocessing.Shading>().Count() >= 5, t.InnerText); }, label: "PDF to Word (scanned invoice)");
await T("pdf-excel", ["invoice_scan.pdf"], r => Is(Cell(r.Files[0], "C1") == "Qty" && Cell(r.Files[0], "D3") == "1,240.50" && Cell(r.Files[0], "E5") == "950.00", Cell(r.Files[0], "C1") + Cell(r.Files[0], "D3") + Cell(r.Files[0], "E5")), label: "PDF to Excel (scanned invoice)");
await T("pdf-word", ["scan.pdf"], r => Is(Docx(r.Files[0]).Contains("signed contract"), "text"), label: "PDF to Word (scanned)");
await T("text-pdf", ["words.txt"], r => { var t = Pdf(r.Files[0]); Is(t.Contains("café") && t.Contains("Karibu"), t[..80]); });
await T("text-word", [], r => Is(Docx(r.Files[0]).Contains("Typed words"), "text"), j => j.Text = "Typed words\n\nSecond paragraph");
await T("invert", ["note.jpg"], r => { using var a = new MagickImage(r.Files[0]); Is(a.GetPixels().GetPixel(5, 5).GetChannel(0) < 10, "not inverted"); });
await T("text-image", [], r => { using var a = new MagickImage(r.Files[0]); Is(a.Width == 1200, "size"); }, j => j.Text = "Hello from the panda");
await T("image-pdf", ["note.jpg", "note2.png", "photo.heic"], r => Is(r.Files.Count == 1 && Pages(r.Files[0]) == 3, "pages"));
await T("qr-scan", ["qr.png"], r => Is(r.Text == "https://example.com/panda", r.Text));
await T("word-pdf", ["plan.docx"], r => { var t = Pdf(r.Files[0]); Is(t.Contains("Project Plan") && t.Contains("Second step") && t.Contains("Safety gloves") && Pages(r.Files[0]) == 2, Pages(r.Files[0]) + t); });
await T("pdf-jpg", ["report.pdf"], r => { Is(r.Files.Count == 2, "pages"); using var a = new MagickImage(r.Files[0]); Is(a.Width > 1500, "size"); });
await T("merge", ["report.pdf", "second.pdf"], r => Is(Pages(r.Files[0]) == 3 && Pdf(r.Files[0]).Contains("Another document"), "pages"));
await T("merge", ["report.pdf", "locked.pdf"], r => Is(Pages(r.Files[0]) == 3 && Pdf(r.Files[0]).Contains("Secret"), "pages"), j => j.Password = "panda", "Merge PDF (password)");
await T("jpg-excel", ["table.jpg"], r => Is(Cell(r.Files[0], "A3") == "Drill bits" && Cell(r.Files[0], "D2") == "1,400.00" && Cell(r.Files[0], "B4") == "6", Cell(r.Files[0], "A3") + "|" + Cell(r.Files[0], "D2") + "|" + Cell(r.Files[0], "B4")));
await T("qr-make", [], r => { Is(r.Files.Count == 2, "files"); var j = new ConvertJob { Tool = Tools.Get("qr-scan"), Files = [r.Files[0]] }; Is(Runner.RunAsync(j).Result.Text == "https://panda.test/a b", "read back"); }, j => j.Text = "https://panda.test/a b");
await T("qr-make", [], r => { var j = new ConvertJob { Tool = Tools.Get("qr-scan"), Files = [r.Files[0]] }; Is(Runner.RunAsync(j).Result.Text == @"WIFI:T:WPA;S:Home\;Net;P:p\:ss;;", "wifi"); }, j => { j.Options["type"] = "wifi"; j.Options["ssid"] = "Home;Net"; j.Options["password"] = "p:ss"; }, "QR Code Generator (Wi-Fi)");
await T("word-jpg", ["plan.docx"], r => Is(r.Files.Count == 2, "pages"));
await T("pdf-excel", ["report.pdf"], r => Is(Cell(r.Files[0], "A2") == "Hammer" && Cell(r.Files[0], "D5") == "630.00", Cell(r.Files[0], "A2")));
await T("barcode", ["barcode.png"], r => Is(r.Text.StartsWith("5901234123457"), r.Text));
await T("excel-jpg", ["sales.xlsx"], r => Is(r.Files.Count == 2, "pages " + r.Files.Count));
await T("pdf-csv", ["report.pdf"], r => Is(File.ReadAllText(r.Files[0]).Contains("Drill bits,12,85.50,\"1,026.00\""), File.ReadAllText(r.Files[0])));
await T("html-pdf", ["page.html"], r => Is(Pdf(r.Files[0]).Contains("Hello page"), "text"));
await T("pdf-html", ["report.pdf"], r => { var t = File.ReadAllText(r.Files[0]); Is(t.Contains("Annual Report</h1>") && t.Contains("<td>Hammer</td>"), t); });
await T("image-text", ["sideways.jpg"], r => Is(r.Text.Contains("The delivery arrives on Monday morning at nine."), r.Text), label: "Image to Text (sideways photo)");
await T("pdf-excel", ["complex.pdf"], r => { using var w = new XLWorkbook(r.Files[0]); var s = w.Worksheet(1); Is(s.Cell("A1").IsMerged() && s.Cell("A3").GetString() == "Nairobi" && s.Cell("A3").MergedRange()?.RowCount() == 2 && s.Cell("C3").GetString() == "Strong demand after the trade fair, with several repeat orders" && s.Cell("D4").GetDouble() == 80250, s.Cell("A3").GetString() + "|" + s.Cell("C3").GetString() + "|" + s.Cell("D4").GetString()); }, label: "PDF to Excel (merged cells, wrapped text)");
await T("jpg-excel", ["complex.png"], r => { using var w = new XLWorkbook(r.Files[0]); var s = w.Worksheet(1); var c = s.CellsUsed().First(x => x.GetString() == "Nairobi"); Is(c.CellRight(2).GetString().Replace(" ", "") == "Strongdemandafterthetradefair,withseveralrepeatorders" && c.CellBelow().CellRight(3).GetDouble() == 80250, string.Join("|", s.CellsUsed().Select(x => x.GetString()))); }, label: "JPG to Excel (merged cells, wrapped text)");
await T("pdf-word", ["complex.pdf"], r => { var t = Docx(r.Files[0]); using var d = WordprocessingDocument.Open(r.Files[0], false); var b = d.MainDocumentPart.Document.Body; Is(b.Descendants<DocumentFormat.OpenXml.Wordprocessing.Run>().Any(x => x.InnerText.StartsWith("bold words") && x.RunProperties?.Bold != null) && b.Descendants<DocumentFormat.OpenXml.Wordprocessing.Color>().Any(x => x.Val == "DC2626") && b.Descendants<DocumentFormat.OpenXml.Wordprocessing.VerticalMerge>().Any() && b.Descendants<DocumentFormat.OpenXml.Wordprocessing.GridSpan>().Any(), t); }, label: "PDF to Word (bold, colour, merged cells)");
await T("bank", ["statement_scan.jpg"], r => Is(Cell(r.Files[0], "D2") == "55,000.00" && Cell(r.Files[0], "E6") == "42,349.50" && r.Notes[0].Contains("add up"), r.Notes[0] + Cell(r.Files[0], "D2")), label: "Bank Statement Converter (photo)");
await T("batch-text", ["note.jpg", "note2.png", "photo.heic"], r => Is(r.Files.Count == 3 && r.Files.All(f => File.ReadAllText(f).Contains("signed contract")), "files"));
await T("word-excel", ["plan.docx"], r => Is(Cell(r.Files[0], "A5") == "Measuring tape", Cell(r.Files[0], "A5")));
await T("ppt-pdf", ["slides.pptx"], r => { var t = Pdf(r.Files[0]); Is(Pages(r.Files[0]) == 2 && t.Contains("Welcome Slide") && t.Contains("Second point"), Pages(r.Files[0]) + t); });
await T("csv-excel", ["data.csv"], r => Is(Cell(r.Files[0], "A2") == "007" && Cell(r.Files[0], "B2") == "Bond; James" && Cell(r.Files[0], "C2") == "1500.50" && Cell(r.Files[0], "B3") == "Müller", Cell(r.Files[0], "A2")));
await T("excel-csv", ["sales.xlsx"], r => { var t = File.ReadAllText(r.Files[0]); Is(r.Files.Count == 2 && t.Contains("3776") && File.ReadAllText(r.Files[1]).Contains("007,Bond"), t); });
await T("excel-pdf", ["sales.xlsx"], r => { var t = Pdf(r.Files[0]); Is(t.Contains("1,026.00") && t.Contains("3,776.00") && t.Contains("Bond"), t); });
await T("bank", ["statement.pdf"], r => { Is(Cell(r.Files[0], "D2") == "55,000.00" && Cell(r.Files[0], "C3") == "20,000.00" && Cell(r.Files[0], "E6") == "42,349.50" && Cell(r.Files[0], "F3") == "", Cell(r.Files[0], "D2") + Cell(r.Files[0], "F3")); Is(r.Notes[0].Contains("5 transactions"), r.Notes[0]); });
await T("bank", ["statement_wrong.pdf"], r => Is(Cell(r.Files[0], "F4").Contains("does not add up") && r.Notes[0].Contains("need checking"), Cell(r.Files[0], "F4")), label: "Bank Statement Converter (finds wrong balance)");
await T("heic-jpg", ["photo.heic"], r => { using var a = new MagickImage(r.Files[0]); Is(a.Format is MagickFormat.Jpeg or MagickFormat.Jpg && a.Width == 1000, "jpg"); });
if (Environment.GetEnvironmentVariable("PANDA_TEST_TRANSLATE") is { Length: > 0 } langs)
    foreach (var to in langs.Split(',')) { await Translator.Download("en", to, null, default); await T("translate", ["english.png"], r => { Is(r.Text.Length > 20 && !r.Text.Contains("weather"), r.Text); Console.WriteLine("     " + r.Text.Replace("\n", " ")); }, j => j.Options["to"] = to, "Image Translator (" + Translator.Name(to) + ")"); }
if (Environment.GetEnvironmentVariable("PANDA_TEST_SENTENCES") is { Length: > 0 }) { foreach (var (f, t, x) in new[] { ("en", "sw", "Please send the invoice before Friday."), ("en", "sw", "The shop is closed on Sunday. Children under five enter free."), ("fr", "sw", "Le magasin est ouvert.") }) { await Translator.Download(f, t, null, default); Console.WriteLine($"     {f}>{t} {x} => " + Translator.Translate([x], f, t, new ConvertJob())[0]); } }
if (Environment.GetEnvironmentVariable("PANDA_TEST_TRANSLATE") is not { Length: > 0 }) Console.WriteLine("SKIP Image Translator (needs a download; set PANDA_TEST_TRANSLATE=fr,sw)");

byte[] red; using (var m = new MagickImage(MagickColors.Red, 60, 40)) red = m.ToByteArray(MagickFormat.Png32);
foreach (var f in new[] { "plain", "turned", "turned180", "turned270", "cropped" })
    await T("sign", [f + ".pdf"], r =>
    {
        using var b = PDFtoImage.Conversion.ToImage(File.ReadAllBytes(r.Files[0]), 0, null, new(Dpi: 72)); bool R(double x, double y) { var c = b.GetPixel((int)(x * b.Width), (int)(y * b.Height)); return c.Red > 200 && c.Green < 80; }
        Is(R(.61, .71) && R(.79, .71) && R(.61, .79) && R(.79, .79), "signature is missing or misplaced"); Is(!R(.58, .75) && !R(.82, .75) && !R(.7, .68) && !R(.7, .82) && !R(.3, .25), "signature is the wrong size"); Is(r.Files[0].EndsWith("- signed.pdf"), "name");
    }, j => j.Extra = new List<Stamp> { new(0, .6, .7, .2, .1, red) }, "Sign PDF (" + f + ")");
await T("sign", ["report.pdf"], r => { Is(Pages(r.Files[0]) == 2 && Pdf(r.Files[0]).Contains("Annual Report"), "text kept"); }, j => j.Extra = new List<Stamp> { new(1, .1, .1, .2, .1, red), new(0, .1, .8, .2, .1, red) }, "Sign PDF (text stays, two pages)");
{   var cut = Ink.CutOut(Path.Combine(S, "paper.jpg")); using var m = new MagickImage(cut); var px = m.GetPixels(); int seen = 0, blue = 0; for (int y = 0; y < m.Height; y += 2) for (int x = 0; x < m.Width; x += 2) { var c = px.GetPixel(x, y).ToColor(); if (c.A > 200) { seen++; if (c.B > c.R + 30) blue++; } } double share = seen * 4.0 / (m.Width * m.Height); Check("Signature lifted off a shadowed photo", m.Width is > 560 and < 640 && share is > .02 and < .25 && blue > seen * .9);
    var stroke = Enumerable.Range(0, 60).Select(i => new Ink.Dot(i * 3, 40 + 20 * Math.Sin(i / 5.0), i * 12)).ToList(); var ink = Ink.ToPng([stroke], "#1D4ED8"); using var q = new MagickImage(ink); Check("Drawn signature is smooth and see-through", q.Width > 800 && q.GetPixels().GetPixel(0, 0).ToColor().A == 0); File.WriteAllBytes(Path.Combine(Out, "ink.png"), ink); File.WriteAllBytes(Path.Combine(Out, "cut.png"), cut); }
{   // every way of signing draws ink, in both alphabets, and joined Arabic letters are not the same as lone ones
    Check("Twenty signatures in English and Arabic, three pens each", Signature.Count == 20 && new[] { "Amina Otieno", "أمينة خالد" }.All(n => Enumerable.Range(0, 20).Select(k => Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(Signature.Png(n, k, "#111827", 300)))).Distinct().Count() == 20) && new[] { "Amina Otieno", "أمينة خالد" }.All(n => { double Ink(float w) { using var m = new MagickImage(Signature.Png(n, 1, "#111827", 600, w)); return m.GetPixels().ToByteArray(PixelMapping.RGBA).Where((_, i) => i % 4 == 3).Average(v => (double)v); } return Ink(Signature.Thin) < Ink(Signature.Medium) && Ink(Signature.Medium) < Ink(Signature.Bold); })); Check("Every Arabic letter can be signed", "ابتثجحخدذرزسشصضطظعغفقكلمنهويةىءأإآؤئ".All(c => Signature.Png("م" + c + "م", 3, "#111827", 200) != null && Signature.Png(c.ToString(), 0, "#111827", 200) != null));
    Check("English names spelled in Arabic", Signature.InArabic("Ahmed Khalid") == "أحمد خالد" && Signature.InArabic("Amina Salim") == "أمينة سليم" && Signature.IsArabic(Signature.InArabic("Wanjiku Kamau")) && Signature.InArabic("سارة") == "سارة"); if (!Signature.IsArabic("x")) File.WriteAllBytes(Path.Combine(Out, "arabic.png"), Signature.Png("أحمد خالد", 0, "#111827"));
}
{   // an old PDF 1.3 must keep the see-through part of the signature
    var old = File.ReadAllBytes(Path.Combine(S, "report.pdf")); var head = System.Text.Encoding.ASCII.GetBytes("%PDF-1.3"); Array.Copy(head, old, 8); File.WriteAllBytes(Path.Combine(S, "old.pdf"), old);
}
await T("sign", ["old.pdf"], r => Is(System.Text.Encoding.Latin1.GetString(File.ReadAllBytes(r.Files[0])).Contains("/SMask"), "the signature became a black box"), j => j.Extra = new List<Stamp> { new(0, .1, .8, .2, .1, Signature.Png("Wanjiku Kamau", 0, "#111827")) }, "Sign PDF (old PDF format)");
await Fails<PasswordNeededException>("Sign PDF asks for the password", () => Run("sign", ["locked.pdf"], j => j.Extra = new List<Stamp> { new(0, .6, .7, .2, .1, red) }));
await Fails<PasswordNeededException>("Asks for a PDF password", () => Run("pdf-text", ["locked.pdf"]));
await Fails<PasswordNeededException>("Asks for a PDF password (merge)", () => Run("merge", ["report.pdf", "locked.pdf"]));
await Fails<PasswordNeededException>("Asks for a PDF password (JPG)", () => Run("pdf-jpg", ["locked.pdf"]));
await Fails<FriendlyException>("Explains a wrong file type", () => Run("pdf-text", ["note.jpg"]));
await Fails<OperationCanceledException>("Cancel stops the work", () => Run("batch-text", ["note.jpg", "note2.png"], j => { var c = new CancellationTokenSource(); j.Cancel = c.Token; j.Progress = new P(() => c.Cancel()); }));

string[] N(string q) => Tools.Search(q).Select(t => t.Name).ToArray();
Check("34 tools, all connected", Tools.All.Count == 34 && Tools.All.All(t => t.PerFile != null || t.All != null) && Tools.All.Select(t => t.Id).Distinct().Count() == 34);
Check("Search: OCR", new[] { "Image to Text", "Batch Image to Text", "PDF to Text" }.All(N("OCR").Contains)); Check("Search: translate", N("translate")[0] == "Image Translator"); Check("Search: statement", N("statement")[0] == "Bank Statement Converter"); Check("Search: spreadsheet", N("spreadsheet").Contains("CSV to Excel"));
Check("Suggestions fit the file", new[] { "a.jpg", "a.pdf", "a.docx", "a.xlsx", "a.heic", "a.csv", "a.pptx", "a.txt", "a.html" }.All(f => { var s = Tools.Suggest([f], []).Tools; return s.Count > 0 && s.All(t => t.Accepts(f)); }) && Tools.Suggest(["a.pdf", "b.pdf"], []).Tools[0].Id == "merge");
Check("Panel stays on screen at every edge and corner", new[] { (0, 0), (1920, 0), (0, 1040), (1920, 1040), (960, 0), (960, 1040), (0, 500), (1920, 500), (960, 520) }.All(c => new[] { 1.0, 1.5, 2.0 }.All(k => { var (x, y) = Place.Beside(0, 0, 1920, 1040, c.Item1, c.Item2, 150 * k, 480 * k, Math.Min(560 * k, 1040)); return x >= 0 && y >= 0 && x + 480 * k <= 1920.5 && y + Math.Min(560 * k, 1040) <= 1040.5; })));
Check("Panel opens on the side with room", Place.Beside(0, 0, 1920, 1040, 200, 500, 150, 480, 560).X > 200 && Place.Beside(0, 0, 1920, 1040, 1700, 500, 150, 480, 560).X < 1100 && Place.Beside(-1920, 0, 0, 1040, -200, 500, 150, 480, 560).X < -700);
{   // answers in the format that the two picture libraries document
    var o = ImageSearch.ReadOpenverse(System.Text.Json.JsonDocument.Parse("""{"results":[{"title":"Lion","url":"https://x.test/a.jpg","thumbnail":"https://x.test/t","foreign_landing_url":"https://x.test/p","creator":"Jane","license":"by","license_version":"2.0","width":4000,"height":3000},{"title":"Tiny","url":"https://x.test/b.jpg","thumbnail":"https://x.test/t","license":"by","width":400,"height":300},{"title":"Odd","url":"file:///c:/x.jpg","thumbnail":"https://x.test/t","license":"by","width":4000,"height":3000}]}""").RootElement);
    var c = ImageSearch.ReadCommons(System.Text.Json.JsonDocument.Parse("""{"query":{"pages":{"9":{"title":"File:B.jpg","index":2,"imageinfo":[{"mime":"image/jpeg","size":900,"width":2000,"height":1500,"url":"https://x.test/b.jpg","thumburl":"https://x.test/t"}]},"5":{"title":"File:A lion.jpg","index":1,"imageinfo":[{"mime":"image/jpeg","size":900,"width":5000,"height":3500,"url":"https://x.test/a.jpg","thumburl":"https://x.test/t","extmetadata":{"Artist":{"value":"<a href='x'>Ann &amp; Co</a>"},"LicenseShortName":{"value":"CC BY-SA 4.0"}}}]}}}}""").RootElement);
    Check("Download Image keeps only large, safe results", o.Count == 1 && o[0].License == "CC BY 2.0" && c.Count == 2 && c[0].Title == "A lion" && c[0].Creator == "Ann & Co");
}
await Fails<FriendlyException>("Download Image refuses adult searches", () => ImageSearch.Search("naked people", 1, default));
var again = await Run("heic-jpg", ["photo.heic"]); Check("Never overwrites", again.Files[0].EndsWith("photo (1).jpg"));
Console.WriteLine($"\n{ok} passed, {bad} failed"); return bad == 0 ? 0 : 1;
class P(Action a) : IProgress<(double, string)> { public void Report((double, string) v) => a(); }
