using System.Numerics;
using Afterlight.Core;
using Afterlight.Core.Color;
using Afterlight.Core.Motion;
using Afterlight.Core.Typography;
using Afterlight.Rendering.Text;
using Vortice.Direct2D1;
using Vortice.Direct2D1.Effects;
using Vortice.DirectWrite;
using Vortice.DXGI;
using Vortice.Mathematics;

namespace Afterlight.Rendering.Scenes.Classic;

/// <summary>
/// S7 Branches scene renderer (<see cref="StyleId.Branches"/>, Bible S7 — Iteration 2):
/// A mystical fantasy-film forest where smooth continuous tapered branches (trunk 3% -> twig 0.15% height)
/// write the lyrics across 3 true depth planes (P0 fog-hazed background trees, P1/P2 main tree with
/// organic 5-petal spring-blooming blossoms and Fraunces Italic 600 + Inter Tight 400 tiered typography,
/// P3 blurred foreground overhanging branches), supporting 6 selectable procedural themes + Auto mode
/// and deterministic zero-allocation directional theme particles with drop wind gusts and bloom bursts.
/// </summary>
public sealed class BranchesSceneRenderer : ISceneRenderer, IDisposable
{
    internal const string HeroFontFamily = "Fraunces";
    internal const string SupportingFontFamily = "Inter Tight";

    private const int ParticlePoolCount = 140;
    private const int RibbonSamples = 12;
    private static readonly SpringPreset BlossomSpring = new(380f, 17f);

    private readonly float[] _pX = new float[ParticlePoolCount];
    private readonly float[] _pY = new float[ParticlePoolCount];
    private readonly float[] _pVx = new float[ParticlePoolCount];
    private readonly float[] _pVy = new float[ParticlePoolCount];
    private readonly float[] _pSize = new float[ParticlePoolCount];
    private readonly float[] _pDepth = new float[ParticlePoolCount];
    private readonly float[] _pPhase = new float[ParticlePoolCount];
    private readonly float[] _pSpin = new float[ParticlePoolCount];
    private readonly float[] _pColorMix = new float[ParticlePoolCount];
    private uint _seededParticlesFor = uint.MaxValue;

    private readonly Vector2[] _leftEdgeScratch = new Vector2[RibbonSamples + 1];
    private readonly Vector2[] _rightEdgeScratch = new Vector2[RibbonSamples + 1];
    private readonly GradientStop[] _stopScratch3 = new GradientStop[3];
    private readonly List<Rect> _occupiedLabelsScratch = new(24);
    private readonly List<(Vector2 Center, float Radius)> _blossomCirclesScratch = new(32);

    private ID2D1SolidColorBrush? _brush;
    private ID2D1StrokeStyle? _roundStroke;
    private ID2D1DeviceContext? _p0Ctx;
    private ID2D1Bitmap1? _p0Bmp;
    private GaussianBlur? _p0Blur;
    private ID2D1DeviceContext? _p3Ctx;
    private ID2D1Bitmap1? _p3Bmp;
    private GaussianBlur? _p3Blur;
    private IntPtr _cachedDevicePtr;
    private int _blurW;
    private int _blurH;
    private string? _resolvedHeroFamily;

    private TreeCacheKey _cachedKey;
    private BranchesTreePlan? _cachedPlan;
    private bool _disposed;

    public StyleId StyleId => StyleId.Branches;
    public string DisplayName => "Branches";
    public string FamilyName => "Classic";
    public string Description => "A mystical forest of recursive tapering branches, 6 selectable botanical themes, spring-blooming blossoms, and atmospheric depth.";
    public bool PreservesCuratedPalette => false;
    public LookProfile? DefaultLookProfile => LookProfile.ForStyle(StyleId.Branches);

    /// <summary>Selectable botanical theme; Auto picks deterministically from song seed.</summary>
    public BranchesTheme Theme { get; set; } = BranchesTheme.Auto;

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
        string heroFamily = ResolveHeroFontFamily(textCache);

        float w = state.WidthDip;
        float h = state.HeightDip;
        double t = state.TimeSeconds;
        uint songSeed = SeedHelper.ComputeSongSeed(state.Document.TrackId, state.DeterministicSeed);

        BranchesTheme concreteTheme = BranchesThemeSpec.ResolveConcreteTheme(Theme, songSeed, state.Section);
        BranchesThemeSpec spec = BranchesThemeSpec.GetSpec(concreteTheme);

        ScenePalette basePal = state.ResolvedPalette ?? OklchColorEngine.FromPreset(state.Palette, StyleId.Branches, 0, songSeed);
        float drop = state.DropIntensity;
        bool isBreakdown = state.Section == SongSection.Bridge;
        bool isOutro = state.Section == SongSection.Outro;
        bool isIntro = state.Section == SongSection.Intro;

        if (!ClassicSceneTimingHelper.TryResolveActivePhrase(in state, out ClassicPhraseView phrase))
        {
            if (state.Document.Precision == TimingPrecision.WordVerified &&
                state.Document.Lines.Count > 0 &&
                t >= 0.0 &&
                t < state.Document.Lines[0].StartSeconds)
            {
                RenderIntroForest(context, textCache, heroFamily, in state, spec, songSeed);
            }
            return;
        }

        CameraState cam = CameraRig.Evaluate(songSeed, phrase.LineIndex, in state);
        BranchesTreePlan plan = GetOrBuildPlan(in phrase, songSeed, w, h, state.Section);

        float outroDim = isOutro ? (0.78f - 0.14f * MotionMath.Ease(state.SectionProgress, EasingKind.SineInOut)) : 1.0f;
        float masterAlpha = Math.Clamp(phrase.PhraseFadeAlpha * cam.BrightnessScale * outroDim, 0f, 1f);
        if (masterAlpha <= 0.01f) return;

        // Wind sway: calm stillness on K09 breakdown, 2x gust on K05/K10 drops
        float swayAmp = state.ReducedMotion
            ? 0f
            : (isBreakdown ? 0.14f : isOutro ? 0.35f : 1.0f) * (1.0f + drop * 1.15f);
        float gustOffset = state.ReducedMotion ? 0f : drop * w * 0.020f * MathF.Sin((float)(t * 4.6));

        // 1. Subtle atmospheric forest mist & canopy glow over pure obsidian void
        DrawAtmosphericMist(context, w, h, spec, basePal, drop, isBreakdown, isOutro, masterAlpha, t);

        // 2. P0: Fog-hazed background silhouette trees via isolated hardware GaussianBlur (100% deterministic)
        DrawBlurredBranchPlane(
            context,
            plan.BackgroundTrees,
            w,
            h,
            blurStdDev: Math.Clamp(h * 0.0055f, 3.5f, 7.5f),
            strokeColor: RgbaColor.Lerp(spec.BarkLight, spec.MistColor, 0.50f),
            rimColor: spec.BarkRim,
            alpha: (isBreakdown ? 0.44f : 0.52f) * masterAlpha,
            rimAlpha: 0.22f * masterAlpha,
            swayAmp: swayAmp * 0.30f,
            gustOffset: gustOffset * 0.25f,
            t: t,
            isForegroundPlane: false);

        // Theme atmospheric signature behind main tree (Rainforest light shafts or Moonlit Silver moon halo)
        DrawThemeAtmosphereSignature(context, w, h, spec, drop, isBreakdown, masterAlpha, t);

