using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Microsoft.Win32;
using Panda.Core;
using Path = System.IO.Path;
namespace Panda.App;

/// <summary>A simple question window. ShowDialog returns true when the main button is used.</summary>
public class Ask : Floating
{
    public Ask(string title, UIElement body, string ok, Func<bool> accept, double width = 400, UIElement extra = null) : base(width, title)
    {
        SizeToContent = SizeToContent.Height; void Go() { if (accept == null || accept()) DialogResult = true; } var row = Ui.Row(Ui.Pill(ok, Go, true), Ui.Pill("Cancel", () => DialogResult = false)); row.HorizontalAlignment = HorizontalAlignment.Right; row.Margin = new(0, 8, -7, -7);
        Panel.Child = Ui.Col(Header(title, () => DialogResult = false), new Border { Padding = new(18, 14, 18, 16), Child = Ui.Col(body, extra, row) }); PreviewKeyDown += (_, e) => { if (e.Key == Key.Escape) { e.Handled = true; DialogResult = false; } else if (e.Key == Key.Enter && (e.OriginalSource is not TextBox { AcceptsReturn: true } || Keyboard.Modifiers == ModifierKeys.Control) && e.OriginalSource is not Button) { e.Handled = true; Go(); } };
        Loaded += (_, _) => { Centre(); Appear(); MoveFocus(new TraversalRequest(FocusNavigationDirection.First)); First?.Focus(); Activate(); };
    }
    public UIElement First;
    void Centre() { var (cx, cy) = PandaWindow.Me.Centre; var (w, k) = Native.Monitor(cx, cy); MaxHeight = (w.Bottom - w.Top) / k; UpdateLayout(); Native.MoveTo(this, (w.Left + w.Right - ActualWidth * k) / 2, (w.Top + w.Bottom - ActualHeight * k) / 2); }
}

public class Sheet : Floating
{
    public Sheet(string title, UIElement body, double width, double height) : base(width, title) { var d = new DockPanel(); var h = Header(title, () => Dismiss(), new Image { Source = Ui.PandaPic, Width = 26, Height = 26 }); DockPanel.SetDock(h, Dock.Top); d.Children.Add(h); d.Children.Add(new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Padding = new(18, 12, 14, 14), Margin = new(0, 0, 4, 12), Content = body, Focusable = false }); Panel.Child = d; PreviewKeyDown += (_, e) => { if (e.Key == Key.Escape) { e.Handled = true; Dismiss(); } }; Beside(Settings.Now.Size / 2 + 8, height); Activate(); }
}

public static class Dialogs
{
    public static string Ask(string title, string label, string value) { var t = Ui.Field(value); var a = new Ask(title, Ui.Labeled(label, Ui.Frame(t)), "OK", null) { First = t }; t.SelectAll(); return a.ShowDialog() == true ? t.Text : null; }
    public static string Password(string file, bool wrong)
    {
        var p = new PasswordBox { BorderThickness = new(0), Background = System.Windows.Media.Brushes.Transparent, FontSize = 13.5 }; p.SetResourceReference(Control.ForegroundProperty, "Text"); var a = new Ask("Password needed", Ui.Col(Ui.Text(wrong ? "That password did not work. Please try again." : $"{file} is protected by a password.", 13, wrong ? "#D97706" : "Sub", false, true).At(0, 0, 0, 10), Ui.Frame(p)), "Continue", () => p.Password != "") { First = p }; return a.ShowDialog() == true ? p.Password : null;
    }

