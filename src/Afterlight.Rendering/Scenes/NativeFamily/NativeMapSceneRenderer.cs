using System.Numerics;
using Afterlight.Core;
using Afterlight.Rendering.Scenes.NativeThread;
using Afterlight.Rendering.Text;
using Vortice.Direct2D1;
using Vortice.DirectWrite;
using Vortice.Mathematics;

namespace Afterlight.Rendering.Scenes.NativeFamily;

/// <summary>
/// <see cref="StyleId.NativeDesignMap"/> lyric scene renderer:
/// - Full illustrated city map stage showing an original schematic route across San Francisco.
/// - Each lyric line introduces a route pin, short upright place label, and timed lyric callout card.
/// - Smoothly eases the camera toward each new pin while keeping all labels upright and avoiding
///   any external map-tile or geolocation service dependencies.
/// </summary>
public sealed class NativeMapSceneRenderer : ISceneRenderer
{
    private const double CameraPanDurationSeconds = 0.62;

    // Authored San Francisco schematic route waypoints in normalized map-world space
    private static readonly (Vector2 WorldPos, string ShortPlace, string DistrictTag)[] SfRouteStops =
    [
        (new Vector2(-165f, -45f), "Embarcadero · Pier 7", "37.798° N · Waterfront"),
        (new Vector2(-15f, -35f), "Telegraph Hill · Filbert Steps", "37.802° N · San Francisco"),
        (new Vector2(145f, -95f), "Russian Hill · Lombard Bend", "37.801° N · Crest Route"),
        (new Vector2(265f, 10f), "North Beach · Washington Sq", "37.800° N · Columbus Ave"),
        (new Vector2(95f, 145f), "Chinatown · Grant & Bush", "37.791° N · Downtown"),
        (new Vector2(-85f, 180f), "Rincon Hill · Bay Approach", "37.788° N · South Beach")
    ];

    public StyleId StyleId => StyleId.NativeDesignMap;
    public string DisplayName => "Native Design Map";
    public string FamilyName => "Native Design";
    public string Description => "Illustrated San Francisco schematic route with camera easing, pins, and upright lyric callouts.";
    public bool PreservesCuratedPalette => true;

