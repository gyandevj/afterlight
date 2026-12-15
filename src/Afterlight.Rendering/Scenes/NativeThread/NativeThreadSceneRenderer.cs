using System.Globalization;
using System.Numerics;
using Afterlight.Core;
using Afterlight.Core.Motion;
using Afterlight.Rendering.Text;
using Vortice.Direct2D1;
using Vortice.DirectWrite;
using Vortice.Mathematics;

namespace Afterlight.Rendering.Scenes.NativeThread;

/// <summary>
/// S11 Native Design (Messages) flagship scene renderer (<see cref="StyleId.NativeDesign"/>, Bible §S11 — Iteration 2):
/// - Commanding ~60%-width centered dark message thread over pure <c>#000000</c> with unified vertically-centered
///   header + Z-depth stack (eliminating empty vertical voids), incoming charcoal-plum (<c>#26252A</c>), and
///   deepened vibrant periwinkle outgoing gradient (<c>#5D75F7 → #2B50DC</c>) for >6:1 contrast.
/// - True 4-level spring Z-depth stack (L0 1.00 / L1 0.93 / L2 0.86 / L3 0.78) with multi-pass soft optical
///   recession blur (~2 / 5 / 10 px) and beat-driven parallax tilt.
/// - Bold K01 intro typing stage, K04 Build typing pulse, K05/K10 luminous drop surges, K06 generous bottom-anchored
///   original Payment Sheet, K07 large 68px reaction tapback pills, K08 single 2.5D hero map card, K09 distinct coastal
///   expanded Map Pin card (no duplicate bubble), K11 luminous Arcade Word Trail mini-game, and K12 "Read" receipt.
/// </summary>
public sealed class NativeThreadSceneRenderer : ISceneRenderer, IDisposable
{
    private const double LiftDurationSeconds = 0.30;
    private const double BubbleAppearDurationSeconds = 0.18;
    private static readonly SpringPreset BubblePopSpring = new(380f, 22f);

    private readonly NativeThreadCardSurfaceCache _cardSurfaces = new();
    private PlanCacheKey _cachedKey;
    private NativeThreadScenePlan? _cachedPlan;
    private NativeDesignSchedule? _cachedSchedule;
    private uint _cachedScheduleSeed;
    private string? _cachedScheduleTrackId;
    private int _cachedScheduleLineCount;
    private bool _disposed;

    public StyleId StyleId => StyleId.NativeDesign;
    public string DisplayName => "Native Design";
    public string FamilyName => "Native Design";
    public string Description => "Dark message thread with 4-level Z-depth, periwinkle outgoing bubbles, reactions, typing pulse, payment sheet, mini-game cards, and 2.5D map pins.";
    public bool PreservesCuratedPalette => true;
    public LookProfile? DefaultLookProfile => LookProfile.ForStyle(StyleId.NativeDesign);

