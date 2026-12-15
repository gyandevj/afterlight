using System.Globalization;
using System.Numerics;
using Afterlight.Core;
using Afterlight.Core.Color;
using Afterlight.Core.Motion;
using Afterlight.Core.Typography;
using Afterlight.Rendering.Scenes.Classic;
using Afterlight.Rendering.Text;
using Vortice.Direct2D1;
using Vortice.DirectWrite;
using Vortice.Mathematics;

namespace Afterlight.Rendering.Scenes.ActionCrimeThriller;

/// <summary>
/// Flagship S10 Action Crime Thriller scene renderer (<see cref="StyleId.ActionCrimeThriller"/>, Bible S10 — Iteration 2):
/// A noir/tactical thriller title sequence across 3 true visual layers with 8 distinct rotating shots,
/// true pixel-space circular optics, strict left-to-right/top-to-bottom reading order, razor-sharp
/// bloom-controlled Anton/Bebas Neue + Inter Tight 600 + JetBrains Mono typography, high-contrast
/// midground dossier callout cards, Whip-spring kinetic framing brackets, distinct Drop 1 (HeatSignature)
/// vs Drop 2 (TargetLock) freeze-frame impact slams, and FlashLimiter-compliant <= 3 Hz flash/shake safety.
/// Zero weapon imagery, zero gore.
/// </summary>
public sealed class ActionCrimeThrillerSceneRenderer : ISceneRenderer, IDisposable
{
    internal const string HeroAntonFamily = "Anton";
    internal const string HeroBebasFamily = "Bebas Neue";
    internal const string SupportingFontFamily = "Inter Tight";
    internal const string MetadataFontFamily = "JetBrains Mono";

    // Exact Bible S10 palette tokens — crisp cinema bone (#D4CFC4) prevents bloated bloom halos on thick Anton glyphs!
    private static readonly RgbaColor InkBoneSharp = RgbaColor.FromHex("#D6D1C6");
    private static readonly RgbaColor InkBrightSpec = RgbaColor.FromHex("#ECE9E1");
    private static readonly RgbaColor SignalRed = RgbaColor.FromHex("#FF2A2A");
    private static readonly RgbaColor TacticalAmber = RgbaColor.FromHex("#FFB020");
    private static readonly RgbaColor ColdSteel = RgbaColor.FromHex("#7A8CA5");
    private static readonly RgbaColor BrightSteel = RgbaColor.FromHex("#9FB2CC");
    private static readonly RgbaColor CardSurface = RgbaColor.FromHex("#121620");
    private static readonly RgbaColor RedactionCharcoal = RgbaColor.FromHex("#222834");
    private static readonly RgbaColor CyanSplit = RgbaColor.FromHex("#58E4FF");

    private const int DustCount = 84;
    private const int RedactionBarCount = 8;
    private static readonly SpringPreset BracketSpring = SpringPreset.Whip; // 700 / 40

    private readonly float[] _dX = new float[DustCount];
    private readonly float[] _dY = new float[DustCount];
    private readonly float[] _dVx = new float[DustCount];
    private readonly float[] _dVy = new float[DustCount];
    private readonly float[] _dR = new float[DustCount];
    private readonly float[] _dPhase = new float[DustCount];
    private uint _dustSeed = uint.MaxValue;

    private readonly GradientStop[] _stopScratch3 = new GradientStop[3];
    private readonly GradientStop[] _stopScratch4 = new GradientStop[4];
    private readonly List<Rect> _placedBoxesScratch = new(16);
    private readonly List<ResolvedWordDraw> _drawListScratch = new(16);
    private readonly FlashLimiter _flashLimiter = new();

    private ID2D1SolidColorBrush? _brush;
    private ID2D1StrokeStyle? _sharpStroke;
    private ID2D1StrokeStyle? _dashedStroke;
    private IntPtr _cachedDevicePtr;

    private PlanCacheKey _cachedKey;
    private ThrillerPhrasePlan? _cachedPlan;
    private bool _disposed;

    public StyleId StyleId => StyleId.ActionCrimeThriller;
    public string DisplayName => "Action Crime Thriller";
    public string FamilyName => "Flagship";
    public string Description => "A noir-tactical thriller title sequence with 8 rotating dossier shots, target reticles, kinetic framing brackets, and flash-safe drop slams.";
    public bool PreservesCuratedPalette => false;
    public LookProfile? DefaultLookProfile => LookProfile.ForStyle(StyleId.ActionCrimeThriller);

    public void Render(
        ID2D1DeviceContext context,
        IDWriteFactory writeFactory,
        TextLayoutCache textCache,
        in SceneFrameState state)
    {
        if (ClassicSceneTimingHelper.ShouldSkipRender(in state))
        {
            return;
        }

        textCache.SyncFrameContext(state.DpiScale, state.FontFamilyName);
        EnsureDeviceResources(context);

        float w = state.WidthDip;
        float h = state.HeightDip;
        float minDim = MathF.Min(w, h);
        float pxScale = Math.Max(0.25f, minDim / 1080f);
        double t = state.TimeSeconds;
        uint songSeed = SeedHelper.ComputeSongSeed(state.Document.TrackId, state.DeterministicSeed);

        if (!ClassicSceneTimingHelper.TryResolveActivePhrase(in state, out ClassicPhraseView phrase))
        {
            if (state.Document.Precision == TimingPrecision.WordVerified &&
                state.Document.Lines.Count > 0 &&
                t >= 0.0 &&
                t < state.Document.Lines[0].StartSeconds)
            {
                RenderIntroDossier(context, textCache, in state, songSeed, pxScale);
            }
            return;
        }

        float drop = state.DropIntensity;
        float build = state.BuildAmount;
        bool isBuild = state.Section == SongSection.PreChorus || build > 0.25f;
        bool isBridge = state.Section == SongSection.Bridge;
        bool isOutro = state.Section == SongSection.Outro;
        bool isDrop = drop > 0.25f;

        ThrillerShotKind shot = ActionCrimeThrillerShotPlanner.SelectShotForLine(
            state.Document, phrase.LineIndex, state.Section, drop, songSeed);
        ThrillerPhrasePlan plan = GetOrBuildPlan(state.Document, in phrase, shot, songSeed, w, h, state.Section, drop);
        ThrillerMetadata meta = ActionCrimeThrillerShotPlanner.BuildMetadata(
            state.Document, phrase.LineIndex, t, songSeed, shot, state.Section, drop);

        CameraState cam = CameraRig.Evaluate(songSeed, phrase.LineIndex, in state);
        int activeIdx = phrase.ActiveWordIndex;
        ClassicWordCue activeCue = phrase.Words[activeIdx];
        double activeElapsed = Math.Max(0.0, t - activeCue.StartSeconds);

        bool freezeHit = ActionCrimeThrillerShotPlanner.IsFreezeFrameHit(activeElapsed, drop, state.ReducedMotion);
        double bgTime = freezeHit ? activeCue.StartSeconds : t;

        float impactFlash = ActionCrimeThrillerShotPlanner.EvaluateSafeImpactFlash(
            t, activeCue.StartSeconds, drop, state.ReduceFlashing, state.ReducedMotion, _flashLimiter);
        Vector2 shake = ActionCrimeThrillerShotPlanner.EvaluateSafeCameraShake(
            activeElapsed, drop, state.ReduceFlashing, state.ReducedMotion, songSeed ^ (uint)phrase.LineIndex, h, _flashLimiter);

        float outroDim = isOutro ? (0.82f - 0.14f * MotionMath.Ease(state.SectionProgress, EasingKind.SineInOut)) : 1.0f;
        float masterAlpha = Math.Clamp(phrase.PhraseFadeAlpha * cam.BrightnessScale * outroDim, 0f, 1f);
        if (masterAlpha <= 0.01f) return;

        float punchZoom = state.ReducedMotion
            ? 1.0f
            : 1.0f + (isDrop ? drop * 0.060f * (freezeHit ? 1.0f : MathF.Exp((float)(-activeElapsed * 5.0))) : 0f)
                   + (isBuild ? build * 0.028f : 0f);

        Matrix3x2 rootPrev = context.Transform;
        Vector2 screenCenter = new(w * 0.50f, h * 0.50f);
        if (MathF.Abs(punchZoom - 1.0f) > 0.0005f || shake != Vector2.Zero)
        {
            context.Transform =
                Matrix3x2.CreateTranslation(-screenCenter) *
                Matrix3x2.CreateScale(punchZoom) *
                Matrix3x2.CreateTranslation(screenCenter + shake) *
                rootPrev;
        }

        ScenePalette basePal = state.ResolvedPalette ?? OklchColorEngine.FromPreset(state.Palette, StyleId.ActionCrimeThriller, phrase.LineIndex, songSeed);
        RgbaColor alertRed = RgbaColor.Lerp(SignalRed, basePal.Accent1, 0.10f);
        RgbaColor alertAmber = RgbaColor.Lerp(TacticalAmber, basePal.Accent2, 0.10f);

        // =========================================================================
        // LAYER 1: BACKGROUND — dossier grid + crosshairs, volumetric beam, dust, redaction bars, scanlines
        // =========================================================================
        DrawBackgroundDossierLayer(context, w, h, bgTime, cam, songSeed, alertRed, alertAmber, build, drop, isBridge, isOutro, pxScale, masterAlpha, state.ReducedMotion);

        // =========================================================================
        // LAYER 2A: RESOLVE ORDERED NON-OVERLAPPING WORDS & DRAW SHOT ARCHITECTURE
        // =========================================================================
        ResolveVisibleWordDraws(
            textCache, in state, in phrase, plan, shot, activeIdx, t, w, h, drop, isBridge, isOutro, pxScale, masterAlpha);

        Vector2 activeWordCenter = screenCenter;
        Rect activeWordBox = new(w * 0.35f, h * 0.42f, w * 0.30f, h * 0.16f);
        for (int i = 0; i < _drawListScratch.Count; i++)
        {
            if (_drawListScratch[i].IsActive)
            {
                activeWordCenter = _drawListScratch[i].Center;
                activeWordBox = _drawListScratch[i].Box;
                break;
            }
        }

        DrawShotMidgroundBackdrop(
            context, textCache, shot, meta, activeWordCenter, activeWordBox, w, h, bgTime, activeElapsed,
            build, drop, isBridge, isOutro, alertRed, alertAmber, pxScale, masterAlpha, state.ReducedMotion);

        // =========================================================================
        // LAYER 3: FOREGROUND — razor-sharp kinetic type, impact slam, crisp RGB split, Redaction strip
        // =========================================================================
        DrawForegroundWords(
            context, shot, activeElapsed, drop, isBridge, isOutro, alertRed, alertAmber, w, h, pxScale, masterAlpha, state.ReducedMotion, state.ReduceFlashing);

        // =========================================================================
        // LAYER 2B: KINETIC WHIP BRACKETS, CIRCULAR DROP SHOCKWAVE, & HIGH-CONTRAST HUD CARDS
        // =========================================================================
        // Skip redundant outer brackets on EvidenceBoard (card itself has crimson frame) & Outro (focuses CASE CLOSED stamp!)
        if (shot != ThrillerShotKind.EvidenceBoard && !isOutro)
        {
            DrawKineticFramingBrackets(
                context, textCache, activeWordBox, meta, activeElapsed, shot, drop, build, isBridge,
                alertRed, alertAmber, w, h, pxScale, masterAlpha, state.ReducedMotion);
        }

        if (isDrop && activeElapsed <= 0.85)
        {
            DrawCircularDropShockwave(context, activeWordCenter, activeElapsed, drop, shot == ThrillerShotKind.TargetLock, alertRed, alertAmber, minDim, pxScale, masterAlpha);
        }

        DrawTacticalHudOverlay(context, textCache, meta, shot, w, h, build, drop, isBridge, isOutro, alertRed, alertAmber, pxScale, masterAlpha);

        if (isBuild && !isDrop && !state.ReduceFlashing)
        {
            float pulse = 0.5f + 0.5f * MathF.Sin((float)(t * 5.2));
            DrawEdgeAlertVignette(context, w, h, alertRed, (0.14f + build * 0.22f * (0.55f + 0.45f * pulse)) * masterAlpha);
        }

        if (impactFlash > 0.02f)
        {
            RgbaColor flashCol = state.ReduceFlashing
                ? alertRed
                : RgbaColor.Lerp(alertRed, InkBrightSpec, 0.45f);
            float flashAlpha = state.ReduceFlashing
                ? impactFlash * 0.20f
                : impactFlash * 0.24f;
            DrawImpactFlashWash(context, w, h, activeWordCenter, flashCol, flashAlpha * masterAlpha);
        }

        context.Transform = rootPrev;
    }

