using System.Globalization;
using System.Text.RegularExpressions;
using ClosedXML.Excel;
namespace Panda.Core;

public class BankRow { public string Date, Description = ""; public decimal? Debit, Credit, Balance; public float Conf = 100; public string Problem; }

/// <summary>Finds the transaction columns by their headings, then checks every running balance.</summary>
public static class BankStatement
{
    const string Mon = "jan|feb|mar|apr|may|jun|jul|aug|sep|oct|nov|dec";
    static readonly Regex DateAt = new($@"^(\d{{4}}[-/.]\d{{1,2}}[-/.]\d{{1,2}}|\d{{1,2}}[-/.]\d{{1,2}}[-/.]\d{{2,4}}|\d{{1,2}}[-/. ]?(?:{Mon})[a-z]*\.?[-/, ]*(?:\d{{4}}|\d{{2}}(?!\d))?|(?:{Mon})[a-z]*\.? \d{{1,2}}(?:,? \d{{4}})?)(?=\s|$)", RegexOptions.IgnoreCase);
    static readonly Regex Amount = new(@"^[-+(]?(?:KSH|KES|USD|TZS|UGX|[$€£₦₹])?\.?\s?[-(]?\d[\d,]*\.\d{2}\)?-?(?:CR|DR)?$", RegexOptions.IgnoreCase);
    static readonly (string Kind, string[] Words)[] Heads =
    [
        ("debit", ["debit", "debits", "withdrawal", "withdrawals", "withdrawn", "paid out", "money out", "payments", "dr", "charges"]),
        ("credit", ["credit", "credits", "deposit", "deposits", "paid in", "money in", "receipts", "cr", "lodgements"]),
        ("balance", ["balance"]), ("amount", ["amount"]), ("date", ["date", "completion time"]), ("desc", ["description", "details", "particulars", "narration", "narrative", "transaction", "reference"]),
    ];

    static decimal? Parse(string s)
    {
        if (!Amount.IsMatch(s)) return null; bool neg = s.Contains('-') || s.Contains('(') || s.EndsWith("DR", StringComparison.OrdinalIgnoreCase);
        var d = Regex.Replace(s, @"[^\d.]", "").TrimStart('.'); return decimal.TryParse(d, NumberStyles.Number, CultureInfo.InvariantCulture, out var v) ? neg ? -v : v : null;
    }

    public static List<BankRow> Read(List<PageWords> pages)
    {
        var rows = new List<BankRow>(); Dictionary<string, (double X, double R)> cols = null; decimal? opening = null;
        foreach (var pg in pages)
        {
            BankRow cur = null; double lastB = 0;
            foreach (var l in Layout.Lines(pg.Words))
            {
                var h = Header(l); if (h != null) { cols = h; cur = null; continue; }
                var text = l.Text; var amounts = l.Words.Select(w => (W: w, V: Parse(w.Text))).Where(x => x.V != null).ToList();
                if (Regex.IsMatch(text, @"\b(opening balance|balance (brought|b/?f)|b/f)\b", RegexOptions.IgnoreCase) && amounts.Count > 0) { if (rows.Count == 0) opening ??= amounts[^1].V; cur = null; continue; }
                if (Regex.IsMatch(text, @"^(total|closing balance|page \d)|\bcarried forward\b|\bc/f\b", RegexOptions.IgnoreCase)) { cur = null; continue; }
                // the date can come after a reference number, as in M-PESA statements
                int di = -1; string date = null; for (int i = 0; i < Math.Min(3, l.Words.Count) && di < 0; i++) { var m = DateAt.Match(string.Join(" ", l.Words.Skip(i).Select(w => w.Text))); if (m.Success) { di = i; date = m.Value.Trim().TrimEnd(','); } }
                if (date != null && amounts.Count > 0)
                {
                    int used = date.Split(' ').Length; cur = new BankRow { Date = date, Conf = l.Words.Min(w => w.Conf) }; rows.Add(cur);
                    cur.Description = string.Join(" ", l.Words.Where((w, i) => (i < di || i >= di + used) && amounts.All(a => a.W != w)).Select(w => w.Text)); Assign(cur, amounts, cols); lastB = l.B;
                }
                else if (cur != null && amounts.Count == 0 && l.Y - lastB < l.Size * 1.4 && text.Length < 120) { cur.Description = (cur.Description + " " + text).Trim(); lastB = l.B; }
                else if (cur != null && amounts.Count > 0 && cur.Balance == null && cur.Debit == null && cur.Credit == null) Assign(cur, amounts, cols);
            }
        }
        foreach (var r in rows) r.Description = Regex.Replace(r.Description, @"^\d{1,2}:\d{2}(:\d{2})?\s*", "");
        Check(rows, opening); return rows;
    }

