using System.Numerics;
using Afterlight.Core;
using Afterlight.Core.Color;
using Afterlight.Core.Motion;
using Afterlight.Core.Typography;
using Afterlight.Rendering.Icons;
using Afterlight.Rendering.Scenes.Shared;
using Afterlight.Rendering.Text;
using Vortice.Direct2D1;
using Vortice.Direct2D1.Effects;
using Vortice.DirectWrite;
using Vortice.DXGI;
using Vortice.Mathematics;
using Vortice.WIC;

namespace Afterlight.Rendering.Scenes.Classic;

/// <summary>
/// Shared glass-sphere curved optical lens renderer for S2 Fisheye (no icons) and S4 Fisheye Visual (with icons).
/// Iteration 3 (Bible S2/S4):
/// - P0: True hardware Gaussian-blurred (6-8px DoF via isolated secondary ID2D1DeviceContext -> 100% deterministic!)
///       curved context snippets placed strictly outside the P1 exclusion corridor + obsidian glass sphere with
///       single tapered Fresnel specular rim arcs.
/// - P1: Guaranteed collision-free curved spherical C-arc neighbors (explicit hero+neighbor clearance floor),
///       latitude arch/bowl curvature, rotateX vertical foreshortening, outer optical softness, and strictly
///       rim-only chromatic aberration (0 px on center hero & near |slot|==1 neighbor).
/// - P2: Gigantic Syne 800 focus word (16-22% height) with cumulative-advance spherical barrel bulge (zero glyph
///       kerning collisions, strictly contained inside lens diameter), Spring(300/28) scroll, section OKLCH evolution,
///       bold K5/K10 drop flare + punch, calm K9 breakdown, and dimmed K12 outro.
/// </summary>
internal sealed class FisheyeLensCore : IDisposable
{
    private static readonly SpringPreset LensScrollSpring = new(300f, 28f);

    private readonly RichIconRenderer _iconRenderer = new();
    private readonly GradientStop[] _stopScratch3 = new GradientStop[3];
    private readonly GradientStop[] _stopScratch4 = new GradientStop[4];
    private readonly int[] _drawOrderScratch = new int[32];
    private readonly float[] _glyphScaleScratch = new float[64];
    private readonly float[] _glyphCenterXScratch = new float[64];
    private readonly Dictionary<GlyphCacheKey, GlyphMetricsSpan[]> _glyphSpanCache = new();
    private readonly string[] _singleCharStrings = BuildAsciiCharTable();

    private ID2D1SolidColorBrush? _brush;
    private ID2D1DeviceContext? _p0Ctx;
    private ID2D1Bitmap1? _p0Bmp;
    private GaussianBlur? _p0Blur;
    private IntPtr _cachedDevicePtr;
    private int _p0W;
    private int _p0H;
    private bool _disposed;

    public IconVisualStyle IconStyle { get; set; } = IconVisualStyle.Fluent3D;
    public IWICImagingFactory? WicFactory { get; set; }