    /// <summary>Typed text, a web address or QR details, depending on the tool.</summary>
    public static bool Input(ToolDef t, ConvertJob j)
    {
        Ask a = null; Tap Choose() { var b = Ui.Pill("Choose a file instead", async () => { var f = await Controller.Browse(t); if (f.Count > 0 && a.IsVisible) { j.Files = f; j.Text = null; a.DialogResult = true; } }); b.HorizontalAlignment = HorizontalAlignment.Left; b.Margin = new(0, 10, 0, 0); return b; }
        if (t.Input == InputKind.FilesOrUrl) { var u = Ui.Field("https://"); a = new Ask(t.Name, Ui.Labeled("Web address", Ui.Frame(u)), "Create PDF", () => { j.Text = u.Text; return u.Text.Trim().Length > 8; }, extra: Choose()) { First = u }; a.Loaded += (_, _) => u.CaretIndex = u.Text.Length; return a.ShowDialog() == true; }
        if (t.Input == InputKind.FilesOrText)
        {
            var x = Ui.Field("", true); x.Height = 180; UIElement opts = Choose();
            if (t.Id == "text-image") { j.Options["size"] = "36"; opts = Ui.Col(Ui.Row(Ui.Text("Size", 12, "Sub").At(2, 0, 8), Ui.Choice([("26", "Small"), ("36", "Medium"), ("54", "Large"), ("80", "Extra large")], "36", v => j.Options["size"] = v), Ui.Text("Colours", 12, "Sub").At(16, 0, 8), Ui.Choice([("#111827|#FFFFFF", "Black on white"), ("#FFFFFF|#111827", "White on black"), ("#FFFFFF|#7C3AED", "White on purple"), ("#14532D|#DCFCE7", "Green on mint"), ("#1E3A8A|#DBEAFE", "Blue on light blue")], "#111827|#FFFFFF", v => { j.Options["color"] = v.Split('|')[0]; j.Options["background"] = v.Split('|')[1]; })).At(0, 4), Choose()); }
            a = new Ask(t.Name, Ui.Labeled("Type or paste your text", Ui.Frame(x)), "Create", () => { j.Text = x.Text; return x.Text.Trim() != ""; }, 470, opts) { First = x }; return a.ShowDialog() == true;
        }
        string type = "text"; var body = new StackPanel(); TextBox text = Ui.Field("", true), ssid = Ui.Field(), pass = Ui.Field(), name = Ui.Field(), phone = Ui.Field(), mail = Ui.Field(); text.Height = 80; void Fill() { foreach (var f in new[] { text, ssid, pass, name, phone, mail }) if (f.Parent is Border b) b.Child = null; body.Children.Clear(); foreach (var (l, f) in type switch { "wifi" => new[] { ("Wi-Fi name", ssid), ("Password (leave empty if there is none)", pass) }, "contact" => [("Full name", name), ("Phone", phone), ("Email", mail)], _ => [("Link or text", text)] }) body.Children.Add(Ui.Labeled(l, Ui.Frame(f))); }
        Fill(); a = new Ask(t.Name, Ui.Col(Ui.Labeled("What is it for?", Ui.Choice([("text", "Link or text"), ("wifi", "Wi-Fi"), ("contact", "Contact")], type, v => { type = v; Fill(); })), body), "Create", () => { j.Text = text.Text; j.Options["type"] = type; j.Options["ssid"] = ssid.Text; j.Options["password"] = pass.Text; j.Options["fullname"] = name.Text; j.Options["phone"] = phone.Text; j.Options["email"] = mail.Text; return (type switch { "wifi" => ssid, "contact" => name, _ => text }).Text.Trim() != ""; }) { First = text }; return a.ShowDialog() == true;
    }

    public static bool Order(ToolDef t, List<string> files)
    {
        var list = new StackPanel(); void Draw() { list.Children.Clear(); for (int i = 0; i < files.Count; i++) { int k = i; void Swap(int d) { (files[k], files[k + d]) = (files[k + d], files[k]); Draw(); } var up = Ui.IconButton(I.Up, "Move up", () => Swap(-1), 10); up.IsEnabled = i > 0; var dn = Ui.IconButton(I.Down, "Move down", () => Swap(1), 10); dn.IsEnabled = i < files.Count - 1; var (ic, c) = Icons.ForFile(files[i]); list.Children.Add(new Border { CornerRadius = new(9), Padding = new(8, 3, 4, 3), Margin = new(0, 0, 0, 5), Child = Ui.Dock(Ui.Row(Ui.Text($"{i + 1}", 12, "Sub").At(2, 0, 8), Icons.Of(ic, c, 22)), Ui.Text(Path.GetFileName(files[i])).At(10), Ui.Row(up, dn)) }.Bg("Grey")); } }
        Draw(); return new Ask(t.Name, Ui.Col(Ui.Text("Put the files in the order you want.", 13, "Sub").At(0, 0, 0, 10), new ScrollViewer { MaxHeight = 300, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Content = list }), t.Id == "merge" ? "Merge" : "Create PDF", null, 440).ShowDialog() == true;
    }

