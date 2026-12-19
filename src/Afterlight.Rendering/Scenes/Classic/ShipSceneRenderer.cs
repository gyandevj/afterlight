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
/// S1 Ship scene renderer (<see cref="StyleId.Ship"/>, Bible S1 — Iteration 2):
/// A 3D typographic editorial poster wall drifting through obsidian space.
/// Features 6 deterministic phrase-seeded layout archetypes (never repeated consecutively),
/// Anton + Inter Tight + Playfair Display Italic hierarchy across >= 4 tiers,
/// collision-free placement + visible-hero slot promotion (zero empty split halves),
/// true hardware GaussianBlur P0 oversized ghost wall + K12 outro dissolve,
/// z +140 -> 0 backOut word landings, 3D dolly yaw/pitch sway (+/- 4 deg),
/// dead-center monumental drop hero slam + anamorphic flash, and rare P3 bokeh specks.
/// </summary>
public sealed class ShipSceneRenderer : ISceneRenderer, IDisposable
{
    internal const string HeroFontFamily = "Anton";
    internal const string SupportingFontFamily = "Inter Tight";
    internal const string AccentFontFamily = "Playfair Display";

    private const int BokehCount = 30;
    private readonly float[] _bX = new float[BokehCount];
    private readonly float[] _bY = new float[BokehCount];
    private readonly float[] _bVx = new float[BokehCount];
    private readonly float[] _bVy = new float[BokehCount];
    private readonly float[] _bR = new float[BokehCount];
    private readonly float[] _bPhase = new float[BokehCount];
    private uint _bokehSeed = uint.MaxValue;

    private readonly GradientStop[] _stopScratch3 = new GradientStop[3];
    private readonly List<Rect> _placedBoxesScratch = new(16);

    private ID2D1SolidColorBrush? _brush;
    private ID2D1DeviceContext? _p0Ctx;
    private ID2D1Bitmap1? _p0Bmp;
    private GaussianBlur? _p0Blur;
    private IntPtr _cachedDevicePtr;
    private int _p0W;
    private int _p0H;

    private LayoutCacheKey _cachedKey;
    private ShipPhraseLayout? _cachedLayout;
    private bool _disposed;

    public StyleId StyleId => StyleId.Ship;
    public string DisplayName => "Ship";
    public string FamilyName => "Classic";
    public string Description => "A 3D typographic editorial poster wall with 6 rotating layout archetypes, Anton + Inter Tight + Playfair Italic hierarchy, and blurred P0 ghost depth.";
    public bool PreservesCuratedPalette => false;
    public LookProfile? DefaultLookProfile => LookProfile.ForStyle(StyleId.Ship);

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
        double t = state.TimeSeconds;
        uint songSeed = SeedHelper.ComputeSongSeed(state.Document.TrackId, state.DeterministicSeed);

        ScenePalette basePal = state.ResolvedPalette ?? OklchColorEngine.FromPreset(state.Palette, StyleId.Ship, 0, songSeed);
        ScenePalette pal = ApplyShipSectionPalette(basePal, state.Section, state.DropIntensity, t);

        if (!ClassicSceneTimingHelper.TryResolveActivePhrase(in state, out ClassicPhraseView phrase))
        {
            if (state.Document.Precision == TimingPrecision.WordVerified &&
                state.Document.Lines.Count > 0 &&
                t >= 0.0 &&
                t < state.Document.Lines[0].StartSeconds)
            {
                RenderIntroGhostWall(context, textCache, in state, pal, songSeed);
            }
            return;
        }

        CameraState cam = CameraRig.Evaluate(songSeed, phrase.LineIndex, in state);
        ShipPhraseLayout layout = GetOrBuildLayout(state.Document, in phrase, songSeed, w, h, state.Section);

        bool isBreakdown = state.Section == SongSection.Bridge;
        bool isOutro = state.Section == SongSection.Outro;
        float drop = state.DropIntensity;

        float outroDissolve = isOutro ? Math.Clamp(0.28f + 0.55f * MotionMath.Ease(state.SectionProgress, EasingKind.SineInOut), 0f, 0.85f) : 0f;
        float masterAlpha = Math.Clamp(phrase.PhraseFadeAlpha * cam.BrightnessScale * (1f - outroDissolve * 0.24f), 0f, 1f);
        if (masterAlpha <= 0.01f) return;

