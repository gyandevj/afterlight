using System.Numerics;
using Afterlight.Core;
using Afterlight.Rendering.Text;
using Vortice.Direct2D1;
using Vortice.DirectWrite;
using Vortice.Mathematics;

namespace Afterlight.Rendering.Scenes.Constellation;

/// <summary>
/// Flagship Constellation lyric scene renderer:
/// - Calibrated normalized layout and deterministic seeded astronomical paths per phrase.
/// - Crisp 4-point concave diamond stars; ONLY the active star carries a dusty-rose disc,
///   delicate thin circular ring, and soft outer radial-gradient halo.
/// - Hairline antialiased graphite connectors (~1.0-1.2 physical px at 1080p) traced on cue.
/// - Dominant semibold hero word (~4x secondary annotation height) that shrinks smoothly
///   into a crisp small annotation on its star as the next word arrives.
/// - Vocal-gap dimming and clean 180-300ms dissipation so new phrases begin in open black.
/// </summary>
public sealed class ConstellationSceneRenderer : ISceneRenderer, IDisposable
{
    private readonly ConstellationStarGeometry _starGeometry = new();
    private PlanCacheKey _cachedKey;
    private IReadOnlyList<ConstellationPhrasePlan>? _cachedPlans;

    public StyleId StyleId => StyleId.Constellation;
    public string DisplayName => "Constellation";
    public string FamilyName => "Classic";
    public string Description => "Words chart an irregular star path across open black with a rose-haloed active star.";
    public bool PreservesCuratedPalette => false;

    public void Render(
        ID2D1DeviceContext context,
        IDWriteFactory writeFactory,
        TextLayoutCache textCache,
        in SceneFrameState state)
    {
        if (state.Document.Lines.Count == 0 ||
            state.Document.Precision == TimingPrecision.Instrumental ||
            state.WidthDip <= 4f ||
            state.HeightDip <= 4f)
        {
            return;
        }

        textCache.SyncFrameContext(state.DpiScale, state.FontFamilyName);

        IReadOnlyList<ConstellationPhrasePlan> phrases = GetOrBuildPlans(textCache, in state);
        if (phrases.Count == 0)
        {
            return;
        }

        bool isPlainText = state.Document.Precision == TimingPrecision.PlainText;
        if (isPlainText)
        {
            RenderStaticPlainTextPhrase(context, textCache, phrases[0], in state);
            return;
        }

        double t = state.TimeSeconds;
        for (int i = 0; i < phrases.Count; i++)
        {
            ConstellationPhrasePlan phrase = phrases[i];
            if (t < phrase.StartSeconds - 0.02 || t > phrase.DissipateEndSeconds + 0.01)
            {
                continue;
            }

            RenderTimedPhrase(context, textCache, phrase, in state);
        }
    }

