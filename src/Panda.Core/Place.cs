namespace Panda.Core;
public static class Place
{
    /// <summary>Top-left corner for a window beside the panda, kept inside one monitor's work area. All values are pixels.</summary>
    public static (double X, double Y) Beside(double left, double top, double right, double bottom, double cx, double cy, double radius, double w, double h, double gap = 8)
    {
        double x = cx + radius + gap; if (x + w > right) { double other = cx - radius - gap - w; x = other >= left || other - left > right - (x + w) ? other : x; }
        return (Math.Clamp(x, left, Math.Max(left, right - w)), Math.Clamp(cy - h / 2, top, Math.Max(top, bottom - h)));
    }
}
