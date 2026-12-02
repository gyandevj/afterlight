using System.Numerics;
using Afterlight.Core;
using Afterlight.Rendering.Text;
using Vortice.Direct2D1;
using Vortice.DirectWrite;
using Vortice.Mathematics;

namespace Afterlight.Rendering.Scenes.NativeThread;

/// <summary>
/// Hero scene renderer for <see cref="StyleId.NativeDesign"/>:
/// - Compact centered floating message column (~30.6% of 16:9 width) with natural left/right
///   incoming/outgoing alignment asymmetry on pure black / transparent overlay.
/// - Curated warm dark amber incoming bubbles, muted cool periwinkle-slate outgoing bubbles with
///   lower-right curved tails, and integrated vector map / abstract waveform cards.
/// - Pre-computed DirectWrite wrapped text layouts so bubble dimensions and adjacent cards stay
///   100% steady with zero width or baseline jitter as words reveal on their exact cues.
/// - Smooth upward stack lift (~280ms cubic ease-out, or clean instant step under ReducedMotion)
///   and spatial top-gradient dissolve matching <c>snapgram.io_yy54ppdsj2zr.mp4</c>.
/// </summary>
public sealed class NativeThreadSceneRenderer : ISceneRenderer, IDisposable
{
    private const double LiftDurationSeconds = 0.28;
    private const double BubbleAppearDurationSeconds = 0.18;

    private readonly NativeThreadCardSurfaceCache _cardSurfaces = new();
    private PlanCacheKey _cachedKey;
    private NativeThreadScenePlan? _cachedPlan;
    private bool _disposed;

    public StyleId StyleId => StyleId.NativeDesign;
    public string DisplayName => "Native Design";
    public string FamilyName => "Native Design";
    public string Description => "Curated message thread with word-by-word bubble reveal and vector map cards.";
    public bool PreservesCuratedPalette => true;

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

        if (state.Document.Precision == TimingPrecision.PlainText)
        {
            RenderPlainTextPreview(context, textCache, plan, in state);
            return;
        }

        double t = state.TimeSeconds;
        IReadOnlyList<ThreadItemPlan> items = plan.Items;

        // Nothing visible before the first message cue starts
        if (t < items[0].StartSeconds - 0.01)
        {
            return;
        }

        // Determine highest started item index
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

        // Gentle end-of-track loop/outro fade or extended instrumental gap fade
        float masterAlpha = ComputeMasterThreadAlpha(items, latestStartedIndex, t, state.Document.DurationSeconds);
        if (masterAlpha <= 0.003f)
        {
            return;
        }

        // Compute deterministic continuous upward scroll offset:
        // When only item 0 is on screen, center it slightly higher; as items 1..k arrive,
        // smoothly lift the stack upward by each new item's exact pre-computed height + gap!
        double virtualScrollBottom = items[0].StaticBottomDip;
        float singleItemCenterLift = items[0].BubbleHeightDip * 0.22f;

        for (int i = 1; i <= latestStartedIndex; i++)
        {
            float liftEase = state.ReducedMotion
                ? 1f
                : EaseOutCubic((float)((t - items[i].StartSeconds) / LiftDurationSeconds));
            double delta = items[i].StaticBottomDip - items[i - 1].StaticBottomDip;
            virtualScrollBottom += delta * liftEase;
            if (i == 1)
            {
                singleItemCenterLift *= (1f - liftEase);
            }
        }

        float screenAnchorBottomY = plan.ScreenBottomAnchorY - singleItemCenterLift;

        // Determine visible window of recent items (up to 4 items: newest + up to 3 older context items)
        int minIndex = Math.Max(0, latestStartedIndex - 3);
        int nextCardSlot = 0;

        // Render older context items inside a vertical top-gradient opacity mask so cards moving upward
        // dissolve smoothly into #000000 / transparent at the top of the thread column (matching reel 08.80s-10.20s!)
        bool hasVisibleOlderItems = false;
        for (int i = minIndex; i < latestStartedIndex; i++)
        {
            if (ComputeOlderItemAlpha(items, i, latestStartedIndex, t, state.ReducedMotion) * masterAlpha > 0.004f)
            {
                hasVisibleOlderItems = true;
                break;
            }
        }