        // Background depth layer of directional theme particles
        DrawThemeParticles(context, songSeed, t, w, h, spec, drop, isBreakdown, isOutro, isIntro, masterAlpha, foregroundLayer: false);

        // 3. P1/P2: Smooth continuous tapered hero tree + glowing rim + decorative canopy twigs
        int activeIdx = phrase.ActiveWordIndex;
        DrawMainTree(context, in phrase, plan, spec, activeIdx, t, w, h, swayAmp, gustOffset, drop, isBreakdown, state.ReducedMotion, masterAlpha);

        // 4. Organic 5-petal spring-blooming blossoms / leaves at word nodes (offset cleanly from glyph anchor!)
        DrawNodeBlossoms(context, in phrase, plan, spec, activeIdx, t, w, h, swayAmp, gustOffset, drop, isBreakdown, state.ReducedMotion, masterAlpha);

        // 5. Tiered Fraunces Italic 600 + Inter Tight 400 collision-free word labels
        DrawWordLabels(context, textCache, heroFamily, in state, in phrase, plan, spec, activeIdx, t, w, h, swayAmp, gustOffset, drop, isBreakdown, isOutro, masterAlpha);

        // 6. Foreground directional theme particles (petals/spores/ember sparks surging on drop, settling on outro)
        DrawThemeParticles(context, songSeed, t, w, h, spec, drop, isBreakdown, isOutro, isIntro, masterAlpha, foregroundLayer: true);

