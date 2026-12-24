using System.Diagnostics;
using Microsoft.Win32;
namespace Panda.Core;

/// <summary>Office to PDF: Microsoft Office if installed, then LibreOffice, then the built-in converter (via Edge).</summary>
public static class ToPdf
{
    public static void Office(string src, string pdf, ConvertJob job, ConvertResult r)
    {
        var ext = Path.GetExtension(src).ToLowerInvariant(); string kind = ext.StartsWith(".doc") ? "Word" : ext.StartsWith(".xls") ? "Excel" : "PowerPoint";
        job.Report(0.2, "Creating the PDF…");
        if (OperatingSystem.IsWindows() && Type.GetTypeFromProgID(kind + ".Application") != null)
            try { OfficeApp(kind, src, pdf, job.Cancel); if (Ok(pdf)) return; } catch (OperationCanceledException) { throw; } catch (Exception e) { Log.Write(e); }
        var lo = LibreOffice();
        if (lo != null)
            try { ViaLibre(lo, src, pdf, job.Cancel); if (Ok(pdf)) return; } catch (OperationCanceledException) { throw; } catch (Exception e) { Log.Write(e); }
        if (ext is ".doc" or ".ppt") throw new FriendlyException($"Older {ext.ToUpperInvariant()} files need Microsoft Office or LibreOffice on this computer. You can also save the file as {ext.ToUpperInvariant()}X first.");
        string html;
        try { html = kind switch { "Word" => DocxHtml.Convert(src), "Excel" => XlsxHtml.Convert(src), _ => PptxHtml.Convert(src) }; }
        catch (Exception e) when (e is not FriendlyException and not IOException) { Log.Write(e); throw new FriendlyException("This file is damaged or protected by a password."); }
        Html(html, pdf, job.Cancel);
        Tools.Note(r, $"Microsoft {kind} was not found, so the built-in converter was used. Complex layouts may look a little different.");
    }
    static bool Ok(string f) => File.Exists(f) && new FileInfo(f).Length > 0;

    static void OfficeApp(string kind, string src, string pdf, CancellationToken ct)
    {
        Exception err = null; int pid = 0; var before = Procs(kind);
        var th = new Thread(() =>
        {
            dynamic app = null, d = null;
            try
            {
                app = Activator.CreateInstance(Type.GetTypeFromProgID(kind + ".Application"));
                pid = Procs(kind).Except(before).FirstOrDefault();
                try { app.AutomationSecurity = 3; } catch { }   // never run macros
                if (kind == "Word") { app.Visible = false; app.DisplayAlerts = 0; d = app.Documents.Open(src, false, true, false, "\u0001"); d.ExportAsFixedFormat(pdf, 17); d.Close(false); }
                else if (kind == "Excel") { app.Visible = false; app.DisplayAlerts = false; d = app.Workbooks.Open(src, 0, true, Type.Missing, "\u0001"); d.ExportAsFixedFormat(0, pdf); d.Close(false); }
                else { d = app.Presentations.Open(src, -1, 0, 0); d.SaveAs(pdf, 32); d.Close(); }
            }
            catch (Exception e) { err = e; try { if (kind == "PowerPoint") d?.Close(); else d?.Close(false); } catch { } }
            // PowerPoint shares one process with the user's own window, so only close the one this app started
            finally { try { if (app != null && (kind != "PowerPoint" || pid != 0)) app.Quit(); } catch { } if (app != null) System.Runtime.InteropServices.Marshal.FinalReleaseComObject(app); }
        }) { IsBackground = true };
        th.SetApartmentState(ApartmentState.STA); th.Start(); var sw = Stopwatch.StartNew();
        while (!th.Join(150))
            if (ct.IsCancellationRequested || sw.Elapsed.TotalMinutes > 3)
            {
                if (pid != 0) try { Process.GetProcessById(pid).Kill(); } catch { }
                ct.ThrowIfCancellationRequested(); throw new TimeoutException(kind + " did not answer");
            }
        if (err != null) throw err;
    }
    static int[] Procs(string kind) => Process.GetProcessesByName(kind switch { "Word" => "WINWORD", "Excel" => "EXCEL", _ => "POWERPNT" }).Select(p => p.Id).ToArray();

