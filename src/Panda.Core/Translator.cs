using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.ML.OnnxRuntime;
using Microsoft.ML.OnnxRuntime.Tensors;
namespace Panda.Core;

/// <summary>Offline translation with OPUS-MT models. A language is downloaded once, then works without internet.</summary>
public class Translator : IDisposable
{
    // Code, name, English-to-X model, X-to-English model, target tag
    public static readonly (string Code, string Name, string To, string From, string Tag)[] Languages =
    [
        ("en", "English", null, null, null), ("sw", "Swahili", "opus-mt-en-sw", null, null), ("fr", "French", "opus-mt-en-fr", "opus-mt-fr-en", null),
        ("es", "Spanish", "opus-mt-en-es", "opus-mt-es-en", null), ("de", "German", "opus-mt-en-de", "opus-mt-de-en", null), ("it", "Italian", "opus-mt-en-it", "opus-mt-it-en", null),
        ("nl", "Dutch", "opus-mt-en-nl", "opus-mt-nl-en", null), ("ru", "Russian", "opus-mt-en-ru", "opus-mt-ru-en", null), ("ar", "Arabic", "opus-mt-en-ar", "opus-mt-ar-en", null),
        ("hi", "Hindi", "opus-mt-en-hi", "opus-mt-hi-en", null), ("zh", "Chinese", "opus-mt-en-zh", "opus-mt-zh-en", ">>cmn_Hans<<"),
    ];
    /// <summary>Swahili to English is left out: the free model for it gave wrong answers in testing.</summary>
    public static bool CanRead(string code) => code == "en" || Languages.First(l => l.Code == code).From != null;
    public static string Name(string code) => Languages.First(l => l.Code == code).Name;
    static string Root => Path.Combine(Paths.Data, "translate");
    // Swahili comes from a different publisher, so it is pinned to the exact version that was tested
    static string Address(string m, string f) => m == "opus-mt-en-sw" ? $"https://huggingface.co/client-onnx-hub/opus-mt-en-sw/resolve/952932d13c0d510194b20535728033798aea50bc/{f.Replace("decoder_model_q", "decoder_model_merged_q")}" : $"https://huggingface.co/Xenova/{m}/resolve/main/{f}";
    static readonly string[] Need = ["config.json", "tokenizer.json", "onnx/encoder_model_quantized.onnx", "onnx/decoder_model_quantized.onnx"];
    static bool Has(string m) => m == null || Need.All(f => File.Exists(Path.Combine(Root, m, Path.GetFileName(f))));
    static IEnumerable<(string Model, string Tag)> Steps(string from, string to)
    {
        if (from == to) yield break;
        if (from != "en") yield return (Languages.First(l => l.Code == from).From, null);
        if (to != "en") { var t = Languages.First(l => l.Code == to); yield return (t.To, t.Tag); }
    }
    public static bool Ready(string from, string to) => Steps(from, to).All(s => Has(s.Model));
    public static int DownloadMb(string from, string to) => Steps(from, to).Count(s => !Has(s.Model)) * 115;

