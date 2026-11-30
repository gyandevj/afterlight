using System.Numerics;
using Afterlight.Core;
using Afterlight.Rendering.Text;
using Vortice.Direct2D1;
using Vortice.DirectWrite;
using Vortice.Mathematics;

namespace Afterlight.Rendering.Scenes.NativeFamily;

/// <summary>
/// <see cref="StyleId.NativeDesignNotifications"/> lyric scene renderer:
/// - Lines arrive in a compact stack of translucent system-inspired notification banners.
/// - Each card leads with a small original vector glyph and compact header, then the timed lyric.
/// - Older cards compress in scale and depth behind the newest cards.
/// - Occasionally incorporates a compact calendar schedule or music mini-widget to vary the stack.
/// - Rendered 100% inside our Direct2D canvas without emitting OS notifications.
/// </summary>
public sealed class NativeNotificationsSceneRenderer : ISceneRenderer
{
    private const double TransitionDurationSeconds = 0.28;

    private enum CardWidgetKind
    {
        StandardBanner,
        CalendarEvent,
        MusicNowPlaying
    }

    private static readonly (string AppName, RgbaColor BadgeBg, RgbaColor BadgeFg)[] AppHeaders =
    [
        ("AFTERLIGHT", RgbaColor.FromHex("#3A2238"), RgbaColor.FromHex("#F092C8")),
        ("CALENDAR", RgbaColor.FromHex("#362618"), RgbaColor.FromHex("#F2B880")),
        ("NOW PLAYING", RgbaColor.FromHex("#1F2844"), RgbaColor.FromHex("#92ACEF")),
        ("REMINDERS", RgbaColor.FromHex("#1B2E28"), RgbaColor.FromHex("#82DFB8"))
    ];

    public StyleId StyleId => StyleId.NativeDesignNotifications;
    public string DisplayName => "Native Design Notifications";
    public string FamilyName => "Native Design";
    public string Description => "Translucent system-inspired notification stack with compressing older cards and mini-widgets.";
    public bool PreservesCuratedPalette => true;

    public void Render(
        ID2D1DeviceContext context,
        IDWriteFactory writeFactory,
        TextLayoutCache textCache,
        in SceneFrameState state)
    {
        if (state.Document.Lines.Count == 0 ||
            state.Document.Precision == TimingPrecision.Instrumental ||
            state.WidthDip <= 16f ||
            state.HeightDip <= 16f)
        {
            return;
        }

        textCache.SyncFrameContext(state.DpiScale, state.FontFamilyName);

        float width = state.WidthDip;
        float height = state.HeightDip;
        float viewportScale = Math.Clamp(MathF.Min(width / 1920f, height / 1080f), 0.12f, 3.0f);
        float textScale = Math.Clamp(state.TextSizeScale > 0.05f ? state.TextSizeScale : 1f, 0.65f, 1.65f);
        float metricScale = viewportScale * textScale;
        float columnScale = viewportScale * MathF.Pow(textScale, 0.72f);

        float baseCardWidth = Math.Clamp(568f * columnScale, MathF.Min(200f, width * 0.88f), width * 0.88f);
        string fontFamily = NativeFamilyTextRenderer.ResolveFontFamily(state.FontFamilyName);

        List<NotificationCardPlan> cards = BuildCards(textCache, in state, fontFamily, baseCardWidth, columnScale, metricScale);
        if (cards.Count == 0)
        {
            return;
        }

        bool isPlainText = state.Document.Precision == TimingPrecision.PlainText;
        double t = isPlainText ? cards[Math.Min(2, cards.Count - 1)].EndSeconds + 0.4 : state.TimeSeconds;

        if (!isPlainText && t < cards[0].StartSeconds - 0.02)
        {
            return;
        }

        int latestStarted = isPlainText ? Math.Min(2, cards.Count - 1) : -1;
        if (!isPlainText)
        {
            for (int i = 0; i < cards.Count; i++)
            {
                if (t >= cards[i].StartSeconds)
                {
                    latestStarted = i;
                }
                else
                {
                    break;
                }
            }
        }

        if (latestStarted < 0)
        {
            return;
        }

        float masterAlpha = ComputeMasterAlpha(cards, latestStarted, t, state.Document.DurationSeconds, isPlainText);
        if (masterAlpha <= 0.004f)
        {
            return;
        }

        float stepProgress = (latestStarted > 0 && !state.ReducedMotion && !isPlainText)
            ? NativeFamilyTextRenderer.EaseOutCubic((float)((t - cards[latestStarted].StartSeconds) / TransitionDurationSeconds))
            : 1f;

        // Compute the upper context card's top Y so compressed older cards tuck cleanly above its top edge
        float stackCenterY = height * 0.495f;
        float upperContextHeight = latestStarted >= 1 ? cards[latestStarted - 1].CardHeightDip : cards[latestStarted].CardHeightDip;
        float upperCardTopY = latestStarted == 0
            ? stackCenterY - cards[0].CardHeightDip * 0.5f
            : Lerp(stackCenterY + 6f * viewportScale, stackCenterY - upperContextHeight - 8f * viewportScale, stepProgress);

        // Render from oldest compressed card (back of stack) to newest front card (depth 0)
        int maxDepth = Math.Min(3, latestStarted);
        for (int depth = maxDepth; depth >= 0; depth--)
        {
            int idx = latestStarted - depth;
            float effectiveDepth = depth == 0 ? 0f : (depth - 1f + stepProgress);

            DrawNotificationCard(
                context,
                textCache,
                cards[idx],
                width * 0.5f,
                stackCenterY,
                upperCardTopY,
                latestStarted == 0,
                baseCardWidth,
                viewportScale,
                columnScale,
                metricScale,
                depth,
                effectiveDepth,
                stepProgress,
                masterAlpha,
                t,
                state.ReducedMotion || isPlainText);
        }
    }

