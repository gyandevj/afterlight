using System.Numerics;
using Afterlight.Core;
using Afterlight.Rendering.Text;
using Vortice.Direct2D1;
using Vortice.DirectWrite;
using Vortice.Mathematics;

namespace Afterlight.Rendering.Scenes.Classic;

/// <summary>
/// Branches scene renderer (<see cref="StyleId.Branches"/>):
/// A gently bending organic trunk draws through the center as the phrase progresses.
/// Each word grows a short alternating branch, terminal node, and label while leaving the earlier portion visible but dim,
/// making the silhouette visibly organic at a glance.
/// </summary>
public sealed class BranchesSceneRenderer : ISceneRenderer
{
    public StyleId StyleId => StyleId.Branches;
    public string DisplayName => "Branches";
    public string FamilyName => "Classic";
    public string Description => "A gently bending botanical trunk grows alternating branches, terminal nodes, and labels as the phrase unfolds.";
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
        float settledFontSize = Math.Clamp(activeFontSize * 0.68f, 15f, 54f);
        float maxWordWidth = w * 0.34f;

        IReadOnlyList<BranchNodeGeometry> nodes = BuildBranchGeometry(in phrase, in state, minDim);
        if (nodes.Count == 0)
        {
            return;
        }

        int activeIdx = phrase.ActiveWordIndex;
        float masterAlpha = phrase.PhraseFadeAlpha;

        using ID2D1StrokeStyle roundStroke = context.Factory.CreateStrokeStyle(new StrokeStyleProperties
        {
            StartCap = CapStyle.Round,
            EndCap = CapStyle.Round,
            LineJoin = LineJoin.Round
        });

        // 1. Draw the gently bending main trunk segments up to the currently active word
        Vector2 rootPoint = nodes[0].RootAnchor;
        for (int i = 0; i <= activeIdx && i < nodes.Count; i++)
        {
            BranchNodeGeometry node = nodes[i];
            ClassicWordCue word = phrase.Words[i];
            float growth = ClassicSceneTimingHelper.ComputeWordEntryProgress(in word, state.TimeSeconds, 0.19f, state.ReducedMotion);
            if (growth <= 0.005f)
            {
                continue;
            }

            Vector2 segStart = (i == 0) ? rootPoint : nodes[i - 1].TrunkFork;
            Vector2 segCtrl1 = Vector2.Lerp(segStart, node.TrunkCtrl, 0.65f);
            Vector2 segCtrl2 = node.TrunkCtrl;
            Vector2 segEnd = node.TrunkFork;

            int age = activeIdx - i;
            float trunkAlpha = (age == 0 ? 0.88f : Math.Max(0.36f, 0.64f - age * 0.06f)) * masterAlpha;
            float strokeW = Math.Max(1.3f, (3.2f - i * 0.22f) * (minDim / 1080f));

            RgbaColor trunkColor = age == 0
                ? RgbaColor.Lerp(state.Palette.SecondaryText, state.Palette.Highlight, 0.42f)
                : state.Palette.SecondaryText;

            using ID2D1SolidColorBrush trunkBrush = context.CreateSolidColorBrush(trunkColor.ToColor4(trunkAlpha));
            DrawPartialCubicBezier(context, segStart, segCtrl1, segCtrl2, segEnd, growth, trunkBrush, strokeW, roundStroke);
        }

        // 2. Draw alternating offshoot branches, terminal nodes, and collision-safe word labels
        List<Rect> occupiedLabelRects = new(nodes.Count);