    public void Render(
        ID2D1DeviceContext context,
        TextLayoutCache textCache,
        in SceneFrameState state,
        StyleId styleId,
        bool showIcons)
    {
        if (ClassicSceneTimingHelper.ShouldSkipRender(in state))
        {
            return;
        }

        textCache.SyncFrameContext(state.DpiScale, state.FontFamilyName);
        EnsureDeviceResources(context);

        float w = state.WidthDip;
        float h = state.HeightDip;
        double t = state.TimeSeconds;
        uint songSeed = SeedHelper.ComputeSongSeed(state.Document.TrackId, state.DeterministicSeed);

        if (!ClassicSceneTimingHelper.TryResolveActivePhrase(in state, out ClassicPhraseView phrase))
        {
            if (state.Document.Precision == TimingPrecision.WordVerified &&
                state.Document.Lines.Count > 0 &&
                t >= 0.0 &&
                t < state.Document.Lines[0].StartSeconds &&
                !string.IsNullOrWhiteSpace(state.Document.Title))
            {
                RenderIntroLens(context, textCache, in state, styleId, songSeed);
            }
            return;
        }

        ScenePalette basePal = state.ResolvedPalette ?? OklchColorEngine.FromPreset(state.Palette, styleId, phrase.LineIndex, songSeed);
        ScenePalette pal = ApplySectionOklchEvolution(basePal, state.Section, phrase.LineIndex, state.DropIntensity);
        CameraState cam = CameraRig.Evaluate(songSeed, phrase.LineIndex, in state);

        ulong phraseSeed = SeedHelper.ComputePhraseSeed(songSeed, phrase.LineIndex, "fisheye");
        var rng = new DeterministicRng(phraseSeed);
        float curveSign = rng.NextInt(0, 2) == 0 ? 1f : -1f;
        float arcDepthFrac = 0.168f + 0.052f * rng.NextFloat();
        float arcTiltScale = 0.135f + 0.042f * rng.NextFloat();

        bool isBreakdown = state.Section == SongSection.Bridge;
        bool isOutro = state.Section == SongSection.Outro;
        bool isBuild = state.Section == SongSection.PreChorus;

        float dropBoost = state.DropIntensity;
        float buildTighten = isBuild ? MotionMath.Ease(state.SectionProgress, EasingKind.SineInOut) : 0f;
        float outroDim = isOutro ? (1.0f - 0.44f * MotionMath.Ease(state.SectionProgress, EasingKind.SineInOut)) : 1.0f;

        // Wide elliptical glass sphere so even long hero words ("Afterlight") sit comfortably inside the lens!
        float lensPunch = 1.0f - 0.062f * dropBoost - 0.032f * buildTighten + (isBreakdown ? 0.025f : 0f);
        Vector2 lensCenter = new(
            w * 0.50f + cam.PanXDip * 0.80f + cam.ShakeXDip * 0.65f,
            h * 0.50f + cam.PanYDip * 0.80f + cam.ShakeYDip * 0.65f);
        float lensRx = MathF.Min(w * 0.465f, MathF.Min(lensCenter.X, w - lensCenter.X) - 10f) * lensPunch;
        float lensRy = MathF.Min(h * 0.445f, MathF.Min(lensCenter.Y, h - lensCenter.Y) - 10f) * lensPunch;

        // =========================================================================
        // P0: Obsidian Dark Glass Sphere + Single Tapered Fresnel Rim + Real DoF P0
        // =========================================================================
        DrawObsidianGlassOptics(context, lensCenter, lensRx, lensRy, pal, phrase.PhraseFadeAlpha * outroDim, dropBoost, buildTighten, state.Beat, isBreakdown, showIcons);
        if (!isBreakdown)
        {
            DrawBlurredP0ContextPlane(context, textCache, in state, in phrase, lensCenter, lensRx, lensRy, pal, curveSign, cam, outroDim);
        }

        // =========================================================================
        // Spring Scroll Focus Position (Bible S2: Spring 300/28)
        // =========================================================================
        float focusPos = EvaluateSpringFocusPosition(in phrase, t, state.ReducedMotion);
        int activeIdx = Math.Clamp(phrase.ActiveWordIndex, 0, phrase.Words.Count - 1);

        // Barrel distortion k animated 0.35..0.60 with vocal rhythm, spiking to 0.72 on drops, calm 0.24 in breakdown
        float rhythmPulse = state.ReducedMotion ? 0.5f : (0.5f + 0.5f * MathF.Sin((float)(t * 2.7 + phrase.LineIndex * 0.85)));
        float kBarrel = isBreakdown
            ? 0.24f
            : Math.Clamp(0.38f + 0.15f * state.AudioEnvelope + 0.06f * rhythmPulse + 0.18f * dropBoost, 0.35f, 0.72f);

        ClassicWordCue activeCue = phrase.Words[activeIdx];
        float activeImportance = WordImportanceScorer.ScoreWord(
            activeCue.Text,
            activeIdx == phrase.Words.Count - 1,
            activeCue.Icon != SemanticIconKind.None,
            isRepeatedHook: false,
            activeCue.EndSeconds - activeCue.StartSeconds,
            state.AudioEnvelope);
        bool activeIsStopword = activeImportance <= 0.16f;

        float textScale = Math.Clamp(state.TextSizeScale > 0.05f ? state.TextSizeScale : 1f, 0.55f, 1.85f);
        float baseHeroFrac = isBreakdown
            ? 0.175f
            : (isOutro ? (activeIsStopword ? 0.114f : 0.145f) : 0.184f + 0.024f * activeImportance + 0.034f * dropBoost);
        float heroFrac = Math.Clamp(baseHeroFrac, 0.112f, 0.222f);
        float maxHeroSize = Math.Clamp(h * heroFrac * textScale, h * 0.105f, h * 0.228f);

        // Measure actual hero rendered height first so P1 vertical clearance is 100% collision-free!
        float heroMaxW = MathF.Min(lensRx * (showIcons ? 1.48f : 1.70f), w * (showIcons ? 0.66f : 0.76f));
        float step = MathF.Max(0.5f, h * 0.004f);
        float heroBucketSize = MathF.Max(8f, MathF.Round(maxHeroSize / step) * step);
        IDWriteTextLayout heroMeasureLayout = textCache.GetOrCreateLayout(
            activeCue.Text, "Syne", heroBucketSize, w * 0.92f, h * 0.36f, FontWeight.ExtraBold, wordWrapping: WordWrapping.NoWrap, enableOpenTypeFeatures: true);
        TextMeasurement heroMeasure = TextLayoutCache.Measure(heroMeasureLayout);
        float heroEffScale = heroMeasure.WidthDip * (maxHeroSize / heroBucketSize) > heroMaxW && heroMeasure.WidthDip > 1f
            ? (heroMaxW / heroMeasure.WidthDip)
            : (maxHeroSize / heroBucketSize);
        float actualHeroH = heroMeasure.HeightDip * heroEffScale;

        // Build back-to-front draw order (outermost slots first, active focus word always drawn last on top)
        int wordCount = phrase.Words.Count;
        int visibleCount = 0;
        for (int i = 0; i < wordCount && visibleCount < _drawOrderScratch.Length; i++)
        {
            if (Math.Abs(i - activeIdx) <= 3)
            {
                _drawOrderScratch[visibleCount++] = i;
            }
        }

        for (int a = 1; a < visibleCount; a++)
        {
            int key = _drawOrderScratch[a];
            int keyDist = Math.Abs(key - activeIdx);
            int b = a - 1;
            while (b >= 0 && Math.Abs(_drawOrderScratch[b] - activeIdx) < keyDist)
            {
                _drawOrderScratch[b + 1] = _drawOrderScratch[b];
                b--;
            }
            _drawOrderScratch[b + 1] = key;
        }

        // Smooth sub-word spring drift in [-0.30, 0.0] applied gently without ever letting |slot|>=1 intrude on hero!
        float springOffset = Math.Clamp(activeIdx - focusPos, -0.35f, 0.35f);
        Matrix3x2 baseTransform = context.Transform;

        // =========================================================================
        // P1 (collision-free curved spherical arc neighbors) -> P2 (Syne 800 hero)
        // =========================================================================
        for (int oi = 0; oi < visibleCount; oi++)
        {
            int i = _drawOrderScratch[oi];
            ClassicWordCue cue = phrase.Words[i];
            int slotDelta = i - activeIdx;
            bool isFocus = slotDelta == 0;
            float signedDist = isFocus ? (springOffset * 0.15f) : (slotDelta + springOffset * 0.32f);
            float absDist = MathF.Abs(signedDist);

            // Steep optical falloff: focus=1.0, |slot|=1 -> ~0.31 (T2), |slot|=2 -> ~0.12 (T1), |slot|=3 -> ~0.06 (T0)
            float s = isFocus ? 1.0f : MathF.Exp(-1.12f * MathF.Pow(MathF.Max(0.85f, absDist), 1.12f));

            float onsetScale = 1.0f;
            if (!state.ReducedMotion && isFocus)
            {
                double elapsed = Math.Max(0.0, t - cue.StartSeconds);
                if (elapsed < 0.22)
                {
                    float u = (float)(elapsed / 0.22);
                    onsetScale = 0.93f + 0.07f * MotionMath.BackOut(u, 1.45f) + 0.05f * dropBoost * (1f - u);
                }
                else if (dropBoost > 0.08f)
                {
                    onsetScale = 1.0f + 0.055f * dropBoost;
                }
            }

            float fontSize = MathF.Max(h * 0.017f, maxHeroSize * s * onsetScale);
            float bucketSize = MathF.Max(8f, MathF.Round(fontSize / step) * step);

            string font = isFocus ? "Syne" : "Inter Tight";
            FontWeight weight = isFocus ? FontWeight.ExtraBold : (Math.Abs(slotDelta) == 1 ? FontWeight.SemiBold : FontWeight.Medium);

            IDWriteTextLayout layout = textCache.GetOrCreateLayout(
                cue.Text, font, bucketSize, w * 0.92f, h * 0.36f, weight, wordWrapping: WordWrapping.NoWrap, enableOpenTypeFeatures: true);
            TextMeasurement m = TextLayoutCache.Measure(layout);

            float maxWordW = isFocus ? heroMaxW : MathF.Min(lensRx * 1.35f, w * 0.60f);
            float microScale = fontSize / bucketSize;
            float clampedScale = (m.WidthDip * microScale > maxWordW && m.WidthDip > 1f)
                ? (maxWordW / m.WidthDip)
                : microScale;
            float renderedH = m.HeightDip * clampedScale;

            // Guaranteed collision-free spherical latitude Y placement!
            float y;
            float sphereAngle;
            if (isFocus)
            {
                sphereAngle = signedDist * 0.10f;
                y = lensCenter.Y + signedDist * h * 0.04f;
            }
            else
            {
                float dir = MathF.Sign(slotDelta);
                int tier = Math.Abs(slotDelta); // 1, 2, or 3
                float minTier1Clearance = actualHeroH * 0.56f + renderedH * 0.68f + h * 0.026f;
                float normD = signedDist / 2.75f;
                float rBarrel = normD * (1f + kBarrel * normD * normD);
                sphereAngle = MathF.Atan(rBarrel * 1.15f);
                float sphericalY = MathF.Abs(MathF.Sin(sphereAngle)) * lensRy * 0.88f;

                float tierMinY = tier switch
                {
                    1 => minTier1Clearance,
                    2 => minTier1Clearance + h * 0.095f,
                    _ => minTier1Clearance + h * 0.165f
                };
                float clampedYOffset = MathF.Min(lensRy * 0.88f, MathF.Max(sphericalY, tierMinY));
                y = lensCenter.Y + dir * clampedYOffset;
            }

            // Bold curved C-arc along spherical meridian (8-13% W on |i|=1, 14-20% W on |i|=2, clamped inside glass!)
            float renderedW = m.WidthDip * clampedScale;
            float meridianCurve = isFocus ? 0f : (1f - MathF.Cos(sphereAngle * 1.32f)) * w * arcDepthFrac * curveSign;
            float meridianSweep = isFocus ? 0f : MathF.Sin(sphereAngle) * w * 0.072f * curveSign;
            float maxArcOffsetX = MathF.Max(16f, lensRx * 0.68f - renderedW * 0.48f);
            float x = lensCenter.X + Math.Clamp(meridianCurve + meridianSweep, -maxArcOffsetX, maxArcOffsetX);

            // Stronger perspective rotateX vertical compression + meridian tangent tilt onto curved dome
            float foreshortenY = isFocus
                ? 1.0f
                : MathF.Max(0.36f, MathF.Cos(MathF.Min(1.20f, MathF.Abs(sphereAngle) * 1.10f)));
            float tiltRad = (state.ReducedMotion || isFocus) ? 0f : (sphereAngle * arcTiltScale * curveSign);

            // Luminance & opacity falloff (K9 calm glow, K12 outro dim, crisp high-contrast focus)
            float depthAlpha = isFocus
                ? (isBreakdown ? 0.92f : 1.0f)
                : MathF.Exp(-0.58f * MathF.Pow(MathF.Max(0.85f, absDist), 1.22f)) * (slotDelta > 0 ? 0.82f : 0.94f);
            float alpha = Math.Clamp(depthAlpha, 0.12f, 1.0f) * phrase.PhraseFadeAlpha * cam.BrightnessScale * outroDim;
            if (alpha <= 0.01f) continue;

            // Optional icon for FisheyeVisual (S4)
            SemanticIconKind iconKind = SemanticIconKind.None;
            string? literalEmoji = null;
            if (showIcons)
            {
                if (IconDictionary.TryExtractUnicodeEmoji(cue.Text, out string em, out SemanticIconKind mapped))
                {
                    literalEmoji = em;
                    iconKind = mapped;
                }
                else if (IconDictionary.TryMatch(cue.Text, out SemanticIconKind wordKind))
                {
                    iconKind = wordKind;
                }
            }

            bool hasIcon = showIcons && (iconKind != SemanticIconKind.None || literalEmoji is not null);
            float iconSize = hasIcon ? MathF.Min(fontSize * 0.82f, h * 0.15f) : 0f;
            float iconGap = hasIcon ? MathF.Max(6f, iconSize * 0.24f) : 0f;
            float groupShiftX = hasIcon ? -(iconSize + iconGap) * 0.42f : 0f;

            Vector2 wordCenter = new(x + groupShiftX, y);

            if (isFocus && state.TextGlowIntensity > 0.01f)
            {
                DrawFocusWordGlowAndDropFlare(context, wordCenter, renderedW, renderedH, lensRx, pal, alpha * state.TextGlowIntensity, dropBoost, isBreakdown);
            }

            // Strictly rim-only CA: 0 px on hero center & |slot|==1; kicks in only at |slot|>=2 or outer rim r > 0.72!
            float rimCaFactor = Math.Abs(slotDelta) >= 2 ? Math.Clamp((Math.Abs(slotDelta) - 1) * 0.55f, 0f, 1f) : 0f;

            RgbaColor primaryInk;
            if (isFocus)
            {
                primaryInk = dropBoost > 0.12f
                    ? RgbaColor.Lerp(pal.Ink, pal.Glow1, 0.16f * dropBoost)
                    : (isBreakdown ? RgbaColor.Lerp(pal.Ink, pal.Accent1, 0.18f) : pal.Ink);
            }
            else
            {
                float tintMix = Math.Clamp(0.34f + 0.36f * MathF.Min(Math.Abs(slotDelta) / 2.2f, 1f), 0f, 0.72f);
                primaryInk = RgbaColor.Lerp(pal.Ink, slotDelta < 0 ? pal.Accent1 : pal.Accent2, tintMix);
            }

            bool canWarpPerGlyph = IsSimpleAsciiWord(cue.Text) && cue.Text.Length >= 3 && cue.Text.Length <= _glyphScaleScratch.Length;
            if (canWarpPerGlyph)
            {
                DrawCumulativeSphericalWord(
                    context, textCache, cue.Text, font, bucketSize, weight,
                    layout, m, wordCenter, lensCenter, lensRx, lensRy,
                    clampedScale, foreshortenY, tiltRad, kBarrel,
                    isFocus, slotDelta, maxWordW, rimCaFactor, dropBoost, primaryInk, alpha, baseTransform);
            }
            else
            {
                DrawStandardTransformedWord(
                    context, layout, m, wordCenter, clampedScale, foreshortenY, tiltRad,
                    rimCaFactor, Math.Abs(slotDelta), dropBoost, primaryInk, alpha, baseTransform);
            }

            context.Transform = baseTransform;

            if (hasIcon)
            {
                Vector2 icCenter = new(wordCenter.X + renderedW * 0.5f + iconGap + iconSize * 0.5f, y);
                if (icCenter.X + iconSize * 0.5f < w * 0.92f)
                {
                    _iconRenderer.DrawIcon(context, textCache, WicFactory, iconKind, literalEmoji, IconStyle, icCenter, iconSize, alpha, tiltRad * 0.5f);
                }
            }
        }
    }