    private void RenderIntroDossier(
        ID2D1DeviceContext context,
        TextLayoutCache textCache,
        in SceneFrameState state,
        uint songSeed,
        float pxScale)
    {
        // K01 Intro: Dossier Folder Briefing (distinct from K02 TargetLock — zero back-to-back repeat!)
        float w = state.WidthDip;
        float h = state.HeightDip;
        double t = state.TimeSeconds;
        float p = Math.Clamp((float)(t / Math.Max(0.5, state.Document.Lines[0].StartSeconds)), 0f, 1f);
        float alpha = MotionMath.Ease(Math.Clamp(p * 1.6f, 0f, 1f), EasingKind.SineInOut);

        CameraState cam = CameraRig.Evaluate(songSeed, 0, in state);
        DrawBackgroundDossierLayer(context, w, h, t, cam, songSeed, SignalRed, TacticalAmber, 0f, 0f, false, false, pxScale, alpha * 0.90f, state.ReducedMotion);

        // Dark architectural dossier briefing card frame
        float cardW = w * 0.72f;
        float cardH = h * 0.40f;
        Rect card = new((w - cardW) * 0.5f, (h - cardH) * 0.5f, cardW, cardH);
        _brush!.Color = CardSurface.ToColor4(0.84f * alpha);
        context.FillRectangle(card, _brush);
        _brush.Color = ColdSteel.ToColor4(0.55f * alpha);
        context.DrawRectangle(card, _brush, 1.2f * pxScale);

        // Crimson top accent bar on briefing card
        _brush.Color = SignalRed.ToColor4(0.92f * alpha);
        context.FillRectangle(new Rect(card.Left, card.Top, card.Width * 0.28f, 3.5f * pxScale), _brush);

        // Briefing tag header
        string hdr = "DOSSIER 001  //  CLASSIFIED BRIEFING";
        float hdrSize = Math.Clamp(h * 0.017f, 6f, 19f);
        (IDWriteTextLayout hdrL, _) = MeasureClampedSingleLine(textCache, hdr, MetadataFontFamily, hdrSize, card.Width * 0.85f, FontWeight.SemiBold);
        _brush.Color = TacticalAmber.ToColor4(0.90f * alpha);
        context.DrawTextLayout(new Vector2(card.Left + 24f * pxScale, card.Top + 18f * pxScale), hdrL, _brush, DrawTextOptions.None);

        string title = (string.IsNullOrWhiteSpace(state.Document.Title) ? "AFTERLIGHT" : state.Document.Title).ToUpperInvariant();
        float titleSize = Math.Clamp(h * 0.115f, 18f, 136f);
        (IDWriteTextLayout layout, TextMeasurement m) = MeasureClampedSingleLine(
            textCache, title, HeroBebasFamily, titleSize, card.Width * 0.88f, FontWeight.Normal, FontStyle.Normal);

        Vector2 pos = new((w - m.WidthDip) * 0.5f, h * 0.51f - m.HeightDip * 0.5f);
        _brush.Color = InkBoneSharp.ToColor4(0.96f * alpha);
        context.DrawTextLayout(pos, layout, _brush, DrawTextOptions.None);

        // Matte redacted lines + status telemetry below title on K01 Briefing Card
        _brush.Color = RedactionCharcoal.ToColor4(0.94f * alpha);
        Rect rb1 = new(card.Left + 24f * pxScale, card.Bottom - 38f * pxScale, card.Width * 0.34f, 13f * pxScale);
        Rect rb2 = new(card.Left + 24f * pxScale + card.Width * 0.37f, card.Bottom - 38f * pxScale, card.Width * 0.18f, 13f * pxScale);
        context.FillRectangle(rb1, _brush);
        context.FillRectangle(rb2, _brush);
        _brush.Color = ColdSteel.ToColor4(0.45f * alpha);
        context.DrawRectangle(rb1, _brush, 0.9f * pxScale);
        context.DrawRectangle(rb2, _brush, 0.9f * pxScale);

        string armed = "AUDIO SYNC // ARMED";
        (IDWriteTextLayout armL, TextMeasurement armM) = MeasureClampedSingleLine(textCache, armed, MetadataFontFamily, hdrSize * 0.88f, card.Width * 0.35f, FontWeight.SemiBold);
        _brush.Color = BrightSteel.ToColor4(0.88f * alpha);
        context.DrawTextLayout(new Vector2(card.Right - 24f * pxScale - armM.WidthDip, card.Bottom - 39f * pxScale), armL, _brush, DrawTextOptions.None);

        DrawRubberStamp(context, textCache, "TOP SECRET", new Vector2(card.Right - 96f * pxScale, card.Top + 34f * pxScale), -0.07f, SignalRed, h * 0.72f, pxScale, 0.86f * alpha);

        ThrillerMetadata meta = ActionCrimeThrillerShotPlanner.BuildMetadata(state.Document, 0, t, songSeed, ThrillerShotKind.CaseFileStamp, SongSection.Intro, 0f);
        DrawTacticalHudOverlay(context, textCache, meta, ThrillerShotKind.CaseFileStamp, w, h, 0f, 0f, false, false, SignalRed, TacticalAmber, pxScale, alpha * 0.90f);
    }

    private void DrawBackgroundDossierLayer(
        ID2D1DeviceContext context,
        float w,
        float h,
        double t,
        CameraState cam,
        uint songSeed,
        RgbaColor alertRed,
        RgbaColor alertAmber,
        float build,
        float drop,
        bool isBridge,
        bool isOutro,
        float pxScale,
        float alpha,
        bool reducedMotion)
    {
        float panX = reducedMotion ? 0f : cam.PanXDip * 0.28f + MathF.Sin((float)(t * 0.18)) * w * 0.012f;
        float panY = reducedMotion ? 0f : cam.PanYDip * 0.28f + MathF.Cos((float)(t * 0.14)) * h * 0.008f;

        // 1. Directional noir volumetric illumination over pure obsidian (prevents flat black void!)
        float beamAlpha = (isBridge ? 0.11f : isOutro ? 0.10f : 0.16f) + drop * 0.16f + build * 0.08f;
        Vector2 beamOrigin = new(w * (0.34f + 0.06f * MathF.Sin((float)(t * 0.22))), h * 0.42f);
        _stopScratch3[0] = new GradientStop(0.0f, (drop > 0.25f ? alertRed : ColdSteel).ToColor4(beamAlpha * alpha));
        _stopScratch3[1] = new GradientStop(0.55f, (drop > 0.25f ? alertAmber : RgbaColor.FromHex("#1A2638")).ToColor4(beamAlpha * 0.48f * alpha));
        _stopScratch3[2] = new GradientStop(1.0f, new Color4(0f, 0f, 0f, 0f));
        using (ID2D1GradientStopCollection bStops = context.CreateGradientStopCollection(_stopScratch3))
        using (ID2D1RadialGradientBrush bGrad = context.CreateRadialGradientBrush(
            new RadialGradientBrushProperties { Center = beamOrigin, RadiusX = w * 0.64f, RadiusY = h * 0.58f }, bStops))
        {
            context.FillRectangle(new Rect(0, 0, w, h), bGrad);
        }

        // Diagonal noir spotlight shaft + secondary crimson edge shaft
        Matrix3x2 prev = context.Transform;
        float shaftX = w * (0.58f + 0.04f * MathF.Cos((float)(t * 0.20)));
        context.Transform = Matrix3x2.CreateSkew(-0.38f, 0f, new Vector2(shaftX, 0f)) * prev;
        _brush!.Color = (drop > 0.25f ? alertAmber : BrightSteel).ToColor4((isBridge ? 0.025f : 0.042f + drop * 0.036f) * alpha);
        context.FillRectangle(new Rect(shaftX, -h * 0.1f, w * 0.13f, h * 1.2f), _brush);
        context.Transform = prev;

        // 2. Crisp slow-parallax tactical dossier grid + bright '+' intersection crosshairs
        float gridStep = Math.Clamp(h * 0.115f, 22f, 130f);
        float gridAlpha = (isBridge ? 0.095f : 0.145f + build * 0.055f) * alpha;
        _brush.Color = ColdSteel.ToColor4(gridAlpha);

        float startX = ((panX % gridStep) + gridStep) % gridStep;
        float startY = ((panY % gridStep) + gridStep) % gridStep;
        for (float x = startX; x < w; x += gridStep)
        {
            context.DrawLine(new Vector2(x, 0f), new Vector2(x, h), _brush, 0.85f * pxScale);
        }
        for (float y = startY; y < h; y += gridStep)
        {
            context.DrawLine(new Vector2(0f, y), new Vector2(w, y), _brush, 0.85f * pxScale);
        }

        _brush.Color = BrightSteel.ToColor4(gridAlpha * 2.2f);
        float crossR = 4.2f * pxScale;
        for (float x = startX; x < w; x += gridStep)
        {
            for (float y = startY; y < h; y += gridStep)
            {
                context.DrawLine(new Vector2(x - crossR, y), new Vector2(x + crossR, y), _brush, 1.0f * pxScale);
                context.DrawLine(new Vector2(x, y - crossR), new Vector2(x, y + crossR), _brush, 1.0f * pxScale);
            }
        }

        // Left & right subtle side ruler scale ticks (gives authentic tactical optics framing!)
        _brush.Color = ColdSteel.ToColor4(0.32f * alpha);
        for (int k = 1; k <= 9; k++)
        {
            float ry = h * (0.14f + k * 0.072f);
            float tLen = (k % 3 == 0 ? 14f : 7f) * pxScale;
            context.DrawLine(new Vector2(w * 0.032f, ry), new Vector2(w * 0.032f + tLen, ry), _brush, 1.0f * pxScale);
            context.DrawLine(new Vector2(w * 0.968f - tLen, ry), new Vector2(w * 0.968f, ry), _brush, 1.0f * pxScale);
        }

        // 3. Drifting P0 classified redaction bars (matte charcoal with subtle steel border)
        if (!isBridge)
        {
            var barRng = new DeterministicRng(songSeed ^ 0x7712u);
            for (int b = 0; b < RedactionBarCount; b++)
            {
                float bx0 = barRng.NextFloat(0.06f, 0.84f);
                float by0 = barRng.NextFloat(0.14f, 0.84f);
                float bw = w * barRng.NextFloat(0.09f, 0.22f);
                float bh = h * barRng.NextFloat(0.018f, 0.030f);
                float speed = barRng.NextFloat(-0.008f, 0.010f);
                float u = reducedMotion ? bx0 : ((bx0 + speed * (float)t) % 1.15f + 1.15f) % 1.15f - 0.08f;
                float x = u * w;
                float y = by0 * h;

                _brush.Color = RedactionCharcoal.ToColor4(0.55f * alpha);
                context.FillRectangle(new Rect(x, y, bw, bh), _brush);
                _brush.Color = ColdSteel.ToColor4(0.18f * alpha);
                context.DrawRectangle(new Rect(x, y, bw, bh), _brush, 0.8f * pxScale);
            }
        }

        // 4. Floating illuminated dust motes inside the volumetric beams
        EnsureDustSeeded(songSeed);
        int dustActive = isBridge ? 34 : (drop > 0.25f ? DustCount : 64);
        for (int i = 0; i < dustActive; i++)
        {
            float u = reducedMotion ? _dX[i] : ((_dX[i] + _dVx[i] * (float)t) % 1f + 1f) % 1f;
            float v = reducedMotion ? _dY[i] : ((_dY[i] + _dVy[i] * (float)t) % 1f + 1f) % 1f;
            float x = u * w;
            float y = v * h;
            float glint = 0.45f + 0.55f * MathF.Sin((float)t * 1.7f + _dPhase[i]);
            float r = _dR[i] * pxScale;
            RgbaColor dCol = (i % 5 == 0) ? alertAmber : (i % 7 == 0 ? alertRed : InkBoneSharp);
            _brush.Color = dCol.ToColor4((0.26f + drop * 0.20f) * glint * alpha);
            context.FillEllipse(new Ellipse(new Vector2(x, y), r, r), _brush);
        }

        // 5. Crisp faint surveillance scanlines
        float scanPitch = Math.Max(3.5f, 4.5f * pxScale);
        _brush.Color = new Color4(0.68f, 0.78f, 0.92f, (isBridge ? 0.018f : 0.028f) * alpha);
        for (float y = 0f; y < h; y += scanPitch)
        {
            context.DrawLine(new Vector2(0f, y), new Vector2(w, y), _brush, 0.8f);
        }
    }

