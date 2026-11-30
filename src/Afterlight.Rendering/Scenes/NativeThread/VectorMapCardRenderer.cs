using System.Numerics;
using Afterlight.Core;
using Afterlight.Rendering.Text;
using Vortice.Direct2D1;
using Vortice.DirectWrite;
using Vortice.Mathematics;

namespace Afterlight.Rendering.Scenes.NativeThread;

/// <summary>
/// Renders integrated rounded attachment cards inside the Native Design message thread:
/// - <see cref="AttachmentKind.LocationMap"/>: dark twilight slate-navy vector map header
///   (water body, Embarcadero-style piers, subtle city blocks &amp; street grid, warm ochre arterial
///   road bend, centered sky-blue teardrop pin badge, and subtle animated pulse ring) above a
///   warm dark-brown footer holding the timed lyric and muted place caption + pin glyph.
/// - <see cref="AttachmentKind.AbstractCard"/>: original non-location harmonic waveform header
///   above the warm dark-brown lyric + caption footer.
/// </summary>
internal static class VectorMapCardRenderer
{
    public static void RenderAttachmentCard(
        ID2D1DeviceContext context,
        TextLayoutCache textCache,
        ThreadItemPlan item,
        Rect cardRect,
        float itemAlpha,
        float activeGlow,
        double timeSeconds,
        bool reducedMotion,
        Action<ID2D1DeviceContext, Vector2, float> drawTimedLyricCallback)
    {
        if (itemAlpha <= 0.003f)
        {
            return;
        }

        float scale = item.CornerRadiusDip / 18.0f;
        RoundedRectangle outerRounded = new()
        {
            Rect = cardRect,
            RadiusX = item.CornerRadiusDip,
            RadiusY = item.CornerRadiusDip
        };

        using ID2D1RoundedRectangleGeometry cardClipGeo = context.Factory.CreateRoundedRectangleGeometry(outerRounded);

        // Clip header + footer cleanly to the rounded card silhouette
        LayerParameters1 clipParams = new()
        {
            ContentBounds = cardRect,
            GeometricMask = cardClipGeo,
            MaskAntialiasMode = AntialiasMode.PerPrimitive,
            MaskTransform = Matrix3x2.Identity,
            Opacity = itemAlpha,
            OpacityBrush = null,
            LayerOptions = LayerOptions1.None
        };

        context.PushLayer(clipParams, null!);
        try
        {
            Rect headerRect = new(cardRect.Left, cardRect.Top, cardRect.Width, item.HeaderHeightDip);
            Rect footerRect = new(cardRect.Left, cardRect.Top + item.HeaderHeightDip, cardRect.Width, cardRect.Height - item.HeaderHeightDip);

            if (item.AttachmentKind == AttachmentKind.LocationMap)
            {
                DrawVectorLocationMapHeader(context, item, headerRect, scale, timeSeconds, reducedMotion);
            }
            else
            {
                DrawAbstractWaveformHeader(context, item, headerRect, scale, timeSeconds, reducedMotion);
            }

            // Lower warm dark-brown footer (#2A190F)
            using ID2D1SolidColorBrush footerBrush = context.CreateSolidColorBrush(NativeThreadPalette.CardFooterFill.ToColor4());
            context.FillRectangle(footerRect, footerBrush);

            // Subtle 1px horizontal divider between map header and footer
            using ID2D1SolidColorBrush seamBrush = context.CreateSolidColorBrush(NativeThreadPalette.CardSeamLine.ToColor4());
            float seamY = footerRect.Top;
            context.DrawLine(
                new Vector2(cardRect.Left, seamY),
                new Vector2(cardRect.Right, seamY),
                seamBrush,
                MathF.Max(1.0f, 1.0f * scale));

            // Timed word-by-word lyric inside footer (drawn with opacity 1.0 inside our itemAlpha layer)
            Vector2 lyricOrigin = new(
                cardRect.Left + item.PaddingXDip - item.TextLeftOffsetDip,
                cardRect.Top + item.PaddingTopDip);
            drawTimedLyricCallback(context, lyricOrigin, 1.0f);

            // Place / note caption row with tiny vector icon below lyric
            DrawFooterCaption(context, textCache, item, cardRect, scale);
        }
        finally
        {
            context.PopLayer();
        }

        // Crisp 1px outer card border definition
        RgbaColor borderCol = RgbaColor.Lerp(
            NativeThreadPalette.CardOuterBorder,
            NativeThreadPalette.IncomingBorderActive,
            activeGlow * 0.65f);
        using ID2D1SolidColorBrush borderBrush = context.CreateSolidColorBrush(borderCol.ToColor4(itemAlpha));
        context.DrawRoundedRectangle(outerRounded, borderBrush, MathF.Max(1.0f, 1.05f * scale));
    }

