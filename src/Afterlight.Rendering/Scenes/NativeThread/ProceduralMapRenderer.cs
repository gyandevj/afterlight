using System.Globalization;
using System.Numerics;
using Afterlight.Core;
using Afterlight.Core.Motion;
using Afterlight.Rendering.Text;
using Vortice.Direct2D1;
using Vortice.DirectWrite;
using Vortice.Mathematics;

namespace Afterlight.Rendering.Scenes.NativeThread;

/// <summary>
/// Shared procedural 2.5D dark fictional map generator extracted from the former standalone
/// Map scene (Stage 4B, P-17 / P-30) and upgraded for <see cref="StyleId.NativeDesign"/>:
/// - Renders dark twilight bay/peninsula landmass, topographic contours, city blocks, oblique
///   2.5D street grid, glowing arterial highway, animated route polyline, drop-shadowed sky-blue
///   teardrop pin with squash-and-bounce spring drop, expanding ground pulse ring, and live ETA
///   countdown chip.
/// - 100% deterministic from <c>(songSeed, placeName)</c> with zero network or external tile calls.
/// </summary>
internal static class ProceduralMapRenderer
{
    public static void DrawProcedural25DMap(
        ID2D1DeviceContext context,
        TextLayoutCache textCache,
        Rect mapRect,
        uint seed,
        string placeName,
        float zoomProgress,
        float pinDropElapsedSec,
        double timeSeconds,
        float scale,
        float alpha,
        bool showEtaChip,
        bool reducedMotion)
    {
        if (mapRect.Width < 16f || mapRect.Height < 16f || alpha <= 0.004f)
        {
            return;
        }

        uint mapSeed = seed ^ HashPlace(placeName);
        var rng = new DeterministicRng(mapSeed);

        // Camera zoom-in easing (1.0 -> 1.24 when expanded map-pin card focuses in!)
        float zoom = reducedMotion ? 1.12f : 1.0f + 0.26f * MotionMath.Ease(Math.Clamp(zoomProgress, 0f, 1f), EasingKind.ExpoOut);
        Vector2 center = new(mapRect.Left + mapRect.Width * 0.5f, mapRect.Top + mapRect.Height * 0.50f);
        float driftX = reducedMotion ? 0f : MathF.Sin((float)(timeSeconds * 0.45) + rng.NextFloat(0f, 6f)) * 4f * scale;
        float driftY = reducedMotion ? 0f : MathF.Cos((float)(timeSeconds * 0.38)) * 2.5f * scale;
        Vector2 camCenter = center + new Vector2(driftX, driftY);

        Vector2 MapPt(float nx, float ny) =>
            new(camCenter.X + nx * mapRect.Width * 0.5f * zoom, camCenter.Y + ny * mapRect.Height * 0.5f * zoom);

        // 1. Deep nocturnal bay water gradient
        using (ID2D1GradientStopCollection waterStops = context.CreateGradientStopCollection(
        [
            new GradientStop { Position = 0f, Color = RgbaColor.FromHex("#0F1322").ToColor4(alpha) },
            new GradientStop { Position = 0.55f, Color = RgbaColor.FromHex("#151B30").ToColor4(alpha) },
            new GradientStop { Position = 1f, Color = RgbaColor.FromHex("#1A2038").ToColor4(alpha) }
        ]))
        using (ID2D1LinearGradientBrush waterBrush = context.CreateLinearGradientBrush(
            new LinearGradientBrushProperties
            {
                StartPoint = new Vector2(mapRect.Left, mapRect.Top),
                EndPoint = new Vector2(mapRect.Right, mapRect.Bottom)
            },
            waterStops))
        {
            context.FillRectangle(mapRect, waterBrush);
        }

        // 2. Organic peninsula / coastal landmass vs dense Midtown avenue grid based on city seed!
        bool isUrbanGridCity = (mapSeed & 1u) == 0u || placeName.Contains("Square", StringComparison.OrdinalIgnoreCase) || placeName.Contains("New York", StringComparison.OrdinalIgnoreCase);
        float coastShift = rng.NextFloat(-0.18f, 0.18f);
        using ID2D1SolidColorBrush brush = context.CreateSolidColorBrush(RgbaColor.FromHex("#212438").ToColor4(alpha));

        if (isUrbanGridCity)
        {
            // Dense urban metropolis landmass with central park emerald-slate oasis & river edge on left
            brush.Color = RgbaColor.FromHex("#1D2032").ToColor4(alpha);
            context.FillRectangle(new Rect(mapRect.Left + mapRect.Width * 0.14f, mapRect.Top, mapRect.Width * 0.86f, mapRect.Height), brush);

            // Central Park dark-emerald slate plaza
            brush.Color = RgbaColor.FromHex("#182E29").ToColor4(0.88f * alpha);
            context.FillRoundedRectangle(new RoundedRectangle
            {
                Rect = new Rect(MapPt(0.18f, -0.78f).X, MapPt(0.18f, -0.78f).Y, mapRect.Width * 0.28f * zoom, mapRect.Height * 0.36f * zoom),
                RadiusX = 8f * scale,
                RadiusY = 8f * scale
            }, brush);
        }
        else
        {
            using (ID2D1PathGeometry land = context.Factory.CreatePathGeometry())
            {
                using (ID2D1GeometrySink sink = land.Open())
                {
                    sink.BeginFigure(MapPt(-1.35f, 1.35f), FigureBegin.Filled);
                    sink.AddLine(MapPt(-1.35f, -0.35f + coastShift));
                    sink.AddBezier(new BezierSegment
                    {
                        Point1 = MapPt(-0.65f, -0.58f + coastShift),
                        Point2 = MapPt(-0.10f, -0.82f - coastShift * 0.6f),
                        Point3 = MapPt(0.45f, -0.52f + coastShift * 0.4f)
                    });
                    sink.AddBezier(new BezierSegment
                    {
                        Point1 = MapPt(0.85f, -0.30f),
                        Point2 = MapPt(1.05f, 0.15f),
                        Point3 = MapPt(1.35f, 0.48f)
                    });
                    sink.AddLine(MapPt(1.35f, 1.35f));
                    sink.EndFigure(FigureEnd.Closed);
                    sink.Close();
                }
                context.FillGeometry(land, brush);
            }

            // Topographic elevation terraces
            brush.Color = RgbaColor.FromHex("#282C44").ToColor4(0.88f * alpha);
            context.FillEllipse(new Ellipse(MapPt(-0.22f + coastShift * 0.4f, 0.12f), mapRect.Width * 0.42f * zoom, mapRect.Height * 0.34f * zoom), brush);
            brush.Color = RgbaColor.FromHex("#2F3452").ToColor4(0.65f * alpha);
            context.FillEllipse(new Ellipse(MapPt(0.28f, 0.35f), mapRect.Width * 0.34f * zoom, mapRect.Height * 0.26f * zoom), brush);

            // Waterfront piers along top-right coastline
            brush.Color = RgbaColor.FromHex("#333856").ToColor4(0.85f * alpha);
            for (int p = 0; p < 5; p++)
            {
                float px = -0.55f + p * 0.24f;
                float py = -0.58f + MathF.Abs(px) * 0.18f + coastShift * 0.5f;
                Vector2 a = MapPt(px, py);
                Vector2 b = MapPt(px + 0.04f, py - 0.14f);
                context.DrawLine(a, b, brush, MathF.Max(2.2f, 5.5f * scale));
            }
        }

        // 3. 2.5D perspective-tilted urban city blocks (extruded dark plinths with top highlight)
        for (int i = 0; i < 18; i++)
        {
            float bx = rng.NextFloat(-0.92f, 0.86f);
            float by = rng.NextFloat(-0.42f, 0.86f);
            float bw = rng.NextFloat(0.10f, 0.22f) * mapRect.Width * 0.5f * zoom;
            float bh = rng.NextFloat(0.09f, 0.19f) * mapRect.Height * 0.5f * zoom;
            Vector2 bc = MapPt(bx, by);
            float extrude = (3.0f + (i % 3) * 2.2f) * scale;

            // Shadow/base face
            brush.Color = RgbaColor.FromHex("#141726").ToColor4(0.70f * alpha);
            context.FillRectangle(new Rect(bc.X - bw * 0.5f + extrude * 0.6f, bc.Y - bh * 0.5f + extrude, bw, bh), brush);

            // Extruded roof slab
            brush.Color = (i % 2 == 0 ? RgbaColor.FromHex("#2B304A") : RgbaColor.FromHex("#242840")).ToColor4(0.92f * alpha);
            Rect roof = new(bc.X - bw * 0.5f, bc.Y - bh * 0.5f, bw, bh);
            context.FillRectangle(roof, brush);
            brush.Color = RgbaColor.FromHex("#4B5580").ToColor4(0.28f * alpha);
            context.DrawRectangle(roof, brush, MathF.Max(0.7f, 0.9f * scale));
        }

        // 4. Crisp 2.5D street grid (slightly oblique perspective lines)
        brush.Color = RgbaColor.FromHex("#485078").ToColor4(0.36f * alpha);
        float gridStroke = MathF.Max(0.8f, 1.05f * scale);
        for (int gx = -5; gx <= 5; gx++)
        {
            float nx = gx * 0.22f;
            context.DrawLine(MapPt(nx - 0.14f, -1.1f), MapPt(nx + 0.18f, 1.15f), brush, gridStroke);
        }
        for (int gy = -4; gy <= 4; gy++)
        {
            float ny = gy * 0.24f;
            context.DrawLine(MapPt(-1.15f, ny + 0.08f), MapPt(1.15f, ny - 0.06f), brush, gridStroke);
        }

        // 5. Glowing ochre-gold arterial avenue + periwinkle route polyline to the pin
        Vector2 pinGround = MapPt(0f, 0.02f);
        using (ID2D1PathGeometry arterial = context.Factory.CreatePathGeometry())
        {
            using (ID2D1GeometrySink sink = arterial.Open())
            {
                sink.BeginFigure(MapPt(-1.15f, 0.56f), FigureBegin.Hollow);
                sink.AddBezier(new BezierSegment
                {
                    Point1 = MapPt(-0.48f, 0.34f),
                    Point2 = MapPt(0.12f, -0.18f),
                    Point3 = MapPt(1.15f, -0.34f)
                });
                sink.EndFigure(FigureEnd.Open);
                sink.Close();
            }

            brush.Color = RgbaColor.FromHex("#6B5232").ToColor4(0.68f * alpha);
            context.DrawGeometry(arterial, brush, MathF.Max(3.0f, 6.2f * scale));
            brush.Color = RgbaColor.FromHex("#A58454").ToColor4(0.82f * alpha);
            context.DrawGeometry(arterial, brush, MathF.Max(1.6f, 2.8f * scale));
        }

        // Luminous active periwinkle navigation route curving straight into the pin!
        using (ID2D1PathGeometry route = context.Factory.CreatePathGeometry())
        {
            using (ID2D1GeometrySink sink = route.Open())
            {
                sink.BeginFigure(MapPt(-0.78f, 0.68f), FigureBegin.Hollow);
                sink.AddBezier(new BezierSegment
                {
                    Point1 = MapPt(-0.42f, 0.46f),
                    Point2 = MapPt(-0.22f, 0.16f),
                    Point3 = pinGround
                });
                sink.EndFigure(FigureEnd.Open);
                sink.Close();
            }

            brush.Color = RgbaColor.FromHex("#5B82FF").ToColor4(0.32f * alpha);
            context.DrawGeometry(route, brush, MathF.Max(4.5f, 10.5f * scale));
            brush.Color = RgbaColor.FromHex("#8AA4FF").ToColor4(0.95f * alpha);
            context.DrawGeometry(route, brush, MathF.Max(1.8f, 3.6f * scale));
        }

        // Origin blue dot on route start
        Vector2 startDot = MapPt(-0.78f, 0.68f);
        brush.Color = RgbaColor.FromHex("#7B93FF").ToColor4(0.92f * alpha);
        context.FillEllipse(new Ellipse(startDot, 4.5f * scale, 4.5f * scale), brush);
        brush.Color = RgbaColor.White.ToColor4(0.95f * alpha);
        context.FillEllipse(new Ellipse(startDot, 2.0f * scale, 2.0f * scale), brush);

        // 6. Expanding ground radar pulse rings under the pin
        float pulsePhase = reducedMotion ? 0.35f : (float)((timeSeconds * 0.72) % 1.0);
        float ringR = (10f + pulsePhase * 34f) * scale;
        float ringA = (1f - pulsePhase) * 0.58f * alpha;
        brush.Color = RgbaColor.FromHex("#7B93FF").ToColor4(ringA * 0.35f);
        context.FillEllipse(new Ellipse(pinGround, ringR, ringR * 0.52f), brush);
        brush.Color = RgbaColor.FromHex("#9AB0FF").ToColor4(ringA);
        context.DrawEllipse(new Ellipse(pinGround, ringR, ringR * 0.52f), brush, MathF.Max(1.0f, 1.5f * scale));

        // 7. Squash-and-bounce spring teardrop pin!
        float dropT = reducedMotion ? 1f : Math.Clamp(pinDropElapsedSec / 0.52f, 0f, 1f);
        float bounceY;
        float squashX = 1f;
        float squashY = 1f;
        if (dropT < 0.55f)
        {
            float u = dropT / 0.55f;
            bounceY = -(1f - u * u) * 34f * scale;
        }
        else
        {
            float u = (dropT - 0.55f) / 0.45f;
            float damp = MathF.Exp(-u * 4.5f) * MathF.Sin(u * MathF.PI * 2.2f);
            bounceY = -MathF.Abs(damp) * 10f * scale;
            squashX = 1f + damp * 0.18f;
            squashY = 1f - damp * 0.16f;
        }

        // Ground shadow ellipse
        float shadowScale = Math.Clamp(1f + bounceY / (60f * scale), 0.5f, 1.15f);
        brush.Color = new Color4(0.02f, 0.03f, 0.06f, 0.62f * alpha);
        context.FillEllipse(new Ellipse(pinGround + new Vector2(0f, 2f * scale), 12f * scale * shadowScale, 5.0f * scale * shadowScale), brush);

        DrawTeardropPin(context, pinGround + new Vector2(0f, bounceY), 16.5f * scale, squashX, squashY, alpha);

        // 8. Optional live ETA countdown chip in upper-right corner of map!
        if (showEtaChip)
        {
            int etaMin = Math.Clamp(4 - (int)(Math.Max(0f, pinDropElapsedSec) * 0.25f), 2, 6);
            string etaText = string.Format(CultureInfo.InvariantCulture, "{0} min  ·  0.{1} mi", etaMin, 6 + (int)(mapSeed % 4));
            float etaFont = Math.Clamp(12.5f * scale, 5.5f, 16f);
            (IDWriteTextLayout etaL, TextMeasurement etaM) = textCache.GetMeasuredLayout(
                etaText, "Inter", etaFont, mapRect.Width * 0.55f, 64f, FontWeight.SemiBold, wordWrapping: WordWrapping.NoWrap);

            float padX = 11f * scale;
            float padY = 5.5f * scale;
            float pillW = etaM.WidthDip + padX * 2f + 12f * scale;
            float pillH = etaM.HeightDip + padY * 2f;
            Rect pill = new(mapRect.Right - pillW - 14f * scale, mapRect.Top + 12f * scale, pillW, pillH);
            RoundedRectangle pillRr = new() { Rect = pill, RadiusX = pillH * 0.5f, RadiusY = pillH * 0.5f };

            brush.Color = RgbaColor.FromHex("#11131E").ToColor4(0.90f * alpha);
            context.FillRoundedRectangle(pillRr, brush);
            brush.Color = RgbaColor.FromHex("#7B93FF").ToColor4(0.55f * alpha);
            context.DrawRoundedRectangle(pillRr, brush, MathF.Max(0.9f, 1.1f * scale));

            // Green live navigation dot inside ETA chip
            brush.Color = RgbaColor.FromHex("#2FE07A").ToColor4(0.95f * alpha);
            context.FillEllipse(new Ellipse(new Vector2(pill.Left + 10f * scale, pill.Top + pill.Height * 0.5f), 3.4f * scale, 3.4f * scale), brush);

            brush.Color = RgbaColor.FromHex("#F2F2F7").ToColor4(0.96f * alpha);
            context.DrawTextLayout(new Vector2(pill.Left + 18f * scale, pill.Top + (pill.Height - etaM.HeightDip) * 0.5f), etaL, brush, DrawTextOptions.None);
        }
    }