    static string LibreOffice()
    {
        var o = Environment.GetEnvironmentVariable("PANDA_SOFFICE"); if (o != null) return o == "" ? null : o;
        return new[] { Environment.SpecialFolder.ProgramFiles, Environment.SpecialFolder.ProgramFilesX86 }.Select(f => Path.Combine(Environment.GetFolderPath(f), "LibreOffice", "program", "soffice.exe")).FirstOrDefault(File.Exists);
    }
    static void ViaLibre(string exe, string src, string pdf, CancellationToken ct)
    {
        var t = Paths.Temp();
        try
        {
            Run(exe, ["-env:UserInstallation=" + new Uri(Path.Combine(t, "profile")).AbsoluteUri, "--headless", "--norestore", "--convert-to", "pdf", "--outdir", t, src], ct);
            var o = Path.Combine(t, Path.GetFileNameWithoutExtension(src) + ".pdf"); if (File.Exists(o)) File.Move(o, pdf, true);
        }
        finally { Wipe(t); }
    }

    public static void Html(string html, string pdf, CancellationToken ct)
    {
        var t = Paths.Temp(); var f = Path.Combine(t, "page.html");
        try { File.WriteAllText(f, html); Url(new Uri(f).AbsoluteUri, pdf, ct); } finally { Wipe(t); }
    }
    public static void Url(string url, string pdf, CancellationToken ct)
    {
        var b = Browser() ?? throw new FriendlyException("This tool needs Microsoft Edge or Google Chrome, and neither was found on this computer.");
        var t = Paths.Temp(); var o = Path.Combine(t, "out.pdf");
        try
        {
            var a = new List<string> { "--headless=new", "--disable-gpu", "--no-first-run", "--no-default-browser-check", "--disable-extensions", "--no-pdf-header-footer", "--virtual-time-budget=8000", "--user-data-dir=" + Path.Combine(t, "profile"), "--print-to-pdf=" + o };
            a.Add(url); Run(b, a, ct);
            for (int i = 0; i < 40 && !Ok(o); i++) { ct.ThrowIfCancellationRequested(); Thread.Sleep(250); }
            if (!Ok(o)) throw new FriendlyException("The page could not be turned into a PDF. If it is a web address, check it and your internet connection.");
            for (int i = 0; ; i++) try { File.Move(o, pdf, true); break; } catch (IOException) when (i < 20) { Thread.Sleep(200); }
        }
        finally { Wipe(t); }
    }
    static string Browser()
    {
        var o = Environment.GetEnvironmentVariable("PANDA_BROWSER"); if (!string.IsNullOrEmpty(o)) return o;
        if (!OperatingSystem.IsWindows()) return null;
        foreach (var exe in new[] { "msedge.exe", "chrome.exe" })
            foreach (var root in new[] { Registry.CurrentUser, Registry.LocalMachine })
            { using var k = root.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\App Paths\" + exe); if (k?.GetValue(null) is string p && File.Exists(p.Trim('"'))) return p.Trim('"'); }
        return new[] { Environment.SpecialFolder.ProgramFilesX86, Environment.SpecialFolder.ProgramFiles }.Select(f => Path.Combine(Environment.GetFolderPath(f), @"Microsoft\Edge\Application\msedge.exe")).FirstOrDefault(File.Exists);
    }
    static void Run(string exe, IEnumerable<string> args, CancellationToken ct)
    {
        var si = new ProcessStartInfo(exe) { UseShellExecute = false, CreateNoWindow = true }; foreach (var a in args) si.ArgumentList.Add(a);
        using var p = Process.Start(si); var sw = Stopwatch.StartNew();
        while (!p.WaitForExit(100)) if (ct.IsCancellationRequested || sw.Elapsed.TotalSeconds > 150) { try { p.Kill(true); } catch { } ct.ThrowIfCancellationRequested(); throw new FriendlyException("The conversion took too long and was stopped."); }
    }
    static void Wipe(string d) { for (int i = 0; i < 8; i++) try { Directory.Delete(d, true); return; } catch { Thread.Sleep(150); } }
}
