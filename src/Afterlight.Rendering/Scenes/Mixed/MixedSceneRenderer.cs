using System.Numerics;
using Afterlight.Core;
using Afterlight.Core.Color;
using Afterlight.Core.Motion;
using Afterlight.Rendering.Scenes.ActionCrimeThriller;
using Afterlight.Rendering.Scenes.Classic;
using Afterlight.Rendering.Scenes.Constellation;
using Afterlight.Rendering.Scenes.NativeThread;
using Afterlight.Rendering.Text;
using Vortice.Direct2D1;
using Vortice.DirectWrite;
using Vortice.DXGI;
using Vortice.Mathematics;

namespace Afterlight.Rendering.Scenes.Mixed;

/// <summary>
/// S13 Mixed adaptive multi-style scene renderer (<see cref="StyleId.Mixed"/>, Bible §S13):
/// - Deterministically orchestrates Fisheye, Visual, Codestyle, Web, Constellation, Native Design
///   (and optionally Action Crime Thriller on drops) via <see cref="MixedStyleChoreographer"/>.
/// - Implements <see cref="IDynamicLookSceneRenderer"/> so <see cref="StageCompositor"/> smoothly
///   interpolates <see cref="LookProfile"/>s in linear light across every style transition.
/// - Re-seeds OKLCH palette emphasis per section while honoring curated styles (Native Design).
/// - Executes zero-overhead direct rendering during steady dwell and deterministic offscreen
///   transitions (<c>SharedElementMorph</c>, <c>DepthPush</c>, <c>ZoomThrough</c>, flash-safe
///   <c>GlitchCut</c>, and <c>CalmFade</c>) via isolated reusable <see cref="ID2D1Bitmap1"/> slots.
/// </summary>
public sealed class MixedSceneRenderer : ISceneRenderer, IDynamicLookSceneRenderer, IDisposable
{
    private readonly Dictionary<StyleId, ISceneRenderer> _children;

    private ID2D1DeviceContext? _offCtx;
    private ID2D1Bitmap1? _outBmp;
    private ID2D1Bitmap1? _inBmp;
    private IntPtr _cachedDevicePtr;
    private int _offW;
    private int _offH;
    private float _offDpi;

    private TimelineCacheKey _cachedTimelineKey;
    private MixedTimeline? _cachedTimeline;
    private bool _disposed;

    public MixedSceneRenderer()
    {
        _children = new Dictionary<StyleId, ISceneRenderer>
        {
            [StyleId.Constellation] = new ConstellationSceneRenderer(),
            [StyleId.Codestyle] = new CodestyleSceneRenderer(),
            [StyleId.Web] = new WebSceneRenderer(),
            [StyleId.Fisheye] = new FisheyeSceneRenderer(),
            [StyleId.Visual] = new VisualSceneRenderer(),
            [StyleId.NativeDesign] = new NativeThreadSceneRenderer(),
            [StyleId.ActionCrimeThriller] = new ActionCrimeThrillerSceneRenderer()
        };
    }

    public StyleId StyleId => StyleId.Mixed;
    public string DisplayName => "Mixed";
    public string FamilyName => "Adaptive";
    public string Description => "Song-seeded multi-style director orchestrating Constellation, Codestyle, Web, Fisheye, Visual, and Native Design with seamless transitions and LookProfile morphing.";
    public bool PreservesCuratedPalette => false;
    public LookProfile? DefaultLookProfile => LookProfile.ForStyle(StyleId.Mixed);

    public MixedOptions Options { get; set; } = new();

    public LookProfile? ResolveLookProfile(in SceneFrameState state)
    {
        uint songSeed = SeedHelper.ComputeSongSeed(state.Document.TrackId, state.DeterministicSeed);
        MixedTimeline timeline = GetOrBuildTimeline(state.Document, songSeed);
        return MixedStyleChoreographer.ResolveLookProfile(timeline, state.TimeSeconds, in state);
    }

