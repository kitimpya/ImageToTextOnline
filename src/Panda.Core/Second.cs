using System.Runtime.InteropServices;
using ImageMagick;
namespace Panda.Core;

/// <summary>A second reader (Tesseract) for words that are not in the dictionary. It only gets a say when it sees a real word that differs by a letter or two.</summary>
public static class Second
{
    [DllImport("tesseract55")] static extern IntPtr TessBaseAPICreate();
    [DllImport("tesseract55")] static extern int TessBaseAPIInit3(IntPtr h, [MarshalAs(UnmanagedType.LPUTF8Str)] string path, [MarshalAs(UnmanagedType.LPUTF8Str)] string language);
    [DllImport("tesseract55")] static extern void TessBaseAPISetPageSegMode(IntPtr h, int mode);
    [DllImport("tesseract55")] static extern int TessBaseAPIIsValidWord(IntPtr h, [MarshalAs(UnmanagedType.LPUTF8Str)] string word);
    [DllImport("tesseract55")] static extern void TessBaseAPISetImage(IntPtr h, byte[] pixels, int width, int height, int bytesPerPixel, int bytesPerLine);
    [DllImport("tesseract55")] static extern void TessBaseAPISetSourceResolution(IntPtr h, int dpi);
    [DllImport("tesseract55")] static extern IntPtr TessBaseAPIGetUTF8Text(IntPtr h);
    [DllImport("tesseract55")] static extern IntPtr TessBaseAPIAllWordConfidences(IntPtr h);
    [DllImport("tesseract55")] static extern void TessDeleteIntArray(IntPtr numbers);
    [DllImport("tesseract55")] static extern void TessDeleteText(IntPtr text);
    [DllImport("tesseract55")] static extern void TessBaseAPIDelete(IntPtr h);

    static readonly object Gate = new(); static IntPtr api; static bool failed; static string Folder => Path.Combine(Paths.Bundled, "tess");
    static Second() => NativeLibrary.SetDllImportResolver(typeof(Second).Assembly, (name, _, _) =>
    {
        if (name != "tesseract55") return IntPtr.Zero; if (!OperatingSystem.IsWindows()) return NativeLibrary.TryLoad("libtesseract.so.5", out var so) ? so : IntPtr.Zero;
        NativeLibrary.TryLoad(Path.Combine(Folder, "leptonica-1.85.0.dll"), out _); return NativeLibrary.TryLoad(Path.Combine(Folder, "tesseract55.dll"), out var dll) ? dll : IntPtr.Zero;
    });
    /// <summary>Starts the reader. When that is not possible the app simply goes on with one reader.</summary>
    static bool Ready()
    {
        if (api != IntPtr.Zero) return true; if (failed) return false;
        try { if (OperatingSystem.IsWindows()) Environment.SetEnvironmentVariable("OMP_THREAD_LIMIT", "1"); var h = TessBaseAPICreate(); if (TessBaseAPIInit3(h, Folder, "eng") != 0) { TessBaseAPIDelete(h); throw new InvalidOperationException("Tesseract could not start"); } TessBaseAPISetPageSegMode(h, 7); api = h; return true; }
        catch (Exception e) { Log.Write(e); failed = true; return false; }
    }
    public static bool Works { get { lock (Gate) return Ready(); } }
    public static void Rest() { lock (Gate) { if (api == IntPtr.Zero) return; TessBaseAPIDelete(api); api = IntPtr.Zero; } }