    private static void DrawNotificationCard(
        ID2D1DeviceContext context,
        TextLayoutCache textCache,
        NotificationCardPlan card,
        float screenCenterX,
        float stackCenterY,
        float upperCardTopY,
        bool isSingleCardOnScreen,
        float baseCardWidth,
        float viewportScale,
        float columnScale,
        float metricScale,
        int discreteDepth,
        float effectiveDepth,
        float newestStepProgress,
        float masterAlpha,
        double t,
        bool reducedMotion)
    {
        // Depth 0 is the front active card; Depth 1 sits directly above it as readable context;
        // Depth >= 2 compresses behind Depth 1 with progressively narrower width and darker translucency.
        float scaleFactor;
        float topY;
        float cardAlpha;

        float newestH = card.CardHeightDip;
        if (discreteDepth == 0)
        {
            scaleFactor = reducedMotion ? 1f : (0.96f + 0.04f * newestStepProgress);
            float slideIn = reducedMotion ? 0f : (1f - newestStepProgress) * 16f * viewportScale;
            topY = isSingleCardOnScreen
                ? (stackCenterY - newestH * 0.5f + slideIn)
                : (stackCenterY + 6f * viewportScale + slideIn);
            cardAlpha = (reducedMotion ? 1f : NativeFamilyTextRenderer.SmoothStep01(newestStepProgress * 1.35f)) * masterAlpha;
        }
        else if (discreteDepth == 1)
        {
            scaleFactor = Lerp(1.0f, 0.965f, newestStepProgress);
            topY = upperCardTopY;
            cardAlpha = Lerp(1.0f, 0.94f, newestStepProgress) * masterAlpha;
        }
        else
        {
            // Compressed cards tucked cleanly behind the upper card's top border (28 DIPs peek for depth 2, 42 DIPs for depth 3)
            float compressIndex = effectiveDepth - 1f; // 1.0 .. 2.0+
            scaleFactor = Math.Clamp(0.965f - compressIndex * 0.055f, 0.82f, 0.965f);
            float peekOffset = (compressIndex <= 1.05f ? 28f * compressIndex : (28f + (compressIndex - 1f) * 14f)) * viewportScale;
            topY = upperCardTopY - peekOffset;
            cardAlpha = Math.Clamp(0.76f - (compressIndex - 1f) * 0.38f, 0f, 0.78f) * masterAlpha;
        }

        if (cardAlpha <= 0.005f)
        {
            return;
        }

        float w = baseCardWidth * scaleFactor;
        float h = newestH * scaleFactor;
        float left = screenCenterX - w * 0.5f;
        Rect cardRect = new(left, topY, w, h);
        float radius = 20f * columnScale * scaleFactor;
        RoundedRectangle cardRr = new() { Rect = cardRect, RadiusX = radius, RadiusY = radius };

        // Solid-backed dark translucent notification material so front cards cleanly occlude compressed cards behind them
        RgbaColor fillTop = discreteDepth == 0
            ? RgbaColor.FromHex("#222636", 1.0f)
            : RgbaColor.FromHex("#1A1D2A", 1.0f);
        RgbaColor fillBottom = discreteDepth == 0
            ? RgbaColor.FromHex("#1A1D2B", 1.0f)
            : RgbaColor.FromHex("#141620", 1.0f);

        using ID2D1GradientStopCollection stops = context.CreateGradientStopCollection(
        [
            new GradientStop { Position = 0f, Color = fillTop.ToColor4(cardAlpha) },
            new GradientStop { Position = 1f, Color = fillBottom.ToColor4(cardAlpha) }
        ]);
        using ID2D1LinearGradientBrush bgBrush = context.CreateLinearGradientBrush(
            new LinearGradientBrushProperties
            {
                StartPoint = new Vector2(cardRect.Left, cardRect.Top),
                EndPoint = new Vector2(cardRect.Left, cardRect.Bottom)
            },
            stops);

        RgbaColor borderCol = discreteDepth == 0
            ? RgbaColor.FromHex("#545E82", 0.52f)
            : RgbaColor.FromHex("#3A415C", 0.38f);
        using ID2D1SolidColorBrush borderBrush = context.CreateSolidColorBrush(borderCol.ToColor4(cardAlpha));

        context.FillRoundedRectangle(cardRr, bgBrush);
        context.DrawRoundedRectangle(cardRr, borderBrush, MathF.Max(1.0f, 1.1f * viewportScale));

        // Depth >= 3 shows only the compressed glass card rim peeking behind Depth 2
        if (discreteDepth >= 3)
        {
            return;
        }

        float padX = 18f * columnScale * scaleFactor;
        float padTop = 13f * metricScale * scaleFactor;
        float s = metricScale * scaleFactor;

        // 1. Header Row: original vector app glyph badge + compact header label + relative time
        var headerStyle = AppHeaders[card.HeaderIndex % AppHeaders.Length];
        float badgeSize = 22f * s;
        Rect badgeRect = new(cardRect.Left + padX, cardRect.Top + padTop, badgeSize, badgeSize);
        RoundedRectangle badgeRr = new() { Rect = badgeRect, RadiusX = 6f * s, RadiusY = 6f * s };

        using ID2D1SolidColorBrush badgeBg = context.CreateSolidColorBrush(headerStyle.BadgeBg.ToColor4(cardAlpha));
        using ID2D1SolidColorBrush badgeFg = context.CreateSolidColorBrush(headerStyle.BadgeFg.ToColor4(cardAlpha));
        context.FillRoundedRectangle(badgeRr, badgeBg);

        Vector2 badgeCenter = new(badgeRect.Left + badgeSize * 0.5f, badgeRect.Top + badgeSize * 0.5f);
        DrawNotificationAppGlyph(context, badgeCenter, s * 0.88f, card.WidgetKind, badgeFg);

        (IDWriteTextLayout appLayout, TextMeasurement appMetrics) = textCache.GetMeasuredLayout(
            text: card.HeaderTitle,
            fontFamilyName: card.FontFamily,
            fontSizeDip: 12.2f * s,
            maxWidthDip: w * 0.6f,
            maxHeightDip: badgeSize * 1.4f,
            fontWeight: FontWeight.Bold,
            wordWrapping: WordWrapping.NoWrap);

        using ID2D1SolidColorBrush headerBrush = context.CreateSolidColorBrush(RgbaColor.FromHex("#A4AEC8").ToColor4(cardAlpha));
        context.DrawTextLayout(
            new Vector2(badgeRect.Right + 9f * s - appMetrics.LeftDip, badgeCenter.Y - appMetrics.HeightDip * 0.5f),
            appLayout,
            headerBrush,
            DrawTextOptions.EnableColorFont);

        string timeText = discreteDepth switch
        {
            0 => "now",
            1 => "1m ago",
            _ => $"{discreteDepth}m ago"
        };
        (IDWriteTextLayout timeLayout, TextMeasurement timeMetrics) = textCache.GetMeasuredLayout(
            text: timeText,
            fontFamilyName: card.FontFamily,
            fontSizeDip: 12.0f * s,
            maxWidthDip: 90f * s,
            maxHeightDip: badgeSize * 1.4f,
            fontWeight: FontWeight.Medium,
            wordWrapping: WordWrapping.NoWrap);

        using ID2D1SolidColorBrush timeBrush = context.CreateSolidColorBrush(RgbaColor.FromHex("#6E7792").ToColor4(cardAlpha));
        context.DrawTextLayout(
            new Vector2(cardRect.Right - padX - timeMetrics.WidthDip - timeMetrics.LeftDip, badgeCenter.Y - timeMetrics.HeightDip * 0.5f),
            timeLayout,
            timeBrush,
            DrawTextOptions.EnableColorFont);

        // If compressed deep in stack (depth >= 2), header row alone peeks from behind the upper card!
        if (discreteDepth >= 2)
        {
            return;
        }

        // 2. Body Row: Timed word-by-word lyric
        float bodyTop = badgeRect.Bottom + 9f * s;
        float bodyLeft = cardRect.Left + padX;

        if (card.WidgetKind == CardWidgetKind.CalendarEvent)
        {
            // Left warm amber vertical calendar bar
            Rect bar = new(bodyLeft, bodyTop + 2f * s, 3.5f * s, (cardRect.Bottom - padTop - bodyTop));
            RoundedRectangle barRr = new() { Rect = bar, RadiusX = 1.8f * s, RadiusY = 1.8f * s };
            using ID2D1SolidColorBrush calBarBrush = context.CreateSolidColorBrush(RgbaColor.FromHex("#E6A86E").ToColor4(cardAlpha));
            context.FillRoundedRectangle(barRr, calBarBrush);
            bodyLeft += 12f * s;
        }

        IDWriteTextLayout lyricLayout = textCache.GetOrCreateLayout(
            text: card.Text,
            fontFamilyName: card.FontFamily,
            fontSizeDip: card.LyricFontSizeDip * scaleFactor,
            maxWidthDip: card.MaxLyricWidthDip * scaleFactor,
            maxHeightDip: h * 2f,
            fontWeight: FontWeight.SemiBold,
            wordWrapping: WordWrapping.Wrap,
            lineSpacingDip: card.LyricLineSpacingDip * scaleFactor,
            baselineDip: card.LyricBaselineDip * scaleFactor);

        NativeFamilyTextRenderer.DrawTimedText(
            context,
            lyricLayout,
            card.Text,
            card.Words,
            new Vector2(bodyLeft - card.LyricLeftOffsetDip * scaleFactor, bodyTop),
            settledColor: RgbaColor.FromHex("#F2F4FC"),
            activeColor: RgbaColor.FromHex("#FFFFFF"),
            unrevealedColor: RgbaColor.FromHex("#505872", 0.25f),
            baseAlpha: cardAlpha,
            timeSeconds: t,
            reducedMotion: reducedMotion);

        // 3. Optional Integrated Calendar or Music Mini-Widget Footer Strip
        if (card.WidgetKind != CardWidgetKind.StandardBanner && !string.IsNullOrEmpty(card.WidgetSubtitle))
        {
            float widgetTop = bodyTop + card.LyricHeightDip * scaleFactor + 7f * s;
            Rect pillRect = new(bodyLeft, widgetTop, w - (bodyLeft - cardRect.Left) - padX, 26f * s);
            RoundedRectangle pillRr = new() { Rect = pillRect, RadiusX = 7f * s, RadiusY = 7f * s };

            using ID2D1SolidColorBrush wBg = context.CreateSolidColorBrush(RgbaColor.FromHex("#141722", 0.78f).ToColor4(cardAlpha));
            context.FillRoundedRectangle(pillRr, wBg);

            (IDWriteTextLayout wLayout, TextMeasurement wMetrics) = textCache.GetMeasuredLayout(
                text: card.WidgetSubtitle,
                fontFamilyName: card.FontFamily,
                fontSizeDip: 12.5f * s,
                maxWidthDip: pillRect.Width - 20f * s,
                maxHeightDip: pillRect.Height,
                fontWeight: FontWeight.Medium,
                wordWrapping: WordWrapping.NoWrap);

            RgbaColor wTextCol = card.WidgetKind == CardWidgetKind.CalendarEvent
                ? RgbaColor.FromHex("#D6B288")
                : RgbaColor.FromHex("#9AB0EA");
            using ID2D1SolidColorBrush wTextBrush = context.CreateSolidColorBrush(wTextCol.ToColor4(cardAlpha));

            context.DrawTextLayout(
                new Vector2(pillRect.Left + 10f * s - wMetrics.LeftDip, pillRect.Top + (pillRect.Height - wMetrics.HeightDip) * 0.5f),
                wLayout,
                wTextBrush,
                DrawTextOptions.EnableColorFont);

            // Animated mini equalizer bars on the right of MusicNowPlaying widget
            if (card.WidgetKind == CardWidgetKind.MusicNowPlaying)
            {
                float eqRight = pillRect.Right - 10f * s;
                float eqMidY = pillRect.Top + pillRect.Height * 0.5f;
                for (int b = 0; b < 4; b++)
                {
                    float phase = reducedMotion ? (0.4f + 0.2f * (b % 2)) : (0.45f + 0.45f * MathF.Sin((float)(t * 5.2 + b * 1.3)));
                    float bh = Math.Clamp(phase, 0.25f, 1f) * 12f * s;
                    float bx = eqRight - (3 - b) * 4.2f * s;
                    context.DrawLine(new Vector2(bx, eqMidY - bh * 0.5f), new Vector2(bx, eqMidY + bh * 0.5f), wTextBrush, 2.0f * s);
                }
            }
        }
    }