    static Dictionary<string, (double, double)> Header(Line l)
    {
        var found = new Dictionary<string, (double, double)>(); if (l.Words.Any(w => Parse(w.Text) != null)) return null;
        for (int i = 0; i < l.Words.Count; i++)
            foreach (var (kind, words) in Heads)
            {
                if (found.ContainsKey(kind)) continue; string one = Trim(l.Words[i].Text), two = i + 1 < l.Words.Count ? one + " " + Trim(l.Words[i + 1].Text) : one;
                if (words.Contains(two)) found[kind] = (l.Words[i].X, l.Words[Math.Min(i + 1, l.Words.Count - 1)].R); else if (words.Contains(one)) found[kind] = (l.Words[i].X, l.Words[i].R);
            }
        return found.Count >= 3 && (found.ContainsKey("balance") || found.ContainsKey("debit") || found.ContainsKey("amount")) ? found : null;
        static string Trim(string s) => Regex.Replace(s.ToLowerInvariant(), @"[^a-z/ ]", "");
    }

    static void Assign(BankRow r, List<(Word W, decimal? V)> am, Dictionary<string, (double X, double R)> cols)
    {
        var money = cols?.Where(c => c.Key is "debit" or "credit" or "balance" or "amount").ToList() ?? [];
        if (money.Count >= 2)
            foreach (var (w, v) in am)
            {
                // amounts can be right or left aligned under their heading
                var k = money.MinBy(c => Math.Min(Math.Abs(c.Value.R - w.R), Math.Min(Math.Abs(c.Value.X - w.X), Math.Abs((c.Value.X + c.Value.R) / 2 - (w.X + w.R) / 2)))).Key;
                if (k == "debit") { if (v != 0) r.Debit = Math.Abs(v.Value); } else if (k == "credit") { if (v != 0) r.Credit = Math.Abs(v.Value); } else if (k == "balance") r.Balance = v; else if (v < 0) r.Debit = -v; else r.Credit = v;
            }
        else { if (am.Count > 1) r.Balance = am[^1].V; var v = am[0].V.Value; if (v < 0) r.Debit = -v; else r.Credit = v; r.Problem = "Column headings were not found"; }
    }

    static void Check(List<BankRow> rows, decimal? opening)
    {
        decimal Net(BankRow r) => (r.Credit ?? 0) - (r.Debit ?? 0); bool Eq(decimal a, decimal b) => Math.Abs(a - b) < 0.011m; int up = 0, down = 0;
        for (int i = 1; i < rows.Count; i++) { if (rows[i].Balance is not { } b || rows[i - 1].Balance is not { } a) continue; if (Eq(a + Net(rows[i]), b)) down++; if (Eq(b + Net(rows[i - 1]), a)) up++; }
        bool newestFirst = up > down;
        for (int i = 0; i < rows.Count; i++)
        {
            var r = rows[i]; int p = newestFirst ? i + 1 : i - 1; decimal? prev = p >= 0 && p < rows.Count ? rows[p].Balance : !newestFirst ? opening : null;
            if (r.Balance == null) { if (rows.Any(x => x.Balance != null)) r.Problem ??= "No balance found"; } else if (prev != null && !Eq(prev.Value + Net(r), r.Balance.Value)) r.Problem ??= "Balance does not add up"; else if (prev != null) r.Problem = null;
            if (r.Debit == null && r.Credit == null) r.Problem ??= "No amount found";
        }
    }

    public static void Write(string path, List<BankRow> rows)
    {
        using var wb = new XLWorkbook(); var ws = wb.AddWorksheet("Transactions"); string[] h = ["Date", "Description", "Debit", "Credit", "Balance", "Check"]; for (int i = 0; i < 6; i++) ws.Cell(1, i + 1).Value = h[i];
        for (int i = 0; i < rows.Count; i++)
        {
            var r = rows[i]; int n = i + 2; ws.Cell(n, 1).Value = r.Date; ws.Cell(n, 2).Value = r.Description; if (r.Debit != null) ws.Cell(n, 3).Value = r.Debit; if (r.Credit != null) ws.Cell(n, 4).Value = r.Credit; if (r.Balance != null) ws.Cell(n, 5).Value = r.Balance;
            var bad = r.Problem ?? (r.Conf < 50 ? "Please check, the scan was unclear" : null); if (bad != null) { ws.Cell(n, 6).Value = bad; ws.Range(n, 1, n, 6).Style.Fill.BackgroundColor = XLColor.FromHtml("#FEF3C7"); }
        }
        ws.Range(2, 3, rows.Count + 1, 5).Style.NumberFormat.Format = "#,##0.00"; int t = rows.Count + 3; ws.Cell(t, 2).Value = "Total"; ws.Cell(t, 3).FormulaA1 = $"SUM(C2:C{rows.Count + 1})"; ws.Cell(t, 4).FormulaA1 = $"SUM(D2:D{rows.Count + 1})"; ws.Range(t, 2, t, 4).Style.Font.Bold = true; ws.Range(t, 3, t, 4).Style.NumberFormat.Format = "#,##0.00";
        Xlsx.Finish(ws); wb.SaveAs(path);
    }
}