    public void Render(
        ID2D1DeviceContext context,
        IDWriteFactory writeFactory,
        TextLayoutCache textCache,
        in SceneFrameState state)
    {
        if (state.Document.Lines.Count == 0 ||
            state.Document.Precision == TimingPrecision.Instrumental ||
            state.WidthDip <= 16f ||
            state.HeightDip <= 16f)
        {
            return;
        }

        textCache.SyncFrameContext(state.DpiScale, state.FontFamilyName);

        float width = state.WidthDip;
        float height = state.HeightDip;
        float viewportScale = Math.Clamp(MathF.Min(width / 1920f, height / 1080f), 0.12f, 3.0f);
        float textScale = Math.Clamp(state.TextSizeScale > 0.05f ? state.TextSizeScale : 1f, 0.65f, 1.65f);
        float metricScale = viewportScale * textScale;
        float cardScale = viewportScale * MathF.Pow(textScale, 0.65f);

        float mapWidth = Math.Clamp(780f * cardScale, MathF.Min(240f, width * 0.92f), width * 0.92f);
        float mapHeight = Math.Clamp(486f * cardScale, MathF.Min(160f, height * 0.84f), height * 0.84f);
        Rect mapRect = new((width - mapWidth) * 0.5f, (height - mapHeight) * 0.5f, mapWidth, mapHeight);
        float cornerRadius = 22f * cardScale;

        string fontFamily = NativeFamilyTextRenderer.ResolveFontFamily(state.FontFamilyName);
        List<MapStopPlan> stops = BuildRouteStops(in state);
        if (stops.Count == 0)
        {
            return;
        }

        bool isPlainText = state.Document.Precision == TimingPrecision.PlainText;
        double t = isPlainText ? stops[Math.Min(1, stops.Count - 1)].EndSeconds + 0.2 : state.TimeSeconds;

        int activeIdx = isPlainText ? Math.Min(1, stops.Count - 1) : 0;
        if (!isPlainText)
        {
            for (int i = 0; i < stops.Count; i++)
            {
                if (t >= stops[i].StartSeconds)
                {
                    activeIdx = i;
                }
                else
                {
                    break;
                }
            }
        }

        float masterAlpha = ComputeMasterAlpha(stops, activeIdx, t, state.Document.DurationSeconds, isPlainText);
        if (masterAlpha <= 0.004f)
        {
            return;
        }

        // Smooth camera position in world coordinates easing toward the active stop
        Vector2 cameraWorld = stops[0].WorldPos;
        for (int i = 1; i <= activeIdx; i++)
        {
            float panT = (state.ReducedMotion || isPlainText)
                ? 1f
                : NativeFamilyTextRenderer.EaseInOutCubic((float)((t - stops[i].StartSeconds) / CameraPanDurationSeconds));
            cameraWorld = Vector2.Lerp(cameraWorld, stops[i].WorldPos, panT);
        }

        // Offset camera focus slightly above map center so the upright lyric callout card below/above the pin sits balanced
        Vector2 mapScreenCenter = new(mapRect.Left + mapRect.Width * 0.5f, mapRect.Top + mapRect.Height * 0.44f);

        RoundedRectangle outerRr = new() { Rect = mapRect, RadiusX = cornerRadius, RadiusY = cornerRadius };
        using ID2D1RoundedRectangleGeometry clipGeo = context.Factory.CreateRoundedRectangleGeometry(outerRr);

        LayerParameters1 clipParams = new()
        {
            ContentBounds = mapRect,
            GeometricMask = clipGeo,
            MaskAntialiasMode = AntialiasMode.PerPrimitive,
            MaskTransform = Matrix3x2.Identity,
            Opacity = masterAlpha,
            OpacityBrush = null,
            LayerOptions = LayerOptions1.None
        };

        context.PushLayer(clipParams, null!);
        try
        {
            DrawIllustratedSanFranciscoCanvas(context, mapRect, mapScreenCenter, cameraWorld, cardScale);
            DrawSchematicRouteAndPins(context, textCache, stops, activeIdx, mapScreenCenter, cameraWorld, cardScale, metricScale, fontFamily, t, state.ReducedMotion || isPlainText);
            DrawActiveCalloutCard(context, textCache, stops[activeIdx], mapRect, mapScreenCenter, cameraWorld, cardScale, metricScale, fontFamily, t, state.ReducedMotion || isPlainText);
            DrawMapHudChrome(context, textCache, stops[activeIdx], mapRect, cardScale, metricScale, fontFamily);
        }
        finally
        {
            context.PopLayer();
        }

        // Crisp 1px outer card border
        using ID2D1SolidColorBrush borderBrush = context.CreateSolidColorBrush(RgbaColor.FromHex("#454E6E", 0.52f).ToColor4(masterAlpha));
        context.DrawRoundedRectangle(outerRr, borderBrush, MathF.Max(1.0f, 1.15f * cardScale));
    }