    private static void DrawNotificationAppGlyph(
        ID2D1DeviceContext context,
        Vector2 center,
        float scale,
        CardWidgetKind kind,
        ID2D1SolidColorBrush brush)
    {
        float stroke = MathF.Max(1.1f, 1.45f * scale);
        if (kind == CardWidgetKind.CalendarEvent)
        {
            Rect cal = new(center.X - 4.8f * scale, center.Y - 4.2f * scale, 9.6f * scale, 8.8f * scale);
            context.DrawRectangle(cal, brush, stroke);
            context.DrawLine(new Vector2(cal.Left, cal.Top + 2.8f * scale), new Vector2(cal.Right, cal.Top + 2.8f * scale), brush, stroke);
        }
        else if (kind == CardWidgetKind.MusicNowPlaying)
        {
            ReadOnlySpan<float> bars = [0.45f, 0.95f, 0.65f, 0.85f];
            for (int i = 0; i < bars.Length; i++)
            {
                float x = center.X + (i - 1.5f) * 2.8f * scale;
                float h = bars[i] * 4.8f * scale;
                context.DrawLine(new Vector2(x, center.Y - h), new Vector2(x, center.Y + h), brush, stroke);
            }
        }
        else
        {
            // Minimalist 4-point spark/bell glyph
            Ellipse core = new(center, 2.8f * scale, 2.8f * scale);
            context.FillEllipse(core, brush);
            Ellipse ring = new(center, 5.4f * scale, 5.4f * scale);
            context.DrawEllipse(ring, brush, stroke * 0.85f);
        }
    }