    private void ResolveVisibleWordDraws(
        TextLayoutCache textCache,
        in SceneFrameState state,
        in ClassicPhraseView phrase,
        ThrillerPhrasePlan plan,
        ThrillerShotKind shot,
        int activeIdx,
        double t,
        float w,
        float h,
        float drop,
        bool isBridge,
        bool isOutro,
        float pxScale,
        float masterAlpha)
    {
        _placedBoxesScratch.Clear();
        _drawListScratch.Clear();

        int windowSize = shot == ThrillerShotKind.EvidenceBoard ? 5 : 4;
        int startIdx = Math.Max(0, activeIdx - (windowSize - 1));
        int visibleCount = activeIdx - startIdx + 1;

        float textScale = Math.Clamp(state.TextSizeScale, 0.65f, 1.65f);
        float safeX = w * 0.090f;
        float safeY = h * 0.165f;
        float safeBottomY = shot == ThrillerShotKind.TimelineScrub ? h * 0.67f : h * 0.825f;
        bool isDropSlam = drop > 0.25f;

        // Place words in strict chronological reading order (startIdx -> activeIdx) into non-overlapping left-to-right, top-to-bottom rows!
        for (int i = startIdx; i <= activeIdx; i++)
        {
            if (i >= plan.Slots.Count) continue;
            bool isActive = i == activeIdx;
            int localRank = i - startIdx; // 0 .. visibleCount-1

            ThrillerWordSlot slot = plan.Slots[i];
            ClassicWordCue cue = phrase.Words[i];
            int age = activeIdx - i;

            double elapsed = Math.Max(0.0, t - cue.StartSeconds);
            float entryT = Math.Clamp((float)(elapsed / 0.22), 0f, 1f);
            if (isActive) entryT = Math.Max(0.95f, entryT);

            float slamScale = 1.0f;
            if (isActive && !state.ReducedMotion && (isDropSlam || slot.Tier >= TypeTier.T3_Large))
            {
                float decay = MotionMath.Ease(Math.Clamp((float)(elapsed / 0.22), 0f, 1f), EasingKind.ExpoOut);
                float boost = isDropSlam ? 0.32f : 0.14f;
                slamScale = 1.0f + boost * (1f - decay);
            }

            // Strictly respect function-word demotion! Prepositions NEVER become display-caps unless solo/drop!
            bool isFunc = ActionCrimeThrillerShotPlanner.IsFunctionWord(cue.Text);
            bool useDisplayFont = isDropSlam || isBridge || visibleCount == 1 ||
                                  (!isFunc && (isActive || slot.Tier >= TypeTier.T3_Large || isOutro));

            string family = useDisplayFont
                ? (slot.UseBebasDisplay && !isDropSlam ? HeroBebasFamily : HeroAntonFamily)
                : SupportingFontFamily;
            FontWeight weight = useDisplayFont ? FontWeight.Normal : FontWeight.SemiBold;

            // Boost non-drop hero heights to 17.5% (cleanly inside Bible 15-22% band!) for bold 3.5x-4.5x hierarchy
            float tierFrac = slot.Tier switch
            {
                TypeTier.T4_Hero => isDropSlam ? 0.245f : (isBridge ? 0.195f : (isOutro ? 0.125f : 0.175f)),
                TypeTier.T3_Large => isOutro ? 0.095f : 0.112f,
                TypeTier.T2_Medium => 0.064f,
                _ => 0.042f
            };
            if (isActive)
            {
                tierFrac = isDropSlam
                    ? 0.250f
                    : isBridge
                        ? 0.195f
                        : (isFunc ? (isOutro ? 0.068f : 0.092f) : Math.Max(tierFrac, 0.175f));
            }
            else if (isFunc)
            {
                tierFrac = Math.Min(tierFrac, 0.050f);
            }

            string displayText = useDisplayFont ? cue.Text.ToUpperInvariant() : cue.Text;
            float fontSize = Math.Clamp(h * tierFrac * textScale, 9f, h * 0.26f);
            float maxW = isDropSlam && isActive ? w * 0.82f : (isActive ? w * 0.62f : w * 0.34f);

            (IDWriteTextLayout layout, TextMeasurement m) = MeasureClampedSingleLine(
                textCache, displayText, family, fontSize, maxW, weight, FontStyle.Normal);

            // Compute guaranteed monotonic top-left -> bottom-right reading position for visibleCount words!
            Vector2 anchor = ComputeMonotonicAnchor(shot, localRank, visibleCount, isActive && (isDropSlam || isBridge || visibleCount == 1), w, h);

            // EvidenceBoard needs full outer card clearance so ZERO cards ever collide!
            float padX = (shot == ThrillerShotKind.EvidenceBoard ? 28f : 14f) * pxScale;
            float padTop = (shot == ThrillerShotKind.EvidenceBoard ? 32f : 10f) * pxScale;
            float padBot = (shot == ThrillerShotKind.EvidenceBoard ? 18f : 10f) * pxScale;

            float minCx = Math.Min(w * 0.5f, safeX + m.WidthDip * 0.5f + padX);
            float maxCx = Math.Max(minCx, w - minCx);
            float minCy = Math.Min((safeY + safeBottomY) * 0.5f, safeY + m.HeightDip * 0.5f + padTop);
            float maxCy = Math.Max(minCy, safeBottomY - m.HeightDip * 0.5f - padBot);

            float cx = Math.Clamp(anchor.X, minCx, maxCx);
            float cy = Math.Clamp(anchor.Y, minCy, maxCy);

            Rect bestRect = new(cx - m.WidthDip * 0.5f - padX, cy - m.HeightDip * 0.5f - padTop, m.WidthDip + padX * 2f, m.HeightDip + padTop + padBot);
            for (int attempt = 0; attempt < 12; attempt++)
            {
                bool hit = false;
                for (int k = 0; k < _placedBoxesScratch.Count; k++)
                {
                    if (BranchesSceneRenderer.RectsOverlap(bestRect, _placedBoxesScratch[k]))
                    {
                        hit = true;
                        break;
                    }
                }
                if (!hit) break;

                // Nudge cleanly forward (down or right) to preserve chronological reading order!
                float dy = ((attempt % 3) == 2 ? -1f : 1f) * ((attempt / 2 + 1) * (m.HeightDip * 0.65f + 16f * pxScale));
                float dx = ((attempt % 2 == 0) ? 1f : -1f) * ((attempt / 2) * w * 0.06f);
                float ncx = Math.Clamp(cx + dx, minCx, maxCx);
                float ncy = Math.Clamp(cy + dy, minCy, maxCy);
                bestRect = new Rect(ncx - m.WidthDip * 0.5f - padX, ncy - m.HeightDip * 0.5f - padTop, m.WidthDip + padX * 2f, m.HeightDip + padTop + padBot);
            }

            _placedBoxesScratch.Add(bestRect);
            Vector2 finalCenter = new(bestRect.X + padX + m.WidthDip * 0.5f, bestRect.Y + padTop + m.HeightDip * 0.5f);
            Rect tightBox = new(finalCenter.X - m.WidthDip * 0.5f, finalCenter.Y - m.HeightDip * 0.5f, m.WidthDip, m.HeightDip);

            // Keep K12 Outro content words (FADE / SLOWLY) crisp >= 84% while softening trailing function word 'into' so CASE CLOSED + SLOWLY lead!
            float alpha = isOutro
                ? ((isFunc ? 0.68f : 0.92f) * entryT * masterAlpha)
                : ((isActive ? 1.0f : Math.Max(0.58f, 0.82f - age * 0.06f)) * entryT * masterAlpha);
            // Keep active words upright so Whip framing brackets ALWAYS align 100% flush (fixes K11 tilt mismatch!)
            float rot = isActive || visibleCount <= 2 ? 0f : slot.RotationRad;

            _drawListScratch.Add(new ResolvedWordDraw(
                WordIndex: i,
                Layout: layout,
                Metrics: m,
                Center: finalCenter,
                Box: tightBox,
                Scale: slamScale,
                RotationRad: rot,
                Alpha: alpha,
                IsActive: isActive,
                IsDisplayFont: useDisplayFont,
                MicroTag: slot.ExhibitMicroTag));
        }
    }

    private static Vector2 ComputeMonotonicAnchor(
        ThrillerShotKind shot,
        int rank,
        int visibleCount,
        bool forceCenterSolo,
        float w,
        float h)
    {
        if (forceCenterSolo || visibleCount <= 1)
        {
            return new Vector2(w * 0.50f, h * 0.50f);
        }

        if (visibleCount == 2)
        {
            return shot == ThrillerShotKind.TimelineScrub
                ? (rank == 0 ? new Vector2(w * 0.28f, h * 0.34f) : new Vector2(w * 0.56f, h * 0.51f))
                : (rank == 0 ? new Vector2(w * 0.30f, h * 0.36f) : new Vector2(w * 0.58f, h * 0.56f));
        }

        if (visibleCount == 3)
        {
            if (shot == ThrillerShotKind.CaseFileStamp)
            {
                // Left-aligned dossier waterfall leaving upper-right clear for CASE CLOSED stamp!
                return rank switch
                {
                    0 => new Vector2(w * 0.25f, h * 0.33f),
                    1 => new Vector2(w * 0.40f, h * 0.50f),
                    _ => new Vector2(w * 0.55f, h * 0.67f)
                };
            }
            return rank switch
            {
                0 => new Vector2(w * 0.24f, h * 0.32f),
                1 => new Vector2(w * 0.52f, h * 0.34f),
                _ => new Vector2(w * 0.54f, h * 0.59f)
            };
        }

        if (visibleCount == 4)
        {
            // Clean 2x2 chronological reading grid: Row 1 (0 -> 1), Row 2 (2 -> 3)
            return rank switch
            {
                0 => new Vector2(w * 0.26f, h * 0.32f),
                1 => new Vector2(w * 0.56f, h * 0.32f),
                2 => new Vector2(w * 0.30f, h * 0.59f),
                _ => new Vector2(w * 0.62f, h * 0.60f)
            };
        }

        // 5 visible words (e.g. K03 EvidenceBoard): Row 1 (0 -> 1 -> 2), Row 2 (3 -> 4)
        return rank switch
        {
            0 => new Vector2(w * 0.19f, h * 0.28f),
            1 => new Vector2(w * 0.43f, h * 0.30f),
            2 => new Vector2(w * 0.72f, h * 0.29f),
            3 => new Vector2(w * 0.30f, h * 0.62f),
            _ => new Vector2(w * 0.68f, h * 0.62f)
        };
    }

