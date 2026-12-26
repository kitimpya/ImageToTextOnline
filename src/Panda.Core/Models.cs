namespace Panda.Core;

public class FriendlyException(string message) : Exception(message);
public class PasswordNeededException(string file) : Exception("This PDF is protected by a password.") { public string File => file; }

public class ConvertJob
{
    public ToolDef Tool;
    public List<string> Files = [];
    /// <summary>Typed text, link or QR content when the tool does not start from a file.</summary>
    public string Text;
    public Dictionary<string, string> Options = [];
    public string OutputFolder;              // null = beside the original
    public string OcrLanguages = "auto";
    /// <summary>Skips the second reader, for text that is wanted at once.</summary>
    public bool Quick;
    public string Password;
    public object Extra;                     // a picture chosen in Download Image, signatures, or a part of the screen
    public IProgress<(double Fraction, string Message)> Progress;
    public CancellationToken Cancel;
    public void Report(double f, string m) { Cancel.ThrowIfCancellationRequested(); Progress?.Report((Math.Clamp(f, 0, 1), m)); }
    public ConvertJob For(IProgress<(double, string)> p) { var c = (ConvertJob)MemberwiseClone(); c.Progress = p; c.Options = new(Options); return c; }
    public string Opt(string key, string fallback = "") => Options.TryGetValue(key, out var v) && !string.IsNullOrEmpty(v) ? v : fallback;
}

public class ConvertResult
{
    public List<string> Files = [];
    public string Link;                      // web page with the details
    public string Text;                      // shown in the editable preview
    public List<string> Notes = [];
    public List<(string File, string Reason)> Failed = [];
}

public enum InputKind { Files, FilesOrText, FilesOrUrl, QrForm, OnlineSearch, Screen }

public class ToolDef
{
    public string Id, Name, Description, Icon, Color;
    public string[] Categories = [], Keywords = [], Extensions = [];
    public InputKind Input = InputKind.Files;
    /// <summary>True for tools that never look at the selected files.</summary>
    public bool NoFiles => Input is InputKind.QrForm or InputKind.OnlineSearch or InputKind.Screen;
    public int MinFiles = 1;
    /// <summary>True when all selected files go into one output, such as Merge PDF.</summary>
    public bool Combine;
    /// <summary>True for tools that drive one outside program, such as Word.</summary>
    public bool OneAtATime;
    public Action<ConvertJob, string, ConvertResult> PerFile;
    public Action<ConvertJob, ConvertResult> All;
    public bool Accepts(string path) => Extensions.Contains(Path.GetExtension(path).ToLowerInvariant());
    public bool Compatible(IReadOnlyCollection<string> files) => files.Count >= MinFiles && files.All(Accepts);
    public string FormatsText => Extensions.Length == 0 ? "Typed text" : string.Join(", ", Extensions.Select(e => e.TrimStart('.').ToUpperInvariant()));
}

public static class Runner
{
    /// <summary>The single entry point used by the circle, panel, shortcuts and Explorer menu.</summary>
    public static Task<ConvertResult> RunAsync(ConvertJob job) => Task.Run(() =>
    {
        var t = job.Tool; var r = new ConvertResult();
        if (job.Files.Count > 0)
        {
            var bad = job.Files.FirstOrDefault(f => !t.Accepts(f));
            if (bad != null) throw new FriendlyException($"{t.Name} works with {t.FormatsText} files. \"{Path.GetFileName(bad)}\" is a different type.");
            var missing = job.Files.FirstOrDefault(f => !File.Exists(f));
            if (missing != null) throw new FriendlyException($"\"{Path.GetFileName(missing)}\" could not be found. It may have been moved or deleted.");
            if (job.Files.Count < t.MinFiles) throw new FriendlyException($"{t.Name} needs at least {t.MinFiles} files.");
        }
        Paths.NewRun();
        if (t.All != null) t.All(job, r);
        else
        {
            if (job.Files.Count == 0) throw new FriendlyException("Please choose a file first.");
            var outer = job.Progress; int n = job.Files.Count, done = 0; var parts = new ConvertResult[n]; var share = new double[n];
            // several files run side by side, but each keeps its place in the results
            int lanes = n == 1 || t.OneAtATime ? 1 : Math.Clamp(Environment.ProcessorCount / 2, 1, 4);
            void One(int k)
            {
                var f = job.Files[k]; var res = parts[k] = new ConvertResult(); var mine = job.For(new Relay(p => { share[k] = p.Item1; outer?.Report((share.Sum() / n, n > 1 ? $"{done} of {n} done: {Path.GetFileName(f)}" : p.Item2)); }));
                try { t.PerFile(mine, f, res); }
                catch (OperationCanceledException) { throw; }
                catch (PasswordNeededException) when (n == 1) { throw; }
                catch (Exception e) when (n > 1) { res.Failed.Add((Path.GetFileName(f), Explain(e))); Log.Write(e); }
                share[k] = 1; Interlocked.Increment(ref done);
            }
            if (lanes == 1) for (int k = 0; k < n; k++) { job.Cancel.ThrowIfCancellationRequested(); One(k); }
            else try { Parallel.For(0, n, new ParallelOptions { MaxDegreeOfParallelism = lanes, CancellationToken = job.Cancel }, One); } catch (AggregateException e) { throw e.InnerExceptions.OfType<OperationCanceledException>().FirstOrDefault() ?? e.InnerExceptions[0]; }
            for (int k = 0; k < n; k++)
            {
                var x = parts[k]; r.Files.AddRange(x.Files); r.Failed.AddRange(x.Failed); foreach (var m in x.Notes) if (!r.Notes.Contains(m)) r.Notes.Add(m);
                if (x.Text != null) r.Text = r.Text == null ? n > 1 && x.Files.Count > 0 ? $"———  {Path.GetFileName(job.Files[k])}  ———\n\n{x.Text}" : x.Text : r.Text + (x.Files.Count > 0 ? $"\n\n———  {Path.GetFileName(job.Files[k])}  ———\n\n" : "\n") + x.Text;
            }
            if (r.Files.Count == 0 && r.Text == null) throw new FriendlyException(r.Failed.Count > 0 ? r.Failed[0].Reason : "Nothing was created.");
        }
        r.Files.RemoveAll(f => !File.Exists(f));
        if (r.Files.Count == 0 && r.Text == null) throw new FriendlyException("The converted file could not be created.");
        return r;
    }, job.Cancel);