    private static void DrawIllustratedSanFranciscoCanvas(
        ID2D1DeviceContext context,
        Rect mapRect,
        Vector2 screenCenter,
        Vector2 cameraWorld,
        float scale)
    {
        // 1. Deep San Francisco Bay twilight water fill
        using ID2D1GradientStopCollection waterStops = context.CreateGradientStopCollection(
        [
            new GradientStop { Position = 0f, Color = RgbaColor.FromHex("#141726").ToColor4() },
            new GradientStop { Position = 1f, Color = RgbaColor.FromHex("#1D2136").ToColor4() }
        ]);
        using ID2D1LinearGradientBrush waterBrush = context.CreateLinearGradientBrush(
            new LinearGradientBrushProperties
            {
                StartPoint = new Vector2(mapRect.Left, mapRect.Top),
                EndPoint = new Vector2(mapRect.Right, mapRect.Bottom)
            },
            waterStops);
        context.FillRectangle(mapRect, waterBrush);

        Vector2 ToScreen(float wx, float wy) =>
            new(screenCenter.X + (wx - cameraWorld.X) * scale, screenCenter.Y + (wy - cameraWorld.Y) * scale);

        // 2. San Francisco northeast peninsula landmass + Embarcadero waterfront curve
        using ID2D1SolidColorBrush landBrush = context.CreateSolidColorBrush(RgbaColor.FromHex("#262438").ToColor4());
        using ID2D1SolidColorBrush hillBrush = context.CreateSolidColorBrush(RgbaColor.FromHex("#2F2C44").ToColor4());
        using ID2D1PathGeometry peninsula = context.Factory.CreatePathGeometry();
        using (ID2D1GeometrySink sink = peninsula.Open())
        {
            sink.BeginFigure(ToScreen(-750f, 550f), FigureBegin.Filled);
            sink.AddLine(ToScreen(-750f, -80f));
            sink.AddBezier(new BezierSegment
            {
                Point1 = ToScreen(-420f, -95f),
                Point2 = ToScreen(-220f, -180f),
                Point3 = ToScreen(60f, -210f)
            });
            sink.AddBezier(new BezierSegment
            {
                Point1 = ToScreen(260f, -230f),
                Point2 = ToScreen(390f, -120f),
                Point3 = ToScreen(470f, 80f)
            });
            sink.AddLine(ToScreen(620f, 550f));
            sink.EndFigure(FigureEnd.Closed);
            sink.Close();
        }
        context.FillGeometry(peninsula, landBrush);

        // Telegraph Hill & Russian Hill elevated topographic contours
        Ellipse telegraphHill = new(ToScreen(-10f, -25f), 165f * scale, 115f * scale);
        Ellipse russianHill = new(ToScreen(165f, -85f), 145f * scale, 105f * scale);
        context.FillEllipse(telegraphHill, hillBrush);
        context.FillEllipse(russianHill, hillBrush);

        // 3. Embarcadero piers along the northern & eastern bay shoreline
        using ID2D1SolidColorBrush pierBrush = context.CreateSolidColorBrush(RgbaColor.FromHex("#35324C").ToColor4());
        ReadOnlySpan<(float wx, float wy, float dx, float dy)> piers =
        [
            (-240f, -110f, -12f, -38f),
            (-160f, -145f, -10f, -42f),
            (-75f, -178f, -6f, -40f),
            (25f, -204f, 4f, -44f),
            (130f, -206f, 16f, -40f),
            (385f, -72f, 38f, -18f),
            (425f, 2f, 40f, -14f),
            (458f, 75f, 38f, -12f)
        ];
        foreach (var (wx, wy, dx, dy) in piers)
        {
            Vector2 p0 = ToScreen(wx - 9f, wy - 4f);
            Vector2 p1 = ToScreen(wx + 9f, wy + 4f);
            Vector2 p2 = ToScreen(wx + 9f + dx, wy + 4f + dy);
            Vector2 p3 = ToScreen(wx - 9f + dx, wy - 4f + dy);

            using ID2D1PathGeometry pg = context.Factory.CreatePathGeometry();
            using (ID2D1GeometrySink sink = pg.Open())
            {
                sink.BeginFigure(p0, FigureBegin.Filled);
                sink.AddLine(p1);
                sink.AddLine(p2);
                sink.AddLine(p3);
                sink.EndFigure(FigureEnd.Closed);
                sink.Close();
            }
            context.FillGeometry(pg, pierBrush);
        }

        // 4. Orthogonal & diagonal SF street grid hairlines
        using ID2D1SolidColorBrush gridBrush = context.CreateSolidColorBrush(RgbaColor.FromHex("#433E5E", 0.46f).ToColor4());
        float gridStroke = MathF.Max(0.9f, 1.1f * scale);

        for (int gx = -520; gx <= 440; gx += 80)
        {
            context.DrawLine(ToScreen(gx, -220f), ToScreen(gx + 35f, 460f), gridBrush, gridStroke);
        }
        for (int gy = -160; gy <= 360; gy += 70)
        {
            context.DrawLine(ToScreen(-560f, gy), ToScreen(480f, gy - 25f), gridBrush, gridStroke);
        }

        // Ferry navigation arcs across the bay water
        using ID2D1SolidColorBrush ferryBrush = context.CreateSolidColorBrush(RgbaColor.FromHex("#5E6A9E", 0.22f).ToColor4());
        using ID2D1PathGeometry ferryArc = context.Factory.CreatePathGeometry();
        using (ID2D1GeometrySink sink = ferryArc.Open())
        {
            sink.BeginFigure(ToScreen(-480f, -240f), FigureBegin.Hollow);
            sink.AddBezier(new BezierSegment
            {
                Point1 = ToScreen(-120f, -320f),
                Point2 = ToScreen(240f, -310f),
                Point3 = ToScreen(560f, -120f)
            });
            sink.EndFigure(FigureEnd.Open);
            sink.Close();
        }
        context.DrawGeometry(ferryArc, ferryBrush, MathF.Max(1.0f, 1.2f * scale));

        // 5. Major ochre arterial thoroughfares (Columbus Ave diagonal + Embarcadero coastal highway + Market St)
        using ID2D1SolidColorBrush artCasing = context.CreateSolidColorBrush(RgbaColor.FromHex("#564838").ToColor4());
        using ID2D1SolidColorBrush artFill = context.CreateSolidColorBrush(RgbaColor.FromHex("#7E6A50").ToColor4());

        using ID2D1PathGeometry columbusAve = context.Factory.CreatePathGeometry();
        using (ID2D1GeometrySink sink = columbusAve.Open())
        {
            sink.BeginFigure(ToScreen(-380f, -95f), FigureBegin.Hollow);
            sink.AddBezier(new BezierSegment
            {
                Point1 = ToScreen(-140f, -35f),
                Point2 = ToScreen(85f, 45f),
                Point3 = ToScreen(380f, 210f)
            });
            sink.EndFigure(FigureEnd.Open);
            sink.Close();
        }
        context.DrawGeometry(columbusAve, artCasing, 8.5f * scale);
        context.DrawGeometry(columbusAve, artFill, 5.8f * scale);

        using ID2D1PathGeometry embarcaderoHwy = context.Factory.CreatePathGeometry();
        using (ID2D1GeometrySink sink = embarcaderoHwy.Open())
        {
            sink.BeginFigure(ToScreen(-450f, 180f), FigureBegin.Hollow);
            sink.AddBezier(new BezierSegment
            {
                Point1 = ToScreen(-180f, 90f),
                Point2 = ToScreen(40f, -150f),
                Point3 = ToScreen(390f, -60f)
            });
            sink.EndFigure(FigureEnd.Open);
            sink.Close();
        }
        context.DrawGeometry(embarcaderoHwy, artCasing, 7.5f * scale);
        context.DrawGeometry(embarcaderoHwy, artFill, 5.0f * scale);
    }

