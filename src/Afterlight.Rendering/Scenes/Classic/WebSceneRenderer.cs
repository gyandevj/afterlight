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
/// S8 Web scene renderer (<see cref="StyleId.Web"/>, Bible S8):
/// Delicate silk in moonlight. Features Verlet-style flexible strands with catenary sag, wind sway,
/// and damped-sine plucked vibration; irregular spoke counts (5-11), off-center hubs, and continuous
/// catenary spiral capture threads; traveling light pulses along active strands; specular dew drops
/// that flash with diamond glints during drop shockwave ripples; hardware GaussianBlur P0 background
/// silk threads; and strand-aligned Instrument Serif + Inter Tight 500 typography.
/// </summary>
public sealed class WebSceneRenderer : ISceneRenderer, IDisposable
{
    internal const string HeroFontFamily = "Instrument Serif";
    internal const string SupportingFontFamily = "Inter Tight";

    private readonly GradientStop[] _stopScratch3 = new GradientStop[3];
    private readonly List<Rect> _placedLabelsScratch = new(24);
    private readonly float[] _spokePluckAgeScratch = new float[16];
    private readonly bool[] _spokeActiveScratch = new bool[16];

    private ID2D1SolidColorBrush? _brush;
    private ID2D1StrokeStyle? _roundStroke;
    private ID2D1DeviceContext? _p0Ctx;
    private ID2D1Bitmap1? _p0Bmp;
    private GaussianBlur? _p0Blur;
    private IntPtr _cachedDevicePtr;
    private int _p0W;
    private int _p0H;

    private WebCacheKey _cachedKey;
    private WebPhrasePlan? _cachedPlan;
    private bool _disposed;

    public StyleId StyleId => StyleId.Web;
    public string DisplayName => "Web";
    public string FamilyName => "Classic";
    public string Description => "Delicate moonlit silk web with Verlet-style catenary strands, spiral capture thread, specular dew drops, traveling light pulses, and strand-aligned Instrument Serif typography.";
    public bool PreservesCuratedPalette => false;
    public LookProfile? DefaultLookProfile => LookProfile.ForStyle(StyleId.Web);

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

        ScenePalette basePal = state.ResolvedPalette ?? OklchColorEngine.FromPreset(state.Palette, StyleId.Web, 0, songSeed);
        ScenePalette pal = ApplyMoonlitPalette(basePal, state.Section, state.DropIntensity);

        if (!ClassicSceneTimingHelper.TryResolveActivePhrase(in state, out ClassicPhraseView phrase))
        {
            if (state.Document.Precision == TimingPrecision.WordVerified &&
                state.Document.Lines.Count > 0 &&
                t >= 0.0 &&
                t < state.Document.Lines[0].StartSeconds)
            {
                RenderIntroFilament(context, textCache, in state, pal, songSeed);
            }
            return;
        }

        CameraState cam = CameraRig.Evaluate(songSeed, phrase.LineIndex, in state);
        WebPhrasePlan plan = GetOrBuildPlan(in phrase, songSeed, w, h, state.Section);

        bool isBreakdown = plan.IsLoneStrandBreakdown;
        bool isOutro = state.Section == SongSection.Outro;
        float drop = state.DropIntensity;

        // Line end / outro slackening & drift
        float lineEndSlack = Math.Clamp(1f - phrase.PhraseFadeAlpha, 0f, 1f) * 1.4f + (isOutro ? 0.55f : 0f);
        float outroDim = isOutro ? (0.76f - 0.14f * MotionMath.Ease(state.SectionProgress, EasingKind.SineInOut)) : 1.0f;
        float masterAlpha = Math.Clamp(phrase.PhraseFadeAlpha * cam.BrightnessScale * outroDim, 0f, 1f);
        if (masterAlpha <= 0.01f) return;

        float pxScale = Math.Max(0.75f, MathF.Min(w, h) / 1080f);
        int activeIdx = phrase.ActiveWordIndex;

        // Compute per-spoke pluck age (most recently sung word on each spoke)
        for (int s = 0; s < _spokePluckAgeScratch.Length; s++)
        {
            _spokePluckAgeScratch[s] = -1f;
            _spokeActiveScratch[s] = false;
        }
        for (int i = 0; i <= activeIdx && i < plan.WordBindings.Count; i++)
        {
            WebWordBinding b = plan.WordBindings[i];
            float ageSec = (float)Math.Max(0.0, t - phrase.Words[i].StartSeconds);
            if (_spokePluckAgeScratch[b.SpokeIndex] < 0f || ageSec < _spokePluckAgeScratch[b.SpokeIndex])
            {
                _spokePluckAgeScratch[b.SpokeIndex] = ageSec;
            }
            if (i == activeIdx)
            {
                _spokeActiveScratch[b.SpokeIndex] = true;
            }
        }

