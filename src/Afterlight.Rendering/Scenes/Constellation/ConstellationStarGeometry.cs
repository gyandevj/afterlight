using System.Numerics;
using Vortice.Direct2D1;
using Vortice.Mathematics;

namespace Afterlight.Rendering.Scenes.Constellation;

/// <summary>
/// Builds and caches the unit 4-point concave diamond (astroid-like) star geometry
/// and renders both active (halo + dusty-rose disc + thin ring + pale rose star)
/// and inactive (crisp pale 4-point diamond) stars.
/// </summary>
internal sealed class ConstellationStarGeometry : IDisposable
{
    private ID2D1Factory? _cachedFactory;
    private ID2D1PathGeometry? _unitStarGeometry;

    public ID2D1PathGeometry GetOrCreateUnitStar(ID2D1Factory factory)
    {
        if (_unitStarGeometry is not null && ReferenceEquals(_cachedFactory, factory))
        {
            return _unitStarGeometry;
        }

        _unitStarGeometry?.Dispose();
        _cachedFactory = factory;

        // Unit 4-point concave diamond star: sharp tips at (0,-1), (1,0), (0,1), (-1,0)
        // with crisp concave Bezier arcs pulling inward toward the center,
        // matching references/image(20261127-033236).png.
        const float nearTip = 0.11f;
        const float waist = 0.28f;

        ID2D1PathGeometry path = factory.CreatePathGeometry();
        using (ID2D1GeometrySink sink = path.Open())
        {
            sink.SetFillMode(FillMode.Winding);
            sink.BeginFigure(new Vector2(0f, -1f), FigureBegin.Filled);

            // Top (0, -1) -> Right (1, 0)
            sink.AddBezier(new BezierSegment(
                new Vector2(nearTip, -waist),
                new Vector2(waist, -nearTip),
                new Vector2(1f, 0f)));

            // Right (1, 0) -> Bottom (0, 1)
            sink.AddBezier(new BezierSegment(
                new Vector2(waist, nearTip),
                new Vector2(nearTip, waist),
                new Vector2(0f, 1f)));

            // Bottom (0, 1) -> Left (-1, 0)
            sink.AddBezier(new BezierSegment(
                new Vector2(-nearTip, waist),
                new Vector2(-waist, nearTip),
                new Vector2(-1f, 0f)));

            // Left (-1, 0) -> Top (0, -1)
            sink.AddBezier(new BezierSegment(
                new Vector2(-waist, -nearTip),
                new Vector2(-nearTip, -waist),
                new Vector2(0f, -1f)));

            sink.EndFigure(FigureEnd.Closed);
            sink.Close();
        }

        _unitStarGeometry = path;
        return path;
    }

    public void DrawStar(
        ID2D1DeviceContext context,
        Vector2 center,
        float starRadiusDip,
        float ringRadiusDip,
        float activeBlend,
        float masterAlpha,
        Color4 activeCoreColor,
        Color4 inactiveCoreColor,
        Color4 discColor,
        Color4 ringColor,
        Color4 haloColor)
    {
        if (masterAlpha <= 0.002f || starRadiusDip <= 0.25f)
        {
            return;
        }

        ID2D1PathGeometry starGeo = GetOrCreateUnitStar(context.Factory);
        float clampedActive = Math.Clamp(activeBlend, 0f, 1f);

        // 1. Active-only soft outer radial halo + tinted inner disc + delicate soft ring.
        // Weight by clampedActive^2 * masterAlpha^2 so a dark ring never appears before the star core lights!
        if (clampedActive > 0.004f && ringRadiusDip > 1f)
        {
            float effectAlpha = (clampedActive * clampedActive) * (masterAlpha * masterAlpha);
            float haloRadius = ringRadiusDip * 2.50f;

            GradientStop[] stops =
            [
                new GradientStop(0.00f, WithAlpha(haloColor, Math.Clamp(haloColor.A * 1.25f * effectAlpha, 0f, 1f))),
                new GradientStop(0.36f, WithAlpha(haloColor, haloColor.A * 0.72f * effectAlpha)),
                new GradientStop(0.66f, WithAlpha(haloColor, haloColor.A * 0.24f * effectAlpha)),
                new GradientStop(1.00f, new Color4(haloColor.R, haloColor.G, haloColor.B, 0f))
            ];

            using (ID2D1GradientStopCollection stopCollection = context.CreateGradientStopCollection(stops))
            {
                RadialGradientBrushProperties props = new(center, Vector2.Zero, haloRadius, haloRadius);
                using ID2D1RadialGradientBrush haloBrush = context.CreateRadialGradientBrush(props, stopCollection);
                context.FillEllipse(new Ellipse(center, haloRadius, haloRadius), haloBrush);
            }

            // Tinted dusty-rose inner circular disc
            Ellipse ringEllipse = new(center, ringRadiusDip, ringRadiusDip);
            using (ID2D1SolidColorBrush discBrush = context.CreateSolidColorBrush(
                WithAlpha(discColor, discColor.A * effectAlpha)))
            {
                context.FillEllipse(ringEllipse, discBrush);
            }

            // Subtle soft circular rim hugging the 4 star tips (never a harsh reticle)
            float ringStrokeWidth = Math.Clamp(ringRadiusDip * 0.048f, 0.85f, 1.25f);
            using (ID2D1SolidColorBrush ringBrush = context.CreateSolidColorBrush(
                WithAlpha(ringColor, ringColor.A * effectAlpha)))
            {
                context.DrawEllipse(ringEllipse, ringBrush, ringStrokeWidth);
            }
        }

        // 2. Crisp 4-point concave diamond star core
        Color4 blendedCore = LerpColor(inactiveCoreColor, activeCoreColor, clampedActive);
        blendedCore = WithAlpha(blendedCore, blendedCore.A * masterAlpha);

        Matrix3x2 previousTransform = context.Transform;
        context.Transform = Matrix3x2.CreateScale(starRadiusDip) *
                            Matrix3x2.CreateTranslation(center) *
                            previousTransform;
        try
        {
            using ID2D1SolidColorBrush starBrush = context.CreateSolidColorBrush(blendedCore);
            context.FillGeometry(starGeo, starBrush);
        }
        finally
        {
            context.Transform = previousTransform;
        }
    }

    private static Color4 WithAlpha(Color4 c, float alpha) =>
        new(c.R, c.G, c.B, Math.Clamp(alpha, 0f, 1f));

    private static Color4 LerpColor(Color4 a, Color4 b, float t) =>
        new(
            a.R + (b.R - a.R) * t,
            a.G + (b.G - a.G) * t,
            a.B + (b.B - a.B) * t,
            a.A + (b.A - a.A) * t);

    public void Dispose()
    {
        _unitStarGeometry?.Dispose();
        _unitStarGeometry = null;
        _cachedFactory = null;
    }
}