    private void DrawShotMidgroundBackdrop(
        ID2D1DeviceContext context,
        TextLayoutCache textCache,
        ThrillerShotKind shot,
        ThrillerMetadata meta,
        Vector2 activeCenter,
        Rect activeBox,
        float w,
        float h,
        double t,
        double activeElapsed,
        float build,
        float drop,
        bool isBridge,
        bool isOutro,
        RgbaColor alertRed,
        RgbaColor alertAmber,
        float pxScale,
        float alpha,
        bool reducedMotion)
    {
        float minDim = MathF.Min(w, h);
        bool isDrop = drop > 0.25f;

        switch (shot)
        {
            case ThrillerShotKind.TargetLock:
            {
                // True pixel-space CIRCULAR reticles!
                // On K04 Build: triple concentric reticles visibly tighten inward with BuildAmount.
                // On K10 Drop 2: massive dual tactical breach rings + 4 inward 45-deg caliper arrows + PEAK 02 badge!
                float tighten = isDrop ? 1.0f : (1.12f - build * 0.36f);
                float r = (isDrop ? minDim * 0.36f : Math.Max(activeBox.Height * 1.15f, minDim * 0.24f)) * tighten;
                DrawPrecisionReticle(context, activeCenter, r, reducedMotion ? 0.3 : t * (isDrop ? 0.85 : 0.45 + build * 0.6), alertRed, alertAmber, pxScale, (isDrop ? 0.94f : 0.82f) * alpha);

                if (build > 0.20f || isDrop)
                {
                    // Secondary outer tightening ring
                    DrawPrecisionReticle(context, activeCenter, r * (isDrop ? 1.24f : (1.38f - build * 0.18f)), -(reducedMotion ? 0.2 : t * 0.38), alertAmber, ColdSteel, pxScale, (isDrop ? 0.82f : 0.58f + build * 0.25f) * alpha);
                }

                if (isDrop)
                {
                    // K10 Drop 2 signature: 4 bold inward-pointing tactical caliper chevrons + horizontal amber anamorphic flash streak + PEAK 02 badge!
                    for (int c = 0; c < 4; c++)
                    {
                        float ang = MathF.PI * 0.25f + c * (MathF.PI * 0.5f);
                        Vector2 dir = new(MathF.Cos(ang), MathF.Sin(ang));
                        Vector2 tip = activeCenter + dir * (r * 0.90f);
                        Vector2 tail = activeCenter + dir * (r * 1.40f);
                        _brush!.Color = alertAmber.ToColor4(0.95f * alpha);
                        context.DrawLine(tail, tip, _brush, 3.2f * pxScale);
                        Vector2 perp = new(-dir.Y, dir.X);
                        context.DrawLine(tip, tip + (dir + perp) * (15f * pxScale), _brush, 2.5f * pxScale);
                        context.DrawLine(tip, tip + (dir - perp) * (15f * pxScale), _brush, 2.5f * pxScale);
                    }

                    // Razor-sharp horizontal amber anamorphic impact flare behind AFTERLIGHT
                    DrawAnamorphicFlashStreak(context, activeCenter, w * 0.90f, 10f * pxScale, alertAmber, InkBrightSpec, 0.72f * alpha);
                    DrawCalloutPill(context, textCache, "PEAK 02  //  TARGET LOCKED", new Vector2(w * 0.50f, h * 0.20f), alertAmber, InkBrightSpec, h, pxScale, alpha);
                }
                else if (build > 0.25f)
                {
                    // K04 Build: 3 tightly converging rings + 4 inward crimson pressure chevrons + live lock progress card!
                    DrawPrecisionReticle(context, activeCenter, r * 0.72f, reducedMotion ? 0.6 : t * 1.15, alertRed, alertAmber, pxScale, 0.88f * alpha);
                    for (int c = 0; c < 4; c++)
                    {
                        float ang = c * (MathF.PI * 0.5f);
                        Vector2 dir = new(MathF.Cos(ang), MathF.Sin(ang));
                        float dIn = r * (1.26f - build * 0.20f);
                        Vector2 pA = activeCenter + dir * (dIn + 24f * pxScale);
                        Vector2 pB = activeCenter + dir * dIn;
                        _brush!.Color = alertRed.ToColor4(0.90f * alpha);
                        context.DrawLine(pA, pB, _brush, 2.6f * pxScale);
                    }
                    int pct = Math.Clamp((int)MathF.Round(55f + build * 44f), 55, 99);
                    DrawCalloutPill(context, textCache, $"BUILD LOCKING  //  {pct}% CONVERGENCE", new Vector2(w * 0.50f, h * 0.16f), alertRed, InkBrightSpec, h, pxScale, alpha);
                }
                else
                {
                    // K02 Verse TargetLock: asymmetric left-side tactical telemetry card balancing the right-side reticle!
                    DrawMiniTelemetryCard(context, textCache, new Rect(w * 0.068f, h * 0.68f, w * 0.20f, h * 0.125f),
                        "TARGET // ACQUIRED", "SIGNAL: 94.2%", "TRACK: LOCKED", alertAmber, pxScale, alpha);
                }

                // Clean cardinal sightlines stopping outside text box
                _brush!.Color = (isDrop ? alertAmber : alertRed).ToColor4((isDrop ? 0.42f : 0.26f) * alpha);
                float gapX = activeBox.Width * 0.56f + 26f * pxScale;
                float gapY = activeBox.Height * 0.65f + 22f * pxScale;
                context.DrawLine(new Vector2(w * 0.05f, activeCenter.Y), new Vector2(Math.Max(w * 0.05f, activeCenter.X - gapX), activeCenter.Y), _brush, 1.2f * pxScale);
                context.DrawLine(new Vector2(Math.Min(w * 0.95f, activeCenter.X + gapX), activeCenter.Y), new Vector2(w * 0.95f, activeCenter.Y), _brush, 1.2f * pxScale);
                context.DrawLine(new Vector2(activeCenter.X, h * 0.11f), new Vector2(activeCenter.X, Math.Max(h * 0.11f, activeCenter.Y - gapY)), _brush, 1.2f * pxScale);
                context.DrawLine(new Vector2(activeCenter.X, Math.Min(h * 0.89f, activeCenter.Y + gapY)), new Vector2(activeCenter.X, h * 0.89f), _brush, 1.2f * pxScale);
                break;
            }

            case ThrillerShotKind.EvidenceBoard:
            {
                // Draw taut crimson investigation string connecting chronological pins
                int count = _drawListScratch.Count;
                for (int idx = 0; idx < count - 1; idx++)
                {
                    ResolvedWordDraw curr = _drawListScratch[idx];
                    ResolvedWordDraw next = _drawListScratch[idx + 1];
                    Vector2 currPin = new(curr.Center.X, curr.Box.Top - 20f * pxScale);
                    Vector2 nextPin = new(next.Center.X, next.Box.Top - 20f * pxScale);

                    _brush!.Color = alertRed.ToColor4(0.38f * alpha);
                    context.DrawLine(currPin, nextPin, _brush, 5.2f * pxScale, _sharpStroke);
                    _brush.Color = RgbaColor.Lerp(alertRed, InkBrightSpec, 0.28f).ToColor4(0.96f * alpha);
                    context.DrawLine(currPin, nextPin, _brush, 2.0f * pxScale, _sharpStroke);
                }

                // High-contrast steel-framed dossier cards + crimson pins behind each word
                for (int i = 0; i < count; i++)
                {
                    ResolvedWordDraw item = _drawListScratch[i];
                    float cPadX = 18f * pxScale;
                    float cPadTop = 26f * pxScale;
                    float cPadBot = 12f * pxScale;
                    Rect card = new(item.Box.Left - cPadX, item.Box.Top - cPadTop, item.Box.Width + cPadX * 2f, item.Box.Height + cPadTop + cPadBot);

                    _brush!.Color = CardSurface.ToColor4((item.IsActive ? 0.92f : 0.82f) * alpha);
                    context.FillRectangle(card, _brush);
                    _brush.Color = (item.IsActive ? alertRed : BrightSteel).ToColor4((item.IsActive ? 0.90f : 0.48f) * alpha);
                    context.DrawRectangle(card, _brush, (item.IsActive ? 1.8f : 1.1f) * pxScale);

                    float tagSize = Math.Clamp(h * 0.0135f, 5.5f, 15f);
                    (IDWriteTextLayout tl, _) = MeasureClampedSingleLine(textCache, item.MicroTag, MetadataFontFamily, tagSize, card.Width, FontWeight.SemiBold);
                    _brush.Color = (item.IsActive ? alertAmber : BrightSteel).ToColor4(0.88f * alpha);
                    context.DrawTextLayout(new Vector2(card.Left + 9f * pxScale, card.Top + 5f * pxScale), tl, _brush, DrawTextOptions.None);

                    Vector2 pin = new(item.Center.X, item.Box.Top - 20f * pxScale);
                    _brush.Color = alertRed.ToColor4(0.98f * alpha);
                    context.FillEllipse(new Ellipse(pin, 5.2f * pxScale, 5.2f * pxScale), _brush);
                    _brush.Color = InkBrightSpec.ToColor4(0.95f * alpha);
                    context.FillEllipse(new Ellipse(pin + new Vector2(-1.4f * pxScale, -1.4f * pxScale), 1.8f * pxScale, 1.8f * pxScale), _brush);
                }
                break;
            }

            case ThrillerShotKind.SurveillanceFeed:
            {
                // Full 3-layer CCTV surveillance monitor: subtle cool night-vision slate wash, rule-of-thirds optics,
                // rolling scan-bar, live dB audio meter on left, high-contrast telemetry card on right, heavy viewfinder crops!
                float insetX = w * 0.055f;
                float insetY = h * 0.115f;
                Rect monitor = new(insetX, insetY, w - insetX * 2f, h - insetY * 2f);

                // Subtle cool night-vision monitor glow (eliminates flat 80% black void on K06 & K11!)
                _stopScratch3[0] = new GradientStop(0.0f, RgbaColor.FromHex("#142636").ToColor4(0.28f * alpha));
                _stopScratch3[1] = new GradientStop(0.65f, RgbaColor.FromHex("#0A141E").ToColor4(0.18f * alpha));
                _stopScratch3[2] = new GradientStop(1.0f, new Color4(0f, 0f, 0f, 0f));
                using (ID2D1GradientStopCollection nvStops = context.CreateGradientStopCollection(_stopScratch3))
                using (ID2D1RadialGradientBrush nvGrad = context.CreateRadialGradientBrush(
                    new RadialGradientBrushProperties { Center = new Vector2(w * 0.5f, h * 0.5f), RadiusX = monitor.Width * 0.56f, RadiusY = monitor.Height * 0.56f }, nvStops))
                {
                    context.FillRectangle(monitor, nvGrad);
                }

                // Rule-of-thirds viewfinder guide lines inside CCTV monitor
                _brush!.Color = ColdSteel.ToColor4(0.20f * alpha);
                float thirdX1 = monitor.Left + monitor.Width / 3f;
                float thirdX2 = monitor.Left + 2f * monitor.Width / 3f;
                float thirdY1 = monitor.Top + monitor.Height / 3f;
                float thirdY2 = monitor.Top + 2f * monitor.Height / 3f;
                context.DrawLine(new Vector2(thirdX1, monitor.Top), new Vector2(thirdX1, monitor.Bottom), _brush, 0.85f * pxScale, _dashedStroke);
                context.DrawLine(new Vector2(thirdX2, monitor.Top), new Vector2(thirdX2, monitor.Bottom), _brush, 0.85f * pxScale, _dashedStroke);
                context.DrawLine(new Vector2(monitor.Left, thirdY1), new Vector2(monitor.Right, thirdY1), _brush, 0.85f * pxScale, _dashedStroke);
                context.DrawLine(new Vector2(monitor.Left, thirdY2), new Vector2(monitor.Right, thirdY2), _brush, 0.85f * pxScale, _dashedStroke);

                _brush.Color = BrightSteel.ToColor4(0.32f * alpha);
                context.DrawRectangle(monitor, _brush, 1.1f * pxScale);

                float cornerLen = minDim * 0.068f;
                DrawCornerBrackets(context, monitor, cornerLen, BrightSteel.ToColor4(0.90f * alpha), 2.6f * pxScale);

                // Subtle translucent rolling surveillance scan band
                float barY = reducedMotion ? h * 0.36f : insetY + (float)((t * 0.16) % 0.84) * monitor.Height;
                _brush.Color = BrightSteel.ToColor4(0.085f * alpha);
                context.FillRectangle(new Rect(monitor.Left, barY, monitor.Width, h * 0.075f), _brush);

                // Live segmented audio/exposure meter bar on left inner edge
                float meterX = monitor.Left + 18f * pxScale;
                float meterBottom = monitor.Bottom - 28f * pxScale;
                const int MeterSegs = 12;
                int litSegs = Math.Clamp((int)(4 + (0.5f + 0.5f * MathF.Sin((float)(t * 3.1))) * 6f + drop * 4f), 4, MeterSegs);
                for (int ms = 0; ms < MeterSegs; ms++)
                {
                    float sy = meterBottom - ms * 11f * pxScale;
                    bool on = ms < litSegs;
                    RgbaColor sCol = ms >= 9 ? alertRed : (ms >= 6 ? alertAmber : BrightSteel);
                    _brush.Color = sCol.ToColor4((on ? 0.88f : 0.18f) * alpha);
                    context.FillRectangle(new Rect(meterX, sy, 14f * pxScale, 6.5f * pxScale), _brush);
                }

                // Asymmetric high-contrast CCTV telemetry card in OPEN upper-right inside monitor (zero collision with TONIGHT/AFTERLIGHT brackets!)
                DrawMiniTelemetryCard(context, textCache, new Rect(monitor.Right - w * 0.21f, monitor.Top + 18f * pxScale, w * 0.195f, h * 0.115f),
                    "CCTV // LIVE OPTICS", "ISO 3200  F/1.8", "SYNC: LOCKED", alertRed, pxScale, alpha);

                DrawCalloutPill(context, textCache, $"● LIVE FEED  //  {meta.CameraLabel}", new Vector2(w * 0.50f, insetY + 24f * pxScale), alertRed, InkBrightSpec, h, pxScale, alpha);

                // Crisp center-frame optical metering reticle
                _brush.Color = BrightSteel.ToColor4(0.42f * alpha);
                context.DrawLine(new Vector2(w * 0.50f - 22f * pxScale, h * 0.50f), new Vector2(w * 0.50f + 22f * pxScale, h * 0.50f), _brush, 1.1f * pxScale);
                context.DrawLine(new Vector2(w * 0.50f, h * 0.50f - 22f * pxScale), new Vector2(w * 0.50f, h * 0.50f + 22f * pxScale), _brush, 1.1f * pxScale);
                break;
            }

            case ThrillerShotKind.CoordinatesPing:
            {
                // Smooth volumetric polar radar sweep (36 ultra-fine feathered rays — zero striped aliasing!) + true circular range rings!
                Vector2 radarCenter = new(w * 0.50f, h * 0.50f);
                float baseR = minDim * (0.41f - build * 0.06f);

                for (int ring = 1; ring <= 4; ring++)
                {
                    float rr = baseR * (ring / 4f);
                    bool isLockRing = ring == 2;
                    _brush!.Color = (isLockRing ? alertAmber : BrightSteel).ToColor4((isLockRing ? 0.52f : 0.28f) * alpha);
                    context.DrawEllipse(new Ellipse(radarCenter, rr, rr), _brush, (isLockRing ? 1.5f : 1.0f) * pxScale, ring == 3 ? _dashedStroke : _sharpStroke);
                }

                // 45-deg azimuth spokes
                _brush!.Color = ColdSteel.ToColor4(0.22f * alpha);
                for (int a = 0; a < 8; a++)
                {
                    float ang = a * (MathF.PI * 0.25f);
                    context.DrawLine(radarCenter, radarCenter + new Vector2(MathF.Cos(ang), MathF.Sin(ang)) * baseR, _brush, 0.9f * pxScale);
                }

                // Smooth feathered conical radar sweep wedge (36 overlapping narrow slices -> silky volumetric glow!)
                float sweepAng = reducedMotion ? -0.55f : (float)((t * 1.15) % (Math.PI * 2.0));
                const int Slices = 36;
                float fanSpan = 0.72f;
                for (int s = 0; s < Slices; s++)
                {
                    float frac = (float)s / Slices;
                    float a0 = sweepAng - frac * fanSpan;
                    float a1 = sweepAng - (frac + 1.15f / Slices) * fanSpan;
                    float sliceA = MathF.Pow(1f - frac, 1.8f) * (0.24f + build * 0.16f) * alpha;
                    using ID2D1PathGeometry wedge = context.Factory.CreatePathGeometry();
                    using (ID2D1GeometrySink sink = wedge.Open())
                    {
                        sink.BeginFigure(radarCenter, FigureBegin.Filled);
                        sink.AddLine(radarCenter + new Vector2(MathF.Cos(a0), MathF.Sin(a0)) * baseR);
                        sink.AddLine(radarCenter + new Vector2(MathF.Cos(a1), MathF.Sin(a1)) * baseR);
                        sink.EndFigure(FigureEnd.Closed);
                        sink.Close();
                    }
                    _brush.Color = RgbaColor.Lerp(alertAmber, alertRed, frac * 0.4f).ToColor4(sliceA);
                    context.FillGeometry(wedge, _brush);
                }

                // Crisp leading radar beam needle
                Vector2 sweepTip = radarCenter + new Vector2(MathF.Cos(sweepAng), MathF.Sin(sweepAng)) * baseR;
                _brush.Color = alertAmber.ToColor4(0.92f * alpha);
                context.DrawLine(radarCenter, sweepTip, _brush, 2.0f * pxScale);

                // Glowing target ping blips + GPS location callout pill (e.g. TIMES SQUARE, NEW YORK on K08!)
                for (int b = 0; b < 3; b++)
                {
                    float bAng = sweepAng - 0.18f - b * 0.95f;
                    float bDist = baseR * (0.38f + b * 0.22f);
                    Vector2 bp = radarCenter + new Vector2(MathF.Cos(bAng), MathF.Sin(bAng)) * bDist;
                    _brush.Color = (b == 0 ? alertRed : alertAmber).ToColor4((b == 0 ? 0.95f : 0.65f) * alpha);
                    context.FillEllipse(new Ellipse(bp, 4.5f * pxScale, 4.5f * pxScale), _brush);
                    context.DrawEllipse(new Ellipse(bp, 11f * pxScale, 11f * pxScale), _brush, 1.1f * pxScale);
                }

                DrawCalloutPill(context, textCache, $"GPS PING  //  {meta.LocationName}", new Vector2(w * 0.50f, h * 0.155f), alertAmber, InkBrightSpec, h, pxScale, alpha);
                break;
            }

            case ThrillerShotKind.TimelineScrub:
            {
                float lineY = h * 0.77f;
                float leftX = w * 0.08f;
                float rightX = w * 0.92f;
                float spanW = rightX - leftX;

                // Subtle dark timeline track band + live forensic audio waveform bars!
                _brush!.Color = CardSurface.ToColor4(0.84f * alpha);
                context.FillRectangle(new Rect(leftX - 12f * pxScale, lineY - 30f * pxScale, spanW + 24f * pxScale, 64f * pxScale), _brush);
                _brush.Color = BrightSteel.ToColor4(0.50f * alpha);
                context.DrawRectangle(new Rect(leftX - 12f * pxScale, lineY - 30f * pxScale, spanW + 24f * pxScale, 64f * pxScale), _brush, 1.1f * pxScale);
                context.DrawLine(new Vector2(leftX, lineY), new Vector2(rightX, lineY), _brush, 1.4f * pxScale);

                const int Ticks = 40;
                for (int k = 0; k <= Ticks; k++)
                {
                    float tx = leftX + (spanW * k / Ticks);
                    double tickSec = Math.Max(0, t - 2.0 + (k / (double)Ticks) * 4.0);
                    float waveH = (6f + DemoFixtureV2.EvaluateAudioMetrics(tickSec).Envelope * 26f) * pxScale;
                    _brush.Color = (Math.Abs(tickSec - t) < 0.25 ? alertAmber : ColdSteel).ToColor4(0.42f * alpha);
                    context.FillRectangle(new Rect(tx - 2.0f * pxScale, lineY - waveH * 0.5f, 4.0f * pxScale, waveH), _brush);

                    bool major = k % 5 == 0;
                    float tickH = (major ? 20f : 8f) * pxScale;
                    _brush.Color = BrightSteel.ToColor4((major ? 0.72f : 0.36f) * alpha);
                    context.DrawLine(new Vector2(tx, lineY - tickH * 0.5f), new Vector2(tx, lineY + tickH * 0.5f), _brush, (major ? 1.5f : 0.9f) * pxScale);

                    if (major && k % 10 == 0)
                    {
                        string lbl = string.Format(CultureInfo.InvariantCulture, "{0:00.0}S", tickSec);
                        (IDWriteTextLayout tl, TextMeasurement tm) = MeasureClampedSingleLine(textCache, lbl, MetadataFontFamily, Math.Clamp(h * 0.013f, 5.5f, 14f), 80f, FontWeight.Medium);
                        _brush.Color = BrightSteel.ToColor4(0.86f * alpha);
                        context.DrawTextLayout(new Vector2(tx - tm.WidthDip * 0.5f, lineY + 13f * pxScale), tl, _brush, DrawTextOptions.None);
                    }
                }

                // Asymmetric upper-right forensic scrub telemetry card
                DrawMiniTelemetryCard(context, textCache, new Rect(w * 0.73f, h * 0.16f, w * 0.19f, h * 0.115f),
                    "FORENSIC // SCRUB", $"T+{t:00.00}S", "MARKER: LOCKED", alertRed, pxScale, alpha);

                for (int i = 0; i < _drawListScratch.Count; i++)
                {
                    ResolvedWordDraw item = _drawListScratch[i];
                    float stemX = Math.Clamp(item.Center.X, leftX + 20f, rightX - 20f);
                    _brush.Color = (item.IsActive ? alertRed : BrightSteel).ToColor4((item.IsActive ? 0.90f : 0.38f) * alpha);
                    context.DrawLine(new Vector2(stemX, item.Box.Bottom + 10f * pxScale), new Vector2(stemX, lineY), _brush, (item.IsActive ? 2.0f : 1.0f) * pxScale, item.IsActive ? _sharpStroke : _dashedStroke);
                    context.FillEllipse(new Ellipse(new Vector2(stemX, lineY), (item.IsActive ? 6.0f : 3.5f) * pxScale, (item.IsActive ? 6.0f : 3.5f) * pxScale), _brush);
                }

                float playheadX = Math.Clamp(activeCenter.X, leftX + 20f, rightX - 20f);
                _brush.Color = alertRed.ToColor4(0.28f * alpha);
                context.DrawLine(new Vector2(playheadX, h * 0.14f), new Vector2(playheadX, lineY + 28f * pxScale), _brush, 7.5f * pxScale);
                _brush.Color = alertRed.ToColor4(0.96f * alpha);
                context.DrawLine(new Vector2(playheadX, h * 0.14f), new Vector2(playheadX, lineY + 28f * pxScale), _brush, 2.0f * pxScale);
                break;
            }

            case ThrillerShotKind.HeatSignature:
            {
                // True PIXEL-SPACE CIRCULAR thermal imaging aura + circular isothermal contour rings (ZERO squashed ovals!)
                float r = minDim * (0.38f + drop * 0.08f);

                _stopScratch4[0] = new GradientStop(0.0f, alertAmber.ToColor4((0.36f + drop * 0.22f) * alpha));
                _stopScratch4[1] = new GradientStop(0.38f, alertRed.ToColor4((0.30f + drop * 0.20f) * alpha));
                _stopScratch4[2] = new GradientStop(0.74f, RgbaColor.FromHex("#2E0E45").ToColor4(0.22f * alpha));
                _stopScratch4[3] = new GradientStop(1.0f, new Color4(0f, 0f, 0f, 0f));
                using (ID2D1GradientStopCollection hStops = context.CreateGradientStopCollection(_stopScratch4))
                using (ID2D1RadialGradientBrush hGrad = context.CreateRadialGradientBrush(
                    new RadialGradientBrushProperties { Center = activeCenter, RadiusX = r, RadiusY = r }, hStops))
                {
                    context.FillEllipse(new Ellipse(activeCenter, r, r), hGrad);
                }

                for (int c = 1; c <= 3; c++)
                {
                    float cr = r * (0.56f + c * 0.22f);
                    _brush!.Color = (c == 1 ? alertAmber : alertRed).ToColor4((0.46f - c * 0.10f) * alpha);
                    context.DrawEllipse(new Ellipse(activeCenter, cr, cr), _brush, (c == 1 ? 1.6f : 1.1f) * pxScale, c == 2 ? _dashedStroke : _sharpStroke);
                }

                if (isDrop)
                {
                    // Razor-sharp horizontal crimson-amber anamorphic impact flare behind K05 thermal slam!
                    DrawAnamorphicFlashStreak(context, activeCenter, w * 0.92f, 11f * pxScale, alertRed, alertAmber, 0.78f * alpha);
                    DrawCalloutPill(context, textCache, "THERMAL BREACH  //  DROP 01", new Vector2(w * 0.50f, h * 0.20f), alertRed, InkBrightSpec, h, pxScale, alpha);
                }

                // Vertical thermal calibration scale bar on right edge (396K -> 310K)
                float barX = w * 0.925f;
                float barTop = h * 0.28f;
                float barH = h * 0.44f;
                float barW = 10f * pxScale;
                _stopScratch4[0] = new GradientStop(0.0f, InkBrightSpec.ToColor4(0.95f * alpha));
                _stopScratch4[1] = new GradientStop(0.32f, alertAmber.ToColor4(0.92f * alpha));
                _stopScratch4[2] = new GradientStop(0.68f, alertRed.ToColor4(0.90f * alpha));
                _stopScratch4[3] = new GradientStop(1.0f, RgbaColor.FromHex("#221242").ToColor4(0.85f * alpha));
                using (ID2D1GradientStopCollection tStops = context.CreateGradientStopCollection(_stopScratch4))
                using (ID2D1LinearGradientBrush tGrad = context.CreateLinearGradientBrush(
                    new LinearGradientBrushProperties { StartPoint = new Vector2(barX, barTop), EndPoint = new Vector2(barX, barTop + barH) }, tStops))
                {
                    context.FillRectangle(new Rect(barX, barTop, barW, barH), tGrad);
                }
                _brush!.Color = BrightSteel.ToColor4(0.68f * alpha);
                context.DrawRectangle(new Rect(barX, barTop, barW, barH), _brush, 1.1f * pxScale);
                break;
            }

            case ThrillerShotKind.CaseFileStamp:
            {
                // Authentic dark redacted dossier folder silhouette (tabbed folder header, ruled lines, matte charcoal redacted blocks, high-contrast CASE CLOSED stamp!)
                Rect folder = new(w * 0.11f, h * 0.16f, w * 0.78f, h * 0.68f);
                Rect tab = new(folder.Left, folder.Top - 26f * pxScale, w * 0.22f, 26f * pxScale);

                _brush!.Color = CardSurface.ToColor4(0.76f * alpha);
                context.FillRectangle(tab, _brush);
                context.FillRectangle(folder, _brush);
                _brush.Color = BrightSteel.ToColor4(0.45f * alpha);
                context.DrawRectangle(tab, _brush, 1.2f * pxScale);
                context.DrawRectangle(folder, _brush, 1.2f * pxScale);

                string tabLbl = isOutro ? "FILE #0417 // ARCHIVE" : "FILE #0417 // ACTIVE";
                (IDWriteTextLayout tabL, _) = MeasureClampedSingleLine(textCache, tabLbl, MetadataFontFamily, Math.Clamp(h * 0.0135f, 4.0f, 15f), tab.Width - 14f * pxScale, FontWeight.SemiBold);
                _brush.Color = alertAmber.ToColor4(0.90f * alpha);
                context.DrawTextLayout(new Vector2(tab.Left + 10f * pxScale, tab.Top + 5f * pxScale), tabL, _brush, DrawTextOptions.None);

                // Ruled dossier lines inside folder
                _brush.Color = ColdSteel.ToColor4(0.24f * alpha);
                for (int row = 1; row <= 5; row++)
                {
                    float ry = folder.Top + folder.Height * (row / 6f);
                    context.DrawLine(new Vector2(folder.Left + 24f * pxScale, ry), new Vector2(folder.Right - 24f * pxScale, ry), _brush, 0.9f * pxScale);
                }

                // Visible matte charcoal redacted filler blocks on right half of folder
                _brush.Color = RedactionCharcoal.ToColor4(0.92f * alpha);
                Rect r1 = new(w * 0.58f, h * 0.52f, w * 0.24f, h * 0.032f);
                Rect r2 = new(w * 0.58f, h * 0.60f, w * 0.18f, h * 0.032f);
                Rect r3 = new(w * 0.58f, h * 0.68f, w * 0.21f, h * 0.032f);
                context.FillRectangle(r1, _brush);
                context.FillRectangle(r2, _brush);
                context.FillRectangle(r3, _brush);
                _brush.Color = ColdSteel.ToColor4(0.35f * alpha);
                context.DrawRectangle(r1, _brush, 0.9f * pxScale);
                context.DrawRectangle(r2, _brush, 0.9f * pxScale);
                context.DrawRectangle(r3, _brush, 0.9f * pxScale);

                // Commanding high-contrast CASE CLOSED stamp anchoring K12 Outro!
                DrawRubberStamp(context, textCache, meta.StampText, new Vector2(w * 0.71f, h * 0.34f), -0.09f, alertRed, isOutro ? h * 1.48f : h, pxScale, 0.98f * alpha);
                break;
            }

            case ThrillerShotKind.RedactionReveal:
            {
                // Stark noir classified strip housing + crisp left-margin dossier card (strictly >= 60px clear of SILENCE brackets!)
                float bandH = activeBox.Height + 66f * pxScale;
                Rect strip = new(w * 0.06f, activeCenter.Y - bandH * 0.5f, w * 0.88f, bandH);
                _brush!.Color = CardSurface.ToColor4(0.80f * alpha);
                context.FillRectangle(strip, _brush);
                _brush.Color = BrightSteel.ToColor4(0.45f * alpha);
                context.DrawLine(new Vector2(strip.Left, strip.Top), new Vector2(strip.Right, strip.Top), _brush, 1.3f * pxScale);
                context.DrawLine(new Vector2(strip.Left, strip.Bottom), new Vector2(strip.Right, strip.Bottom), _brush, 1.3f * pxScale);

                // Compact left-margin dossier card pinned strictly inside [7.5%..21.0%] -> >= 70px clear of SILENCE left bracket!
                float cardH = Math.Min(bandH - 38f * pxScale, h * 0.125f);
                DrawMiniTelemetryCard(context, textCache, new Rect(w * 0.075f, activeCenter.Y - cardH * 0.5f, w * 0.135f, cardH),
                    "DOC // 09-B", "LVL-05 EYES", "DECRYPTING", alertRed, pxScale, alpha);

                DrawRubberStamp(context, textCache, "REDACTED", new Vector2(w * 0.76f, h * 0.24f), -0.09f, alertRed, h * 1.15f, pxScale, 0.96f * alpha);
                break;
            }
        }
    }