        // Shockwave progress on drops (radiates smoothly from hub 0 -> 1.15)
        float shockwaveProgress = drop > 0.05f ? (float)((t * 1.85) % 1.15) : -1f;

        // Subtle moonlit drift of the whole web
        Vector2 driftOffset = state.ReducedMotion
            ? Vector2.Zero
            : new Vector2(cam.PanXDip * 0.45f, cam.PanYDip * 0.45f + lineEndSlack * h * 0.025f);
        Vector2 hub = plan.HubDip + driftOffset;

        // 1. Soft moonlit atmospheric glow in the obsidian void
        DrawMoonlitAtmosphere(context, w, h, hub, pal, drop, isBreakdown, masterAlpha);

        // 2. P0: Out-of-focus background gossamer silk threads (hardware GaussianBlur, 100% deterministic)
        DrawBackgroundSilkP0(context, plan.BackgroundThreads, w, h, pal, t, state.ReducedMotion, (isBreakdown ? 0.34f : 0.46f) * masterAlpha);

        // 3. Continuous irregular spiral capture thread with catenary sag & organic Verlet drop ripple (skipped on K09 lone strand)
        if (!isBreakdown && plan.SpokeCount >= 3)
        {
            DrawSpiralCaptureThread(
                context, plan, hub, pal, t, lineEndSlack, shockwaveProgress, drop,
                state.ReducedMotion, h, pxScale, masterAlpha);
        }

        // 4. Radial silk spokes (flexible Verlet-style curves) + traveling light pulse on active spoke (and all spokes on drops!)
        DrawSilkSpokes(
            context, in phrase, plan, hub, pal, activeIdx, t, lineEndSlack, shockwaveProgress, drop,
            state.ReducedMotion, h, pxScale, masterAlpha);