    private void RenderTimedPhrase(
        ID2D1DeviceContext context,
        TextLayoutCache textCache,
        ConstellationPhrasePlan phrase,
        in SceneFrameState state)
    {
        IReadOnlyList<ConstellationNodePlan> nodes = phrase.Nodes;
        if (nodes.Count == 0)
        {
            return;
        }

        double t = state.TimeSeconds;
        bool reducedMotion = state.ReducedMotion;

        // Compute phrase-level vocal-gap dimming & clean 180-300ms dissipation factor
        float phraseAlpha = 1f;
        float postPhraseShrink = 0f;
        float postPhraseHaloExtinguish = 0f;

        if (t > phrase.EndSeconds)
        {
            // Extinguish active rose ring/halo within ~55ms of phrase end and settle the final hero word
            // into its small annotation within ~125ms so one beat later (e.g. t=6.95s after 6.80s)
            // it is already a crisp small label on its tiny 4-point star!
            double haloEndDur = reducedMotion ? 0.02 : 0.055;
            double gapShrinkDur = reducedMotion ? 0.04 : 0.125;
            postPhraseHaloExtinguish = SmoothStep01((float)((t - phrase.EndSeconds) / haloEndDur));
            postPhraseShrink = SmoothStep01((float)((t - phrase.EndSeconds) / gapShrinkDur));

            bool hasVocalGapHold = phrase.HoldDimUntilSeconds > phrase.EndSeconds + 0.10;
            if (hasVocalGapHold)
            {
                phraseAlpha = Lerp(1f, 0.42f, postPhraseShrink);
            }

            if (t >= phrase.DissipateStartSeconds)
            {
                double dissDur = Math.Max(0.06, phrase.DissipateEndSeconds - phrase.DissipateStartSeconds);
                float dissEase = SmoothStep01((float)((t - phrase.DissipateStartSeconds) / dissDur));
                phraseAlpha *= (1f - dissEase);
            }
        }
        else if (t >= phrase.DissipateStartSeconds)
        {
            // Entering pre-boundary dissipation on back-to-back phrases: extinguish halo rapidly & shrink cleanly
            double dissDur = Math.Max(0.06, phrase.DissipateEndSeconds - phrase.DissipateStartSeconds);
            float dissEase = SmoothStep01((float)((t - phrase.DissipateStartSeconds) / dissDur));
            double haloDissDur = reducedMotion ? 0.02 : Math.Min(0.055, dissDur * 0.45);
            postPhraseHaloExtinguish = SmoothStep01((float)((t - phrase.DissipateStartSeconds) / haloDissDur));
            postPhraseShrink = dissEase;
            phraseAlpha *= (1f - dissEase);
        }

        if (phraseAlpha <= 0.003f)
        {
            return;
        }

        // Determine highest revealed word index at current timestamp
        int activeIndex = -1;
        for (int i = 0; i < nodes.Count; i++)
        {
            if (t >= nodes[i].StartSeconds)
            {
                activeIndex = i;
            }
            else
            {
                break;
            }
        }

        if (activeIndex < 0)
        {
            return;
        }

        // Resolve Constellation color roles from active PalettePreset (matching measured #6 targets)
        ConstellationPaletteColors colors = ResolveColors(state.Palette);

        // Precompute per-node animation state [0..activeIndex] so connectors, stars, and labels
        // coordinate their radii and fades seamlessly.
        Span<NodeAnimState> anim = activeIndex < 32
            ? stackalloc NodeAnimState[activeIndex + 1]
            : new NodeAnimState[activeIndex + 1];

        for (int i = 0; i <= activeIndex; i++)
        {
            ConstellationNodePlan node = nodes[i];
            double nextCue = i + 1 < nodes.Count ? nodes[i + 1].StartSeconds : phrase.EndSeconds;
            double window = Math.Max(0.08, nextCue - node.StartSeconds);

            // Connector trace duration: 100-200ms, shortened automatically for rapid words
            double traceDur = i == 0 || reducedMotion
                ? 0.001
                : Math.Clamp(window * 0.40, 0.065, 0.185);
            float traceProgress = i == 0
                ? 1f
                : EaseOutCubic((float)Math.Clamp((t - node.StartSeconds) / traceDur, 0.0, 1.0));

            // Overlap star arrival & hero word settle with the back half of the connector trace
            // (~75% traced under EaseOutCubic when star blooms, so destination stars never pop up disconnected!)
            double starDelay = i == 0 || reducedMotion ? 0.0 : traceDur * 0.38;
            double starRiseDur = reducedMotion ? 0.06 : Math.Clamp(window * 0.28, 0.055, 0.120);
            float starAppear = EaseOutCubic((float)Math.Clamp((t - (node.StartSeconds + starDelay)) / starRiseDur, 0.0, 1.0));

            double wordDelay = i == 0 || reducedMotion ? 0.0 : traceDur * 0.36;
            double wordSettleDur = reducedMotion ? 0.06 : Math.Clamp(window * 0.30, 0.055, 0.135);
            float wordAppear = EaseOutCubic((float)Math.Clamp((t - (node.StartSeconds + wordDelay)) / wordSettleDur, 0.0, 1.0));

            // Shrink transition (0 = full hero word + active rose star, 1 = settled small annotation + tiny pale star).
            // Critically: extinguish the previous star's rose disc/ring/halo rapidly (~55ms) as soon as the next word cues
            // so ONLY the single active star displays the rose halo/ring while its former hero word shrinks smoothly!
            float shrinkProgress;
            float haloExtinguishProgress;
            if (i < activeIndex)
            {
                double shrinkStart = nodes[i + 1].StartSeconds;
                double nextWindow = i + 2 < nodes.Count
                    ? Math.Max(0.08, nodes[i + 2].StartSeconds - shrinkStart)
                    : Math.Max(0.18, phrase.EndSeconds - shrinkStart);
                double shrinkDur = reducedMotion ? 0.05 : Math.Clamp(nextWindow * 0.46, 0.095, 0.200);
                double haloFadeDur = reducedMotion ? 0.02 : Math.Min(0.055, shrinkDur * 0.35);
                shrinkProgress = SmoothStep01((float)((t - shrinkStart) / shrinkDur));
                haloExtinguishProgress = SmoothStep01((float)((t - shrinkStart) / haloFadeDur));
            }
            else
            {
                // Currently latest word: stays hero until post-phrase / dissipation transition
                shrinkProgress = postPhraseShrink;
                haloExtinguishProgress = postPhraseHaloExtinguish;
            }

            float activeStarBlend = starAppear * (1f - haloExtinguishProgress);
            float starSizeShrink = MathF.Max(shrinkProgress, haloExtinguishProgress * 0.85f);
            float currentStarRadius = Lerp(node.ActiveStarRadiusDip, node.InactiveStarRadiusDip, starSizeShrink);
            if (!reducedMotion && starAppear < 1f)
            {
                currentStarRadius *= Lerp(0.62f, 1.0f, starAppear);
            }

            float trimRadius = Lerp(node.ActiveRingRadiusDip * 1.02f, node.InactiveStarRadiusDip * 0.45f, haloExtinguishProgress);

            anim[i] = new NodeAnimState(
                TraceProgress: traceProgress,
                StarAppear: starAppear,
                WordAppear: wordAppear,
                ShrinkProgress: shrinkProgress,
                ActiveStarBlend: activeStarBlend,
                CurrentStarRadiusDip: currentStarRadius,
                ConnectorTrimRadiusDip: trimRadius);
        }

        // 1. Draw antialiased hairline graphite connectors (~1.1-1.2 physical px at 1080p)
        float safeDpi = MathF.Max(0.5f, state.DpiScale);
        float targetPhysicalPx = Math.Clamp(state.HeightDip * safeDpi / 1080f * 1.18f, 0.90f, 1.35f);
        float connectorWidthDip = targetPhysicalPx / safeDpi;

        AntialiasMode prevAa = context.AntialiasMode;
        context.AntialiasMode = AntialiasMode.PerPrimitive;
        try
        {
            using (ID2D1SolidColorBrush lineBrush = context.CreateSolidColorBrush(
                colors.Connector.ToColor4(phraseAlpha)))
            {
                for (int i = 1; i <= activeIndex; i++)
                {
                    float trace = anim[i].TraceProgress;
                    if (trace <= 0.005f)
                    {
                        continue;
                    }

                    Vector2 p0 = nodes[i - 1].StarDip;
                    Vector2 p1 = nodes[i].StarDip;
                    Vector2 delta = p1 - p0;
                    float segLen = delta.Length();
                    if (segLen <= 1.5f)
                    {
                        continue;
                    }

                    Vector2 dir = delta / segLen;
                    float startTrim = MathF.Min(segLen * 0.35f, anim[i - 1].ConnectorTrimRadiusDip);
                    float endTrim = MathF.Min(segLen * 0.35f, anim[i].ConnectorTrimRadiusDip * anim[i].StarAppear);
                    float drawableLen = segLen - startTrim - endTrim;
                    if (drawableLen <= 0.5f)
                    {
                        continue;
                    }

                    Vector2 drawStart = p0 + dir * startTrim;
                    Vector2 drawEnd = drawStart + dir * (drawableLen * trace);
                    context.DrawLine(drawStart, drawEnd, lineBrush, connectorWidthDip);
                }
            }

            // 2. Draw stars (inactive tiny crisp 4-point diamonds first, active rose-halo star on top)
            for (int i = 0; i <= activeIndex; i++)
            {
                if (anim[i].StarAppear <= 0.004f)
                {
                    continue;
                }

                ConstellationNodePlan node = nodes[i];
                // Subtle audio-reactive shimmer on the active halo only when playing & not reduced motion
                float audioBoost = !reducedMotion && anim[i].ActiveStarBlend > 0.2f
                    ? 1f + state.AudioTransient * 0.10f
                    : 1f;

                _starGeometry.DrawStar(
                    context,
                    center: node.StarDip,
                    starRadiusDip: node.InactiveStarRadiusDip > 0f ? anim[i].CurrentStarRadiusDip : 5f,
                    ringRadiusDip: node.ActiveRingRadiusDip * audioBoost,
                    activeBlend: anim[i].ActiveStarBlend,
                    masterAlpha: anim[i].StarAppear * phraseAlpha,
                    activeCoreColor: colors.ActiveStarCore.ToColor4(),
                    inactiveCoreColor: colors.InactiveStarCore.ToColor4(),
                    discColor: colors.ActiveDisc.ToColor4(),
                    ringColor: colors.ActiveRing.ToColor4(),
                    haloColor: colors.ActiveHalo.ToColor4());
            }

            // 3. Draw labels (settled small annotations, smoothly shrinking transitions, and crisp hero word)
            for (int i = 0; i <= activeIndex; i++)
            {
                if (anim[i].WordAppear <= 0.004f)
                {
                    continue;
                }

                DrawWordNode(context, textCache, nodes[i], anim[i], colors, state.FontFamilyName, phraseAlpha, reducedMotion);
            }
        }
        finally
        {
            context.AntialiasMode = prevAa;
        }
    }