        if (hasVisibleOlderItems)
        {
            using ID2D1GradientStopCollection maskStops = context.CreateGradientStopCollection(
            [
                new GradientStop { Position = 0f, Color = new Color4(1f, 1f, 1f, 0f) },
                new GradientStop { Position = 0.45f, Color = new Color4(1f, 1f, 1f, 0.42f) },
                new GradientStop { Position = 1f, Color = new Color4(1f, 1f, 1f, 1f) }
            ]);
            using ID2D1LinearGradientBrush topMaskBrush = context.CreateLinearGradientBrush(
                new LinearGradientBrushProperties
                {
                    StartPoint = new Vector2(0f, plan.TopMaskZeroY),
                    EndPoint = new Vector2(0f, plan.TopMaskFullY)
                },
                maskStops);

            LayerParameters1 maskLayerParams = new()
            {
                ContentBounds = new Rect(0f, 0f, state.WidthDip, state.HeightDip),
                GeometricMask = null,
                MaskAntialiasMode = AntialiasMode.PerPrimitive,
                MaskTransform = Matrix3x2.Identity,
                Opacity = 1f,
                OpacityBrush = topMaskBrush,
                LayerOptions = LayerOptions1.None
            };

            context.PushLayer(maskLayerParams, null!);
            try
            {
                for (int i = minIndex; i < latestStartedIndex; i++)
                {
                    float ageAlpha = ComputeOlderItemAlpha(items, i, latestStartedIndex, t, state.ReducedMotion) * masterAlpha;
                    if (ageAlpha <= 0.004f)
                    {
                        continue;
                    }

                    RenderThreadItem(
                        context,
                        textCache,
                        _cardSurfaces,
                        ref nextCardSlot,
                        plan,
                        items[i],
                        latestStartedIndex,
                        virtualScrollBottom,
                        screenAnchorBottomY,
                        ageAlpha,
                        t,
                        state.ReducedMotion);
                }
            }
            finally
            {
                context.PopLayer();
            }
        }

