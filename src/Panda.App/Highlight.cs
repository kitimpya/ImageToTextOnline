using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Automation;
using Panda.Core;
namespace Panda.App;

/// <summary>Reads the text that is highlighted in the web browser in front. It looks only when the panda is opened.</summary>
public static class Highlight
{
    [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow(); [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid); [DllImport("user32.dll")] static extern short GetAsyncKeyState(int k); [DllImport("user32.dll")] static extern void keybd_event(byte vk, byte scan, uint flags, IntPtr extra);
    const int Longest = 400_000; public static string How = "";   // how the text was found, for the self-test

    public static async Task<string> Get()
    {
        How = ""; var front = GetForegroundWindow(); GetWindowThreadProcessId(front, out var pid); if (!Clicked.IsBrowser(pid)) return null;
        // the browser wakes its screen-reader support on the first question, so an empty first answer is asked again
        bool copy = false; foreach (int wait in new[] { 0, 200, 450 })
        {
            if (wait > 0) await Task.Delay(wait); var (known, may, text) = await Task.Run(() => Ask(pid)); if (text != null) { How = "from the browser"; return Paragraphs(text); } copy = may; if (known) break;
        }
        if (!copy || GetForegroundWindow() != front) return null; return await Copied();
    }
    /// <summary>Known: the page answered. May: copying is worth a try. Nothing is read outside the page itself, such as the address bar.</summary>
    static (bool Known, bool May, string Text) Ask(uint pid)
    {
        try
        {
            var e = AutomationElement.FocusedElement; if (e == null || e.Current.ProcessId != pid) return (false, true, null); bool edit = e.Current.ControlType == ControlType.Edit, pattern = false; string text = null; var walk = TreeWalker.ControlViewWalker;
            for (int up = 0; e != null && up < 60; up++, e = walk.GetParent(e))
            {
                bool page = e.Current.ControlType == ControlType.Document; if (text == null && e.TryGetCurrentPattern(TextPattern.Pattern, out var p)) { pattern = true; try { text = Tidy(string.Join("\n", ((TextPattern)p).GetSelection().Select(r => r.GetText(Longest)))); } catch (InvalidOperationException) { } }
                if (!page) continue; string at = e.TryGetCurrentPattern(ValuePattern.Pattern, out var v) ? ((ValuePattern)v).Current.Value : ""; if (at?.StartsWith("http", StringComparison.OrdinalIgnoreCase) != true && text == null && walk.GetParent(e) is { } next && next.Current.ControlType != ControlType.Window) continue;
                return (true, text == null && (!pattern || at.Contains("//docs.google.com")), text);   // Google Docs draws its own text, so only copying works there
            }
            return (edit, !edit, null);
        }
        catch (Exception x) when (x is ElementNotAvailableException or COMException or InvalidOperationException or TimeoutException) { return (false, true, null); }
    }
    /// <summary>Browsers put one line break between paragraphs. Long lines get a blank line after them, short ones such as lists stay together.</summary>
    static string Paragraphs(string s) { if (s.Contains("\n\n")) return s; var l = s.Split('\n'); return string.Join("\n", l.Select((x, i) => i < l.Length - 1 && x.Length > 90 ? x + "\n" : x)); }
    static string Tidy(string s) { s = (s ?? "").Replace("\uFFFC", "").Replace("\u00A0", " ").Replace("\r\n", "\n").Replace('\r', '\n').Trim(); s = System.Text.RegularExpressions.Regex.Replace(s, @"\n{3,}", "\n\n"); return s == "" ? null : s; }

    /// <summary>Presses Ctrl+C in the browser, reads the text and puts back what was on the clipboard.</summary>
    static async Task<string> Copied()
    {
        for (int i = 0; i < 40 && new[] { 0x10, 0x11, 0x12, 0x5B, 0x5C }.Any(k => GetAsyncKeyState(k) < 0); i++) await Task.Delay(25);   // wait until the shortcut keys are up
        var was = Snapshot(); uint n = Native.GetClipboardSequenceNumber(); keybd_event(0x11, 0, 0, 0); keybd_event(0x43, 0, 0, 0); keybd_event(0x43, 0, 2, 0); keybd_event(0x11, 0, 2, 0);
        for (int i = 0; i < 30 && Native.GetClipboardSequenceNumber() == n; i++) await Task.Delay(20); if (Native.GetClipboardSequenceNumber() == n) return null; await Task.Delay(40); string text = null;
        for (int i = 0; i < 5; i++) try { text = Clipboard.ContainsText() ? Tidy(Clipboard.GetText()) : null; break; } catch (COMException) { await Task.Delay(40); }
        if (was != null) for (int i = 0; i < 5; i++) try { Clipboard.SetDataObject(was, true); break; } catch (COMException) { await Task.Delay(40); }
        if (text != null) How = "by copying"; return text;
    }
    static DataObject Snapshot()
    {
        try
        {
            if (Clipboard.GetDataObject() is not { } d) return null; var o = new DataObject(); bool any = false; foreach (var f in new[] { DataFormats.UnicodeText, DataFormats.Html, DataFormats.Rtf, DataFormats.FileDrop, DataFormats.Bitmap }) if (d.GetDataPresent(f) && d.GetData(f) is { } x) { o.SetData(f, x); any = true; }
            if (!any) return null; o.SetData("ExcludeClipboardContentFromMonitorProcessing", new MemoryStream([1, 0, 0, 0])); return o;   // keeps it from showing up twice in the clipboard history
        }
        catch (Exception e) when (e is COMException or OutOfMemoryException) { return null; }
    }
    /// <summary>Text dragged out of a browser or another program.</summary>
    public static string From(IDataObject d) { try { return d.GetDataPresent(DataFormats.UnicodeText) ? Tidy(d.GetData(DataFormats.UnicodeText) as string) : null; } catch (COMException) { return null; } }
}