        // 5. Solve label positions FIRST so dew-drop 4-point star glints cleanly dim behind any text!
        //    Then draw specular dew drops, then draw crisp strand-aligned labels on top.
        DrawDewDropsAndStrandLabels(
            context, textCache, in state, in phrase, plan, hub, pal, activeIdx, t, lineEndSlack,
            shockwaveProgress, drop, isBreakdown, isOutro, w, h, pxScale, masterAlpha);
    }

    private void RenderIntroFilament(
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
        float pxScale = Math.Max(0.75f, MathF.Min(w, h) / 1080f);

        Vector2 hub = new(w * 0.50f, h * 0.50f);
        DrawMoonlitAtmosphere(context, w, h, hub, pal, 0f, false, alpha * 0.85f);

        // Delicate intersecting corner gossamer silk strands (distinct from K09's lone single strand!)
        Vector2 a1 = new(w * 0.06f, h * 0.24f), b1 = new(w * 0.94f, h * 0.72f);
        Vector2 c1 = new(w * 0.48f, h * 0.56f);
        DrawQuadSilkCurve(context, a1, c1, b1, RgbaColor.FromHex("#95A6C8").ToColor4(0.45f * alpha), 1.0f * pxScale);

        Vector2 a2 = new(w * 0.12f, h * 0.76f), b2 = new(w * 0.88f, h * 0.22f);
        Vector2 c2 = new(w * 0.52f, h * 0.58f);
        DrawQuadSilkCurve(context, a2, c2, b2, RgbaColor.FromHex("#95A6C8").ToColor4(0.40f * alpha), 0.95f * pxScale);

        DrawSingleDewDrop(context, BranchesTreePlanner.EvalQuad(a1, c1, b1, 0.32f), 5.0f * pxScale, pal, 0.85f * alpha, 0.20f);
        DrawSingleDewDrop(context, BranchesTreePlanner.EvalQuad(a2, c2, b2, 0.68f), 5.5f * pxScale, pal, 0.88f * alpha, 0.28f);

        // Whispered Instrument Serif intro title
        string title = string.IsNullOrWhiteSpace(state.Document.Title) ? "Afterlight" : state.Document.Title;
        float titleSize = Math.Clamp(h * 0.082f, 36f, 96f);
        (IDWriteTextLayout layout, TextMeasurement m) = ShipSceneRenderer.MeasureClampedSingleLine(
            textCache, title, HeroFontFamily, titleSize, w * 0.65f, FontWeight.Normal, FontStyle.Italic);
        _brush!.Color = pal.Ink.ToColor4(0.86f * alpha);
        context.DrawTextLayout(new Vector2((w - m.WidthDip) * 0.5f, h * 0.42f - m.HeightDip * 0.5f), layout, _brush, DrawTextOptions.None);
    }

    private void DrawMoonlitAtmosphere(
        ID2D1DeviceContext context,
        float w,
        float h,
        Vector2 hub,
        ScenePalette pal,
        float drop,
        bool isBreakdown,
        float alpha)
    {
        // Soft midnight-blue moonlight haze in the obsidian void (never flat dead black)
        float glowA = (isBreakdown ? 0.18f : 0.22f) + drop * 0.18f;
        _stopScratch3[0] = new GradientStop(0.0f, pal.Accent2.ToColor4(glowA * alpha));
        _stopScratch3[1] = new GradientStop(0.50f, RgbaColor.FromHex("#0A1530").ToColor4(glowA * 0.72f * alpha));
        _stopScratch3[2] = new GradientStop(1.0f, new Color4(0f, 0f, 0f, 0f));

        using ID2D1GradientStopCollection stops = context.CreateGradientStopCollection(_stopScratch3);
        using ID2D1RadialGradientBrush grad = context.CreateRadialGradientBrush(
            new RadialGradientBrushProperties
            {
                Center = hub,
                RadiusX = w * 0.58f,
                RadiusY = h * 0.56f
            },
            stops);
        context.FillRectangle(new Rect(0, 0, w, h), grad);
    }

    private void DrawBackgroundSilkP0(
        ID2D1DeviceContext context,
        IReadOnlyList<WebBackgroundThread> threads,
        float w,
        float h,
        ScenePalette pal,
        double t,
        bool reducedMotion,
        float alpha)
    {
        if (threads.Count == 0 || alpha <= 0.01f) return;

        // Silky multi-pass soft-focus gossamer strands + bokeh dew drops directly on context (100% deterministic, zero cross-context D2D1 hazard!)
        for (int i = 0; i < threads.Count; i++)
        {
            WebBackgroundThread bt = threads[i];
            float sway = reducedMotion ? 0f : MathF.Sin((float)(t * 0.75) + bt.PhaseSeed) * h * 0.018f;
            Vector2 p1 = bt.P1 + new Vector2(0f, sway);

            DrawQuadSilkCurve(context, bt.P0, p1, bt.P2, pal.Accent2.ToColor4(alpha * 0.14f), bt.WidthDip * 6.5f);
            DrawQuadSilkCurve(context, bt.P0, p1, bt.P2, pal.Accent2.ToColor4(alpha * 0.24f), bt.WidthDip * 3.2f);
            DrawQuadSilkCurve(context, bt.P0, p1, bt.P2, pal.Accent2.ToColor4(alpha * 0.38f), bt.WidthDip * 1.4f);

            Vector2 mid = BranchesTreePlanner.EvalQuad(bt.P0, p1, bt.P2, 0.45f + (i % 2) * 0.16f);
            DrawGlowHalo(context, mid, bt.WidthDip * 6.0f, pal.Accent2, pal.Accent2, alpha * 0.42f);
        }
    }

    private void DrawSpiralCaptureThread(
        ID2D1DeviceContext context,
        WebPhrasePlan plan,
        Vector2 hub,
        ScenePalette pal,
        double t,
        float slackFactor,
        float shockwaveProgress,
        float drop,
        bool reducedMotion,
        float h,
        float pxScale,
        float masterAlpha)
    {
        // True continuous open Archimedean/organic spiral capture thread (monotonically advancing radius per spoke step,
        // with organic pitch wobble so it NEVER reads as closed concentric polygon rings!)
        int spokeCount = plan.SpokeCount;
        int totalSteps = (int)MathF.Round(plan.SpiralTurns * spokeCount);
        if (totalSteps <= 2) return;

        float rMin = 0.14f;
        float rMax = 0.91f;

        for (int step = 1; step < totalSteps; step++)
        {
            float base0 = rMin + ((float)step / totalSteps) * (rMax - rMin);
            float base1 = rMin + ((float)(step + 1) / totalSteps) * (rMax - rMin);
            // Gentle organic radial spiral wobble (stays monotonically outward on average)
            float frac0 = Math.Clamp(base0 + 0.020f * MathF.Sin(step * 1.37f + plan.Spokes[0].PhaseSeed), 0.12f, 0.94f);
            float frac1 = Math.Clamp(base1 + 0.020f * MathF.Sin((step + 1) * 1.37f + plan.Spokes[0].PhaseSeed), 0.14f, 0.95f);

            int spIdx0 = step % spokeCount;
            int spIdx1 = (step + 1) % spokeCount;

            WebSpokePlan sp0 = plan.Spokes[spIdx0];
            WebSpokePlan sp1 = plan.Spokes[spIdx1];

            Vector2 a = WebPhysicsPlanner.EvaluateSilkSpokePoint(
                hub, in sp0, frac0, t, _spokePluckAgeScratch[spIdx0], slackFactor, shockwaveProgress, drop, reducedMotion, h);
            Vector2 b = WebPhysicsPlanner.EvaluateSilkSpokePoint(
                hub, in sp1, frac1, t, _spokePluckAgeScratch[spIdx1], slackFactor, shockwaveProgress, drop, reducedMotion, h);

            Vector2 mid = (a + b) * 0.5f;
            float sag = plan.SpiralSagFactor * (1f + slackFactor * 0.65f);
            Vector2 ctrl = Vector2.Lerp(mid, hub, sag) + new Vector2(0f, Vector2.Distance(a, b) * (0.09f + slackFactor * 0.06f));

            // Soft wide multi-ring Verlet shockwave ripple (spreads softly across 2-3 rings instead of a hard outer border!)
            bool nearActive = _spokeActiveScratch[spIdx0] || _spokeActiveScratch[spIdx1];
            float waveBoost = 0f;
            if (drop > 0.05f)
            {
                float ringCenter = 0.35f + 0.48f * Math.Clamp(shockwaveProgress, 0f, 1f);
                float dWave = MathF.Abs((frac0 + frac1) * 0.5f - ringCenter);
                waveBoost = MathF.Exp(-dWave * dWave * 7.5f) * drop;
            }

            RgbaColor mutedSilk = RgbaColor.FromHex("#95A6C8");
            float segAlpha = Math.Clamp(((nearActive ? 0.56f : 0.28f) + waveBoost * 0.54f) * masterAlpha, 0f, 1f);
            RgbaColor segCol = waveBoost > 0.08f
                ? RgbaColor.Lerp(pal.Accent2, pal.Glow1, Math.Min(1f, waveBoost * 1.25f))
                : (nearActive ? RgbaColor.Lerp(mutedSilk, pal.Accent2, 0.55f) : mutedSilk);

            float strokeW = ((nearActive ? 1.20f : 0.85f) + waveBoost * 1.45f) * pxScale;
            DrawQuadSilkCurve(context, a, ctrl, b, segCol.ToColor4(segAlpha), strokeW);
        }
    }

    private void DrawSilkSpokes(
        ID2D1DeviceContext context,
        in ClassicPhraseView phrase,
        WebPhrasePlan plan,
        Vector2 hub,
        ScenePalette pal,
        int activeIdx,
        double t,
        float slackFactor,
        float shockwaveProgress,
        float drop,
        bool reducedMotion,
        float h,
        float pxScale,
        float masterAlpha)
    {
        for (int s = 0; s < plan.Spokes.Count; s++)
        {
            WebSpokePlan sp = plan.Spokes[s];
            bool isActiveSpoke = _spokeActiveScratch[s];
            float pluckAge = _spokePluckAgeScratch[s];

            RgbaColor mutedSilk = RgbaColor.FromHex("#95A6C8");
            float spokeAlpha = (isActiveSpoke ? 0.92f : (pluckAge >= 0f ? 0.54f : 0.28f)) * masterAlpha;
            RgbaColor spokeCol = isActiveSpoke
                ? RgbaColor.Lerp(pal.Accent2, pal.Glow1, 0.55f + drop * 0.35f)
                : mutedSilk;
            float strokeW = (isActiveSpoke ? 1.75f : 1.05f) * pxScale;

            const int SubSteps = 10;
            Vector2 prev = WebPhysicsPlanner.EvaluateSilkSpokePoint(hub, in sp, 0f, t, pluckAge, slackFactor, shockwaveProgress, drop, reducedMotion, h);
            _brush!.Color = spokeCol.ToColor4(spokeAlpha);

            for (int k = 1; k <= SubSteps; k++)
            {
                float u = (float)k / SubSteps;
                Vector2 next = WebPhysicsPlanner.EvaluateSilkSpokePoint(hub, in sp, u, t, pluckAge, slackFactor, shockwaveProgress, drop, reducedMotion, h);
                context.DrawLine(prev, next, _brush, strokeW, _roundStroke);
                prev = next;
            }

            // Bible S8: as a word is sung, a luminous light pulse travels along its strand to the web!
            if (isActiveSpoke && pluckAge >= 0f)
            {
                float pulseU = Math.Clamp(pluckAge / 0.55f, 0f, 1f);
                if (pulseU > 0.02f && pulseU < 0.99f)
                {
                    Vector2 pulsePos = WebPhysicsPlanner.EvaluateSilkSpokePoint(hub, in sp, pulseU, t, pluckAge, slackFactor, shockwaveProgress, drop, reducedMotion, h);
                    float pulseR = (10f + drop * 8f) * pxScale;
                    DrawGlowHalo(context, pulsePos, pulseR, pal.Glow1, pal.Accent2, 0.88f * (1f - pulseU * 0.45f) * masterAlpha);
                }
            }
        }

        // Delicate moonlit silk hub knot (unless lone breakdown strand)
        if (!plan.IsLoneStrandBreakdown)
        {
            DrawGlowHalo(context, hub, 14f * pxScale, pal.Glow1, pal.Accent2, 0.42f * masterAlpha);
            _brush!.Color = pal.Glow1.ToColor4(0.75f * masterAlpha);
            context.FillEllipse(new Ellipse(hub, 2.6f * pxScale, 2.6f * pxScale), _brush);
        }
    }

    private void DrawDewDropsAndStrandLabels(
        ID2D1DeviceContext context,
        TextLayoutCache textCache,
        in SceneFrameState state,
        in ClassicPhraseView phrase,
        WebPhrasePlan plan,
        Vector2 hub,
        ScenePalette pal,
        int activeIdx,
        double t,
        float slackFactor,
        float shockwaveProgress,
        float drop,
        bool isBreakdown,
        bool isOutro,
        float w,
        float h,
        float pxScale,
        float masterAlpha)
    {
        _placedLabelsScratch.Clear();
        float textScale = Math.Clamp(state.TextSizeScale, 0.65f, 1.65f);
        float safeX = w * 0.085f;
        float safeY = h * 0.110f;
        bool isDropHeroSolo = drop > 0.20f && activeIdx == 0;
        float hubKeepoutR = MathF.Min(w, h) * 0.14f;

        // Pass A: Solve all collision-free, hub-clear label rectangles FIRST
        var resolvedLabels = new List<(int WordIdx, IDWriteTextLayout Layout, TextMeasurement Metrics, Vector2 Center, float Angle, float FontSize, float Alpha, bool IsActive)>(activeIdx + 1);

        for (int pass = 0; pass < 2; pass++)
        {
            for (int i = activeIdx; i >= 0; i--)
            {
                if (i >= plan.WordBindings.Count) continue;
                bool isActive = i == activeIdx;
                if ((pass == 0 && !isActive) || (pass == 1 && isActive)) continue;

                WebWordBinding b = plan.WordBindings[i];
                WebSpokePlan sp = plan.Spokes[b.SpokeIndex];
                ClassicWordCue cue = phrase.Words[i];
                int age = activeIdx - i;

                float entry = ClassicSceneTimingHelper.ComputeWordEntryProgress(in cue, t, 0.18f, state.ReducedMotion);
                if (isActive) entry = Math.Max(0.92f, entry); // Keeps K06 "tonight" & K11 "Afterlight" razor-bright at cue start!
                if (entry <= 0.02f) continue;

                bool useHeroFont = b.Tier >= TypeTier.T2_Medium || isActive || isBreakdown;
                string family = useHeroFont ? HeroFontFamily : SupportingFontFamily;
                FontWeight weight = useHeroFont ? FontWeight.Normal : FontWeight.Medium;
                FontStyle fontStyle = (isBreakdown || (useHeroFont && (b.Tier == TypeTier.T4_Hero || isActive)))
                    ? FontStyle.Italic
                    : FontStyle.Normal;

                // Enforced 4x-5x scale contrast: Instrument Serif hero (15-18%) vs Inter Tight 500 function words (2.9%)
                float tierFrac = b.Tier switch
                {
                    TypeTier.T4_Hero => isBreakdown ? 0.142f : (0.152f + drop * 0.032f),
                    TypeTier.T3_Large => 0.092f + drop * 0.015f,
                    TypeTier.T2_Medium => 0.056f,
                    _ => 0.029f
                };
                if (isActive && isDropHeroSolo)
                {
                    tierFrac = Math.Max(tierFrac, 0.168f + drop * 0.025f);
                }
                else if (isActive && b.Tier < TypeTier.T3_Large)
                {
                    tierFrac = Math.Max(tierFrac, 0.088f + drop * 0.020f);
                }

                float fontSize = Math.Clamp(h * tierFrac * textScale, 17f, h * 0.20f);
                (IDWriteTextLayout layout, TextMeasurement m) = ShipSceneRenderer.MeasureClampedSingleLine(
                    textCache, cue.Text, family, fontSize, isActive ? w * 0.60f : w * 0.36f, weight, fontStyle);

                Vector2 nodePos = WebPhysicsPlanner.EvaluateSilkSpokePoint(
                    hub, in sp, b.RadialFraction, t, _spokePluckAgeScratch[b.SpokeIndex],
                    slackFactor, shockwaveProgress, drop, state.ReducedMotion, h);

                Vector2 perp = new(-sp.Direction.Y, sp.Direction.X);
                if (perp.Y > 0f) perp = -perp;
                float perpClearance = m.HeightDip * 0.72f + 14f;

                Vector2 labelCenter;
                float drawAngle = b.LabelAngleRad;
                if (isBreakdown)
                {
                    labelCenter = new Vector2(w * 0.50f, nodePos.Y - m.HeightDip * 0.75f);
                }
                else if (isActive && isDropHeroSolo)
                {
                    labelCenter = new Vector2(w * 0.50f, h * 0.44f);
                    drawAngle = Math.Clamp(b.LabelAngleRad * 0.42f, -0.14f, 0.14f);
                }
                else
                {
                    labelCenter = nodePos + perp * perpClearance;
                    // Push cleanly away from central hub if too close (fixes K03 "When" sitting on hub!)
                    Vector2 fromHub = labelCenter - hub;
                    float distHub = fromHub.Length();
                    if (distHub < hubKeepoutR)
                    {
                        Vector2 pushDir = distHub > 1f ? fromHub / distHub : sp.Direction;
                        labelCenter = hub + pushDir * (hubKeepoutR + m.HeightDip * 0.45f);
                    }
                }

                float cx = Math.Clamp(labelCenter.X, safeX + m.WidthDip * 0.5f, Math.Max(safeX + m.WidthDip * 0.5f, w - safeX - m.WidthDip * 0.5f));
                float cy = Math.Clamp(labelCenter.Y, safeY + m.HeightDip * 0.5f, Math.Max(safeY + m.HeightDip * 0.5f, h - safeY - m.HeightDip * 0.5f));

                Rect aabb = new(cx - m.WidthDip * 0.5f - 10f, cy - m.HeightDip * 0.5f - 6f, m.WidthDip + 20f, m.HeightDip + 12f);
                for (int attempt = 0; attempt < 10; attempt++)
                {
                    bool hit = false;
                    for (int k = 0; k < _placedLabelsScratch.Count; k++)
                    {
                        if (BranchesSceneRenderer.RectsOverlap(aabb, _placedLabelsScratch[k]))
                        {
                            hit = true;
                            break;
                        }
                    }
                    if (!hit) break;

                    float dy = (attempt % 2 == 0 ? -1f : 1f) * ((attempt / 2 + 1) * (m.HeightDip * 0.88f + 6f));
                    float ncy = Math.Clamp(cy + dy, safeY + m.HeightDip * 0.5f, Math.Max(safeY + m.HeightDip * 0.5f, h - safeY - m.HeightDip * 0.5f));
                    aabb = new Rect(cx - m.WidthDip * 0.5f - 10f, ncy - m.HeightDip * 0.5f - 6f, m.WidthDip + 20f, m.HeightDip + 12f);
                }

                _placedLabelsScratch.Add(aabb);
                Vector2 finalCenter = new(aabb.X + aabb.Width * 0.5f, aabb.Y + aabb.Height * 0.5f);

                float textAlpha = (isActive
                    ? 1.0f
                    : Math.Max(0.46f, (isOutro ? 0.60f : 0.74f) - age * 0.055f)) * entry * masterAlpha;

                resolvedLabels.Add((i, layout, m, finalCenter, drawAngle, fontSize, textAlpha, isActive));
            }
        }

        // Pass B: Draw dew drops, automatically dimming any 4-point star glint that sits behind a text label!
        for (int i = 0; i < plan.DewDrops.Count; i++)
        {
            WebDewDropPlan dd = plan.DewDrops[i];
            WebSpokePlan sp = plan.Spokes[dd.SpokeIndex];
            Vector2 pos = WebPhysicsPlanner.EvaluateSilkSpokePoint(
                hub, in sp, dd.RadialFraction, t, _spokePluckAgeScratch[dd.SpokeIndex],
                slackFactor, shockwaveProgress, drop, state.ReducedMotion, h);

            bool behindText = false;
            for (int k = 0; k < _placedLabelsScratch.Count; k++)
            {
                Rect r = _placedLabelsScratch[k];
                if (pos.X >= r.Left - 14f && pos.X <= r.Right + 14f && pos.Y >= r.Top - 14f && pos.Y <= r.Bottom + 14f)
                {
                    behindText = true;
                    break;
                }
            }

            bool onActiveSpoke = _spokeActiveScratch[dd.SpokeIndex];
            float shimmer = 0.72f + 0.28f * MathF.Sin((float)(t * 2.1) + dd.PhaseSeed);
            float flash = drop > 0.08f
                ? Math.Clamp(drop * (0.75f + 0.25f * shimmer), 0f, 1f)
                : (onActiveSpoke && dd.IsWordNode ? 0.55f : 0.08f);

            if (behindText)
            {
                flash *= 0.15f; // Suppress star spikes behind text glyphs!
            }

            float alpha = (dd.IsWordNode || onActiveSpoke ? 0.95f : 0.72f) * (behindText ? 0.55f : 1.0f) * masterAlpha;
            DrawSingleDewDrop(context, pos, dd.RadiusDip * (1f + drop * 0.22f), pal, alpha, flash);
        }

        // Pass C: Draw strand-aligned labels on top (supporting words first, active hero last)
        Matrix3x2 prevTransform = context.Transform;
        for (int idx = resolvedLabels.Count - 1; idx >= 0; idx--)
        {
            var item = resolvedLabels[idx];
            context.Transform = Matrix3x2.CreateRotation(item.Angle) * Matrix3x2.CreateTranslation(item.Center) * prevTransform;

            float rx = item.Metrics.WidthDip * 0.66f + item.FontSize * 0.48f;
            float ry = item.Metrics.HeightDip * 0.80f + item.FontSize * 0.34f;
            _stopScratch3[0] = new GradientStop(0.0f, new Color4(0.01f, 0.02f, 0.05f, (item.IsActive ? 0.72f : 0.48f) * item.Alpha));
            _stopScratch3[1] = new GradientStop(0.58f, pal.Accent2.ToColor4((item.IsActive ? (0.18f + drop * 0.16f) : 0.04f) * item.Alpha));
            _stopScratch3[2] = new GradientStop(1.0f, new Color4(0f, 0f, 0f, 0f));
            using (ID2D1GradientStopCollection stops = context.CreateGradientStopCollection(_stopScratch3))
            using (ID2D1RadialGradientBrush cushion = context.CreateRadialGradientBrush(
                new RadialGradientBrushProperties { Center = Vector2.Zero, RadiusX = rx, RadiusY = ry }, stops))
            {
                context.FillEllipse(new Ellipse(Vector2.Zero, rx, ry), cushion);
            }

            RgbaColor ink = item.IsActive
                ? RgbaColor.FromHex("#FFFFFF")
                : RgbaColor.FromHex("#9EB2D4");

            _brush!.Color = ink.ToColor4(item.Alpha);
            context.DrawTextLayout(new Vector2(-item.Metrics.WidthDip * 0.5f, -item.Metrics.HeightDip * 0.5f), item.Layout, _brush, DrawTextOptions.None);
        }

        context.Transform = prevTransform;
    }

    private void DrawSingleDewDrop(
        ID2D1DeviceContext context,
        Vector2 center,
        float radius,
        ScenePalette pal,
        float alpha,
        float flashStrength)
    {
        if (radius <= 0.8f || alpha <= 0.01f) return;

        // Soft lunar halo
        float haloR = radius * (2.8f + flashStrength * 2.6f);
        DrawGlowHalo(context, center, haloR, pal.Glow1, pal.Accent2, (0.34f + flashStrength * 0.45f) * alpha);

        // Translucent moonlit glass bead body
        _stopScratch3[0] = new GradientStop(0.0f, pal.Glow1.ToColor4(0.85f * alpha));
        _stopScratch3[1] = new GradientStop(0.55f, pal.Accent2.ToColor4(0.52f * alpha));
        _stopScratch3[2] = new GradientStop(1.0f, RgbaColor.FromHex("#1A2848").ToColor4(0.35f * alpha));

        using ID2D1GradientStopCollection stops = context.CreateGradientStopCollection(_stopScratch3);
        using ID2D1RadialGradientBrush bead = context.CreateRadialGradientBrush(
            new RadialGradientBrushProperties
            {
                Center = center,
                GradientOriginOffset = new Vector2(-radius * 0.30f, -radius * 0.30f),
                RadiusX = radius,
                RadiusY = radius
            },
            stops);
        context.FillEllipse(new Ellipse(center, radius, radius), bead);

        // Crisp upper-left white specular glint pinpoint
        _brush!.Color = new Color4(1f, 1f, 1f, Math.Min(1f, 0.95f * alpha));
        context.FillEllipse(new Ellipse(center + new Vector2(-radius * 0.32f, -radius * 0.32f), radius * 0.28f, radius * 0.28f), _brush);

        // 4-point diamond star-glint flash on active word nodes & ALL dew drops during drops!
        if (flashStrength > 0.22f)
        {
            float spikeL = radius * (2.2f + flashStrength * 3.4f);
            float spikeW = Math.Max(0.85f, radius * 0.16f);
            _brush.Color = new Color4(0.95f, 0.98f, 1f, Math.Min(1f, flashStrength * 0.90f * alpha));
            context.DrawLine(center - new Vector2(spikeL, 0f), center + new Vector2(spikeL, 0f), _brush, spikeW, _roundStroke);
            context.DrawLine(center - new Vector2(0f, spikeL), center + new Vector2(0f, spikeL), _brush, spikeW, _roundStroke);
        }
    }

    private void DrawQuadSilkCurve(ID2D1DeviceContext context, Vector2 p0, Vector2 p1, Vector2 p2, Color4 color, float strokeWidth)
    {
        if (color.A <= 0.006f) return;
        _brush!.Color = color;
        const int Steps = 7;
        Vector2 prev = p0;
        for (int s = 1; s <= Steps; s++)
        {
            Vector2 next = BranchesTreePlanner.EvalQuad(p0, p1, p2, (float)s / Steps);
            context.DrawLine(prev, next, _brush, strokeWidth, _roundStroke);
            prev = next;
        }
    }

    private void DrawGlowHalo(ID2D1DeviceContext context, Vector2 center, float radius, RgbaColor core, RgbaColor outer, float alpha)
    {
        if (radius <= 0.5f || alpha <= 0.01f) return;
        _stopScratch3[0] = new GradientStop(0.0f, core.ToColor4(alpha));
        _stopScratch3[1] = new GradientStop(0.45f, outer.ToColor4(alpha * 0.42f));
        _stopScratch3[2] = new GradientStop(1.0f, new Color4(0f, 0f, 0f, 0f));
        using ID2D1GradientStopCollection stops = context.CreateGradientStopCollection(_stopScratch3);
        using ID2D1RadialGradientBrush grad = context.CreateRadialGradientBrush(
            new RadialGradientBrushProperties { Center = center, RadiusX = radius, RadiusY = radius }, stops);
        context.FillEllipse(new Ellipse(center, radius, radius), grad);
    }

    private static ScenePalette ApplyMoonlitPalette(ScenePalette basePal, SongSection section, float drop)
    {
        RgbaColor moonSilver = RgbaColor.FromHex("#F2F6FF");
        RgbaColor moonBlue = drop > 0.3f
            ? RgbaColor.FromHex("#8FD4FF")
            : section switch
            {
                SongSection.PreChorus => RgbaColor.FromHex("#B0B8FF"),
                SongSection.Bridge => RgbaColor.FromHex("#9CB4E0"),
                _ => RgbaColor.FromHex("#BFD0FF")
            };

        return basePal with
        {
            Ink = moonSilver,
            Accent2 = RgbaColor.Lerp(basePal.Accent2, moonBlue, 0.65f),
            Glow1 = RgbaColor.Lerp(basePal.Glow1, RgbaColor.FromHex("#FFFFFF"), 0.55f)
        };
    }

    private WebPhrasePlan GetOrBuildPlan(in ClassicPhraseView phrase, uint songSeed, float w, float h, SongSection section)
    {
        var key = new WebCacheKey(songSeed, phrase.LineIndex, phrase.Words.Count, (int)MathF.Round(w), (int)MathF.Round(h), section);
        if (_cachedPlan is not null && _cachedKey == key)
        {
            return _cachedPlan.Value;
        }

        WebPhrasePlan built = WebPhysicsPlanner.Build(in phrase, songSeed, w, h, section);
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
        _roundStroke?.Dispose();
        _roundStroke = null;
        _p0Blur?.Dispose();
        _p0Blur = null;
        _p0Bmp?.Dispose();
        _p0Bmp = null;
        _p0Ctx?.Dispose();
        _p0Ctx = null;
        _p0W = 0;
        _p0H = 0;
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        ReleaseDeviceResources();
    }

    private readonly record struct WebCacheKey(uint SongSeed, int LineIndex, int WordCount, int W, int H, SongSection Section);
}
