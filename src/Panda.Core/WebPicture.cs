using System.Net;
using System.Text.RegularExpressions;
namespace Panda.Core;

/// <summary>Works out the full address of a picture on a web page from what the browser tells about it.</summary>
public static class WebPicture
{
    const string Agent = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/140.0 Safari/537.36 ImageToTextPanda";
    public static readonly HttpClient Http = Make(); static HttpClient Make() { var h = new HttpClient(new SocketsHttpHandler { AutomaticDecompression = DecompressionMethods.All, PooledConnectionLifetime = TimeSpan.FromMinutes(5) }) { Timeout = TimeSpan.FromSeconds(60) }; h.DefaultRequestHeaders.UserAgent.ParseAdd(Agent); return h; }
    static bool Ok(string u) => Uri.TryCreate(u, UriKind.Absolute, out var x) && x.Scheme is "http" or "https";

    /// <summary>Picture searches such as Google, Bing and Yahoo carry the full picture's address inside their links. Plain links to picture files count too.</summary>
    public static string FromLink(string link)
    {
        if (string.IsNullOrWhiteSpace(link)) return null; link = link.Trim(); if (link.StartsWith("data:image/", StringComparison.OrdinalIgnoreCase)) return link; if (!Ok(link)) return null;
        var m = Regex.Match(link, @"[?&#](?:imgurl|mediaurl|img_url|image_url|iu)=([^&#]+)", RegexOptions.IgnoreCase); if (m.Success) { var u = Uri.UnescapeDataString(m.Groups[1].Value); if (!u.Contains("://")) u = "https://" + u; if (Ok(u)) return u; }
        return Regex.IsMatch(new Uri(link).AbsolutePath, @"\.(jpe?g|png|webp|gif|avif|bmp|tiff?|svg)$", RegexOptions.IgnoreCase) && !Regex.IsMatch(link, @"/(wiki|File:)[^?]*File:", RegexOptions.IgnoreCase) ? link : null;
    }
    /// <summary>What browsers put on the clipboard, or hand over while dragging: a piece of the page with the picture in it.</summary>
    public static (string Url, string Page, string Alt) FromHtml(string html)
    {
        if (string.IsNullOrEmpty(html)) return default; string page = Regex.Match(html, @"^SourceURL:(\S+)", RegexOptions.Multiline).Groups[1].Value; var tag = Regex.Match(html, @"<img\b[^>]*>", RegexOptions.IgnoreCase | RegexOptions.Singleline).Value; if (tag == "") return default; var u = Full(Attr(tag, "src"), page); return u == null ? default : (u, Ok(page) ? page : null, Attr(tag, "alt"));
    }
    static string Attr(string tag, string name) { var m = Regex.Match(tag, $@"(?<![\w-]){name}\s*=\s*(?:""([^""]*)""|'([^']*)'|([^\s>]+))", RegexOptions.IgnoreCase); return m.Success ? WebUtility.HtmlDecode(m.Groups[1].Success ? m.Groups[1].Value : m.Groups[2].Success ? m.Groups[2].Value : m.Groups[3].Value).Trim() : null; }
    static string Full(string u, string page) { if (string.IsNullOrWhiteSpace(u)) return null; if (u.StartsWith("data:image/", StringComparison.OrdinalIgnoreCase)) return u; if (Ok(u)) return u; return Ok(page) && Uri.TryCreate(new Uri(page), u, out var x) && x.Scheme is "http" or "https" ? x.AbsoluteUri : null; }
    static string Same(string s) => Regex.Replace((s ?? "").ToLowerInvariant(), @"[^\p{L}\p{N}]+", " ").Trim();