    public static async Task Download(string from, string to, IProgress<(double, string)> p, CancellationToken ct)
    {
        using var http = new HttpClient { Timeout = Timeout.InfiniteTimeSpan }; var todo = Steps(from, to).Where(s => !Has(s.Model)).Select(s => s.Model).ToList(); int k = 0;
        foreach (var m in todo)
        {
            Directory.CreateDirectory(Path.Combine(Root, m)); long done = 0;
            foreach (var f in Need)
            {
                var dst = Path.Combine(Root, m, Path.GetFileName(f)); if (File.Exists(dst)) { done += new FileInfo(dst).Length; continue; }
                long d0 = done; await Fetch(http, Address(m, f), dst, n => p?.Report(((k + Math.Min(1, (d0 + n) / 115e6)) / todo.Count, "Downloading the language (one time only)…")), ct); done += new FileInfo(dst).Length;
            }
            k++;
        }
    }
    public static async Task Fetch(HttpClient http, string url, string dst, Action<long> prog, CancellationToken ct)
    {
        try
        {
            using var r = await http.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, ct); r.EnsureSuccessStatusCode(); long len = r.Content.Headers.ContentLength ?? -1, n = 0; var tmp = dst + ".part";
            await using (var o = File.Create(tmp)) { await using var i = await r.Content.ReadAsStreamAsync(ct); var buf = new byte[1 << 17]; int c; while ((c = await i.ReadAsync(buf, ct)) > 0) { await o.WriteAsync(buf.AsMemory(0, c), ct); n += c; prog?.Invoke(n); } }
            if (len > 0 && n != len) throw new IOException("Incomplete download"); File.Move(tmp, dst, true);
        }
        catch (Exception e) when (e is HttpRequestException or IOException) { Log.Write(e); throw new FriendlyException("The download did not finish. Check your internet connection and try again."); }
    }

    readonly InferenceSession enc, dec; readonly Dictionary<string, (int Id, double Score)> vocab = []; readonly string[] pieces; readonly int eos, pad, unk, maxPiece;
    Translator(string model)
    {
        var d = Path.Combine(Root, model); using var o = new SessionOptions { GraphOptimizationLevel = GraphOptimizationLevel.ORT_ENABLE_ALL, EnableCpuMemArena = false, EnableMemoryPattern = false, IntraOpNumThreads = Math.Clamp(Environment.ProcessorCount / 2, 2, 8) };
        enc = new(Path.Combine(d, "encoder_model_quantized.onnx"), o); dec = new(Path.Combine(d, "decoder_model_quantized.onnx"), o);
        using var j = JsonDocument.Parse(File.ReadAllText(Path.Combine(d, "tokenizer.json"))); var v = j.RootElement.GetProperty("model").GetProperty("vocab"); pieces = new string[v.GetArrayLength()]; int i = 0;
        foreach (var e in v.EnumerateArray()) { pieces[i] = e[0].GetString(); vocab[pieces[i]] = (i, e[1].GetDouble()); i++; }
        using var c = JsonDocument.Parse(File.ReadAllText(Path.Combine(d, "config.json"))); eos = c.RootElement.GetProperty("eos_token_id").GetInt32(); pad = c.RootElement.GetProperty("pad_token_id").GetInt32(); unk = vocab.TryGetValue("<unk>", out var u) ? u.Id : 1; maxPiece = 24;
    }
    static Translator last; static string lastModel; static readonly object Gate = new();
    /// <summary>Keeps the last language in memory so the next picture is quick.</summary>
    static Translator Load(string m) { lock (Gate) { if (lastModel == m) return last; last?.Dispose(); lastModel = null; last = new Translator(m); lastModel = m; return last; } }
    public static void Release() { lock (Gate) { last?.Dispose(); last = null; lastModel = null; } }
    public void Dispose() { enc.Dispose(); dec.Dispose(); }

    /// <summary>SentencePiece unigram: the most likely split of the text into known pieces.</summary>
    List<long> Encode(string text)
    {
        var s = "▁" + Regex.Replace(text.Normalize(NormalizationForm.FormKC).Trim(), @"\s+", "▁"); int n = s.Length; var best = new double[n + 1]; var from = new int[n + 1]; Array.Fill(best, double.NegativeInfinity); best[0] = 0;
        for (int i = 0; i < n; i++)
        {
            if (double.IsNegativeInfinity(best[i])) continue; bool one = false;
            for (int l = 1; l <= maxPiece && i + l <= n; l++) if (vocab.TryGetValue(s.Substring(i, l), out var p) && p.Id != unk) { if (l == 1) one = true; if (best[i] + p.Score > best[i + l]) { best[i + l] = best[i] + p.Score; from[i + l] = i; } }
            if (!one && best[i] - 30 > best[i + 1]) { best[i + 1] = best[i] - 30; from[i + 1] = i; }
        }
        var r = new List<long>(); for (int e = n; e > 0; e = from[e]) r.Insert(0, vocab.TryGetValue(s[from[e]..e], out var p) ? p.Id : unk); return r;
    }

    string One(string text, string tag, CancellationToken ct)
    {
        var ids = Encode(text); if (tag != null && vocab.TryGetValue(tag, out var tg)) ids.Insert(0, tg.Id); if (ids.Count > 400) ids = ids.GetRange(0, 400); ids.Add(eos); int n = ids.Count;
        var inp = new DenseTensor<long>(ids.ToArray(), [1, n]); var mask = new DenseTensor<long>(Enumerable.Repeat(1L, n).ToArray(), [1, n]);
        using var eo = enc.Run([NamedOnnxValue.CreateFromTensor("input_ids", inp), NamedOnnxValue.CreateFromTensor("attention_mask", mask)]); var hid = eo[0].AsTensor<float>().ToDenseTensor();
        // some decoders also expect an (empty) memory of earlier words
        var extra = dec.InputMetadata.Where(m => m.Key.StartsWith("past_key_values")).Select(m => NamedOnnxValue.CreateFromTensor(m.Key, new DenseTensor<float>(new float[0], [1, m.Value.Dimensions[1], 0, m.Value.Dimensions[3]]))).ToList();
        if (dec.InputMetadata.ContainsKey("use_cache_branch")) extra.Add(NamedOnnxValue.CreateFromTensor("use_cache_branch", new DenseTensor<bool>(new[] { false }, [1])));
        var o = new List<long> { pad }; int max = Math.Min(400, n * 2 + 20);
        while (o.Count < max)
        {
            ct.ThrowIfCancellationRequested(); using var dr = dec.Run([.. extra, NamedOnnxValue.CreateFromTensor("encoder_attention_mask", mask), NamedOnnxValue.CreateFromTensor("input_ids", new DenseTensor<long>(o.ToArray(), [1, o.Count])), NamedOnnxValue.CreateFromTensor("encoder_hidden_states", hid)], ["logits"]);
            var lg = (DenseTensor<float>)dr[0].AsTensor<float>(); int V = lg.Dimensions[2]; var row = lg.Buffer.Span.Slice((o.Count - 1) * V, V).ToArray(); row[pad] = float.MinValue;
            // stop endless repetition of the same three words
            for (int i = 1; i + 3 < o.Count + 1 && o.Count >= 3; i++) if (i + 2 < o.Count && o[i] == o[^2] && o[i + 1] == o[^1]) row[o[i + 2]] = float.MinValue;
            int bi = 0; for (int i = 1; i < V; i++) if (row[i] > row[bi]) bi = i; if (bi == eos) break; o.Add(bi);
        }
        return string.Concat(o.Skip(1).Where(i => i < pieces.Length && !pieces[i].StartsWith(">>") && i != unk).Select(i => pieces[i])).Replace('▁', ' ').Trim();
    }

    public static List<string> Translate(List<string> paras, string from, string to, ConvertJob job)
    {
        foreach (var (m, tag) in Steps(from, to))
        {
            if (m == null) throw new FriendlyException($"Translating from {Name(from)} is not available yet.");
            if (!Has(m)) throw new FriendlyException($"{Name(from)} to {Name(to)} has not been downloaded yet.");
            var t = Load(m); var next = new List<string>();
            for (int i = 0; i < paras.Count; i++)
            {
                job.Report(0.35 + 0.6 * i / paras.Count, "Translating…");
                var parts = Regex.Split(paras[i], @"(?<=[.!?؟।])\s+|(?<=[。！？])|\n|\t").Where(x => !string.IsNullOrWhiteSpace(x));
                next.Add(string.Join(" ", parts.Select(x => x.Any(char.IsLetter) ? t.One(x, tag, job.Cancel) : x)));
            }
            paras = next;
        }
        return paras;
    }
}
