using System.Numerics;
using Vortice.Direct2D1;
using Vortice.Mathematics;

namespace Afterlight.Rendering.Scenes.NativeThread;

/// <summary>
/// Builds crisp Direct2D vector path geometries for Native Design chat bubbles
/// (true semicircular pill ends unioned seamlessly with subtle lower-right outgoing or
/// lower-left incoming curved tails), inverted-teardrop map pins, and miniature caption icons.
/// </summary>
internal static class NativeThreadBubbleGeometry
{
    /// <summary>
    /// Creates a rounded pill/bubble geometry with an optional smooth native message tail
    /// at the lower-right (outgoing) or lower-left (incoming), using exact boolean union
    /// so both fill and 1px border trace a single seamless silhouette with round pill ends.
    /// </summary>
    public static ID2D1PathGeometry CreateBubblePath(
        ID2D1Factory factory,
        Rect bodyRect,
        float cornerRadius,
        bool isOutgoing,
        float tailAmount)
    {
        float w = MathF.Max(8f, bodyRect.Width);
        float h = MathF.Max(8f, bodyRect.Height);
        float r = Math.Clamp(cornerRadius, 4f, MathF.Min(w, h) * 0.5f);
        float tail = Math.Clamp(tailAmount, 0f, 1f);

        RoundedRectangle rr = new()
        {
            Rect = bodyRect,
            RadiusX = r,
            RadiusY = r
        };

        using ID2D1RoundedRectangleGeometry pillGeo = factory.CreateRoundedRectangleGeometry(rr);
        ID2D1PathGeometry resultPath = factory.CreatePathGeometry();

        if (tail <= 0.03f)
        {
            using ID2D1GeometrySink copySink = resultPath.Open();
            pillGeo.Simplify(GeometrySimplificationOption.CubicsAndLines, copySink);
            copySink.Close();
            return resultPath;
        }

        float scale = r / 30f;
        using ID2D1PathGeometry tailGeo = factory.CreatePathGeometry();
        using (ID2D1GeometrySink ts = tailGeo.Open())
        {
            ts.SetFillMode(FillMode.Winding);

            if (isOutgoing)
            {
                float right = bodyRect.Right;
                float bottom = bodyRect.Bottom;

                // Anchor inside the lower-right quadrant of the pill, sweep down-right to a crisp
                // native message beak tip below the pill baseline, and return smoothly into bottom.
                Vector2 innerAnchor = new(right - r * 0.92f, bottom - r * 0.48f);
                Vector2 upperSide = new(right - r * 0.09f, bottom - r * 0.44f);
                Vector2 tip = new(right + 3.4f * scale * tail, bottom + 5.8f * scale * tail);
                Vector2 bottomJoin = new(right - r * 0.72f, bottom - 0.6f * scale);

                ts.BeginFigure(innerAnchor, FigureBegin.Filled);
                ts.AddLine(upperSide);
                ts.AddBezier(new BezierSegment
                {
                    Point1 = new Vector2(right - r * 0.02f, bottom - r * 0.10f),
                    Point2 = new Vector2(right + 1.2f * scale * tail, bottom + 3.4f * scale * tail),
                    Point3 = tip
                });
                ts.AddBezier(new BezierSegment
                {
                    Point1 = new Vector2(right - 2.6f * scale * tail, bottom + 5.2f * scale * tail),
                    Point2 = new Vector2(right - r * 0.44f, bottom + 0.4f * scale),
                    Point3 = bottomJoin
                });
                ts.EndFigure(FigureEnd.Closed);
            }
            else
            {
                float left = bodyRect.Left;
                float bottom = bodyRect.Bottom;

                Vector2 innerAnchor = new(left + r * 0.92f, bottom - r * 0.48f);
                Vector2 bottomJoin = new(left + r * 0.70f, bottom - 0.6f * scale);
                Vector2 tip = new(left - 2.8f * scale * tail, bottom + 4.8f * scale * tail);
                Vector2 upperSide = new(left + r * 0.09f, bottom - r * 0.44f);

                ts.BeginFigure(innerAnchor, FigureBegin.Filled);
                ts.AddLine(bottomJoin);
                ts.AddBezier(new BezierSegment
                {
                    Point1 = new Vector2(left + r * 0.42f, bottom + 0.3f * scale),
                    Point2 = new Vector2(left + 2.2f * scale * tail, bottom + 4.4f * scale * tail),
                    Point3 = tip
                });
                ts.AddBezier(new BezierSegment
                {
                    Point1 = new Vector2(left - 1.0f * scale * tail, bottom + 2.8f * scale * tail),
                    Point2 = new Vector2(left + r * 0.02f, bottom - r * 0.10f),
                    Point3 = upperSide
                });
                ts.EndFigure(FigureEnd.Closed);
            }

            ts.Close();
        }

        using ID2D1GeometrySink unionSink = resultPath.Open();
        unionSink.SetFillMode(FillMode.Winding);
        pillGeo.CombineWithGeometry(tailGeo, CombineMode.Union, unionSink);
        unionSink.Close();
        return resultPath;
    }