    public void Render(
        ID2D1DeviceContext context,
        IDWriteFactory writeFactory,
        TextLayoutCache textCache,
        in SceneFrameState state)
    {
        if (state.Document.Lines.Count == 0 ||
            state.Document.Precision == TimingPrecision.Instrumental ||
            state.WidthDip <= 8f ||
            state.HeightDip <= 8f)
        {
            return;
        }

        textCache.SyncFrameContext(state.DpiScale, state.FontFamilyName);

        NativeThreadScenePlan plan = GetOrBuildPlan(textCache, in state);
        if (plan.Items.Count == 0)
        {
            return;
        }

        uint songSeed = SeedHelper.ComputeSongSeed(state.Document.TrackId, state.DeterministicSeed);
        NativeDesignSchedule schedule = GetOrBuildSchedule(state.Document, songSeed);

        if (state.Document.Precision == TimingPrecision.PlainText)
        {
            RenderPlainTextPreview(context, textCache, plan, schedule, in state);
            return;
        }

        double t = state.TimeSeconds;
        IReadOnlyList<ThreadItemPlan> items = plan.Items;
        float scale = plan.ViewportScale;
        Rect stageColumn = new(plan.ColumnLeftDip, 0f, plan.ColumnWidthDip, state.HeightDip);

        // K01 Intro before first message starts: bold centered dark-glass conversation card + large pulsing 3-dot typing bubble!
        if (t < items[0].StartSeconds - 0.01)
        {
            if (t >= 0.0)
            {
                float introAlpha = MotionMath.Ease(Math.Clamp((float)(t / Math.Max(0.4, items[0].StartSeconds * 0.45)), 0f, 1f), EasingKind.SineInOut);
                DrawIntroTypingStage(context, textCache, state.Document, stageColumn, state.HeightDip, t, scale, introAlpha, state.ReducedMotion);
            }
            return;
        }

        int latestStartedIndex = -1;
        for (int i = 0; i < items.Count; i++)
        {
            if (t >= items[i].StartSeconds)
            {
                latestStartedIndex = i;
            }
            else
            {
                break;
            }
        }

        if (latestStartedIndex < 0)
        {
            return;
        }

        float masterAlpha = ComputeMasterThreadAlpha(items, latestStartedIndex, t, state.Document.DurationSeconds);
        if (masterAlpha <= 0.004f)
        {
            return;
        }

        bool hasRichTransition = NativeDesignRichCards.TryGetActiveTransition(schedule, t, out NativeRichTransitionEvent activeRich);
        bool isExpandedOverlay = hasRichTransition &&
            (activeRich.Kind == NativeRichTransitionKind.PaymentSheet ||
             activeRich.Kind == NativeRichTransitionKind.GameCard ||
             (activeRich.Kind == NativeRichTransitionKind.MapPinFocus && items[latestStartedIndex].AttachmentKind != AttachmentKind.LocationMap));

        // Subtle atmospheric radial backlight behind active thread (stronger luminous indigo surge on Drops!)
        DrawThreadAmbientAura(context, stageColumn, state.HeightDip, state.DropIntensity, isExpandedOverlay, masterAlpha);

        bool showTypingBelow = ShouldShowBuildTypingIndicator(items, latestStartedIndex, t, state.Section, state.BuildAmount, isExpandedOverlay);
        float typingReserveH = showTypingBelow ? 86f * scale : 0f;

        // Smooth continuous upward scroll offset
        double virtualScrollBottom = items[0].StaticBottomDip;
        for (int i = 1; i <= latestStartedIndex; i++)
        {
            float liftEase = state.ReducedMotion
                ? 1f
                : MotionMath.Ease(Math.Clamp((float)((t - items[i].StartSeconds) / LiftDurationSeconds), 0f, 1f), EasingKind.ExpoOut);
            double delta = items[i].StaticBottomDip - items[i - 1].StaticBottomDip;
            virtualScrollBottom += delta * liftEase;
        }

        // Compute visible stack height so Header + Visible L3..L0 Bubbles + Footer sit UNIFIED & VERTICALLY CENTERED!
        int minIndex = Math.Max(0, latestStartedIndex - 3);
        float visibleStackH = (float)Math.Max(items[latestStartedIndex].BubbleHeightDip, virtualScrollBottom - items[minIndex].StaticTopDip);
        visibleStackH = MathF.Min(visibleStackH, state.HeightDip * 0.66f);

        float headerH = 68f * scale;
        float headerGap = 30f * scale;
        float footerReserve = showTypingBelow ? typingReserveH : 34f * scale;
        float totalGroupH = headerH + headerGap + visibleStackH + footerReserve;
        float groupTopY = Math.Clamp((state.HeightDip - totalGroupH) * 0.5f, state.HeightDip * 0.068f, state.HeightDip * 0.24f);

        float headerTopY = groupTopY;
        float threadClipTopY = headerTopY + headerH + 14f * scale;
        float screenAnchorBottomY = MathF.Min(state.HeightDip * 0.86f - footerReserve, groupTopY + headerH + headerGap + visibleStackH);

        // Floating conversation header bar docked cleanly above the visible thread (ZERO 50% empty chasm!)
        DrawThreadHeaderBar(context, textCache, state.Document, stageColumn, headerTopY, headerH, t, scale, masterAlpha * (isExpandedOverlay ? 0.35f : 0.96f));

        float beatTiltRad = state.ReducedMotion || isExpandedOverlay
            ? 0f
            : (state.Beat * 0.008f + state.DropIntensity * 0.014f) * MathF.Sin((float)(t * 1.9));

        int nextCardSlot = 0;

        // Render L3 -> L2 -> L1 -> L0 back-to-front with true 4-tier Z-depth scale, soft optical blur halo (2/5/10px), & alpha!
        float threadDim = isExpandedOverlay ? 0.22f : 1.0f;
        for (int i = minIndex; i <= latestStartedIndex; i++)
        {
            // When expanded Map Pin card (K09) is displaying the active line ("Silence"), omit the redundant raw bubble underneath!
            if (isExpandedOverlay && activeRich.Kind == NativeRichTransitionKind.MapPinFocus && i == latestStartedIndex)
            {
                continue;
            }

            int depthLevel = latestStartedIndex - i;
            float depthScale = depthLevel switch
            {
                0 => 1.00f,
                1 => 0.93f,
                2 => 0.86f,
                _ => 0.78f
            };
            float depthAlpha = depthLevel switch
            {
                0 => 1.00f,
                1 => 0.72f,
                2 => 0.42f,
                _ => 0.22f
            };
            float softBlurPx = depthLevel switch
            {
                0 => 0f,
                1 => 2.5f * scale,
                2 => 5.5f * scale,
                _ => 10.5f * scale
            };

            if (isExpandedOverlay)
            {
                depthScale *= 0.90f;
                depthAlpha *= threadDim;
                softBlurPx += 4.5f * scale;
            }

            float itemMasterAlpha = depthAlpha * masterAlpha;
            if (itemMasterAlpha <= 0.005f) continue;

            RenderDepthThreadItem(
                context,
                textCache,
                _cardSurfaces,
                ref nextCardSlot,
                plan,
                schedule,
                items[i],
                depthLevel,
                depthScale,
                softBlurPx,
                beatTiltRad,
                threadClipTopY,
                latestStartedIndex,
                virtualScrollBottom,
                screenAnchorBottomY,
                itemMasterAlpha,
                t,
                state.DropIntensity,
                state.ReducedMotion);
        }

        // Build / pre-line animated 3-dot typing indicator cleanly below active bubble (K04!)
        if (showTypingBelow)
        {
            float typingBottomY = screenAnchorBottomY + 76f * scale;
            NativeDesignRichCards.DrawTypingIndicatorBubble(
                context,
                new Vector2(plan.ColumnLeftDip + 4f * scale, typingBottomY),
                t,
                scale,
                masterAlpha * 0.96f,
                state.ReducedMotion);
        }

        // Delivery / "Read" receipt beneath active outgoing or final outro bubble (K02 "Delivered", K12 "Read"!)
        if (!isExpandedOverlay && !showTypingBelow)
        {
            DrawMessageReceipt(
                context,
                textCache,
                plan,
                items[latestStartedIndex],
                screenAnchorBottomY,
                t,
                state.Section == SongSection.Outro || latestStartedIndex == items.Count - 1,
                scale,
                masterAlpha);
        }

        // Foreground Rich Card Transition overlays (K06 Payment Sheet, K09 Coastal Map Pin Card, K11 Arcade Word Trail!)
        if (isExpandedOverlay)
        {
            float elapsedRich = (float)Math.Max(0.0, t - activeRich.StartSeconds);
            float richDur = (float)Math.Max(0.5, activeRich.EndSeconds - activeRich.StartSeconds);
            string activeLineText = activeRich.LineIndex >= 0 && activeRich.LineIndex < state.Document.Lines.Count
                ? state.Document.Lines[activeRich.LineIndex].Text
                : items[latestStartedIndex].Text;
            string recipient = string.IsNullOrWhiteSpace(state.Document.Artist) ? "Afterlight Ensemble" : state.Document.Artist;

            if (activeRich.Kind == NativeRichTransitionKind.PaymentSheet)
            {
                NativeDesignRichCards.DrawOriginalPaymentSheet(
                    context,
                    textCache,
                    stageColumn,
                    state.WidthDip,
                    state.HeightDip,
                    recipient,
                    activeLineText,
                    activeRich.PaymentAmount,
                    elapsedRich,
                    richDur,
                    NativeThreadPalette.OutgoingFillTop,
                    NativeThreadPalette.OutgoingFillBottom,
                    isEmeraldMoneyTheme: false,
                    scale,
                    masterAlpha,
                    state.ReducedMotion);
            }
            else if (activeRich.Kind == NativeRichTransitionKind.GameCard)
            {
                NativeDesignRichCards.DrawOriginalGameCard(
                    context,
                    textCache,
                    stageColumn,
                    state.WidthDip,
                    state.HeightDip,
                    activeRich.GameVariant,
                    activeLineText,
                    elapsedRich,
                    richDur,
                    songSeed,
                    scale,
                    masterAlpha,
                    state.ReducedMotion);
            }
            else if (activeRich.Kind == NativeRichTransitionKind.MapPinFocus)
            {
                DrawExpandedMapPinTransitionCard(
                    context,
                    textCache,
                    _cardSurfaces,
                    ref nextCardSlot,
                    stageColumn,
                    state.WidthDip,
                    state.HeightDip,
                    activeRich.PlaceCaption,
                    activeLineText,
                    songSeed,
                    elapsedRich,
                    richDur,
                    t,
                    scale,
                    masterAlpha,
                    state.ReducedMotion);
            }
        }
    }