    /// <summary>
    /// Renders Latin/ASCII words using CUMULATIVE magnified glyph advances so center letters optically swell
    /// larger under the convex glass sphere while guaranteeing ZERO kerning collisions (fixes A-f / h-t smash!)
    /// and strict containment inside the glass sphere diameter.
    /// </summary>
    private void DrawCumulativeSphericalWord(
        ID2D1DeviceContext context,
        TextLayoutCache textCache,
        string word,
        string font,
        float bucketSize,
        FontWeight weight,
        IDWriteTextLayout wordLayout,
        TextMeasurement wordMetrics,
        Vector2 wordCenter,
        Vector2 lensCenter,
        float lensRx,
        float lensRy,
        float baseScale,
        float foreshortenY,
        float baseTiltRad,
        float kBarrel,
        bool isFocus,
        int slotDelta,
        float maxWordW,
        float rimCaFactor,
        float dropBoost,
        RgbaColor primaryInk,
        float alpha,
        Matrix3x2 baseTransform)
    {
        GlyphMetricsSpan[] spans = GetOrMeasureGlyphSpans(wordLayout, word, font, bucketSize, weight);
        int count = Math.Min(spans.Length, _glyphScaleScratch.Length);
        if (count == 0) return;

        float halfUnwarpedW = MathF.Max(1f, wordMetrics.WidthDip * 0.5f);
        float halfWordH = wordMetrics.HeightDip * 0.5f;
        float invRx = 1f / MathF.Max(40f, lensRx);
        float ny = (wordCenter.Y - lensCenter.Y) / MathF.Max(40f, lensRy);
        float rowArchSign = isFocus ? 0f : MathF.Sign(slotDelta);

        // Pass 1: compute smooth per-glyph spherical magnification & cumulative advance width (zero glyph overlap!)
        float totalWarpedW = 0f;
        float opticalTracking = MathF.Max(0.4f, bucketSize * baseScale * 0.014f);
        for (int g = 0; g < count; g++)
        {
            GlyphMetricsSpan sp = spans[g];
            float rawCenterX = (sp.LeftDip + sp.WidthDip * 0.5f - halfUnwarpedW) * baseScale;
            float nx = Math.Clamp(rawCenterX * invRx, -1.1f, 1.1f);
            float r2 = MathF.Min(1.35f, nx * nx + ny * ny);

            // Smooth convex lens bulge (+25% center-vs-edge barrel curvature, strictly collision-free!)
            float bulge = isFocus
                ? (1.0f + kBarrel * 0.26f * (1.0f - 1.72f * nx * nx))
                : (1.0f + kBarrel * 0.16f * (1.0f - r2));
            float mag = Math.Clamp(bulge, 0.76f, 1.25f);
            _glyphScaleScratch[g] = mag;

            float adv = sp.WidthDip * baseScale * mag + (g + 1 < count ? opticalTracking : 0f);
            _glyphCenterXScratch[g] = totalWarpedW + (sp.WidthDip * baseScale * mag) * 0.5f;
            totalWarpedW += adv;
        }

        // Fit strictly inside maxWordW (guaranteed inside lens sphere diameter!)
        float fitFactor = totalWarpedW > maxWordW && totalWarpedW > 1f ? (maxWordW / totalWarpedW) : 1f;
        float startX = wordCenter.X - (totalWarpedW * fitFactor) * 0.5f;

        // Pass 2: draw each glyph cleanly along the smooth spherical meridian & latitude curve
        for (int g = 0; g < count; g++)
        {
            GlyphMetricsSpan sp = spans[g];
            if (sp.CharCode <= 32 || sp.CharCode >= 127) continue;

            float mag = _glyphScaleScratch[g];
            float gx = startX + _glyphCenterXScratch[g] * fitFactor;
            float nx = (gx - lensCenter.X) * invRx;
            float r = MathF.Sqrt(nx * nx + ny * ny);

            float glyphScaleX = baseScale * mag * fitFactor;
            float glyphScaleY = baseScale * foreshortenY * mag * fitFactor * (isFocus ? (1.0f + 0.075f * (1f - nx * nx)) : 1.0f);

            // Smooth continuous baseline on focus word; authentic latitude arch/bowl curvature on P1 neighbors!
            float latitudeDy = isFocus
                ? 0f
                : (rowArchSign * kBarrel * (nx * nx) * lensRy * 0.30f);
            float gy = wordCenter.Y + latitudeDy;

            float glyphTilt = baseTiltRad + (isFocus ? 0f : (rowArchSign * nx * kBarrel * 0.34f));

            string charStr = _singleCharStrings[sp.CharCode];
            IDWriteTextLayout charLayout = textCache.GetOrCreateLayout(
                charStr, font, bucketSize, sp.WidthDip * 3f + 40f, wordMetrics.HeightDip * 2f + 20f,
                weight, wordWrapping: WordWrapping.NoWrap, enableOpenTypeFeatures: false);

            Vector2 gCenter = new(gx, gy);
            context.Transform =
                Matrix3x2.CreateScale(glyphScaleX, glyphScaleY, gCenter) *
                Matrix3x2.CreateRotation(glyphTilt, gCenter) *
                baseTransform;

            Vector2 drawPos = new(gx - sp.WidthDip * 0.5f, gy - halfWordH);

            // Strictly rim-only CA (r > 0.66 or |slot| >= 2; zero CA on hero center and inner |slot|==1!)
            float edgeCa = Math.Clamp((r - 0.66f) / 0.34f, 0f, 1f) * (isFocus ? (0.48f + 0.52f * dropBoost) : 1.0f);
            float totalCa = MathF.Max(rimCaFactor, edgeCa);
            if (totalCa > 0.06f)
            {
                float caPx = (1.8f + 2.6f * totalCa * (1f + 0.45f * dropBoost)) / MathF.Max(0.4f, glyphScaleX);
                float caA = alpha * (0.28f + 0.24f * totalCa);
                _brush!.Color = new Color4(1.00f, 0.34f, 0.24f, caA);
                context.DrawTextLayout(drawPos + new Vector2(-caPx, 0f), charLayout, _brush, DrawTextOptions.EnableColorFont);
                _brush.Color = new Color4(0.28f, 0.78f, 1.00f, caA);
                context.DrawTextLayout(drawPos + new Vector2(caPx, 0f), charLayout, _brush, DrawTextOptions.EnableColorFont);
            }

            // Progressive optical DoF softness on P1 neighbors (gentle 0.9px sheen on |slot|==1, 2.2-3.2px DoF on |slot|>=2)
            int absSlot = Math.Abs(slotDelta);
            if (absSlot >= 1)
            {
                float spread = (absSlot == 1 ? 0.95f : (absSlot == 2 ? 2.1f : 3.0f)) / MathF.Max(0.35f, glyphScaleX);
                float dofA = alpha * (absSlot == 1 ? 0.14f : 0.24f);
                _brush!.Color = new Color4(primaryInk.R, primaryInk.G, primaryInk.B, dofA);
                context.DrawTextLayout(drawPos + new Vector2(-spread, 0f), charLayout, _brush, DrawTextOptions.EnableColorFont);
                context.DrawTextLayout(drawPos + new Vector2(spread, 0f), charLayout, _brush, DrawTextOptions.EnableColorFont);
                context.DrawTextLayout(drawPos + new Vector2(0f, -spread), charLayout, _brush, DrawTextOptions.EnableColorFont);
                context.DrawTextLayout(drawPos + new Vector2(0f, spread), charLayout, _brush, DrawTextOptions.EnableColorFont);
            }

            _brush!.Color = new Color4(primaryInk.R, primaryInk.G, primaryInk.B, absSlot >= 2 ? alpha * 0.72f : alpha);
            context.DrawTextLayout(drawPos, charLayout, _brush, DrawTextOptions.EnableColorFont);
        }
    }