    public static async Task<bool> Language(ConvertJob j)
    {
        var s = Settings.Now; if (!Translator.CanRead(s.From)) s.From = "en"; var note = Ui.Text("", 12, "Sub", false, true).At(2, 2, 0, 0); void Note() { int mb = s.From == s.To ? 0 : Translator.DownloadMb(s.From, s.To); note.Text = s.From == s.To ? "Please choose two different languages." : mb == 0 ? "Ready to use without internet." : $"This language needs a one-time download of about {mb} MB from Hugging Face. After that it works without internet, and your picture never leaves this computer."; }
        Note(); var a = new Ask("Image Translator", Ui.Col(Ui.Labeled("Language in the picture", Ui.Choice([.. Translator.Languages.Where(l => Translator.CanRead(l.Code)).Select(l => (l.Code, l.Name))], s.From, v => { s.From = v; Note(); })), Ui.Labeled("Translate to", Ui.Choice([.. Translator.Languages.Select(l => (l.Code, l.Name))], s.To, v => { s.To = v; Note(); })), note), "Translate", () => s.From != s.To); if (a.ShowDialog() != true) return false;
        s.Save(); j.Options["from"] = s.From; j.Options["to"] = s.To; if (!await OcrData(s.From is "ar" or "ru" or "hi" ? s.From : "auto")) return false; if (Translator.Ready(s.From, s.To)) return true; return await Loading("Downloading the language", (p, c) => Translator.Download(s.From, s.To, p, c));
    }
    public static async Task<bool> OcrData(string code)
    {
        return Ocr.Installed(code) || await Loading("Downloading the alphabet", (p, c) => Ocr.Download(code, p, c));
    }
    static async Task<bool> Loading(string title, Func<IProgress<(double, string)>, CancellationToken, Task> work)
    {
        using var c = new CancellationTokenSource(); var w = new ResultWindow(); w.Progress(new ConvertJob { Tool = new ToolDef { Name = title, Icon = "translate", Color = Tools.Sky } }, c); var p = new Progress<(double, string)>(v => w.Update(v.Item1, v.Item2));
        try { await work(p, c.Token); w.Dismiss(); return true; } catch (OperationCanceledException) { w.Dismiss(); return false; } catch { w.Dismiss(); throw; }
    }

    /// <summary>Records a key combination. The callback returns false when Windows says it is already taken.</summary>
    public static void Shortcut(string name, string now, Func<string, bool> set)
    {
        string keys = now; var show = Ui.Text(now ?? "Press the keys now", 16, "Text", true); show.HorizontalAlignment = HorizontalAlignment.Center; var box = new Border { CornerRadius = new(11), Padding = new(14), Focusable = true, Child = show }.Bg("Grey"); var none = Ui.Pill("Remove shortcut", () => { keys = null; show.Text = "No shortcut"; }); none.HorizontalAlignment = HorizontalAlignment.Left; none.Margin = new(0, 10, 0, 0);
        var a = new Ask("Shortcut for " + name, Ui.Col(Ui.Text("Hold Ctrl, Alt or Shift and press a letter, number or F key.", 12.5, "Sub", false, true).At(0, 0, 0, 10), box), "Save", null, extra: none) { First = box };
        a.PreviewKeyDown += (_, e) => { var k = e.Key == Key.System ? e.SystemKey : e.Key; var m = Keyboard.Modifiers; if (k is Key.LeftCtrl or Key.RightCtrl or Key.LeftAlt or Key.RightAlt or Key.LeftShift or Key.RightShift or Key.LWin or Key.RWin || (m & (ModifierKeys.Control | ModifierKeys.Alt)) == 0) return; e.Handled = true; keys = (m.HasFlag(ModifierKeys.Control) ? "Ctrl+" : "") + (m.HasFlag(ModifierKeys.Alt) ? "Alt+" : "") + (m.HasFlag(ModifierKeys.Shift) ? "Shift+" : "") + k; show.Text = keys; };
        if (a.ShowDialog() == true) Toast.Show(set(keys) ? "Shortcut saved" : "Another program already uses this shortcut. Please choose a different one.");
    }