    private static void DrawThreadAmbientAura(
        ID2D1DeviceContext context,
        Rect stageColumn,
        float height,
        float dropIntensity,
        bool isOverlay,
        float alpha)
    {
        float strength = isOverlay ? 0.10f : (0.14f + dropIntensity * 0.34f);
        Vector2 center = new(stageColumn.Left + stageColumn.Width * 0.5f, height * 0.54f);
        float rx = stageColumn.Width * (0.62f + dropIntensity * 0.16f);
        float ry = height * (0.36f + dropIntensity * 0.12f);

        // Zero-allocation soft concentric ambient aura (avoids D2D1 per-frame RadialGradientBrush atlas churn)
        using ID2D1SolidColorBrush auraBrush = context.CreateSolidColorBrush(NativeThreadPalette.OutgoingFillBottom.ToColor4(strength * 0.30f * alpha));
        context.FillEllipse(new Ellipse(center, rx, ry), auraBrush);
        auraBrush.Color = NativeThreadPalette.OutgoingFillTop.ToColor4(strength * 0.42f * alpha);
        context.FillEllipse(new Ellipse(center, rx * 0.65f, ry * 0.65f), auraBrush);
        auraBrush.Color = NativeThreadPalette.OutgoingFillTop.ToColor4(strength * 0.50f * alpha);
        context.FillEllipse(new Ellipse(center, rx * 0.36f, ry * 0.36f), auraBrush);
    }

    private static void DrawThreadHeaderBar(
        ID2D1DeviceContext context,
        TextLayoutCache textCache,
        LyricDocument doc,
        Rect stageColumn,
        float topY,
        float barH,
        double timeSeconds,
        float scale,
        float alpha)
    {
        if (alpha <= 0.01f) return;

        float barW = stageColumn.Width;
        Rect bar = new(stageColumn.Left, topY, barW, barH);
        RoundedRectangle rr = new() { Rect = bar, RadiusX = barH * 0.5f, RadiusY = barH * 0.5f };

        using ID2D1SolidColorBrush brush = context.CreateSolidColorBrush(NativeThreadPalette.HeaderSurface.ToColor4(0.94f * alpha));
        context.FillRoundedRectangle(rr, brush);
        brush.Color = NativeThreadPalette.HeaderBorder.ToColor4(alpha);
        context.DrawRoundedRectangle(rr, brush, MathF.Max(1.0f, 1.3f * scale));

        float avR = 22f * scale;
        Vector2 avCenter = new(bar.Left + 34f * scale, bar.Top + barH * 0.5f);
        using (ID2D1GradientStopCollection avStops = context.CreateGradientStopCollection(
        [
            new GradientStop(0f, NativeThreadPalette.OutgoingFillTop.ToColor4(alpha)),
            new GradientStop(1f, NativeThreadPalette.OutgoingFillBottom.ToColor4(alpha))
        ]))
        using (ID2D1LinearGradientBrush avGrad = context.CreateLinearGradientBrush(
            new LinearGradientBrushProperties { StartPoint = avCenter - new Vector2(avR, avR), EndPoint = avCenter + new Vector2(avR, avR) }, avStops))
        {
            context.FillEllipse(new Ellipse(avCenter, avR, avR), avGrad);
        }

        string artist = string.IsNullOrWhiteSpace(doc.Artist) ? "Afterlight" : doc.Artist;
        string initials = ExtractInitials(artist);
        (IDWriteTextLayout initL, TextMeasurement initM) = NativeDesignRichCards.MeasureMonotonic(
            textCache, initials, "Space Grotesk", Math.Clamp(18f * scale, 3.5f, 22f), avR * 1.8f, FontWeight.Bold);
        brush.Color = RgbaColor.White.ToColor4(alpha);
        context.DrawTextLayout(new Vector2(avCenter.X - initM.WidthDip * 0.5f, avCenter.Y - initM.HeightDip * 0.5f), initL, brush, DrawTextOptions.None);

        brush.Color = NativeThreadPalette.LiveDotGreen.ToColor4(alpha);
        context.FillEllipse(new Ellipse(avCenter + new Vector2(avR * 0.68f, avR * 0.66f), 5.2f * scale, 5.2f * scale), brush);

        float textX = avCenter.X + avR + 18f * scale;
        string title = string.IsNullOrWhiteSpace(doc.Title) ? "Live Thread" : doc.Title;
        (IDWriteTextLayout nameL, TextMeasurement nameM) = NativeDesignRichCards.MeasureMonotonic(
            textCache, artist, "Inter", Math.Clamp(21f * scale, 4.0f, 25f), barW * 0.52f, FontWeight.SemiBold);
        brush.Color = NativeThreadPalette.IncomingTextSettled.ToColor4(alpha);
        context.DrawTextLayout(new Vector2(textX, bar.Top + 11f * scale), nameL, brush, DrawTextOptions.None);

        (IDWriteTextLayout subL, _) = NativeDesignRichCards.MeasureMonotonic(
            textCache, title, "Inter", Math.Clamp(15f * scale, 3.2f, 18f), barW * 0.52f, FontWeight.Normal);
        brush.Color = NativeThreadPalette.SecondaryMeta.ToColor4(alpha);
        context.DrawTextLayout(new Vector2(textX, bar.Top + 12f * scale + nameM.HeightDip), subL, brush, DrawTextOptions.None);

        int mins = Math.Max(0, (int)(timeSeconds / 60.0));
        int secs = Math.Max(0, (int)(timeSeconds % 60.0));
        string ts = string.Format(CultureInfo.InvariantCulture, "Today  {0:00}:{1:00}", mins, secs);
        (IDWriteTextLayout tsL, TextMeasurement tsM) = NativeDesignRichCards.MeasureMonotonic(
            textCache, ts, "Inter", Math.Clamp(17f * scale, 3.6f, 20f), barW * 0.28f, FontWeight.Medium);
        brush.Color = NativeThreadPalette.SecondaryMeta.ToColor4(0.95f * alpha);
        context.DrawTextLayout(new Vector2(bar.Right - 28f * scale - tsM.WidthDip, bar.Top + (barH - tsM.HeightDip) * 0.5f), tsL, brush, DrawTextOptions.None);
    }