        // 1. Subtle obsidian editorial vignette / warm-cool wall glow
        DrawEditorialWallGlow(context, w, h, pal, drop, isBreakdown, masterAlpha);

        // 2. P0: Faint oversized ghost words (true hardware GaussianBlur ~10px, alpha ~0.095; on K12 outro, echo active word dissolving into the wall!)
        string ghost1 = isOutro && phrase.ActiveWordIndex < phrase.Words.Count
            ? phrase.Words[phrase.ActiveWordIndex].Text.ToUpperInvariant()
            : layout.GhostWordPrimary;
        DrawGhostWallP0(
            context, textCache, w, h,
            ghost1,
            layout.GhostWordSecondary,
            pal,
            cam,
            layout.WallRegionOffsetDip,
            blurStdDev: Math.Clamp(h * (isOutro ? 0.0080f : 0.0095f), 5.5f, 12f),
            alpha: (isBreakdown ? 0.075f : isOutro ? 0.175f : 0.10f) * masterAlpha,
            t: t);

        // 3D camera dolly with clear yaw/pitch sway +/- 4 deg + drop camera lunge
        float swayScale = state.ReducedMotion ? 0f : (isBreakdown ? 0.22f : 1.0f);
        float yawRad = swayScale * (0.058f * MathF.Sin((float)(t * 0.52 + phrase.LineIndex * 1.15f)) + 0.014f * MathF.Cos((float)(t * 0.31)));
        float pitchRad = swayScale * (0.036f * MathF.Cos((float)(t * 0.38 + phrase.LineIndex * 0.7f)));
        yawRad = Math.Clamp(yawRad, -0.070f, 0.070f);
        pitchRad = Math.Clamp(pitchRad, -0.058f, 0.058f);

        float cosYaw = MathF.Cos(yawRad);
        float sinYaw = MathF.Sin(yawRad);
        float wallLungeScale = 1.0f + (state.ReducedMotion ? 0f : drop * 0.085f);

        float phraseAge = (float)Math.Max(0.0, t - phrase.Words[0].StartSeconds);
        float wallGlide = state.ReducedMotion ? 1f : MotionMath.Ease(Math.Clamp(phraseAge / 0.55f, 0f, 1f), EasingKind.ExpoOut);
        Vector2 wallShift = layout.WallRegionOffsetDip * (1f - wallGlide) + new Vector2(cam.PanXDip * 0.45f, cam.PanYDip * 0.45f);

        Vector2 focalCenter = new(w * 0.50f, h * 0.50f);
        Matrix3x2 prevTransform = context.Transform;

        // 3. Structural 3D-tilted editorial hairlines (PosterGrid, EditorialSplit, VerticalColumn, etc.)
        Matrix3x2 wallRuleMatrix =
            new Matrix3x2(cosYaw * wallLungeScale, sinYaw * 0.055f, -pitchRad * 0.055f, wallLungeScale, 0f, 0f);
        context.Transform =
            Matrix3x2.CreateTranslation(-focalCenter) *
            wallRuleMatrix *
            Matrix3x2.CreateTranslation(focalCenter + wallShift * 0.5f) *
            prevTransform;

        for (int r = 0; r < layout.Rules.Count; r++)
        {
            ShipEditorialRule rule = layout.Rules[r];
            _brush!.Color = RgbaColor.Lerp(pal.Ink, pal.Accent2, 0.45f).ToColor4(rule.AlphaScale * (0.85f + drop * 0.5f) * masterAlpha);
            context.DrawLine(rule.Start, rule.End, _brush, rule.ThicknessDip);
        }
        context.Transform = prevTransform;

