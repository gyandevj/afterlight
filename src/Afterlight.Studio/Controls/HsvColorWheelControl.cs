using System.Windows;
using System.Windows.Automation;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Afterlight.Core;

namespace Afterlight.Studio.Controls;

/// <summary>
/// Interactive circular HSV hue-saturation color wheel control matching lumn-hero.mp4 (00:03-00:23),
/// with pointer drag, keyboard arrow navigation, visible focus ring, and independent Brightness [0..1] property.
/// </summary>
public sealed class HsvColorWheelControl : FrameworkElement
{
    public static readonly DependencyProperty HueDegreesProperty =
        DependencyProperty.Register(
            nameof(HueDegrees),
            typeof(double),
            typeof(HsvColorWheelControl),
            new FrameworkPropertyMetadata(14.0, FrameworkPropertyMetadataOptions.AffectsRender | FrameworkPropertyMetadataOptions.BindsTwoWayByDefault, OnHsvPropertyChanged));

    public static readonly DependencyProperty SaturationProperty =
        DependencyProperty.Register(
            nameof(Saturation),
            typeof(double),
            typeof(HsvColorWheelControl),
            new FrameworkPropertyMetadata(0.72, FrameworkPropertyMetadataOptions.AffectsRender | FrameworkPropertyMetadataOptions.BindsTwoWayByDefault, OnHsvPropertyChanged));

    public static readonly DependencyProperty BrightnessProperty =
        DependencyProperty.Register(
            nameof(Brightness),
            typeof(double),
            typeof(HsvColorWheelControl),
            new FrameworkPropertyMetadata(0.95, FrameworkPropertyMetadataOptions.AffectsRender | FrameworkPropertyMetadataOptions.BindsTwoWayByDefault, OnHsvPropertyChanged));

    private const int WheelBitmapSize = 152;
    private static WriteableBitmap? s_sharedWheelBitmap;
    private bool _isDragging;

    public HsvColorWheelControl()
    {
        Width = 98;
        Height = 98;
        Focusable = true;
        Cursor = Cursors.Hand;
        FocusVisualStyle = null;
        AutomationProperties.SetName(this, "HSV Color Wheel");
    }

    public event EventHandler<RgbaColor>? SelectedColorChanged;

    public double HueDegrees
    {
        get => (double)GetValue(HueDegreesProperty);
        set => SetValue(HueDegreesProperty, NormalizeHue(value));
    }

    public double Saturation
    {
        get => (double)GetValue(SaturationProperty);
        set => SetValue(SaturationProperty, Math.Clamp(value, 0.0, 1.0));
    }

    public double Brightness
    {
        get => (double)GetValue(BrightnessProperty);
        set => SetValue(BrightnessProperty, Math.Clamp(value, 0.0, 1.0));
    }

    public RgbaColor SelectedColor => HsvToRgba((float)HueDegrees, (float)Saturation, (float)Brightness);

    public void SetFromRgba(RgbaColor color)
    {
        RgbaToHsv(color, out float h, out float s, out float v);
        SetCurrentValue(HueDegreesProperty, (double)h);
        SetCurrentValue(SaturationProperty, (double)s);
        SetCurrentValue(BrightnessProperty, (double)Math.Max(0.10f, v));
    }