    private static void DrawIntroTypingStage(
        ID2D1DeviceContext context,
        TextLayoutCache textCache,
        LyricDocument doc,
        Rect stageColumn,
        float viewportHeight,
        double timeSeconds,
        float scale,
        float alpha,
        bool reducedMotion)
    {
        // Ambient periwinkle radial halo + unified centered Intro header + large pulsing typing indicator!
        DrawThreadAmbientAura(context, stageColumn, viewportHeight, 0.25f, false, alpha);

        float headerH = 68f * scale;
        float groupH = headerH + 170f * scale;
        float topY = (viewportHeight - groupH) * 0.5f;

        DrawThreadHeaderBar(context, textCache, doc, stageColumn, topY, headerH, timeSeconds, scale, alpha);

        string label = $"{(string.IsNullOrWhiteSpace(doc.Title) ? "Afterlight" : doc.Title)}  ·  Now Playing";
        (IDWriteTextLayout lblL, TextMeasurement lblM) = NativeDesignRichCards.MeasureMonotonic(
            textCache, label, "Inter", Math.Clamp(20f * scale, 6.8f, 24f), stageColumn.Width * 0.78f, FontWeight.Medium);
        using ID2D1SolidColorBrush brush = context.CreateSolidColorBrush(NativeThreadPalette.SecondaryMeta.ToColor4(0.92f * alpha));
        context.DrawTextLayout(new Vector2(stageColumn.Left + (stageColumn.Width - lblM.WidthDip) * 0.5f, topY + headerH + 26f * scale), lblL, brush, DrawTextOptions.None);

        // Large unmistakable 3-dot typing indicator bubble + subtle incoming status text beside it
        Vector2 typingOrigin = new(stageColumn.Left + 8f * scale, topY + headerH + 150f * scale);
        NativeDesignRichCards.DrawTypingIndicatorBubble(
            context,
            typingOrigin,
            timeSeconds,
            scale * 1.38f,
            alpha,
            reducedMotion);

        string typingSub = $"{(string.IsNullOrWhiteSpace(doc.Artist) ? "Afterlight" : doc.Artist)} is typing…";
        (IDWriteTextLayout subL, TextMeasurement subM) = NativeDesignRichCards.MeasureMonotonic(
            textCache, typingSub, "Inter", Math.Clamp(22f * scale, 7.2f, 26f), stageColumn.Width * 0.62f, FontWeight.Medium);
        brush.Color = NativeThreadPalette.IncomingTextFuture.ToColor4(0.82f * alpha);
        context.DrawTextLayout(new Vector2(typingOrigin.X + 206f * scale, typingOrigin.Y - 44f * scale - subM.HeightDip * 0.5f), subL, brush, DrawTextOptions.None);
    }