    /// <param name="im">The picture that was read.</param>
    /// <param name="k">Turns pixels of the picture into the units of the words.</param>
    public static void Check(IMagickImage<byte> im, IEnumerable<Word> words, double k) { try { Look(im, words, k); } catch (Exception e) { Log.Write(e); } }   // help that fails must never stop a conversion
    static void Look(IMagickImage<byte> im, IEnumerable<Word> words, double k)
    {
        var ask = words.Where(w => Core(w.Text) is { Length: >= 4 and < 30 } c && c.All(char.IsLetter) && c.All(q => q < 0x250)).ToList(); if (ask.Count == 0) return;
        lock (Gate)
        {
            if (!Ready()) return; var known = new Dictionary<string, bool>(); bool Real(string s) => known.TryGetValue(s, out var v) ? v : known[s] = TessBaseAPIIsValidWord(api, s) != 0 || TessBaseAPIIsValidWord(api, s.ToLowerInvariant()) != 0;
            // a page in another language is left alone: hardly any of its words are in the dictionary
            int real = ask.Count(w => Real(Core(w.Text))); if (ask.Count > 6 && real < ask.Count * .55) return; ask.RemoveAll(w => Real(Core(w.Text)) || w.Conf >= 90 && Core(w.Text) is var c && char.IsUpper(c[0]) && !c.All(char.IsUpper) && Scan.Plain(c) == c); int left = 25;
            var all = words.ToList(); foreach (var w in ask.OrderBy(w => w.Conf))
            {
                if (left-- == 0) break; string old = Core(w.Text); bool name = char.IsUpper(old[0]) && !old.All(char.IsUpper), small = old.All(char.IsLower);
                // letters that look alike: when exactly one swap gives a real word, that is the word
                if (small && old.Length >= 6 && Twins(old).Where(Real).Distinct().Take(2).ToList() is { Count: 1 } one && Near(old).Where(s => s != one[0] && TessBaseAPIIsValidWord(api, s) != 0).Take(1).ToList().Count == 0) { w.Text = w.Text.Replace(old, one[0]); continue; }
                // the neighbours are shown too, because a word is easier to read in its sentence
                double h = (w.B - w.Y) / k; bool Beside(Word q) => q != w && Math.Abs(q.CY - w.CY) < (w.B - w.Y) * .4 && Math.Abs(q.B - q.Y - w.B + w.Y) < (w.B - w.Y) * .5; var l = all.Where(q => Beside(q) && q.R <= w.X + (w.B - w.Y) * .3 && w.X - q.R < w.B - w.Y).MaxBy(q => q.R); var n = all.Where(q => Beside(q) && q.X >= w.R - (w.B - w.Y) * .3 && q.X - w.R < w.B - w.Y).MinBy(q => q.X);
                int x = Math.Max(0, (int)((l ?? w).X / k - h * .2)), y = Math.Max(0, (int)(w.Y / k - h * .15)), x1 = Math.Min((int)im.Width, (int)((n ?? w).R / k + h * .2)), y1 = Math.Min((int)im.Height, (int)(w.B / k + h * .15)); if (x1 - x < 8 || y1 - y < 6) continue;
                using var c = im.Clone(); c.Crop(new MagickGeometry(x, y, (uint)(x1 - x), (uint)(y1 - y))); c.ResetPage(); c.ColorSpace = ColorSpace.Gray; c.Depth = 8; if (h < 48) c.Resize(new Percentage(Math.Clamp(4800 / h, 100, 400))); c.BorderColor = MagickColors.White; c.Border(16); var px = c.ToByteArray(MagickFormat.Gray); int cw = (int)c.Width, ch = (int)c.Height; if (px.Length < cw * ch) continue;
                TessBaseAPISetImage(api, px, cw, ch, 1, cw); TessBaseAPISetSourceResolution(api, 300); var p = TessBaseAPIGetUTF8Text(api); if (p == IntPtr.Zero) continue; var said = (Marshal.PtrToStringUTF8(p) ?? "").Split([' ', '\n'], StringSplitOptions.RemoveEmptyEntries); TessDeleteText(p); var sure = new List<int>(); var cp = TessBaseAPIAllWordConfidences(api); if (cp != IntPtr.Zero) { for (int i = 0; Marshal.ReadInt32(cp, i * 4) is >= 0 and var v; i++) sure.Add(v); TessDeleteIntArray(cp); } if (said.Length == 0 || sure.Count != said.Length) continue;
                // two words that were read as one
                if (old.Length >= 7) { bool split = false; for (int i = 0; i + 1 < said.Length; i++) { string a = Core(said[i]), b = Core(said[i + 1]); if (a.Length > 2 && b.Length > 2 && (a + b).Equals(old, StringComparison.OrdinalIgnoreCase) && Real(a) && Real(b)) { w.Text = w.Text.Replace(old, old[..a.Length] + " " + old[a.Length..]); split = true; break; } } if (split) continue; }
                if (old.Length >= 8) { int i = Enumerable.Range(0, Math.Max(0, said.Length - 1)).FirstOrDefault(i => Core(said[i]).Length > 2 && Core(said[i + 1]).Length > 2 && sure[i] >= 72 && sure[i + 1] >= 72 && (Core(said[i]) + Core(said[i + 1])).All(char.IsLetter) && Distance((Core(said[i]) + Core(said[i + 1])).ToLowerInvariant(), old.ToLowerInvariant()) <= 1 && (Real(Core(said[i])) || Real(Core(said[i + 1]))), -1); if (i >= 0) { w.Text = w.Text.Replace(old, Core(said[i]) + " " + Core(said[i + 1])); continue; } }
                int at = Enumerable.Range(0, said.Length).MinBy(i => Distance(old.ToLowerInvariant(), Core(said[i]).ToLowerInvariant())); string seen = Core(said[at]); int off = Distance(old.ToLowerInvariant(), seen.ToLowerInvariant()); bool accent = off > 0 && Scan.Plain(old) == seen;
                // names look like misread words, so a word with a capital needs far better proof
                if (seen.Length < 4 || !seen.All(char.IsLetter) || off == 0 || off > (old.Length >= 8 ? 2 : 1) || sure[at] < (accent ? 40 : name ? 90 : 60) || name && !accent && w.Conf >= 90 || !Real(seen)) continue;
                w.Text = w.Text.Replace(old, old.All(char.IsUpper) ? seen.ToUpperInvariant() : small ? seen.ToLowerInvariant() : seen);
            }
        }
    }
    static readonly (string, string)[] Alike = [("i", "l"), ("l", "i"), ("c", "e"), ("e", "c"), ("rn", "m"), ("m", "rn"), ("o", "c"), ("c", "o"), ("a", "o"), ("o", "a"), ("h", "b"), ("b", "h"), ("u", "n"), ("n", "u"), ("t", "l"), ("l", "t"), ("f", "t"), ("cl", "d"), ("vv", "w"), ("é", "e"), ("ó", "o"), ("á", "a"), ("í", "i")];
    /// <summary>Every spelling with one other letter.</summary>
    static IEnumerable<string> Near(string s) { for (int i = 0; i < s.Length; i++) for (char c = 'a'; c <= 'z'; c++) if (c != s[i]) yield return s[..i] + c + s[(i + 1)..]; }
    static IEnumerable<string> Twins(string s) { foreach (var (a, b) in Alike) for (int i = s.IndexOf(a, StringComparison.Ordinal); i >= 0; i = s.IndexOf(a, i + 1, StringComparison.Ordinal)) yield return s[..i] + b + s[(i + a.Length)..]; for (int i = 1; i < s.Length - 1; i++) if ("bcdfglmnprst".Contains(s[i]) && s[i] != s[i - 1] && s[i] != s[i + 1]) yield return s[..i] + s[i] + s[i..]; }
    static string Core(string s) => s.Trim('.', ',', ';', ':', '!', '?', '(', ')', '[', ']', '"', '\'', '“', '”', '‘', '’', '-', '_', '*', '/');
    static int Distance(string a, string b)
    {
        var d = new int[b.Length + 1]; for (int j = 0; j <= b.Length; j++) d[j] = j; for (int i = 1; i <= a.Length; i++) { int was = d[0]; d[0] = i; for (int j = 1; j <= b.Length; j++) { int t = d[j]; d[j] = Math.Min(Math.Min(d[j] + 1, d[j - 1] + 1), was + (a[i - 1] == b[j - 1] ? 0 : 1)); was = t; } } return d[^1];
    }
}