        // Determine visible hero: if the planned HeroWordIndex hasn't been sung yet, promote the strongest
        // visible word in [0..activeIdx] into the Hero slot so EditorialSplit/PosterGrid never have empty halves!
        int activeIdx = phrase.ActiveWordIndex;
        int visibleHeroIdx = layout.HeroWordIndex;
        bool promotedHero = false;
        if (visibleHeroIdx > activeIdx)
        {
            promotedHero = true;
            visibleHeroIdx = activeIdx;
            int bestScore = -1;
            for (int i = 0; i <= activeIdx; i++)
            {
                int sc = phrase.Words[i].Text.Length * 2 + (i == activeIdx ? 4 : 0);
                if (sc > bestScore) { bestScore = sc; visibleHeroIdx = i; }
            }
        }

        // On K05/K10 drops, dead-center slam the active hero word!
        bool isDropSlam = drop > 0.18f;

        // 4. P1/P2 Words with collision-free placement
        _placedBoxesScratch.Clear();
        float textScale = Math.Clamp(state.TextSizeScale, 0.65f, 1.65f);
        float safeX = w * 0.075f;
        float safeY = h * 0.085f;

        // Render active/hero word FIRST into collision list (front pass drawn second, so compute boxes first or draw hero last)
        // We compute & place hero/active first, then supporting words, then draw supporting -> hero so hero is always on top!
        var drawOrder = new List<(ShipWordPlacement Pl, Vector2 Anchor, float FontSize, float MaxW, float Alpha, float ScaleX, float ScaleY, float SkewX, float SkewY, float DropFlash, bool IsActive, bool IsHero, string Text)>(activeIdx + 1);