    public PalettePreset? ResolvePerimeterPalette(in SceneFrameState state)
    {
        if (state.Palette.OledBlackout || !state.Palette.EnableEdgeLight)
        {
            return state.Palette;
        }

        uint songSeed = SeedHelper.ComputeSongSeed(state.Document.TrackId, state.DeterministicSeed);
        MixedTimeline timeline = GetOrBuildTimeline(state.Document, songSeed);
        MixedFrameEvaluation eval = MixedStyleChoreographer.EvaluateAt(timeline, state.TimeSeconds, in state);

        (RgbaColor edge1, RgbaColor edge2, RgbaColor hl) target = GetSectionPerimeterColors(eval.ActiveStyle, eval.SegmentIndex);
        if (eval.IsTransitioning && eval.OutgoingStyle != eval.ActiveStyle)
        {
            (RgbaColor o1, RgbaColor o2, RgbaColor ohl) from = GetSectionPerimeterColors(eval.OutgoingStyle, Math.Max(0, eval.SegmentIndex - 1));
            float t = eval.EasedTransitionProgress;
            target = (
                RgbaColor.Lerp(from.o1, target.edge1, t),
                RgbaColor.Lerp(from.o2, target.edge2, t),
                RgbaColor.Lerp(from.ohl, target.hl, t));
        }

        // Blend 70% style-section signature hue with 30% live album-cover palette so Mixed BOTH
        // shifts color worlds across styles AND adapts organically to warm/cool/mono album covers!
        RgbaColor e1 = RgbaColor.Lerp(target.edge1, state.Palette.EdgePrimary, 0.30f);
        RgbaColor e2 = RgbaColor.Lerp(target.edge2, state.Palette.EdgeSecondary, 0.30f);
        RgbaColor hl = RgbaColor.Lerp(target.hl, state.Palette.Highlight, 0.30f);

        return state.Palette with
        {
            EdgePrimary = e1,
            EdgeSecondary = e2,
            Highlight = hl
        };
    }

    private static (RgbaColor Edge1, RgbaColor Edge2, RgbaColor Highlight) GetSectionPerimeterColors(StyleId style, int segmentIndex) => style switch
    {
        StyleId.Constellation => segmentIndex >= 10
            ? (RgbaColor.FromHex("#D6A8FF"), RgbaColor.FromHex("#FF9CB8"), RgbaColor.FromHex("#F5E8FF")) // Outro twilight silver-rose
            : (RgbaColor.FromHex("#FF9CB8"), RgbaColor.FromHex("#C7A6FF"), RgbaColor.FromHex("#FFE8F0")), // Rose-starlight
        StyleId.Visual => segmentIndex >= 10
            ? (RgbaColor.FromHex("#FF7EB6"), RgbaColor.FromHex("#5CE1A8"), RgbaColor.FromHex("#FFF2E2")) // Final Chorus vibrant rose-emerald
            : (RgbaColor.FromHex("#FFD17A"), RgbaColor.FromHex("#FF8468"), RgbaColor.FromHex("#FFF4D8")), // Warm cinema gold-coral
        StyleId.Codestyle => segmentIndex >= 7
            ? (RgbaColor.FromHex("#4BD8FF"), RgbaColor.FromHex("#7B6CFF"), RgbaColor.FromHex("#E4F7FF")) // Verse 2 cyan-indigo
            : (RgbaColor.FromHex("#7A6BFF"), RgbaColor.FromHex("#4ED9FF"), RgbaColor.FromHex("#E2E8FF")), // Electric indigo-cyan
        StyleId.Web => (RgbaColor.FromHex("#9AB8FF"), RgbaColor.FromHex("#C8DCFF"), RgbaColor.FromHex("#F2F7FF")), // Cool silk-blue
        StyleId.Fisheye => segmentIndex >= 8
            ? (RgbaColor.FromHex("#FF3B7F"), RgbaColor.FromHex("#B85CFF"), RgbaColor.FromHex("#FFE5F0")) // Drop 2 electric crimson-magenta
            : (RgbaColor.FromHex("#FFB27A"), RgbaColor.FromHex("#FF6A4A"), RgbaColor.FromHex("#FFF0DC")), // Drop 1 warm amber-ember
        StyleId.NativeDesign => (RgbaColor.FromHex("#6B93FF"), RgbaColor.FromHex("#4A6CF7"), RgbaColor.FromHex("#DCE6FF")), // iOS periwinkle-cobalt
        StyleId.ActionCrimeThriller => (RgbaColor.FromHex("#FF2A2A"), RgbaColor.FromHex("#FF8C42"), RgbaColor.FromHex("#FFE5E5")), // Signal red
        _ => (RgbaColor.FromHex("#FF9CB8"), RgbaColor.FromHex("#8A7BFF"), RgbaColor.FromHex("#FFF0F5"))
    };

    public MixedTimeline GetTimeline(LyricDocument doc, uint deterministicSeed)
    {
        uint songSeed = SeedHelper.ComputeSongSeed(doc.TrackId, deterministicSeed);
        return GetOrBuildTimeline(doc, songSeed);
    }