    private static void DrawSchematicRouteAndPins(
        ID2D1DeviceContext context,
        TextLayoutCache textCache,
        IReadOnlyList<MapStopPlan> stops,
        int activeIdx,
        Vector2 screenCenter,
        Vector2 cameraWorld,
        float cardScale,
        float metricScale,
        string fontFamily,
        double t,
        bool reducedMotion)
    {
        Vector2 ToScreen(Vector2 w) =>
            new(screenCenter.X + (w.X - cameraWorld.X) * cardScale, screenCenter.Y + (w.Y - cameraWorld.Y) * cardScale);

        // 1. Background upcoming full route polyline
        if (stops.Count > 1)
        {
            using ID2D1SolidColorBrush upcomingRouteBrush = context.CreateSolidColorBrush(RgbaColor.FromHex("#5A6898", 0.35f).ToColor4());
            for (int i = 0; i < stops.Count - 1; i++)
            {
                context.DrawLine(ToScreen(stops[i].WorldPos), ToScreen(stops[i + 1].WorldPos), upcomingRouteBrush, 2.2f * cardScale);
            }
        }

        // 2. Completed & actively tracing route segments
        using ID2D1SolidColorBrush activeRouteGlow = context.CreateSolidColorBrush(RgbaColor.FromHex("#7CA8E8", 0.28f).ToColor4());
        using ID2D1SolidColorBrush activeRouteCore = context.CreateSolidColorBrush(RgbaColor.FromHex("#8EB8F6", 0.92f).ToColor4());

        for (int i = 0; i < activeIdx; i++)
        {
            Vector2 pA = ToScreen(stops[i].WorldPos);
            Vector2 pB = ToScreen(stops[i + 1].WorldPos);
            float segT = (i == activeIdx - 1 && !reducedMotion)
                ? NativeFamilyTextRenderer.EaseInOutCubic((float)((t - stops[activeIdx].StartSeconds) / CameraPanDurationSeconds))
                : 1f;
            Vector2 pEnd = Vector2.Lerp(pA, pB, segT);

            context.DrawLine(pA, pEnd, activeRouteGlow, 7.0f * cardScale);
            context.DrawLine(pA, pEnd, activeRouteCore, 2.8f * cardScale);
        }

        // 3. Draw all waypoint pins & upright short place labels for non-active stops
        using ID2D1SolidColorBrush pastNodeFill = context.CreateSolidColorBrush(RgbaColor.FromHex("#7D9AD0").ToColor4());
        using ID2D1SolidColorBrush futureNodeFill = context.CreateSolidColorBrush(RgbaColor.FromHex("#495272").ToColor4());
        using ID2D1SolidColorBrush nodeRim = context.CreateSolidColorBrush(RgbaColor.FromHex("#1A1D2C").ToColor4());
        using ID2D1SolidColorBrush pillBg = context.CreateSolidColorBrush(RgbaColor.FromHex("#171926", 0.86f).ToColor4());
        using ID2D1SolidColorBrush pillBorder = context.CreateSolidColorBrush(RgbaColor.FromHex("#3A415E", 0.60f).ToColor4());
        using ID2D1SolidColorBrush pillText = context.CreateSolidColorBrush(RgbaColor.FromHex("#A6B0CA").ToColor4());

        for (int i = 0; i < stops.Count; i++)
        {
            if (i == activeIdx)
            {
                continue;
            }

            Vector2 pt = ToScreen(stops[i].WorldPos);
            bool isVisited = i < activeIdx;
            float r = (isVisited ? 5.5f : 4.2f) * cardScale;

            context.FillEllipse(new Ellipse(pt, r + 1.8f * cardScale, r + 1.8f * cardScale), nodeRim);
            context.FillEllipse(new Ellipse(pt, r, r), isVisited ? pastNodeFill : futureNodeFill);

            // Upright short place pill beside visited or next stop
            if (isVisited || i == activeIdx + 1)
            {
                (IDWriteTextLayout lblLayout, TextMeasurement lblMetrics) = textCache.GetMeasuredLayout(
                    text: stops[i].ShortPlace,
                    fontFamilyName: fontFamily,
                    fontSizeDip: 12.2f * metricScale,
                    maxWidthDip: 200f * metricScale,
                    maxHeightDip: 24f * metricScale,
                    fontWeight: FontWeight.Medium,
                    wordWrapping: WordWrapping.NoWrap);

                float px = 8f * cardScale;
                float py = 3f * cardScale;
                Rect lblRect = new(
                    pt.X - lblMetrics.WidthDip * 0.5f - px,
                    pt.Y + r + 6f * cardScale,
                    lblMetrics.WidthDip + px * 2f,
                    lblMetrics.HeightDip + py * 2f);
                RoundedRectangle lblRr = new() { Rect = lblRect, RadiusX = 6f * cardScale, RadiusY = 6f * cardScale };

                context.FillRoundedRectangle(lblRr, pillBg);
                context.DrawRoundedRectangle(lblRr, pillBorder, MathF.Max(0.9f, 1.0f * cardScale));
                context.DrawTextLayout(
                    new Vector2(lblRect.Left + px - lblMetrics.LeftDip, lblRect.Top + py),
                    lblLayout,
                    pillText,
                    DrawTextOptions.EnableColorFont);
            }
        }

        // 4. Active waypoint teardrop pin + animated pulse rings
        Vector2 activeTip = ToScreen(stops[activeIdx].WorldPos);
        float headRadius = 16.5f * cardScale;
        Vector2 headCenter = new(activeTip.X, activeTip.Y - headRadius * 1.48f);

        using (ID2D1SolidColorBrush groundRing = context.CreateSolidColorBrush(NativeThreadPalette.MapPinPulse.ToColor4(0.34f)))
        {
            context.DrawEllipse(new Ellipse(activeTip, 13f * cardScale, 6f * cardScale), groundRing, 1.3f * cardScale);
        }

        if (!reducedMotion)
        {
            double localT = Math.Max(0.0, t - stops[activeIdx].StartSeconds);
            float cycle = (float)((localT / 1.65) % 1.0);
            float pulseRx = (10f + cycle * 30f) * cardScale;
            float pulseRy = pulseRx * 0.48f;
            float pulseAlpha = (1f - cycle) * 0.58f;

            using ID2D1SolidColorBrush pulseFill = context.CreateSolidColorBrush(NativeThreadPalette.MapPinPulse.ToColor4(pulseAlpha * 0.25f));
            using ID2D1SolidColorBrush pulseStroke = context.CreateSolidColorBrush(NativeThreadPalette.MapPinPulse.ToColor4(pulseAlpha));
            Ellipse pe = new(activeTip, pulseRx, pulseRy);
            context.FillEllipse(pe, pulseFill);
            context.DrawEllipse(pe, pulseStroke, 1.4f * cardScale);
        }

        using ID2D1PathGeometry pinGeo = NativeThreadBubbleGeometry.CreateMapPinPath(context.Factory, headCenter, headRadius, activeTip.Y);
        using ID2D1SolidColorBrush pinFill = context.CreateSolidColorBrush(NativeThreadPalette.MapPinFillTop.ToColor4());
        using ID2D1SolidColorBrush pinRim = context.CreateSolidColorBrush(NativeThreadPalette.MapPinRim.ToColor4());
        using ID2D1SolidColorBrush pinGlyph = context.CreateSolidColorBrush(NativeThreadPalette.MapPinGlyph.ToColor4());

        context.FillGeometry(pinGeo, pinFill);
        context.DrawGeometry(pinGeo, pinRim, 1.25f * cardScale);
        NativeThreadBubbleGeometry.DrawPinInnerBadgeGlyph(context, headCenter, cardScale * 0.92f, pinGlyph);
    }