    private void DrawForegroundWords(
        ID2D1DeviceContext context,
        ThrillerShotKind shot,
        double activeElapsed,
        float drop,
        bool isBridge,
        bool isOutro,
        RgbaColor alertRed,
        RgbaColor alertAmber,
        float w,
        float h,
        float pxScale,
        float masterAlpha,
        bool reducedMotion,
        bool reduceFlashing)
    {
        Matrix3x2 prev = context.Transform;

        // Draw supporting words first, active hero last on top!
        for (int pass = 0; pass < 2; pass++)
        {
            for (int idx = 0; idx < _drawListScratch.Count; idx++)
            {
                ResolvedWordDraw item = _drawListScratch[idx];
                if ((pass == 0 && item.IsActive) || (pass == 1 && !item.IsActive)) continue;

                Matrix3x2 local =
                    Matrix3x2.CreateScale(item.Scale) *
                    Matrix3x2.CreateRotation(item.RotationRad) *
                    Matrix3x2.CreateTranslation(item.Center);

                context.Transform = local * prev;
                Vector2 topLeft = new(-item.Metrics.WidthDip * 0.5f, -item.Metrics.HeightDip * 0.5f);

                // Subtle dark backing cushion behind active word (keeps reticles/grid from fighting letterforms)
                if (item.IsActive)
                {
                    float rx = item.Metrics.WidthDip * 0.58f + 22f * pxScale;
                    float ry = item.Metrics.HeightDip * 0.72f + 14f * pxScale;
                    _stopScratch3[0] = new GradientStop(0.0f, new Color4(0f, 0f, 0f, 0.78f * item.Alpha));
                    _stopScratch3[1] = new GradientStop(0.66f, new Color4(0f, 0f, 0f, 0.34f * item.Alpha));
                    _stopScratch3[2] = new GradientStop(1.0f, new Color4(0f, 0f, 0f, 0f));
                    using ID2D1GradientStopCollection stops = context.CreateGradientStopCollection(_stopScratch3);
                    using ID2D1RadialGradientBrush cushion = context.CreateRadialGradientBrush(
                        new RadialGradientBrushProperties { Center = Vector2.Zero, RadiusX = rx, RadiusY = ry }, stops);
                    context.FillEllipse(new Ellipse(Vector2.Zero, rx, ry), cushion);
                }

                // Crisp 1.8-4.5 px RGB chromatic split on active hero / drop slam (persists visibly through K05/K10 drops!)
                if (item.IsActive && !reducedMotion && !reduceFlashing && (drop > 0.20f || activeElapsed < 0.32))
                {
                    float splitEnv = drop > 0.20f
                        ? Math.Max(0.78f, MathF.Exp((float)(-activeElapsed * 3.0))) * drop
                        : (1f - Math.Clamp((float)(activeElapsed / 0.32), 0f, 1f)) * 0.65f;
                    float shiftPx = (2.0f + drop * 4.2f) * splitEnv * pxScale;

                    _brush!.Color = alertRed.ToColor4(0.84f * splitEnv * item.Alpha);
                    context.DrawTextLayout(topLeft + new Vector2(-shiftPx, 0f), item.Layout, _brush, DrawTextOptions.None);

                    _brush.Color = CyanSplit.ToColor4(0.72f * splitEnv * item.Alpha);
                    context.DrawTextLayout(topLeft + new Vector2(shiftPx, 0f), item.Layout, _brush, DrawTextOptions.None);
                }

                // Razor-sharp main glyph draw (using controlled cinema bone #D6D1C6 to avoid PostChain bloom bloat!)
                if (shot == ThrillerShotKind.HeatSignature && item.IsActive)
                {
                    _stopScratch3[0] = new GradientStop(0.0f, InkBoneSharp.ToColor4(item.Alpha));
                    _stopScratch3[1] = new GradientStop(0.58f, RgbaColor.Lerp(InkBoneSharp, alertAmber, 0.55f).ToColor4(item.Alpha));
                    _stopScratch3[2] = new GradientStop(1.0f, RgbaColor.Lerp(alertAmber, alertRed, 0.58f).ToColor4(item.Alpha));
                    using ID2D1GradientStopCollection gStops = context.CreateGradientStopCollection(_stopScratch3);
                    using ID2D1LinearGradientBrush tBrush = context.CreateLinearGradientBrush(
                        new LinearGradientBrushProperties
                        {
                            StartPoint = new Vector2(0f, topLeft.Y),
                            EndPoint = new Vector2(0f, topLeft.Y + item.Metrics.HeightDip)
                        },
                        gStops);
                    context.DrawTextLayout(topLeft, item.Layout, tBrush, DrawTextOptions.None);
                }
                else
                {
                    RgbaColor ink = item.IsActive
                        ? InkBoneSharp
                        : (item.IsDisplayFont ? RgbaColor.Lerp(InkBoneSharp, ColdSteel, 0.44f) : BrightSteel);
                    _brush!.Color = ink.ToColor4(item.Alpha);
                    context.DrawTextLayout(topLeft, item.Layout, _brush, DrawTextOptions.None);
                }

                // Redaction Reveal visible matte charcoal bar retracting cleanly OFF the right edge of the word
                // (100% of "SILENCE" is completely unclipped & readable by elapsed >= 1.0 s!)
                if (shot == ThrillerShotKind.RedactionReveal && item.IsActive)
                {
                    float wipe = reducedMotion
                        ? 1.0f
                        : MotionMath.Ease(Math.Clamp((float)(activeElapsed / 1.15), 0f, 1f), EasingKind.ExpoOut);

                    float wordW = item.Metrics.WidthDip;
                    float barH = item.Metrics.HeightDip * 0.94f;
                    // Slide from covering word [ -wordW/2 .. +wordW/2 ] cleanly off to the right [ +wordW/2 + 18px .. +wordW/2 + 130px ]
                    float barLeft = -wordW * 0.5f + wipe * (wordW + 18f * pxScale);
                    float barW = Math.Clamp(w * 0.14f, 80f * pxScale, 240f * pxScale);
                    float barY = -barH * 0.5f;

                    Rect redBar = new(barLeft, barY, barW, barH);
                    _brush!.Color = RedactionCharcoal.ToColor4(0.95f * item.Alpha);
                    context.FillRectangle(redBar, _brush);

                    // Subtle diagonal security hatch stripes inside the visible matte charcoal bar
                    _brush.Color = ColdSteel.ToColor4(0.28f * item.Alpha);
                    float hatchStep = 18f * pxScale;
                    for (float hx = barLeft + hatchStep; hx < barLeft + barW - 4f * pxScale; hx += hatchStep)
                    {
                        context.DrawLine(new Vector2(hx, barY), new Vector2(hx - 14f * pxScale, barY + barH), _brush, 1.0f * pxScale);
                    }

                    _brush.Color = BrightSteel.ToColor4(0.55f * item.Alpha);
                    context.DrawRectangle(redBar, _brush, 1.2f * pxScale);

                    // Glowing crimson leading decryption laser scan beam on the left edge of the retracting bar!
                    _brush.Color = alertRed.ToColor4(0.32f * item.Alpha);
                    context.FillRectangle(new Rect(barLeft - 6f * pxScale, barY - 6f * pxScale, 10f * pxScale, barH + 12f * pxScale), _brush);
                    _brush.Color = alertRed.ToColor4(0.98f * item.Alpha);
                    context.FillRectangle(new Rect(barLeft - 1.5f * pxScale, barY - 6f * pxScale, 3.0f * pxScale, barH + 12f * pxScale), _brush);
                }
            }
        }

        context.Transform = prev;
    }

