using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using Microsoft.Win32;
namespace PandaLauncher;

/// <summary>A message that is written for the person using the launcher.</summary>
public class SayException : Exception { public SayException(string m) : base(m) { } }

/// <summary>What the shop says about the newest version.</summary>
public class Release { public string Version = ""; public string[] Notes = new string[0]; public string Sha256, Url; public long Size; public string LauncherVersion = "", LauncherSha256, LauncherUrl; public bool Paid; }

/// <summary>The order code. It comes from the name of the downloaded file, so most people never type it.</summary>
public static class Order
{
    public static readonly Regex Shape = new Regex(@"(panda-[a-z0-9]{20})(?:\.|&key=|%26key%3D)([A-Za-z0-9_-]{32})");
    static string File_ => Path.Combine(Place.Data, "order.dat"); static readonly byte[] Salt = Encoding.UTF8.GetBytes("ImageToText Panda order");
    public static string Read(string text) { var m = Shape.Match(text ?? ""); return m.Success ? m.Groups[1].Value + "." + m.Groups[2].Value : null; }
    public static string Load()
    {
        try { if (File.Exists(File_)) return Read(Encoding.UTF8.GetString(ProtectedData.Unprotect(File.ReadAllBytes(File_), Salt, DataProtectionScope.CurrentUser))); } catch (Exception e) { Log.Write(e); }
        using (var k = Registry.CurrentUser.OpenSubKey(Place.Key)) { var c = Read(k?.GetValue("InstalledFrom") as string); if (c != null) Save(c); return c; }
    }
    public static void Save(string code) { try { Directory.CreateDirectory(Place.Data); File.WriteAllBytes(File_, ProtectedData.Protect(Encoding.UTF8.GetBytes(code), Salt, DataProtectionScope.CurrentUser)); } catch (Exception e) { Log.Write(e); } }
    public static void Forget() { try { File.Delete(File_); using (var k = Registry.CurrentUser.OpenSubKey(Place.Key, true)) k?.DeleteValue("InstalledFrom", false); } catch (Exception e) { Log.Write(e); } }
}

public static class Place
{
    static readonly string Local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
    public const string Key = @"Software\ImageToTextPanda\Launcher"; const string Un = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\ImageToTextPanda", Run = @"Software\Microsoft\Windows\CurrentVersion\Run";
    public static string Data = Path.Combine(Local, "ImageToTextPanda Launcher"), Panda = Path.Combine(Local, "Programs", "ImageToTextPanda"), Exe = Path.Combine(Panda, "ImageToTextPanda.exe"), Uninstaller = Path.Combine(Panda, "Uninstall.exe");
    public static bool Installed => File.Exists(Exe);
    public static string Version { get { if (!Installed) return null; using (var k = Registry.CurrentUser.OpenSubKey(Un)) return k?.GetValue("DisplayVersion") as string ?? "0"; } }
    public static bool StartsWithWindows
    {
        get { using (var k = Registry.CurrentUser.OpenSubKey(Run)) return k?.GetValue("ImageToTextPanda") != null; }
        set { using (var k = Registry.CurrentUser.CreateSubKey(Run)) { if (value) k.SetValue("ImageToTextPanda", "\"" + Exe + "\""); else k.DeleteValue("ImageToTextPanda", false); } }
    }
    public static bool Newer(string a, string b) => System.Version.TryParse(a, out var x) && (!System.Version.TryParse(b, out var y) || x > y);
}
public static class Log { public static void Write(object o) { try { Directory.CreateDirectory(Place.Data); var f = Path.Combine(Place.Data, "log.txt"); if (File.Exists(f) && new FileInfo(f).Length > 300000) File.Delete(f); File.AppendAllText(f, $"{DateTime.Now:s} {Regex.Replace(o.ToString(), @"[A-Za-z0-9_-]{32}", "(code)")}\r\n"); } catch { } } }

public static class Shop
{
    public static string Site = "https://www.imagetotextonline.co.ke";   // only the self-test may change this
    public static readonly string Mine = typeof(Shop).Assembly.GetName().Version.ToString(3);
    static readonly HttpClient Http = Make(); static HttpClient Make() { ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12; var h = new HttpClient { Timeout = TimeSpan.FromSeconds(30) }; h.DefaultRequestHeaders.UserAgent.ParseAdd("PandaLauncher/" + Mine); return h; }
    static readonly HttpClient Big = MakeBig(); static HttpClient MakeBig() { var h = new HttpClient { Timeout = Timeout.InfiniteTimeSpan }; h.DefaultRequestHeaders.UserAgent.ParseAdd("PandaLauncher/" + Mine); return h; }

    /// <summary>Asks the shop for the newest version. The order code decides whether it may be downloaded.</summary>
    public static async Task<Release> Look(string code)
    {
        HttpResponseMessage r; string t;
        try { r = await Http.PostAsync(Site + "/api/launcher", new StringContent(new JavaScriptSerializer().Serialize(new { code }), Encoding.UTF8, "application/json")); t = await r.Content.ReadAsStringAsync(); }
        catch (Exception e) when (e is HttpRequestException || e is TaskCanceledException) { Log.Write(e.Message); throw new SayException("We could not reach the Panda website. Check your internet and try again."); }
        Dictionary<string, object> j = null; try { j = new JavaScriptSerializer().Deserialize<Dictionary<string, object>>(t); } catch (Exception) { }
        if (j == null) { Log.Write("Shop answered " + (int)r.StatusCode); throw new SayException("The Panda website is not answering properly right now. Please try again a little later."); }
        string S(string k) => j.TryGetValue(k, out var v) ? v as string : null; if (!r.IsSuccessStatusCode) throw new SayException(S("error") ?? "Something went wrong. Please try again.");
        string Abs(string u) => u == null ? null : new Uri(new Uri(Site), u).ToString();
        return new Release { Version = S("version") ?? "", Sha256 = S("sha256"), Url = Abs(S("url")), Size = j.TryGetValue("size", out var z) ? Convert.ToInt64(z) : 0, Paid = S("url") != null, LauncherVersion = S("launcher") ?? "", LauncherSha256 = S("launcherSha256"), LauncherUrl = Abs(S("launcherUrl")), Notes = j.TryGetValue("notes", out var n) && n is System.Collections.ArrayList l ? l.OfType<string>().ToArray() : new string[0] };
    }