    private static List<NotificationCardPlan> BuildCards(
        TextLayoutCache textCache,
        in SceneFrameState state,
        string fontFamily,
        float cardWidth,
        float columnScale,
        float metricScale)
    {
        IReadOnlyList<LyricLine> lines = state.Document.Lines;
        List<NotificationCardPlan> cards = new(lines.Count);

        float padX = 18f * columnScale;
        float padTop = 13f * metricScale;
        float badgeSize = 22f * metricScale;
        float lyricFontSize = 22.8f * metricScale;
        float lyricLineSpacing = 29.2f * metricScale;
        float lyricBaseline = 23.4f * metricScale;

        for (int i = 0; i < lines.Count; i++)
        {
            LyricLine line = lines[i];
            if (string.IsNullOrWhiteSpace(line.Text) && line.Words.Count == 0)
            {
                continue;
            }

            (string normText, List<NativeFamilyTextRenderer.WordSpan> spans) =
                NativeFamilyTextRenderer.BuildWordSpans(line.Text, line.Words, line.StartSeconds, line.EndSeconds);

            CardWidgetKind widgetKind = CardWidgetKind.StandardBanner;
            string headerTitle = AppHeaders[i % AppHeaders.Length].AppName;
            string widgetSubtitle = string.Empty;

            if (line.Attachment is { Kind: AttachmentKind.LocationMap } || (i % 4 == 1))
            {
                widgetKind = CardWidgetKind.CalendarEvent;
                headerTitle = "CALENDAR · UPCOMING";
                string loc = !string.IsNullOrWhiteSpace(line.Attachment?.PlaceCaption)
                    ? line.Attachment!.PlaceCaption
                    : "Telegraph Hill, San Francisco";
                widgetSubtitle = $"Tonight · 11:45 PM  ·  {loc}";
            }
            else if (i % 4 == 2)
            {
                widgetKind = CardWidgetKind.MusicNowPlaying;
                headerTitle = "NOW PLAYING · STUDIO";
                string trackInfo = !string.IsNullOrWhiteSpace(state.Document.Title)
                    ? $"{state.Document.Artist}  ·  {state.Document.Title}"
                    : "Afterlight Ensemble  ·  Paper Moons";
                widgetSubtitle = trackInfo;
            }

            float extraLeft = widgetKind == CardWidgetKind.CalendarEvent ? 12f * metricScale : 0f;
            float maxLyricW = MathF.Max(80f, cardWidth - padX * 2f - extraLeft);

            (_, TextMeasurement lyricMetrics) = textCache.GetMeasuredLayout(
                text: normText,
                fontFamilyName: fontFamily,
                fontSizeDip: lyricFontSize,
                maxWidthDip: maxLyricW,
                maxHeightDip: 400f,
                fontWeight: FontWeight.SemiBold,
                wordWrapping: WordWrapping.Wrap,
                lineSpacingDip: lyricLineSpacing,
                baselineDip: lyricBaseline);

            float lyricH = MathF.Max(lyricLineSpacing, lyricMetrics.HeightDip);
            float widgetExtraH = widgetKind != CardWidgetKind.StandardBanner ? (33f * metricScale) : 0f;
            float totalCardH = padTop + badgeSize + 9f * metricScale + lyricH + widgetExtraH + 15f * metricScale;

            cards.Add(new NotificationCardPlan(
                Index: cards.Count,
                Text: normText,
                StartSeconds: line.StartSeconds,
                EndSeconds: line.EndSeconds,
                Words: spans,
                FontFamily: fontFamily,
                HeaderTitle: headerTitle,
                HeaderIndex: i,
                WidgetKind: widgetKind,
                WidgetSubtitle: widgetSubtitle,
                LyricFontSizeDip: lyricFontSize,
                LyricLineSpacingDip: lyricLineSpacing,
                LyricBaselineDip: lyricBaseline,
                MaxLyricWidthDip: maxLyricW,
                LyricLeftOffsetDip: lyricMetrics.LeftDip,
                LyricHeightDip: lyricH,
                CardHeightDip: totalCardH));
        }

        return cards;
    }