    static Sheet open;
    static void Only(Func<Sheet> f) { open?.Close(); open = f(); var o = open; o.Closed += (_, _) => { if (open == o) open = null; }; }
    public static void ShowHistory() => Only(() =>
    {
        var s = Settings.Now; var col = new StackPanel(); Sheet w = null; if (s.History.Count == 0) col.Children.Add(Ui.Text("Your finished conversions will appear here.", 13, "Sub", false, true).At(2, 8)); else { var c = Ui.Pill("Clear history", () => { s.History.Clear(); s.Save(); w.Dismiss(); }); c.HorizontalAlignment = HorizontalAlignment.Right; col.Children.Add(c); }
        foreach (var h in s.History.Take(100))
        {
            var t = Tools.Get(h.ToolId); if (t == null) continue; var f = h.Outputs.FirstOrDefault(); bool ok = f != null && File.Exists(f); var act = Ui.Row(); Tap B(string n, Action a, bool en) => new(Ui.Text(n, 12, "Accent", true), n, a, null, "Hover", 7, new(7, 4, 7, 5)) { IsEnabled = en }; act.Children.Add(B("Open", () => OpenWith.File(f), ok)); act.Children.Add(B("Folder", () => Native.ShowInFolder(f), ok)); act.Children.Add(B("Again", () => { w.Dismiss(); Controller.Launch(t, h.Sources); }, h.Sources.Count > 0 && h.Sources.All(File.Exists)));
            var n = Ui.Text(f == null ? t.Name : Path.GetFileName(f) + (h.Outputs.Count > 1 ? $" and {h.Outputs.Count - 1} more" : ""), 13, "Text", true); n.ToolTip = f; col.Children.Add(new Border { CornerRadius = new(10), Padding = new(9, 7, 4, 7), Margin = new(0, 0, 0, 6), Child = Ui.Dock(Icons.Of(t, 26), Ui.Col(n, Ui.Text($"{t.Name} • {h.When:d MMM, HH:mm}", 11.5, "Sub")).At(10, 0, 4), act) }.Bg("Grey"));
        }
        return w = new Sheet("Conversion History", col, 480, 520);
    });