    public void Render(
        ID2D1DeviceContext context,
        IDWriteFactory writeFactory,
        TextLayoutCache textCache,
        in SceneFrameState state)
    {
        if (state.WidthDip <= 8f || state.HeightDip <= 8f)
        {
            return;
        }

        if (state.Document.Lines.Count == 0 ||
            state.Document.Precision is TimingPrecision.Instrumental or TimingPrecision.None)
        {
            return;
        }

        uint songSeed = SeedHelper.ComputeSongSeed(state.Document.TrackId, state.DeterministicSeed);
        MixedTimeline timeline = GetOrBuildTimeline(state.Document, songSeed);
        MixedFrameEvaluation eval = MixedStyleChoreographer.EvaluateAt(timeline, state.TimeSeconds, in state);

        ISceneRenderer activeRenderer = ResolveChild(eval.ActiveStyle);
        SceneFrameState activeState = BuildChildState(in state, activeRenderer, eval.ActiveStyle, eval.SegmentIndex, songSeed);

        // Steady-state dwell (or ReducedMotion instant clean cut): zero offscreen copy overhead!
        if (!eval.IsTransitioning || eval.OutgoingStyle == eval.ActiveStyle || state.ReducedMotion)
        {
            RenderChildOrIntro(context, writeFactory, textCache, activeRenderer, eval.ActiveStyle, in activeState);
            return;
        }

        // Transition window: render outgoing & incoming styles into isolated offscreen D2D1 bitmaps
        // (zero PushLayer GPU jitter, 100% SHA-256 bit-exact!) and composite the authored choreography!
        ISceneRenderer outgoingRenderer = ResolveChild(eval.OutgoingStyle);
        SceneFrameState outgoingState = BuildChildState(in state, outgoingRenderer, eval.OutgoingStyle, Math.Max(0, eval.SegmentIndex - 1), songSeed);

        context.GetDpi(out float dpiX, out float dpiY);
        float dpi = dpiX > 1f ? dpiX : 96f;
        float dpiScale = dpi / 96f;
        int wPx = Math.Max(8, (int)MathF.Round(state.WidthDip * dpiScale));
        int hPx = Math.Max(8, (int)MathF.Round(state.HeightDip * dpiScale));

        EnsureOffscreenSurfaces(context, wPx, hPx, dpi);
        if (_offCtx is null || _outBmp is null || _inBmp is null)
        {
            RenderChildOrIntro(context, writeFactory, textCache, activeRenderer, eval.ActiveStyle, in activeState);
            return;
        }

        RenderChildToBitmap(_offCtx, _outBmp, dpi, outgoingRenderer, eval.OutgoingStyle, writeFactory, textCache, in outgoingState);
        RenderChildToBitmap(_offCtx, _inBmp, dpi, activeRenderer, eval.ActiveStyle, writeFactory, textCache, in activeState);

        CompositeTransition(context, textCache, _outBmp, _inBmp, in state, in eval, songSeed);
    }

    private static void RenderChildOrIntro(
        ID2D1DeviceContext context,
        IDWriteFactory writeFactory,
        TextLayoutCache textCache,
        ISceneRenderer renderer,
        StyleId childStyle,
        in SceneFrameState state)
    {
        renderer.Render(context, writeFactory, textCache, in state);

        // Bible §S9/S13 K1 Intro Title Crest: before the first lyric line starts, Constellation displays
        // sparse starlight dust + a luminous centered 4-point star crest and song title/artist!
        if (childStyle == StyleId.Constellation &&
            state.Document.Lines.Count > 0 &&
            state.Document.Precision != TimingPrecision.PlainText &&
            state.TimeSeconds < state.Document.Lines[0].StartSeconds - 0.15)
        {
            RenderConstellationIntroCrest(context, textCache, in state);
        }
    }