    /// <summary>
    /// Creates an inverted-teardrop map pin geometry centered horizontally at <paramref name="headCenter"/>
    /// with circular head radius <paramref name="headRadius"/> and pointed tip at <paramref name="tipY"/>.
    /// </summary>
    public static ID2D1PathGeometry CreateMapPinPath(
        ID2D1Factory factory,
        Vector2 headCenter,
        float headRadius,
        float tipY)
    {
        float r = MathF.Max(4f, headRadius);
        float cx = headCenter.X;
        float cy = headCenter.Y;
        float actualTipY = MathF.Max(cy + r * 1.34f, tipY);

        ID2D1PathGeometry path = factory.CreatePathGeometry();
        using ID2D1GeometrySink sink = path.Open();
        sink.SetFillMode(FillMode.Winding);

        const float k = 0.55228475f;
        float rk = r * k;

        sink.BeginFigure(new Vector2(cx, cy - r), FigureBegin.Filled);

        sink.AddBezier(new BezierSegment
        {
            Point1 = new Vector2(cx + rk, cy - r),
            Point2 = new Vector2(cx + r, cy - rk),
            Point3 = new Vector2(cx + r, cy)
        });

        sink.AddBezier(new BezierSegment
        {
            Point1 = new Vector2(cx + r, cy + r * 0.62f),
            Point2 = new Vector2(cx + r * 0.34f, cy + (actualTipY - cy) * 0.76f),
            Point3 = new Vector2(cx, actualTipY)
        });

        sink.AddBezier(new BezierSegment
        {
            Point1 = new Vector2(cx - r * 0.34f, cy + (actualTipY - cy) * 0.76f),
            Point2 = new Vector2(cx - r, cy + r * 0.62f),
            Point3 = new Vector2(cx - r, cy)
        });

        sink.AddBezier(new BezierSegment
        {
            Point1 = new Vector2(cx - r, cy - rk),
            Point2 = new Vector2(cx - rk, cy - r),
            Point3 = new Vector2(cx, cy - r)
        });

        sink.EndFigure(FigureEnd.Closed);
        sink.Close();
        return path;
    }

    /// <summary>
    /// Draws the minimalist landmark/car silhouette glyph inside the circular map pin badge head.
    /// </summary>
    public static void DrawPinInnerBadgeGlyph(
        ID2D1DeviceContext context,
        Vector2 center,
        float scale,
        ID2D1SolidColorBrush brush)
    {
        float stroke = MathF.Max(1.15f, 1.55f * scale);

        RoundedRectangle body = new()
        {
            Rect = new Rect(center.X - 5.6f * scale, center.Y - 0.6f * scale, 11.2f * scale, 4.5f * scale),
            RadiusX = 1.5f * scale,
            RadiusY = 1.5f * scale
        };
        context.FillRoundedRectangle(body, brush);

        using ID2D1PathGeometry cabin = context.Factory.CreatePathGeometry();
        using (ID2D1GeometrySink sink = cabin.Open())
        {
            sink.BeginFigure(new Vector2(center.X - 4.1f * scale, center.Y - 0.4f * scale), FigureBegin.Hollow);
            sink.AddLine(new Vector2(center.X - 2.7f * scale, center.Y - 3.7f * scale));
            sink.AddLine(new Vector2(center.X + 2.7f * scale, center.Y - 3.7f * scale));
            sink.AddLine(new Vector2(center.X + 4.1f * scale, center.Y - 0.4f * scale));
            sink.EndFigure(FigureEnd.Open);
            sink.Close();
        }
        context.DrawGeometry(cabin, brush, stroke);

        context.DrawLine(
            new Vector2(center.X - 3.5f * scale, center.Y + 3.7f * scale),
            new Vector2(center.X - 3.5f * scale, center.Y + 5.3f * scale),
            brush,
            stroke);
        context.DrawLine(
            new Vector2(center.X + 3.5f * scale, center.Y + 3.7f * scale),
            new Vector2(center.X + 3.5f * scale, center.Y + 5.3f * scale),
            brush,
            stroke);
    }

    /// <summary>
    /// Draws the tiny muted pin-on-ground-ring glyph beside the place caption in the map card footer.
    /// </summary>
    public static void DrawCaptionPinGlyph(
        ID2D1DeviceContext context,
        Vector2 center,
        float scale,
        ID2D1SolidColorBrush brush)
    {
        float stroke = MathF.Max(1.05f, 1.3f * scale);

        Ellipse groundRing = new(new Vector2(center.X, center.Y + 3.9f * scale), 4.4f * scale, 1.6f * scale);
        context.DrawEllipse(groundRing, brush, stroke);

        context.DrawLine(
            new Vector2(center.X, center.Y - 1.2f * scale),
            new Vector2(center.X, center.Y + 3.5f * scale),
            brush,
            stroke);

        Ellipse head = new(new Vector2(center.X, center.Y - 3.1f * scale), 2.4f * scale, 2.4f * scale);
        context.FillEllipse(head, brush);
    }

    /// <summary>
    /// Draws a tiny minimalist audio-waveform glyph beside the caption of an AbstractCard.
    /// </summary>
    public static void DrawCaptionWaveformGlyph(
        ID2D1DeviceContext context,
        Vector2 center,
        float scale,
        ID2D1SolidColorBrush brush)
    {
        float stroke = MathF.Max(1.05f, 1.35f * scale);
        ReadOnlySpan<float> heights = [0.35f, 0.85f, 1.0f, 0.55f, 0.75f];
        float spacing = 2.4f * scale;
        float startX = center.X - spacing * 2f;

        for (int i = 0; i < heights.Length; i++)
        {
            float x = startX + i * spacing;
            float halfH = heights[i] * 4.4f * scale;
            context.DrawLine(new Vector2(x, center.Y - halfH), new Vector2(x, center.Y + halfH), brush, stroke);
        }
    }
}