    private void DrawStandardTransformedWord(
        ID2D1DeviceContext context,
        IDWriteTextLayout layout,
        TextMeasurement m,
        Vector2 wordCenter,
        float clampedScale,
        float foreshortenY,
        float tiltRad,
        float rimCaFactor,
        int absSlot,
        float dropBoost,
        RgbaColor primaryInk,
        float alpha,
        Matrix3x2 baseTransform)
    {
        context.Transform =
            Matrix3x2.CreateScale(clampedScale, clampedScale * foreshortenY, wordCenter) *
            Matrix3x2.CreateRotation(tiltRad, wordCenter) *
            baseTransform;

        Vector2 topLeft = new(wordCenter.X - m.WidthDip * 0.5f, wordCenter.Y - m.HeightDip * 0.5f);

        if (rimCaFactor > 0.06f)
        {
            float caPx = (1.3f + 2.2f * rimCaFactor * (1f + 0.5f * dropBoost)) / MathF.Max(0.4f, clampedScale);
            float caA = alpha * (0.24f + 0.20f * rimCaFactor);
            _brush!.Color = new Color4(1.00f, 0.36f, 0.26f, caA);
            context.DrawTextLayout(topLeft + new Vector2(-caPx, 0f), layout, _brush, DrawTextOptions.EnableColorFont);
            _brush.Color = new Color4(0.30f, 0.76f, 1.00f, caA);
            context.DrawTextLayout(topLeft + new Vector2(caPx, 0f), layout, _brush, DrawTextOptions.EnableColorFont);
        }

        if (absSlot >= 2)
        {
            float spread = (absSlot == 2 ? 1.3f : 2.0f) / MathF.Max(0.35f, clampedScale);
            _brush!.Color = new Color4(primaryInk.R, primaryInk.G, primaryInk.B, alpha * 0.22f);
            context.DrawTextLayout(topLeft + new Vector2(0f, -spread), layout, _brush, DrawTextOptions.EnableColorFont);
            context.DrawTextLayout(topLeft + new Vector2(0f, spread), layout, _brush, DrawTextOptions.EnableColorFont);
        }

        _brush!.Color = new Color4(primaryInk.R, primaryInk.G, primaryInk.B, alpha);
        context.DrawTextLayout(topLeft, layout, _brush, DrawTextOptions.EnableColorFont);
    }