    private static void DrawWordNode(
        ID2D1DeviceContext context,
        TextLayoutCache textCache,
        in ConstellationNodePlan node,
        in NodeAnimState anim,
        in ConstellationPaletteColors colors,
        string fontFamilyName,
        float phraseAlpha,
        bool reducedMotion)
    {
        float shrink = anim.ShrinkProgress;
        float appear = anim.WordAppear;

        // Case A: Fully settled small annotation -> draw pixel-snapped SmallLayout directly for maximum crispness
        if (shrink >= 0.995f)
        {
            IDWriteTextLayout smallLayout = textCache.GetOrCreateLayout(
                node.Text,
                fontFamilyName,
                node.SmallFontSizeDip,
                maxWidthDip: node.SmallMetrics.WidthDip + 16f,
                maxHeightDip: node.SmallMetrics.HeightDip + 16f,
                fontWeight: FontWeight.Medium,
                wordWrapping: WordWrapping.NoWrap);

            using ID2D1SolidColorBrush smallBrush = context.CreateSolidColorBrush(
                colors.SmallText.ToColor4(appear * phraseAlpha));
            context.DrawTextLayout(node.SmallTopLeftDip, smallLayout, smallBrush, DrawTextOptions.EnableColorFont);
            return;
        }

        IDWriteTextLayout heroLayout = textCache.GetOrCreateLayout(
            node.Text,
            fontFamilyName,
            node.HeroFontSizeDip,
            maxWidthDip: node.HeroMetrics.WidthDip + 32f,
            maxHeightDip: node.HeroMetrics.HeightDip + 32f,
            fontWeight: FontWeight.SemiBold,
            wordWrapping: WordWrapping.NoWrap);

        // Case B: Active hero word (shrink == 0)
        if (shrink <= 0.004f)
        {
            float settleScale = reducedMotion ? 1f : Lerp(0.93f, 1.0f, appear);
            using ID2D1SolidColorBrush heroBrush = context.CreateSolidColorBrush(
                colors.HeroText.ToColor4(appear * phraseAlpha));

            if (MathF.Abs(settleScale - 1f) < 0.002f)
            {
                context.DrawTextLayout(node.HeroTopLeftDip, heroLayout, heroBrush, DrawTextOptions.EnableColorFont);
            }
            else
            {
                Matrix3x2 prev = context.Transform;
                context.Transform = Matrix3x2.CreateTranslation(-node.HeroCenterDip) *
                                    Matrix3x2.CreateScale(settleScale) *
                                    Matrix3x2.CreateTranslation(node.HeroCenterDip) *
                                    prev;
                try
                {
                    context.DrawTextLayout(node.HeroTopLeftDip, heroLayout, heroBrush, DrawTextOptions.EnableColorFont);
                }
                finally
                {
                    context.Transform = prev;
                }
            }
            return;
        }

        // Case C: Smoothly shrinking from Hero word into Small annotation at its anchor point!
        float targetScaleRatio = node.HeroFontSizeDip > 0.5f
            ? node.SmallFontSizeDip / node.HeroFontSizeDip
            : 0.25f;
        float currentScale = Lerp(1f, targetScaleRatio, shrink);
        Vector2 currentCenter = Vector2.Lerp(node.HeroCenterDip, node.SmallCenterDip, shrink);
        RgbaColor blendedColor = RgbaColor.Lerp(colors.HeroText, colors.SmallText, shrink);

        Matrix3x2 prevTransform = context.Transform;
        context.Transform = Matrix3x2.CreateTranslation(-node.HeroCenterDip) *
                            Matrix3x2.CreateScale(currentScale) *
                            Matrix3x2.CreateTranslation(currentCenter) *
                            prevTransform;
        try
        {
            using ID2D1SolidColorBrush shrinkBrush = context.CreateSolidColorBrush(
                blendedColor.ToColor4(appear * phraseAlpha));
            context.DrawTextLayout(node.HeroTopLeftDip, heroLayout, shrinkBrush, DrawTextOptions.EnableColorFont);
        }
        finally
        {
            context.Transform = prevTransform;
        }
    }