    private static void RenderConstellationIntroCrest(
        ID2D1DeviceContext context,
        TextLayoutCache textCache,
        in SceneFrameState state)
    {
        float w = state.WidthDip;
        float h = state.HeightDip;
        double t = state.TimeSeconds;
        double firstStart = state.Document.Lines[0].StartSeconds;

        // Smooth fade-in from 0..0.8s and gentle fade-out approaching first lyric onset
        float fadeIn = (float)Math.Clamp(t / 0.85, 0.0, 1.0);
        float fadeOut = (float)Math.Clamp((firstStart - 0.20 - t) / 0.90, 0.0, 1.0);
        float alpha = MotionMath.Ease(fadeIn, EasingKind.ExpoOut) * MotionMath.Ease(fadeOut, EasingKind.SineInOut);
        if (alpha <= 0.01f) return;

        float breath = 1f + 0.07f * MathF.Sin((float)(t * Math.PI * 2.0 / 2.8));
        Vector2 starCenter = new(w * 0.50f, h * 0.36f);
        Vector2 leftStar = new(w * 0.31f, h * 0.42f);
        Vector2 rightStar = new(w * 0.69f, h * 0.42f);

        using ID2D1SolidColorBrush brush = context.CreateSolidColorBrush(new Color4(1f, 0.72f, 0.84f, 0.08f * alpha));

        // Multi-ring soft rose fairy aura (zero hard edge)
        float auraR = h * 0.115f * breath;
        for (int ring = 4; ring >= 1; ring--)
        {
            float frac = ring / 4f;
            float ringAlpha = (1f - frac * 0.78f) * 0.16f * alpha;
            brush.Color = new Color4(1.0f, 0.68f + 0.18f * (1f - frac), 0.82f + 0.12f * (1f - frac), ringAlpha);
            context.FillEllipse(new Ellipse(starCenter, auraR * frac, auraR * frac), brush);
        }

        // Delicate constellation hairline rays flanking the hero star
        brush.Color = new Color4(0.95f, 0.86f, 0.94f, 0.34f * alpha);
        context.DrawLine(leftStar, starCenter, brush, 1.1f);
        context.DrawLine(starCenter, rightStar, brush, 1.1f);

        // Endpoint small 4-point stars + central luminous 4-point star
        DrawSimpleFourPointStar(context, brush, leftStar, h * 0.0085f, new Color4(0.92f, 0.88f, 0.98f, 0.78f * alpha));
        DrawSimpleFourPointStar(context, brush, rightStar, h * 0.0085f, new Color4(0.92f, 0.88f, 0.98f, 0.78f * alpha));
        DrawSimpleFourPointStar(context, brush, starCenter, h * 0.024f * breath, new Color4(1f, 0.98f, 1f, 0.98f * alpha));

        // Luminous Instrument Serif Italic song title (crisp >= 7.5% height for 160x90 thumbnail & 3-meter legibility)
        string title = string.IsNullOrWhiteSpace(state.Document.Title) ? "Afterlight" : state.Document.Title;
        float titleSize = Math.Clamp(h * 0.082f * state.TextSizeScale, 28f, 108f);
        (IDWriteTextLayout titleLayout, TextMeasurement tm) = textCache.GetMeasuredLayout(
            title,
            "Instrument Serif",
            titleSize,
            maxWidthDip: w * 0.82f,
            maxHeightDip: h * 0.24f,
            fontWeight: FontWeight.SemiBold,
            fontStyle: FontStyle.Italic,
            wordWrapping: WordWrapping.NoWrap);

        Vector2 titlePos = new((w - tm.WidthDip) * 0.5f, h * 0.49f);
        // Subtle rose bloom behind title
        brush.Color = new Color4(1.0f, 0.70f, 0.84f, 0.18f * alpha);
        context.DrawTextLayout(titlePos + new Vector2(0f, 2f), titleLayout, brush, DrawTextOptions.None);
        brush.Color = new Color4(0.98f, 0.96f, 1.0f, 0.96f * alpha);
        context.DrawTextLayout(titlePos, titleLayout, brush, DrawTextOptions.None);

        // Artist subtitle + subtle constellation section eyebrow
        string artist = string.IsNullOrWhiteSpace(state.Document.Artist) ? "AFTERLIGHT" : state.Document.Artist.ToUpperInvariant();
        float artistSize = Math.Clamp(h * 0.025f * state.TextSizeScale, 13f, 30f);
        (IDWriteTextLayout artistLayout, TextMeasurement am) = textCache.GetMeasuredLayout(
            artist,
            "Inter Tight",
            artistSize,
            maxWidthDip: w * 0.70f,
            maxHeightDip: h * 0.08f,
            fontWeight: FontWeight.Medium,
            wordWrapping: WordWrapping.NoWrap);

        Vector2 artistPos = new((w - am.WidthDip) * 0.5f, titlePos.Y + tm.HeightDip + h * 0.022f);
        brush.Color = new Color4(0.96f, 0.78f, 0.88f, 0.80f * alpha);
        context.DrawTextLayout(artistPos, artistLayout, brush, DrawTextOptions.None);
    }

    private static void DrawSimpleFourPointStar(
        ID2D1DeviceContext context,
        ID2D1SolidColorBrush brush,
        Vector2 center,
        float radius,
        Color4 color)
    {
        brush.Color = color;
        float thin = MathF.Max(1.3f, radius * 0.14f);
        context.DrawLine(new Vector2(center.X - radius, center.Y), new Vector2(center.X + radius, center.Y), brush, thin);
        context.DrawLine(new Vector2(center.X, center.Y - radius), new Vector2(center.X, center.Y + radius), brush, thin);
        float diag = radius * 0.44f;
        context.DrawLine(new Vector2(center.X - diag, center.Y - diag), new Vector2(center.X + diag, center.Y + diag), brush, thin * 0.7f);
        context.DrawLine(new Vector2(center.X - diag, center.Y + diag), new Vector2(center.X + diag, center.Y - diag), brush, thin * 0.7f);
        context.FillEllipse(new Ellipse(center, radius * 0.24f, radius * 0.24f), brush);
    }