    private void DrawKineticFramingBrackets(
        ID2D1DeviceContext context,
        TextLayoutCache textCache,
        Rect activeBox,
        ThrillerMetadata meta,
        double activeElapsed,
        ThrillerShotKind shot,
        float drop,
        float build,
        bool isBridge,
        RgbaColor alertRed,
        RgbaColor alertAmber,
        float w,
        float h,
        float pxScale,
        float alpha,
        bool reducedMotion)
    {
        float spring = reducedMotion ? 1.0f : Math.Clamp(MotionMath.EvaluateSpring((float)Math.Max(0.03, activeElapsed), BracketSpring), 0.2f, 1.12f);
        float expand = (1.0f - Math.Clamp(spring, 0f, 1f)) * 42f * pxScale;

        float padX = (shot == ThrillerShotKind.EvidenceBoard ? 24f : 18f + drop * 8f) * pxScale + expand;
        float padY = (shot == ThrillerShotKind.EvidenceBoard ? 28f : 12f + drop * 6f) * pxScale + expand * 0.6f;
        Rect frame = new(activeBox.Left - padX, activeBox.Top - padY, activeBox.Width + padX * 2f, activeBox.Height + padY * 2f);
        float cornerL = Math.Clamp(MathF.Min(frame.Width, frame.Height) * 0.24f, 14f * pxScale, 42f * pxScale);

        RgbaColor bCol = (drop > 0.25f || build > 0.35f) ? alertRed : (isBridge ? BrightSteel : alertAmber);
        DrawCornerBrackets(context, frame, cornerL, bCol.ToColor4(0.94f * alpha), (drop > 0.25f ? 2.8f : 2.0f) * pxScale);

        // High-contrast callout card connected by angled 45-deg tactical leader line
        if (frame.Right < w * 0.80f && frame.Top > h * 0.17f)
        {
            Vector2 p0 = new(frame.Right + 2f * pxScale, frame.Top + 4f * pxScale);
            Vector2 p1 = p0 + new Vector2(20f * pxScale, -20f * pxScale);
            Vector2 p2 = p1 + new Vector2(106f * pxScale, 0f);

            _brush!.Color = bCol.ToColor4(0.85f * alpha);
            context.DrawLine(p0, p1, _brush, 1.4f * pxScale);
            context.DrawLine(p1, p2, _brush, 1.4f * pxScale);
            context.FillEllipse(new Ellipse(p0, 3.2f * pxScale, 3.2f * pxScale), _brush);

            string callout = shot == ThrillerShotKind.RedactionReveal ? "DECRYPT // 09" : meta.ExhibitTag;
            float cSize = Math.Clamp(h * 0.0135f, 4.0f, 15f);
            (IDWriteTextLayout cl, TextMeasurement cm) = MeasureClampedSingleLine(textCache, callout, MetadataFontFamily, cSize, w * 0.14f, FontWeight.SemiBold);
            Rect tagBg = new(p1.X + 2f * pxScale, p1.Y - cm.HeightDip - 6f * pxScale, cm.WidthDip + 10f * pxScale, cm.HeightDip + 5f * pxScale);
            _brush.Color = CardSurface.ToColor4(0.88f * alpha);
            context.FillRectangle(tagBg, _brush);
            _brush.Color = bCol.ToColor4(0.70f * alpha);
            context.DrawRectangle(tagBg, _brush, 0.9f * pxScale);
            _brush.Color = InkBrightSpec.ToColor4(0.95f * alpha);
            context.DrawTextLayout(new Vector2(tagBg.Left + 5f * pxScale, tagBg.Top + 2f * pxScale), cl, _brush, DrawTextOptions.None);
        }
    }