    protected override void OnRender(DrawingContext dc)
    {
        double size = Math.Min(ActualWidth > 4 ? ActualWidth : Width, ActualHeight > 4 ? ActualHeight : Height);
        if (size <= 8)
        {
            return;
        }

        double radius = (size - 8.0) * 0.5;
        Point center = new(size * 0.5, size * 0.5);

        WriteableBitmap wheelBmp = EnsureWheelBitmap();
        Rect wheelRect = new(center.X - radius, center.Y - radius, radius * 2.0, radius * 2.0);

        dc.PushClip(new EllipseGeometry(center, radius, radius));
        dc.DrawImage(wheelBmp, wheelRect);

        // Apply brightness dimming overlay so dimming the slider visibly darkens the wheel like lumn-hero.mp4 (00:17)
        double dimAlpha = Math.Clamp(1.0 - Brightness, 0.0, 0.88);
        if (dimAlpha > 0.01)
        {
            SolidColorBrush dimBrush = new(Color.FromArgb((byte)(dimAlpha * 255), 8, 9, 13));
            dimBrush.Freeze();
            dc.DrawEllipse(dimBrush, null, center, radius, radius);
        }
        dc.Pop();

        // Subtle outer bezel ring + crisp keyboard focus ring
        Pen borderPen = new(new SolidColorBrush(Color.FromArgb(75, 255, 255, 255)), 1.0);
        borderPen.Freeze();
        dc.DrawEllipse(null, borderPen, center, radius, radius);

        if (IsKeyboardFocused)
        {
            Pen focusPen = new(new SolidColorBrush(Color.FromRgb(130, 180, 255)), 2.0);
            focusPen.Freeze();
            dc.DrawEllipse(null, focusPen, center, radius + 2.5, radius + 2.5);
        }

        // Thumb indicator positioned at (Hue, Saturation)
        double angleRad = HueDegrees * Math.PI / 180.0;
        double satRadius = Math.Clamp(Saturation, 0.0, 1.0) * (radius - 6.0);
        Point thumb = new(
            center.X + Math.Cos(angleRad) * satRadius,
            center.Y + Math.Sin(angleRad) * satRadius);

        RgbaColor sel = SelectedColor;
        Color fill = Color.FromRgb(
            (byte)Math.Clamp(sel.R * 255f, 0f, 255f),
            (byte)Math.Clamp(sel.G * 255f, 0f, 255f),
            (byte)Math.Clamp(sel.B * 255f, 0f, 255f));

        SolidColorBrush thumbFill = new(fill);
        thumbFill.Freeze();
        Pen outerShadowPen = new(new SolidColorBrush(Color.FromArgb(180, 0, 0, 0)), 3.0);
        outerShadowPen.Freeze();
        Pen whiteRingPen = new(Brushes.White, 2.0);
        whiteRingPen.Freeze();

        dc.DrawEllipse(null, outerShadowPen, thumb, 7.0, 7.0);
        dc.DrawEllipse(thumbFill, whiteRingPen, thumb, 6.5, 6.5);
    }

    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonDown(e);
        Focus();
        _isDragging = true;
        CaptureMouse();
        UpdateFromPoint(e.GetPosition(this));
        e.Handled = true;
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if (_isDragging && e.LeftButton == MouseButtonState.Pressed)
        {
            UpdateFromPoint(e.GetPosition(this));
            e.Handled = true;
        }
    }

    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonUp(e);
        if (_isDragging)
        {
            _isDragging = false;
            ReleaseMouseCapture();
            e.Handled = true;
        }
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        double hueStep = (Keyboard.Modifiers & ModifierKeys.Shift) != 0 ? 15.0 : 5.0;
        double satStep = (Keyboard.Modifiers & ModifierKeys.Shift) != 0 ? 0.10 : 0.04;

        if (e.Key == Key.Left)
        {
            HueDegrees = NormalizeHue(HueDegrees - hueStep);
            e.Handled = true;
        }
        else if (e.Key == Key.Right)
        {
            HueDegrees = NormalizeHue(HueDegrees + hueStep);
            e.Handled = true;
        }
        else if (e.Key == Key.Up)
        {
            Saturation = Math.Clamp(Saturation + satStep, 0.0, 1.0);
            e.Handled = true;
        }
        else if (e.Key == Key.Down)
        {
            Saturation = Math.Clamp(Saturation - satStep, 0.0, 1.0);
            e.Handled = true;
        }
    }

    private void UpdateFromPoint(Point pt)
    {
        double size = Math.Min(ActualWidth > 4 ? ActualWidth : Width, ActualHeight > 4 ? ActualHeight : Height);
        double radius = Math.Max(8.0, (size - 8.0) * 0.5);
        Point center = new(size * 0.5, size * 0.5);

        double dx = pt.X - center.X;
        double dy = pt.Y - center.Y;
        double dist = Math.Sqrt(dx * dx + dy * dy);
        double angleDeg = Math.Atan2(dy, dx) * 180.0 / Math.PI;

        HueDegrees = NormalizeHue(angleDeg);
        Saturation = Math.Clamp(dist / (radius - 4.0), 0.0, 1.0);
    }

    private static void OnHsvPropertyChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is HsvColorWheelControl ctrl)
        {
            ctrl.SelectedColorChanged?.Invoke(ctrl, ctrl.SelectedColor);
        }
    }

    private static WriteableBitmap EnsureWheelBitmap()
    {
        if (s_sharedWheelBitmap is not null)
        {
            return s_sharedWheelBitmap;
        }

        int n = WheelBitmapSize;
        byte[] pixels = new byte[n * n * 4];
        float half = (n - 1) * 0.5f;

        for (int y = 0; y < n; y++)
        {
            for (int x = 0; x < n; x++)
            {
                float dx = x - half;
                float dy = y - half;
                float r = MathF.Sqrt(dx * dx + dy * dy) / half;
                int idx = (y * n + x) * 4;

                if (r > 1.02f)
                {
                    pixels[idx + 3] = 0;
                    continue;
                }

                float sat = Math.Clamp(r, 0f, 1f);
                float hue = MathF.Atan2(dy, dx) * (180f / MathF.PI);
                if (hue < 0f) hue += 360f;

                RgbaColor c = HsvToRgba(hue, sat, 1f);
                float edgeAa = Math.Clamp((1.02f - r) * half, 0f, 1f);
                byte a = (byte)(edgeAa * 255f);

                pixels[idx + 0] = (byte)(c.B * 255f * edgeAa);
                pixels[idx + 1] = (byte)(c.G * 255f * edgeAa);
                pixels[idx + 2] = (byte)(c.R * 255f * edgeAa);
                pixels[idx + 3] = a;
            }
        }

        WriteableBitmap bmp = new(n, n, 96, 96, PixelFormats.Pbgra32, null);
        bmp.WritePixels(new Int32Rect(0, 0, n, n), pixels, n * 4, 0);
        bmp.Freeze();
        s_sharedWheelBitmap = bmp;
        return bmp;
    }

    private static double NormalizeHue(double deg)
    {
        double m = deg % 360.0;
        return m < 0.0 ? m + 360.0 : m;
    }

    public static RgbaColor HsvToRgba(float hDeg, float s, float v)
    {
        float h = (hDeg % 360f + 360f) % 360f;
        s = Math.Clamp(s, 0f, 1f);
        v = Math.Clamp(v, 0f, 1f);

        float c = v * s;
        float x = c * (1f - MathF.Abs(((h / 60f) % 2f) - 1f));
        float m = v - c;

        (float r1, float g1, float b1) = h switch
        {
            < 60f => (c, x, 0f),
            < 120f => (x, c, 0f),
            < 180f => (0f, c, x),
            < 240f => (0f, x, c),
            < 300f => (x, 0f, c),
            _ => (c, 0f, x)
        };

        return new RgbaColor(r1 + m, g1 + m, b1 + m, 1f);
    }

    public static void RgbaToHsv(RgbaColor color, out float hDeg, out float s, out float v)
    {
        float r = Math.Clamp(color.R, 0f, 1f);
        float g = Math.Clamp(color.G, 0f, 1f);
        float b = Math.Clamp(color.B, 0f, 1f);

        float max = MathF.Max(r, MathF.Max(g, b));
        float min = MathF.Min(r, MathF.Min(g, b));
        float delta = max - min;

        v = max;
        s = max <= 0.0001f ? 0f : delta / max;

        if (delta <= 0.0001f)
        {
            hDeg = 0f;
            return;
        }

        if (max == r)
        {
            hDeg = 60f * (((g - b) / delta) % 6f);
        }
        else if (max == g)
        {
            hDeg = 60f * (((b - r) / delta) + 2f);
        }
        else
        {
            hDeg = 60f * (((r - g) / delta) + 4f);
        }

        if (hDeg < 0f)
        {
            hDeg += 360f;
        }
    }
}