    private void RenderStaticPlainTextPhrase(
        ID2D1DeviceContext context,
        TextLayoutCache textCache,
        ConstellationPhrasePlan phrase,
        in SceneFrameState state)
    {
        IReadOnlyList<ConstellationNodePlan> nodes = phrase.Nodes;
        if (nodes.Count == 0)
        {
            return;
        }

        ConstellationPaletteColors colors = ResolveColors(state.Palette);
        float safeDpi = MathF.Max(0.5f, state.DpiScale);
        float connectorWidthDip = Math.Clamp(state.HeightDip * safeDpi / 1080f * 1.1f, 0.85f, 1.3f) / safeDpi;

        using ID2D1SolidColorBrush lineBrush = context.CreateSolidColorBrush(colors.Connector.ToColor4());
        for (int i = 1; i < nodes.Count; i++)
        {
            context.DrawLine(nodes[i - 1].StarDip, nodes[i].StarDip, lineBrush, connectorWidthDip);
        }

        int heroIdx = nodes.Count - 1;
        for (int i = 0; i < nodes.Count; i++)
        {
            bool isHero = i == heroIdx;
            ConstellationNodePlan node = nodes[i];
            _starGeometry.DrawStar(
                context,
                node.StarDip,
                isHero ? node.ActiveStarRadiusDip : node.InactiveStarRadiusDip,
                node.ActiveRingRadiusDip,
                isHero ? 1f : 0f,
                1f,
                colors.ActiveStarCore.ToColor4(),
                colors.InactiveStarCore.ToColor4(),
                colors.ActiveDisc.ToColor4(),
                colors.ActiveRing.ToColor4(),
                colors.ActiveHalo.ToColor4());

            NodeAnimState staticState = new(1f, 1f, 1f, isHero ? 0f : 1f, isHero ? 1f : 0f,
                isHero ? node.ActiveStarRadiusDip : node.InactiveStarRadiusDip, node.InactiveStarRadiusDip);
            DrawWordNode(context, textCache, node, staticState, colors, state.FontFamilyName, 1f, reducedMotion: true);
        }
    }