    private void CompositeTransition(
        ID2D1DeviceContext context,
        TextLayoutCache textCache,
        ID2D1Bitmap1 outBmp,
        ID2D1Bitmap1 inBmp,
        in SceneFrameState state,
        in MixedFrameEvaluation eval,
        uint songSeed)
    {
        float w = state.WidthDip;
        float h = state.HeightDip;
        float p = Math.Clamp(eval.EasedTransitionProgress, 0f, 1f);
        Rect fullRect = new(0f, 0f, w, h);
        Vector2 center = new(w * 0.5f, h * 0.5f);
        Matrix3x2 prev = context.Transform;

        switch (eval.TransitionKind)
        {
            case MixedTransitionKind.CalmFade:
            {
                // Clean non-overlapping cinema dip-fade: outgoing clears by p=0.44, brief optical breath, incoming emerges cleanly on [0.52..1.00]!
                context.Transform = prev;
                if (p < 0.44f)
                {
                    float u = 1f - MotionMath.Ease(p / 0.44f, EasingKind.SineInOut);
                    context.DrawBitmap(outBmp, fullRect, u, BitmapInterpolationMode.Linear, null);
                }
                else if (p > 0.52f)
                {
                    float u = MotionMath.Ease((p - 0.52f) / 0.48f, EasingKind.SineInOut);
                    context.DrawBitmap(inBmp, fullRect, u, BitmapInterpolationMode.Linear, null);
                }
                else
                {
                    // Subtle ambient optical breath during the 8% handoff gap so the frame stays alive without text collision
                    float breathU = MathF.Sin(((p - 0.44f) / 0.08f) * MathF.PI);
                    (RgbaColor e1, _, _) = GetSectionPerimeterColors(eval.ActiveStyle, eval.SegmentIndex);
                    using ID2D1SolidColorBrush breathBrush = context.CreateSolidColorBrush(e1.ToColor4(0.11f * breathU));
                    context.FillEllipse(new Ellipse(center, w * 0.24f, h * 0.20f), breathBrush);
                }
                break;
            }

            case MixedTransitionKind.DepthPush:
            {
                // Non-overlapping depth handoff: outgoing scales back to 0.84 and clears by p=0.44; incoming pushes forward from 1.14 -> 1.00 on [0.50..1.00]!
                if (p < 0.44f)
                {
                    float u = p / 0.44f;
                    float outScale = 1.00f - 0.16f * MotionMath.Ease(u, EasingKind.ExpoOut);
                    float outAlpha = 1f - u * u;
                    context.Transform = Matrix3x2.CreateScale(outScale, outScale, center) * prev;
                    context.DrawBitmap(outBmp, fullRect, outAlpha, BitmapInterpolationMode.Linear, null);
                }
                else if (p > 0.50f)
                {
                    float u = (p - 0.50f) / 0.50f;
                    float inScale = 1.14f - 0.14f * MotionMath.Ease(u, EasingKind.ExpoOut);
                    float inAlpha = MotionMath.Ease(u, EasingKind.ExpoOut);
                    context.Transform = Matrix3x2.CreateScale(inScale, inScale, center) * prev;
                    context.DrawBitmap(inBmp, fullRect, inAlpha, BitmapInterpolationMode.Linear, null);
                }
                break;
            }

            case MixedTransitionKind.ZoomThrough:
            {
                // Non-overlapping camera fly-through: outgoing zooms past viewer (1.0 -> 1.48) clearing by p=0.44; incoming emerges from depth (0.74 -> 1.0) on [0.48..1.00]!
                if (p < 0.44f)
                {
                    float u = p / 0.44f;
                    float outScale = 1.00f + 0.48f * (u * u);
                    float outAlpha = Math.Clamp(1f - u * 1.12f, 0f, 1f);
                    context.Transform = Matrix3x2.CreateScale(outScale, outScale, center) * prev;
                    context.DrawBitmap(outBmp, fullRect, outAlpha, BitmapInterpolationMode.Linear, null);
                }
                else if (p > 0.48f)
                {
                    float u = (p - 0.48f) / 0.52f;
                    float easeU = MotionMath.Ease(u, EasingKind.ExpoOut);
                    float inScale = 0.74f + 0.26f * easeU;
                    context.Transform = Matrix3x2.CreateScale(inScale, inScale, center) * prev;
                    context.DrawBitmap(inBmp, fullRect, easeU, BitmapInterpolationMode.Linear, null);
                }

                // Crisp kinetic speed-ring pulse peaking right at the fly-through handoff (p = 0.46)
                float ringBell = MathF.Max(0f, 1f - MathF.Abs(p - 0.46f) / 0.22f);
                if (ringBell > 0.02f)
                {
                    context.Transform = prev;
                    (RgbaColor e1, _, _) = GetSectionPerimeterColors(eval.ActiveStyle, eval.SegmentIndex);
                    using ID2D1SolidColorBrush ringBrush = context.CreateSolidColorBrush(e1.ToColor4(0.24f * ringBell));
                    float rx = w * (0.22f + 0.34f * p);
                    float ry = h * (0.22f + 0.34f * p);
                    context.DrawEllipse(new Ellipse(center, rx, ry), ringBrush, MathF.Max(1.5f, h * 0.0028f));
                }
                break;
            }

            case MixedTransitionKind.GlitchCut:
            {
                // High-energy <= 150ms drop cut: hard single-source switch at p=0.38 (NEVER overlapping outgoing & incoming!),
                // 5 crisp unequal horizontal RGB-chromatic slices decaying to 0 by p=1.0 + FlashLimiter-safe scan cut!
                float envelope = MathF.Sin(p * MathF.PI);
                float decay = p < 0.38f ? (p / 0.38f) : (1f - (p - 0.38f) / 0.62f);
                float maxShift = w * 0.034f * Math.Clamp(decay, 0f, 1f);
                ID2D1Bitmap1 activeBmp = p < 0.38f ? outBmp : inBmp;

                context.Transform = prev;
                ReadOnlySpan<float> yStops = [0.00f, 0.18f, 0.39f, 0.62f, 0.81f, 1.00f];
                ReadOnlySpan<float> dirs = [-1.15f, 1.40f, -0.65f, 1.25f, -0.95f];

                for (int b = 0; b < 5; b++)
                {
                    float y0 = h * yStops[b];
                    float bh = h * (yStops[b + 1] - yStops[b]);
                    float dx = dirs[b] * maxShift;
                    Rect srcBand = new(0f, y0, w, bh);
                    Rect dstBand = new(dx, y0, w, bh);
                    context.DrawBitmap(activeBmp, dstBand, 1.0f, BitmapInterpolationMode.Linear, srcBand);
                }

                // Crisp RGB-chromatic accent bars flanking the two highest-displacement slice seams
                if (decay > 0.12f)
                {
                    (RgbaColor e1, RgbaColor e2, _) = GetSectionPerimeterColors(eval.ActiveStyle, eval.SegmentIndex);
                    using ID2D1SolidColorBrush glitchBrush = context.CreateSolidColorBrush(e1.ToColor4(0.55f * decay));
                    float barH = MathF.Max(2.5f, h * 0.0045f);
                    context.FillRectangle(new Rect(0f, h * 0.39f - barH * 0.5f, w, barH), glitchBrush);
                    glitchBrush.Color = e2.ToColor4(0.45f * decay);
                    context.FillRectangle(new Rect(0f, h * 0.62f - barH * 0.5f, w, barH * 0.8f), glitchBrush);
                }

                // Stateless flash-safe luminous drop flash (transitions >= 6s apart -> <= 0.17 Hz << 3 Hz cap)
                var flashGuard = new FlashLimiter();
                float flashAlpha = flashGuard.EvaluateFlashAmplitude(
                    state.TimeSeconds,
                    requestedAmplitude: envelope * 0.30f,
                    reduceFlashing: state.ReduceFlashing);
                if (flashAlpha > 0.02f)
                {
                    using ID2D1SolidColorBrush seam = context.CreateSolidColorBrush(RgbaColor.White.ToColor4(flashAlpha * 0.55f));
                    float seamY = h * (0.24f + 0.52f * p);
                    context.FillRectangle(new Rect(0f, seamY, w, MathF.Max(2f, h * 0.004f)), seam);
                }
                break;
            }

            case MixedTransitionKind.SharedElementMorph:
            default:
            {
                // Clean zero-collision SharedElementMorph:
                // - Outgoing clears completely by p=0.36
                // - Incoming stays hidden until p=0.62, then rises cleanly [0.62..1.00]
                // - Across the clean dark stage [0.16..0.82] (peaking solo at p=0.48!), ONLY the single luminous
                //   shared hero word glides smoothly from Style A to Style B with zero double/triple text!
                if (p < 0.36f)
                {
                    float u = p / 0.36f;
                    float outScale = 1.00f - 0.12f * MotionMath.Ease(u, EasingKind.ExpoOut);
                    context.Transform = Matrix3x2.CreateScale(outScale, outScale, center) * prev;
                    context.DrawBitmap(outBmp, fullRect, 1f - u * u, BitmapInterpolationMode.Linear, null);
                }
                else if (p > 0.62f)
                {
                    float u = (p - 0.62f) / 0.38f;
                    float easeU = MotionMath.Ease(u, EasingKind.ExpoOut);
                    float inScale = 1.08f - 0.08f * easeU;
                    context.Transform = Matrix3x2.CreateScale(inScale, inScale, center) * prev;
                    context.DrawBitmap(inBmp, fullRect, easeU, BitmapInterpolationMode.Linear, null);
                }

                context.Transform = prev;
                DrawSharedElementFlyingWord(context, textCache, in state, in eval, songSeed, p);
                break;
            }
        }

        context.Transform = prev;
    }