    private static void DrawActiveCalloutCard(
        ID2D1DeviceContext context,
        TextLayoutCache textCache,
        MapStopPlan stop,
        Rect mapRect,
        Vector2 screenCenter,
        Vector2 cameraWorld,
        float cardScale,
        float metricScale,
        string fontFamily,
        double t,
        bool reducedMotion)
    {
        Vector2 pinScreen = new(
            screenCenter.X + (stop.WorldPos.X - cameraWorld.X) * cardScale,
            screenCenter.Y + (stop.WorldPos.Y - cameraWorld.Y) * cardScale);

        float calloutMaxW = MathF.Min(mapRect.Width - 48f * cardScale, 496f * cardScale);
        float padX = 20f * metricScale;
        float padY = 14f * metricScale;
        float lyricFontSize = 23.5f * metricScale;
        float lyricLineSpacing = 30.0f * metricScale;
        float lyricBaseline = 24.0f * metricScale;
        float placeFontSize = 14.5f * metricScale;

        (IDWriteTextLayout lyricLayout, TextMeasurement lyricMetrics) = textCache.GetMeasuredLayout(
            text: stop.Text,
            fontFamilyName: fontFamily,
            fontSizeDip: lyricFontSize,
            maxWidthDip: calloutMaxW - padX * 2f,
            maxHeightDip: 240f * metricScale,
            fontWeight: FontWeight.SemiBold,
            wordWrapping: WordWrapping.Wrap,
            lineSpacingDip: lyricLineSpacing,
            baselineDip: lyricBaseline);

        (IDWriteTextLayout placeLayout, TextMeasurement placeMetrics) = textCache.GetMeasuredLayout(
            text: stop.PlaceCaption,
            fontFamilyName: fontFamily,
            fontSizeDip: placeFontSize,
            maxWidthDip: calloutMaxW - padX * 2f - 20f * metricScale,
            maxHeightDip: 32f * metricScale,
            fontWeight: FontWeight.Medium,
            wordWrapping: WordWrapping.NoWrap);

        float contentW = MathF.Max(lyricMetrics.WidthDip, placeMetrics.WidthDip + 18f * metricScale);
        float calloutW = Math.Clamp(MathF.Ceiling(contentW) + padX * 2f + 6f * cardScale, 260f * cardScale, calloutMaxW);
        float lyricH = MathF.Max(lyricLineSpacing, lyricMetrics.HeightDip);
        float placeH = MathF.Max(placeFontSize * 1.3f, placeMetrics.HeightDip);
        float calloutH = padY + placeH + 5f * metricScale + lyricH + padY;

        float appear = reducedMotion
            ? 1f
            : NativeFamilyTextRenderer.SmoothStep01((float)((t - stop.StartSeconds) / 0.22));

        float calloutLeft = Math.Clamp(pinScreen.X - calloutW * 0.5f, mapRect.Left + 20f * cardScale, mapRect.Right - calloutW - 20f * cardScale);
        float calloutTop = Math.Clamp(pinScreen.Y + 18f * cardScale, mapRect.Top + 20f * cardScale, mapRect.Bottom - calloutH - 18f * cardScale);

        Rect calloutRect = new(calloutLeft, calloutTop, calloutW, calloutH);
        RoundedRectangle calloutRr = new() { Rect = calloutRect, RadiusX = 16f * cardScale, RadiusY = 16f * cardScale };

        // Warm dark-espresso callout card matching Native Design map footer aesthetic
        using ID2D1SolidColorBrush cardBg = context.CreateSolidColorBrush(RgbaColor.FromHex("#27180F", 0.94f).ToColor4(appear));
        using ID2D1SolidColorBrush cardBorder = context.CreateSolidColorBrush(RgbaColor.FromHex("#6B4E38", 0.55f).ToColor4(appear));
        context.FillRoundedRectangle(calloutRr, cardBg);
        context.DrawRoundedRectangle(calloutRr, cardBorder, MathF.Max(1.0f, 1.15f * cardScale));

        // Top row of callout: tiny pin glyph + upright place label
        float iconCenterX = calloutRect.Left + padX + 5f * metricScale;
        float iconCenterY = calloutRect.Top + padY + placeH * 0.5f;
        using ID2D1SolidColorBrush placeBrush = context.CreateSolidColorBrush(NativeThreadPalette.CardCaptionText.ToColor4(appear));
        NativeThreadBubbleGeometry.DrawCaptionPinGlyph(context, new Vector2(iconCenterX, iconCenterY), metricScale * 0.95f, placeBrush);

        context.DrawTextLayout(
            new Vector2(calloutRect.Left + padX + 16f * metricScale - placeMetrics.LeftDip, calloutRect.Top + padY),
            placeLayout,
            placeBrush,
            DrawTextOptions.EnableColorFont);

        // Bottom row of callout: word-by-word timed lyric
        Vector2 lyricOrigin = new(
            calloutRect.Left + padX - lyricMetrics.LeftDip,
            calloutRect.Top + padY + placeH + 5f * metricScale);

        NativeFamilyTextRenderer.DrawTimedText(
            context,
            lyricLayout,
            stop.Text,
            stop.Words,
            lyricOrigin,
            settledColor: NativeThreadPalette.CardLyricSettled,
            activeColor: NativeThreadPalette.CardLyricActive,
            unrevealedColor: RgbaColor.FromHex("#6E5A48", 0.24f),
            baseAlpha: appear,
            timeSeconds: t,
            reducedMotion: reducedMotion);
    }