        // 7. P3: Blurred foreground overhanging framing branches (alpha 0.50, blur 10px)
        DrawBlurredBranchPlane(
            context,
            plan.ForegroundBranches,
            w,
            h,
            blurStdDev: Math.Clamp(h * 0.0092f, 6.5f, 11f),
            strokeColor: RgbaColor.Lerp(spec.BarkDark, spec.BarkLight, 0.35f),
            rimColor: spec.BarkRim,
            alpha: (isBreakdown ? 0.40f : 0.54f) * masterAlpha,
            rimAlpha: 0.28f * masterAlpha,
            swayAmp: swayAmp * 1.15f,
            gustOffset: gustOffset * 1.2f,
            t: t,
            isForegroundPlane: true);
    }

    private string ResolveHeroFontFamily(TextLayoutCache textCache)
    {
        if (_resolvedHeroFamily is not null) return _resolvedHeroFamily;

        IReadOnlyList<string> loaded = textCache.BundledFonts.LoadedFamilies;
        for (int i = 0; i < loaded.Count; i++)
        {
            if (loaded[i].StartsWith("Fraunces", StringComparison.OrdinalIgnoreCase))
            {
                _resolvedHeroFamily = loaded[i];
                return _resolvedHeroFamily;
            }
        }

        // Clean fallback to bundled Playfair Display Italic if Fraunces is absent
        _resolvedHeroFamily = "Playfair Display";
        return _resolvedHeroFamily;
    }

    private void RenderIntroForest(
        ID2D1DeviceContext context,
        TextLayoutCache textCache,
        string heroFamily,
        in SceneFrameState state,
        BranchesThemeSpec spec,
        uint songSeed)
    {
        float w = state.WidthDip;
        float h = state.HeightDip;
        double t = state.TimeSeconds;
        float introProgress = Math.Clamp((float)(t / Math.Max(0.5, state.Document.Lines[0].StartSeconds)), 0f, 1f);
        float alpha = MotionMath.Ease(Math.Clamp(introProgress * 1.6f, 0f, 1f), EasingKind.SineInOut);

        ScenePalette basePal = state.ResolvedPalette ?? OklchColorEngine.FromPreset(state.Palette, StyleId.Branches, 0, songSeed);
        DrawAtmosphericMist(context, w, h, spec, basePal, 0f, false, false, alpha * 0.80f, t);

        // Graceful sprouting sapling with side twig
        float grow = MotionMath.Ease(Math.Clamp(introProgress * 1.25f, 0f, 1f), EasingKind.ExpoOut);
        Vector2 p0 = new(w * 0.50f, h * 1.02f);
        Vector2 p1 = new(w * 0.46f, h * 0.78f);
        Vector2 p2 = new(w * 0.52f, h * 0.55f);
        DrawSmoothTaperedBranch(context, p0, p1, p2, h * 0.018f, h * 0.0022f, grow, spec.BarkDark, spec.BarkLight, spec.BarkRim, alpha * 0.92f, 0.55f);

        if (grow > 0.50f)
        {
            Vector2 tip = BranchesTreePlanner.EvalQuad(p0, p1, p2, grow);
            float budT = Math.Clamp((grow - 0.50f) / 0.50f, 0f, 1f);
            DrawOrganicBlossom(context, tip, h * 0.015f * budT, spec, 0.4f, alpha * 0.92f, isActive: true, drop: 0f);
        }

        DrawThemeParticles(context, songSeed, t, w, h, spec, 0f, false, false, true, alpha * 0.65f, foregroundLayer: true);

        string title = string.IsNullOrWhiteSpace(state.Document.Title) ? "Afterlight" : state.Document.Title;
        float titleSize = Math.Clamp(h * 0.082f, 36f, 96f);
        (IDWriteTextLayout layout, TextMeasurement m) = MeasureClampedSingleLine(
            textCache, title, heroFamily, titleSize, w * 0.68f, FontWeight.SemiBold, FontStyle.Italic);

        Vector2 pos = new((w - m.WidthDip) * 0.5f, h * 0.37f - m.HeightDip * 0.5f);
        _brush!.Color = spec.TextPrimary.ToColor4(0.88f * alpha);
        context.DrawTextLayout(pos, layout, _brush, DrawTextOptions.None);
    }

    private void DrawAtmosphericMist(
        ID2D1DeviceContext context,
        float w,
        float h,
        BranchesThemeSpec spec,
        ScenePalette basePal,
        float drop,
        bool isBreakdown,
        bool isOutro,
        float alpha,
        double t)
    {
        float mistAlpha = (isBreakdown ? 0.22f : isOutro ? 0.16f : 0.26f) + drop * 0.18f;
        RgbaColor mistTint = RgbaColor.Lerp(spec.MistColor, basePal.Accent1, 0.14f);
        Vector2 center = new(w * (0.50f + 0.03f * MathF.Sin((float)(t * 0.22))), h * 0.54f);

        _stopScratch3[0] = new GradientStop(0.0f, mistTint.ToColor4(mistAlpha * alpha));
        _stopScratch3[1] = new GradientStop(0.55f, spec.BackdropTint.ToColor4(mistAlpha * 0.50f * alpha));
        _stopScratch3[2] = new GradientStop(1.0f, new Color4(0f, 0f, 0f, 0f));

        using ID2D1GradientStopCollection stops = context.CreateGradientStopCollection(_stopScratch3);
        using ID2D1RadialGradientBrush grad = context.CreateRadialGradientBrush(
            new RadialGradientBrushProperties { Center = center, RadiusX = w * 0.62f, RadiusY = h * 0.58f }, stops);
        context.FillRectangle(new Rect(0, 0, w, h), grad);

        if (drop > 0.04f)
        {
            _stopScratch3[0] = new GradientStop(0.0f, spec.BlossomPrimary.ToColor4(0.28f * drop * alpha));
            _stopScratch3[1] = new GradientStop(0.45f, spec.BlossomSecondary.ToColor4(0.12f * drop * alpha));
            _stopScratch3[2] = new GradientStop(1.0f, new Color4(0f, 0f, 0f, 0f));

            using ID2D1GradientStopCollection dStops = context.CreateGradientStopCollection(_stopScratch3);
            using ID2D1RadialGradientBrush dGrad = context.CreateRadialGradientBrush(
                new RadialGradientBrushProperties
                {
                    Center = new Vector2(w * 0.50f, h * 0.45f),
                    RadiusX = w * (0.38f + drop * 0.20f),
                    RadiusY = h * (0.40f + drop * 0.18f)
                },
                dStops);
            context.FillRectangle(new Rect(0, 0, w, h), dGrad);
        }
    }

    private void DrawThemeAtmosphereSignature(
        ID2D1DeviceContext context,
        float w,
        float h,
        BranchesThemeSpec spec,
        float drop,
        bool isBreakdown,
        float alpha,
        double t)
    {
        if (spec.Theme == BranchesTheme.MoonlitSilver)
        {
            Vector2 moonPos = new(w * 0.74f, h * 0.24f);
            float moonR = MathF.Min(w, h) * (isBreakdown ? 0.20f : 0.16f);
            _stopScratch3[0] = new GradientStop(0.0f, spec.BlossomCore.ToColor4(0.26f * alpha));
            _stopScratch3[1] = new GradientStop(0.45f, spec.BlossomSecondary.ToColor4(0.11f * alpha));
            _stopScratch3[2] = new GradientStop(1.0f, new Color4(0f, 0f, 0f, 0f));
            using ID2D1GradientStopCollection stops = context.CreateGradientStopCollection(_stopScratch3);
            using ID2D1RadialGradientBrush halo = context.CreateRadialGradientBrush(
                new RadialGradientBrushProperties { Center = moonPos, RadiusX = moonR, RadiusY = moonR }, stops);
            context.FillEllipse(new Ellipse(moonPos, moonR, moonR), halo);
        }
        else if (spec.Theme == BranchesTheme.WhiteRainforest)
        {
            Matrix3x2 prev = context.Transform;
            for (int i = 0; i < 3; i++)
            {
                float sx = w * (0.24f + i * 0.26f) + MathF.Sin((float)(t * 0.25 + i)) * w * 0.02f;
                float shaftW = w * (0.06f + i * 0.015f);
                context.Transform = Matrix3x2.CreateSkew(-0.28f, 0f, new Vector2(sx, 0f)) * prev;
                _brush!.Color = spec.BlossomSecondary.ToColor4((0.036f + drop * 0.030f) * alpha);
                context.FillRectangle(new Rect(sx, -h * 0.1f, shaftW, h * 1.2f), _brush);
            }
            context.Transform = prev;
        }
    }

    private void DrawMainTree(
        ID2D1DeviceContext context,
        in ClassicPhraseView phrase,
        BranchesTreePlan plan,
        BranchesThemeSpec spec,
        int activeIdx,
        double t,
        float w,
        float h,
        float swayAmp,
        float gustOffset,
        float drop,
        bool isBreakdown,
        bool reducedMotion,
        float masterAlpha)
    {
        // Decorative canopy twigs first (always grow smoothly to 1.0 on root crown so canopy is lush and seamless!)
        for (int i = 0; i < plan.DecorativeTwigs.Count; i++)
        {
            TaperedBranchSegment seg = plan.DecorativeTwigs[i];
            if (seg.WordIndex > activeIdx || seg.WordIndex >= phrase.Words.Count) continue;

            ClassicWordCue cue = phrase.Words[seg.WordIndex];
            float rawEntry = ClassicSceneTimingHelper.ComputeWordEntryProgress(in cue, t, 0.24f, reducedMotion);
            float twigGrow = seg.WordIndex == 0 ? 1.0f : (seg.WordIndex == activeIdx ? Math.Max(0.85f, rawEntry) : 1.0f);

            int age = activeIdx - seg.WordIndex;
            float segAlpha = (age == 0 ? 0.90f : Math.Max(0.54f, 0.80f - age * 0.045f)) * masterAlpha;
            ApplySway(seg, t, w, h, swayAmp, gustOffset, out Vector2 p0, out Vector2 p1, out Vector2 p2);
            DrawSmoothTaperedBranch(
                context, p0, p1, p2,
                seg.StartWidthDip, seg.EndWidthDip,
                twigGrow,
                spec.BarkDark, spec.BarkLight, spec.BarkRim,
                segAlpha,
                rimStrength: (age == 0 ? 0.62f : 0.38f) + drop * 0.28f);
        }

        // Primary trunk & bough segments — ALWAYS 1.0 on DepthLevel == 0 so there are ZERO black gaps at trunk joints!
        for (int i = 0; i < plan.MainSegments.Count; i++)
        {
            TaperedBranchSegment seg = plan.MainSegments[i];
            if (seg.WordIndex > activeIdx || seg.WordIndex >= phrase.Words.Count) continue;

            ClassicWordCue cue = phrase.Words[seg.WordIndex];
            float entry = ClassicSceneTimingHelper.ComputeWordEntryProgress(in cue, t, seg.DepthLevel == 0 ? 0.16f : 0.22f, reducedMotion);
            if (seg.DepthLevel == 0)
            {
                entry = 1.0f; // 100% seamless continuous trunk with ZERO joint gaps!
            }
            else if (seg.WordIndex == activeIdx)
            {
                entry = Math.Max(0.92f, entry);
            }
            if (entry <= 0.02f) continue;

            int age = activeIdx - seg.WordIndex;
            bool isActive = age == 0;
            float segAlpha = (isActive ? 0.98f : Math.Max(0.62f, 0.86f - age * 0.04f)) * masterAlpha;

            ApplySway(seg, t, w, h, swayAmp, gustOffset, out Vector2 p0, out Vector2 p1, out Vector2 p2);
            DrawSmoothTaperedBranch(
                context, p0, p1, p2,
                seg.StartWidthDip, seg.EndWidthDip,
                entry,
                spec.BarkDark, spec.BarkLight, spec.BarkRim,
                segAlpha,
                rimStrength: (isActive ? 0.82f : 0.44f) + drop * 0.30f);

            // Bioluminescent / drop energy pulse traveling smoothly along active branches
            if ((spec.Theme == BranchesTheme.MagicalGlowy || spec.Theme == BranchesTheme.OnFire || drop > 0.12f) && entry > 0.35f)
            {
                float pulseT = (float)((t * (1.25 + drop * 1.4) + seg.PhaseSeed * 0.25) % 1.0);
                if (pulseT <= entry)
                {
                    Vector2 pulsePos = BranchesTreePlanner.EvalQuad(p0, p1, p2, pulseT);
                    float pr = Math.Max(3.5f, seg.StartWidthDip * 0.72f);
                    DrawSoftGlowDot(context, pulsePos, pr * 2.4f, spec.BlossomCore, spec.BlossomPrimary, (0.50f + drop * 0.38f) * segAlpha);
                }
            }
        }
    }

    private void DrawNodeBlossoms(
        ID2D1DeviceContext context,
        in ClassicPhraseView phrase,
        BranchesTreePlan plan,
        BranchesThemeSpec spec,
        int activeIdx,
        double t,
        float w,
        float h,
        float swayAmp,
        float gustOffset,
        float drop,
        bool isBreakdown,
        bool reducedMotion,
        float masterAlpha)
    {
        _blossomCirclesScratch.Clear();
        float baseR = Math.Clamp(h * 0.014f, 8.5f, 18f);

        for (int i = 0; i <= activeIdx && i < plan.WordAnchors.Count; i++)
        {
            BranchWordAnchor anchor = plan.WordAnchors[i];
            ClassicWordCue cue = phrase.Words[i];
            bool isActive = i == activeIdx;
            int age = activeIdx - i;

            float elapsed = (float)Math.Max(0.06, t - cue.StartSeconds);
            float springScale = reducedMotion
                ? Math.Clamp(elapsed / 0.16f, 0f, 1f)
                : Math.Clamp(MotionMath.EvaluateSpring(elapsed, BlossomSpring), 0.35f, 1.32f);

            Vector2 pos = ApplyPointSway(anchor.Position, anchor.SwayWeight, anchor.PhaseSeed, t, w, h, swayAmp, gustOffset);
            float r = baseR * anchor.BlossomScale * springScale * (isActive ? 1.18f : 0.86f) * (1f + drop * 0.24f);
            float bAlpha = (isActive ? 0.96f : Math.Max(0.52f, 0.78f - age * 0.05f)) * masterAlpha;

            // On K05/K10 drops or K09 breakdown, bloom a lush ring of 5-7 organic blossoms across the outer canopy boughs while keeping the central hero text pocket crystal clear!
            if ((drop > 0.20f && activeIdx == 0) || isBreakdown)
            {
                Vector2[] crownBlooms = isBreakdown
                    ? [
                        new(w * 0.26f, h * 0.34f),
                        new(w * 0.74f, h * 0.30f),
                        new(w * 0.36f, h * 0.20f),
                        new(w * 0.64f, h * 0.22f)
                      ]
                    : [
                        new(w * 0.22f, h * 0.34f),
                        new(w * 0.78f, h * 0.32f),
                        new(w * 0.34f, h * 0.20f),
                        new(w * 0.66f, h * 0.19f),
                        new(w * 0.50f, h * 0.16f),
                        new(w * 0.28f, h * 0.66f),
                        new(w * 0.72f, h * 0.64f)
                      ];

                for (int cb = 0; cb < crownBlooms.Length; cb++)
                {
                    Vector2 bp = ApplyPointSway(crownBlooms[cb], 0.5f, 0f, t, w, h, swayAmp, gustOffset);
                    float br = r * (cb < 2 ? 1.05f : 0.78f);
                    DrawOrganicBlossom(context, bp, br, spec, anchor.PhaseSeed + cb * 0.9f, bAlpha * 0.92f, cb < 2 && isActive, drop);
                    _blossomCirclesScratch.Add((bp, br));
                }
                continue;
            }

            DrawOrganicBlossom(context, pos, r, spec, anchor.PhaseSeed, bAlpha, isActive, drop);
            _blossomCirclesScratch.Add((pos, r));

            if (anchor.Tier >= TypeTier.T3_Large)
            {
                Vector2 budOffset = new(-anchor.Side * r * 1.30f, r * 0.78f);
                DrawOrganicBlossom(context, pos + budOffset, r * 0.54f, spec, anchor.PhaseSeed + 1.4f, bAlpha * 0.80f, false, drop);
                _blossomCirclesScratch.Add((pos + budOffset, r * 0.54f));
            }
        }
    }

    private void DrawWordLabels(
        ID2D1DeviceContext context,
        TextLayoutCache textCache,
        string heroFamily,
        in SceneFrameState state,
        in ClassicPhraseView phrase,
        BranchesTreePlan plan,
        BranchesThemeSpec spec,
        int activeIdx,
        double t,
        float w,
        float h,
        float swayAmp,
        float gustOffset,
        float drop,
        bool isBreakdown,
        bool isOutro,
        float masterAlpha)
    {
        _occupiedLabelsScratch.Clear();
        float textScale = Math.Clamp(state.TextSizeScale, 0.65f, 1.75f);
        float safeMarginX = w * 0.070f;
        float safeMarginY = h * 0.085f;
        bool isDropHeroSolo = (drop > 0.20f && activeIdx == 0) || phrase.Words.Count <= 2;

        // Place active word FIRST so it always wins its prime optical spot with zero collision displacement
        for (int pass = 0; pass < 2; pass++)
        {
            for (int i = activeIdx; i >= 0; i--)
            {
                if (i >= plan.WordAnchors.Count) continue;
                bool isActive = i == activeIdx;
                if ((pass == 0 && !isActive) || (pass == 1 && isActive)) continue;

                BranchWordAnchor anchor = plan.WordAnchors[i];
                ClassicWordCue cue = phrase.Words[i];
                int age = activeIdx - i;

                float entry = ClassicSceneTimingHelper.ComputeWordEntryProgress(in cue, t, 0.18f, state.ReducedMotion);
                if (isActive) entry = Math.Max(0.92f, entry); // Keeps K11 "Afterlight" razor-bright at cue start!
                if (entry <= 0.02f) continue;

                // Enforced 3-4x typographic hierarchy: Fraunces Italic 600 (T2-T4) vs Inter Tight 400 (T0/T1)
                float tierFrac = anchor.Tier switch
                {
                    TypeTier.T4_Hero => isBreakdown ? 0.135f : (0.145f + drop * 0.036f),
                    TypeTier.T3_Large => 0.088f + drop * 0.015f,
                    TypeTier.T2_Medium => 0.056f,
                    _ => 0.034f
                };
                if (isActive && isDropHeroSolo)
                {
                    tierFrac = Math.Max(tierFrac, 0.155f + drop * 0.030f);
                }
                else if (isActive && anchor.Tier < TypeTier.T3_Large)
                {
                    tierFrac = Math.Max(tierFrac, 0.074f + drop * 0.018f);
                }

                float fontSize = Math.Clamp(h * tierFrac * textScale, 18f, h * 0.195f);
                bool useHeroFont = anchor.Tier >= TypeTier.T2_Medium || isActive || isBreakdown;
                string family = useHeroFont ? heroFamily : SupportingFontFamily;
                FontWeight weight = useHeroFont ? FontWeight.SemiBold : FontWeight.Normal;
                FontStyle fontStyle = useHeroFont ? FontStyle.Italic : FontStyle.Normal;

                float maxW = isActive ? w * 0.62f : w * 0.36f;
                (IDWriteTextLayout layout, TextMeasurement m) = MeasureClampedSingleLine(
                    textCache, cue.Text, family, fontSize, maxW, weight, fontStyle);

                Vector2 tip = ApplyPointSway(anchor.Position, anchor.SwayWeight, anchor.PhaseSeed, t, w, h, swayAmp, gustOffset);
                // Tether cleanly beside twig tip (blossomRadius + 14px) without flinging words into far corners
                float blossomPad = Math.Clamp(h * 0.022f, 16f, 28f);
                float lx = anchor.Side > 0f ? (tip.X + blossomPad) : (tip.X - blossomPad - m.WidthDip);
                float ly = tip.Y - m.HeightDip * 0.54f;

                if (isBreakdown || (isActive && isDropHeroSolo))
                {
                    lx = w * 0.50f - m.WidthDip * 0.5f;
                    ly = h * (isBreakdown ? 0.44f : 0.48f) - m.HeightDip * 0.5f;
                }

                lx = Math.Clamp(lx, safeMarginX, Math.Max(safeMarginX, w - safeMarginX - m.WidthDip));
                ly = Math.Clamp(ly, safeMarginY, Math.Max(safeMarginY, h - safeMarginY - m.HeightDip));

                // Greedy 2D spiral collision resolver (minGap >= 14px) against BOTH placed labels AND blossoms!
                Rect rect = new(lx - 7f, ly - 5f, m.WidthDip + 14f, m.HeightDip + 10f);
                (float Dx, float Dy)[] offsets =
                [
                    (0f, 0f),
                    (0f, -1f), (0f, 1f),
                    (anchor.Side * 0.6f, -0.7f), (anchor.Side * 0.6f, 0.7f),
                    (0f, -1.9f), (0f, 1.9f),
                    (-anchor.Side * 0.8f, -1.2f), (-anchor.Side * 0.8f, 1.2f),
                    (anchor.Side * 1.2f, 0f), (-anchor.Side * 1.2f, 0f),
                    (0f, -2.8f), (0f, 2.8f),
                    (anchor.Side * 1.4f, -1.6f), (anchor.Side * 1.4f, 1.6f),
                    (-anchor.Side * 1.4f, -1.6f), (-anchor.Side * 1.4f, 1.6f)
                ];

                Rect bestRect = rect;
                for (int attempt = 0; attempt < offsets.Length; attempt++)
                {
                    float candX = Math.Clamp(lx + offsets[attempt].Dx * (m.WidthDip * 0.55f + 24f), safeMarginX, Math.Max(safeMarginX, w - safeMarginX - m.WidthDip));
                    float candY = Math.Clamp(ly + offsets[attempt].Dy * (m.HeightDip * 0.85f + 12f), safeMarginY, Math.Max(safeMarginY, h - safeMarginY - m.HeightDip));
                    Rect cand = new(candX - 7f, candY - 5f, m.WidthDip + 14f, m.HeightDip + 10f);

                    bool hit = false;
                    for (int k = 0; k < _occupiedLabelsScratch.Count; k++)
                    {
                        if (RectsOverlap(cand, _occupiedLabelsScratch[k])) { hit = true; break; }
                    }
                    if (!hit)
                    {
                        for (int b = 0; b < _blossomCirclesScratch.Count; b++)
                        {
                            var bc = _blossomCirclesScratch[b];
                            float pad = bc.Radius + 12f;
                            Rect bRect = new(bc.Center.X - pad, bc.Center.Y - pad, pad * 2f, pad * 2f);
                            if (RectsOverlap(cand, bRect)) { hit = true; break; }
                        }
                    }

                    if (!hit)
                    {
                        bestRect = cand;
                        break;
                    }
                }

                _occupiedLabelsScratch.Add(bestRect);
                Vector2 drawPos = new(bestRect.X + 7f, bestRect.Y + 5f);

                float textAlpha = (isActive
                    ? 1.0f
                    : Math.Max(0.46f, (isOutro ? 0.62f : 0.74f) - age * 0.055f)) * entry * masterAlpha;

                if (isActive)
                {
                    Vector2 textCenter = new(drawPos.X + m.WidthDip * 0.5f, drawPos.Y + m.HeightDip * 0.5f);
                    float rx = m.WidthDip * 0.65f + fontSize * 0.55f;
                    float ry = m.HeightDip * 0.80f + fontSize * 0.35f;
                    _stopScratch3[0] = new GradientStop(0.0f, new Color4(0.01f, 0.01f, 0.02f, 0.56f * textAlpha));
                    _stopScratch3[1] = new GradientStop(0.58f, spec.BlossomPrimary.ToColor4((0.16f + drop * 0.16f) * textAlpha));
                    _stopScratch3[2] = new GradientStop(1.0f, new Color4(0f, 0f, 0f, 0f));
                    using ID2D1GradientStopCollection stops = context.CreateGradientStopCollection(_stopScratch3);
                    using ID2D1RadialGradientBrush cushion = context.CreateRadialGradientBrush(
                        new RadialGradientBrushProperties { Center = textCenter, RadiusX = rx, RadiusY = ry }, stops);
                    context.FillEllipse(new Ellipse(textCenter, rx, ry), cushion);
                }

                RgbaColor ink = isActive
                    ? RgbaColor.Lerp(spec.TextPrimary, spec.BlossomCore, 0.22f + drop * 0.22f)
                    : spec.TextSecondary;

                _brush!.Color = ink.ToColor4(textAlpha);
                context.DrawTextLayout(drawPos, layout, _brush, DrawTextOptions.None);
            }
        }
    }

    private void DrawOrganicBlossom(
        ID2D1DeviceContext context,
        Vector2 center,
        float radius,
        BranchesThemeSpec spec,
        float phaseSeed,
        float alpha,
        bool isActive,
        float drop)
    {
        if (radius <= 0.8f || alpha <= 0.01f) return;

        // Soft additive glow halo
        float haloR = radius * (isActive ? (3.0f + drop * 1.4f) : 2.0f);
        DrawSoftGlowDot(context, center, haloR, spec.BlossomCore, spec.BlossomPrimary, (isActive ? 0.46f : 0.24f) * alpha);

        Matrix3x2 prev = context.Transform;
        int petals = spec.Theme switch
        {
            BranchesTheme.Sakura => 5,
            BranchesTheme.Golden => 5,
            BranchesTheme.OnFire => 5,
            BranchesTheme.MagicalGlowy => 6,
            BranchesTheme.WhiteRainforest => 5,
            _ => 5
        };

        // Draw overlapping organic rounded flower petals (not thin X crosses!)
        for (int p = 0; p < petals; p++)
        {
            float ang = phaseSeed + p * (MathF.PI * 2f / petals);
            float pLen = radius * 0.82f;
            float pWid = radius * 0.48f;

            context.Transform = Matrix3x2.CreateRotation(ang) * Matrix3x2.CreateTranslation(center) * prev;
            RgbaColor pCol = (p % 2 == 0) ? spec.BlossomPrimary : spec.BlossomSecondary;
            _brush!.Color = pCol.ToColor4(0.86f * alpha);
            context.FillEllipse(new Ellipse(new Vector2(pLen * 0.54f, 0f), pLen * 0.56f, pWid), _brush);
        }

        context.Transform = prev;

        // Warm incandescent center stamen
        _brush!.Color = spec.BlossomCore.ToColor4(Math.Min(1f, alpha * 1.05f));
        context.FillEllipse(new Ellipse(center, radius * 0.26f, radius * 0.26f), _brush);
    }

    private void DrawThemeParticles(
        ID2D1DeviceContext context,
        uint songSeed,
        double timeSeconds,
        float w,
        float h,
        BranchesThemeSpec spec,
        float drop,
        bool isBreakdown,
        bool isOutro,
        bool isIntro,
        float masterAlpha,
        bool foregroundLayer)
    {
        EnsureParticlesSeeded(songSeed);

        float t = (float)timeSeconds;
        int startIdx = foregroundLayer ? ParticlePoolCount / 2 : 0;
        int maxCount = foregroundLayer ? ParticlePoolCount : ParticlePoolCount / 2;

        float density = isBreakdown ? 0.24f : isIntro ? 0.36f : isOutro ? 0.48f : (0.58f + drop * 0.42f);
        int activeCount = Math.Max(6, (int)((maxCount - startIdx) * density));

        float windX = spec.ParticleKind switch
        {
            BranchesParticleKind.SakuraPetals => 0.024f + drop * 0.095f,
            BranchesParticleKind.RisingEmbers => 0.018f + drop * 0.075f,
            BranchesParticleKind.MoonlitFireflies => 0.006f * MathF.Sin(t * 0.4f),
            _ => 0.016f + drop * 0.060f
        };

        float fallScale = spec.ParticleKind switch
        {
            BranchesParticleKind.RisingEmbers => -1.45f - drop * 1.1f,
            BranchesParticleKind.BioluminescentSpores => -0.35f,
            BranchesParticleKind.MoonlitFireflies => -0.10f,
            _ => isOutro ? 0.60f : (1.0f + drop * 0.50f)
        };

        Matrix3x2 prev = context.Transform;
        float pxScale = Math.Max(0.75f, h / 1080f);

        for (int i = startIdx; i < startIdx + activeCount && i < ParticlePoolCount; i++)
        {
            float d = _pDepth[i];
            float u = (_pX[i] + (_pVx[i] + windX) * t * d) % 1f;
            float v = (_pY[i] + _pVy[i] * fallScale * t * d) % 1f;
            if (u < 0f) u += 1f;
            if (v < 0f) v += 1f;

            float x = u * w;
            float y = v * h;
            float flutter = MathF.Cos(t * _pSpin[i] + _pPhase[i]);
            float flicker = spec.ParticleKind == BranchesParticleKind.RisingEmbers || spec.ParticleKind == BranchesParticleKind.MoonlitFireflies
                ? (0.45f + 0.55f * MathF.Pow(0.5f + 0.5f * MathF.Sin(t * (_pSpin[i] * 2.4f) + _pPhase[i]), 2f))
                : (0.72f + 0.28f * MathF.Abs(flutter));

            float r = _pSize[i] * pxScale * (foregroundLayer ? (0.70f + 0.55f * d) : (0.40f + 0.35f * d)) * (1f + drop * 0.25f);
            float pAlpha = (foregroundLayer ? 0.78f : 0.34f) * (0.35f + 0.65f * d) * flicker * masterAlpha;
            RgbaColor col = RgbaColor.Lerp(spec.ParticlePrimary, spec.ParticleSecondary, _pColorMix[i]);

            if (spec.ParticleKind == BranchesParticleKind.SakuraPetals)
            {
                float skewY = 0.32f + 0.68f * MathF.Abs(flutter);
                float rot = 0.65f * MathF.Sin(t * _pSpin[i] * 0.85f + _pPhase[i]);
                context.Transform = Matrix3x2.CreateScale(1.55f, skewY) * Matrix3x2.CreateRotation(rot) * Matrix3x2.CreateTranslation(x, y) * prev;
                _brush!.Color = col.ToColor4(pAlpha);
                context.FillEllipse(new Ellipse(Vector2.Zero, r, r * 0.55f), _brush);
            }
            else if (spec.ParticleKind == BranchesParticleKind.RisingEmbers)
            {
                if (drop > 0.25f)
                {
                    // Dramatic directional wind-gust ember streaks ONLY on K05/K10 drops!
                    float vx = (_pVx[i] + windX) * w;
                    float vy = _pVy[i] * fallScale * h;
                    float ang = MathF.Atan2(vy, vx);
                    float streakLen = r * (2.0f + drop * 2.2f);
                    context.Transform = Matrix3x2.CreateRotation(ang) * Matrix3x2.CreateTranslation(x, y) * prev;
                    _brush!.Color = col.ToColor4(pAlpha);
                    context.FillEllipse(new Ellipse(Vector2.Zero, streakLen, Math.Max(0.9f, r * 0.34f)), _brush);
                    _brush.Color = spec.BlossomCore.ToColor4(pAlpha * 0.90f);
                    context.FillEllipse(new Ellipse(new Vector2(streakLen * 0.25f, 0f), r * 0.55f, r * 0.28f), _brush);
                }
                else
                {
                    // Calm frames: gentle fluttering 3-axis petals & warm floating golden ember motes (zero harsh parallel rain needles!)
                    if (i % 3 == 0)
                    {
                        float skewY = 0.36f + 0.64f * MathF.Abs(flutter);
                        float rot = 1.15f * MathF.Sin(t * _pSpin[i] * 0.7f + _pPhase[i]) + _pPhase[i];
                        context.Transform = Matrix3x2.CreateScale(1.35f, skewY) * Matrix3x2.CreateRotation(rot) * Matrix3x2.CreateTranslation(x, y) * prev;
                        _brush!.Color = col.ToColor4(pAlpha * 0.85f);
                        context.FillEllipse(new Ellipse(Vector2.Zero, r * 0.95f, r * 0.52f), _brush);
                    }
                    else
                    {
                        context.Transform = prev;
                        DrawSoftGlowDot(context, new Vector2(x, y), r * 1.9f, spec.BlossomCore, col, pAlpha * 0.72f);
                    }
                }
            }
            else if (spec.ParticleKind == BranchesParticleKind.BioluminescentSpores ||
                     spec.ParticleKind == BranchesParticleKind.MoonlitFireflies)
            {
                context.Transform = prev;
                if (foregroundLayer && d > 0.65f)
                {
                    DrawSoftGlowDot(context, new Vector2(x, y), r * 2.4f, spec.BlossomCore, col, pAlpha * 0.72f);
                }
                else
                {
                    _brush!.Color = col.ToColor4(pAlpha);
                    context.FillEllipse(new Ellipse(new Vector2(x, y), r * 0.65f, r * 0.65f), _brush);
                }
            }
            else
            {
                context.Transform = prev;
                _brush!.Color = col.ToColor4(pAlpha);
                context.FillEllipse(new Ellipse(new Vector2(x, y), r * 0.72f, r * 0.72f), _brush);
            }
        }

        context.Transform = prev;
    }

    private void DrawBlurredBranchPlane(
        ID2D1DeviceContext context,
        IReadOnlyList<TaperedBranchSegment> segments,
        float w,
        float h,
        float blurStdDev,
        RgbaColor strokeColor,
        RgbaColor rimColor,
        float alpha,
        float rimAlpha,
        float swayAmp,
        float gustOffset,
        double t,
        bool isForegroundPlane)
    {
        if (segments.Count == 0 || alpha <= 0.01f) return;

        EnsureBlurSurfaces(context, (int)MathF.Ceiling(w), (int)MathF.Ceiling(h));
        ID2D1DeviceContext? blurCtx = isForegroundPlane ? _p3Ctx : _p0Ctx;
        ID2D1Bitmap1? blurBmp = isForegroundPlane ? _p3Bmp : _p0Bmp;
        GaussianBlur? gaussianBlur = isForegroundPlane ? _p3Blur : _p0Blur;
        if (blurCtx is null || blurBmp is null || gaussianBlur is null) return;

        blurCtx.Target = blurBmp;
        blurCtx.BeginDraw();
        blurCtx.Clear(new Color4(0f, 0f, 0f, 0f));

        using ID2D1SolidColorBrush planeBrush = blurCtx.CreateSolidColorBrush(strokeColor.ToColor4(alpha));
        using ID2D1SolidColorBrush rimBrush = blurCtx.CreateSolidColorBrush(rimColor.ToColor4(rimAlpha));
        using ID2D1StrokeStyle planeStroke = blurCtx.Factory.CreateStrokeStyle(new StrokeStyleProperties
        {
            StartCap = CapStyle.Round,
            EndCap = CapStyle.Round,
            LineJoin = LineJoin.Round
        });

        for (int i = 0; i < segments.Count; i++)
        {
            TaperedBranchSegment seg = segments[i];
            ApplySway(seg, t, w, h, swayAmp, gustOffset, out Vector2 p0, out Vector2 p1, out Vector2 p2);
            const int BlurSteps = 8;
            Vector2 prevPt = p0;
            for (int s = 1; s <= BlurSteps; s++)
            {
                float u = (float)s / BlurSteps;
                Vector2 nextPt = BranchesTreePlanner.EvalQuad(p0, p1, p2, u);
                float sw = seg.StartWidthDip + (seg.EndWidthDip - seg.StartWidthDip) * ((s - 0.5f) / BlurSteps);
                blurCtx.DrawLine(prevPt, nextPt, planeBrush, sw, planeStroke);
                if (rimAlpha > 0.02f)
                {
                    blurCtx.DrawLine(prevPt + new Vector2(0f, -sw * 0.22f), nextPt + new Vector2(0f, -sw * 0.22f), rimBrush, Math.Max(1f, sw * 0.24f), planeStroke);
                }
                prevPt = nextPt;
            }
        }

        blurCtx.EndDraw();
        blurCtx.Target = null;

        gaussianBlur.SetInput(0, null, true);
        gaussianBlur.SetInput(0, blurBmp, true);
        gaussianBlur.StandardDeviation = blurStdDev;
        gaussianBlur.BorderMode = BorderMode.Soft;
        gaussianBlur.Optimization = GaussianBlurOptimization.Quality;
        context.DrawImage(gaussianBlur);
    }

    private void DrawSmoothTaperedBranch(
        ID2D1DeviceContext context,
        Vector2 p0,
        Vector2 p1,
        Vector2 p2,
        float startW,
        float endW,
        float growth,
        RgbaColor barkDark,
        RgbaColor barkLight,
        RgbaColor barkRim,
        float alpha,
        float rimStrength)
    {
        growth = Math.Clamp(growth, 0f, 1f);
        if (growth <= 0.01f || alpha <= 0.005f) return;

        // Smooth continuous filled tapered polygon ribbon (ZERO dashes or notches!)
        RgbaColor bodyCol = RgbaColor.Lerp(barkDark, barkLight, 0.45f);
        _brush!.Color = bodyCol.ToColor4(alpha);
        DrawSmoothTaperedPolygon(context, p0, p1, p2, startW, endW, growth, _brush, null, false, _roundStroke!);

        // Smooth continuous rim highlight along upper-normal edge
        if (rimStrength > 0.04f)
        {
            using ID2D1PathGeometry rimGeo = context.Factory.CreatePathGeometry();
            using (ID2D1GeometrySink sink = rimGeo.Open())
            {
                sink.BeginFigure(_leftEdgeScratch[0], FigureBegin.Hollow);
                for (int s = 1; s <= RibbonSamples; s++)
                {
                    sink.AddLine(_leftEdgeScratch[s]);
                }
                sink.EndFigure(FigureEnd.Open);
                sink.Close();
            }

            _brush.Color = barkRim.ToColor4(Math.Min(1f, alpha * rimStrength));
            float rimW = Math.Clamp(startW * 0.14f, 1.0f, 2.8f);
            context.DrawGeometry(rimGeo, _brush, rimW, _roundStroke);
        }
    }

    private void DrawSmoothTaperedPolygon(
        ID2D1DeviceContext targetCtx,
        Vector2 p0,
        Vector2 p1,
        Vector2 p2,
        float startW,
        float endW,
        float growth,
        ID2D1Brush bodyBrush,
        ID2D1Brush? rimBrush,
        bool drawRim,
        ID2D1StrokeStyle strokeStyle)
    {
        // Consistent normal orientation along entire curve (NEVER flip normal mid-curve -> eliminates bowtie trunk cracks!)
        Vector2 startTan = BranchesTreePlanner.EvalQuadTangent(p0, p1, p2, 0f);
        float startLen = startTan.Length();
        Vector2 startDir = startLen > 0.0001f ? startTan / startLen : Vector2.UnitY;
        float normalSign = (-startDir.Y < 0f && startDir.X > 0f) ? 1f : (startDir.X >= 0f ? -1f : 1f);

        for (int s = 0; s <= RibbonSamples; s++)
        {
            float u = ((float)s / RibbonSamples) * growth;
            Vector2 pt = BranchesTreePlanner.EvalQuad(p0, p1, p2, u);
            Vector2 tan = BranchesTreePlanner.EvalQuadTangent(p0, p1, p2, u);
            float len = tan.Length();
            Vector2 dir = len > 0.0001f ? tan / len : startDir;
            Vector2 normal = new Vector2(-dir.Y, dir.X) * normalSign;

            float halfW = Math.Max(0.55f, (startW + (endW - startW) * u) * 0.5f);
            _leftEdgeScratch[s] = pt + normal * halfW;
            _rightEdgeScratch[s] = pt - normal * halfW;
        }

        using ID2D1PathGeometry geo = targetCtx.Factory.CreatePathGeometry();
        using (ID2D1GeometrySink sink = geo.Open())
        {
            sink.BeginFigure(_leftEdgeScratch[0], FigureBegin.Filled);
            for (int s = 1; s <= RibbonSamples; s++)
            {
                sink.AddLine(_leftEdgeScratch[s]);
            }
            for (int s = RibbonSamples; s >= 0; s--)
            {
                sink.AddLine(_rightEdgeScratch[s]);
            }
            sink.EndFigure(FigureEnd.Closed);
            sink.Close();
        }
        targetCtx.FillGeometry(geo, bodyBrush);

        // Smooth rounded joint caps at P0 and P2 so every trunk-to-bough junction is 100% seamless organic wood!
        float r0 = Math.Max(0.55f, startW * 0.5f);
        float rEnd = Math.Max(0.55f, (startW + (endW - startW) * growth) * 0.5f);
        targetCtx.FillEllipse(new Ellipse(p0, r0, r0), bodyBrush);
        Vector2 pEnd = BranchesTreePlanner.EvalQuad(p0, p1, p2, growth);
        targetCtx.FillEllipse(new Ellipse(pEnd, rEnd, rEnd), bodyBrush);

        if (drawRim && rimBrush is not null)
        {
            using ID2D1PathGeometry rimGeo = targetCtx.Factory.CreatePathGeometry();
            using (ID2D1GeometrySink sink = rimGeo.Open())
            {
                sink.BeginFigure(_leftEdgeScratch[0], FigureBegin.Hollow);
                for (int s = 1; s <= RibbonSamples; s++)
                {
                    sink.AddLine(_leftEdgeScratch[s]);
                }
                sink.EndFigure(FigureEnd.Open);
                sink.Close();
            }
            targetCtx.DrawGeometry(rimGeo, rimBrush, Math.Clamp(startW * 0.14f, 1.0f, 3.0f), strokeStyle);
        }
    }

    private void DrawSoftGlowDot(
        ID2D1DeviceContext context,
        Vector2 center,
        float radius,
        RgbaColor coreColor,
        RgbaColor outerColor,
        float alpha)
    {
        if (radius <= 0.5f || alpha <= 0.01f) return;
        _stopScratch3[0] = new GradientStop(0.0f, coreColor.ToColor4(alpha));
        _stopScratch3[1] = new GradientStop(0.45f, outerColor.ToColor4(alpha * 0.42f));
        _stopScratch3[2] = new GradientStop(1.0f, new Color4(0f, 0f, 0f, 0f));

        using ID2D1GradientStopCollection stops = context.CreateGradientStopCollection(_stopScratch3);
        using ID2D1RadialGradientBrush grad = context.CreateRadialGradientBrush(
            new RadialGradientBrushProperties { Center = center, RadiusX = radius, RadiusY = radius }, stops);
        context.FillEllipse(new Ellipse(center, radius, radius), grad);
    }

    // Continuous spatial wind-field sway: depends ONLY on point (X, Y) so shared trunk/bough joints
    // ALWAYS displace identically — mathematically eliminating ALL joint gaps and tears!
    private static void ApplySway(
        in TaperedBranchSegment seg,
        double t,
        float w,
        float h,
        float swayAmp,
        float gustOffset,
        out Vector2 p0,
        out Vector2 p1,
        out Vector2 p2)
    {
        p0 = ApplyPointSway(seg.P0, seg.SwayWeight, seg.PhaseSeed, t, w, h, swayAmp, gustOffset);
        p1 = ApplyPointSway(seg.P1, seg.SwayWeight, seg.PhaseSeed, t, w, h, swayAmp, gustOffset);
        p2 = ApplyPointSway(seg.P2, seg.SwayWeight, seg.PhaseSeed, t, w, h, swayAmp, gustOffset);
    }

    private static Vector2 ApplyPointSway(Vector2 pt, float swayWeight, float phaseSeed, double t, float w, float h, float swayAmp, float gustOffset)
    {
        if (swayAmp <= 0.001f) return pt;
        float heightFactor = Math.Clamp((h - pt.Y) / Math.Max(1f, h), 0f, 1f);
        float flex = heightFactor * MathF.Sqrt(heightFactor);
        float dx = (MathF.Sin((float)(t * 1.10) + heightFactor * 1.6f) * w * 0.0065f * swayAmp + gustOffset) * flex;
        return pt + new Vector2(dx, MathF.Abs(dx) * 0.14f);
    }

    private void EnsureParticlesSeeded(uint songSeed)
    {
        if (_seededParticlesFor == songSeed) return;
        _seededParticlesFor = songSeed;
        var rng = new DeterministicRng(songSeed ^ (777u * 313u));
        for (int i = 0; i < ParticlePoolCount; i++)
        {
            _pX[i] = rng.NextFloat(0f, 1f);
            _pY[i] = rng.NextFloat(0f, 1f);
            _pVx[i] = rng.NextFloat(-0.014f, 0.018f);
            _pVy[i] = rng.NextFloat(0.018f, 0.068f);
            _pSize[i] = rng.NextFloat(2.0f, 5.4f);
            _pDepth[i] = rng.NextFloat(0.28f, 1.0f);
            _pPhase[i] = rng.NextFloat(0f, 6.28318f);
            _pSpin[i] = rng.NextFloat(0.9f, 2.9f);
            _pColorMix[i] = rng.NextFloat(0f, 1f);
        }
    }

    private BranchesTreePlan GetOrBuildPlan(in ClassicPhraseView phrase, uint songSeed, float w, float h, SongSection section)
    {
        var key = new TreeCacheKey(songSeed, phrase.LineIndex, phrase.Words.Count, (int)MathF.Round(w), (int)MathF.Round(h), section);
        if (_cachedPlan is not null && _cachedKey == key)
        {
            return _cachedPlan.Value;
        }

        BranchesTreePlan built = BranchesTreePlanner.Build(in phrase, songSeed, w, h, section);
        _cachedKey = key;
        _cachedPlan = built;
        return built;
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
        _roundStroke ??= context.Factory.CreateStrokeStyle(new StrokeStyleProperties
        {
            StartCap = CapStyle.Round,
            EndCap = CapStyle.Round,
            LineJoin = LineJoin.Round
        });
    }

    private void EnsureBlurSurfaces(ID2D1DeviceContext context, int w, int h)
    {
        w = Math.Max(64, w);
        h = Math.Max(64, h);
        if (_p0Ctx is not null && _p0Bmp is not null && _p3Ctx is not null && _p3Bmp is not null && _blurW == w && _blurH == h)
        {
            return;
        }

        _p0Blur?.Dispose(); _p0Bmp?.Dispose(); _p0Ctx?.Dispose();
        _p3Blur?.Dispose(); _p3Bmp?.Dispose(); _p3Ctx?.Dispose();

        using ID2D1Device device = context.Device;
        var props = new BitmapProperties1(
            new Vortice.DCommon.PixelFormat(Format.B8G8R8A8_UNorm, Vortice.DCommon.AlphaMode.Premultiplied),
            96f, 96f,
            BitmapOptions.Target);

        _p0Ctx = device.CreateDeviceContext(DeviceContextOptions.None);
        _p0Bmp = _p0Ctx.CreateBitmap(new SizeI(w, h), props);
        _p0Ctx.Target = _p0Bmp;
        _p0Blur = new GaussianBlur(context);

        _p3Ctx = device.CreateDeviceContext(DeviceContextOptions.None);
        _p3Bmp = _p3Ctx.CreateBitmap(new SizeI(w, h), props);
        _p3Ctx.Target = _p3Bmp;
        _p3Blur = new GaussianBlur(context);

        _blurW = w;
        _blurH = h;
    }

    private void ReleaseDeviceResources()
    {
        _brush?.Dispose();
        _brush = null;
        _roundStroke?.Dispose();
        _roundStroke = null;
        _p0Blur?.Dispose();
        _p0Blur = null;
        _p0Bmp?.Dispose();
        _p0Bmp = null;
        _p0Ctx?.Dispose();
        _p0Ctx = null;
        _p3Blur?.Dispose();
        _p3Blur = null;
        _p3Bmp?.Dispose();
        _p3Bmp = null;
        _p3Ctx?.Dispose();
        _p3Ctx = null;
        _blurW = 0;
        _blurH = 0;
    }

    internal static (IDWriteTextLayout Layout, TextMeasurement Metrics) MeasureClampedSingleLine(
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
            float scale = Math.Max(0.28f, maxAllowedWidthDip / metrics.WidthDip);
            float clampedSize = Math.Max(14f, desiredFontSizeDip * scale);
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

    internal static bool RectsOverlap(Rect a, Rect b)
    {
        return a.Left < b.Right &&
               a.Right > b.Left &&
               a.Top < b.Bottom &&
               a.Bottom > b.Top;
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        ReleaseDeviceResources();
    }

    private readonly record struct TreeCacheKey(uint SongSeed, int LineIndex, int WordCount, int W, int H, SongSection Section);
}