        for (int pass = 0; pass < 2; pass++)
        {
            for (int i = activeIdx; i >= 0; i--)
            {
                if (i >= layout.Placements.Count) continue;
                bool isActive = i == activeIdx;
                bool isHero = i == visibleHeroIdx;
                bool isPriority = isActive || isHero;
                if ((pass == 0 && !isPriority) || (pass == 1 && isPriority)) continue;

                // If hero was promoted before planned hero arrived, inherit the planned hero slot's monumental placement!
                ShipWordPlacement pl = (promotedHero && isHero && layout.HeroWordIndex < layout.Placements.Count)
                    ? layout.Placements[layout.HeroWordIndex]
                    : layout.Placements[i];

                ClassicWordCue cue = phrase.Words[i];
                int age = activeIdx - i;

                float elapsed = (float)Math.Max(0.0, t - cue.StartSeconds);
                float entryT = Math.Clamp(elapsed / 0.28f, 0f, 1f);
                if (isActive) entryT = Math.Max(0.42f, entryT); // Fixes K11 t == StartSeconds blank bug!
                float backOut = state.ReducedMotion ? entryT : MotionMath.BackOut(entryT, 1.55f);
                float fadeIn = MotionMath.Ease(Math.Clamp(elapsed / 0.16f, 0f, 1f), EasingKind.ExpoOut);
                if (isActive) fadeIn = Math.Max(0.55f, fadeIn);
                if (fadeIn <= 0.01f) continue;

                float entryZ = state.ReducedMotion ? 0f : (1f - backOut) * 140f;
                float recedeZ = isActive ? 0f : -Math.Min(120f, age * 26f) - outroDissolve * 85f;
                float dropSlamScale = 1.0f;
                float dropFlash = 0f;

                if (isDropSlam && isActive)
                {
                    // Bible S1 Drop: focal word punches forward (scale 1.35 -> 1.0, 2-frame flash) dead-center!
                    float slamDecay = Math.Clamp(elapsed / 0.24f, 0f, 1f);
                    dropSlamScale = 1.0f + drop * 0.34f * (1f - MotionMath.Ease(slamDecay, EasingKind.ExpoOut));
                    dropFlash = drop * Math.Max(0.38f, 1f - Math.Clamp(elapsed / 0.12f, 0f, 1f));
                }

                bool forceDropHero = isDropSlam && isActive;
                string fontFamily = forceDropHero ? HeroFontFamily : pl.FontFamily;
                FontWeight weight = forceDropHero ? FontWeight.Normal : pl.Weight;
                FontStyle fontStyle = forceDropHero ? FontStyle.Normal : pl.FontStyle;
                float rotRad = forceDropHero ? 0f : pl.RotationRad;

                string displayText = fontFamily == HeroFontFamily ? cue.Text.ToUpperInvariant() : cue.Text;
                float heightFrac = forceDropHero ? (0.245f + drop * 0.045f) : pl.TargetHeightFrac;
                float desiredSize = Math.Clamp(h * heightFrac * textScale, 20f, h * 0.30f);
                float maxAllowedW = forceDropHero
                    ? w * 0.84f
                    : (MathF.Abs(rotRad) > 0.5f ? h : w) * pl.MaxWidthFrac;

                (_, TextMeasurement metrics) = MeasureClampedSingleLine(
                    textCache, displayText, fontFamily, desiredSize, maxAllowedW, weight, fontStyle);

                Vector2 anchor = forceDropHero
                    ? new Vector2(w * 0.50f, h * 0.50f)
                    : (pl.AnchorDip + wallShift);

                // Clamp & collision-separate horizontal words so NO two words ever pile up (fixes K03!)
                float boxW = MathF.Abs(rotRad) > 0.5f ? metrics.HeightDip : metrics.WidthDip;
                float boxH = MathF.Abs(rotRad) > 0.5f ? metrics.WidthDip : metrics.HeightDip;

                anchor.X = Math.Clamp(anchor.X, safeX + boxW * 0.5f, Math.Max(safeX + boxW * 0.5f, w - safeX - boxW * 0.5f));
                anchor.Y = Math.Clamp(anchor.Y, safeY + boxH * 0.5f, Math.Max(safeY + boxH * 0.5f, h - safeY - boxH * 0.5f));

                Rect aabb = new(anchor.X - boxW * 0.5f - 8f, anchor.Y - boxH * 0.5f - 6f, boxW + 16f, boxH + 12f);
                for (int attempt = 0; attempt < 10; attempt++)
                {
                    bool hit = false;
                    for (int k = 0; k < _placedBoxesScratch.Count; k++)
                    {
                        if (BranchesSceneRenderer.RectsOverlap(aabb, _placedBoxesScratch[k]))
                        {
                            hit = true;
                            break;
                        }
                    }
                    if (!hit) break;

                    float step = (attempt / 2 + 1) * (boxH * 0.78f + 12f);
                    float dir = (attempt % 2 == 0) ? -1f : 1f;
                    float candY = Math.Clamp(anchor.Y + dir * step, safeY + boxH * 0.5f, Math.Max(safeY + boxH * 0.5f, h - safeY - boxH * 0.5f));
                    float candX = anchor.X;
                    if (attempt >= 4)
                    {
                        float dx = (attempt % 2 == 0 ? -1f : 1f) * w * 0.14f;
                        candX = Math.Clamp(anchor.X + dx, safeX + boxW * 0.5f, Math.Max(safeX + boxW * 0.5f, w - safeX - boxW * 0.5f));
                    }
                    aabb = new Rect(candX - boxW * 0.5f - 8f, candY - boxH * 0.5f - 6f, boxW + 16f, boxH + 12f);
                }

                _placedBoxesScratch.Add(aabb);
                Vector2 finalAnchor = new(aabb.X + aabb.Width * 0.5f, aabb.Y + aabb.Height * 0.5f);

                float zTotal = (forceDropHero ? 36f : pl.BaseZ) + entryZ + recedeZ
                             + (finalAnchor.X - focalCenter.X) * sinYaw * 0.42f
                             + (finalAnchor.Y - focalCenter.Y) * pitchRad * 38f;

                float perspective = (1020f / Math.Max(400f, 1020f - zTotal)) * wallLungeScale * dropSlamScale;
                float scaleX = cosYaw * perspective;
                float scaleY = perspective;
                float skewY = sinYaw * 0.085f;
                float skewX = -pitchRad * 0.085f;

                float depthAlpha = isActive
                    ? 1.0f
                    : (isHero ? Math.Max(0.72f, 0.88f - age * 0.04f) : Math.Max(0.34f, 0.62f - age * 0.065f));
                float wordAlpha = Math.Clamp(fadeIn * depthAlpha * masterAlpha * (1f - outroDissolve * 0.42f), 0f, 1f);

                ShipWordPlacement effectivePl = pl with
                {
                    FontFamily = fontFamily,
                    Weight = weight,
                    FontStyle = fontStyle,
                    RotationRad = rotRad,
                    HasEditorialRule = forceDropHero || pl.HasEditorialRule
                };

                drawOrder.Add((effectivePl, finalAnchor, desiredSize, maxAllowedW, wordAlpha, scaleX, scaleY, skewX, skewY, dropFlash, isActive, isHero, displayText));
            }
        }