    private static void DrawMapHudChrome(
        ID2D1DeviceContext context,
        TextLayoutCache textCache,
        MapStopPlan activeStop,
        Rect mapRect,
        float cardScale,
        float metricScale,
        string fontFamily)
    {
        // Top-left district coordinates pill
        float pad = 16f * cardScale;
        (IDWriteTextLayout tagLayout, TextMeasurement tagMetrics) = textCache.GetMeasuredLayout(
            text: $"SF ROUTE  ·  {activeStop.DistrictTag}",
            fontFamilyName: fontFamily,
            fontSizeDip: 12.0f * metricScale,
            maxWidthDip: mapRect.Width * 0.6f,
            maxHeightDip: 28f * metricScale,
            fontWeight: FontWeight.SemiBold,
            wordWrapping: WordWrapping.NoWrap);

        float pillW = tagMetrics.WidthDip + 22f * cardScale;
        float pillH = tagMetrics.HeightDip + 10f * cardScale;
        Rect pillRect = new(mapRect.Left + pad, mapRect.Top + pad, pillW, pillH);
        RoundedRectangle pillRr = new() { Rect = pillRect, RadiusX = pillH * 0.5f, RadiusY = pillH * 0.5f };

        using ID2D1SolidColorBrush hudBg = context.CreateSolidColorBrush(RgbaColor.FromHex("#141724", 0.82f).ToColor4());
        using ID2D1SolidColorBrush hudBorder = context.CreateSolidColorBrush(RgbaColor.FromHex("#3A4260", 0.55f).ToColor4());
        using ID2D1SolidColorBrush hudText = context.CreateSolidColorBrush(RgbaColor.FromHex("#9BA6C4").ToColor4());

        context.FillRoundedRectangle(pillRr, hudBg);
        context.DrawRoundedRectangle(pillRr, hudBorder, 1.0f * cardScale);
        context.DrawTextLayout(
            new Vector2(pillRect.Left + 11f * cardScale - tagMetrics.LeftDip, pillRect.Top + 5f * cardScale),
            tagLayout,
            hudText,
            DrawTextOptions.EnableColorFont);

        // Top-right minimalist vector compass badge
        float compR = 16f * cardScale;
        Vector2 compCenter = new(mapRect.Right - pad - compR, mapRect.Top + pad + compR);
        Ellipse compEllipse = new(compCenter, compR, compR);
        context.FillEllipse(compEllipse, hudBg);
        context.DrawEllipse(compEllipse, hudBorder, 1.0f * cardScale);

        using ID2D1SolidColorBrush northBrush = context.CreateSolidColorBrush(RgbaColor.FromHex("#E07A5F").ToColor4());
        context.DrawLine(compCenter, new Vector2(compCenter.X, compCenter.Y - compR * 0.62f), northBrush, 1.8f * cardScale);
        context.DrawLine(compCenter, new Vector2(compCenter.X, compCenter.Y + compR * 0.62f), hudText, 1.4f * cardScale);
    }

