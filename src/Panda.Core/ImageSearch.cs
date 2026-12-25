using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;
namespace Panda.Core;

public class OnlineImage { public string Title, Url, Thumb, Page, Creator, License, Source; public int Width, Height; public string SizeText => $"{Width} × {Height}"; }

/// <summary>Finds large, free-to-use pictures on Openverse and Wikimedia Commons. No account or key is needed.</summary>
public static class ImageSearch
{
    static readonly HttpClient Http = Make();
    static HttpClient Make() { var h = new HttpClient(new SocketsHttpHandler { AutomaticDecompression = DecompressionMethods.All, PooledConnectionLifetime = TimeSpan.FromMinutes(5) }) { Timeout = TimeSpan.FromSeconds(60) }; h.DefaultRequestHeaders.UserAgent.ParseAdd("ImageToTextPanda/1.2 (https://github.com/kitimpya/ImageToTextOnline)"); return h; }
    const int Large = 1600;
    /// <summary>Keeps adult pictures out of the results as far as titles allow.</summary>
    static readonly Regex Adult = new(@"\b(nud(e|es|ity|ist|ism)|naked|porn\w*|sex(y|ual)?|erotic\w*|genital\w*|penis\w*|vagina\w*|vulva\w*|topless|breasts?|nipples?|masturbat\w*|hentai|fetish|gore)\b", RegexOptions.IgnoreCase);

    public static async Task<List<OnlineImage>> Search(string query, int page, CancellationToken ct)
    {
        query = query.Trim(); if (query == "") return []; if (Adult.IsMatch(query)) throw new FriendlyException("This search is not available. Please try different words."); var jobs = new[] { Safe(Openverse(query, page, ct)), Safe(Commons(query, page, ct)) }; var r = await Task.WhenAll(jobs); ct.ThrowIfCancellationRequested();
        if (r.All(x => x.List == null)) { Log.Write(r[0].Error); throw new FriendlyException(r.Any(x => x.Error is HttpRequestException { StatusCode: HttpStatusCode.TooManyRequests }) ? "The picture library is busy. Please wait a minute and try again." : "Pictures could not be loaded. Check your internet connection and try again."); }
        // take turns between the two libraries so the best matches of both come first
        var all = new List<OnlineImage>(); var a = r[0].List ?? []; var b = r[1].List ?? []; for (int i = 0; i < Math.Max(a.Count, b.Count); i++) { if (i < a.Count) all.Add(a[i]); if (i < b.Count) all.Add(b[i]); }
        return [.. all.Where(x => !Adult.IsMatch(x.Title)).DistinctBy(x => x.Url)];
    }
    static async Task<(List<OnlineImage> List, Exception Error)> Safe(Task<List<OnlineImage>> t) { try { return (await t, null); } catch (Exception e) when (e is not OperationCanceledException || e is TaskCanceledException { InnerException: TimeoutException }) { return (null, e); } }
    static async Task<JsonDocument> Json(string url, CancellationToken ct) { using var r = await Http.GetAsync(url, ct); r.EnsureSuccessStatusCode(); return await JsonDocument.ParseAsync(await r.Content.ReadAsStreamAsync(ct), cancellationToken: ct); }