    private void DrawMiniTelemetryCard(
        ID2D1DeviceContext context,
        TextLayoutCache textCache,
        Rect box,
        string header,
        string line1,
        string line2,
        RgbaColor accent,
        float pxScale,
        float alpha)
    {
        _brush!.Color = CardSurface.ToColor4(0.88f * alpha);
        context.FillRectangle(box, _brush);
        _brush.Color = BrightSteel.ToColor4(0.48f * alpha);
        context.DrawRectangle(box, _brush, 1.0f * pxScale);
        _brush.Color = accent.ToColor4(0.92f * alpha);
        context.FillRectangle(new Rect(box.Left, box.Top, box.Width, 3.0f * pxScale), _brush);

        float fontSize = Math.Clamp(box.Height * 0.145f, 3.8f, 14f);
        float x = box.Left + 10f * pxScale;
        float y = box.Top + 10f * pxScale;
        float maxW = Math.Max(20f, box.Width - 20f * pxScale);

        (IDWriteTextLayout lH, _) = MeasureClampedSingleLine(textCache, header, MetadataFontFamily, fontSize, maxW, FontWeight.SemiBold);
        _brush.Color = accent.ToColor4(0.95f * alpha);
        context.DrawTextLayout(new Vector2(x, y), lH, _brush, DrawTextOptions.None);

        (IDWriteTextLayout l1, _) = MeasureClampedSingleLine(textCache, line1, MetadataFontFamily, fontSize * 0.92f, maxW, FontWeight.Medium);
        _brush.Color = InkBrightSpec.ToColor4(0.90f * alpha);
        context.DrawTextLayout(new Vector2(x, y + fontSize * 1.65f), l1, _brush, DrawTextOptions.None);

        (IDWriteTextLayout l2, _) = MeasureClampedSingleLine(textCache, line2, MetadataFontFamily, fontSize * 0.92f, maxW, FontWeight.Normal);
        _brush.Color = BrightSteel.ToColor4(0.84f * alpha);
        context.DrawTextLayout(new Vector2(x, y + fontSize * 3.15f), l2, _brush, DrawTextOptions.None);
    }

    private void DrawAnamorphicFlashStreak(
        ID2D1DeviceContext context,
        Vector2 center,
        float width,
        float height,
        RgbaColor outerCol,
        RgbaColor coreCol,
        float alpha)
    {
        if (alpha <= 0.01f) return;
        _stopScratch3[0] = new GradientStop(0.0f, new Color4(0f, 0f, 0f, 0f));
        _stopScratch3[1] = new GradientStop(0.5f, outerCol.ToColor4(alpha * 0.55f));
        _stopScratch3[2] = new GradientStop(1.0f, new Color4(0f, 0f, 0f, 0f));
        using (ID2D1GradientStopCollection s1 = context.CreateGradientStopCollection(_stopScratch3))
        using (ID2D1LinearGradientBrush g1 = context.CreateLinearGradientBrush(
            new LinearGradientBrushProperties { StartPoint = new Vector2(center.X - width * 0.5f, center.Y), EndPoint = new Vector2(center.X + width * 0.5f, center.Y) }, s1))
        {
            context.FillRectangle(new Rect(center.X - width * 0.5f, center.Y - height * 0.5f, width, height), g1);
        }

        _stopScratch3[1] = new GradientStop(0.5f, coreCol.ToColor4(alpha * 0.92f));
        using (ID2D1GradientStopCollection s2 = context.CreateGradientStopCollection(_stopScratch3))
        using (ID2D1LinearGradientBrush g2 = context.CreateLinearGradientBrush(
            new LinearGradientBrushProperties { StartPoint = new Vector2(center.X - width * 0.36f, center.Y), EndPoint = new Vector2(center.X + width * 0.36f, center.Y) }, s2))
        {
            context.FillRectangle(new Rect(center.X - width * 0.36f, center.Y - height * 0.16f, width * 0.72f, height * 0.32f), g2);
        }
    }

    private void DrawCalloutPill(
        ID2D1DeviceContext context,
        TextLayoutCache textCache,
        string text,
        Vector2 center,
        RgbaColor accentCol,
        RgbaColor inkCol,
        float h,
        float pxScale,
        float alpha)
    {
        float size = Math.Clamp(h * 0.0155f, 4.2f, 17f);
        (IDWriteTextLayout tl, TextMeasurement tm) = MeasureClampedSingleLine(textCache, text, MetadataFontFamily, size, h * 0.90f, FontWeight.SemiBold);
        float padX = 14f * pxScale;
        float padY = 5f * pxScale;
        Rect pill = new(center.X - tm.WidthDip * 0.5f - padX, center.Y - tm.HeightDip * 0.5f - padY, tm.WidthDip + padX * 2f, tm.HeightDip + padY * 2f);

        _brush!.Color = CardSurface.ToColor4(0.90f * alpha);
        context.FillRectangle(pill, _brush);
        _brush.Color = accentCol.ToColor4(0.88f * alpha);
        context.DrawRectangle(pill, _brush, 1.2f * pxScale);
        context.FillRectangle(new Rect(pill.Left, pill.Top, 4f * pxScale, pill.Height), _brush);

        _brush.Color = inkCol.ToColor4(0.95f * alpha);
        context.DrawTextLayout(new Vector2(center.X - tm.WidthDip * 0.5f + 2f * pxScale, center.Y - tm.HeightDip * 0.5f), tl, _brush, DrawTextOptions.None);
    }

    private void DrawTacticalHudOverlay(
        ID2D1DeviceContext context,
        TextLayoutCache textCache,
        ThrillerMetadata meta,
        ThrillerShotKind shot,
        float w,
        float h,
        float build,
        float drop,
        bool isBridge,
        bool isOutro,
        RgbaColor alertRed,
        RgbaColor alertAmber,
        float pxScale,
        float alpha)
    {
        // Flush left-aligned with bottom-left HUD (x = marginX, y = 7.4% so it sits cleanly below contact-sheet K01 tile badge AND aligns flush on full-res 1080p!)
        float marginX = w * 0.056f;
        float topY = h * 0.072f;
        float botY = h * 0.905f;
        float hudSize = Math.Clamp(h * 0.016f, 4.2f, 17f);

        float leftCardX = marginX;
        string topLeftText = $"REC  //  {meta.CameraLabel}  //  {meta.ExhibitTag}";
        (IDWriteTextLayout tlL, TextMeasurement tlM) = MeasureClampedSingleLine(textCache, topLeftText, MetadataFontFamily, hudSize, w * 0.42f, FontWeight.SemiBold);
        Rect tlCard = new(leftCardX - 8f * pxScale, topY - 4f * pxScale, tlM.WidthDip + 28f * pxScale, tlM.HeightDip + 8f * pxScale);

        _brush!.Color = CardSurface.ToColor4(0.84f * alpha);
        context.FillRectangle(tlCard, _brush);
        _brush.Color = ColdSteel.ToColor4(0.55f * alpha);
        context.DrawRectangle(tlCard, _brush, 1.0f * pxScale);

        float recDotR = 4.4f * pxScale;
        Vector2 recPos = new(tlCard.Left + 10f * pxScale, tlCard.Top + tlCard.Height * 0.5f);
        _brush.Color = alertRed.ToColor4((meta.IsRecPulseOn || drop > 0.20f ? 0.98f : 0.40f) * alpha);
        context.FillEllipse(new Ellipse(recPos, recDotR, recDotR), _brush);

        _brush.Color = InkBrightSpec.ToColor4(0.92f * alpha);
        context.DrawTextLayout(new Vector2(tlCard.Left + 20f * pxScale, topY), tlL, _brush, DrawTextOptions.None);

        // Top-right high-contrast Case Code + live SMPTE Timecode card
        string topRightText = $"{meta.CaseCode}   [{meta.Timecode}]";
        (IDWriteTextLayout trL, TextMeasurement trM) = MeasureClampedSingleLine(textCache, topRightText, MetadataFontFamily, hudSize, w * 0.34f, FontWeight.SemiBold);
        Rect trCard = new(w - marginX - trM.WidthDip - 16f * pxScale, topY - 4f * pxScale, trM.WidthDip + 16f * pxScale, trM.HeightDip + 8f * pxScale);
        _brush.Color = CardSurface.ToColor4(0.86f * alpha);
        context.FillRectangle(trCard, _brush);
        _brush.Color = (drop > 0.25f || build > 0.35f ? alertRed : BrightSteel).ToColor4(0.72f * alpha);
        context.DrawRectangle(trCard, _brush, 1.1f * pxScale);
        _brush.Color = (drop > 0.25f ? alertAmber : InkBrightSpec).ToColor4(0.95f * alpha);
        context.DrawTextLayout(new Vector2(trCard.Left + 8f * pxScale, topY), trL, _brush, DrawTextOptions.None);

        // Bottom-left Coordinates + Shot Mode card
        string botLeftText = $"{meta.Coordinates}   //   {shot.ToString().ToUpperInvariant()}";
        (IDWriteTextLayout blL, TextMeasurement blM) = MeasureClampedSingleLine(textCache, botLeftText, MetadataFontFamily, hudSize * 0.92f, w * 0.48f, FontWeight.Medium);
        Rect blCard = new(marginX - 6f * pxScale, botY - 3f * pxScale, blM.WidthDip + 12f * pxScale, blM.HeightDip + 6f * pxScale);
        _brush.Color = CardSurface.ToColor4(0.78f * alpha);
        context.FillRectangle(blCard, _brush);
        _brush.Color = BrightSteel.ToColor4((isBridge ? 0.78f : 0.90f) * alpha);
        context.DrawTextLayout(new Vector2(marginX, botY), blL, _brush, DrawTextOptions.None);

        // Bottom-right Shot Telemetry card
        (IDWriteTextLayout brL, TextMeasurement brM) = MeasureClampedSingleLine(textCache, meta.TelemetryRight, MetadataFontFamily, hudSize * 0.92f, w * 0.34f, FontWeight.SemiBold);
        Rect brCard = new(w - marginX - brM.WidthDip - 12f * pxScale, botY - 3f * pxScale, brM.WidthDip + 12f * pxScale, brM.HeightDip + 6f * pxScale);
        _brush.Color = CardSurface.ToColor4(0.80f * alpha);
        context.FillRectangle(brCard, _brush);
        _brush.Color = (drop > 0.25f ? alertAmber : (isOutro ? alertRed : InkBrightSpec)).ToColor4(0.92f * alpha);
        context.DrawTextLayout(new Vector2(brCard.Left + 6f * pxScale, botY), brL, _brush, DrawTextOptions.None);
    }