    private IReadOnlyList<ConstellationPhrasePlan> GetOrBuildPlans(
        TextLayoutCache textCache,
        in SceneFrameState state)
    {
        bool isCalibration = string.Equals(state.Palette.Name, "ConstellationCalibration", StringComparison.OrdinalIgnoreCase) ||
                             string.Equals(state.Document.TrackId, DemoFixture.CalibrationTrackId, StringComparison.OrdinalIgnoreCase);

        PlanCacheKey key = new(
            TrackId: state.Document.TrackId ?? string.Empty,
            LineCount: state.Document.Lines.Count,
            FirstLineText: state.Document.Lines[0].Text ?? string.Empty,
            Precision: state.Document.Precision,
            WidthQuarters: (int)MathF.Round(state.WidthDip * 4f),
            HeightQuarters: (int)MathF.Round(state.HeightDip * 4f),
            DpiHundredths: (int)MathF.Round(state.DpiScale * 100f),
            TextScaleHundredths: (int)MathF.Round(state.TextSizeScale * 100f),
            FontFamily: state.FontFamilyName ?? string.Empty,
            Seed: state.DeterministicSeed,
            IsCalibration: isCalibration);

        if (_cachedPlans is not null && _cachedKey == key)
        {
            return _cachedPlans;
        }

        IReadOnlyList<ConstellationPhrasePlan> built = ConstellationPhrasePlanner.BuildDocumentPlan(
            state.Document,
            textCache,
            state.WidthDip,
            state.HeightDip,
            state.TextSizeScale,
            state.FontFamilyName ?? string.Empty,
            state.DeterministicSeed,
            isCalibration,
            state.Document.Precision == TimingPrecision.PlainText);

        _cachedKey = key;
        _cachedPlans = built;
        return built;
    }