        for (int i = 0; i <= activeIdx && i < nodes.Count; i++)
        {
            BranchNodeGeometry node = nodes[i];
            ClassicWordCue word = phrase.Words[i];
            int age = activeIdx - i;
            bool isActive = i == activeIdx;

            float rawEntry = ClassicSceneTimingHelper.ComputeWordEntryProgress(in word, state.TimeSeconds, 0.20f, state.ReducedMotion);
            // Branch sprouts as trunk reaches the fork
            float branchGrowth = Math.Clamp((rawEntry - 0.15f) / 0.85f, 0f, 1f);
            if (state.ReducedMotion)
            {
                branchGrowth = rawEntry;
            }

            if (branchGrowth <= 0.01f)
            {
                continue;
            }

            float branchAlpha = (isActive ? 0.94f : Math.Max(0.36f, 0.58f - age * 0.05f)) * masterAlpha;
            float branchStrokeW = Math.Max(1.1f, (isActive ? 2.2f : 1.55f) * (minDim / 1080f));

            RgbaColor branchCol = isActive
                ? RgbaColor.Lerp(state.Palette.Highlight, state.Palette.PrimaryText, 0.25f)
                : state.Palette.SecondaryText;

            using (ID2D1SolidColorBrush branchBrush = context.CreateSolidColorBrush(branchCol.ToColor4(branchAlpha)))
            {
                DrawPartialCubicBezier(
                    context,
                    node.TrunkFork,
                    node.BranchCtrl1,
                    node.BranchCtrl2,
                    node.TerminalTip,
                    branchGrowth,
                    branchBrush,
                    branchStrokeW,
                    roundStroke);

                // Subtle secondary twig offshoot for unmistakable botanical silhouette
                if (branchGrowth > 0.55f)
                {
                    float twigT = (branchGrowth - 0.55f) / 0.45f;
                    Vector2 twigEnd = Vector2.Lerp(node.TwigFork, node.TwigTip, twigT);
                    context.DrawLine(node.TwigFork, twigEnd, branchBrush, branchStrokeW * 0.72f, roundStroke);
                }
            }

            Vector2 currentTip = EvaluateCubicBezier(node.TrunkFork, node.BranchCtrl1, node.BranchCtrl2, node.TerminalTip, branchGrowth);

            // Terminal botanical bud / node
            float budRadius = (isActive ? 4.8f : 3.1f) * Math.Max(0.85f, minDim / 1080f);
            if (isActive)
            {
                float haloR = budRadius * 4.2f;
                GradientStop[] stops =
                [
                    new GradientStop(0.0f, state.Palette.Highlight.ToColor4(0.42f * branchGrowth * masterAlpha)),
                    new GradientStop(0.55f, state.Palette.Highlight.ToColor4(0.14f * branchGrowth * masterAlpha)),
                    new GradientStop(1.0f, new Color4(0f, 0f, 0f, 0f))
                ];
                using ID2D1GradientStopCollection stopCol = context.CreateGradientStopCollection(stops);
                using ID2D1RadialGradientBrush haloBrush = context.CreateRadialGradientBrush(
                    new RadialGradientBrushProperties
                    {
                        Center = currentTip,
                        GradientOriginOffset = Vector2.Zero,
                        RadiusX = haloR,
                        RadiusY = haloR
                    },
                    stopCol);
                context.FillEllipse(new Ellipse(currentTip, haloR, haloR), haloBrush);
            }

            RgbaColor nodeFill = isActive ? state.Palette.Highlight : RgbaColor.Lerp(state.Palette.PrimaryText, state.Palette.SecondaryText, 0.45f);
            using (ID2D1SolidColorBrush budBrush = context.CreateSolidColorBrush(nodeFill.ToColor4(branchAlpha)))
            {
                context.FillEllipse(new Ellipse(currentTip, budRadius, budRadius), budBrush);
            }

            // Word label anchored cleanly outside the terminal node
            float fontSize = isActive ? activeFontSize : settledFontSize;
            FontWeight weight = isActive ? FontWeight.SemiBold : FontWeight.Regular;

            (IDWriteTextLayout layout, TextMeasurement metrics) = ShipSceneRenderer.MeasureClampedSingleLine(
                textCache,
                word.Text,
                state.FontFamilyName,
                fontSize,
                maxWordWidth,
                weight);

            float padX = fontSize * 0.35f;
            float labelX = node.Side > 0
                ? (node.TerminalTip.X + budRadius + padX)
                : (node.TerminalTip.X - budRadius - padX - metrics.WidthDip);
            float labelY = node.TerminalTip.Y - metrics.HeightDip * 0.52f;

            // Clamp inside screen bounds and nudge vertically if overlapping an earlier branch label
            float safeMarginX = w * 0.055f;
            float safeMarginY = h * 0.065f;
            labelX = Math.Clamp(labelX, safeMarginX, Math.Max(safeMarginX, w - safeMarginX - metrics.WidthDip));
            labelY = Math.Clamp(labelY, safeMarginY, Math.Max(safeMarginY, h - safeMarginY - metrics.HeightDip));

            Rect labelRect = new(labelX - 4f, labelY - 2f, metrics.WidthDip + 8f, metrics.HeightDip + 4f);
            for (int attempt = 0; attempt < 6; attempt++)
            {
                bool hit = false;
                foreach (Rect prev in occupiedLabelRects)
                {
                    if (RectsOverlap(labelRect, prev))
                    {
                        hit = true;
                        break;
                    }
                }
                if (!hit)
                {
                    break;
                }

                float shift = (attempt % 2 == 0 ? -1f : 1f) * ((attempt / 2 + 1) * (metrics.HeightDip * 0.72f));
                float candidateY = Math.Clamp(labelY + shift, safeMarginY, Math.Max(safeMarginY, h - safeMarginY - metrics.HeightDip));
                labelRect = new Rect(labelX - 4f, candidateY - 2f, metrics.WidthDip + 8f, metrics.HeightDip + 4f);
            }

            occupiedLabelRects.Add(labelRect);
            Vector2 finalLabelPos = new(labelRect.X + 4f, labelRect.Y + 2f);

            float textAlpha = (isActive ? 1.0f : Math.Max(0.42f, 0.68f - age * 0.06f)) * branchGrowth * masterAlpha;
            RgbaColor textCol = isActive ? state.Palette.PrimaryText : state.Palette.SecondaryText;

            using ID2D1SolidColorBrush textBrush = context.CreateSolidColorBrush(textCol.ToColor4(textAlpha));
            context.DrawTextLayout(finalLabelPos, layout, textBrush, DrawTextOptions.EnableColorFont);
        }
    }

    private static IReadOnlyList<BranchNodeGeometry> BuildBranchGeometry(
        in ClassicPhraseView phrase,
        in SceneFrameState state,
        float minDim)
    {
        int count = phrase.Words.Count;
        if (count == 0)
        {
            return [];
        }

        float w = state.WidthDip;
        float h = state.HeightDip;
        DeterministicRng rng = new(state.DeterministicSeed, state.Document.TrackId, phrase.LineIndex, salt: 701);

        // Organic gently S-bending trunk climbing from bottom-center toward upper-center
        float startX = w * (0.48f + rng.NextFloat(-0.04f, 0.04f));
        float startY = h * 0.82f;
        float endY = h * 0.19f;
        float spanY = startY - endY;
        float waveAmpX = w * 0.055f;
        float wavePhase = rng.NextFloat(0f, MathF.PI * 2f);

        Vector2 rootAnchor = new(startX, startY + minDim * 0.05f);
        List<BranchNodeGeometry> result = new(count);

        for (int i = 0; i < count; i++)
        {
            float tNorm = count == 1 ? 0.5f : (float)i / (count - 1);
            float forkY = startY - tNorm * spanY;
            float bendOffset = MathF.Sin(tNorm * MathF.PI * 1.45f + wavePhase) * waveAmpX;
            float forkX = w * 0.50f + bendOffset;

            Vector2 prevFork = i == 0 ? rootAnchor : result[i - 1].TrunkFork;
            Vector2 trunkFork = new(forkX, forkY);
            Vector2 trunkCtrl = new(
                (prevFork.X + trunkFork.X) * 0.5f + MathF.Cos(tNorm * 3.1f + wavePhase) * (w * 0.022f),
                (prevFork.Y + trunkFork.Y) * 0.5f);

            // Alternating left/right lateral branch with organic angle & length
            float side = ((i % 2) == 0) ? -1f : 1f;
            if (phrase.LineIndex % 2 == 1)
            {
                side = -side;
            }

            float branchLen = minDim * (0.115f + rng.NextFloat(-0.022f, 0.032f));
            float upwardRise = minDim * (0.045f + rng.NextFloat(0.0f, 0.028f));

            Vector2 terminalTip = new(
                trunkFork.X + side * branchLen,
                trunkFork.Y - upwardRise);

            Vector2 branchCtrl1 = new(
                trunkFork.X + side * (branchLen * 0.28f),
                trunkFork.Y - upwardRise * 0.85f);

            Vector2 branchCtrl2 = new(
                trunkFork.X + side * (branchLen * 0.72f),
                trunkFork.Y - upwardRise * 1.12f);

            Vector2 twigFork = EvaluateCubicBezier(trunkFork, branchCtrl1, branchCtrl2, terminalTip, 0.58f);
            Vector2 twigTip = new(
                twigFork.X + side * (branchLen * 0.24f),
                twigFork.Y - upwardRise * 0.68f);

            result.Add(new BranchNodeGeometry(
                RootAnchor: rootAnchor,
                TrunkCtrl: trunkCtrl,
                TrunkFork: trunkFork,
                BranchCtrl1: branchCtrl1,
                BranchCtrl2: branchCtrl2,
                TerminalTip: terminalTip,
                TwigFork: twigFork,
                TwigTip: twigTip,
                Side: side));
        }

        return result;
    }

    internal static void DrawPartialCubicBezier(
        ID2D1DeviceContext context,
        Vector2 p0,
        Vector2 p1,
        Vector2 p2,
        Vector2 p3,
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

        // De Casteljau subdivision at parameter t
        Vector2 q0 = Vector2.Lerp(p0, p1, t);
        Vector2 q1 = Vector2.Lerp(p1, p2, t);
        Vector2 q2 = Vector2.Lerp(p2, p3, t);
        Vector2 r0 = Vector2.Lerp(q0, q1, t);
        Vector2 r1 = Vector2.Lerp(q1, q2, t);
        Vector2 s = Vector2.Lerp(r0, r1, t);

        using ID2D1PathGeometry geo = context.Factory.CreatePathGeometry();
        using (ID2D1GeometrySink sink = geo.Open())
        {
            sink.BeginFigure(p0, FigureBegin.Hollow);
            sink.AddBezier(new BezierSegment
            {
                Point1 = q0,
                Point2 = r0,
                Point3 = s
            });
            sink.EndFigure(FigureEnd.Open);
            sink.Close();
        }
        context.DrawGeometry(geo, brush, strokeWidth, strokeStyle);
    }

    private static Vector2 EvaluateCubicBezier(Vector2 p0, Vector2 p1, Vector2 p2, Vector2 p3, float t)
    {
        float u = 1f - t;
        return u * u * u * p0 +
               3f * u * u * t * p1 +
               3f * u * t * t * p2 +
               t * t * t * p3;
    }

    internal static bool RectsOverlap(Rect a, Rect b)
    {
        return a.Left < b.Right &&
               a.Right > b.Left &&
               a.Top < b.Bottom &&
               a.Bottom > b.Top;
    }

    private readonly record struct BranchNodeGeometry(
        Vector2 RootAnchor,
        Vector2 TrunkCtrl,
        Vector2 TrunkFork,
        Vector2 BranchCtrl1,
        Vector2 BranchCtrl2,
        Vector2 TerminalTip,
        Vector2 TwigFork,
        Vector2 TwigTip,
        float Side);
}