    private static List<MapStopPlan> BuildRouteStops(in SceneFrameState state)
    {
        IReadOnlyList<LyricLine> lines = state.Document.Lines;
        List<MapStopPlan> stops = new(lines.Count);

        for (int i = 0; i < lines.Count; i++)
        {
            LyricLine line = lines[i];
            if (string.IsNullOrWhiteSpace(line.Text) && line.Words.Count == 0)
            {
                continue;
            }

            (string normText, List<NativeFamilyTextRenderer.WordSpan> spans) =
                NativeFamilyTextRenderer.BuildWordSpans(line.Text, line.Words, line.StartSeconds, line.EndSeconds);

            var preset = SfRouteStops[i % SfRouteStops.Length];
            Vector2 worldPos = preset.WorldPos;
            if (i >= SfRouteStops.Length)
            {
                DeterministicRng rng = new(state.DeterministicSeed, state.Document.TrackId, i, salt: 0x525445);
                worldPos += new Vector2(rng.NextFloat(-65f, 65f), rng.NextFloat(-45f, 45f));
            }

            string placeCaption = !string.IsNullOrWhiteSpace(line.Attachment?.PlaceCaption)
                ? line.Attachment!.PlaceCaption
                : preset.ShortPlace;

            stops.Add(new MapStopPlan(
                Index: stops.Count,
                Text: normText,
                StartSeconds: line.StartSeconds,
                EndSeconds: line.EndSeconds,
                Words: spans,
                WorldPos: worldPos,
                ShortPlace: preset.ShortPlace,
                PlaceCaption: placeCaption,
                DistrictTag: preset.DistrictTag));
        }

        return stops;
    }

