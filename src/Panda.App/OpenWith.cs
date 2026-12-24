using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32;
using Panda.Core;
namespace Panda.App;

/// <summary>Opens each file in the app people expect, even when a code editor has taken over the file type in Windows.</summary>
public static class OpenWith
{
    [DllImport("shlwapi.dll", CharSet = CharSet.Unicode)] static extern int AssocQueryStringW(int flags, int str, string assoc, string extra, StringBuilder o, ref int n);
    static readonly string[] Editors = ["code", "code - insiders", "vscodium", "cursor", "windsurf", "antigravity", "devenv", "sublime_text", "notepad++", "atom", "openwith"];

    static string Registered(string exe)
    {
        foreach (var hive in new[] { RegistryHive.CurrentUser, RegistryHive.LocalMachine })
            foreach (var view in new[] { RegistryView.Registry64, RegistryView.Registry32 })
                try { using var b = RegistryKey.OpenBaseKey(hive, view); using var k = b.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\App Paths\" + exe); if (k?.GetValue(null) is string p && System.IO.File.Exists(p = Environment.ExpandEnvironmentVariables(p.Trim('"')))) return p; } catch (Exception e) when (e is System.Security.SecurityException or IOException) { }
        return null;
    }
    static string Folder(Environment.SpecialFolder f, string rest) { var p = Path.Combine(Environment.GetFolderPath(f), rest); return System.IO.File.Exists(p) ? p : null; }
    static string Libre(string exe) => Folder(Environment.SpecialFolder.ProgramFiles, @"LibreOffice\program\" + exe) ?? Folder(Environment.SpecialFolder.ProgramFilesX86, @"LibreOffice\program\" + exe);
    static string Chrome() => Registered("chrome.exe") ?? Folder(Environment.SpecialFolder.ProgramFiles, @"Google\Chrome\Application\chrome.exe") ?? Folder(Environment.SpecialFolder.LocalApplicationData, @"Google\Chrome\Application\chrome.exe") ?? Registered("msedge.exe") ?? Folder(Environment.SpecialFolder.ProgramFilesX86, @"Microsoft\Edge\Application\msedge.exe");

    static string Preferred(string ext) => ext switch
    {
        ".doc" or ".docx" or ".docm" or ".rtf" => Registered("Winword.exe") ?? Registered("wps.exe") ?? Libre("swriter.exe"),
        ".xls" or ".xlsx" or ".xlsm" or ".csv" or ".tsv" => Registered("excel.exe") ?? Registered("et.exe") ?? Libre("scalc.exe"),
        ".ppt" or ".pptx" or ".pptm" => Registered("powerpnt.exe") ?? Registered("wpp.exe") ?? Libre("simpress.exe"),
        ".pdf" or ".html" or ".htm" or ".svg" => Chrome(), ".txt" or ".log" or ".md" => Folder(Environment.SpecialFolder.System, "notepad.exe") ?? Folder(Environment.SpecialFolder.Windows, "notepad.exe"), _ => null
    };
    static bool Picture(string ext) => Tools.Get("image-text").Extensions.Contains(ext);
    /// <summary>The Windows default app, unless that is a code editor or nothing at all.</summary>
    static string Default(string ext) { int n = 1024; var s = new StringBuilder(n); if (AssocQueryStringW(0, 2, ext, null, s, ref n) != 0) return null; var exe = Path.GetFileNameWithoutExtension(s.ToString()).ToLowerInvariant(); return Editors.Contains(exe) ? null : exe; }

    public static string Describe(string f) { var e = Path.GetExtension(f).ToLowerInvariant(); return Preferred(e) ?? Default(e) ?? (Picture(e) ? "Photos" : "the Windows app picker"); }
    public static void File(string f)
    {
        if (!System.IO.File.Exists(f)) { Toast.Show("This file has been moved or deleted."); return; } var ext = Path.GetExtension(f).ToLowerInvariant();
        try
        {
            if (Preferred(ext) is { } app) { var i = new ProcessStartInfo(app) { UseShellExecute = false, WorkingDirectory = Path.GetDirectoryName(f) }; i.ArgumentList.Add(ext is ".pdf" or ".html" or ".htm" or ".svg" ? new Uri(f).AbsoluteUri : f); Process.Start(i); return; }
            if (Default(ext) != null) { Process.Start(new ProcessStartInfo(f) { UseShellExecute = true }); return; }
            if (Picture(ext)) { Process.Start(new ProcessStartInfo("ms-photos:viewer?fileName=" + Uri.EscapeDataString(f)) { UseShellExecute = true }); return; }
            Toast.Show("No Office app was found. Choose an app to open this file."); Process.Start(new ProcessStartInfo("rundll32.exe", $"shell32.dll,OpenAs_RunDLL {f}") { UseShellExecute = false });
        }
        catch (Exception e) { Log.Write(e); Native.Open(f); }
    }
}
