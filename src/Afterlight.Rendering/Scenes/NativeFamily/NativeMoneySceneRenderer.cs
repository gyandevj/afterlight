using System.Globalization;
using System.Numerics;
using Afterlight.Core;
using Afterlight.Core.Motion;
using Afterlight.Rendering.Scenes.NativeThread;
using Afterlight.Rendering.Text;
using Vortice.Direct2D1;
using Vortice.DirectWrite;
using Vortice.Mathematics;

namespace Afterlight.Rendering.Scenes.NativeFamily;

/// <summary>
/// S12 Native Design Money scene renderer (<see cref="StyleId.NativeDesignMoney"/>, Bible §S12 — Iteration 2):
/// - Commanding ~58%-width unified vertically-centered dark wallet feed (eliminating vertical chasms!),
///   pure <c>#000000</c> background, signature emerald <c>#2FE07A</c>, crisp ink <c>#F5F7F6</c>,
///   high-legibility unsung lyric contrast (<c>#9EB5A8</c> >= 6.5:1), and dark ledger cards <c>#101412</c>.
/// - Bold <c>Space Grotesk 700</c> amounts &amp; counting-up running total + <c>Inter 400/500/600</c> memos,
///   crisp 64 DIP geometric vector avatar badges (zero broken CJK glyphs), 4-level Z-depth stack
///   (<c>L0 1.00 / L1 0.93 / L2 0.86 / L3 0.78</c>) with soft optical depth halos &amp; zero row overlap,
///   generous K06 emerald Payment Sheet, K08 <c>$1K+</c> milestone badge, K11 monumental running total + sparkline,
///   and K12 settled summary.
/// </summary>
public sealed class NativeMoneySceneRenderer : ISceneRenderer
{
    private const double LiftDurationSeconds = 0.28;
    private static readonly SpringPreset RowPopSpring = new(380f, 22f);

    private MoneyPlanCacheKey _cachedKey;
    private List<PaymentRowPlan>? _cachedRows;

    // Bible §S12 exact curated palette (Iteration 2 high-contrast calibrated)
    private static readonly RgbaColor Emerald = RgbaColor.FromHex("#2FE07A");
    private static readonly RgbaColor EmeraldDeep = RgbaColor.FromHex("#13A456");
    private static readonly RgbaColor InkPrimary = RgbaColor.FromHex("#F5F7F6");
    private static readonly RgbaColor InkSecondary = RgbaColor.FromHex("#94A89D");
    private static readonly RgbaColor InkFuture = RgbaColor.FromHex("#A2B8AC");
    private static readonly RgbaColor CardBase = RgbaColor.FromHex("#101412");
    private static readonly RgbaColor CardActive = RgbaColor.FromHex("#15201A");
    private static readonly RgbaColor CardBorderRest = RgbaColor.FromHex("#26352E", 0.92f);
    private static readonly RgbaColor CardBorderActive = RgbaColor.FromHex("#2FE07A", 0.62f);

    private static readonly (RgbaColor Bg, RgbaColor Fg, RgbaColor Ring)[] AvatarPalettes =
    [
        (RgbaColor.FromHex("#132F22"), RgbaColor.FromHex("#2FE07A"), RgbaColor.FromHex("#2FE07A", 0.58f)),
        (RgbaColor.FromHex("#18283D"), RgbaColor.FromHex("#7B93FF"), RgbaColor.FromHex("#7B93FF", 0.58f)),
        (RgbaColor.FromHex("#302716"), RgbaColor.FromHex("#F5C469"), RgbaColor.FromHex("#F5C469", 0.58f)),
        (RgbaColor.FromHex("#2E1C33"), RgbaColor.FromHex("#E696DC"), RgbaColor.FromHex("#E696DC", 0.58f)),
        (RgbaColor.FromHex("#143033"), RgbaColor.FromHex("#60E6D8"), RgbaColor.FromHex("#60E6D8", 0.58f))
    ];

    public StyleId StyleId => StyleId.NativeDesignMoney;
    public string DisplayName => "Native Design Money";
    public string FamilyName => "Native Design";
    public string Description => "Emerald-accented dark payment feed with Space Grotesk tabular running total, depth-stacked rows, green checkmarks, and chorus payment sheet.";
    public bool PreservesCuratedPalette => true;
    public LookProfile? DefaultLookProfile => LookProfile.ForStyle(StyleId.NativeDesignMoney);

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

        // Commanding ~58%-width centered column (1100 DIPs at 1080p!)
        float ledgerWidth = Math.Clamp(1100f * columnScale, MathF.Min(250f, width * 0.90f), width * 0.90f);
        float ledgerLeft = (width - ledgerWidth) * 0.5f;
        Rect stageColumn = new(ledgerLeft, 0f, ledgerWidth, height);

        uint songSeed = SeedHelper.ComputeSongSeed(state.Document.TrackId, state.DeterministicSeed);
        string artist = string.IsNullOrWhiteSpace(state.Document.Artist) ? "Afterlight Ensemble" : state.Document.Artist;
        List<PaymentRowPlan> rows = GetOrBuildPaymentRows(textCache, in state, songSeed, artist, ledgerWidth, viewportScale, metricScale);
        if (rows.Count == 0)
        {
            return;
        }

        bool isPlainText = state.Document.Precision == TimingPrecision.PlainText;
        double t = isPlainText ? rows[Math.Min(2, rows.Count - 1)].EndSeconds + 0.4 : state.TimeSeconds;

        // K01 Intro: generous ~52%-width emerald-accented wallet initialization hero card!
        if (!isPlainText && t < rows[0].StartSeconds - 0.01)
        {
            if (t >= 0.0)
            {
                float introAlpha = MotionMath.Ease(Math.Clamp((float)(t / Math.Max(0.4, rows[0].StartSeconds * 0.45)), 0f, 1f), EasingKind.SineInOut);
                DrawIntroWalletCard(context, textCache, stageColumn, width, height, artist, state.Document.Title, viewportScale, introAlpha);
            }
            return;
        }