    private void DrawPrecisionReticle(
        ID2D1DeviceContext context,
        Vector2 center,
        float radius,
        double angleRad,
        RgbaColor primaryCol,
        RgbaColor secondaryCol,
        float pxScale,
        float alpha)
    {
        if (radius <= 8f || alpha <= 0.01f) return;

        // True circular precision ring
        _brush!.Color = secondaryCol.ToColor4(0.42f * alpha);
        context.DrawEllipse(new Ellipse(center, radius, radius), _brush, 1.2f * pxScale);

        const int ArcCount = 4;
        const int ArcSteps = 10;
        float arcSpan = 0.72f;
        _brush.Color = primaryCol.ToColor4(0.88f * alpha);
        for (int a = 0; a < ArcCount; a++)
        {
            float baseA = (float)angleRad + a * (MathF.PI * 0.5f);
            Vector2 prev = center + new Vector2(MathF.Cos(baseA), MathF.Sin(baseA)) * (radius * 0.87f);
            for (int s = 1; s <= ArcSteps; s++)
            {
                float ang = baseA + (arcSpan * s / ArcSteps);
                Vector2 next = center + new Vector2(MathF.Cos(ang), MathF.Sin(ang)) * (radius * 0.87f);
                context.DrawLine(prev, next, _brush, 2.4f * pxScale);
                prev = next;
            }
        }

        _brush.Color = BrightSteel.ToColor4(0.65f * alpha);
        for (int k = 0; k < 12; k++)
        {
            float ang = -(float)angleRad * 0.6f + k * (MathF.PI * 2f / 12f);
            Vector2 dir = new(MathF.Cos(ang), MathF.Sin(ang));
            float tickLen = (k % 3 == 0 ? 14f : 7f) * pxScale;
            context.DrawLine(center + dir * (radius - tickLen), center + dir * (radius + 3f * pxScale), _brush, (k % 3 == 0 ? 1.8f : 1.0f) * pxScale);
        }
    }

    private void DrawRubberStamp(
        ID2D1DeviceContext context,
        TextLayoutCache textCache,
        string stampText,
        Vector2 center,
        float angleRad,
        RgbaColor stampCol,
        float h,
        float pxScale,
        float alpha)
    {
        // High-contrast dual-tone stamp (crimson double frame + bright bone/crimson ink so it survives Grayscale 100%!)
        float size = Math.Clamp(h * 0.038f, 9f, 44f);
        (IDWriteTextLayout layout, TextMeasurement m) = MeasureClampedSingleLine(
            textCache, stampText, HeroAntonFamily, size, h * 0.48f, FontWeight.Normal);

        Matrix3x2 prev = context.Transform;
        context.Transform = Matrix3x2.CreateRotation(angleRad) * Matrix3x2.CreateTranslation(center) * prev;

        float padX = 18f * pxScale;
        float padY = 7f * pxScale;
        Rect outer = new(-m.WidthDip * 0.5f - padX, -m.HeightDip * 0.5f - padY, m.WidthDip + padX * 2f, m.HeightDip + padY * 2f);
        Rect inner = new(outer.Left + 4.5f * pxScale, outer.Top + 4.5f * pxScale, outer.Width - 9f * pxScale, outer.Height - 9f * pxScale);

        _brush!.Color = new Color4(0.14f, 0.02f, 0.02f, 0.78f * alpha);
        context.FillRectangle(outer, _brush);
        _brush.Color = stampCol.ToColor4(0.96f * alpha);
        context.DrawRectangle(outer, _brush, 2.8f * pxScale);
        _brush.Color = RgbaColor.Lerp(stampCol, InkBrightSpec, 0.45f).ToColor4(0.85f * alpha);
        context.DrawRectangle(inner, _brush, 1.1f * pxScale);

        _brush.Color = RgbaColor.Lerp(stampCol, InkBrightSpec, 0.55f).ToColor4(0.98f * alpha);
        context.DrawTextLayout(new Vector2(-m.WidthDip * 0.5f, -m.HeightDip * 0.5f), layout, _brush, DrawTextOptions.None);
        context.Transform = prev;
    }

    private void DrawCornerBrackets(ID2D1DeviceContext context, Rect r, float len, Color4 col, float strokeW)
    {
        _brush!.Color = col;
        context.DrawLine(new Vector2(r.Left, r.Top), new Vector2(r.Left + len, r.Top), _brush, strokeW);
        context.DrawLine(new Vector2(r.Left, r.Top), new Vector2(r.Left, r.Top + len), _brush, strokeW);
        context.DrawLine(new Vector2(r.Right, r.Top), new Vector2(r.Right - len, r.Top), _brush, strokeW);
        context.DrawLine(new Vector2(r.Right, r.Top), new Vector2(r.Right, r.Top + len), _brush, strokeW);
        context.DrawLine(new Vector2(r.Left, r.Bottom), new Vector2(r.Left + len, r.Bottom), _brush, strokeW);
        context.DrawLine(new Vector2(r.Left, r.Bottom), new Vector2(r.Left, r.Bottom - len), _brush, strokeW);
        context.DrawLine(new Vector2(r.Right, r.Bottom), new Vector2(r.Right - len, r.Bottom), _brush, strokeW);
        context.DrawLine(new Vector2(r.Right, r.Bottom), new Vector2(r.Right, r.Bottom - len), _brush, strokeW);
    }

    private void DrawCircularDropShockwave(
        ID2D1DeviceContext context,
        Vector2 center,
        double elapsed,
        float drop,
        bool isAmberVariant,
        RgbaColor alertRed,
        RgbaColor alertAmber,
        float minDim,
        float pxScale,
        float alpha)
    {
        // True circular shockwave ring — bright luminous impact punch visible at 1080p & 160x90 thumbnail!
        float p = Math.Clamp((float)(elapsed / 0.75), 0.12f, 1.0f);
        float eased = MotionMath.Ease(p, EasingKind.ExpoOut);
        float r1 = minDim * (0.20f + eased * 0.42f);
        float r2 = r1 * 0.76f;
        float fade = Math.Max(0.45f, 1f - p * 0.75f) * drop * alpha;

        RgbaColor outerCol = isAmberVariant ? alertAmber : alertRed;
        RgbaColor innerCol = InkBrightSpec;

        _brush!.Color = outerCol.ToColor4(0.55f * fade);
        context.DrawEllipse(new Ellipse(center, r1, r1), _brush, 10.0f * pxScale);
        _brush.Color = innerCol.ToColor4(0.95f * fade);
        context.DrawEllipse(new Ellipse(center, r1, r1), _brush, 2.4f * pxScale);

        _brush.Color = outerCol.ToColor4(0.62f * fade);
        context.DrawEllipse(new Ellipse(center, r2, r2), _brush, 1.8f * pxScale, _dashedStroke);
    }

    private void DrawEdgeAlertVignette(ID2D1DeviceContext context, float w, float h, RgbaColor col, float alpha)
    {
        if (alpha <= 0.005f) return;
        _stopScratch3[0] = new GradientStop(0.0f, new Color4(0f, 0f, 0f, 0f));
        _stopScratch3[1] = new GradientStop(0.64f, new Color4(0f, 0f, 0f, 0f));
        _stopScratch3[2] = new GradientStop(1.0f, col.ToColor4(alpha));
        using ID2D1GradientStopCollection stops = context.CreateGradientStopCollection(_stopScratch3);
        using ID2D1RadialGradientBrush vig = context.CreateRadialGradientBrush(
            new RadialGradientBrushProperties { Center = new Vector2(w * 0.5f, h * 0.5f), RadiusX = w * 0.65f, RadiusY = h * 0.65f }, stops);
        context.FillRectangle(new Rect(0, 0, w, h), vig);
    }

    private void DrawImpactFlashWash(ID2D1DeviceContext context, float w, float h, Vector2 center, RgbaColor col, float alpha)
    {
        if (alpha <= 0.005f) return;
        _stopScratch3[0] = new GradientStop(0.0f, col.ToColor4(alpha));
        _stopScratch3[1] = new GradientStop(0.55f, col.ToColor4(alpha * 0.35f));
        _stopScratch3[2] = new GradientStop(1.0f, new Color4(0f, 0f, 0f, 0f));
        using ID2D1GradientStopCollection stops = context.CreateGradientStopCollection(_stopScratch3);
        using ID2D1RadialGradientBrush grad = context.CreateRadialGradientBrush(
            new RadialGradientBrushProperties { Center = center, RadiusX = w * 0.55f, RadiusY = h * 0.55f }, stops);
        context.FillRectangle(new Rect(0, 0, w, h), grad);
    }

    private ThrillerPhrasePlan GetOrBuildPlan(
        LyricDocument doc,
        in ClassicPhraseView phrase,
        ThrillerShotKind shot,
        uint songSeed,
        float w,
        float h,
        SongSection section,
        float drop)
    {
        var key = new PlanCacheKey(songSeed, phrase.LineIndex, phrase.Words.Count, (int)MathF.Round(w), (int)MathF.Round(h), shot, section);
        if (_cachedPlan is not null && _cachedKey == key)
        {
            return _cachedPlan.Value;
        }

        ThrillerPhrasePlan built = ActionCrimeThrillerShotPlanner.BuildPhrasePlan(doc, in phrase, shot, songSeed, w, h, section, drop);
        _cachedKey = key;
        _cachedPlan = built;
        return built;
    }

    private void EnsureDustSeeded(uint songSeed)
    {
        if (_dustSeed == songSeed) return;
        _dustSeed = songSeed;
        var rng = new DeterministicRng(songSeed ^ 0x4170C3u);
        for (int i = 0; i < DustCount; i++)
        {
            _dX[i] = rng.NextFloat(0f, 1f);
            _dY[i] = rng.NextFloat(0f, 1f);
            _dVx[i] = rng.NextFloat(-0.010f, 0.016f);
            _dVy[i] = rng.NextFloat(-0.008f, 0.008f);
            _dR[i] = rng.NextFloat(1.1f, 3.0f);
            _dPhase[i] = rng.NextFloat(0f, 6.28318f);
        }
    }

    private void EnsureDeviceResources(ID2D1DeviceContext context)
    {
        using ID2D1Device device = context.Device;
        IntPtr ptr = device.NativePointer;
        if (_cachedDevicePtr != ptr)
        {
            ReleaseDeviceResources();
            _cachedDevicePtr = ptr;
        }

        _brush ??= context.CreateSolidColorBrush(new Color4(1f, 1f, 1f, 1f));
        _sharpStroke ??= context.Factory.CreateStrokeStyle(new StrokeStyleProperties
        {
            StartCap = CapStyle.Flat,
            EndCap = CapStyle.Flat,
            LineJoin = LineJoin.Miter
        });
        _dashedStroke ??= context.Factory.CreateStrokeStyle(new StrokeStyleProperties
        {
            StartCap = CapStyle.Flat,
            EndCap = CapStyle.Flat,
            DashStyle = DashStyle.Dash
        });
    }

    private void ReleaseDeviceResources()
    {
        _brush?.Dispose();
        _brush = null;
        _sharpStroke?.Dispose();
        _sharpStroke = null;
        _dashedStroke?.Dispose();
        _dashedStroke = null;
    }

    private static (IDWriteTextLayout Layout, TextMeasurement Metrics) MeasureClampedSingleLine(
        TextLayoutCache textCache,
        string text,
        string fontFamily,
        float desiredFontSizeDip,
        float maxAllowedWidthDip,
        FontWeight weight,
        FontStyle fontStyle = FontStyle.Normal)
    {
        (IDWriteTextLayout layout, TextMeasurement metrics) = textCache.GetMeasuredLayout(
            text,
            fontFamily,
            desiredFontSizeDip,
            maxWidthDip: 8192f,
            maxHeightDip: 2048f,
            fontWeight: weight,
            fontStyle: fontStyle,
            wordWrapping: WordWrapping.NoWrap);

        if (metrics.WidthDip > maxAllowedWidthDip && metrics.WidthDip > 1f)
        {
            float scale = Math.Clamp(maxAllowedWidthDip / metrics.WidthDip, 0.22f, 1.0f);
            float minFloor = Math.Min(desiredFontSizeDip, 3.2f);
            float clampedSize = Math.Max(minFloor, desiredFontSizeDip * scale);
            return textCache.GetMeasuredLayout(
                text,
                fontFamily,
                clampedSize,
                maxWidthDip: 8192f,
                maxHeightDip: 2048f,
                fontWeight: weight,
                fontStyle: fontStyle,
                wordWrapping: WordWrapping.NoWrap);
        }

        return (layout, metrics);
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        ReleaseDeviceResources();
    }

    private readonly record struct PlanCacheKey(uint SongSeed, int LineIndex, int WordCount, int W, int H, ThrillerShotKind Shot, SongSection Section);

    private readonly record struct ResolvedWordDraw(
        int WordIndex,
        IDWriteTextLayout Layout,
        TextMeasurement Metrics,
        Vector2 Center,
        Rect Box,
        float Scale,
        float RotationRad,
        float Alpha,
        bool IsActive,
        bool IsDisplayFont,
        string MicroTag);
}