    /// <summary>Reads the page and picks the picture whose description matches the one clicked, in its largest size. Null when it is not certain.</summary>
    public static string InPage(string html, string page, string alt, double w, double h)
    {
        var b = Regex.Match(html, @"<base\b[^>]*>", RegexOptions.IgnoreCase).Value; if (b != "" && Full(Attr(b, "href"), page) is { } bu) page = bu; html = Regex.Replace(html, @"<!--.*?-->|<script\b.*?</script>", "", RegexOptions.Singleline | RegexOptions.IgnoreCase); var want = Same(alt); var hits = new List<(string Url, bool Size)>();
        if (want != "") foreach (Match m in Regex.Matches(html, @"<img\b[^>]*>", RegexOptions.IgnoreCase | RegexOptions.Singleline))
            {
                var t = m.Value; var src = Best(t, page); if (src == null) continue; var name = src.StartsWith("data:") ? "" : Same(Path.GetFileNameWithoutExtension(Uri.UnescapeDataString(new Uri(src).AbsolutePath))); if (Same(Attr(t, "alt")) != want && Same(Attr(t, "title")) != want && name != want && Same(Path.GetFileName(new Uri(src.StartsWith("data:") ? "http://x/" : src).AbsolutePath)) != want) continue;
                double.TryParse(Attr(t, "width"), out var iw); double.TryParse(Attr(t, "height"), out var ih); hits.Add((src, iw > 0 && ih > 0 && h > 0 && Math.Abs(iw / ih - w / h) < .06 * w / h));
            }
        var all = hits.DistinctBy(x => x.Url).ToList(); if (all.Count == 1) return all[0].Url; if (all.Count(x => x.Size) == 1) return all.First(x => x.Size).Url; if (all.Count > 1) return null;
        // the page's own main picture, but only when a big one was clicked and nothing says it is another one
        if (w * h < 90_000) return null; foreach (Match m in Regex.Matches(html, @"<meta\b[^>]*>", RegexOptions.IgnoreCase)) if ((Attr(m.Value, "property") ?? Attr(m.Value, "name"))?.ToLowerInvariant() is "og:image" or "og:image:secure_url" or "twitter:image" && Full(Attr(m.Value, "content"), page) is { } u) return u; return null;
    }
    /// <summary>The largest version a picture tag offers.</summary>
    static string Best(string tag, string page)
    {
        string best = null; double top = 0; foreach (var a in new[] { "srcset", "data-srcset" }) foreach (Match m in Regex.Matches(Attr(tag, a) ?? "", @"(\S+?)\s+([\d.]+)([wx])(?:,|\s*$)")) if (double.TryParse(m.Groups[2].Value, System.Globalization.CultureInfo.InvariantCulture, out var n) && n > top && Full(m.Groups[1].Value, page) is { } u) { top = n; best = u; }
        if (best != null) return best; foreach (var a in new[] { "data-original", "data-lazy-src", "data-src", "src" }) if (Full(Attr(tag, a), page) is { } u && !(u.StartsWith("data:") && a == "src" && u.Length < 400)) return u; return null;
    }
    public static async Task<string> Find(string page, string alt, double w, double h, CancellationToken ct)
    {
        if (!Ok(page)) return null; if (FromLink(page) is { } self) return self; using var r = await Http.GetAsync(page, HttpCompletionOption.ResponseHeadersRead, ct); if (r.Content.Headers.ContentType?.MediaType is { } t && t.StartsWith("image/")) return page; if (!r.IsSuccessStatusCode || r.Content.Headers.ContentLength > 12_000_000) return null; return InPage(await r.Content.ReadAsStringAsync(ct), r.RequestMessage.RequestUri.AbsoluteUri, alt, w, h);
    }
    public static OnlineImage Make(string url, string page, string alt)
    {
        var name = alt; if (string.IsNullOrWhiteSpace(name) || name.Length > 120) name = url.StartsWith("data:") ? "Picture" : Uri.UnescapeDataString(Path.GetFileNameWithoutExtension(new Uri(url).AbsolutePath)); if (string.IsNullOrWhiteSpace(name)) name = "Picture"; return new() { Title = name.Trim(), Url = url, Thumb = url, Page = Ok(page) ? page : null, Source = "web" };
    }
    /// <summary>The picture itself, asked for the way the browser does.</summary>
    public static async Task<byte[]> Get(string url, string page, CancellationToken ct, Action<long> progress = null)
    {
        if (url.StartsWith("data:", StringComparison.OrdinalIgnoreCase)) { int c = url.IndexOf(','); if (c < 0) throw new IOException("Not a picture"); return url[..c].Contains("base64") ? Convert.FromBase64String(Uri.UnescapeDataString(url[(c + 1)..])) : System.Text.Encoding.UTF8.GetBytes(Uri.UnescapeDataString(url[(c + 1)..])); }
        if (!Ok(url)) throw new IOException("Not a web address"); using var q = new HttpRequestMessage(HttpMethod.Get, url); q.Headers.Accept.ParseAdd("image/avif,image/webp,image/*,*/*;q=0.8"); if (Ok(page)) q.Headers.Referrer = new Uri(page); using var r = await Http.SendAsync(q, HttpCompletionOption.ResponseHeadersRead, ct); r.EnsureSuccessStatusCode(); if (r.Content.Headers.ContentLength > 80_000_000) throw new IOException("Too large");
        using var s = await r.Content.ReadAsStreamAsync(ct); var m = new MemoryStream(); var b = new byte[81920]; int n; while ((n = await s.ReadAsync(b, ct)) > 0) { m.Write(b, 0, n); if (m.Length > 80_000_000) throw new IOException("Too large"); progress?.Invoke(m.Length); } return m.ToArray();
    }
}