        // Render newest active item unmasked so tall active cards (e.g. LocationMap at t=10.8s) remain 100% crisp
        RenderThreadItem(
            context,
            textCache,
            _cardSurfaces,
            ref nextCardSlot,
            plan,
            items[latestStartedIndex],
            latestStartedIndex,
            virtualScrollBottom,
            screenAnchorBottomY,
            masterAlpha,
            t,
            state.ReducedMotion);
    }

    private static void RenderThreadItem(
        ID2D1DeviceContext context,
        TextLayoutCache textCache,
        NativeThreadCardSurfaceCache cardSurfaces,
        ref int nextCardSlot,
        NativeThreadScenePlan plan,
        ThreadItemPlan item,
        int latestStartedIndex,
        double virtualScrollBottom,
        float screenAnchorBottomY,
        float contextAlpha,
        double t,
        bool reducedMotion)
    {
        float appearProgress = reducedMotion
            ? 1f
            : SmoothStep01((float)((t - item.StartSeconds) / BubbleAppearDurationSeconds));
        float itemAlpha = contextAlpha * appearProgress;
        if (itemAlpha <= 0.004f)
        {
            return;
        }

        float entranceSlideY = reducedMotion
            ? 0f
            : (1f - EaseOutCubic((float)((t - item.StartSeconds) / LiftDurationSeconds))) * 5.5f * plan.ViewportScale;

        float topY = (float)(screenAnchorBottomY + (item.StaticTopDip - virtualScrollBottom)) + entranceSlideY;
        if (topY > screenAnchorBottomY + item.BubbleHeightDip * 2f || topY + item.BubbleHeightDip < -10f)
        {
            return;
        }

        bool isOutgoing = item.Speaker == SpeakerRole.Outgoing && item.AttachmentKind == AttachmentKind.None;
        float tailInset = 3.5f * plan.ViewportScale;

        float leftX = isOutgoing
            ? plan.ColumnRightDip - tailInset - item.BubbleWidthDip
            : plan.ColumnLeftDip;

        Rect itemRect = new(leftX, topY, item.BubbleWidthDip, item.BubbleHeightDip);

        bool isCurrentlyActiveLine = (item.ItemIndex == latestStartedIndex) && (t <= item.EndSeconds + 0.15);
        float activeGlow = 0f;
        if (isCurrentlyActiveLine)
        {
            float fadeIn = reducedMotion ? 1f : SmoothStep01((float)((t - item.StartSeconds) / 0.20));
            float fadeOut = t <= item.EndSeconds
                ? 1f
                : 1f - SmoothStep01((float)((t - item.EndSeconds) / 0.25));
            activeGlow = fadeIn * fadeOut;
        }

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
                        NativeThreadPalette.CardLyricSettled,
                        NativeThreadPalette.CardLyricActive,
                        layerLocalAlpha,
                        t,
                        reducedMotion);
                });
            return;
        }

        // Compute tail visibility: retract smoothly if a consecutive bubble from the same speaker arrives right below
        float tailAmount = 1f;
        if (item.HasSameSpeakerNext && latestStartedIndex > item.ItemIndex)
        {
            ThreadItemPlan nextItem = plan.Items[item.ItemIndex + 1];
            float nextAppear = reducedMotion
                ? 1f
                : SmoothStep01((float)((t - nextItem.StartSeconds) / BubbleAppearDurationSeconds));
            tailAmount = 1f - nextAppear;
        }

        using ID2D1PathGeometry bubblePath = NativeThreadBubbleGeometry.CreateBubblePath(
            context.Factory,
            itemRect,
            item.CornerRadiusDip,
            isOutgoing,
            tailAmount);

        RgbaColor fillTop = isOutgoing ? NativeThreadPalette.OutgoingFillTop : NativeThreadPalette.IncomingFillTop;
        RgbaColor fillBottom = isOutgoing ? NativeThreadPalette.OutgoingFillBottom : NativeThreadPalette.IncomingFillBottom;
        RgbaColor borderRest = isOutgoing ? NativeThreadPalette.OutgoingBorderRest : NativeThreadPalette.IncomingBorderRest;
        RgbaColor borderActive = isOutgoing ? NativeThreadPalette.OutgoingBorderActive : NativeThreadPalette.IncomingBorderActive;

        using ID2D1GradientStopCollection fillStops = context.CreateGradientStopCollection(
        [
            new GradientStop { Position = 0f, Color = fillTop.ToColor4(itemAlpha) },
            new GradientStop { Position = 1f, Color = fillBottom.ToColor4(itemAlpha) }
        ]);
        using ID2D1LinearGradientBrush fillBrush = context.CreateLinearGradientBrush(
            new LinearGradientBrushProperties
            {
                StartPoint = new Vector2(itemRect.Left, itemRect.Top),
                EndPoint = new Vector2(itemRect.Left, itemRect.Bottom)
            },
            fillStops);

        RgbaColor borderColor = RgbaColor.Lerp(borderRest, borderActive, activeGlow);
        using ID2D1SolidColorBrush borderBrush = context.CreateSolidColorBrush(borderColor.ToColor4(itemAlpha));

        context.FillGeometry(bubblePath, fillBrush);
        context.DrawGeometry(bubblePath, borderBrush, MathF.Max(0.95f, 1.05f * plan.ViewportScale));

        Vector2 textOrigin = new(
            itemRect.Left + item.PaddingXDip - item.TextLeftOffsetDip,
            itemRect.Top + item.PaddingTopDip);

        RgbaColor settledTextCol = isOutgoing ? NativeThreadPalette.OutgoingTextSettled : NativeThreadPalette.IncomingTextSettled;
        RgbaColor activeTextCol = isOutgoing ? NativeThreadPalette.OutgoingTextActive : NativeThreadPalette.IncomingTextActive;

        DrawTimedBubbleLyrics(
            context,
            textCache,
            item,
            textOrigin,
            settledTextCol,
            activeTextCol,
            itemAlpha,
            t,
            reducedMotion);
    }

    private static void DrawTimedBubbleLyrics(
        ID2D1DeviceContext context,
        TextLayoutCache textCache,
        ThreadItemPlan item,
        Vector2 textOrigin,
        RgbaColor settledColor,
        RgbaColor activeColor,
        float baseAlpha,
        double t,
        bool reducedMotion)
    {
        if (string.IsNullOrEmpty(item.Text) || item.Words.Count == 0 || baseAlpha <= 0.004f)
        {
            return;
        }

        IDWriteTextLayout layout = textCache.GetOrCreateLayout(
            text: item.Text,
            fontFamilyName: item.FontFamily,
            fontSizeDip: item.FontSizeDip,
            maxWidthDip: item.MaxLayoutWidthDip,
            maxHeightDip: item.BubbleHeightDip * 2f + 64f,
            fontWeight: item.FontWeight,
            wordWrapping: WordWrapping.Wrap,
            lineSpacingDip: item.LineSpacingDip,
            baselineDip: item.BaselineDip);

        IReadOnlyList<ThreadWordPlan> words = item.Words;
        ThreadWordPlan lastWord = words[^1];

        // Fast path: once every word in the bubble has finished revealing and settling, draw full layout once!
        double lastRevealDur = ComputeWordRevealDuration(lastWord, reducedMotion);
        if (t >= lastWord.EndSeconds + 0.12 && t >= lastWord.StartSeconds + lastRevealDur + 0.05)
        {
            using ID2D1SolidColorBrush fullSettledBrush = context.CreateSolidColorBrush(settledColor.ToColor4(baseAlpha));
            context.DrawTextLayout(textOrigin, layout, fullSettledBrush, DrawTextOptions.EnableColorFont);
            return;
        }

        // Determine largest contiguous prefix of completely settled words [0 .. settledCount - 1]
        int settledCount = 0;
        for (int i = 0; i < words.Count; i++)
        {
            ThreadWordPlan w = words[i];
            double revDur = ComputeWordRevealDuration(w, reducedMotion);
            bool isRevealed = t >= w.StartSeconds + revDur;
            bool isPastActive = (i + 1 < words.Count && t >= words[i + 1].StartSeconds + 0.08) || (t >= w.EndSeconds + 0.12);
            if (isRevealed && isPastActive)
            {
                settledCount = i + 1;
            }
            else
            {
                break;
            }
        }

        // 1. Draw the entire contiguous settled prefix in one seamless clip per wrapped line
        if (settledCount > 0)
        {
            int settledEndUtf16 = words[settledCount - 1].Utf16End;
            IReadOnlyList<TextSpanBounds> prefixSpans = TextLayoutCache.HitTestRange(layout, 0, settledEndUtf16);
            using ID2D1SolidColorBrush settledBrush = context.CreateSolidColorBrush(settledColor.ToColor4(baseAlpha));
            DrawClippedLayoutSpans(context, layout, textOrigin, item.Text, 0, settledEndUtf16, prefixSpans, settledBrush);
        }

        // 2. Draw any currently revealing or active words from settledCount onward
        for (int i = settledCount; i < words.Count; i++)
        {
            ThreadWordPlan w = words[i];
            if (t < w.StartSeconds)
            {
                break;
            }

            double revDur = ComputeWordRevealDuration(w, reducedMotion);
            float wordAlpha = reducedMotion
                ? 1f
                : SmoothStep01((float)((t - w.StartSeconds) / revDur));

            if (wordAlpha <= 0.004f)
            {
                continue;
            }

            // Active word subtly glows warm/crisp while sung, settling smoothly into settledColor
            float activeMix = 0f;
            if (t <= w.EndSeconds)
            {
                activeMix = wordAlpha;
            }
            else
            {
                activeMix = 1f - SmoothStep01((float)((t - w.EndSeconds) / 0.12));
            }

            RgbaColor wordCol = RgbaColor.Lerp(settledColor, activeColor, activeMix);
            using ID2D1SolidColorBrush wordBrush = context.CreateSolidColorBrush(wordCol.ToColor4(baseAlpha * wordAlpha));

            IReadOnlyList<TextSpanBounds> spans = TextLayoutCache.HitTestRange(layout, w.Utf16Start, w.Utf16Length);
            DrawClippedLayoutSpans(context, layout, textOrigin, item.Text, w.Utf16Start, w.Utf16End, spans, wordBrush);
        }
    }

    private static void DrawClippedLayoutSpans(
        ID2D1DeviceContext context,
        IDWriteTextLayout layout,
        Vector2 textOrigin,
        string fullText,
        int utf16Start,
        int utf16End,
        IReadOnlyList<TextSpanBounds> spans,
        ID2D1SolidColorBrush brush)
    {
        if (spans.Count == 0)
        {
            return;
        }

        // Expand slightly into surrounding whitespace & vertical ascender/descender overhang
        // without crossing into adjacent non-whitespace glyph cells.
        float padLeft = (utf16Start == 0 || char.IsWhiteSpace(fullText[utf16Start - 1])) ? 2.5f : 0f;
        float padRight = (utf16End >= fullText.Length || char.IsWhiteSpace(fullText[utf16End])) ? 2.5f : 0f;
        const float padY = 4.0f;

        for (int s = 0; s < spans.Count; s++)
        {
            TextSpanBounds b = spans[s];
            if (b.WidthDip <= 0.01f || b.HeightDip <= 0.01f)
            {
                continue;
            }

            Rect clip = new(
                textOrigin.X + b.XDip - padLeft,
                textOrigin.Y + b.YDip - padY,
                b.WidthDip + padLeft + padRight,
                b.HeightDip + padY * 2f);

            context.PushAxisAlignedClip(clip, AntialiasMode.PerPrimitive);
            context.DrawTextLayout(textOrigin, layout, brush, DrawTextOptions.EnableColorFont);
            context.PopAxisAlignedClip();
        }
    }

    private void RenderPlainTextPreview(
        ID2D1DeviceContext context,
        TextLayoutCache textCache,
        NativeThreadScenePlan plan,
        in SceneFrameState state)
    {
        int count = Math.Min(3, plan.Items.Count);
        if (count == 0)
        {
            return;
        }

        double virtualScrollBottom = plan.Items[count - 1].StaticBottomDip;
        float screenAnchorBottomY = plan.ScreenBottomAnchorY;
        int nextCardSlot = 0;

        for (int i = 0; i < count; i++)
        {
            ThreadItemPlan item = plan.Items[i];
            float alpha = i == 0 && count == 3 ? 0.65f : 1.0f;
            RenderThreadItem(
                context,
                textCache,
                _cardSurfaces,
                ref nextCardSlot,
                plan,
                item,
                count - 1,
                virtualScrollBottom,
                screenAnchorBottomY,
                alpha,
                item.EndSeconds + 1.0,
                reducedMotion: true);
        }
    }

    private static double ComputeWordRevealDuration(ThreadWordPlan w, bool reducedMotion)
    {
        if (reducedMotion)
        {
            return 0.001;
        }

        double wordDur = Math.Max(0.04, w.EndSeconds - w.StartSeconds);
        return Math.Clamp(wordDur * 0.28, 0.045, 0.105);
    }

    private static float ComputeOlderItemAlpha(
        IReadOnlyList<ThreadItemPlan> items,
        int itemIndex,
        int latestStartedIndex,
        double t,
        bool reducedMotion)
    {
        int age = latestStartedIndex - itemIndex;
        if (age <= 0)
        {
            return 1f;
        }

        // If there was a real vocal silence (>= 0.95s) before the newest item arrived (such as 6.8..8.0s before
        // the LocationMap card in the demo), let the previous phrase dissolve smoothly as the new card lifts in!
        if (age == 1)
        {
            double gapBeforeNewest = items[latestStartedIndex].StartSeconds - items[itemIndex].EndSeconds;
            if (gapBeforeNewest >= 0.95 && items[latestStartedIndex].AttachmentKind != AttachmentKind.None)
            {
                double fadeDur = reducedMotion ? 0.02 : 0.34;
                float fadeOut = SmoothStep01((float)((t - items[latestStartedIndex].StartSeconds) / fadeDur));
                return 1f - fadeOut;
            }
            return 1f;
        }

        if (age == 2)
        {
            // If itemIndex is a tall attachment card (e.g. Map Card when line 3 arrives at 16.0s),
            // fade it out cleanly over ~320ms as the 2nd follow-up lifts in (matching reel 11.40s!).
            // For compact single-line text bubbles, retain subtle context (~0.58) that dissolves into top mask.
            double fadeStart = items[latestStartedIndex].StartSeconds;
            double fadeDur = reducedMotion ? 0.02 : 0.32;
            float stepProgress = SmoothStep01((float)((t - fadeStart) / fadeDur));

            if (items[itemIndex].AttachmentKind != AttachmentKind.None)
            {
                return 1f - stepProgress;
            }

            return Lerp(1f, 0.56f, stepProgress);
        }

        // age == 3: fade from 0.56 -> 0.0 as the 3rd newer item arrives
        {
            double fadeStart = items[latestStartedIndex].StartSeconds;
            double fadeDur = reducedMotion ? 0.02 : 0.28;
            float stepProgress = SmoothStep01((float)((t - fadeStart) / fadeDur));
            float startAlpha = items[itemIndex].AttachmentKind != AttachmentKind.None ? 0f : 0.56f;
            return startAlpha * (1f - stepProgress);
        }
    }

    private static float ComputeMasterThreadAlpha(
        IReadOnlyList<ThreadItemPlan> items,
        int latestStartedIndex,
        double t,
        double trackDurationSeconds)
    {
        float alpha = 1f;
        ThreadItemPlan current = items[latestStartedIndex];

        // Dissolve gently across very long mid-song instrumental breaks (> 5.0s silence)
        if (latestStartedIndex + 1 < items.Count)
        {
            double nextStart = items[latestStartedIndex + 1].StartSeconds;
            if (nextStart - current.EndSeconds > 5.0 && t > current.EndSeconds + 3.6)
            {
                alpha *= 1f - SmoothStep01((float)((t - (current.EndSeconds + 3.6)) / 0.8));
            }
        }
        else
        {
            // Final item of track: gently fade to loop/end point (e.g. 19.35s..19.95s of 20.0s demo)
            double outroStart = trackDurationSeconds > current.StartSeconds + 0.8
                ? Math.Max(current.EndSeconds - 0.35, trackDurationSeconds - 0.68)
                : current.EndSeconds + 2.0;

            if (t > outroStart)
            {
                double outroDur = Math.Max(0.25, (trackDurationSeconds > outroStart ? trackDurationSeconds - 0.04 : outroStart + 0.60) - outroStart);
                alpha *= 1f - SmoothStep01((float)((t - outroStart) / outroDur));
            }
        }

        return alpha;
    }

    private NativeThreadScenePlan GetOrBuildPlan(TextLayoutCache textCache, in SceneFrameState state)
    {
        int widthKey = (int)MathF.Round(state.WidthDip * 4f);
        int heightKey = (int)MathF.Round(state.HeightDip * 4f);
        int dpiKey = (int)MathF.Round(state.DpiScale * 100f);
        int textScaleKey = (int)MathF.Round(state.TextSizeScale * 100f);

        PlanCacheKey key = new(
            state.Document,
            widthKey,
            heightKey,
            dpiKey,
            textScaleKey,
            state.FontFamilyName ?? string.Empty,
            state.DeterministicSeed);

        if (_cachedPlan is not null && _cachedKey.Equals(key))
        {
            return _cachedPlan;
        }

        NativeThreadScenePlan built = NativeThreadPlanner.BuildPlan(textCache, in state);
        _cachedKey = key;
        _cachedPlan = built;
        return built;
    }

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

    private static float Lerp(float a, float b, float t) => a + (b - a) * Math.Clamp(t, 0f, 1f);

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _cardSurfaces.Dispose();
    }

    private readonly record struct PlanCacheKey(
        LyricDocument Document,
        int WidthQuarters,
        int HeightQuarters,
        int DpiHundredths,
        int TextScaleHundredths,
        string FontFamily,
        uint Seed);
}