    private static void DrawTeardropPin(
        ID2D1DeviceContext context,
        Vector2 tipPos,
        float radius,
        float squashX,
        float squashY,
        float alpha)
    {
        Matrix3x2 prev = context.Transform;
        context.Transform = Matrix3x2.CreateScale(squashX, squashY, tipPos) * prev;

        Vector2 headCenter = tipPos + new Vector2(0f, -radius * 1.48f);
        using ID2D1PathGeometry pin = context.Factory.CreatePathGeometry();
        using (ID2D1GeometrySink sink = pin.Open())
        {
            sink.BeginFigure(tipPos, FigureBegin.Filled);
            sink.AddBezier(new BezierSegment
            {
                Point1 = tipPos + new Vector2(-radius * 0.72f, -radius * 0.58f),
                Point2 = headCenter + new Vector2(-radius, radius * 0.45f),
                Point3 = headCenter + new Vector2(-radius, 0f)
            });
            sink.AddArc(new ArcSegment
            {
                Point = headCenter + new Vector2(radius, 0f),
                Size = new Size(radius, radius),
                RotationAngle = 0f,
                SweepDirection = SweepDirection.Clockwise,
                ArcSize = ArcSize.Small
            });
            sink.AddBezier(new BezierSegment
            {
                Point1 = headCenter + new Vector2(radius, radius * 0.45f),
                Point2 = tipPos + new Vector2(radius * 0.72f, -radius * 0.58f),
                Point3 = tipPos
            });
            sink.EndFigure(FigureEnd.Closed);
            sink.Close();
        }

        using ID2D1GradientStopCollection stops = context.CreateGradientStopCollection(
        [
            new GradientStop { Position = 0f, Color = RgbaColor.FromHex("#8CA4FF").ToColor4(alpha) },
            new GradientStop { Position = 1f, Color = RgbaColor.FromHex("#3F6BF5").ToColor4(alpha) }
        ]);
        using ID2D1LinearGradientBrush grad = context.CreateLinearGradientBrush(
            new LinearGradientBrushProperties
            {
                StartPoint = headCenter - new Vector2(0f, radius),
                EndPoint = tipPos
            },
            stops);
        context.FillGeometry(pin, grad);

        using ID2D1SolidColorBrush b = context.CreateSolidColorBrush(RgbaColor.FromHex("#DCE6FF").ToColor4(0.75f * alpha));
        context.DrawGeometry(pin, b, MathF.Max(1.0f, radius * 0.08f));

        b.Color = RgbaColor.White.ToColor4(0.95f * alpha);
        context.FillEllipse(new Ellipse(headCenter, radius * 0.38f, radius * 0.38f), b);

        context.Transform = prev;
    }

    private static uint HashPlace(string place)
    {
        uint h = 2166136261u;
        if (!string.IsNullOrEmpty(place))
        {
            for (int i = 0; i < place.Length; i++)
            {
                h ^= char.ToLowerInvariant(place[i]);
                h *= 16777619u;
            }
        }
        return h;
    }
}
