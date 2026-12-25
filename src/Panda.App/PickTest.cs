using System.Diagnostics;
using System.Drawing;
using System.Net;
using System.Runtime.InteropServices;
using System.Windows;
using Point = System.Drawing.Point;
using Panda.Core;
namespace Panda.App;

public partial class App
{
    [DllImport("user32.dll")] static extern void keybd_event(byte vk, byte scan, uint flags, IntPtr extra); [DllImport("user32.dll")] static extern bool SetCursorPos(int x, int y); [DllImport("user32.dll")] static extern void mouse_event(uint f, int x, int y, uint d, IntPtr e);
    /// <summary>Clicks real pictures in the real browsers on this computer and checks that the right addresses come back. Used by the build on GitHub.</summary>
    public int PickTest(string dir)
    {
        Testing = true; Directory.CreateDirectory(dir); var log = new List<string>(); int bad = 0; Settings.Now.NoticeClicks = true;
        Startup += async (_, _) =>
        {
            try
            {
                const string home = "http://localhost:8099/"; var web = new HttpListener(); web.Prefixes.Add(home); web.Start(); var colours = new Dictionary<string, string> { ["red"] = "#FF0000", ["green"] = "#00FF00", ["blue"] = "#0000FF", ["yellow"] = "#FFFF00" }; byte[] Pic(string c, uint n) { using var m = new ImageMagick.MagickImage(new ImageMagick.MagickColor(c), n, n) { Format = ImageMagick.MagickFormat.Png }; return m.ToByteArray(); }
                var note = await Runner.RunAsync(new ConvertJob { Tool = Tools.Get("text-image"), Text = "Family meeting on Saturday 9 January\nContribution is Ksh 1,500 per person", OutputFolder = Path.GetFullPath(dir), Options = { ["name"] = "Poster" } }); var words = Convert.ToBase64String(File.ReadAllBytes(note.Files[0])); new PandaWindow().Show();
                string page = $"<!doctype html><meta charset=utf-8><title>Pictures</title><body style='margin:20px'><img src='data:image/png;base64,{words}' style='position:absolute;left:20px;top:330px;width:560px' alt=''><img src=red.png width=170 height=170 alt='A red kite'> <a href='https://example.com/imgres?imgurl=http%3A%2F%2Flocalhost%3A8099%2Fgreen-large.png&x=1'><img width=170 height=170 src='data:image/png;base64,{Convert.ToBase64String(Pic("#00FF00", 170))}' alt='Green field'></a> <div style='position:relative;display:inline-block'><img width=170 height=170 src=blue.png srcset='blue.png 170w, blue-large.png 900w' sizes=170px alt='Blue lake'><div style='position:absolute;inset:0'></div></div> <img width=170 height=170 src=yellow.png alt=''><img width=170 height=170 src=yellow.png alt=''><p style='font:20px/60px Arial;margin:0'>Nairobi means cool water in the Maasai language.</p></body>";
                _ = Task.Run(async () => { while (web.IsListening) { HttpListenerContext c; try { c = await web.GetContextAsync(); } catch (Exception) { return; } var n = c.Request.Url.AbsolutePath.Trim('/'); var b = n == "" ? System.Text.Encoding.UTF8.GetBytes(page) : colours.TryGetValue(n.Replace("-large", "").Replace(".png", ""), out var k) ? Pic(k, n.Contains("-large") ? 900u : 170u) : null; c.Response.StatusCode = b == null ? 404 : 200; c.Response.ContentType = n == "" ? "text/html; charset=utf-8" : "image/png"; if (b != null) c.Response.OutputStream.Write(b); c.Response.Close(); } });
                string t = Path.Combine(Path.GetTempPath(), "picktest-" + Environment.ProcessId), pf = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), x86 = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86);
                Clicked.Start(); Directory.CreateDirectory(t + "f"); File.WriteAllText(t + "f\\user.js", "user_pref(\"browser.aboutwelcome.enabled\", false);\nuser_pref(\"browser.preonboarding.enabled\", false);\nuser_pref(\"termsofuse.acceptedVersion\", 999);\nuser_pref(\"termsofuse.bypassNotification\", true);\nuser_pref(\"browser.startup.homepage_override.mstone\", \"ignore\");\nuser_pref(\"datareporting.policy.dataSubmissionEnabled\", false);\nuser_pref(\"browser.shell.checkDefaultBrowser\", false);\n");
                foreach (var (name, exe, args) in new[] { ("Chrome", $@"{pf}\Google\Chrome\Application\chrome.exe", $"--no-first-run --no-default-browser-check --user-data-dir=\"{t}c\" --window-position=0,0 --window-size=1000,720 "), ("Edge", $@"{x86}\Microsoft\Edge\Application\msedge.exe", $"--no-first-run --user-data-dir=\"{t}e\" --window-position=0,0 --window-size=1000,720 "), ("Firefox", $@"{pf}\Mozilla Firefox\firefox.exe", $"-no-remote -profile \"{t}f\" -width 1000 -height 720 ") })
                {
                    if (!File.Exists(exe)) { log.Add("NOTE " + name + " is not on this computer"); continue; } log.Add($"== {name} {FileVersionInfo.GetVersionInfo(exe).FileVersion}"); using var p = Process.Start(new ProcessStartInfo(exe, args + home)); Dictionary<string, Point> spots = [];
                    for (int i = 0; i < 25 && spots.Count < 3; i++) { await Task.Delay(1000); spots = Find(Path.Combine(dir, name + ".png")); } if (spots.Count < 3) { bad++; log.Add($"FAIL {name} did not show the page"); }
                    foreach (var (colour, want) in new[] { ("red", "red.png"), ("green", "green-large.png"), ("blue", "blue-large.png") })
                    {
                        if (!spots.TryGetValue(colour, out var at)) continue; Clicked.Last = null; Clicked.Trail.Clear(); SetCursorPos(at.X, at.Y); await Task.Delay(120); uint down = 2, up = 4; if (colour == "green") { down = 8; up = 16; } var w = Stopwatch.StartNew(); mouse_event(down, 0, 0, 0, 0); mouse_event(up, 0, 0, 0, 0); while (Clicked.Last == null && w.ElapsedMilliseconds < 5000) await Task.Delay(30); double ms = w.ElapsedMilliseconds; bool direct = Clicked.Last?.Url != null;
                        var got = await Clicked.Offer(default); bool ok = got?.Url.EndsWith("/" + want) == true; if (!ok) bad++; log.Add($"{(ok ? "PASS" : "FAIL")} {name}, {colour} picture: {(got == null ? "nothing" : got.Url[..Math.Min(80, got.Url.Length)])} ({(direct ? "from the browser" : "from the page")}, {ms:0} ms)"); if (!ok || colour == "red") lock (Clicked.Trail) log.AddRange(Clicked.Trail.Take(14).Select(x => "       " + (x.Length > 160 ? x[..160] : x))); if (colour == "green") { await Task.Delay(400); keybd_event(0x1B, 0, 0, 0); keybd_event(0x1B, 0, 2, 0); await Task.Delay(400); }
                        if (ok && colour == "blue") { var r = await Runner.RunAsync(new ConvertJob { Tool = Tools.Get("download"), Extra = got, OutputFolder = Path.GetFullPath(dir) }); log.Add($"{(r.Files.Count == 1 && r.Notes[0].StartsWith("900") ? "PASS" : "FAIL")} saved as {Path.GetFileName(r.Files[0])}. {r.Notes[0]}"); }
                    }
                    if (spots.TryGetValue("red", out var red))
                    {
                        // three quick clicks highlight the whole paragraph under the pictures
                        Clipboard.SetText("keep me"); SetCursorPos(red.X, red.Y + 122); await Task.Delay(700); for (int i = 0; i < 3; i++) { mouse_event(2, 0, 0, 0, 0); mouse_event(4, 0, 0, 0, 0); await Task.Delay(60); } await Task.Delay(500); var w = Stopwatch.StartNew(); var text = await Highlight.Get(); double ms = w.ElapsedMilliseconds; bool ok = text == "Nairobi means cool water in the Maasai language."; bool kept = Clipboard.GetText() == "keep me"; if (!ok || !kept) bad++; log.Add($"{(ok ? "PASS" : "FAIL")} {name}, highlighted text: {text ?? "nothing"} ({Highlight.How}, {ms:0} ms)"); if (!kept) log.Add("FAIL the clipboard was changed");
                        if (ok) foreach (var id in new[] { "text-pdf", "text-word" }) { var r = await Runner.RunAsync(new ConvertJob { Tool = Tools.Get(id), Text = text, OutputFolder = Path.GetFullPath(dir), Options = { ["name"] = Controller.NameOf(text) } }); log.Add($"PASS saved as {Path.GetFileName(r.Files[0])}"); }
                        // drags over a picture of words in the page, the way a person would
                        ScreenText.Start(); for (int i = 0; i < 30 && !ScreenText.Choosing; i++) await Task.Delay(100); await Task.Delay(400); SetCursorPos(red.X - 90, red.Y + 220); await Task.Delay(100); mouse_event(2, 0, 0, 0, 0); for (int i = 1; i <= 8; i++) { SetCursorPos(red.X - 90 + i * 72, Math.Min(715, red.Y + 220 + i * 40)); await Task.Delay(30); } if (name == "Chrome") Find(Path.Combine(dir, "Chrome-choosing.png")); mouse_event(4, 0, 0, 0, 0); w.Restart();
                        for (int i = 0; i < 120 && !(Clipboard.GetText().Contains("1,500") && Clipboard.GetText().Contains("Saturday")); i++) await Task.Delay(100); var seen = Clipboard.GetText(); bool read = seen.Contains("1,500") && seen.Contains("Saturday") && !seen.Contains("localhost") && !seen.Contains("Nairobi"); if (!read) bad++; log.Add($"{(read ? "PASS" : "FAIL")} {name}, text copied from a picture: {seen.ReplaceLineEndings(" / ")} ({w.ElapsedMilliseconds} ms)"); Controller.ClearResult(); await Task.Delay(300);
                        SetCursorPos(900, 640); for (int i = 0; i < 2; i++) { mouse_event(2, 0, 0, 0, 0); mouse_event(4, 0, 0, 0, 0); await Task.Delay(700); }   // the first click only brings the browser back to the front var none = await Highlight.Get(); if (none != null) { bad++; log.Add($"FAIL {name} found text when nothing was highlighted: {none}"); } else log.Add($"PASS {name}, nothing highlighted, nothing offered");
                    }
                    foreach (var x in Process.GetProcessesByName(Path.GetFileNameWithoutExtension(exe))) try { if (x.StartTime >= p.StartTime) x.Kill(); } catch (Exception) { } await Task.Delay(1500);
                }
                web.Stop();
            }
            catch (Exception e) { bad++; log.Add("ERROR " + e); }
            File.WriteAllLines(Path.Combine(dir, "picktest.txt"), log); Shutdown(bad);
        };
        return Run();
        static Dictionary<string, Point> Find(string save)
        {
            var r = new Dictionary<string, Point>(); using var b = new Bitmap(1020, 740); using (var g = Graphics.FromImage(b)) g.CopyFromScreen(0, 0, 0, 0, b.Size); b.Save(save); foreach (var (n, c) in new[] { ("red", Color.FromArgb(255, 0, 0)), ("green", Color.FromArgb(0, 255, 0)), ("blue", Color.FromArgb(0, 0, 255)) }) { long x = 0, y = 0, k = 0; for (int j = 0; j < b.Height; j += 4) for (int i = 0; i < b.Width; i += 4) { var p = b.GetPixel(i, j); if (Math.Abs(p.R - c.R) + Math.Abs(p.G - c.G) + Math.Abs(p.B - c.B) < 40) { x += i; y += j; k++; } } if (k > 400) r[n] = new((int)(x / k), (int)(y / k)); } return r;
        }
    }
}