    private static void DrawVectorLocationMapHeader(
        ID2D1DeviceContext context,
        ThreadItemPlan item,
        Rect headerRect,
        float scale,
        double timeSeconds,
        bool reducedMotion)
    {
        float x0 = headerRect.Left;
        float y0 = headerRect.Top;
        float w = headerRect.Width;
        float h = headerRect.Height;

        int routeSeed = item.Attachment?.RouteSeed ?? 415;
        DeterministicRng rng = new((uint)routeSeed, item.Text, item.SourceLineIndex, salt: 0x4D4150);

        // Slight deterministic geometric variation for non-415 seeds while keeping 415 iconic
        float seedShiftX = routeSeed == 415 ? 0f : rng.NextFloat(-0.04f, 0.04f) * w;
        float seedTilt = routeSeed == 415 ? 0f : rng.NextFloat(-0.03f, 0.03f) * h;

        // 1. Deep bay water background gradient (#181626 -> #1F1D30)
        using ID2D1GradientStopCollection waterStops = context.CreateGradientStopCollection(
        [
            new GradientStop { Position = 0f, Color = NativeThreadPalette.MapWaterDeep.ToColor4() },
            new GradientStop { Position = 1f, Color = NativeThreadPalette.MapWaterShallow.ToColor4() }
        ]);
        using ID2D1LinearGradientBrush waterBrush = context.CreateLinearGradientBrush(
            new LinearGradientBrushProperties
            {
                StartPoint = new Vector2(x0 + w * 0.65f, y0),
                EndPoint = new Vector2(x0 + w * 0.20f, y0 + h)
            },
            waterStops);
        context.FillRectangle(headerRect, waterBrush);

        // 2. Main peninsula / hillside land polygon occupying left, lower-center, and lower-right waterfront
        using ID2D1SolidColorBrush landBrush = context.CreateSolidColorBrush(NativeThreadPalette.MapLandBase.ToColor4());
        using ID2D1SolidColorBrush elevatedLandBrush = context.CreateSolidColorBrush(NativeThreadPalette.MapLandElevated.ToColor4());
        using ID2D1PathGeometry landGeo = context.Factory.CreatePathGeometry();
        using (ID2D1GeometrySink sink = landGeo.Open())
        {
            sink.BeginFigure(new Vector2(x0 - 2f, y0 - 2f), FigureBegin.Filled);
            sink.AddLine(new Vector2(x0 + w * 0.56f + seedShiftX, y0 - 2f));
            sink.AddBezier(new BezierSegment
            {
                Point1 = new Vector2(x0 + w * 0.60f + seedShiftX, y0 + h * 0.30f + seedTilt),
                Point2 = new Vector2(x0 + w * 0.67f + seedShiftX, y0 + h * 0.58f),
                Point3 = new Vector2(x0 + w * 0.76f, y0 + h * 0.66f)
            });
            // Waterfront Embarcadero-like diagonal sweep to right edge
            sink.AddLine(new Vector2(x0 + w + 2f, y0 + h * 0.52f + seedTilt));
            sink.AddLine(new Vector2(x0 + w + 2f, y0 + h + 2f));
            sink.AddLine(new Vector2(x0 - 2f, y0 + h + 2f));
            sink.EndFigure(FigureEnd.Closed);
            sink.Close();
        }
        context.FillGeometry(landGeo, landBrush);

        // Elevated hillside contour patch on left-center (Telegraph Hill crest)
        using ID2D1PathGeometry hillGeo = context.Factory.CreatePathGeometry();
        using (ID2D1GeometrySink sink = hillGeo.Open())
        {
            sink.BeginFigure(new Vector2(x0 + w * 0.08f, y0 + h), FigureBegin.Filled);
            sink.AddBezier(new BezierSegment
            {
                Point1 = new Vector2(x0 + w * 0.14f, y0 + h * 0.28f),
                Point2 = new Vector2(x0 + w * 0.44f, y0 + h * 0.24f),
                Point3 = new Vector2(x0 + w * 0.58f, y0 + h)
            });
            sink.EndFigure(FigureEnd.Closed);
            sink.Close();
        }
        context.FillGeometry(hillGeo, elevatedLandBrush);

        // 3. Broad architectural waterfront pier blocks along the lower-right shoreline into the dark bay
        // (matching the right-side waterfront blocks in zoom_thread_reel_07.30s.png)
        using ID2D1SolidColorBrush pierBrush = context.CreateSolidColorBrush(NativeThreadPalette.MapBlockLight.ToColor4());
        Vector2 shoreA = new(x0 + w * 0.72f, y0 + h * 0.71f);
        Vector2 shoreB = new(x0 + w * 0.99f, y0 + h * 0.55f);
        Vector2 along = Vector2.Normalize(shoreB - shoreA);
        Vector2 intoBay = new(-along.Y, along.X);
        if (intoBay.Y > 0f)
        {
            intoBay = -intoBay;
        }

        ReadOnlySpan<float> pierPositions = [0.16f, 0.48f, 0.80f];
        ReadOnlySpan<float> pierLengths = [20f, 25f, 18f];
        ReadOnlySpan<float> pierHalfWidths = [6.8f, 7.8f, 6.2f];
        for (int p = 0; p < pierPositions.Length; p++)
        {
            Vector2 basePt = Vector2.Lerp(shoreA, shoreB, pierPositions[p]);
            float pLen = pierLengths[p] * scale;
            float pHalfW = pierHalfWidths[p] * scale;
            Vector2 p0 = basePt - along * pHalfW;
            Vector2 p1 = basePt + along * pHalfW;
            Vector2 p2 = p1 + intoBay * pLen;
            Vector2 p3 = p0 + intoBay * pLen;

            using ID2D1PathGeometry pierGeo = context.Factory.CreatePathGeometry();
            using (ID2D1GeometrySink sink = pierGeo.Open())
            {
                sink.BeginFigure(p0, FigureBegin.Filled);
                sink.AddLine(p1);
                sink.AddLine(p2);
                sink.AddLine(p3);
                sink.EndFigure(FigureEnd.Closed);
                sink.Close();
            }
            context.FillGeometry(pierGeo, pierBrush);
        }

        // 4. Subtle tilted city block footprints aligned to the street grid & minor street hairlines
        using ID2D1SolidColorBrush blockDarkBrush = context.CreateSolidColorBrush(NativeThreadPalette.MapBlockDark.ToColor4());
        ReadOnlySpan<(float rx, float ry, float rw, float rh)> blocks =
        [
            (0.03f, 0.14f, 0.08f, 0.18f),
            (0.03f, 0.41f, 0.08f, 0.21f),
            (0.17f, 0.10f, 0.13f, 0.19f),
            (0.18f, 0.37f, 0.13f, 0.23f),
            (0.35f, 0.10f, 0.09f, 0.18f),
            (0.19f, 0.70f, 0.16f, 0.22f),
            (0.39f, 0.72f, 0.14f, 0.20f)
        ];
        foreach (var (rx, ry, rw, rh) in blocks)
        {
            float bx = x0 + w * rx;
            float by = y0 + h * ry;
            float bw = w * rw;
            float bh = h * rh;
            float skewY = -bw * 0.06f;
            float skewX = bh * 0.08f;

            using ID2D1PathGeometry blk = context.Factory.CreatePathGeometry();
            using (ID2D1GeometrySink sink = blk.Open())
            {
                sink.BeginFigure(new Vector2(bx, by), FigureBegin.Filled);
                sink.AddLine(new Vector2(bx + bw, by + skewY));
                sink.AddLine(new Vector2(bx + bw + skewX, by + bh + skewY));
                sink.AddLine(new Vector2(bx + skewX, by + bh));
                sink.EndFigure(FigureEnd.Closed);
                sink.Close();
            }
            context.FillGeometry(blk, blockDarkBrush);
        }

        using ID2D1SolidColorBrush streetBrush = context.CreateSolidColorBrush(NativeThreadPalette.MapMinorStreet.ToColor4());
        float minorStroke = MathF.Max(0.9f, 1.15f * scale);

        // Horizontal/slight-diagonal minor streets
        context.DrawLine(new Vector2(x0, y0 + h * 0.35f), new Vector2(x0 + w * 0.62f, y0 + h * 0.31f), streetBrush, minorStroke);
        context.DrawLine(new Vector2(x0, y0 + h * 0.66f), new Vector2(x0 + w * 0.74f, y0 + h * 0.62f), streetBrush, minorStroke);
        // Vertical minor cross streets
        context.DrawLine(new Vector2(x0 + w * 0.32f, y0), new Vector2(x0 + w * 0.36f, y0 + h), streetBrush, minorStroke);
        context.DrawLine(new Vector2(x0 + w * 0.48f, y0), new Vector2(x0 + w * 0.63f, y0 + h), streetBrush, minorStroke);

        // Subtle ferry / bridge route arc across bay water
        using ID2D1SolidColorBrush arcBrush = context.CreateSolidColorBrush(NativeThreadPalette.MapContourArc.ToColor4());
        using ID2D1PathGeometry ferryArc = context.Factory.CreatePathGeometry();
        using (ID2D1GeometrySink sink = ferryArc.Open())
        {
            sink.BeginFigure(new Vector2(x0, y0 + h * 0.26f), FigureBegin.Hollow);
            sink.AddBezier(new BezierSegment
            {
                Point1 = new Vector2(x0 + w * 0.36f, y0 + h * 0.22f),
                Point2 = new Vector2(x0 + w * 0.68f, y0 + h * 0.16f),
                Point3 = new Vector2(x0 + w, y0 + h * 0.22f)
            });
            sink.EndFigure(FigureEnd.Open);
            sink.Close();
        }
        context.DrawGeometry(ferryArc, arcBrush, MathF.Max(0.8f, 1.0f * scale));

        // Crisp shoreline highlight
        using ID2D1SolidColorBrush shoreBrush = context.CreateSolidColorBrush(NativeThreadPalette.MapShoreline.ToColor4());
        context.DrawLine(
            new Vector2(x0 + w * 0.56f + seedShiftX, y0),
            new Vector2(x0 + w * 0.74f, y0 + h * 0.67f),
            shoreBrush,
            MathF.Max(0.9f, 1.05f * scale));

        // 5. Warm ochre/tan arterial roads (left north-south avenue + diagonal street bend & Embarcadero boulevard)
        using ID2D1SolidColorBrush artCasingBrush = context.CreateSolidColorBrush(NativeThreadPalette.MapArterialCasing.ToColor4());
        using ID2D1SolidColorBrush artFillBrush = context.CreateSolidColorBrush(NativeThreadPalette.MapArterialFill.ToColor4());
        using ID2D1SolidColorBrush artHiBrush = context.CreateSolidColorBrush(NativeThreadPalette.MapArterialHighlight.ToColor4());

        // Left vertical arterial avenue (matches left ochre road in zoom_thread_reel_07.30s.png)
        using ID2D1PathGeometry leftAvenue = context.Factory.CreatePathGeometry();
        using (ID2D1GeometrySink sink = leftAvenue.Open())
        {
            sink.BeginFigure(new Vector2(x0 + w * 0.135f, y0 - 2f), FigureBegin.Hollow);
            sink.AddBezier(new BezierSegment
            {
                Point1 = new Vector2(x0 + w * 0.140f, y0 + h * 0.38f),
                Point2 = new Vector2(x0 + w * 0.128f, y0 + h * 0.72f),
                Point3 = new Vector2(x0 + w * 0.132f, y0 + h + 2f)
            });
            sink.EndFigure(FigureEnd.Open);
            sink.Close();
        }
        context.DrawGeometry(leftAvenue, artCasingBrush, 7.6f * scale);
        context.DrawGeometry(leftAvenue, artFillBrush, 5.4f * scale);
        context.DrawGeometry(leftAvenue, artHiBrush, 1.1f * scale);

        // Sweeping arterial road that bends beneath the centered pin and runs diagonally along the right waterfront
        using ID2D1PathGeometry bendArterial = context.Factory.CreatePathGeometry();
        using (ID2D1GeometrySink sink = bendArterial.Open())
        {
            sink.BeginFigure(new Vector2(x0 + w * 0.43f + seedShiftX * 0.5f, y0 - 2f), FigureBegin.Hollow);
            sink.AddBezier(new BezierSegment
            {
                Point1 = new Vector2(x0 + w * 0.46f, y0 + h * 0.48f),
                Point2 = new Vector2(x0 + w * 0.52f, y0 + h * 0.76f),
                Point3 = new Vector2(x0 + w * 0.65f, y0 + h * 0.86f)
            });
            sink.AddBezier(new BezierSegment
            {
                Point1 = new Vector2(x0 + w * 0.76f, y0 + h * 0.94f),
                Point2 = new Vector2(x0 + w * 0.88f, y0 + h * 0.74f),
                Point3 = new Vector2(x0 + w + 4f, y0 + h * 0.62f + seedTilt)
            });
            sink.EndFigure(FigureEnd.Open);
            sink.Close();
        }
        context.DrawGeometry(bendArterial, artCasingBrush, 8.8f * scale);
        context.DrawGeometry(bendArterial, artFillBrush, 6.2f * scale);
        context.DrawGeometry(bendArterial, artHiBrush, 1.2f * scale);

        // 6. Centered circular/teardrop pin badge + subtle animated ground pulse ring
        Vector2 pinTip = new(x0 + w * 0.49f, y0 + h * 0.69f);
        float headRadius = 17.5f * scale;
        Vector2 headCenter = new(pinTip.X, pinTip.Y - headRadius * 1.48f);

        // Subtle permanent ground target ring + animated pulse ring around the pin target
        using (ID2D1SolidColorBrush baseRingBrush = context.CreateSolidColorBrush(NativeThreadPalette.MapPinPulse.ToColor4(0.30f)))
        {
            context.DrawEllipse(new Ellipse(pinTip, 12.5f * scale, 5.8f * scale), baseRingBrush, MathF.Max(1.0f, 1.25f * scale));
        }

        if (!reducedMotion)
        {
            double localT = Math.Max(0.0, timeSeconds - item.StartSeconds);
            float cycle = (float)((localT / 1.75) % 1.0);
            float pulseRadiusX = (10f + cycle * 28f) * scale;
            float pulseRadiusY = pulseRadiusX * 0.48f;
            float pulseAlpha = (1f - cycle) * (1.05f - 0.55f * cycle) * 0.58f;

            if (pulseAlpha > 0.015f)
            {
                using ID2D1SolidColorBrush pulseFill = context.CreateSolidColorBrush(NativeThreadPalette.MapPinPulse.ToColor4(pulseAlpha * 0.26f));
                using ID2D1SolidColorBrush pulseStroke = context.CreateSolidColorBrush(NativeThreadPalette.MapPinPulse.ToColor4(pulseAlpha));
                Ellipse pulseEllipse = new(pinTip, pulseRadiusX, pulseRadiusY);
                context.FillEllipse(pulseEllipse, pulseFill);
                context.DrawEllipse(pulseEllipse, pulseStroke, MathF.Max(1.1f, 1.5f * scale));
            }

            float haloBreath = 0.16f + 0.07f * MathF.Sin((float)(localT * Math.PI * 1.2));
            using ID2D1SolidColorBrush headHalo = context.CreateSolidColorBrush(NativeThreadPalette.MapPinPulse.ToColor4(haloBreath));
            context.FillEllipse(new Ellipse(headCenter, headRadius * 1.45f, headRadius * 1.45f), headHalo);
        }

        // Pin ground shadow
        using ID2D1SolidColorBrush shadowBrush = context.CreateSolidColorBrush(NativeThreadPalette.MapPinShadow.ToColor4());
        context.FillEllipse(new Ellipse(new Vector2(pinTip.X, pinTip.Y + 1.5f * scale), 6.5f * scale, 2.6f * scale), shadowBrush);

        // Inverted-teardrop sky-blue pin badge
        using ID2D1PathGeometry pinGeo = NativeThreadBubbleGeometry.CreateMapPinPath(
            context.Factory,
            headCenter,
            headRadius,
            pinTip.Y);

        using ID2D1GradientStopCollection pinStops = context.CreateGradientStopCollection(
        [
            new GradientStop { Position = 0f, Color = NativeThreadPalette.MapPinFillTop.ToColor4() },
            new GradientStop { Position = 1f, Color = NativeThreadPalette.MapPinFillBottom.ToColor4() }
        ]);
        using ID2D1LinearGradientBrush pinFillBrush = context.CreateLinearGradientBrush(
            new LinearGradientBrushProperties
            {
                StartPoint = new Vector2(headCenter.X, headCenter.Y - headRadius),
                EndPoint = pinTip
            },
            pinStops);
        using ID2D1SolidColorBrush pinRimBrush = context.CreateSolidColorBrush(NativeThreadPalette.MapPinRim.ToColor4());
        using ID2D1SolidColorBrush pinGlyphBrush = context.CreateSolidColorBrush(NativeThreadPalette.MapPinGlyph.ToColor4());

        context.FillGeometry(pinGeo, pinFillBrush);
        context.DrawGeometry(pinGeo, pinRimBrush, MathF.Max(1.0f, 1.25f * scale));

        // Crisp warm-cream inner icon inside circular pin head
        NativeThreadBubbleGeometry.DrawPinInnerBadgeGlyph(context, headCenter, scale * 0.96f, pinGlyphBrush);
    }