    static async Task<List<OnlineImage>> Openverse(string q, int page, CancellationToken ct) { using var d = await Json($"https://api.openverse.org/v1/images/?q={Uri.EscapeDataString(q)}&size=large&extension=jpg,jpeg,png,webp&mature=false&page_size=20&page={page}", ct); return ReadOpenverse(d.RootElement); }
    public static List<OnlineImage> ReadOpenverse(JsonElement root)
    {
        var l = new List<OnlineImage>(); if (!root.TryGetProperty("results", out var rs)) return l;
        foreach (var x in rs.EnumerateArray()) { var i = new OnlineImage { Title = Regex.Replace(S(x, "title") ?? "Picture", @"^File:|\.(jpe?g|png|webp)$", "", RegexOptions.IgnoreCase), Url = S(x, "url"), Thumb = S(x, "thumbnail"), Page = S(x, "foreign_landing_url"), Creator = S(x, "creator"), License = $"CC {S(x, "license")?.ToUpperInvariant()} {S(x, "license_version")}".Replace("CC CC0", "CC0").Replace("CC PDM", "Public domain").Trim(), Source = "Openverse", Width = N(x, "width"), Height = N(x, "height") }; if (Good(i)) l.Add(i); }
        return l;
    }
    static async Task<List<OnlineImage>> Commons(string q, int page, CancellationToken ct) { using var d = await Json($"https://commons.wikimedia.org/w/api.php?action=query&format=json&generator=search&gsrnamespace=6&gsrlimit=20&gsroffset={(page - 1) * 20}&gsrsearch={Uri.EscapeDataString($"filetype:bitmap filew:>{Large - 1} {q}")}&prop=imageinfo&iiprop=url%7Csize%7Cmime%7Cextmetadata&iiextmetadatafilter=LicenseShortName%7CArtist&iiurlwidth=330", ct); return ReadCommons(d.RootElement); }
    public static List<OnlineImage> ReadCommons(JsonElement root)
    {
        var l = new List<(int, OnlineImage)>(); if (!root.TryGetProperty("query", out var qy) || !qy.TryGetProperty("pages", out var ps)) return [];
        foreach (var p in ps.EnumerateObject().Select(p => p.Value))
        {
            if (!p.TryGetProperty("imageinfo", out var ii) || ii.GetArrayLength() == 0) continue; var x = ii[0]; if (S(x, "mime") is not ("image/jpeg" or "image/png" or "image/webp") || N(x, "size") > 40_000_000) continue; string M(string k) => x.TryGetProperty("extmetadata", out var m) && m.ValueKind == JsonValueKind.Object && m.TryGetProperty(k, out var v) ? WebUtility.HtmlDecode(Regex.Replace(S(v, "value") ?? "", "<[^>]+>", "")).Trim() : null;
            var i = new OnlineImage { Title = Path.GetFileNameWithoutExtension((S(p, "title") ?? "Picture").Replace("File:", "")), Url = S(x, "url"), Thumb = S(x, "thumburl"), Page = S(x, "descriptionurl"), Creator = M("Artist"), License = M("LicenseShortName"), Source = "Wikimedia Commons", Width = N(x, "width"), Height = N(x, "height") }; if (Good(i)) l.Add((N(p, "index"), i));
        }
        return [.. l.OrderBy(x => x.Item1).Select(x => x.Item2)];
    }
    static bool Good(OnlineImage i) => Web(i.Url) && Web(i.Thumb) && Math.Max(i.Width, i.Height) >= Large && Math.Min(i.Width, i.Height) >= 700;
    static bool Web(string u) => Uri.TryCreate(u, UriKind.Absolute, out var x) && x.Scheme is "https" or "http";
    static string S(JsonElement e, string k) => e.TryGetProperty(k, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;
    static int N(JsonElement e, string k) => e.TryGetProperty(k, out var v) && v.ValueKind == JsonValueKind.Number && v.TryGetInt32(out var n) ? n : 0;

    /// <summary>A small preview. When the library's own preview service fails, the original site is used.</summary>
    public static async Task<byte[]> Preview(OnlineImage i, CancellationToken ct)
    {
        var from = new List<string> { i.Thumb }; var m = Regex.Match(i.Url, @"^https?://upload\.wikimedia\.org/wikipedia/commons/(\w/\w\w)/([^/?]+)"); if (m.Success) from.Add($"https://upload.wikimedia.org/wikipedia/commons/thumb/{m.Groups[1].Value}/{m.Groups[2].Value}/330px-{m.Groups[2].Value}"); from.Add(i.Url);
        for (int k = 0; ; k++) try { return await Thumb(from[k], ct); } catch (Exception e) when (e is HttpRequestException or IOException && k + 1 < from.Count) { }
    }
    static async Task<byte[]> Thumb(string url, CancellationToken ct) { using var r = await Http.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, ct); r.EnsureSuccessStatusCode(); if (r.Content.Headers.ContentLength > 5_000_000) throw new IOException("Too large"); return await r.Content.ReadAsByteArrayAsync(ct); }

    /// <summary>Used by the Download Image tool: saves the chosen picture, or the best match for the typed words.</summary>
    public static void Run(ConvertJob j, ConvertResult r)
    {
        var i = j.Extra as OnlineImage; if (i == null) { j.Report(.1, "Searching…"); i = Search(j.Text ?? "", 1, j.Cancel).GetAwaiter().GetResult().FirstOrDefault() ?? throw new FriendlyException("No large pictures were found. Try different words."); }
        var name = Regex.Replace(Regex.Replace(i.Title, @"[<>:""/\\|?*\x00-\x1F]", " "), @"\s+", " ").Trim(' ', '.'); if (name.Length > 80) name = name[..80].Trim(); if (name == "") name = "Picture"; j.Options["name"] = name;
        j.OutputFolder ??= Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads"); var tmp = Path.Combine(Paths.Temp(), "picture");
        try
        {
            bool web = i.Source == "web"; if (web) { Directory.CreateDirectory(Path.GetDirectoryName(tmp)); File.WriteAllBytes(tmp, WebPicture.Get(i.Url, i.Page, j.Cancel, n => j.Report(Math.Min(.95, .15 + n / 8e6), $"Downloading… {n / 1048576.0:0.0} MB")).GetAwaiter().GetResult()); } else Translator.Fetch(Http, i.Url, tmp, n => j.Report(Math.Min(.95, .15 + n / 8e6), $"Downloading… {n / 1048576.0:0.0} MB"), j.Cancel).GetAwaiter().GetResult();
            // check that it really is a picture, and name it by what it is
            string ext; try { var info = new ImageMagick.MagickImageInfo(tmp); ext = info.Format.ToString().ToLowerInvariant() switch { "jpeg" or "jpg" => ".jpg", "png" => ".png", "webp" => ".webp", "gif" or "gif87" when web => ".gif", "avif" when web => ".avif", "svg" or "msvg" or "rsvg" when web => ".svg", "bmp" or "bmp3" when web => ".bmp", "tiff" or "tif" when web => ".tif", "ico" when web => ".ico", _ => throw new FriendlyException("This picture is not available any more. Please choose another one.") }; i.Width = (int)info.Width; i.Height = (int)info.Height; }
            catch (ImageMagick.MagickException) { throw new FriendlyException("This picture is not available any more. Please choose another one."); }
            var o = Paths.Output(j, null, ext); File.Move(tmp, o); r.Files.Add(o); Tools.Note(r, web ? $"{i.SizeText} pixels{(i.Page == null ? "" : ", from " + new Uri(i.Page).Host.Replace("www.", ""))}. Pictures online usually belong to someone, so ask before you publish it." : $"{i.SizeText} pixels. Free to use under {(string.IsNullOrEmpty(i.License) ? "an open licence" : i.License)}{(string.IsNullOrEmpty(i.Creator) ? "" : $", by {(i.Creator.Length > 60 ? i.Creator[..60] + "…" : i.Creator)}")}. Give credit if the licence asks for it."); r.Link = i.Page;
        }
        finally { try { Directory.Delete(Path.GetDirectoryName(tmp), true); } catch { } }
    }
}