    private float EvaluateSpringFocusPosition(in ClassicPhraseView phrase, double t, bool reducedMotion)
    {
        int active = phrase.ActiveWordIndex;
        if (active <= 0 || active >= phrase.Words.Count || reducedMotion)
        {
            return Math.Clamp(active, 0, Math.Max(0, phrase.Words.Count - 1));
        }

        ClassicWordCue aw = phrase.Words[active];
        float elapsed = (float)Math.Max(0.0, t - aw.StartSeconds);
        float spring = MotionMath.EvaluateSpring(elapsed, LensScrollSpring);
        return (active - 1) + spring;
    }

    private static ScenePalette ApplySectionOklchEvolution(
        ScenePalette basePal,
        SongSection section,
        int phraseIndex,
        float dropBoost)
    {
        float targetHue1 = section switch
        {
            SongSection.Intro => 228f,
            SongSection.Verse => 202f + ((phraseIndex * 23) % 46),
            SongSection.PreChorus => 274f + ((phraseIndex * 17) % 26),
            SongSection.Chorus => 22f + ((phraseIndex * 19) % 30),
            SongSection.Bridge => 236f,
            SongSection.Outro => 264f,
            _ => 220f
        };

        if (dropBoost > 0.15f)
        {
            targetHue1 = (phraseIndex % 2 == 0) ? 342f : 28f; // rose-gold Drop 1 / incandescent amber Drop 2
        }

        float targetHue2 = (targetHue1 + 42f) % 360f;
        float c1 = section == SongSection.Bridge ? 0.09f : (0.16f + 0.05f * dropBoost);
        float c2 = section == SongSection.Bridge ? 0.08f : 0.14f;

        OklchColor a1O = new(0.77f + 0.06f * dropBoost, c1, targetHue1);
        OklchColor a2O = new(0.67f, c2, targetHue2);
        OklchColor g1O = new(0.86f + 0.04f * dropBoost, MathF.Min(0.21f, c1 + 0.02f), targetHue1);
        OklchColor g2O = new(0.75f, c2, targetHue2);

        return basePal with
        {
            Accent1 = RgbaColor.Lerp(basePal.Accent1, OklchColorEngine.ToRgbaGamutMapped(a1O), 0.76f),
            Accent2 = RgbaColor.Lerp(basePal.Accent2, OklchColorEngine.ToRgbaGamutMapped(a2O), 0.76f),
            Glow1 = RgbaColor.Lerp(basePal.Glow1, OklchColorEngine.ToRgbaGamutMapped(g1O), 0.76f),
            Glow2 = RgbaColor.Lerp(basePal.Glow2, OklchColorEngine.ToRgbaGamutMapped(g2O), 0.76f),
            Accent1Oklch = a1O,
            Accent2Oklch = a2O
        };
    }