    class Relay(Action<(double, string)> a) : IProgress<(double, string)> { public void Report((double, string) v) => a(v); }

    public static string Explain(Exception e) => e switch
    {
        FriendlyException or PasswordNeededException => e.Message,
        UnauthorizedAccessException => "Windows did not allow access to this file or folder.",
        IOException => "The file is open in another program or could not be read. Close it and try again.",
        DllNotFoundException or TypeInitializationException => "Part of the app is missing. Please reinstall ImageToText Panda.",
        _ => "This file could not be converted. It may be damaged or use an unusual format."
    };
}

public static class Paths
{
    public static string Data = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ImageToTextPanda");
    public static string Bundled = AppContext.BaseDirectory;

    /// <summary>A free file name beside the original. Never overwrites anything.</summary>
    public static string Output(ConvertJob job, string source, string ext, string suffix = "")
    {
        var name = source == null ? job.Opt("name", job.Tool.Name) : Path.GetFileNameWithoutExtension(source);
        string dir = job.OutputFolder ?? (source == null ? null : Path.GetDirectoryName(Path.GetFullPath(source)));
        if (dir == null || !Writable(dir))
        {
            dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "Panda Converter");
            Directory.CreateDirectory(dir);
        }
        return Free(Path.Combine(dir, name + suffix + ext));
    }
    static readonly HashSet<string> Promised = new(StringComparer.OrdinalIgnoreCase);
    /// <summary>Finds an unused name. Names already given to another running file are skipped too.</summary>
    public static string Free(string path)
    {
        lock (Promised) { var p = Next(path); Promised.Add(p); if (Promised.Count > 5000) Promised.Clear(); return p; }
    }
    public static void NewRun() { lock (Promised) Promised.Clear(); }
    static string Next(string path)
    {
        var dir = Path.GetDirectoryName(path); var stem = Path.GetFileNameWithoutExtension(path); var ext = Path.GetExtension(path);
        for (int i = 1; File.Exists(path) || Promised.Contains(path); i++) path = Path.Combine(dir, $"{stem} ({i}){ext}");
        return path;
    }
    static bool Writable(string dir)
    {
        try { Directory.CreateDirectory(dir); var p = Path.Combine(dir, ".panda-" + Guid.NewGuid().ToString("N")); using (File.Create(p, 1, FileOptions.DeleteOnClose)) { } return true; }
        catch { return false; }
    }
    public static string Temp() { var d = Path.Combine(Path.GetTempPath(), "panda-" + Guid.NewGuid().ToString("N")); Directory.CreateDirectory(d); return d; }
}

public static class Log
{
    static readonly object Gate = new();
    public static void Write(Exception e) => Write(e.GetType().Name + ": " + e.Message + "\n" + e.StackTrace);
    public static void Write(string s)
    {
        try
        {
            lock (Gate)
            {
                Directory.CreateDirectory(Paths.Data); var p = Path.Combine(Paths.Data, "log.txt");
                if (File.Exists(p) && new FileInfo(p).Length > 1_000_000) File.Delete(p);
                File.AppendAllText(p, $"{DateTime.Now:s} {s}\n");
            }
        }
        catch { }
    }
}