    private static void DrawSharedElementFlyingWord(
        ID2D1DeviceContext context,
        TextLayoutCache textCache,
        in SceneFrameState state,
        in MixedFrameEvaluation eval,
        uint songSeed,
        float p)
    {
        if (!ClassicSceneTimingHelper.TryResolveActivePhrase(in state, out ClassicPhraseView phrase))
        {
            return;
        }

        int idx = Math.Clamp(phrase.ActiveWordIndex, 0, phrase.Words.Count - 1);
        string word = phrase.Words[idx].Text;
        if (string.IsNullOrWhiteSpace(word)) return;

        if (p < 0.16f || p > 0.82f) return;

        float w = state.WidthDip;
        float h = state.HeightDip;
        float normP = (p - 0.16f) / 0.66f;
        float arcBell = MathF.Sin(normP * MathF.PI); // peaks cleanly at mid-transition (p = 0.49) when stage is 100% clear!
        if (arcBell <= 0.03f) return;

        // Deterministic origin -> destination arc representing the single hero word gliding from Style A into Style B
        var rng = new DeterministicRng(songSeed ^ (uint)(eval.SegmentIndex * 4099));
        Vector2 startPos = new(w * (0.36f + rng.NextFloat(0f, 0.10f)), h * (0.45f + rng.NextFloat(-0.06f, 0.06f)));
        Vector2 endPos = new(w * (0.52f + rng.NextFloat(-0.05f, 0.05f)), h * (0.50f + rng.NextFloat(-0.04f, 0.04f)));
        Vector2 ctrl = new((startPos.X + endPos.X) * 0.5f, MathF.Min(startPos.Y, endPos.Y) - h * 0.08f);

        float inv = 1f - normP;
        Vector2 pos = inv * inv * startPos + 2f * inv * normP * ctrl + normP * normP * endPos;

        float fontSize = Math.Clamp(h * (0.125f + 0.025f * arcBell), 24f, 156f);
        StyleFontPairing pairing = StyleFontPairings.GetPairing(eval.ActiveStyle);
        (IDWriteTextLayout layout, TextMeasurement m) = textCache.GetMeasuredLayout(
            word,
            pairing.DisplayFamily,
            fontSize,
            maxWidthDip: w * 0.78f,
            maxHeightDip: h * 0.35f,
            fontWeight: FontWeight.ExtraBold,
            wordWrapping: WordWrapping.NoWrap);

        // Soft directional motion echo trail + razor-sharp luminous hero word (NO opaque dark pill!)
        (RgbaColor accent, _, _) = GetSectionPerimeterColors(eval.ActiveStyle, eval.SegmentIndex);
        using ID2D1SolidColorBrush brush = context.CreateSolidColorBrush(accent.ToColor4(0.24f * arcBell));
        Vector2 trailPos = Vector2.Lerp(startPos, pos, 0.78f);
        context.DrawTextLayout(new Vector2(trailPos.X - m.WidthDip * 0.5f, trailPos.Y - m.HeightDip * 0.5f), layout, brush, DrawTextOptions.None);

        brush.Color = RgbaColor.FromHex("#FFFFFF").ToColor4(0.96f * arcBell);
        context.DrawTextLayout(new Vector2(pos.X - m.WidthDip * 0.5f, pos.Y - m.HeightDip * 0.5f), layout, brush, DrawTextOptions.None);
    }