    private static ConstellationPaletteColors ResolveColors(PalettePreset palette)
    {
        // Derive roles from PalettePreset while anchoring alpha and tonal balance to reference reel #6:
        // - Hero text: #EAE7F0 (alpha 1.0)
        // - Small text: #9A98A6 (alpha 0.74)
        // - Hairline connector: cool graphite ~#9092A0 at alpha 0.45 (~#44464E on #000000)
        // - Active star core: luminous pale rose-white (~#F5DFE4)
        // - Active circular ring: dusty rose (~#D896A4, alpha 0.46)
        // - Active inner disc: muted rose (~#C98290, alpha 0.24)
        // - Active radial halo: soft dusty rose (~#D48E9C, alpha 0.22 center)
        // - Inactive star core: crisp pale starlight (~#DCD9E4, alpha 0.84)
        RgbaColor primary = palette.PrimaryText;
        RgbaColor highlight = palette.Highlight;
        RgbaColor secondary = palette.SecondaryText;

        RgbaColor heroText = primary.WithAlpha(1.0f);
        RgbaColor smallText = RgbaColor.Lerp(secondary, primary, 0.16f).WithAlpha(0.76f);
        RgbaColor connector = RgbaColor.Lerp(secondary, RgbaColor.FromHex("#9698A8"), 0.50f).WithAlpha(0.47f);
        RgbaColor activeStarCore = RgbaColor.Lerp(primary, highlight, 0.48f).WithAlpha(0.98f);
        RgbaColor inactiveStarCore = RgbaColor.Lerp(primary, secondary, 0.24f).WithAlpha(0.85f);
        RgbaColor activeRing = RgbaColor.Lerp(highlight, primary, 0.08f).WithAlpha(0.26f);
        RgbaColor activeDisc = RgbaColor.Lerp(highlight, RgbaColor.FromHex("#B56878"), 0.34f).WithAlpha(0.28f);
        RgbaColor activeHalo = RgbaColor.Lerp(highlight, RgbaColor.FromHex("#DF94A3"), 0.35f).WithAlpha(0.32f);

        return new ConstellationPaletteColors(
            HeroText: heroText,
            SmallText: smallText,
            Connector: connector,
            ActiveStarCore: activeStarCore,
            InactiveStarCore: inactiveStarCore,
            ActiveRing: activeRing,
            ActiveDisc: activeDisc,
            ActiveHalo: activeHalo);
    }

    private static float Lerp(float a, float b, float t) => a + (b - a) * t;

    private static float SmoothStep01(float x)
    {
        x = Math.Clamp(x, 0f, 1f);
        return x * x * (3f - 2f * x);
    }

    private static float EaseOutCubic(float x)
    {
        x = Math.Clamp(x, 0f, 1f);
        float inv = 1f - x;
        return 1f - inv * inv * inv;
    }

    public void Dispose()
    {
        _starGeometry.Dispose();
        _cachedPlans = null;
    }

    private readonly record struct NodeAnimState(
        float TraceProgress,
        float StarAppear,
        float WordAppear,
        float ShrinkProgress,
        float ActiveStarBlend,
        float CurrentStarRadiusDip,
        float ConnectorTrimRadiusDip);

    private readonly record struct ConstellationPaletteColors(
        RgbaColor HeroText,
        RgbaColor SmallText,
        RgbaColor Connector,
        RgbaColor ActiveStarCore,
        RgbaColor InactiveStarCore,
        RgbaColor ActiveRing,
        RgbaColor ActiveDisc,
        RgbaColor ActiveHalo);

    private readonly record struct PlanCacheKey(
        string TrackId,
        int LineCount,
        string FirstLineText,
        TimingPrecision Precision,
        int WidthQuarters,
        int HeightQuarters,
        int DpiHundredths,
        int TextScaleHundredths,
        string FontFamily,
        uint Seed,
        bool IsCalibration);
}
