using System.Text.Json;
using Panda.Core;
namespace Panda.App;

public class HistoryItem { public DateTime When { get; set; } public string ToolId { get; set; } public List<string> Sources { get; set; } = []; public List<string> Outputs { get; set; } = []; }
public class Settings
{
    public List<string> Favourites { get; set; } = []; public Dictionary<string, int> Used { get; set; } = []; public List<string> Recent { get; set; } = [];
    public string[] Wheel { get; set; } = ["image-text", "jpg-word", "pdf-text"]; public double? X { get; set; } public double? Y { get; set; }
    public string Theme { get; set; } = "system"; public string OutputFolder { get; set; } public string PictureFolder { get; set; } public bool NoticeClicks { get; set; } = true; public bool Parked { get; set; } public string Reading { get; set; } = "auto"; public string From { get; set; } = "en"; public string To { get; set; } = "sw";
    public string Sort { get; set; } = "Alphabetical"; public string HotKey { get; set; } = "Ctrl+Alt+P"; public string ScreenKey { get; set; } = "Ctrl+Alt+T"; public Dictionary<string, string> Shortcuts { get; set; } = [];
    public bool HistoryOn { get; set; } = true; public List<HistoryItem> History { get; set; } = []; public double Size { get; set; } = 76; public int Dpi { get; set; } = 200; public bool ScanPdf { get; set; } public bool Welcomed { get; set; }

    static string File_ => Path.Combine(Paths.Data, "settings.json"); public static Settings Now = Load();
    static Settings Load() { try { if (File.Exists(File_)) return JsonSerializer.Deserialize<Settings>(File.ReadAllText(File_)).Fix(); } catch (Exception e) { Log.Write(e); } return new(); }
    Settings Fix() { Favourites ??= []; Used ??= []; Recent ??= []; Shortcuts ??= []; History ??= []; Reading ??= "auto"; if (Wheel is not { Length: 3 } || Wheel.Any(w => Tools.Get(w) == null)) Wheel = ["image-text", "jpg-word", "pdf-text"]; Size = Math.Clamp(Size, 52, 112); return this; }
    public void Save() { try { Directory.CreateDirectory(Paths.Data); var t = File_ + ".tmp"; File.WriteAllText(t, JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true })); File.Move(t, File_, true); } catch (Exception e) { Log.Write(e); } }
    public void MarkUsed(string id) { Used[id] = Used.GetValueOrDefault(id) + 1; Recent.Remove(id); Recent.Insert(0, id); if (Recent.Count > 12) Recent.RemoveAt(12); Save(); }
    public IEnumerable<string> MostUsed => Used.OrderByDescending(u => u.Value).Select(u => u.Key);
}