    private static SceneFrameState BuildChildState(
        in SceneFrameState parent,
        ISceneRenderer child,
        StyleId childStyle,
        int segmentIndex,
        uint songSeed)
    {
        // Re-seed section palette cleanly using each style's signature colorway (honoring curated Native Design!)
        (RgbaColor edge1, RgbaColor edge2, RgbaColor hl) secColors = GetSectionPerimeterColors(childStyle, segmentIndex);
        PalettePreset sectionPreset = child.PreservesCuratedPalette
            ? parent.Palette
            : parent.Palette with
            {
                EdgePrimary = RgbaColor.Lerp(secColors.edge1, parent.Palette.EdgePrimary, 0.30f),
                EdgeSecondary = RgbaColor.Lerp(secColors.edge2, parent.Palette.EdgeSecondary, 0.30f),
                Highlight = RgbaColor.Lerp(secColors.hl, parent.Palette.Highlight, 0.30f)
            };

        ScenePalette? reseededPalette = child.PreservesCuratedPalette
            ? parent.ResolvedPalette
            : OklchColorEngine.FromPreset(sectionPreset, childStyle, segmentIndex, songSeed ^ (uint)(segmentIndex * 7919 + 0x513A7));

        uint childSeed = parent.DeterministicSeed ^ (uint)(segmentIndex * 2654435761u ^ 0x513A7u);
        return parent with
        {
            Palette = sectionPreset,
            ResolvedPalette = reseededPalette,
            DeterministicSeed = childSeed
        };
    }