    private static float ComputeMasterAlpha(
        IReadOnlyList<MapStopPlan> stops,
        int activeIdx,
        double t,
        double durationSeconds,
        bool isPlainText)
    {
        if (isPlainText)
        {
            return 1f;
        }

        if (t < stops[0].StartSeconds)
        {
            return NativeFamilyTextRenderer.SmoothStep01((float)((t - Math.Max(0.0, stops[0].StartSeconds - 0.6)) / 0.6));
        }

        MapStopPlan current = stops[activeIdx];
        if (activeIdx == stops.Count - 1)
        {
            double outroStart = durationSeconds > current.StartSeconds + 0.8
                ? Math.Max(current.EndSeconds - 0.35, durationSeconds - 0.68)
                : current.EndSeconds + 2.0;
            if (t > outroStart)
            {
                double dur = Math.Max(0.25, (durationSeconds > outroStart ? durationSeconds - 0.04 : outroStart + 0.60) - outroStart);
                return 1f - NativeFamilyTextRenderer.SmoothStep01((float)((t - outroStart) / dur));
            }
        }
        return 1f;
    }

    private sealed record MapStopPlan(
        int Index,
        string Text,
        double StartSeconds,
        double EndSeconds,
        IReadOnlyList<NativeFamilyTextRenderer.WordSpan> Words,
        Vector2 WorldPos,
        string ShortPlace,
        string PlaceCaption,
        string DistrictTag);
}