    private static void RenderDepthThreadItem(
        ID2D1DeviceContext context,
        TextLayoutCache textCache,
        NativeThreadCardSurfaceCache cardSurfaces,
        ref int nextCardSlot,
        NativeThreadScenePlan plan,
        NativeDesignSchedule schedule,
        ThreadItemPlan item,
        int depthLevel,
        float depthScale,
        float softBlurPx,
        float beatTiltRad,
        float threadClipTopY,
        int latestStartedIndex,
        double virtualScrollBottom,
        float screenAnchorBottomY,
        float contextAlpha,
        double t,
        float dropIntensity,
        bool reducedMotion)
    {
        float elapsed = (float)Math.Max(0.0, t - item.StartSeconds);
        float appearProgress = reducedMotion
            ? 1f
            : Math.Clamp(elapsed / (float)BubbleAppearDurationSeconds, 0f, 1f);
        float itemAlpha = contextAlpha * appearProgress;
        if (itemAlpha <= 0.004f) return;

        float entranceSlideY = reducedMotion
            ? 0f
            : (1f - MotionMath.Ease(Math.Clamp(elapsed / (float)LiftDurationSeconds, 0f, 1f), EasingKind.ExpoOut)) * 12f * plan.ViewportScale;

        float topY = (float)(screenAnchorBottomY + (item.StaticTopDip - virtualScrollBottom)) + entranceSlideY;

        // Smooth fade if a very old L3 bubble enters the header keep-out zone (ZERO header collision!)
        if (topY < threadClipTopY)
        {
            float fadeSpan = MathF.Max(28f * plan.ViewportScale, item.BubbleHeightDip * 0.85f);
            float clipFade = Math.Clamp((topY + item.BubbleHeightDip - threadClipTopY) / fadeSpan, 0f, 1f);
            itemAlpha *= clipFade * clipFade;
            if (itemAlpha <= 0.004f) return;
        }

        if (topY > screenAnchorBottomY + item.BubbleHeightDip * 2f) return;

        bool isOutgoing = item.Speaker == SpeakerRole.Outgoing && item.AttachmentKind == AttachmentKind.None;
        float tailInset = 5.0f * plan.ViewportScale;

        float leftX = isOutgoing
            ? plan.ColumnRightDip - tailInset - item.BubbleWidthDip
            : plan.ColumnLeftDip;

        Rect itemRect = new(leftX, topY, item.BubbleWidthDip, item.BubbleHeightDip);
        Vector2 pivot = new(plan.ColumnLeftDip + plan.ColumnWidthDip * 0.5f, itemRect.Top + itemRect.Height * 0.5f);

        float popScale = (depthLevel == 0 && !reducedMotion)
            ? Math.Clamp(MotionMath.EvaluateSpring(Math.Max(0.03f, elapsed), BubblePopSpring), 0.90f, 1.04f)
            : 1.0f;
        float dropScale = (depthLevel == 0 && dropIntensity > 0.12f) ? (1.0f + dropIntensity * 0.12f) : 1.0f;
        float finalScale = depthScale * popScale * dropScale;

        Matrix3x2 prevTransform = context.Transform;
        Matrix3x2 depthTx = Matrix3x2.CreateScale(finalScale, finalScale, pivot);
        if (depthLevel == 0 && MathF.Abs(beatTiltRad) > 0.0002f)
        {
            depthTx *= Matrix3x2.CreateSkew(beatTiltRad * 0.65f, beatTiltRad * 0.35f, pivot);
        }
        context.Transform = depthTx * prevTransform;

        bool isCurrentlyActiveLine = (item.ItemIndex == latestStartedIndex) && (t <= item.EndSeconds + 0.15);
        float activeGlow = isCurrentlyActiveLine
            ? Math.Clamp(elapsed / 0.18f, 0f, 1f) * (1f + dropIntensity * 0.60f)
            : 0f;

        if (item.AttachmentKind != AttachmentKind.None)
        {
            int cardSlot = nextCardSlot++;
            VectorMapCardRenderer.RenderAttachmentCard(
                context,
                textCache,
                cardSurfaces,
                cardSlot,
                item,
                itemRect,
                itemAlpha,
                activeGlow,
                t,
                reducedMotion,
                (ctx, lyricOrigin, layerLocalAlpha) =>
                {
                    DrawTimedBubbleLyrics(
                        ctx,
                        textCache,
                        item,
                        lyricOrigin,
                        NativeThreadPalette.IncomingTextFuture,
                        NativeThreadPalette.CardLyricSettled,
                        NativeThreadPalette.CardLyricActive,
                        layerLocalAlpha,
                        t,
                        depthLevel == 0,
                        reducedMotion);
                });
            context.Transform = prevTransform;
            return;
        }

        float tailAmount = 1f;
        if (item.HasSameSpeakerNext && latestStartedIndex > item.ItemIndex)
        {
            ThreadItemPlan nextItem = plan.Items[item.ItemIndex + 1];
            float nextAppear = reducedMotion ? 1f : Math.Clamp((float)((t - nextItem.StartSeconds) / 0.14), 0f, 1f);
            tailAmount = 1f - nextAppear;
        }

        using ID2D1PathGeometry bubblePath = NativeThreadBubbleGeometry.CreateBubblePath(
            context.Factory,
            itemRect,
            item.CornerRadiusDip,
            isOutgoing,
            tailAmount);

        // Multi-pass soft optical depth blur halo for L1 (2.5px) / L2 (5.5px) / L3 (10.5px) — 100% SHA-256 GPU deterministic!
        if (softBlurPx > 0.5f)
        {
            RgbaColor featherCol = isOutgoing ? NativeThreadPalette.OutgoingFillBottom : NativeThreadPalette.IncomingFillTop;
            using ID2D1SolidColorBrush featherBrush = context.CreateSolidColorBrush(featherCol.ToColor4(itemAlpha * 0.24f));
            context.DrawGeometry(bubblePath, featherBrush, softBlurPx * 1.15f);
            featherBrush.Color = featherCol.ToColor4(itemAlpha * 0.15f);
            context.DrawGeometry(bubblePath, featherBrush, softBlurPx * 2.15f);
            featherBrush.Color = featherCol.ToColor4(itemAlpha * 0.08f);
            context.DrawGeometry(bubblePath, featherBrush, softBlurPx * 3.4f);
        }

        // Grounding elevation shadow + drop glow rim on L0 active bubble
        if (depthLevel == 0)
        {
            if (dropIntensity > 0.14f)
            {
                using ID2D1SolidColorBrush dropRim = context.CreateSolidColorBrush(NativeThreadPalette.OutgoingFillTop.ToColor4(0.32f * dropIntensity * itemAlpha));
                context.DrawGeometry(bubblePath, dropRim, 16f * plan.ViewportScale);
            }

            using ID2D1SolidColorBrush shadowBrush = context.CreateSolidColorBrush(new Color4(0f, 0f, 0f, 0.40f * itemAlpha));
            Matrix3x2 shPrev = context.Transform;
            context.Transform = Matrix3x2.CreateTranslation(0f, 9f * plan.ViewportScale) * shPrev;
            context.FillGeometry(bubblePath, shadowBrush);
            context.Transform = shPrev;
        }

        // Fill bubble (Incoming #26252A charcoal-plum vs Outgoing #5D75F7 -> #2B50DC deep periwinkle!)
        RgbaColor fillTop = isOutgoing ? NativeThreadPalette.OutgoingFillTop : NativeThreadPalette.IncomingFillTop;
        RgbaColor fillBottom = isOutgoing ? NativeThreadPalette.OutgoingFillBottom : NativeThreadPalette.IncomingFillBottom;
        using (ID2D1GradientStopCollection fillStops = context.CreateGradientStopCollection(
        [
            new GradientStop { Position = 0f, Color = fillTop.ToColor4(itemAlpha) },
            new GradientStop { Position = 1f, Color = fillBottom.ToColor4(itemAlpha) }
        ]))
        using (ID2D1LinearGradientBrush fillBrush = context.CreateLinearGradientBrush(
            new LinearGradientBrushProperties
            {
                StartPoint = new Vector2(itemRect.Left, itemRect.Top),
                EndPoint = new Vector2(itemRect.Right, itemRect.Bottom)
            },
            fillStops))
        {
            context.FillGeometry(bubblePath, fillBrush);
        }

        // Crisp 1.25px glass rim border
        RgbaColor borderCol = isOutgoing
            ? RgbaColor.Lerp(NativeThreadPalette.OutgoingBorderRest, NativeThreadPalette.OutgoingBorderActive, Math.Clamp(activeGlow, 0f, 1f))
            : RgbaColor.Lerp(NativeThreadPalette.IncomingBorderRest, NativeThreadPalette.IncomingBorderActive, Math.Clamp(activeGlow, 0f, 1f));
        using (ID2D1SolidColorBrush borderBrush = context.CreateSolidColorBrush(borderCol.ToColor4(itemAlpha)))
        {
            context.DrawGeometry(bubblePath, borderBrush, MathF.Max(1.0f, 1.35f * plan.ViewportScale));
        }

        // High-contrast timed Inter typography inside bubble (unsung >= 4.6:1 on periwinkle, >= 6.2:1 on dark!)
        bool isBacking = item.Text.TrimStart().StartsWith('(');
        RgbaColor futureColor = isOutgoing ? NativeThreadPalette.OutgoingTextFuture : NativeThreadPalette.IncomingTextFuture;
        RgbaColor settledColor = isBacking
            ? NativeThreadPalette.BackingTextSettled
            : (isOutgoing ? NativeThreadPalette.OutgoingTextSettled : NativeThreadPalette.IncomingTextSettled);
        RgbaColor activeColor = isBacking
            ? NativeThreadPalette.BackingTextActive
            : (isOutgoing ? NativeThreadPalette.OutgoingTextActive : NativeThreadPalette.IncomingTextActive);

        Vector2 textOrigin = new(
            itemRect.Left + item.PaddingXDip - item.TextLeftOffsetDip,
            itemRect.Top + item.PaddingTopDip);

        DrawTimedBubbleLyrics(
            context,
            textCache,
            item,
            textOrigin,
            futureColor,
            settledColor,
            activeColor,
            itemAlpha,
            t,
            depthLevel == 0,
            reducedMotion);

        // Bold 68x44px popped glass reaction tapback pill on repeated hooks & drops (K05, K07, K10!)
        if (schedule.LineReactions.TryGetValue(item.SourceLineIndex, out NativeReactionKind reaction) &&
            reaction != NativeReactionKind.None &&
            elapsed >= 0.08f)
        {
            Vector2 rxAnchor = isOutgoing
                ? new Vector2(itemRect.Left + 10f * plan.ViewportScale, itemRect.Top + 2f * plan.ViewportScale)
                : new Vector2(itemRect.Right - 6f * plan.ViewportScale, itemRect.Top + 2f * plan.ViewportScale);
            NativeDesignRichCards.DrawReactionPill(
                context,
                textCache,
                rxAnchor,
                reaction,
                elapsed,
                plan.ViewportScale,
                itemAlpha,
                reducedMotion);
        }

        context.Transform = prevTransform;
    }

