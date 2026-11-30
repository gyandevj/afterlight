using System.Numerics;
using Afterlight.Core;
using Afterlight.Rendering.Text;
using Vortice.Direct2D1;
using Vortice.DirectWrite;
using Vortice.Mathematics;

namespace Afterlight.Rendering.Scenes.Classic;

/// <summary>
/// Web scene renderer (<see cref="StyleId.Web"/>):
/// Constructs a radial web with a central hub, radial spokes, and sparse catenary connecting arcs.
/// Each word extends or lights one strand and lands at a readable endpoint with generous negative space
/// and automatic label collision shifting.
/// </summary>
public sealed class WebSceneRenderer : ISceneRenderer
{
    public StyleId StyleId => StyleId.Web;
    public string DisplayName => "Web";
    public string FamilyName => "Classic";
    public string Description => "A radial web of spokes and sparse catenary silk arcs where each word lights a strand and lands at a readable endpoint.";
    public bool PreservesCuratedPalette => false;

    public void Render(
        ID2D1DeviceContext context,
        IDWriteFactory writeFactory,
        TextLayoutCache textCache,
        in SceneFrameState state)
    {
        if (ClassicSceneTimingHelper.ShouldSkipRender(in state) ||
            !ClassicSceneTimingHelper.TryResolveActivePhrase(in state, out ClassicPhraseView phrase))
        {
            return;
        }

        textCache.SyncFrameContext(state.DpiScale, state.FontFamilyName);

        float w = state.WidthDip;
        float h = state.HeightDip;
        float minDim = MathF.Min(w, h);
        float textScale = Math.Clamp(state.TextSizeScale, 0.5f, 2.2f);
        float activeFontSize = Math.Clamp(h * 0.048f * textScale, 20f, 82f);
        float settledFontSize = Math.Clamp(activeFontSize * 0.64f, 14f, 48f);
        float maxWordWidth = w * 0.30f;

        Vector2 hub = new(w * 0.50f, h * 0.50f);
        IReadOnlyList<WebStrandNode> strands = BuildWebStrands(in phrase, in state, hub, minDim);
        if (strands.Count == 0)
        {
            return;
        }

        int activeIdx = phrase.ActiveWordIndex;
        float masterAlpha = phrase.PhraseFadeAlpha;
        float pxScale = Math.Max(0.85f, minDim / 1080f);

        using ID2D1StrokeStyle roundStroke = context.Factory.CreateStrokeStyle(new StrokeStyleProperties
        {
            StartCap = CapStyle.Round,
            EndCap = CapStyle.Round,
            LineJoin = LineJoin.Round
        });

        // 1. Faint structural guide spokes for upcoming strands (keeps negative space airy while hinting at the web)
        using (ID2D1SolidColorBrush ghostBrush = context.CreateSolidColorBrush(state.Palette.SecondaryText.ToColor4(0.10f * masterAlpha)))
        {
            for (int i = activeIdx + 1; i < strands.Count; i++)
            {
                WebStrandNode future = strands[i];
                Vector2 ghostEnd = hub + future.Direction * (future.Radius * 0.62f);
                context.DrawLine(hub, ghostEnd, ghostBrush, 0.85f * pxScale, roundStroke);
            }
        }

        // 2. Central hub ring & anchor point
        using (ID2D1SolidColorBrush hubBrush = context.CreateSolidColorBrush(state.Palette.SecondaryText.ToColor4(0.46f * masterAlpha)))
        {
            context.DrawEllipse(new Ellipse(hub, 6.5f * pxScale, 6.5f * pxScale), hubBrush, 1.1f * pxScale);
            context.FillEllipse(new Ellipse(hub, 2.4f * pxScale, 2.4f * pxScale), hubBrush);
        }

        // 3. Draw active and settled radial spokes + sparse inward-sagging silk connecting arcs
        for (int i = 0; i <= activeIdx && i < strands.Count; i++)
        {
            WebStrandNode strand = strands[i];
            ClassicWordCue word = phrase.Words[i];
            bool isActive = i == activeIdx;
            int age = activeIdx - i;

            float extProgress = ClassicSceneTimingHelper.ComputeWordEntryProgress(in word, state.TimeSeconds, 0.18f, state.ReducedMotion);
            if (extProgress <= 0.005f)
            {
                continue;
            }

            Vector2 currentTip = Vector2.Lerp(hub, strand.Endpoint, extProgress);

            float spokeAlpha = (isActive ? 0.92f : Math.Max(0.28f, 0.52f - age * 0.05f)) * masterAlpha;
            RgbaColor spokeCol = isActive
                ? RgbaColor.Lerp(state.Palette.Highlight, state.Palette.PrimaryText, 0.30f)
                : state.Palette.SecondaryText;

            float spokeWidth = (isActive ? 1.65f : 1.05f) * pxScale;
            using (ID2D1SolidColorBrush spokeBrush = context.CreateSolidColorBrush(spokeCol.ToColor4(spokeAlpha)))
            {
                context.DrawLine(hub, currentTip, spokeBrush, spokeWidth, roundStroke);
            }

            // Sparse connecting catenary arcs to previous spoke (and an inner ring tie every 2nd spoke)
            if (i > 0)
            {
                WebStrandNode prev = strands[i - 1];
                float arcProgress = Math.Clamp((extProgress - 0.18f) / 0.82f, 0f, 1f);
                if (state.ReducedMotion)
                {
                    arcProgress = extProgress;
                }

                if (arcProgress > 0.01f)
                {
                    float outerFrac = 0.74f;
                    Vector2 a = hub + prev.Direction * (prev.Radius * outerFrac);
                    Vector2 b = hub + strand.Direction * (strand.Radius * outerFrac);
                    Vector2 mid = (a + b) * 0.5f;
                    // Catenary inward sag toward the central hub
                    Vector2 ctrl = Vector2.Lerp(mid, hub, 0.24f);

                    float arcAlpha = (isActive ? 0.66f : 0.34f) * masterAlpha;
                    using ID2D1SolidColorBrush arcBrush = context.CreateSolidColorBrush(spokeCol.ToColor4(arcAlpha));
                    DrawPartialQuadraticArc(context, a, ctrl, b, arcProgress, arcBrush, 1.0f * pxScale, roundStroke);

                    // Sparse second inner silk arc on alternate sectors
                    if ((i % 2 == 1) || i == strands.Count - 1)
                    {
                        float innerFrac = 0.42f;
                        Vector2 ia = hub + prev.Direction * (prev.Radius * innerFrac);
                        Vector2 ib = hub + strand.Direction * (strand.Radius * innerFrac);
                        Vector2 iCtrl = Vector2.Lerp((ia + ib) * 0.5f, hub, 0.22f);
                        DrawPartialQuadraticArc(context, ia, iCtrl, ib, arcProgress, arcBrush, 0.85f * pxScale, roundStroke);
                    }
                }
            }
        }

        // 4. Draw endpoint nodes and collision-shifted word labels
        List<Rect> placedLabels = new(strands.Count);

        for (int i = 0; i <= activeIdx && i < strands.Count; i++)
        {
            WebStrandNode strand = strands[i];
            ClassicWordCue word = phrase.Words[i];
            bool isActive = i == activeIdx;
            int age = activeIdx - i;

            float extProgress = ClassicSceneTimingHelper.ComputeWordEntryProgress(in word, state.TimeSeconds, 0.18f, state.ReducedMotion);
            if (extProgress <= 0.02f)
            {
                continue;
            }

            Vector2 tip = Vector2.Lerp(hub, strand.Endpoint, extProgress);
            float nodeR = (isActive ? 4.4f : 2.7f) * pxScale;

            if (isActive)
            {
                float haloR = nodeR * 4.5f;
                GradientStop[] stops =
                [
                    new GradientStop(0.0f, state.Palette.Highlight.ToColor4(0.40f * extProgress * masterAlpha)),
                    new GradientStop(0.55f, state.Palette.Highlight.ToColor4(0.12f * extProgress * masterAlpha)),
                    new GradientStop(1.0f, new Color4(0f, 0f, 0f, 0f))
                ];
                using ID2D1GradientStopCollection stopCol = context.CreateGradientStopCollection(stops);
                using ID2D1RadialGradientBrush haloBrush = context.CreateRadialGradientBrush(
                    new RadialGradientBrushProperties
                    {
                        Center = tip,
                        GradientOriginOffset = Vector2.Zero,
                        RadiusX = haloR,
                        RadiusY = haloR
                    },
                    stopCol);
                context.FillEllipse(new Ellipse(tip, haloR, haloR), haloBrush);
            }

            RgbaColor nodeColor = isActive ? state.Palette.Highlight : state.Palette.PrimaryText;
            float nodeAlpha = (isActive ? 1.0f : Math.Max(0.45f, 0.72f - age * 0.05f)) * masterAlpha;
            using (ID2D1SolidColorBrush nodeBrush = context.CreateSolidColorBrush(nodeColor.ToColor4(nodeAlpha)))
            {
                context.FillEllipse(new Ellipse(tip, nodeR, nodeR), nodeBrush);
            }

            // Measure label and anchor outside the radial spoke endpoint
            float fontSize = isActive ? activeFontSize : settledFontSize;
            FontWeight weight = isActive ? FontWeight.SemiBold : FontWeight.Regular;

            (IDWriteTextLayout layout, TextMeasurement metrics) = ShipSceneRenderer.MeasureClampedSingleLine(
                textCache,
                word.Text,
                state.FontFamilyName,
                fontSize,
                maxWordWidth,
                weight);

            Rect solvedRect = SolveWebLabelPosition(
                strand.Endpoint,
                strand.Direction,
                metrics.WidthDip,
                metrics.HeightDip,
                w,
                h,
                nodeR + fontSize * 0.30f,
                placedLabels);

            placedLabels.Add(solvedRect);

            float textAlpha = (isActive ? 1.0f : Math.Max(0.45f, 0.72f - age * 0.06f)) * extProgress * masterAlpha;
            RgbaColor textCol = isActive ? state.Palette.PrimaryText : state.Palette.SecondaryText;

            using ID2D1SolidColorBrush textBrush = context.CreateSolidColorBrush(textCol.ToColor4(textAlpha));
            context.DrawTextLayout(new Vector2(solvedRect.X, solvedRect.Y), layout, textBrush, DrawTextOptions.EnableColorFont);
        }
    }