    private static void RenderChildToBitmap(
        ID2D1DeviceContext offCtx,
        ID2D1Bitmap1 targetBmp,
        float dpi,
        ISceneRenderer renderer,
        StyleId childStyle,
        IDWriteFactory writeFactory,
        TextLayoutCache textCache,
        in SceneFrameState state)
    {
        offCtx.Target = targetBmp;
        offCtx.SetDpi(dpi, dpi);
        offCtx.AntialiasMode = AntialiasMode.PerPrimitive;
        offCtx.TextAntialiasMode = Vortice.Direct2D1.TextAntialiasMode.Grayscale;
        offCtx.Transform = Matrix3x2.Identity;

        offCtx.BeginDraw();
        try
        {
            offCtx.Clear(new Color4(0f, 0f, 0f, 0f));
            RenderChildOrIntro(offCtx, writeFactory, textCache, renderer, childStyle, in state);
        }
        finally
        {
            offCtx.EndDraw();
            offCtx.Target = null;
        }
    }

    private void EnsureOffscreenSurfaces(ID2D1DeviceContext mainContext, int wPx, int hPx, float dpi)
    {
        using ID2D1Device device = mainContext.Device;
        IntPtr ptr = device.NativePointer;
        if (_offCtx is not null && _outBmp is not null && _inBmp is not null &&
            _cachedDevicePtr == ptr && _offW == wPx && _offH == hPx && MathF.Abs(_offDpi - dpi) < 0.1f)
        {
            return;
        }

        ReleaseOffscreenSurfaces();
        _cachedDevicePtr = ptr;
        _offCtx = device.CreateDeviceContext(DeviceContextOptions.None);
        var props = new BitmapProperties1(
            new Vortice.DCommon.PixelFormat(Format.B8G8R8A8_UNorm, Vortice.DCommon.AlphaMode.Premultiplied),
            dpi,
            dpi,
            BitmapOptions.Target);
        _outBmp = _offCtx.CreateBitmap(new SizeI(wPx, hPx), props);
        _inBmp = _offCtx.CreateBitmap(new SizeI(wPx, hPx), props);
        _offW = wPx;
        _offH = hPx;
        _offDpi = dpi;
    }

    private ISceneRenderer ResolveChild(StyleId styleId) =>
        _children.TryGetValue(styleId, out ISceneRenderer? r) ? r : _children[StyleId.Constellation];

    private MixedTimeline GetOrBuildTimeline(LyricDocument doc, uint songSeed)
    {
        int allowedHash = 0;
        if (Options.AllowedStyles is not null)
        {
            for (int i = 0; i < Options.AllowedStyles.Count; i++)
            {
                allowedHash = HashCode.Combine(allowedHash, Options.AllowedStyles[i]);
            }
        }

        var key = new TimelineCacheKey(
            doc.TrackId,
            doc.Lines.Count,
            (int)Math.Round(doc.DurationSeconds * 10.0),
            songSeed,
            Options.AllowThrillerOnDrops,
            allowedHash);

        if (_cachedTimeline is not null && _cachedTimelineKey == key)
        {
            return _cachedTimeline;
        }

        _cachedTimeline = MixedStyleChoreographer.BuildTimeline(doc, songSeed, Options);
        _cachedTimelineKey = key;
        return _cachedTimeline;
    }

    private void ReleaseOffscreenSurfaces()
    {
        _outBmp?.Dispose();
        _outBmp = null;
        _inBmp?.Dispose();
        _inBmp = null;
        _offCtx?.Dispose();
        _offCtx = null;
        _offW = 0;
        _offH = 0;
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        ReleaseOffscreenSurfaces();
        foreach (ISceneRenderer child in _children.Values)
        {
            if (child is IDisposable d)
            {
                d.Dispose();
            }
        }
    }

    private readonly record struct TimelineCacheKey(
        string TrackId,
        int LineCount,
        int DurationDeciSeconds,
        uint SongSeed,
        bool AllowThriller,
        int AllowedHash);
}