    private static void DrawExpandedMapPinTransitionCard(
        ID2D1DeviceContext context,
        TextLayoutCache textCache,
        NativeThreadCardSurfaceCache cardSurfaces,
        ref int nextCardSlot,
        Rect stageColumn,
        float viewportWidth,
        float viewportHeight,
        string placeCaption,
        string lyricText,
        uint songSeed,
        float elapsedSec,
        float durationSec,
        double timeSeconds,
        float scale,
        float masterAlpha,
        bool reducedMotion)
    {
        if (masterAlpha <= 0.01f) return;

        float enter = reducedMotion
            ? 1f
            : Math.Clamp(MotionMath.Ease(Math.Clamp((elapsedSec + 0.15f) / 0.42f, 0f, 1f), EasingKind.ExpoOut), 0.72f, 1f);
        float cardW = MathF.Min(viewportWidth * 0.54f, 1020f * scale);
        float mapH = MathF.Min(viewportHeight * 0.44f, 430f * scale);
        float footerH = 166f * scale;
        float cardH = mapH + footerH;
        Rect cardRect = new(
            (viewportWidth - cardW) * 0.5f,
            (viewportHeight - cardH) * 0.52f + (1f - enter) * 36f * scale,
            cardW,
            cardH);
        float radius = 30f * scale;

        using ID2D1SolidColorBrush brush = context.CreateSolidColorBrush(new Color4(0f, 0f, 0f, 1f));
        brush.Color = new Color4(0f, 0f, 0f, 0.72f * enter * masterAlpha);
        context.FillRectangle(new Rect(0, 0, viewportWidth, viewportHeight), brush);

        context.GetDpi(out float dpiX, out float dpiY);
        if (dpiX < 1f) dpiX = 96f;
        if (dpiY < 1f) dpiY = 96f;
        float sx = dpiX / 96f;
        float sy = dpiY / 96f;
        float snapLeft = MathF.Floor(cardRect.Left * sx) / sx;
        float snapTop = MathF.Floor(cardRect.Top * sy) / sy;
        float localLeft = cardRect.Left - snapLeft;
        float localTop = cardRect.Top - snapTop;
        int reqW = Math.Max(2, (int)MathF.Ceiling((localLeft + cardRect.Width) * sx) + 2);
        int reqH = Math.Max(2, (int)MathF.Ceiling((localTop + cardRect.Height) * sy) + 2);

        RoundedRectangle outerRr = new() { Rect = cardRect, RadiusX = radius, RadiusY = radius };
        int slot = nextCardSlot++;
        if (cardSurfaces.TryAcquire(context, slot, reqW, reqH, dpiX, dpiY, out ID2D1DeviceContext cardCtx, out ID2D1Bitmap1 cardBmp))
        {
            Rect localCard = new(localLeft, localTop, cardRect.Width, cardRect.Height);
            Rect localMap = new(localCard.Left, localCard.Top, localCard.Width, mapH);
            Rect localFooter = new(localCard.Left, localCard.Top + mapH, localCard.Width, footerH);

            cardCtx.Target = cardBmp;
            cardCtx.SetDpi(dpiX, dpiY);
            cardCtx.AntialiasMode = context.AntialiasMode;
            cardCtx.TextAntialiasMode = context.TextAntialiasMode;
            cardCtx.Transform = Matrix3x2.Identity;
            cardCtx.BeginDraw();
            try
            {
                cardCtx.Clear(new Color4(0f, 0f, 0f, 0f));

                float zoomP = Math.Clamp(elapsedSec / Math.Max(1.2f, durationSec * 0.55f), 0f, 1f);
                // Distinct coastal seed (odd bit -> bay peninsula + piers, contrasting K08's dense Midtown grid!)
                ProceduralMapRenderer.DrawProcedural25DMap(
                    cardCtx,
                    textCache,
                    localMap,
                    (songSeed ^ 0x4D4151u) | 1u,
                    placeCaption,
                    zoomProgress: zoomP,
                    pinDropElapsedSec: elapsedSec,
                    timeSeconds: timeSeconds,
                    scale: scale * 1.25f,
                    alpha: 1f,
                    showEtaChip: true,
                    reducedMotion: reducedMotion);

                using ID2D1SolidColorBrush fb = cardCtx.CreateSolidColorBrush(NativeThreadPalette.CardFooterFill.ToColor4());
                cardCtx.FillRectangle(localFooter, fb);
                fb.Color = NativeThreadPalette.CardSeamLine.ToColor4();
                cardCtx.DrawLine(new Vector2(localFooter.Left, localFooter.Top), new Vector2(localFooter.Right, localFooter.Top), fb, MathF.Max(1.1f, 1.4f * scale));

                float pad = 34f * scale;
                (IDWriteTextLayout lyrL, TextMeasurement lyrM) = NativeDesignRichCards.MeasureMonotonic(
                    textCache, lyricText, "Inter", Math.Clamp(50f * scale, 9f, 62f), localFooter.Width - pad * 2f, FontWeight.Bold);
                fb.Color = NativeThreadPalette.IncomingTextActive.ToColor4();
                cardCtx.DrawTextLayout(new Vector2(localFooter.Left + pad, localFooter.Top + 20f * scale), lyrL, fb, DrawTextOptions.None);

                string sub = $"Pinned Location  ·  {placeCaption}";
                (IDWriteTextLayout subL, _) = NativeDesignRichCards.MeasureMonotonic(
                    textCache, sub, "Inter", Math.Clamp(20f * scale, 4.2f, 24f), localFooter.Width - pad * 2f, FontWeight.Medium);
                fb.Color = NativeThreadPalette.CardCaptionIcon.ToColor4(0.96f);
                cardCtx.DrawTextLayout(new Vector2(localFooter.Left + pad, localFooter.Top + 28f * scale + lyrM.HeightDip), subL, fb, DrawTextOptions.None);
            }
            finally
            {
                cardCtx.EndDraw();
                cardCtx.Target = null;
            }

            using ID2D1BitmapBrush1 bmpBrush = context.CreateBitmapBrush(
                cardBmp,
                new BitmapBrushProperties1
                {
                    ExtendModeX = ExtendMode.Clamp,
                    ExtendModeY = ExtendMode.Clamp,
                    InterpolationMode = InterpolationMode.Linear
                });
            bmpBrush.Transform = Matrix3x2.CreateTranslation(snapLeft, snapTop);
            bmpBrush.Opacity = enter * masterAlpha;
            context.FillRoundedRectangle(outerRr, bmpBrush);
        }

        brush.Color = NativeThreadPalette.OutgoingBorderRest.ToColor4(0.90f * enter * masterAlpha);
        context.DrawRoundedRectangle(outerRr, brush, MathF.Max(1.2f, 1.7f * scale));
    }