    private static float ComputeMasterAlpha(
        IReadOnlyList<NotificationCardPlan> cards,
        int latestStarted,
        double t,
        double durationSeconds,
        bool isPlainText)
    {
        if (isPlainText)
        {
            return 1f;
        }

        NotificationCardPlan current = cards[latestStarted];
        if (latestStarted == cards.Count - 1)
        {
            double outroStart = durationSeconds > current.StartSeconds + 0.8
                ? Math.Max(current.EndSeconds - 0.35, durationSeconds - 0.68)
                : current.EndSeconds + 2.0;
            if (t > outroStart)
            {
                double dur = Math.Max(0.25, (durationSeconds > outroStart ? durationSeconds - 0.04 : outroStart + 0.60) - outroStart);
                return 1f - NativeFamilyTextRenderer.SmoothStep01((float)((t - outroStart) / dur));
            }
        }
        return 1f;
    }

    private static float Lerp(float a, float b, float t) => a + (b - a) * Math.Clamp(t, 0f, 1f);

    private sealed record NotificationCardPlan(
        int Index,
        string Text,
        double StartSeconds,
        double EndSeconds,
        IReadOnlyList<NativeFamilyTextRenderer.WordSpan> Words,
        string FontFamily,
        string HeaderTitle,
        int HeaderIndex,
        CardWidgetKind WidgetKind,
        string WidgetSubtitle,
        float LyricFontSizeDip,
        float LyricLineSpacingDip,
        float LyricBaselineDip,
        float MaxLyricWidthDip,
        float LyricLeftOffsetDip,
        float LyricHeightDip,
        float CardHeightDip);
}