        // Draw back-to-front: supporting words first (reverse of insertion since priority was added first), hero/active last!
        for (int idx = drawOrder.Count - 1; idx >= 0; idx--)
        {
            var item = drawOrder[idx];
            (IDWriteTextLayout textLayout, TextMeasurement metrics) = MeasureClampedSingleLine(
                textCache, item.Text, item.Pl.FontFamily, item.FontSize, item.MaxW, item.Pl.Weight, item.Pl.FontStyle);

            Matrix3x2 local =
                Matrix3x2.CreateRotation(item.Pl.RotationRad) *
                new Matrix3x2(item.ScaleX, item.SkewY, item.SkewX, item.ScaleY, 0f, 0f) *
                Matrix3x2.CreateTranslation(item.Anchor);

            context.Transform = local * prevTransform;
            Vector2 topLeft = new(-metrics.WidthDip * 0.5f, -metrics.HeightDip * 0.5f);

            // Crisp editorial horizontal drop rule (optional radial behind-text glow only when TextGlowIntensity > 0)
            if (item.DropFlash > 0.05f)
            {
                if (state.TextGlowIntensity > 0.01f)
                {
                    float rx = metrics.WidthDip * 0.78f + item.FontSize * 0.65f;
                    float ry = metrics.HeightDip * 0.92f + item.FontSize * 0.45f;
                    _stopScratch3[0] = new GradientStop(0.0f, pal.Glow1.ToColor4(0.48f * item.DropFlash * masterAlpha * state.TextGlowIntensity));
                    _stopScratch3[1] = new GradientStop(0.45f, pal.Accent1.ToColor4(0.22f * item.DropFlash * masterAlpha * state.TextGlowIntensity));
                    _stopScratch3[2] = new GradientStop(1.0f, new Color4(0f, 0f, 0f, 0f));
                    using ID2D1GradientStopCollection fStops = context.CreateGradientStopCollection(_stopScratch3);
                    using ID2D1RadialGradientBrush fGrad = context.CreateRadialGradientBrush(
                        new RadialGradientBrushProperties { Center = Vector2.Zero, RadiusX = rx, RadiusY = ry }, fStops);
                    context.FillEllipse(new Ellipse(Vector2.Zero, rx, ry), fGrad);
                }

                // Crisp horizontal editorial flash flare
                float flareW = w * 0.86f;
                float flareH = Math.Clamp(h * 0.008f, 4f, 10f);
                _brush!.Color = pal.Glow1.ToColor4(0.26f * item.DropFlash * masterAlpha);
                context.FillRectangle(new Rect(-flareW * 0.5f, -flareH * 0.5f, flareW, flareH), _brush);
            }

            // Crisp editorial accent underline bar on the hero word
            if (item.Pl.HasEditorialRule && (item.IsActive || item.IsHero))
            {
                float barW = metrics.WidthDip;
                float barH = Math.Clamp(item.FontSize * 0.032f, 2.2f, 6.0f);
                float barY = metrics.HeightDip * 0.48f;
                _brush!.Color = RgbaColor.Lerp(pal.Accent1, pal.Glow1, 0.35f + drop * 0.45f).ToColor4(0.92f * item.Alpha);
                context.FillRectangle(new Rect(-metrics.WidthDip * 0.5f, barY, barW, barH), _brush);
            }

            RgbaColor mutedInk = RgbaColor.FromHex("#A8AAB8");
            RgbaColor ink = item.IsActive
                ? RgbaColor.Lerp(pal.Ink, pal.Glow1, drop * 0.35f)
                : (item.Pl.IsItalicAccent
                    ? RgbaColor.Lerp(pal.Accent2, pal.Ink, 0.55f)
                    : RgbaColor.Lerp(pal.Ink, mutedInk, item.IsHero ? 0.12f : 0.42f));

            _brush!.Color = ink.ToColor4(item.Alpha);
            context.DrawTextLayout(topLeft, textLayout, _brush, DrawTextOptions.None);
        }