    private static void DrawMessageReceipt(
        ID2D1DeviceContext context,
        TextLayoutCache textCache,
        NativeThreadScenePlan plan,
        ThreadItemPlan latestItem,
        float screenAnchorBottomY,
        double timeSeconds,
        bool isOutroRead,
        float scale,
        float alpha)
    {
        bool isOutgoing = latestItem.Speaker == SpeakerRole.Outgoing && latestItem.AttachmentKind == AttachmentKind.None;
        if (!isOutgoing && !isOutroRead) return;

        int mins = Math.Max(0, (int)(timeSeconds / 60.0));
        int secs = Math.Max(0, (int)(timeSeconds % 60.0));
        string text = isOutroRead
            ? string.Format(CultureInfo.InvariantCulture, "Read  {0:00}:{1:00}", mins, secs)
            : "Delivered";

        (IDWriteTextLayout tl, TextMeasurement tm) = NativeDesignRichCards.MeasureMonotonic(
            textCache, text, "Inter", Math.Clamp(20f * scale, 6.8f, 24f), plan.ColumnWidthDip * 0.45f, FontWeight.SemiBold);

        float x = isOutgoing
            ? plan.ColumnRightDip - 10f * scale - tm.WidthDip
            : plan.ColumnLeftDip + 14f * scale;
        float y = screenAnchorBottomY + 14f * scale;

        using ID2D1SolidColorBrush b = context.CreateSolidColorBrush(NativeThreadPalette.SecondaryMeta.ToColor4(0.95f * alpha));
        context.DrawTextLayout(new Vector2(x, y), tl, b, DrawTextOptions.None);
    }

    private static bool ShouldShowBuildTypingIndicator(
        IReadOnlyList<ThreadItemPlan> items,
        int latestStartedIndex,
        double t,
        SongSection section,
        float buildAmount,
        bool isExpandedOverlay)
    {
        if (isExpandedOverlay) return false;
        if (section == SongSection.PreChorus && buildAmount >= 0.20f) return true;

        if (latestStartedIndex + 1 < items.Count)
        {
            double gapToNext = items[latestStartedIndex + 1].StartSeconds - t;
            if (gapToNext > 0.05 && gapToNext <= 0.85 && t >= items[latestStartedIndex].EndSeconds - 0.15)
            {
                return true;
            }
        }

        return false;
    }