    private static void DrawAbstractWaveformHeader(
        ID2D1DeviceContext context,
        ThreadItemPlan item,
        Rect headerRect,
        float scale,
        double timeSeconds,
        bool reducedMotion)
    {
        float x0 = headerRect.Left;
        float y0 = headerRect.Top;
        float w = headerRect.Width;
        float h = headerRect.Height;

        using ID2D1GradientStopCollection bgStops = context.CreateGradientStopCollection(
        [
            new GradientStop { Position = 0f, Color = NativeThreadPalette.AbstractHeaderTop.ToColor4() },
            new GradientStop { Position = 1f, Color = NativeThreadPalette.AbstractHeaderBottom.ToColor4() }
        ]);
        using ID2D1LinearGradientBrush bgBrush = context.CreateLinearGradientBrush(
            new LinearGradientBrushProperties
            {
                StartPoint = new Vector2(x0, y0),
                EndPoint = new Vector2(x0 + w, y0 + h)
            },
            bgStops);
        context.FillRectangle(headerRect, bgBrush);

        // Subtle concentric harmonic arcs on left
        Vector2 badgeCenter = new(x0 + 34f * scale, y0 + h * 0.5f);
        using ID2D1SolidColorBrush ringBrush = context.CreateSolidColorBrush(NativeThreadPalette.AbstractAccentRing.ToColor4());
        context.DrawEllipse(new Ellipse(badgeCenter, 15f * scale, 15f * scale), ringBrush, 1.1f * scale);
        context.DrawEllipse(new Ellipse(badgeCenter, 23f * scale, 23f * scale), ringBrush, 0.9f * scale);

        // Minimalist play/note disc
        using ID2D1SolidColorBrush activeWaveBrush = context.CreateSolidColorBrush(NativeThreadPalette.AbstractWavePrimary.ToColor4());
        using ID2D1SolidColorBrush mutedWaveBrush = context.CreateSolidColorBrush(NativeThreadPalette.AbstractWaveMuted.ToColor4());
        context.FillEllipse(new Ellipse(badgeCenter, 10.5f * scale, 10.5f * scale), activeWaveBrush);

        // Deterministic bar waveform lighting progressively across the line duration
        double duration = Math.Max(0.25, item.EndSeconds - item.StartSeconds);
        float progress = (float)Math.Clamp((timeSeconds - item.StartSeconds) / duration, 0.0, 1.0);

        int seed = item.Attachment?.RouteSeed ?? (item.SourceLineIndex * 97 + 13);
        DeterministicRng rng = new((uint)seed, item.Text, item.SourceLineIndex, salt: 0x574156);

        float waveStartX = x0 + 68f * scale;
        float waveEndX = x0 + w - 22f * scale;
        int barCount = 34;
        float stepX = (waveEndX - waveStartX) / Math.Max(1, barCount - 1);
        float barStroke = MathF.Max(1.6f, 2.5f * scale);
        float midY = y0 + h * 0.5f;

        for (int b = 0; b < barCount; b++)
        {
            float norm = (float)b / (barCount - 1);
            float env = MathF.Sin(norm * MathF.PI);
            float barAmp = (0.22f + 0.78f * rng.NextFloat() * (0.35f + 0.65f * env)) * (h * 0.34f);
            if (!reducedMotion && MathF.Abs(norm - progress) < 0.09f)
            {
                barAmp *= 1.14f;
            }

            float bx = waveStartX + b * stepX;
            bool isLit = norm <= progress + 0.01f;
            ID2D1SolidColorBrush brush = isLit ? activeWaveBrush : mutedWaveBrush;

            RoundedRectangle barRect = new()
            {
                Rect = new Rect(bx - barStroke * 0.5f, midY - barAmp, barStroke, barAmp * 2f),
                RadiusX = barStroke * 0.5f,
                RadiusY = barStroke * 0.5f
            };
            context.FillRoundedRectangle(barRect, brush);
        }
    }