    private static IReadOnlyList<WebStrandNode> BuildWebStrands(
        in ClassicPhraseView phrase,
        in SceneFrameState state,
        Vector2 hub,
        float minDim)
    {
        int count = phrase.Words.Count;
        if (count == 0)
        {
            return [];
        }

        DeterministicRng rng = new(state.DeterministicSeed, state.Document.TrackId, phrase.LineIndex, salt: 919);
        float startAngle = -MathF.PI * 0.65f + rng.NextFloat(-0.28f, 0.28f);
        float angleStep = (MathF.PI * 1.88f) / Math.Max(3, count);

        List<WebStrandNode> list = new(count);
        for (int i = 0; i < count; i++)
        {
            float jitterA = rng.NextFloat(-0.12f, 0.12f) * angleStep;
            float angle = startAngle + i * angleStep + jitterA;
            Vector2 dir = new(MathF.Cos(angle), MathF.Sin(angle));

            // Alternating radial tiers keep generous negative space and separate adjacent labels
            float tier = (i % 3) switch
            {
                0 => 0.27f,
                1 => 0.35f,
                _ => 0.22f
            };
            float radius = minDim * (tier + rng.NextFloat(-0.018f, 0.022f));
            // Stretch slightly along 16:9 horizontal axis
            Vector2 endpoint = new(
                hub.X + dir.X * radius * 1.18f,
                hub.Y + dir.Y * radius * 0.94f);

            Vector2 actualVec = endpoint - hub;
            float actualRadius = actualVec.Length();
            Vector2 actualDir = actualRadius > 0.001f ? (actualVec / actualRadius) : dir;

            list.Add(new WebStrandNode(angle, actualDir, actualRadius, endpoint));
        }

        return list;
    }

