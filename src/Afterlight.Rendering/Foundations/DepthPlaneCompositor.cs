using Vortice.Direct2D1;
using Vortice.Direct2D1.Effects;

namespace Afterlight.Rendering.Foundations;

public enum DepthPlane
{
    P0_Background = 0,
    P1_Midground = 1,
    P2_Foreground = 2,
    P3_NearBokeh = 3
}

/// <summary>
/// Bible B8 Depth-of-Field plane helper:
/// P0 (parallax 0.20, blur 10px, lum x0.25), P1 (0.62, blur 2px), P2 (1.0, sharp), P3 (1.45, blur 20px, a 0.15).
/// </summary>
public sealed class DepthPlaneCompositor : IDisposable
{
    private GaussianBlur? _blurEffect;
    private ID2D1BitmapRenderTarget? _planeTarget;
    private int _targetW;
    private int _targetH;
    private bool _disposed;

    public static float GetParallaxFactor(DepthPlane plane) => plane switch
    {
        DepthPlane.P0_Background => 0.20f,
        DepthPlane.P1_Midground => 0.62f,
        DepthPlane.P2_Foreground => 1.00f,
        DepthPlane.P3_NearBokeh => 1.45f,
        _ => 1.0f
    };

    public static float GetBlurStdDev(DepthPlane plane, DepthPlane focusPlane = DepthPlane.P2_Foreground)
    {
        int dist = Math.Abs((int)plane - (int)focusPlane);
        if (dist == 0) return 0f;
        return plane switch
        {
            DepthPlane.P0_Background => 6.0f + dist * 2.0f,
            DepthPlane.P1_Midground => 2.2f,
            DepthPlane.P3_NearBokeh => 16.0f,
            _ => dist * 2.5f
        };
    }

    public static float GetOpacityMultiplier(DepthPlane plane) => plane switch
    {
        DepthPlane.P0_Background => 0.25f,
        DepthPlane.P1_Midground => 0.72f,
        DepthPlane.P2_Foreground => 1.00f,
        DepthPlane.P3_NearBokeh => 0.15f,
        _ => 1.0f
    };

    public void DrawBlurredPlane(
        ID2D1DeviceContext context,
        int widthPx,
        int heightPx,
        float blurStdDev,
        Action<ID2D1DeviceContext> drawAction)
    {
        if (blurStdDev <= 0.1f)
        {
            drawAction(context);
            return;
        }

        if (_planeTarget is null || _targetW != widthPx || _targetH != heightPx)
        {
            _planeTarget?.Dispose();
            _planeTarget = context.CreateCompatibleRenderTarget(new Vortice.Mathematics.SizeI(Math.Max(4, widthPx), Math.Max(4, heightPx)));
            _targetW = widthPx;
            _targetH = heightPx;
        }

        _planeTarget.BeginDraw();
        _planeTarget.Clear(new Vortice.Mathematics.Color4(0f, 0f, 0f, 0f));
        using (var planeDc = _planeTarget.QueryInterface<ID2D1DeviceContext>())
        {
            drawAction(planeDc);
        }
        _planeTarget.EndDraw();

        _blurEffect ??= new GaussianBlur(context);
        using ID2D1Bitmap bmp = _planeTarget.Bitmap;
        _blurEffect.SetInput(0, bmp, true);
        _blurEffect.StandardDeviation = Math.Clamp(blurStdDev, 0.1f, 32f);
        context.DrawImage(_blurEffect);
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _blurEffect?.Dispose();
        _planeTarget?.Dispose();
    }
}