    private static void DrawTimedBubbleLyrics(
        ID2D1DeviceContext context,
        TextLayoutCache textCache,
        ThreadItemPlan item,
        Vector2 origin,
        RgbaColor futureColor,
        RgbaColor settledColor,
        RgbaColor activeColor,
        float layerAlpha,
        double t,
        bool isActiveBubble,
        bool reducedMotion)
    {
        if (item.Words.Count == 0 || layerAlpha <= 0.004f) return;

        IDWriteTextFormat fmt = textCache.GetOrCreateFormat(
            fontFamilyName: item.FontFamily,
            fontSizeDip: item.FontSizeDip,
            fontWeight: item.FontWeight,
            wordWrapping: WordWrapping.Wrap,
            lineSpacingDip: item.LineSpacingDip,
            baselineDip: item.BaselineDip);
        using IDWriteTextLayout layout = textCache.WriteFactory.CreateTextLayout(
            item.Text,
            fmt,
            item.MaxLayoutWidthDip,
            item.TextHeightDip * 4f + 64f);

        // High-legibility unsung words (>= 4.6:1 on deepened periwinkle, >= 6.2:1 on dark incoming!)
        using ID2D1SolidColorBrush baseBrush = context.CreateSolidColorBrush(
            isActiveBubble ? futureColor.ToColor4(0.84f * layerAlpha) : settledColor.ToColor4(0.92f * layerAlpha));

        List<ID2D1SolidColorBrush> spanBrushes = new(item.Words.Count);
        try
        {
            for (int w = 0; w < item.Words.Count; w++)
            {
                ThreadWordPlan wp = item.Words[w];
                if (wp.Utf16Length <= 0) continue;

                TextRange range = new((uint)wp.Utf16Start, (uint)wp.Utf16Length);
                if (t < wp.StartSeconds && isActiveBubble)
                {
                    continue;
                }

                float revealT = reducedMotion
                    ? 1f
                    : Math.Clamp((float)((t - wp.StartSeconds) / 0.12), 0f, 1f);

                bool isSungNow = t >= wp.StartSeconds && t <= wp.EndSeconds + 0.14;
                layout.SetFontWeight(isSungNow ? FontWeight.Bold : FontWeight.SemiBold, range);

                RgbaColor c = isSungNow
                    ? RgbaColor.Lerp(settledColor, activeColor, revealT)
                    : settledColor;

                ID2D1SolidColorBrush wb = context.CreateSolidColorBrush(c.ToColor4(layerAlpha));
                spanBrushes.Add(wb);
                layout.SetDrawingEffect(wb, range);
            }

            context.DrawTextLayout(origin, layout, baseBrush, DrawTextOptions.EnableColorFont);
        }
        finally
        {
            for (int i = 0; i < spanBrushes.Count; i++)
            {
                spanBrushes[i].Dispose();
            }
        }
    }

    private void RenderPlainTextPreview(
        ID2D1DeviceContext context,
        TextLayoutCache textCache,
        NativeThreadScenePlan plan,
        NativeDesignSchedule schedule,
        in SceneFrameState state)
    {
        IReadOnlyList<ThreadItemPlan> items = plan.Items;
        int previewCount = Math.Min(3, items.Count);
        int latest = previewCount - 1;
        double previewTime = items[latest].EndSeconds + 0.5;
        double virtualScrollBottom = items[latest].StaticBottomDip;
        Rect stageColumn = new(plan.ColumnLeftDip, 0f, plan.ColumnWidthDip, state.HeightDip);

        float headerH = 68f * plan.ViewportScale;
        float topY = state.HeightDip * 0.12f;
        DrawThreadHeaderBar(context, textCache, state.Document, stageColumn, topY, headerH, previewTime, plan.ViewportScale, 0.96f);

        int nextCardSlot = 0;
        for (int i = 0; i <= latest; i++)
        {
            int depth = latest - i;
            float ds = depth == 0 ? 1.0f : depth == 1 ? 0.93f : 0.86f;
            float da = depth == 0 ? 1.0f : depth == 1 ? 0.72f : 0.42f;
            RenderDepthThreadItem(
                context, textCache, _cardSurfaces, ref nextCardSlot, plan, schedule,
                items[i], depth, ds, depth * 2.8f * plan.ViewportScale, 0f, topY + headerH + 14f * plan.ViewportScale,
                latest, virtualScrollBottom, state.HeightDip * 0.82f, da,
                previewTime, 0f, reducedMotion: true);
        }
    }

    private static float ComputeMasterThreadAlpha(
        IReadOnlyList<ThreadItemPlan> items,
        int latestStartedIndex,
        double t,
        double documentDurationSeconds)
    {
        double fadeStart = Math.Max(items[^1].EndSeconds + 0.9, documentDurationSeconds - 1.1);
        if (latestStartedIndex == items.Count - 1 && t > fadeStart)
        {
            float outT = Math.Clamp((float)((t - fadeStart) / 0.95), 0f, 1f);
            return 1f - MotionMath.Ease(outT, EasingKind.SineInOut);
        }

        return 1f;
    }

    private static string ExtractInitials(string name)
    {
        string[] parts = name.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length == 0) return "AL";
        if (parts.Length == 1) return parts[0].Length >= 2 ? parts[0][..2].ToUpperInvariant() : parts[0].ToUpperInvariant();
        return $"{char.ToUpperInvariant(parts[0][0])}{char.ToUpperInvariant(parts[1][0])}";
    }

    private NativeThreadScenePlan GetOrBuildPlan(TextLayoutCache textCache, in SceneFrameState state)
    {
        var key = new PlanCacheKey(
            TrackId: state.Document.TrackId,
            LineCount: state.Document.Lines.Count,
            FirstLineText: state.Document.Lines.Count > 0 ? state.Document.Lines[0].Text : string.Empty,
            LastLineText: state.Document.Lines.Count > 0 ? state.Document.Lines[^1].Text : string.Empty,
            Precision: state.Document.Precision,
            WidthPx: (int)MathF.Round(state.WidthDip * 2f),
            HeightPx: (int)MathF.Round(state.HeightDip * 2f),
            TextScaleBucket: (int)MathF.Round(state.TextSizeScale * 100f),
            FontFamilyName: state.FontFamilyName,
            Seed: state.DeterministicSeed);

        if (_cachedPlan is not null && _cachedKey == key)
        {
            return _cachedPlan;
        }

        NativeThreadScenePlan built = NativeThreadPlanner.BuildPlan(textCache, in state);
        _cachedKey = key;
        _cachedPlan = built;
        return built;
    }

    private NativeDesignSchedule GetOrBuildSchedule(LyricDocument doc, uint songSeed)
    {
        if (_cachedSchedule is not null &&
            _cachedScheduleSeed == songSeed &&
            _cachedScheduleLineCount == doc.Lines.Count &&
            string.Equals(_cachedScheduleTrackId, doc.TrackId, StringComparison.Ordinal))
        {
            return _cachedSchedule;
        }

        _cachedSchedule = NativeDesignRichCards.BuildSchedule(doc, songSeed);
        _cachedScheduleSeed = songSeed;
        _cachedScheduleTrackId = doc.TrackId;
        _cachedScheduleLineCount = doc.Lines.Count;
        return _cachedSchedule;
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _cardSurfaces.Dispose();
    }

    private readonly record struct PlanCacheKey(
        string TrackId,
        int LineCount,
        string FirstLineText,
        string LastLineText,
        TimingPrecision Precision,
        int WidthPx,
        int HeightPx,
        int TextScaleBucket,
        string FontFamilyName,
        uint Seed);
}