        context.Transform = prevTransform;

        // 5. P3: Rare drifting bokeh specks in front of the poster wall
        DrawBokehSpecksP3(context, songSeed, t, w, h, pal, drop, isBreakdown, masterAlpha);
    }

    private void RenderIntroGhostWall(
        ID2D1DeviceContext context,
        TextLayoutCache textCache,
        in SceneFrameState state,
        ScenePalette pal,
        uint songSeed)
    {
        float w = state.WidthDip;
        float h = state.HeightDip;
        double t = state.TimeSeconds;
        float p = Math.Clamp((float)(t / Math.Max(0.5, state.Document.Lines[0].StartSeconds)), 0f, 1f);
        float alpha = MotionMath.Ease(Math.Clamp(p * 1.5f, 0f, 1f), EasingKind.SineInOut);

        DrawEditorialWallGlow(context, w, h, pal, 0f, true, alpha * 0.7f);

        string title = (string.IsNullOrWhiteSpace(state.Document.Title) ? "AFTERLIGHT" : state.Document.Title).ToUpperInvariant();
        CameraState cam = CameraRig.Evaluate(songSeed, 0, in state);
        DrawGhostWallP0(context, textCache, w, h, title, "AFTERLIGHT", pal, cam, Vector2.Zero, Math.Clamp(h * 0.0085f, 5f, 10f), 0.18f * alpha, t);

        float subSize = Math.Clamp(h * 0.044f, 20f, 52f);
        (IDWriteTextLayout subLayout, TextMeasurement sm) = MeasureClampedSingleLine(
            textCache, title, AccentFontFamily, subSize, w * 0.65f, FontWeight.Normal, FontStyle.Italic);
        _brush!.Color = pal.Ink.ToColor4(0.78f * alpha);
        context.DrawTextLayout(new Vector2((w - sm.WidthDip) * 0.5f, h * 0.50f - sm.HeightDip * 0.5f), subLayout, _brush, DrawTextOptions.None);

        DrawBokehSpecksP3(context, songSeed, t, w, h, pal, 0f, true, alpha * 0.7f);
    }

    private void DrawEditorialWallGlow(
        ID2D1DeviceContext context,
        float w,
        float h,
        ScenePalette pal,
        float drop,
        bool isBreakdown,
        float alpha)
    {
        float glowA = (isBreakdown ? 0.08f : 0.14f) + drop * 0.20f;
        _stopScratch3[0] = new GradientStop(0.0f, pal.Accent1.ToColor4(glowA * alpha));
        _stopScratch3[1] = new GradientStop(0.55f, pal.Bg.ToColor4(glowA * 0.35f * alpha));
        _stopScratch3[2] = new GradientStop(1.0f, new Color4(0f, 0f, 0f, 0f));

        using ID2D1GradientStopCollection stops = context.CreateGradientStopCollection(_stopScratch3);
        using ID2D1RadialGradientBrush grad = context.CreateRadialGradientBrush(
            new RadialGradientBrushProperties
            {
                Center = new Vector2(w * 0.50f, h * 0.48f),
                RadiusX = w * 0.58f,
                RadiusY = h * 0.55f
            },
            stops);
        context.FillRectangle(new Rect(0, 0, w, h), grad);
    }

    private void DrawGhostWallP0(
        ID2D1DeviceContext context,
        TextLayoutCache textCache,
        float w,
        float h,
        string ghostPrimary,
        string ghostSecondary,
        ScenePalette pal,
        CameraState cam,
        Vector2 wallOffset,
        float blurStdDev,
        float alpha,
        double t)
    {
        if (alpha <= 0.008f) return;

        EnsureP0Surface(context, (int)MathF.Ceiling(w), (int)MathF.Ceiling(h));
        if (_p0Ctx is null || _p0Bmp is null || _p0Blur is null) return;

        float ghostSize1 = Math.Clamp(h * 0.34f, 120f, 420f);
        float ghostSize2 = Math.Clamp(h * 0.24f, 88f, 290f);

        (IDWriteTextLayout l1, TextMeasurement m1) = MeasureClampedSingleLine(textCache, ghostPrimary, HeroFontFamily, ghostSize1, w * 0.94f, FontWeight.Normal, FontStyle.Normal);
        (IDWriteTextLayout l2, TextMeasurement m2) = MeasureClampedSingleLine(textCache, ghostSecondary, HeroFontFamily, ghostSize2, w * 0.88f, FontWeight.Normal, FontStyle.Normal);

        float driftX = MathF.Sin((float)(t * 0.18)) * w * 0.025f + cam.PanXDip * 0.2f;
        float driftY = MathF.Cos((float)(t * 0.14)) * h * 0.015f + cam.PanYDip * 0.2f;

        _p0Ctx.Target = _p0Bmp;
        _p0Ctx.BeginDraw();
        _p0Ctx.Clear(new Color4(0f, 0f, 0f, 0f));

        using ID2D1SolidColorBrush gBrush = _p0Ctx.CreateSolidColorBrush(pal.Ink.ToColor4(alpha));
        _p0Ctx.DrawTextLayout(
            new Vector2((w - m1.WidthDip) * 0.5f - wallOffset.X * 0.4f + driftX, h * 0.34f - m1.HeightDip * 0.5f + driftY),
            l1, gBrush, DrawTextOptions.None);

        gBrush.Color = pal.Accent2.ToColor4(alpha * 0.72f);
        _p0Ctx.DrawTextLayout(
            new Vector2((w - m2.WidthDip) * 0.5f + wallOffset.X * 0.5f - driftX * 0.8f, h * 0.70f - m2.HeightDip * 0.5f - driftY * 0.7f),
            l2, gBrush, DrawTextOptions.None);

        _p0Ctx.EndDraw();
        _p0Ctx.Target = null;

        _p0Blur.SetInput(0, null, true);
        _p0Blur.SetInput(0, _p0Bmp, true);
        _p0Blur.StandardDeviation = blurStdDev;
        _p0Blur.BorderMode = BorderMode.Soft;
        _p0Blur.Optimization = GaussianBlurOptimization.Speed;
        context.DrawImage(_p0Blur);
    }

    private void DrawBokehSpecksP3(
        ID2D1DeviceContext context,
        uint songSeed,
        double timeSeconds,
        float w,
        float h,
        ScenePalette pal,
        float drop,
        bool isBreakdown,
        float alpha)
    {
        EnsureBokehSeeded(songSeed);
        float t = (float)timeSeconds;
        int count = isBreakdown ? 10 : (drop > 0.2f ? BokehCount : 18);
        float pxScale = Math.Max(0.75f, h / 1080f);

        for (int i = 0; i < count; i++)
        {
            float u = (_bX[i] + _bVx[i] * t) % 1f;
            float v = (_bY[i] + _bVy[i] * t) % 1f;
            if (u < 0f) u += 1f;
            if (v < 0f) v += 1f;

            Vector2 pos = new(u * w, v * h);
            float pulse = 0.55f + 0.45f * MathF.Sin(t * 1.4f + _bPhase[i]);
            float r = _bR[i] * pxScale * (1f + drop * 0.38f);
            float a = (0.14f + drop * 0.16f) * pulse * alpha;

            _stopScratch3[0] = new GradientStop(0.0f, pal.Glow1.ToColor4(a));
            _stopScratch3[1] = new GradientStop(0.55f, pal.Accent1.ToColor4(a * 0.35f));
            _stopScratch3[2] = new GradientStop(1.0f, new Color4(0f, 0f, 0f, 0f));
            using ID2D1GradientStopCollection stops = context.CreateGradientStopCollection(_stopScratch3);
            using ID2D1RadialGradientBrush bGrad = context.CreateRadialGradientBrush(
                new RadialGradientBrushProperties { Center = pos, RadiusX = r, RadiusY = r }, stops);
            context.FillEllipse(new Ellipse(pos, r, r), bGrad);
        }
    }

    private static ScenePalette ApplyShipSectionPalette(ScenePalette basePal, SongSection section, float drop, double timeSeconds)
    {
        // Distinct Drop 1 (warm champagne-gold) vs Drop 2 (cool electric ice-cyan) editorial signatures
        RgbaColor accentTarget = drop > 0.25f
            ? (timeSeconds > 75.0 ? RgbaColor.FromHex("#8EE6FF") : RgbaColor.FromHex("#FFD699"))
            : section switch
            {
                SongSection.Chorus => RgbaColor.FromHex("#FFE4C4"),
                SongSection.Bridge => RgbaColor.FromHex("#A8C0E0"),
                SongSection.PreChorus => RgbaColor.FromHex("#FF9E7D"),
                SongSection.Outro => RgbaColor.FromHex("#B8B0C8"),
                _ => RgbaColor.FromHex("#F5C496")
            };

        return basePal with
        {
            Ink = RgbaColor.FromHex("#FFF7EE"),
            Accent1 = RgbaColor.Lerp(basePal.Accent1, accentTarget, 0.65f),
            Glow1 = RgbaColor.Lerp(basePal.Glow1, timeSeconds > 75.0 && drop > 0.25f ? RgbaColor.FromHex("#E6FAFF") : RgbaColor.FromHex("#FFF1DD"), 0.55f)
        };
    }

    private ShipPhraseLayout GetOrBuildLayout(LyricDocument doc, in ClassicPhraseView phrase, uint songSeed, float w, float h, SongSection section)
    {
        var key = new LayoutCacheKey(songSeed, phrase.LineIndex, phrase.Words.Count, (int)MathF.Round(w), (int)MathF.Round(h), section);
        if (_cachedLayout is not null && _cachedKey == key)
        {
            return _cachedLayout.Value;
        }

        ShipPhraseLayout built = ShipLayoutPlanner.Build(doc, in phrase, songSeed, w, h, section);
        _cachedKey = key;
        _cachedLayout = built;
        return built;
    }

    private void EnsureBokehSeeded(uint songSeed)
    {
        if (_bokehSeed == songSeed) return;
        _bokehSeed = songSeed;
        var rng = new DeterministicRng(songSeed ^ (401u * 977u));
        for (int i = 0; i < BokehCount; i++)
        {
            _bX[i] = rng.NextFloat(0f, 1f);
            _bY[i] = rng.NextFloat(0f, 1f);
            _bVx[i] = rng.NextFloat(-0.008f, 0.008f);
            _bVy[i] = rng.NextFloat(-0.012f, -0.003f);
            _bR[i] = rng.NextFloat(6f, 22f);
            _bPhase[i] = rng.NextFloat(0f, 6.28318f);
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
    }

    private void EnsureP0Surface(ID2D1DeviceContext context, int w, int h)
    {
        w = Math.Max(64, w);
        h = Math.Max(64, h);
        if (_p0Ctx is not null && _p0Bmp is not null && _p0W == w && _p0H == h)
        {
            return;
        }

        _p0Bmp?.Dispose();
        _p0Ctx?.Dispose();
        _p0Blur?.Dispose();

        using ID2D1Device device = context.Device;
        _p0Ctx = device.CreateDeviceContext(DeviceContextOptions.None);
        var props = new BitmapProperties1(
            new Vortice.DCommon.PixelFormat(Format.B8G8R8A8_UNorm, Vortice.DCommon.AlphaMode.Premultiplied),
            96f, 96f,
            BitmapOptions.Target);
        _p0Bmp = _p0Ctx.CreateBitmap(new SizeI(w, h), props);
        _p0Ctx.Target = _p0Bmp;
        _p0Blur = new GaussianBlur(context);
        _p0W = w;
        _p0H = h;
    }

    private void ReleaseDeviceResources()
    {
        _brush?.Dispose();
        _brush = null;
        _p0Blur?.Dispose();
        _p0Blur = null;
        _p0Bmp?.Dispose();
        _p0Bmp = null;
        _p0Ctx?.Dispose();
        _p0Ctx = null;
        _p0W = 0;
        _p0H = 0;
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

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        ReleaseDeviceResources();
    }

    private readonly record struct LayoutCacheKey(uint SongSeed, int LineIndex, int WordCount, int W, int H, SongSection Section);
}