        int latestStarted = isPlainText ? Math.Min(2, rows.Count - 1) : -1;
        if (!isPlainText)
        {
            for (int i = 0; i < rows.Count; i++)
            {
                if (t >= rows[i].StartSeconds)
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

        float masterAlpha = ComputeMasterAlpha(rows, latestStarted, t, state.Document.DurationSeconds, isPlainText);
        if (masterAlpha <= 0.004f)
        {
            return;
        }

        decimal previousTotal = latestStarted > 0 ? rows[latestStarted - 1].CumulativeTotal : 0m;
        PaymentRowPlan activeRow = rows[latestStarted];
        float countProgress = (state.ReducedMotion || isPlainText)
            ? 1f
            : MotionMath.Ease(Math.Clamp((float)((t - activeRow.StartSeconds) / 0.55), 0f, 1f), EasingKind.ExpoOut);
        decimal liveRunningTotal = previousTotal + activeRow.Amount * (decimal)countProgress;

        bool showPaymentSheet = TryFindChorusPaymentSheet(rows, state.Document.DurationSeconds, t, isPlainText, out int sheetIdx, out float sheetElapsed, out float sheetDur);

        bool isLargeTotalShowcase = !showPaymentSheet && !isPlainText &&
            state.Document.DurationSeconds >= 60.0 &&
            state.Section == SongSection.Chorus &&
            t >= state.Document.DurationSeconds * 0.78;

        bool isMilestone1K = liveRunningTotal >= 1000m && previousTotal < 1020m && !isLargeTotalShowcase;
        bool isOutroSettled = state.Section == SongSection.Outro || latestStarted == rows.Count - 1;

        // Subtle emerald atmospheric ambient glow behind the unified wallet stack (stronger on Drops & K11 showcase!)
        DrawEmeraldAmbientGlow(
            context,
            stageColumn,
            height,
            isLargeTotalShowcase ? 0.65f : (0.20f + state.DropIntensity * 0.55f + (isMilestone1K ? 0.25f : 0f)),
            masterAlpha * (showPaymentSheet ? 0.35f : 1.0f));

        // Compute smooth continuous scroll + UNIFIED VERTICALLY-CENTERED Header + Feed Stack (ZERO 40% black chasm!)
        double virtualScrollBottom = rows[0].StaticBottomDip;
        for (int i = 1; i <= latestStarted; i++)
        {
            float liftEase = (state.ReducedMotion || isPlainText)
                ? 1f
                : MotionMath.Ease(Math.Clamp((float)((t - rows[i].StartSeconds) / LiftDurationSeconds), 0f, 1f), EasingKind.ExpoOut);
            virtualScrollBottom += (rows[i].StaticBottomDip - rows[i - 1].StaticBottomDip) * liftEase;
        }

        int maxDepthItems = isLargeTotalShowcase ? 1 : 3;
        int oldestIndex = Math.Max(0, latestStarted - maxDepthItems);
        float rawStackH = (float)Math.Max(rows[latestStarted].RowHeightDip, virtualScrollBottom - rows[oldestIndex].StaticTopDip);

        float headerH = isLargeTotalShowcase ? 344f * columnScale : 166f * columnScale;
        float headerGap = 28f * viewportScale;
        float maxStackH = MathF.Max(rows[latestStarted].RowHeightDip, height * 0.84f - headerH - headerGap);
        float visibleStackH = MathF.Min(rawStackH, maxStackH);

        float totalGroupH = headerH + headerGap + visibleStackH;
        float groupTopY = Math.Clamp((height - totalGroupH) * 0.5f, height * 0.068f, height * 0.22f);

        Rect headerRect = new(ledgerLeft, groupTopY, ledgerWidth, headerH);
        float feedTopSafeY = headerRect.Bottom + 14f * viewportScale;
        float activeBottomY = headerRect.Bottom + headerGap + visibleStackH;

        DrawRunningTotalHeroHeader(
            context,
            textCache,
            headerRect,
            liveRunningTotal,
            activeRow.Amount,
            latestStarted + 1,
            rows,
            latestStarted,
            artist,
            isLargeTotalShowcase,
            isMilestone1K,
            isOutroSettled,
            state.DropIntensity,
            columnScale,
            masterAlpha * (showPaymentSheet ? 0.30f : 1.0f));

        float beatTiltRad = (state.ReducedMotion || isPlainText || showPaymentSheet)
            ? 0f
            : (state.Beat * 0.007f + state.DropIntensity * 0.012f) * MathF.Sin((float)(t * 1.9));

        for (int i = oldestIndex; i <= latestStarted; i++)
        {
            int depth = latestStarted - i;
            float depthScale = depth switch
            {
                0 => 1.00f,
                1 => 0.93f,
                2 => 0.86f,
                _ => 0.78f
            };
            float depthAlpha = depth switch
            {
                0 => 1.00f,
                1 => 0.74f,
                2 => 0.45f,
                _ => 0.24f
            };
            float softBlurPx = depth switch
            {
                0 => 0f,
                1 => 2.5f * viewportScale,
                2 => 5.5f * viewportScale,
                _ => 10.0f * viewportScale
            };

            if (showPaymentSheet)
            {
                depthScale *= 0.90f;
                depthAlpha *= 0.22f;
                softBlurPx += 4.5f * viewportScale;
            }

            DrawDepthLedgerRow(
                context,
                textCache,
                rows[i],
                ledgerLeft,
                ledgerWidth,
                feedTopSafeY,
                virtualScrollBottom,
                activeBottomY,
                depth,
                depthScale,
                softBlurPx,
                beatTiltRad,
                viewportScale,
                metricScale,
                masterAlpha * depthAlpha,
                t,
                state.DropIntensity,
                state.ReducedMotion || isPlainText);
        }

        // First Chorus Generous Emerald Payment Sheet Moment (K06!)
        if (showPaymentSheet)
        {
            PaymentRowPlan sheetRow = rows[sheetIdx];
            NativeDesignRichCards.DrawOriginalPaymentSheet(
                context,
                textCache,
                stageColumn,
                width,
                height,
                artist,
                sheetRow.Text,
                sheetRow.Amount,
                sheetElapsed,
                sheetDur,
                Emerald,
                EmeraldDeep,
                isEmeraldMoneyTheme: true,
                viewportScale,
                masterAlpha,
                state.ReducedMotion);
        }
    }

    private static void DrawEmeraldAmbientGlow(ID2D1DeviceContext context, Rect stageColumn, float height, float strength, float alpha)
    {
        if (alpha <= 0.01f || strength <= 0.01f) return;
        Vector2 center = new(stageColumn.Left + stageColumn.Width * 0.5f, height * 0.48f);
        float rx = stageColumn.Width * 0.72f;
        float ry = height * 0.44f;
        using ID2D1GradientStopCollection stops = context.CreateGradientStopCollection(
        [
            new GradientStop(0f, Emerald.ToColor4(0.24f * strength * alpha)),
            new GradientStop(0.55f, EmeraldDeep.ToColor4(0.09f * strength * alpha)),
            new GradientStop(1f, new Color4(0f, 0f, 0f, 0f))
        ]);
        using ID2D1RadialGradientBrush grad = context.CreateRadialGradientBrush(
            new RadialGradientBrushProperties { Center = center, RadiusX = rx, RadiusY = ry }, stops);
        context.FillEllipse(new Ellipse(center, rx, ry), grad);
    }

    private static void DrawIntroWalletCard(
        ID2D1DeviceContext context,
        TextLayoutCache textCache,
        Rect stageColumn,
        float viewportWidth,
        float viewportHeight,
        string artist,
        string title,
        float scale,
        float alpha)
    {
        DrawEmeraldAmbientGlow(context, stageColumn, viewportHeight, 0.50f, alpha);

        float cardW = MathF.Min(viewportWidth * 0.54f, 1020f * scale);
        float cardH = 310f * scale;
        Rect card = new((viewportWidth - cardW) * 0.5f, (viewportHeight - cardH) * 0.50f, cardW, cardH);
        RoundedRectangle rr = new() { Rect = card, RadiusX = 30f * scale, RadiusY = 30f * scale };

        using ID2D1SolidColorBrush brush = context.CreateSolidColorBrush(CardActive.ToColor4(0.97f * alpha));
        context.FillRoundedRectangle(rr, brush);

        brush.Color = Emerald.ToColor4(0.75f * alpha);
        context.FillRoundedRectangle(new RoundedRectangle
        {
            Rect = new Rect(card.Left + 34f * scale, card.Top, cardW * 0.34f, 4.0f * scale),
            RadiusX = 2f * scale,
            RadiusY = 2f * scale
        }, brush);

        brush.Color = CardBorderActive.ToColor4(alpha);
        context.DrawRoundedRectangle(rr, brush, MathF.Max(1.2f, 1.6f * scale));

        float pad = 42f * scale;
        string eyebrow = $"LIVE PAYMENT FEED  ·  {artist.ToUpperInvariant()}";
        (IDWriteTextLayout ebL, _) = NativeDesignRichCards.MeasureMonotonic(textCache, eyebrow, "Inter", Math.Clamp(18f * scale, 3.6f, 22f), cardW - pad * 2f - 80f * scale, FontWeight.SemiBold);
        brush.Color = Emerald.ToColor4(0.96f * alpha);
        context.DrawTextLayout(new Vector2(card.Left + pad, card.Top + 34f * scale), ebL, brush, DrawTextOptions.None);

        // Crisp circular emerald geometric emblem on top-right
        Vector2 emblemCenter = new(card.Right - pad - 30f * scale, card.Top + 62f * scale);
        DrawVectorAvatarBadge(context, emblemCenter, 30f * scale, 0, alpha);

        (IDWriteTextLayout amtL, TextMeasurement amtM) = NativeDesignRichCards.MeasureMonotonic(textCache, "$0.00", "Space Grotesk", Math.Clamp(96f * scale, 16f, 116f), cardW - pad * 2f, FontWeight.Bold);
        brush.Color = InkPrimary.ToColor4(alpha);
        context.DrawTextLayout(new Vector2(card.Left + pad, card.Top + 72f * scale), amtL, brush, DrawTextOptions.None);

        string sub = $"{(string.IsNullOrWhiteSpace(title) ? "Afterlight" : title)}  ·  Ready to stream transfers";
        (IDWriteTextLayout subL, _) = NativeDesignRichCards.MeasureMonotonic(textCache, sub, "Inter", Math.Clamp(22f * scale, 4.4f, 26f), cardW - pad * 2f, FontWeight.Medium);
        brush.Color = InkSecondary.ToColor4(alpha);
        context.DrawTextLayout(new Vector2(card.Left + pad, card.Top + 86f * scale + amtM.HeightDip), subL, brush, DrawTextOptions.None);
    }

    private static void DrawRunningTotalHeroHeader(
        ID2D1DeviceContext context,
        TextLayoutCache textCache,
        Rect rect,
        decimal runningTotal,
        decimal latestDelta,
        int transferCount,
        IReadOnlyList<PaymentRowPlan> allRows,
        int latestIdx,
        string artist,
        bool isLargeShowcase,
        bool isMilestone1K,
        bool isOutroSettled,
        float dropIntensity,
        float scale,
        float alpha)
    {
        if (alpha <= 0.01f) return;

        float radius = (isLargeShowcase ? 30f : 26f) * scale;
        RoundedRectangle rr = new() { Rect = rect, RadiusX = radius, RadiusY = radius };

        using ID2D1SolidColorBrush brush = context.CreateSolidColorBrush(CardBase.ToColor4(0.96f * alpha));
        context.FillRoundedRectangle(rr, brush);

        brush.Color = Emerald.ToColor4((isLargeShowcase || isMilestone1K || dropIntensity > 0.15f ? 0.92f : 0.62f) * alpha);
        context.FillRoundedRectangle(new RoundedRectangle
        {
            Rect = new Rect(rect.Left + 30f * scale, rect.Top, rect.Width * (isLargeShowcase ? 0.48f : 0.28f), 4.0f * scale),
            RadiusX = 2.0f * scale,
            RadiusY = 2.0f * scale
        }, brush);

        brush.Color = (isLargeShowcase || isMilestone1K || dropIntensity > 0.15f ? CardBorderActive : CardBorderRest).ToColor4(alpha);
        context.DrawRoundedRectangle(rr, brush, MathF.Max(1.1f, 1.5f * scale));

        float pad = 32f * scale;
        string eyebrow = isOutroSettled
            ? $"ALL SETTLED  ·  {transferCount} TRANSFERS TO {artist.ToUpperInvariant()}"
            : isMilestone1K
                ? $"MILESTONE REACHED  ·  {transferCount} TRANSFERS TO {artist.ToUpperInvariant()}"
                : $"RUNNING TOTAL  ·  {transferCount} TRANSFERS TO {artist.ToUpperInvariant()}";

        (IDWriteTextLayout ebL, _) = NativeDesignRichCards.MeasureMonotonic(
            textCache, eyebrow, "Inter", Math.Clamp(16.5f * scale, 3.4f, 20f), rect.Width * 0.64f, FontWeight.SemiBold);
        brush.Color = (isMilestone1K || isOutroSettled ? Emerald : InkSecondary).ToColor4(alpha);
        context.DrawTextLayout(new Vector2(rect.Left + pad, rect.Top + 22f * scale), ebL, brush, DrawTextOptions.None);

        string badgeText = isOutroSettled
            ? "SETTLED  ✓"
            : isMilestone1K
                ? "$1K MILESTONE  ★"
                : string.Format(CultureInfo.InvariantCulture, "+${0:N2}", latestDelta);
        (IDWriteTextLayout bgL, TextMeasurement bgM) = NativeDesignRichCards.MeasureMonotonic(
            textCache, badgeText, "Space Grotesk", Math.Clamp(20f * scale, 4.0f, 24f), rect.Width * 0.30f, FontWeight.Bold);
        Rect badge = new(rect.Right - pad - bgM.WidthDip - 26f * scale, rect.Top + 16f * scale, bgM.WidthDip + 26f * scale, bgM.HeightDip + 12f * scale);
        brush.Color = Emerald.ToColor4((dropIntensity > 0.15f || isMilestone1K ? 0.28f : 0.18f) * alpha);
        context.FillRoundedRectangle(new RoundedRectangle { Rect = badge, RadiusX = badge.Height * 0.5f, RadiusY = badge.Height * 0.5f }, brush);
        brush.Color = Emerald.ToColor4(0.98f * alpha);
        context.DrawTextLayout(new Vector2(badge.Left + 13f * scale, badge.Top + 6f * scale), bgL, brush, DrawTextOptions.None);

        // Big bold Space Grotesk 700 tabular running total!
        string totalText = string.Format(CultureInfo.InvariantCulture, "${0:N2}", runningTotal);
        float totalFontSize = isLargeShowcase
            ? Math.Clamp(112f * scale, 18f, 134f)
            : Math.Clamp(64f * scale, 12f, 78f);
        (IDWriteTextLayout totL, TextMeasurement totM) = NativeDesignRichCards.MeasureMonotonic(
            textCache, totalText, "Space Grotesk", totalFontSize, rect.Width - pad * 2f, FontWeight.Bold);
        brush.Color = (isMilestone1K ? RgbaColor.Lerp(InkPrimary, Emerald, 0.28f) : InkPrimary).ToColor4(alpha);
        float totY = rect.Top + (isLargeShowcase ? 56f : 52f) * scale;
        context.DrawTextLayout(new Vector2(rect.Left + pad, totY), totL, brush, DrawTextOptions.None);

        // K11 Large Running Total glowing emerald cumulative growth sparkline!
        if (isLargeShowcase && latestIdx >= 2)
        {
            float sparkLeft = rect.Left + pad;
            float sparkRight = rect.Right - pad;
            float sparkTop = totY + totM.HeightDip + 20f * scale;
            float sparkBottom = rect.Bottom - 26f * scale;
            float sparkH = MathF.Max(24f * scale, sparkBottom - sparkTop);
            float sparkW = sparkRight - sparkLeft;
            decimal maxVal = Math.Max(1m, allRows[latestIdx].CumulativeTotal);

            using ID2D1PathGeometry lineGeo = context.Factory.CreatePathGeometry();
            using ID2D1PathGeometry fillGeo = context.Factory.CreatePathGeometry();
            using (ID2D1GeometrySink ls = lineGeo.Open())
            using (ID2D1GeometrySink fs = fillGeo.Open())
            {
                for (int k = 0; k <= latestIdx; k++)
                {
                    float u = (float)k / latestIdx;
                    float v = (float)(allRows[k].CumulativeTotal / maxVal);
                    Vector2 pt = new(sparkLeft + u * sparkW, sparkBottom - v * sparkH);
                    if (k == 0)
                    {
                        ls.BeginFigure(pt, FigureBegin.Hollow);
                        fs.BeginFigure(new Vector2(sparkLeft, sparkBottom), FigureBegin.Filled);
                        fs.AddLine(pt);
                    }
                    else
                    {
                        ls.AddLine(pt);
                        fs.AddLine(pt);
                    }
                }
                ls.EndFigure(FigureEnd.Open);
                ls.Close();

                fs.AddLine(new Vector2(sparkRight, sparkBottom));
                fs.EndFigure(FigureEnd.Closed);
                fs.Close();
            }

            using (ID2D1GradientStopCollection spStops = context.CreateGradientStopCollection(
            [
                new GradientStop(0f, Emerald.ToColor4(0.36f * alpha)),
                new GradientStop(1f, Emerald.ToColor4(0.0f))
            ]))
            using (ID2D1LinearGradientBrush spGrad = context.CreateLinearGradientBrush(
                new LinearGradientBrushProperties { StartPoint = new Vector2(sparkLeft, sparkTop), EndPoint = new Vector2(sparkLeft, sparkBottom) }, spStops))
            {
                context.FillGeometry(fillGeo, spGrad);
            }

            brush.Color = Emerald.ToColor4(0.98f * alpha);
            context.DrawGeometry(lineGeo, brush, MathF.Max(2.0f, 3.4f * scale));
            Vector2 tip = new(sparkRight, sparkTop);
            brush.Color = Emerald.ToColor4(0.35f * alpha);
            context.FillEllipse(new Ellipse(tip, 11f * scale, 11f * scale), brush);
            brush.Color = Emerald.ToColor4(alpha);
            context.FillEllipse(new Ellipse(tip, 5.5f * scale, 5.5f * scale), brush);
        }
    }

    private static void DrawDepthLedgerRow(
        ID2D1DeviceContext context,
        TextLayoutCache textCache,
        PaymentRowPlan row,
        float ledgerLeft,
        float ledgerWidth,
        float feedTopSafeY,
        double virtualScrollBottom,
        float activeBottomY,
        int depthLevel,
        float depthScale,
        float softBlurPx,
        float beatTiltRad,
        float viewportScale,
        float metricScale,
        float rowAlpha,
        double t,
        float dropIntensity,
        bool reducedMotion)
    {
        float elapsed = (float)Math.Max(0.0, t - row.StartSeconds);
        float appear = reducedMotion ? 1f : Math.Clamp(elapsed / 0.18f, 0f, 1f);
        float alpha = rowAlpha * appear;
        if (alpha <= 0.005f) return;

        float slideY = reducedMotion
            ? 0f
            : (1f - MotionMath.Ease(Math.Clamp(elapsed / (float)LiftDurationSeconds, 0f, 1f), EasingKind.ExpoOut)) * 14f * viewportScale;

        // Exact monotonic vertical placement with zero overlap even on 3-line dense memos (K03/K04!)
        float topY = (float)(activeBottomY + (row.StaticTopDip - virtualScrollBottom)) + slideY;

        if (topY < feedTopSafeY)
        {
            float fadeSpan = MathF.Max(26f * viewportScale, row.RowHeightDip * 0.85f);
            float clipFade = Math.Clamp((topY + row.RowHeightDip - feedTopSafeY) / fadeSpan, 0f, 1f);
            alpha *= clipFade * clipFade;
            if (alpha <= 0.005f) return;
        }
        if (topY > activeBottomY + row.RowHeightDip * 1.5f) return;

        Rect cardRect = new(ledgerLeft, topY, ledgerWidth, row.RowHeightDip);
        Vector2 pivot = new(ledgerLeft + ledgerWidth * 0.5f, cardRect.Top + cardRect.Height * 0.5f);

        float popScale = (depthLevel == 0 && !reducedMotion)
            ? Math.Clamp(MotionMath.EvaluateSpring(Math.Max(0.03f, elapsed), RowPopSpring), 0.90f, 1.035f)
            : 1.0f;
        float dropBump = (depthLevel == 0 && dropIntensity > 0.12f) ? (1.0f + dropIntensity * 0.075f) : 1.0f;
        float finalScale = depthScale * popScale * dropBump;

        Matrix3x2 prev = context.Transform;
        Matrix3x2 tx = Matrix3x2.CreateScale(finalScale, finalScale, pivot);
        if (depthLevel == 0 && MathF.Abs(beatTiltRad) > 0.0002f)
        {
            tx *= Matrix3x2.CreateSkew(beatTiltRad * 0.5f, beatTiltRad * 0.25f, pivot);
        }
        context.Transform = tx * prev;

        float radius = 26f * viewportScale;
        RoundedRectangle rr = new() { Rect = cardRect, RadiusX = radius, RadiusY = radius };

        using ID2D1SolidColorBrush brush = context.CreateSolidColorBrush(new Color4(0f, 0f, 0f, 1f));

        // Multi-pass soft optical recession blur halo for L1 (2.5px) / L2 (5.5px) / L3 (10px)
        if (softBlurPx > 0.5f)
        {
            brush.Color = CardActive.ToColor4(0.24f * alpha);
            context.DrawRoundedRectangle(rr, brush, softBlurPx * 1.2f);
            brush.Color = CardActive.ToColor4(0.14f * alpha);
            context.DrawRoundedRectangle(rr, brush, softBlurPx * 2.2f);
        }
        else if (dropIntensity > 0.14f)
        {
            brush.Color = Emerald.ToColor4(0.28f * dropIntensity * alpha);
            context.DrawRoundedRectangle(rr, brush, 14f * viewportScale);
        }

        brush.Color = (depthLevel == 0 ? CardActive : CardBase).ToColor4(0.97f * alpha);
        context.FillRoundedRectangle(rr, brush);

        brush.Color = (depthLevel == 0 ? CardBorderActive : CardBorderRest).ToColor4(alpha);
        context.DrawRoundedRectangle(rr, brush, MathF.Max(1.1f, (depthLevel == 0 ? 1.7f : 1.15f) * viewportScale));

        // 1. Bold 64 DIP Circular Vector Icon Avatar Badge (ZERO crushed 14px initials or broken CJK glyphs!)
        float avR = 32f * viewportScale;
        Vector2 avCenter = new(cardRect.Left + 28f * viewportScale + avR, cardRect.Top + MathF.Min(cardRect.Height * 0.5f, 30f * viewportScale + avR));
        DrawVectorAvatarBadge(context, avCenter, avR, row.AvatarPaletteIndex, alpha);

        // 2. Right column: huge Space Grotesk 700 amount + animated green ✓ checkmark ring!
        float rightPad = 30f * viewportScale;
        string amtText = string.Format(CultureInfo.InvariantCulture, "${0:N2}", row.Amount);
        (IDWriteTextLayout amtL, TextMeasurement amtM) = NativeDesignRichCards.MeasureMonotonic(
            textCache, amtText, "Space Grotesk", Math.Clamp(42f * viewportScale, 8.0f, 50f), ledgerWidth * 0.28f, FontWeight.Bold);
        brush.Color = (depthLevel == 0 && (row.IsDropRow || dropIntensity > 0.15f) ? Emerald : InkPrimary).ToColor4(alpha);
        float amtX = cardRect.Right - rightPad - amtM.WidthDip;
        float amtY = cardRect.Top + 22f * viewportScale;
        context.DrawTextLayout(new Vector2(amtX, amtY), amtL, brush, DrawTextOptions.None);

        float checkT = reducedMotion ? 1f : Math.Clamp((elapsed - 0.12f) / 0.32f, 0f, 1f);
        float checkR = 11.5f * viewportScale;
        Vector2 checkCenter = new(cardRect.Right - rightPad - checkR - 2f * viewportScale, amtY + amtM.HeightDip + 18f * viewportScale);
        if (checkT > 0.02f)
        {
            brush.Color = Emerald.ToColor4(0.24f * alpha);
            context.FillEllipse(new Ellipse(checkCenter, checkR * 1.18f, checkR * 1.18f), brush);
            brush.Color = Emerald.ToColor4(0.98f * alpha);
            context.DrawEllipse(new Ellipse(checkCenter, checkR, checkR), brush, MathF.Max(1.2f, 1.8f * viewportScale));
            NativeDesignRichCards.DrawCheckmarkStroke(context, checkCenter, checkR * 0.62f, checkT, brush, MathF.Max(1.5f, 2.3f * viewportScale));

            (IDWriteTextLayout paidL, TextMeasurement paidM) = NativeDesignRichCards.MeasureMonotonic(
                textCache, "Paid", "Inter", Math.Clamp(18f * viewportScale, 3.8f, 22f), 95f * viewportScale, FontWeight.SemiBold);
            brush.Color = Emerald.ToColor4(0.96f * alpha);
            context.DrawTextLayout(new Vector2(checkCenter.X - checkR - 10f * viewportScale - paidM.WidthDip, checkCenter.Y - paidM.HeightDip * 0.5f), paidL, brush, DrawTextOptions.None);
        }

        // 3. Center column: "You paid <Artist>" header + generous high-contrast timed lyric memo!
        float centerX = avCenter.X + avR + 22f * viewportScale;
        float centerMaxW = MathF.Max(80f, amtX - centerX - 28f * viewportScale);

        string paidWho = $"You paid {row.RecipientName}  ·  {row.TimestampLabel}";
        (IDWriteTextLayout whoL, TextMeasurement whoM) = NativeDesignRichCards.MeasureMonotonic(
            textCache, paidWho, "Inter", Math.Clamp(19.5f * viewportScale, 4.0f, 24f), centerMaxW, FontWeight.Medium);
        brush.Color = InkSecondary.ToColor4(alpha);
        context.DrawTextLayout(new Vector2(centerX, cardRect.Top + 20f * viewportScale), whoL, brush, DrawTextOptions.None);

        Vector2 memoOrigin = new(centerX, cardRect.Top + 28f * viewportScale + whoM.HeightDip);
        DrawTimedMemoLyrics(context, textCache, row, memoOrigin, centerMaxW, alpha, t, depthLevel == 0);

        context.Transform = prev;
    }

    /// <summary>
    /// Draws a crisp 64-DIP circular geometric vector icon badge (music note, lightning bolt,
    /// 4-point star, diamond gem, or soundwave) — 100% legible at 160x90 and immune to CJK truncation!
    /// </summary>
    private static void DrawVectorAvatarBadge(
        ID2D1DeviceContext context,
        Vector2 center,
        float r,
        int paletteIndex,
        float alpha)
    {
        (RgbaColor bg, RgbaColor fg, RgbaColor ring) = AvatarPalettes[paletteIndex % AvatarPalettes.Length];
        using ID2D1SolidColorBrush brush = context.CreateSolidColorBrush(bg.ToColor4(alpha));
        context.FillEllipse(new Ellipse(center, r, r), brush);
        brush.Color = ring.ToColor4(alpha);
        context.DrawEllipse(new Ellipse(center, r, r), brush, MathF.Max(1.2f, r * 0.06f));

        brush.Color = fg.ToColor4(alpha);
        float s = r * 0.44f;
        float sw = MathF.Max(1.6f, r * 0.11f);

        switch (paletteIndex % 5)
        {
            case 0: // 4-point luminous spark
            {
                using ID2D1PathGeometry star = context.Factory.CreatePathGeometry();
                using (ID2D1GeometrySink sink = star.Open())
                {
                    float inner = s * 0.30f;
                    sink.BeginFigure(center + new Vector2(0f, -s), FigureBegin.Filled);
                    sink.AddLine(center + new Vector2(inner, -inner));
                    sink.AddLine(center + new Vector2(s, 0f));
                    sink.AddLine(center + new Vector2(inner, inner));
                    sink.AddLine(center + new Vector2(0f, s));
                    sink.AddLine(center + new Vector2(-inner, inner));
                    sink.AddLine(center + new Vector2(-s, 0f));
                    sink.AddLine(center + new Vector2(-inner, -inner));
                    sink.EndFigure(FigureEnd.Closed);
                    sink.Close();
                }
                context.FillGeometry(star, brush);
                break;
            }
            case 1: // Crisp soundwave bars
            {
                ReadOnlySpan<float> hts = [0.45f, 0.92f, 0.65f, 1.0f, 0.50f];
                float dx = s * 0.44f;
                for (int k = 0; k < hts.Length; k++)
                {
                    float x = center.X + (k - 2) * dx;
                    float hh = s * hts[k] * 0.85f;
                    context.DrawLine(new Vector2(x, center.Y - hh), new Vector2(x, center.Y + hh), brush, sw);
                }
                break;
            }
            case 2: // Crisp lightning bolt
            {
                using ID2D1PathGeometry bolt = context.Factory.CreatePathGeometry();
                using (ID2D1GeometrySink sink = bolt.Open())
                {
                    sink.BeginFigure(center + new Vector2(s * 0.15f, -s), FigureBegin.Filled);
                    sink.AddLine(center + new Vector2(-s * 0.55f, s * 0.10f));
                    sink.AddLine(center + new Vector2(0f, s * 0.10f));
                    sink.AddLine(center + new Vector2(-s * 0.18f, s));
                    sink.AddLine(center + new Vector2(s * 0.58f, -s * 0.12f));
                    sink.AddLine(center + new Vector2(s * 0.02f, -s * 0.12f));
                    sink.EndFigure(FigureEnd.Closed);
                    sink.Close();
                }
                context.FillGeometry(bolt, brush);
                break;
            }
            case 3: // Faceted diamond gem
            {
                using ID2D1PathGeometry gem = context.Factory.CreatePathGeometry();
                using (ID2D1GeometrySink sink = gem.Open())
                {
                    sink.BeginFigure(center + new Vector2(0f, -s), FigureBegin.Filled);
                    sink.AddLine(center + new Vector2(s * 0.85f, 0f));
                    sink.AddLine(center + new Vector2(0f, s));
                    sink.AddLine(center + new Vector2(-s * 0.85f, 0f));
                    sink.EndFigure(FigureEnd.Closed);
                    sink.Close();
                }
                context.FillGeometry(gem, brush);
                break;
            }
            default: // Clean ascending transfer arrow
            {
                context.DrawLine(center + new Vector2(-s * 0.65f, s * 0.65f), center + new Vector2(s * 0.65f, -s * 0.65f), brush, sw);
                context.DrawLine(center + new Vector2(-s * 0.10f, -s * 0.65f), center + new Vector2(s * 0.65f, -s * 0.65f), brush, sw);
                context.DrawLine(center + new Vector2(s * 0.65f, -s * 0.65f), center + new Vector2(s * 0.65f, s * 0.10f), brush, sw);
                break;
            }
        }
    }

    private static void DrawTimedMemoLyrics(
        ID2D1DeviceContext context,
        TextLayoutCache textCache,
        PaymentRowPlan row,
        Vector2 origin,
        float maxWidth,
        float alpha,
        double t,
        bool isActiveRow)
    {
        if (row.Words.Count == 0 || alpha <= 0.005f) return;

        IDWriteTextFormat fmt = textCache.GetOrCreateFormat(
            fontFamilyName: "Inter",
            fontSizeDip: row.MemoFontSizeDip,
            fontWeight: FontWeight.Normal,
            wordWrapping: WordWrapping.Wrap,
            lineSpacingDip: row.MemoLineSpacingDip,
            baselineDip: row.MemoBaselineDip);
        using IDWriteTextLayout layout = textCache.WriteFactory.CreateTextLayout(
            row.Text,
            fmt,
            maxWidth,
            row.MemoHeightDip * 3f + 48f);

        // Crisp high-legibility unsung lyric contrast (#A2B8AC @ 0.90 -> >= 6.5:1 on #15201A, crystal clear in grayscale!)
        using ID2D1SolidColorBrush baseBrush = context.CreateSolidColorBrush(
            isActiveRow ? InkFuture.ToColor4(0.90f * alpha) : InkPrimary.ToColor4(0.90f * alpha));

        List<ID2D1SolidColorBrush> brushes = new(row.Words.Count);
        try
        {
            for (int w = 0; w < row.Words.Count; w++)
            {
                NativeFamilyTextRenderer.WordSpan wp = row.Words[w];
                if (wp.Utf16Length <= 0) continue;
                if (isActiveRow && t < wp.StartSeconds) continue;

                TextRange range = new((uint)wp.Utf16Start, (uint)wp.Utf16Length);
                bool isSungNow = t >= wp.StartSeconds && t <= wp.EndSeconds + 0.14;
                layout.SetFontWeight(isSungNow ? FontWeight.Bold : FontWeight.SemiBold, range);

                RgbaColor c = isSungNow
                    ? RgbaColor.Lerp(RgbaColor.White, Emerald, 0.24f)
                    : InkPrimary;
                ID2D1SolidColorBrush wb = context.CreateSolidColorBrush(c.ToColor4(alpha));
                brushes.Add(wb);
                layout.SetDrawingEffect(wb, range);
            }

            context.DrawTextLayout(origin, layout, baseBrush, DrawTextOptions.EnableColorFont);
        }
        finally
        {
            for (int i = 0; i < brushes.Count; i++)
            {
                brushes[i].Dispose();
            }
        }
    }

    private static bool TryFindChorusPaymentSheet(
        IReadOnlyList<PaymentRowPlan> rows,
        double docDuration,
        double t,
        bool isPlainText,
        out int rowIndex,
        out float elapsed,
        out float duration)
    {
        rowIndex = -1;
        elapsed = 0f;
        duration = 0f;
        if (isPlainText || docDuration < 50.0) return false;

        for (int i = 0; i < rows.Count; i++)
        {
            PaymentRowPlan r = rows[i];
            double dur = r.EndSeconds - r.StartSeconds;
            if (dur < 2.2) continue;
            if (r.StartSeconds >= docDuration * 0.34 && r.StartSeconds <= docDuration * 0.48)
            {
                double start = r.StartSeconds + 0.25;
                double end = r.EndSeconds + 0.25;
                if (t >= start && t <= end)
                {
                    rowIndex = i;
                    elapsed = (float)(t - start);
                    duration = (float)(end - start);
                    return true;
                }
                return false;
            }
        }

        return false;
    }

    private List<PaymentRowPlan> GetOrBuildPaymentRows(
        TextLayoutCache textCache,
        in SceneFrameState state,
        uint songSeed,
        string artist,
        float ledgerWidth,
        float viewportScale,
        float metricScale)
    {
        var key = new MoneyPlanCacheKey(
            TrackId: state.Document.TrackId,
            LineCount: state.Document.Lines.Count,
            FirstLineText: state.Document.Lines.Count > 0 ? state.Document.Lines[0].Text : string.Empty,
            LastLineText: state.Document.Lines.Count > 0 ? state.Document.Lines[^1].Text : string.Empty,
            WidthPx: (int)MathF.Round(state.WidthDip * 2f),
            HeightPx: (int)MathF.Round(state.HeightDip * 2f),
            TextScaleBucket: (int)MathF.Round(state.TextSizeScale * 100f),
            Seed: songSeed);

        if (_cachedRows is not null && _cachedKey == key)
        {
            return _cachedRows;
        }

        _cachedRows = BuildPaymentRows(textCache, in state, songSeed, artist, ledgerWidth, viewportScale, metricScale);
        _cachedKey = key;
        return _cachedRows;
    }

    private readonly record struct MoneyPlanCacheKey(
        string TrackId,
        int LineCount,
        string FirstLineText,
        string LastLineText,
        int WidthPx,
        int HeightPx,
        int TextScaleBucket,
        uint Seed);

    private static List<PaymentRowPlan> BuildPaymentRows(
        TextLayoutCache textCache,
        in SceneFrameState state,
        uint songSeed,
        string artist,
        float ledgerWidth,
        float viewportScale,
        float metricScale)
    {
        List<PaymentRowPlan> result = new(state.Document.Lines.Count);
        float memoFontSize = Math.Clamp(38.0f * metricScale, 6.5f, 46f);
        float memoLineSpacing = memoFontSize * 1.28f;
        float memoBaseline = memoFontSize * 1.02f;
        // Generous right-column gutter so wrapped 2-3 line memos NEVER touch Space Grotesk amounts!
        float maxMemoW = MathF.Max(60f, ledgerWidth - 380f * viewportScale);
        float rowGap = 20f * viewportScale;
        float cursorY = 0f;
        decimal cumulative = 0m;

        for (int i = 0; i < state.Document.Lines.Count; i++)
        {
            LyricLine line = state.Document.Lines[i];
            if (string.IsNullOrWhiteSpace(line.Text) && line.Words.Count == 0) continue;

            (string normText, List<NativeFamilyTextRenderer.WordSpan> spans) = NativeFamilyTextRenderer.BuildWordSpans(line.Text, line.Words, line.StartSeconds, line.EndSeconds);
            if (string.IsNullOrWhiteSpace(normText)) continue;

            (_, TextMeasurement m) = textCache.GetMeasuredLayout(
                text: normText,
                fontFamilyName: "Inter",
                fontSizeDip: memoFontSize,
                maxWidthDip: maxMemoW,
                maxHeightDip: state.HeightDip,
                fontWeight: FontWeight.SemiBold,
                wordWrapping: WordWrapping.Wrap,
                lineSpacingDip: memoLineSpacing,
                baselineDip: memoBaseline);

            bool isDropRow = (Math.Abs(line.StartSeconds - DemoFixtureV2.Drop1TimeSeconds) < 1.2) ||
                             (Math.Abs(line.StartSeconds - DemoFixtureV2.Drop2TimeSeconds) < 1.2);
            decimal amount = NativeDesignRichCards.ComputeDeterministicAmount(songSeed, i, normText, isDropRow);
            cumulative += amount;

            float memoH = MathF.Max(memoLineSpacing, m.HeightDip);
            float rowH = MathF.Max(136f * viewportScale, 72f * viewportScale + memoH + 28f * viewportScale);

            if (result.Count > 0) cursorY += rowGap;

            int mins = Math.Max(0, (int)(line.StartSeconds / 60.0));
            int secs = Math.Max(0, (int)(line.StartSeconds % 60.0));
            string ts = string.Format(CultureInfo.InvariantCulture, "{0:00}:{1:00}", mins, secs);

            result.Add(new PaymentRowPlan(
                LineIndex: i,
                Text: normText,
                RecipientName: artist,
                AvatarPaletteIndex: (int)((songSeed + (uint)i) % (uint)AvatarPalettes.Length),
                TimestampLabel: ts,
                Amount: amount,
                CumulativeTotal: cumulative,
                IsDropRow: isDropRow,
                StartSeconds: line.StartSeconds,
                EndSeconds: line.EndSeconds,
                Words: spans,
                MemoFontSizeDip: memoFontSize,
                MemoLineSpacingDip: memoLineSpacing,
                MemoBaselineDip: memoBaseline,
                MemoHeightDip: memoH,
                RowHeightDip: rowH,
                StaticTopDip: cursorY,
                StaticBottomDip: cursorY + rowH));

            cursorY += rowH;
        }

        return result;
    }

    private static float ComputeMasterAlpha(
        IReadOnlyList<PaymentRowPlan> rows,
        int latestIdx,
        double t,
        double durationSec,
        bool isPlainText)
    {
        if (isPlainText) return 1f;
        double fadeStart = Math.Max(rows[^1].EndSeconds + 0.9, durationSec - 1.1);
        if (latestIdx == rows.Count - 1 && t > fadeStart)
        {
            float outT = Math.Clamp((float)((t - fadeStart) / 0.95), 0f, 1f);
            return 1f - MotionMath.Ease(outT, EasingKind.SineInOut);
        }
        return 1f;
    }

    private sealed record PaymentRowPlan(
        int LineIndex,
        string Text,
        string RecipientName,
        int AvatarPaletteIndex,
        string TimestampLabel,
        decimal Amount,
        decimal CumulativeTotal,
        bool IsDropRow,
        double StartSeconds,
        double EndSeconds,
        IReadOnlyList<NativeFamilyTextRenderer.WordSpan> Words,
        float MemoFontSizeDip,
        float MemoLineSpacingDip,
        float MemoBaselineDip,
        float MemoHeightDip,
        float RowHeightDip,
        float StaticTopDip,
        float StaticBottomDip);
}