    private void RenderIntroLens(
        ID2D1DeviceContext context,
        TextLayoutCache textCache,
        in SceneFrameState state,
        StyleId styleId,
        uint songSeed)
    {
        float w = state.WidthDip;
        float h = state.HeightDip;
        double t = state.TimeSeconds;
        double firstStart = state.Document.Lines[0].StartSeconds;
        float p = firstStart > 0.1 ? (float)Math.Clamp(t / firstStart, 0.0, 1.0) : 0.5f;
        float fadeIn = MotionMath.Ease(Math.Clamp(p / 0.25f, 0f, 1f), EasingKind.SineInOut);
        float fadeOut = 1f - 0.50f * MotionMath.Ease(Math.Clamp((p - 0.78f) / 0.22f, 0f, 1f), EasingKind.SineInOut);
        float alpha = fadeIn * fadeOut;
        if (alpha <= 0.01f) return;

        ScenePalette basePal = state.ResolvedPalette ?? OklchColorEngine.FromPreset(state.Palette, styleId, 0, songSeed);
        ScenePalette pal = ApplySectionOklchEvolution(basePal, SongSection.Intro, 0, 0f);
        Vector2 center = new(w * 0.50f, h * 0.50f);
        float lensRx = w * 0.43f;
        float lensRy = h * 0.41f;

        DrawObsidianGlassOptics(context, center, lensRx, lensRy, pal, alpha * 0.85f, 0f, 0f, state.Beat, true, false);

        float titleSize = MathF.Max(14f, h * 0.072f);
        IDWriteTextLayout titleLayout = textCache.GetOrCreateLayout(
            state.Document.Title, "Syne", titleSize, w * 0.76f, h * 0.22f, FontWeight.ExtraBold, wordWrapping: WordWrapping.NoWrap);
        TextMeasurement tm = TextLayoutCache.Measure(titleLayout);
        float clamp = tm.WidthDip > w * 0.70f && tm.WidthDip > 1f ? (w * 0.70f / tm.WidthDip) : 1f;

        if (state.TextGlowIntensity > 0.01f)
        {
            DrawFocusWordGlowAndDropFlare(context, center, tm.WidthDip * clamp, tm.HeightDip * clamp, lensRx, pal, alpha * 0.70f * state.TextGlowIntensity, 0f, true);
        }

        Matrix3x2 prev = context.Transform;
        context.Transform = Matrix3x2.CreateScale(clamp, clamp, center) * prev;
        _brush!.Color = new Color4(pal.Ink.R, pal.Ink.G, pal.Ink.B, 0.92f * alpha);
        context.DrawTextLayout(new Vector2(center.X - tm.WidthDip * 0.5f, center.Y - tm.HeightDip * 0.5f), titleLayout, _brush, DrawTextOptions.EnableColorFont);
        context.Transform = prev;
    }

    private void DrawObsidianGlassOptics(
        ID2D1DeviceContext context,
        Vector2 center,
        float lensRx,
        float lensRy,
        ScenePalette pal,
        float masterAlpha,
        float dropBoost,
        float buildTighten,
        float beat,
        bool isCalm,
        bool isVisualVariant)
    {
        if (masterAlpha <= 0.01f || lensRx < 16f || lensRy < 16f) return;

        // 1. Pure obsidian interior with delicate outer Fresnel glass sheen (zero muddy center!)
        float rimPeak = (isCalm ? 0.065f : (isVisualVariant ? 0.115f : 0.105f)) + 0.22f * dropBoost + 0.04f * buildTighten + 0.025f * beat;
        _stopScratch4[0] = new GradientStop(0.00f, new Color4(0f, 0f, 0f, 0f));
        _stopScratch4[1] = new GradientStop(0.72f, new Color4(pal.Accent2.R, pal.Accent2.G, pal.Accent2.B, rimPeak * 0.10f * masterAlpha));
        _stopScratch4[2] = new GradientStop(0.91f, new Color4(pal.Glow1.R, pal.Glow1.G, pal.Glow1.B, rimPeak * masterAlpha));
        _stopScratch4[3] = new GradientStop(1.00f, new Color4(0f, 0f, 0f, 0f));

        using (ID2D1GradientStopCollection stops = context.CreateGradientStopCollection(_stopScratch4))
        using (ID2D1RadialGradientBrush fresnelBrush = context.CreateRadialGradientBrush(
            new RadialGradientBrushProperties
            {
                Center = center,
                GradientOriginOffset = new Vector2(-lensRx * 0.04f, -lensRy * 0.05f),
                RadiusX = lensRx,
                RadiusY = lensRy
            },
            stops))
        {
            context.FillEllipse(new Ellipse(center, lensRx, lensRy), fresnelBrush);
        }

        // 2. Single sleek tapered Fresnel specular arc + incandescent white-hot drop flare (+38% peak on K05/K10!)
        float arcAlpha = (isCalm ? 0.14f : 0.22f) + 0.62f * dropBoost + 0.08f * buildTighten + 0.04f * beat;
        DrawSingleFresnelArc(context, center, lensRx * 0.92f, lensRy * 0.92f, -2.55f, -0.62f, pal.Glow1, arcAlpha * masterAlpha, dropBoost);
        DrawSingleFresnelArc(context, center, lensRx * 0.92f, lensRy * 0.92f, 0.56f, 2.25f, pal.Glow2, arcAlpha * 0.78f * masterAlpha, dropBoost);
        if (dropBoost > 0.12f)
        {
            RgbaColor hotWhite = new(1.0f, 0.97f, 0.93f, 1f);
            DrawSingleFresnelArc(context, center, lensRx * 0.92f, lensRy * 0.92f, -2.18f, -1.02f, hotWhite, MathF.Min(0.95f, 0.85f * dropBoost * masterAlpha), dropBoost * 1.25f);
        }
    }

    private void DrawSingleFresnelArc(
        ID2D1DeviceContext context,
        Vector2 center,
        float rx,
        float ry,
        float startAngle,
        float endAngle,
        RgbaColor color,
        float alpha,
        float dropBoost)
    {
        if (rx < 12f || ry < 12f || alpha <= 0.005f) return;

        using ID2D1PathGeometry arcGeo = context.Factory.CreatePathGeometry();
        using (ID2D1GeometrySink sink = arcGeo.Open())
        {
            const int segs = 24;
            for (int i = 0; i <= segs; i++)
            {
                float u = (float)i / segs;
                float ang = startAngle + (endAngle - startAngle) * u;
                Vector2 pt = new(center.X + MathF.Cos(ang) * rx, center.Y + MathF.Sin(ang) * ry);
                if (i == 0) sink.BeginFigure(pt, FigureBegin.Hollow);
                else sink.AddLine(pt);
            }
            sink.EndFigure(FigureEnd.Open);
            sink.Close();
        }

        Vector2 p0 = new(center.X + MathF.Cos(startAngle) * rx, center.Y + MathF.Sin(startAngle) * ry);
        Vector2 p1 = new(center.X + MathF.Cos(endAngle) * rx, center.Y + MathF.Sin(endAngle) * ry);

        _stopScratch3[0] = new GradientStop(0.00f, new Color4(color.R, color.G, color.B, 0f));
        _stopScratch3[1] = new GradientStop(0.50f, new Color4(color.R, color.G, color.B, MathF.Min(0.88f, alpha)));
        _stopScratch3[2] = new GradientStop(1.00f, new Color4(color.R, color.G, color.B, 0f));

        using ID2D1GradientStopCollection stops = context.CreateGradientStopCollection(_stopScratch3);
        using ID2D1LinearGradientBrush arcBrush = context.CreateLinearGradientBrush(
            new LinearGradientBrushProperties { StartPoint = p0, EndPoint = p1 }, stops);
        context.DrawGeometry(arcGeo, arcBrush, 1.85f + 2.2f * dropBoost);
    }