    private static void DrawFooterCaption(
        ID2D1DeviceContext context,
        TextLayoutCache textCache,
        ThreadItemPlan item,
        Rect cardRect,
        float scale)
    {
        string caption = !string.IsNullOrWhiteSpace(item.Attachment?.PlaceCaption)
            ? item.Attachment!.PlaceCaption
            : (item.AttachmentKind == AttachmentKind.LocationMap ? "Pinned Location" : "Audio Fragment");

        float captionTop = cardRect.Top + item.PaddingTopDip + item.TextHeightDip + 5.5f * scale;
        float iconSize = 11.5f * scale;
        float iconCenterX = cardRect.Left + item.PaddingXDip + iconSize * 0.46f;
        float iconCenterY = captionTop + item.CaptionFontSizeDip * 0.66f;

        using ID2D1SolidColorBrush iconBrush = context.CreateSolidColorBrush(NativeThreadPalette.CardCaptionIcon.ToColor4());
        if (item.AttachmentKind == AttachmentKind.LocationMap)
        {
            NativeThreadBubbleGeometry.DrawCaptionPinGlyph(context, new Vector2(iconCenterX, iconCenterY), scale, iconBrush);
        }
        else
        {
            NativeThreadBubbleGeometry.DrawCaptionWaveformGlyph(context, new Vector2(iconCenterX, iconCenterY), scale, iconBrush);
        }

        float textLeft = cardRect.Left + item.PaddingXDip + iconSize + 6.0f * scale;
        float maxCapWidth = MathF.Max(20f, cardRect.Right - item.PaddingXDip - textLeft);

        (IDWriteTextLayout capLayout, TextMeasurement capMetrics) = textCache.GetMeasuredLayout(
            text: caption,
            fontFamilyName: item.FontFamily,
            fontSizeDip: item.CaptionFontSizeDip,
            maxWidthDip: maxCapWidth,
            maxHeightDip: item.CaptionFontSizeDip * 2.2f,
            fontWeight: FontWeight.Medium,
            wordWrapping: WordWrapping.NoWrap);

        using ID2D1SolidColorBrush capBrush = context.CreateSolidColorBrush(NativeThreadPalette.CardCaptionText.ToColor4());
        context.DrawTextLayout(
            new Vector2(textLeft - capMetrics.LeftDip, captionTop),
            capLayout,
            capBrush,
            DrawTextOptions.EnableColorFont);
    }
}
