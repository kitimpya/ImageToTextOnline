using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Panda.Core;
namespace Panda.App;

/// <summary>Original vector icons, drawn on a 48 x 48 grid so they stay sharp at any scale.</summary>
public static class Icons
{
    static readonly Dictionary<string, ImageSource> Cache = [];
    static Color Mix(Color a, Color b, double t) => Color.FromRgb((byte)(a.R + (b.R - a.R) * t), (byte)(a.G + (b.G - a.G) * t), (byte)(a.B + (b.B - a.B) * t));
    static Brush Grad(Color c, double up = .22, double down = .12) => new LinearGradientBrush(Mix(c, Colors.White, up), Mix(c, Colors.Black, down), 60);
    static Pen P(Brush b, double w) => new(b, w) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round, LineJoin = PenLineJoin.Round };
    public static Image Of(ToolDef t, double size) => Of(t.Icon, t.Color, size);
    public static Image Of(string icon, string color, double size)
    {
        if (!Cache.TryGetValue(icon + color, out var s)) { var g = new DrawingGroup(); using (var d = g.Open()) { d.DrawRectangle(Brushes.Transparent, null, new(0, 0, 48, 48)); Draw(d, icon, Theme.C(color)); } g.Freeze(); s = new DrawingImage(g); s.Freeze(); Cache[icon + color] = s; }
        return new Image { Source = s, Width = size, Height = size, VerticalAlignment = VerticalAlignment.Center };
    }
    static void Label(DrawingContext d, string s, double cx, double cy, double size, Brush b)
    {
        var f = new FormattedText(s, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, new Typeface(new FontFamily("Segoe UI, Arial"), FontStyles.Normal, FontWeights.Bold, FontStretches.Normal), size, b, 1); d.DrawText(f, new(cx - f.Width / 2, cy - f.Height / 2));
    }
    static void Page(DrawingContext d, Color c, double x = 7, double y = 3, double w = 34, double h = 42)
    {
        double r = 5, f = 11; FormattableString s = $"M{x + r},{y} L{x + w - f},{y} L{x + w},{y + f} L{x + w},{y + h - r} A{r},{r} 0 0 1 {x + w - r},{y + h} L{x + r},{y + h} A{r},{r} 0 0 1 {x},{y + h - r} L{x},{y + r} A{r},{r} 0 0 1 {x + r},{y} Z"; d.DrawGeometry(Grad(c), null, Geometry.Parse(FormattableString.Invariant(s)));
        FormattableString k = $"M{x + w - f},{y} L{x + w},{y + f} L{x + w - f + 2.5},{y + f} A2.5,2.5 0 0 1 {x + w - f},{y + f - 2.5} Z"; d.DrawGeometry(new SolidColorBrush(Mix(c, Colors.White, .62)), null, Geometry.Parse(FormattableString.Invariant(k)));
    }
    static void Lines(DrawingContext d, Brush b, double x, double y, double w, double gap, double th = 3) { for (int i = 0; i < 3; i++) d.DrawLine(P(b, th), new(x, y + i * gap), new(x + (i == 2 ? w * .72 : w), y + i * gap)); }
    static void Photo(DrawingContext d, Color c, Rect r)
    {
        d.DrawRoundedRectangle(Grad(c, .1, .1), null, r, 7, 7); var i = Rect.Inflate(r, -3.2, -3.2); d.PushClip(new RectangleGeometry(i, 4, 4)); d.DrawRectangle(new SolidColorBrush(Mix(c, Colors.White, .82)), null, i); d.DrawEllipse(new SolidColorBrush(Mix(c, Colors.White, .15)), null, new(i.X + i.Width * .72, i.Y + i.Height * .28), i.Width * .11, i.Width * .11);
        Point A(double x, double y) => new(i.X + i.Width * x, i.Y + i.Height * y); var g = new StreamGeometry(); using (var q = g.Open()) { q.BeginFigure(A(-.1, 1.05), true, true); q.LineTo(A(.34, .38), true, true); q.LineTo(A(.6, .74), true, true); q.LineTo(A(.74, .56), true, true); q.LineTo(A(1.1, 1.05), true, true); } d.DrawGeometry(Grad(c, .12, .15), null, g); d.Pop();
    }
    static void Draw(DrawingContext d, string icon, Color c)
    {
        var w = Brushes.White; var g = Grad(c);
        switch (icon)
        {
            case "grid": foreach (var (x, y) in new[] { (4, 4), (26, 4), (4, 26), (26, 26) }) d.DrawRoundedRectangle(Grad(c, .25, .18), null, new(x, y, 18.5, 18.5), 5, 5); break;
            case "imagetext": Photo(d, c, new(2, 3, 35, 33)); d.DrawRoundedRectangle(w, P(new SolidColorBrush(Mix(c, Colors.Black, .1)), 2.6), new(23, 21, 22, 23), 5, 5); Lines(d, g, 28, 27.5, 12, 5.4, 2.4); break;
            case "image": Photo(d, c, new(4, 6, 40, 36)); break;
            case "W" or "X" or "P": Page(d, c, 12, 2, 33, 42); Lines(d, new SolidColorBrush(Mix(c, Colors.White, .75)), 33, 21, 7.5, 6, 2.4); d.DrawRoundedRectangle(Grad(c, .06, .28), P(new SolidColorBrush(Mix(c, Colors.White, .35)), .7), new(2, 13, 27, 25), 5, 5); Label(d, icon, 15.5, 25, 18, w); break;
            case "merge": Page(d, Mix(c, Colors.White, .4), 3, 3, 26, 33); Page(d, c, 18, 12, 27, 33); d.DrawLine(P(w, 3), new(31.5, 24), new(31.5, 36)); d.DrawLine(P(w, 3), new(25.5, 30), new(37.5, 30)); break;
            case "code": Page(d, c); var pn = P(w, 2.8); d.DrawGeometry(null, pn, Geometry.Parse("M18,21 L13,27 L18,33 M30,21 L35,27 L30,33 M26,19.5 L22,34.5")); break;
            case "translate": d.DrawRoundedRectangle(Grad(Theme.C(Tools.Blue)), null, new(2, 3, 28, 28), 6, 6); Label(d, "A", 16, 16.5, 19, w); d.DrawRoundedRectangle(g, P(w, 1.6), new(20, 19, 26, 26), 6, 6); Label(d, "文", 33, 31.5, 16, w); break;
            case "sign": Page(d, c, 5, 2, 32, 42); d.DrawGeometry(null, P(w, 2.6), Geometry.Parse("M11,33 C14,25 17,25 16,31 C15.5,35 19,28 21,31 C22.5,33.5 24,32 27,31")); d.DrawLine(P(new SolidColorBrush(Mix(c, Colors.White, .7)), 2.4), new(12, 18), new(22, 18)); d.DrawGeometry(Grad(Theme.C(Tools.Blue)), P(w, 1.6), Geometry.Parse("M27,30 L41,14 A3,3 0 0 1 46,18.5 L32,34 L26,36 Z")); break;
            case "download": Photo(d, c, new(3, 3, 37, 32)); d.DrawEllipse(Grad(Theme.C(Tools.Blue)), P(w, 2), new(35, 34), 11, 11); d.DrawGeometry(null, P(w, 2.8), Geometry.Parse("M35,28 L35,39 M30.5,35 L35,39.5 L39.5,35")); break;
            case "screen": d.DrawRoundedRectangle(g, null, new(2, 5, 44, 30), 5, 5); d.DrawRoundedRectangle(new SolidColorBrush(Mix(c, Colors.White, .85)), null, new(5.5, 8.5, 37, 23), 2.5, 2.5); Lines(d, g, 13, 14.5, 21, 5.6, 2.8); d.DrawLine(P(g, 3.6), new(24, 36), new(24, 41)); d.DrawLine(P(g, 3.6), new(16, 42.5), new(32, 42.5)); break;
            case "invert": d.DrawRoundedRectangle(g, null, new(3, 3, 42, 42), 10, 10); d.DrawEllipse(null, P(w, 3), new(24, 24), 12, 12); d.DrawGeometry(w, null, Geometry.Parse("M24,12 A12,12 0 0 1 24,36 Z")); break;
            case "qr" or "barcode":
                d.DrawGeometry(null, P(g, 3.2), Geometry.Parse("M4,14 L4,8 A4,4 0 0 1 8,4 L14,4 M34,4 L40,4 A4,4 0 0 1 44,8 L44,14 M44,34 L44,40 A4,4 0 0 1 40,44 L34,44 M14,44 L8,44 A4,4 0 0 1 4,40 L4,34"));
                if (icon == "barcode") foreach (var (x, k) in new[] { (12.0, 2.5), (17, 1.5), (21, 3), (26.5, 1.5), (30.5, 2.5), (35, 1.8) }) d.DrawRectangle(g, null, new(x, 12, k, 24));
                else { foreach (var (x, y) in new[] { (11, 11), (27, 11), (11, 27) }) { d.DrawRoundedRectangle(null, P(g, 2.6), new(x + 1, y + 1, 8, 8), 1.5, 1.5); d.DrawRectangle(g, null, new(x + 3.6, y + 3.6, 2.8, 2.8)); } foreach (var (x, y) in new[] { (26, 26), (33, 26), (29.5, 30), (26, 34), (33, 34) }) d.DrawRectangle(g, null, new(x, y, 3.6, 3.6)); } break;
            case "bank": d.DrawRoundedRectangle(g, null, new(3, 3, 42, 42), 10, 10); d.DrawGeometry(w, P(w, 1.5), Geometry.Parse("M24,10 L37,17 L37,19 L11,19 L11,17 Z M11,35 L37,35 L37,37 L11,37 Z")); foreach (var x in new[] { 14, 21, 27.2, 34 - .5 }) d.DrawLine(P(w, 3), new(x, 23), new(x, 31)); break;
            case "pdftext": Page(d, c); Lines(d, w, 14, 22, 20, 7.5, 3.6); break;
            default: Page(d, c); Label(d, icon, 24, 29, icon.Length > 3 ? 11.5 : 14, w); break;
        }
    }
    public static (string, string) ForFile(string f) => System.IO.Path.GetExtension(f).ToLowerInvariant() switch { ".pdf" => ("PDF", Tools.Red), ".doc" or ".docx" or ".docm" => ("W", Tools.Blue), ".xls" or ".xlsx" or ".xlsm" => ("X", Tools.Emerald), ".csv" or ".tsv" => ("CSV", Tools.Emerald), ".ppt" or ".pptx" or ".pptm" => ("P", Tools.Orange), ".html" or ".htm" => ("code", Tools.Orange), ".txt" or ".md" or ".log" => ("TXT", Tools.Indigo), var e when Tools.Get("image-text").Extensions.Contains(e) || e == ".svg" => ("image", Tools.Green), _ => ("pdftext", "#94A3B8") };
}