    public static void ShowSettings() => Only(() =>
    {
        var s = Settings.Now; void Save() => s.Save(); Border Group(string t, params UIElement[] c) => new() { Margin = new(0, 0, 0, 14), Child = Ui.Col([Ui.Text(t, 14, "Text", true).At(2, 0, 0, 5), .. c]) }; UIElement Line(string t, UIElement c) => Ui.Dock(null, Ui.Text(t).At(7), c).At(0, 0, 0, 6); var tools = Tools.All.OrderBy(t => t.Name).Select(t => (t.Id, t.Name)).ToList();
        var folder = Ui.Text(string.IsNullOrEmpty(s.OutputFolder) ? "Beside the original file" : s.OutputFolder, 12, "Sub", false, true).At(7, 0, 0, 6); Tap hot = null; hot = Ui.Pill(s.HotKey ?? "None", () => Shortcut("opening the panda", s.HotKey, k => { s.HotKey = k; Save(); ((TextBlock)hot.Box.Child).Text = k ?? "None"; return App.BindShortcuts(); }));
        Tap snap = null; snap = Ui.Pill(s.ScreenKey ?? "None", () => Shortcut("copying screen text", s.ScreenKey, k => { s.ScreenKey = k; Save(); ((TextBlock)snap.Box.Child).Text = k ?? "None"; return App.BindShortcuts(); }));
        UIElement Wheel(string where, int i) => Line(where, Ui.Choice(tools, s.Wheel[i], v => { s.Wheel[i] = v; Save(); PandaWindow.Me.Refresh(); }));
        var alphabet = Ui.Choice([.. Ocr.Scripts.Select(x => (x.Code, x.Name))], s.Reading, async v => { try { if (!await OcrData(v)) { Toast.Show("Not downloaded, so nothing was changed."); return; } s.Reading = v; Save(); } catch (Exception e) { Toast.Show(Runner.Explain(e)); } });
        var sharp = Ui.Toggle("Sharper reading for difficult pictures", Ocr.Sharp, async on => { try { if (!on) { Ocr.ForgetSharp(); return; } if (!await Loading("Downloading sharper reading", (p, c) => Ocr.Download("best", p, c))) Toast.Show("Not downloaded, so nothing was changed."); } catch (Exception e) { Toast.Show(Runner.Explain(e)); } }, "One-time download of 21 MB. Uses more memory.");
        var body = Ui.Col(
            Group("General", [.. Native.Store ? new UIElement[] { Line("Start with Windows", Ui.Pill("Choose in Windows", () => Native.Open("ms-settings:startupapps"))), Ui.Text("Tip: right-click a file and choose Open with, then ImageToText Panda.", 12, "Sub", false, true).At(7, 0, 0, 8) } : [Ui.Toggle("Start with Windows", App.StartsWithWindows, on => App.StartsWithWindows = on), Ui.Toggle("Add \"Convert with Panda\" to the right-click menu", App.InExplorerMenu, on => App.InExplorerMenu = on, "On Windows 11 it is under \"Show more options\"")], Line("Theme", Ui.Choice([("system", "Same as Windows"), ("light", "Light"), ("dark", "Dark")], s.Theme, v => { s.Theme = v; Save(); Theme.Apply(); })), Line("Panda size", Ui.Choice([("60", "Small"), ("76", "Medium"), ("96", "Large")], s.Size < 68 ? "60" : s.Size > 86 ? "96" : "76", v => { s.Size = double.Parse(v); Save(); PandaWindow.Me.Resize(); })), Line("Open with the keyboard", hot), Line("Copy screen text with the keyboard", snap)]),
            Group("Circular menu", Wheel("Top left", 0), Wheel("Top right", 1), Wheel("Bottom right", 2)),
            Group("Where converted files go", folder, Ui.Row(Ui.Pill("Choose folder", () => { var d = new OpenFolderDialog(); if (d.ShowDialog() == true) { s.OutputFolder = folder.Text = d.FolderName; Save(); } }), Ui.Pill("Beside the original", () => { s.OutputFolder = null; folder.Text = "Beside the original file"; Save(); }))), Group("Picture quality for PDF, Word and Excel to JPG", Ui.Choice([("120", "Smaller files"), ("200", "Good"), ("300", "Best for printing")], s.Dpi.ToString(), v => { s.Dpi = int.Parse(v); Save(); })),
            Group("Alphabet to read in pictures", alphabet, Ui.Text("Arabic, Russian and Hindi need a one-time download of 8 MB each.", 12, "Sub", false, true).At(7, 5), sharp, Ui.Toggle("Read PDFs as scans", s.ScanPdf, on => { s.ScanPdf = on; Save(); }, "Turn this on when the text of a PDF comes out wrong. It is slower.")), Group("Privacy", Ui.Toggle("Keep a history of conversions", s.HistoryOn, on => { s.HistoryOn = on; if (!on) s.History.Clear(); Save(); }, "Stored only on this computer"), Ui.Toggle("Notice the picture I click in my browser", s.NoticeClicks, on => { s.NoticeClicks = on; if (on) Clicked.Start(); else Clicked.Stop(); Save(); }, "For Download Image. Only the last picture is kept, and only until you close the app")), Ui.Row(Ui.Pill("Privacy policy", () => Native.Open("https://github.com/kitimpya/ImageToTextOnline/blob/main/PRIVACY.md")), Ui.Pill("Help", () => Native.Open("https://github.com/kitimpya/ImageToTextOnline/issues"))), Ui.Text("ImageToText Panda 1.11. Conversions happen on this computer.", 11.5, "Sub", false, true).At(2));
        return new Sheet("Settings", body, 460, 600);
    });
}