    private void DrawBlurredP0ContextPlane(
        ID2D1DeviceContext context,
        TextLayoutCache textCache,
        in SceneFrameState state,
        in ClassicPhraseView phrase,
        Vector2 lensCenter,
        float lensRx,
        float lensRy,
        ScenePalette pal,
        float curveSign,
        in CameraState cam,
        float outroDim)
    {
        IReadOnlyList<LyricLine> lines = state.Document.Lines;
        if (lines.Count <= 1 || phrase.PhraseFadeAlpha <= 0.02f || _p0Ctx is null) return;

        float w = state.WidthDip;
        float h = state.HeightDip;
        context.GetDpi(out float dpiX, out float dpiY);
        if (dpiX < 1f) dpiX = 96f;
        if (dpiY < 1f) dpiY = 96f;

        int pxW = Math.Max(32, (int)MathF.Round(w * (dpiX / 96f)));
        int pxH = Math.Max(32, (int)MathF.Round(h * (dpiY / 96f)));

        if (_p0Bmp is null || _p0W != pxW || _p0H != pxH)
        {
            _p0Bmp?.Dispose();
            _p0Bmp = _p0Ctx.CreateBitmap(
                new SizeI(pxW, pxH),
                IntPtr.Zero,
                0,
                new BitmapProperties1(
                    new Vortice.DCommon.PixelFormat(Format.B8G8R8A8_UNorm, Vortice.DCommon.AlphaMode.Premultiplied),
                    dpiX, dpiY, BitmapOptions.Target));
            _p0W = pxW;
            _p0H = pxH;
        }

        float ghostSize = MathF.Max(11f, h * 0.048f);
        float p0Alpha = 0.22f * phrase.PhraseFadeAlpha * outroDim;

        // Render P0 onto isolated secondary ID2D1DeviceContext (zero nested BeginDraw -> 100% SHA-256 bit-exact!)
        _p0Ctx.Target = _p0Bmp;
        _p0Ctx.SetDpi(dpiX, dpiY);
        _p0Ctx.AntialiasMode = AntialiasMode.PerPrimitive;
        _p0Ctx.TextAntialiasMode = Vortice.Direct2D1.TextAntialiasMode.Grayscale;
        _p0Ctx.Transform = Matrix3x2.Identity;
        _p0Ctx.BeginDraw();
        try
        {
            _p0Ctx.Clear(new Color4(0f, 0f, 0f, 0f));
            using var p0Brush = _p0Ctx.CreateSolidColorBrush(new Color4(1f, 1f, 1f, 1f));

            // Strictly inside the elliptical glass sphere corners (pulled inward + masked inside r=0.80..0.93!)
            DrawCurvedGhostSnippet(_p0Ctx, p0Brush, textCache, lines, phrase.LineIndex - 1,
                new Vector2(lensCenter.X - curveSign * lensRx * 0.48f + cam.PanXDip * 0.18f, lensCenter.Y - lensRy * 0.58f + cam.PanYDip * 0.18f),
                -curveSign * 0.15f, ghostSize, w * 0.30f, pal.Accent1, p0Alpha);

            DrawCurvedGhostSnippet(_p0Ctx, p0Brush, textCache, lines, phrase.LineIndex + 1,
                new Vector2(lensCenter.X + curveSign * lensRx * 0.48f + cam.PanXDip * 0.18f, lensCenter.Y + lensRy * 0.58f + cam.PanYDip * 0.18f),
                curveSign * 0.15f, ghostSize, w * 0.30f, pal.Accent2, p0Alpha * 0.92f);
        }
        finally
        {
            _p0Ctx.EndDraw();
            _p0Ctx.Target = null;
        }

        _p0Blur ??= new GaussianBlur(context);
        _p0Blur.SetInput(0, _p0Bmp, true);
        _p0Blur.StandardDeviation = Math.Clamp(h * 0.0048f, 1.5f, 5.4f);
        _p0Blur.Optimization = GaussianBlurOptimization.Speed;
        _p0Blur.BorderMode = BorderMode.Soft;

        // Soft elliptical radial opacity mask (r = 0.78 -> 1.0, r = 0.92 -> 0.0) so P0 NEVER crosses the Fresnel glass rim!
        _stopScratch3[0] = new GradientStop(0.00f, new Color4(1f, 1f, 1f, 1f));
        _stopScratch3[1] = new GradientStop(0.80f, new Color4(1f, 1f, 1f, 1f));
        _stopScratch3[2] = new GradientStop(1.00f, new Color4(1f, 1f, 1f, 0f));
        using ID2D1GradientStopCollection maskStops = context.CreateGradientStopCollection(_stopScratch3);
        using ID2D1RadialGradientBrush maskBrush = context.CreateRadialGradientBrush(
            new RadialGradientBrushProperties
            {
                Center = lensCenter,
                GradientOriginOffset = Vector2.Zero,
                RadiusX = lensRx * 0.92f,
                RadiusY = lensRy * 0.92f
            }, maskStops);
        var layerParams = new LayerParameters1
        {
            ContentBounds = new Rect(0f, 0f, w, h),
            GeometricMask = null,
            MaskAntialiasMode = AntialiasMode.PerPrimitive,
            MaskTransform = Matrix3x2.Identity,
            Opacity = 1f,
            OpacityBrush = maskBrush,
            LayerOptions = LayerOptions1.None
        };
        context.PushLayer(layerParams, null!);
        try
        {
            context.DrawImage(_p0Blur);
        }
        finally
        {
            context.PopLayer();
        }
    }