    /// <summary>Downloads a file, carries on where it stopped last time, and keeps it only if it is exactly the file the shop described.</summary>
    public static async Task<string> Fetch(string url, string sha256, long size, string name, IProgress<(long Done, long All)> p, CancellationToken stop)
    {
        if (!Regex.IsMatch(sha256 ?? "", "^[0-9a-f]{64}$") || !Uri.TryCreate(url, UriKind.Absolute, out var u) || u.GetLeftPart(UriPartial.Authority) != new Uri(Site).GetLeftPart(UriPartial.Authority)) throw new SayException("The Panda website sent an answer the launcher does not trust. Nothing was downloaded.");
        var dir = Path.Combine(Place.Data, "download"); Directory.CreateDirectory(dir); var part = Path.Combine(dir, sha256 + ".part"); var file = Path.Combine(dir, name); foreach (var old in Directory.GetFiles(dir)) if (old != part) try { File.Delete(old); } catch (IOException) { }
        try { var root = new DriveInfo(Path.GetPathRoot(dir)); if (root.AvailableFreeSpace < size * 5) throw new SayException($"There is not enough free space on this computer. The panda needs about {size * 5 / 1048576} MB."); } catch (ArgumentException) { }
        for (int tries = 0; ; tries++)
        {
            try
            {
                long have = File.Exists(part) ? new FileInfo(part).Length : 0; if (have > size && size > 0) { File.Delete(part); have = 0; }
                if (have < size || size == 0)
                {
                    var q = new HttpRequestMessage(HttpMethod.Get, url); if (have > 0) q.Headers.Range = new System.Net.Http.Headers.RangeHeaderValue(have, null);
                    using (var r = await Big.SendAsync(q, HttpCompletionOption.ResponseHeadersRead, stop))
                    {
                        if (!r.IsSuccessStatusCode) throw new SayException(r.StatusCode == HttpStatusCode.Forbidden ? "This order cannot be downloaded any more. Please ask us for a new link." : "The download did not start. Please try again in a minute."); bool more = r.StatusCode == HttpStatusCode.PartialContent; if (!more) have = 0;
                        using (var i = await r.Content.ReadAsStreamAsync()) using (var o = new FileStream(part, more ? FileMode.Append : FileMode.Create)) { var b = new byte[131072]; while (true) { var read = i.ReadAsync(b, 0, b.Length, stop); if (await Task.WhenAny(read, Task.Delay(30000, stop)) != read) { stop.ThrowIfCancellationRequested(); throw new IOException("No data for 30 seconds"); } int n = await read; if (n == 0) break; await o.WriteAsync(b, 0, n, stop); have += n; p?.Report((have, size)); } }
                    }
                }
                if (size > 0 && have < size) throw new IOException("The connection closed early"); break;
            }
            catch (Exception e) when (!(e is SayException) && !stop.IsCancellationRequested) { Log.Write("Download: " + e.Message); if (tries >= 5) throw new SayException("The download keeps stopping. Check your internet and click again. It will carry on where it stopped."); await Task.Delay(1500 * (tries + 1), stop); }
        }
        var hash = await Task.Run(() => { using (var h = SHA256.Create()) using (var f = File.OpenRead(part)) return BitConverter.ToString(h.ComputeHash(f)).Replace("-", "").ToLowerInvariant(); });
        if (hash != sha256) { File.Delete(part); throw new SayException("The download was damaged on the way, so it was deleted. Please try again."); }
        File.Delete(file); File.Move(part, file); return file;
    }

    /// <summary>Runs the panda's own installer without any questions. A panda that is open is closed first.</summary>
    public static async Task Install(string setup)
    {
        bool first = !Place.Installed, starts = Place.StartsWithWindows; int code = await Run(setup, "/S /LAUNCHER"); if (code != 0 || !Place.Installed) { Log.Write("Installer ended with " + code); throw new SayException("The panda could not be installed. Restart your computer and try again."); }
        if (!first) Place.StartsWithWindows = starts; try { File.Delete(setup); } catch (IOException) { }
    }
    public static async Task Uninstall(bool settings)
    {
        await Run(Place.Uninstaller, "/S"); for (int i = 0; i < 60 && Place.Installed; i++) await Task.Delay(500); if (Place.Installed) throw new SayException("The panda could not be removed. Close it and try again.");
        if (settings) try { Directory.Delete(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ImageToTextPanda"), true); } catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { Log.Write(e.Message); }
    }
    static Task<int> Run(string f, string a) => Task.Run(() => { using (var p = Process.Start(new ProcessStartInfo(f, a) { UseShellExecute = false })) { p.WaitForExit(); return p.ExitCode; } });
    /// <summary>Hands the newer launcher to Windows Installer, which waits for this one to close and opens it again.</summary>
    public static void UpdateMe(string msi) => Process.Start(new ProcessStartInfo("msiexec.exe", $"/i \"{msi}\" /passive LAUNCHAFTER=1") { UseShellExecute = true });
    public static void Open(string what, string args = "") { try { Process.Start(new ProcessStartInfo(what, args) { UseShellExecute = true }); } catch (Exception e) { Log.Write(e); throw new SayException("Windows could not open this. Try Repair."); } }
}