    private static Rect SolveWebLabelPosition(
        Vector2 endpoint,
        Vector2 outwardDir,
        float labelW,
        float labelH,
        float canvasW,
        float canvasH,
        float radialGap,
        IReadOnlyList<Rect> existing)
    {
        float marginX = canvasW * 0.055f;
        float marginY = canvasH * 0.065f;
        Vector2 tangent = new(-outwardDir.Y, outwardDir.X);

        for (int attempt = 0; attempt < 8; attempt++)
        {
            float extraRadial = (attempt / 2) * (labelH * 0.45f);
            float tangentShift = (attempt == 0)
                ? 0f
                : ((attempt % 2 == 1 ? 1f : -1f) * ((attempt + 1) / 2) * (labelH * 0.58f));

            Vector2 anchor = endpoint + outwardDir * (radialGap + extraRadial) + tangent * tangentShift;

            float x;
            if (outwardDir.X >= 0.22f)
            {
                x = anchor.X;
            }
            else if (outwardDir.X <= -0.22f)
            {
                x = anchor.X - labelW;
            }
            else
            {
                x = anchor.X - labelW * 0.5f;
            }

            float y = anchor.Y - labelH * 0.5f;
            if (outwardDir.Y > 0.55f)
            {
                y = anchor.Y;
            }
            else if (outwardDir.Y < -0.55f)
            {
                y = anchor.Y - labelH;
            }

            x = Math.Clamp(x, marginX, Math.Max(marginX, canvasW - marginX - labelW));
            y = Math.Clamp(y, marginY, Math.Max(marginY, canvasH - marginY - labelH));

            Rect candidate = new(x, y, labelW, labelH);
            Rect padded = new(x - 6f, y - 3f, labelW + 12f, labelH + 6f);

            bool collision = false;
            for (int i = 0; i < existing.Count; i++)
            {
                if (BranchesSceneRenderer.RectsOverlap(padded, existing[i]))
                {
                    collision = true;
                    break;
                }
            }

            if (!collision || attempt == 7)
            {
                return candidate;
            }
        }

        return new Rect(endpoint.X, endpoint.Y, labelW, labelH);
    }

    private static void DrawPartialQuadraticArc(
        ID2D1DeviceContext context,
        Vector2 p0,
        Vector2 p1,
        Vector2 p2,
        float t,
        ID2D1Brush brush,
        float strokeWidth,
        ID2D1StrokeStyle strokeStyle)
    {
        t = Math.Clamp(t, 0f, 1f);
        if (t <= 0.005f)
        {
            return;
        }

        Vector2 q0 = Vector2.Lerp(p0, p1, t);
        Vector2 q1 = Vector2.Lerp(p1, p2, t);
        Vector2 r = Vector2.Lerp(q0, q1, t);

        using ID2D1PathGeometry geo = context.Factory.CreatePathGeometry();
        using (ID2D1GeometrySink sink = geo.Open())
        {
            sink.BeginFigure(p0, FigureBegin.Hollow);
            sink.AddQuadraticBezier(new QuadraticBezierSegment
            {
                Point1 = q0,
                Point2 = r
            });
            sink.EndFigure(FigureEnd.Open);
            sink.Close();
        }
        context.DrawGeometry(geo, brush, strokeWidth, strokeStyle);
    }

    private readonly record struct WebStrandNode(
        float AngleRad,
        Vector2 Direction,
        float Radius,
        Vector2 Endpoint);
}
