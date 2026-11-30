namespace Afterlight.Display;

/// <summary>
/// Physical pixel rectangle in virtual-desktop coordinates (may have negative X/Y or portrait aspect).
/// </summary>
public readonly record struct ScreenRectPx(int X, int Y, int Width, int Height)
{
    public int Right => X + Width;
    public int Bottom => Y + Height;
    public double CenterX => X + (Width * 0.5);
    public double CenterY => Y + (Height * 0.5);
    public bool IsEmpty => Width <= 0 || Height <= 0;

    public bool Contains(int px, int py) =>
        !IsEmpty && px >= X && px < Right && py >= Y && py < Bottom;

    public bool Intersects(ScreenRectPx other) =>
        !IsEmpty &&
        !other.IsEmpty &&
        X < other.Right &&
        Right > other.X &&
        Y < other.Bottom &&
        Bottom > other.Y;
}

/// <summary>
/// Device-independent pixel (DIP, 1/96 inch) rectangle in logical desktop coordinates.
/// </summary>
public readonly record struct ScreenRectDip(double X, double Y, double Width, double Height)
{
    public double Right => X + Width;
    public double Bottom => Y + Height;
    public double CenterX => X + (Width * 0.5);
    public double CenterY => Y + (Height * 0.5);
    public bool IsEmpty => Width <= 0.0 || Height <= 0.0 || !double.IsFinite(Width) || !double.IsFinite(Height);

    public static ScreenRectDip FromPixels(ScreenRectPx px, double dpiScale)
    {
        double safeScale = double.IsFinite(dpiScale) && dpiScale > 0.05 ? dpiScale : 1.0;
        return new ScreenRectDip(
            Math.Round(px.X / safeScale, 2),
            Math.Round(px.Y / safeScale, 2),
            Math.Round(px.Width / safeScale, 2),
            Math.Round(px.Height / safeScale, 2));
    }

    public ScreenRectPx ToPixels(double dpiScale)
    {
        double safeScale = double.IsFinite(dpiScale) && dpiScale > 0.05 ? dpiScale : 1.0;
        return new ScreenRectPx(
            (int)Math.Round(X * safeScale),
            (int)Math.Round(Y * safeScale),
            (int)Math.Round(Width * safeScale),
            (int)Math.Round(Height * safeScale));
    }

    public bool Contains(double x, double y) =>
        !IsEmpty && x >= X && x <= Right && y >= Y && y <= Bottom;

    public bool Intersects(ScreenRectDip other) =>
        !IsEmpty &&
        !other.IsEmpty &&
        X < other.Right &&
        Right > other.X &&
        Y < other.Bottom &&
        Bottom > other.Y;

    public double IntersectionArea(ScreenRectDip other)
    {
        if (!Intersects(other))
        {
            return 0.0;
        }

        double overlapW = Math.Min(Right, other.Right) - Math.Max(X, other.X);
        double overlapH = Math.Min(Bottom, other.Bottom) - Math.Max(Y, other.Y);
        return overlapW > 0.0 && overlapH > 0.0 ? overlapW * overlapH : 0.0;
    }
}