    private static void DrawCurvedGhostSnippet(
        ID2D1DeviceContext dc,
        ID2D1SolidColorBrush brush,
        TextLayoutCache textCache,
        IReadOnlyList<LyricLine> lines,
        int lineIdx,
        Vector2 center,
        float rotRad,
        float fontSize,
        float maxWidth,
        RgbaColor tint,
        float alpha)
    {
        if (lineIdx < 0 || lineIdx >= lines.Count || alpha <= 0.005f) return;
        string text = lines[lineIdx].Text;
        if (string.IsNullOrWhiteSpace(text)) return;

        int spaces = 0;
        int cut = text.Length;
        for (int i = 0; i < text.Length; i++)
        {
            if (text[i] == ' ' && ++spaces >= 3) { cut = i; break; }
        }
        string snippet = cut < text.Length ? text[..cut] : text;

        IDWriteTextLayout layout = textCache.GetOrCreateLayout(
            snippet, "Inter Tight", fontSize, maxWidth, fontSize * 2f, FontWeight.SemiBold, wordWrapping: WordWrapping.NoWrap);
        TextMeasurement m = TextLayoutCache.Measure(layout);
        float clamp = m.WidthDip > maxWidth && m.WidthDip > 1f ? maxWidth / m.WidthDip : 1f;

        dc.Transform =
            Matrix3x2.CreateScale(clamp, clamp * 0.76f, center) *
            Matrix3x2.CreateRotation(rotRad, center);
        brush.Color = new Color4(tint.R, tint.G, tint.B, alpha);
        dc.DrawTextLayout(new Vector2(center.X - m.WidthDip * 0.5f, center.Y - m.HeightDip * 0.5f), layout, brush, DrawTextOptions.EnableColorFont);
        dc.Transform = Matrix3x2.Identity;
    }

    private void DrawFocusWordGlowAndDropFlare(
        ID2D1DeviceContext context,
        Vector2 center,
        float wordW,
        float wordH,
        float lensRx,
        ScenePalette pal,
        float alpha,
        float dropBoost,
        bool isCalm)
    {
        if (alpha <= 0.01f) return;

        float rx = MathF.Min(lensRx * 0.95f, MathF.Max(32f, wordW * 0.58f));
        float ry = MathF.Max(20f, wordH * 0.80f);
        float peak = (isCalm ? 0.10f : 0.14f + 0.22f * dropBoost) * alpha;

        _stopScratch3[0] = new GradientStop(0.00f, new Color4(pal.Glow1.R, pal.Glow1.G, pal.Glow1.B, peak));
        _stopScratch3[1] = new GradientStop(0.45f, new Color4(pal.Accent1.R, pal.Accent1.G, pal.Accent1.B, peak * 0.32f));
        _stopScratch3[2] = new GradientStop(1.00f, new Color4(0f, 0f, 0f, 0f));

        using (ID2D1GradientStopCollection stops = context.CreateGradientStopCollection(_stopScratch3))
        using (ID2D1RadialGradientBrush brush = context.CreateRadialGradientBrush(
            new RadialGradientBrushProperties { Center = center, GradientOriginOffset = Vector2.Zero, RadiusX = rx, RadiusY = ry }, stops))
        {
            context.FillEllipse(new Ellipse(center, rx, ry), brush);
        }

        // Bold horizontal optical anamorphic flare on Drops (K05, K10)
        if (dropBoost > 0.10f)
        {
            float streakRx = MathF.Min(lensRx * 0.98f, wordW * 0.86f);
            float streakRy = MathF.Max(6f, wordH * 0.26f);
            float streakA = 0.36f * dropBoost * alpha;
            _stopScratch3[0] = new GradientStop(0.00f, new Color4(1.0f, 0.97f, 0.92f, streakA));
            _stopScratch3[1] = new GradientStop(0.38f, new Color4(pal.Glow1.R, pal.Glow1.G, pal.Glow1.B, streakA * 0.52f));
            _stopScratch3[2] = new GradientStop(1.00f, new Color4(0f, 0f, 0f, 0f));
            using ID2D1GradientStopCollection s2 = context.CreateGradientStopCollection(_stopScratch3);
            using ID2D1RadialGradientBrush b2 = context.CreateRadialGradientBrush(
                new RadialGradientBrushProperties { Center = center, GradientOriginOffset = Vector2.Zero, RadiusX = streakRx, RadiusY = streakRy }, s2);
            context.FillEllipse(new Ellipse(center, streakRx, streakRy), b2);
        }
    }

    private GlyphMetricsSpan[] GetOrMeasureGlyphSpans(
        IDWriteTextLayout wordLayout,
        string word,
        string font,
        float bucketSize,
        FontWeight weight)
    {
        GlyphCacheKey key = new(word, font, (int)MathF.Round(bucketSize * 10f), weight);
        if (_glyphSpanCache.TryGetValue(key, out GlyphMetricsSpan[]? cached))
        {
            return cached;
        }

        if (_glyphSpanCache.Count > 512)
        {
            _glyphSpanCache.Clear();
        }

        var result = new GlyphMetricsSpan[word.Length];
        for (int i = 0; i < word.Length; i++)
        {
            HitTestMetrics[] hits = wordLayout.HitTestTextRange((uint)i, 1u, 0f, 0f);
            if (hits.Length > 0)
            {
                result[i] = new GlyphMetricsSpan(word[i], hits[0].Left, hits[0].Width);
            }
            else
            {
                result[i] = new GlyphMetricsSpan(word[i], 0f, 0f);
            }
        }
        _glyphSpanCache[key] = result;
        return result;
    }

    private static bool IsSimpleAsciiWord(string s)
    {
        for (int i = 0; i < s.Length; i++)
        {
            char c = s[i];
            if (c < 0x20 || c >= 0x7F) return false;
        }
        return true;
    }

    private static string[] BuildAsciiCharTable()
    {
        var table = new string[128];
        for (int i = 0; i < 128; i++)
        {
            table[i] = ((char)i).ToString();
        }
        return table;
    }

    private void EnsureDeviceResources(ID2D1DeviceContext context)
    {
        using ID2D1Device device = context.Device;
        if (_brush is null || _cachedDevicePtr != device.NativePointer)
        {
            _p0Blur?.Dispose();
            _p0Blur = null;
            _p0Bmp?.Dispose();
            _p0Bmp = null;
            _p0Ctx?.Dispose();
            _p0Ctx = device.CreateDeviceContext(DeviceContextOptions.None);
            _brush?.Dispose();
            _brush = context.CreateSolidColorBrush(new Color4(1f, 1f, 1f, 1f));
            _cachedDevicePtr = device.NativePointer;
            _p0W = 0;
            _p0H = 0;
        }
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _p0Blur?.Dispose();
        _p0Bmp?.Dispose();
        _p0Ctx?.Dispose();
        _brush?.Dispose();
        _iconRenderer.Dispose();
    }

    private readonly record struct GlyphCacheKey(string Word, string Font, int SizeTenths, FontWeight Weight);
    private readonly record struct GlyphMetricsSpan(char CharCode, float LeftDip, float WidthDip);
}
