using System.Numerics;
using Afterlight.Core;
using Afterlight.Rendering.Text;
using Vortice.Direct2D1;
using Vortice.DirectWrite;
using Vortice.Mathematics;

namespace Afterlight.Rendering.Scenes.NativeFamily;

/// <summary>
/// <see cref="StyleId.NativeDesignMoney"/> lyric scene renderer:
/// - Each lyric line becomes a fictional transaction row inside a tightly composed dark wallet ledger.
/// - Features an abstract monogram/geometric avatar badge, word-by-word timed lyric text, category/card
///   metadata subtitle, and a restrained sample amount pill/tabular display.
/// - Rows settle smoothly into a short ledger stack as new transactions arrive.
/// </summary>
public sealed class NativeMoneySceneRenderer : ISceneRenderer
{
    private const double LiftDurationSeconds = 0.28;

    private static readonly (RgbaColor Bg, RgbaColor Fg, RgbaColor Ring)[] AvatarPalettes =
    [
        (RgbaColor.FromHex("#2E2016"), RgbaColor.FromHex("#ECC49A"), RgbaColor.FromHex("#7A563B", 0.55f)),
        (RgbaColor.FromHex("#182C25"), RgbaColor.FromHex("#84DFB8"), RgbaColor.FromHex("#3A7860", 0.55f)),
        (RgbaColor.FromHex("#212742"), RgbaColor.FromHex("#A2B2F0"), RgbaColor.FromHex("#52629E", 0.55f)),
        (RgbaColor.FromHex("#311F2D"), RgbaColor.FromHex("#E6A4CA"), RgbaColor.FromHex("#7D4B6D", 0.55f)),
        (RgbaColor.FromHex("#2D291B"), RgbaColor.FromHex("#E5CF8E"), RgbaColor.FromHex("#756942", 0.55f))
    ];

    private static readonly string[] SampleCategories =
    [
        "Paper Moon Transit · Tap to Pay",
        "Telegraph Cafe · Card •• 4082",
        "Window Seat Co. · Instant Transfer",
        "Harbor Light Utility · Auto-Pay",
        "Midnight Courier · Direct Ledger",
        "Embarcadero Books · Contactless",
        "North Beach Studio · Split"
    ];

    private static readonly (string Amount, bool IsCredit)[] DemoAmounts =
    [
        ("-$14.50", false),
        ("-$28.00", false),
        ("+$64.00", true),
        ("-$9.75", false),
        ("-$18.40", false)
    ];

    public StyleId StyleId => StyleId.NativeDesignMoney;
    public string DisplayName => "Native Design Money";
    public string FamilyName => "Native Design";
    public string Description => "Fictional wallet ledger with monogram avatars, sample amounts, and timed lyric rows.";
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

        float ledgerWidth = Math.Clamp(612f * columnScale, MathF.Min(200f, width * 0.90f), width * 0.90f);
        float ledgerLeft = (width - ledgerWidth) * 0.5f;
        string fontFamily = NativeFamilyTextRenderer.ResolveFontFamily(state.FontFamilyName);

        List<LedgerRowPlan> rows = BuildLedgerRows(textCache, in state, fontFamily, ledgerWidth, viewportScale, metricScale);
        if (rows.Count == 0)
        {
            return;
        }

        bool isPlainText = state.Document.Precision == TimingPrecision.PlainText;
        double t = isPlainText ? rows[Math.Min(2, rows.Count - 1)].EndSeconds + 0.5 : state.TimeSeconds;

        if (!isPlainText && t < rows[0].StartSeconds - 0.02)
        {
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

        // Compute smooth upward ledger scroll offset and dynamically center visible stack (1..3 rows + header)
        double virtualScrollBottom = rows[0].StaticBottomDip;
        for (int i = 1; i <= latestStarted; i++)
        {
            float liftEase = (state.ReducedMotion || isPlainText)
                ? 1f
                : NativeFamilyTextRenderer.EaseOutCubic((float)((t - rows[i].StartSeconds) / LiftDurationSeconds));
            virtualScrollBottom += (rows[i].StaticBottomDip - rows[i - 1].StaticBottomDip) * liftEase;
        }

        int minVisibleIndex = Math.Max(0, latestStarted - 2);
        int oldestRenderIndex = Math.Max(0, latestStarted - 3);

        // Smooth top of visible stack in static coordinates so the header bar docks 12 DIPs above the top visible row
        double virtualVisibleTop = rows[minVisibleIndex].StaticTopDip;
        if (latestStarted >= 3 && !state.ReducedMotion && !isPlainText)
        {
            float liftEase = NativeFamilyTextRenderer.EaseOutCubic((float)((t - rows[latestStarted].StartSeconds) / LiftDurationSeconds));
            double prevVisibleTop = rows[latestStarted - 3].StaticTopDip;
            virtualVisibleTop = prevVisibleTop + (rows[minVisibleIndex].StaticTopDip - prevVisibleTop) * liftEase;
        }

        float visibleStackHeight = (float)Math.Max(rows[latestStarted].RowHeightDip, virtualScrollBottom - virtualVisibleTop);
        float headerBarHeight = 46f * columnScale;
        float headerGap = 13f * viewportScale;
        float totalGroupHeight = headerBarHeight + headerGap + visibleStackHeight;

        float groupTopY = (height - totalGroupHeight) * 0.5f;
        float headerTopY = groupTopY;
        float ledgerViewportTop = headerTopY + headerBarHeight + headerGap;
        float activeBottomY = ledgerViewportTop + visibleStackHeight;

        DrawWalletHeaderBar(
            context,
            textCache,
            fontFamily,
            new Rect(ledgerLeft, headerTopY, ledgerWidth, headerBarHeight),
            columnScale,
            metricScale,
            latestStarted,
            masterAlpha);

        // Render older ledger rows inside a top-fade gradient mask so scrolling history dissolves cleanly below the header bar
        float maskZeroY = ledgerViewportTop - 4f * viewportScale;
        float maskFullY = ledgerViewportTop + (latestStarted >= 3 ? 54f : 4f) * viewportScale;

        if (latestStarted > oldestRenderIndex)
        {
            using ID2D1GradientStopCollection maskStops = context.CreateGradientStopCollection(
            [
                new GradientStop { Position = 0f, Color = new Color4(1f, 1f, 1f, 0f) },
                new GradientStop { Position = 0.45f, Color = new Color4(1f, 1f, 1f, 0.48f) },
                new GradientStop { Position = 1f, Color = new Color4(1f, 1f, 1f, 1f) }
            ]);
            using ID2D1LinearGradientBrush topMaskBrush = context.CreateLinearGradientBrush(
                new LinearGradientBrushProperties
                {
                    StartPoint = new Vector2(0f, maskZeroY),
                    EndPoint = new Vector2(0f, maskFullY)
                },
                maskStops);

            LayerParameters1 layerParams = new()
            {
                ContentBounds = new Rect(0f, maskZeroY, width, height - maskZeroY),
                GeometricMask = null,
                MaskAntialiasMode = AntialiasMode.PerPrimitive,
                MaskTransform = Matrix3x2.Identity,
                Opacity = 1f,
                OpacityBrush = topMaskBrush,
                LayerOptions = LayerOptions1.None
            };

            context.PushLayer(layerParams, null!);
            try
            {
                for (int i = oldestRenderIndex; i < latestStarted; i++)
                {
                    int age = latestStarted - i;
                    float ageAlpha = age switch
                    {
                        1 => 0.94f,
                        2 => 0.78f,
                        _ => 0.45f * (1f - NativeFamilyTextRenderer.SmoothStep01((float)((t - rows[latestStarted].StartSeconds) / 0.30)))
                    };

                    DrawLedgerRow(
                        context,
                        textCache,
                        rows[i],
                        ledgerLeft,
                        ledgerWidth,
                        virtualScrollBottom,
                        activeBottomY,
                        viewportScale,
                        metricScale,
                        masterAlpha * ageAlpha,
                        isNewest: false,
                        t,
                        state.ReducedMotion || isPlainText);
                }
            }
            finally
            {
                context.PopLayer();
            }
        }

        // Newest active transaction row at bottom of ledger
        DrawLedgerRow(
            context,
            textCache,
            rows[latestStarted],
            ledgerLeft,
            ledgerWidth,
            virtualScrollBottom,
            activeBottomY,
            viewportScale,
            metricScale,
            masterAlpha,
            isNewest: true,
            t,
            state.ReducedMotion || isPlainText);
    }

    private static void DrawWalletHeaderBar(
        ID2D1DeviceContext context,
        TextLayoutCache textCache,
        string fontFamily,
        Rect barRect,
        float columnScale,
        float metricScale,
        int latestIndex,
        float alpha)
    {
        float r = 14f * columnScale;
        RoundedRectangle rr = new() { Rect = barRect, RadiusX = r, RadiusY = r };

        using ID2D1SolidColorBrush fillBrush = context.CreateSolidColorBrush(RgbaColor.FromHex("#15171F").ToColor4(alpha * 0.95f));
        using ID2D1SolidColorBrush borderBrush = context.CreateSolidColorBrush(RgbaColor.FromHex("#2E3344", 0.55f).ToColor4(alpha));
        context.FillRoundedRectangle(rr, fillBrush);
        context.DrawRoundedRectangle(rr, borderBrush, MathF.Max(1.0f, 1.05f * columnScale));

        // Left contactless card-chip icon + "Wallet Activity" title
        float padX = 18f * columnScale;
        float chipW = 20f * columnScale;
        float chipH = 14f * columnScale;
        Rect chipRect = new(barRect.Left + padX, barRect.Top + (barRect.Height - chipH) * 0.5f, chipW, chipH);
        RoundedRectangle chipRr = new() { Rect = chipRect, RadiusX = 3.5f * columnScale, RadiusY = 3.5f * columnScale };

        using ID2D1SolidColorBrush chipFill = context.CreateSolidColorBrush(RgbaColor.FromHex("#D5B484", 0.25f).ToColor4(alpha));
        using ID2D1SolidColorBrush chipStroke = context.CreateSolidColorBrush(RgbaColor.FromHex("#E2C394", 0.82f).ToColor4(alpha));
        context.FillRoundedRectangle(chipRr, chipFill);
        context.DrawRoundedRectangle(chipRr, chipStroke, MathF.Max(1.0f, 1.15f * columnScale));

        float titleFontSize = 14.5f * metricScale;
        (IDWriteTextLayout titleLayout, TextMeasurement titleMetrics) = textCache.GetMeasuredLayout(
            text: "Wallet Activity",
            fontFamilyName: fontFamily,
            fontSizeDip: titleFontSize,
            maxWidthDip: barRect.Width * 0.55f,
            maxHeightDip: barRect.Height,
            fontWeight: FontWeight.SemiBold,
            wordWrapping: WordWrapping.NoWrap);

        using ID2D1SolidColorBrush titleBrush = context.CreateSolidColorBrush(RgbaColor.FromHex("#A8B0C6").ToColor4(alpha));
        context.DrawTextLayout(
            new Vector2(chipRect.Right + 10f * columnScale - titleMetrics.LeftDip, barRect.Top + (barRect.Height - titleMetrics.HeightDip) * 0.5f),
            titleLayout,
            titleBrush,
            DrawTextOptions.EnableColorFont);

        // Right sample balance pill (purely fictional decorative sample amount)
        ReadOnlySpan<string> balances = ["$1,284.50", "$1,256.50", "$1,320.50", "$1,310.75"];
        string balanceText = $"Balance  {balances[Math.Abs(latestIndex) % balances.Length]}";

        (IDWriteTextLayout balLayout, TextMeasurement balMetrics) = textCache.GetMeasuredLayout(
            text: balanceText,
            fontFamilyName: fontFamily,
            fontSizeDip: 14.0f * metricScale,
            maxWidthDip: barRect.Width * 0.45f,
            maxHeightDip: barRect.Height,
            fontWeight: FontWeight.Medium,
            wordWrapping: WordWrapping.NoWrap);

        using ID2D1SolidColorBrush balBrush = context.CreateSolidColorBrush(RgbaColor.FromHex("#DCE1F0").ToColor4(alpha));
        context.DrawTextLayout(
            new Vector2(barRect.Right - padX - balMetrics.WidthDip - balMetrics.LeftDip, barRect.Top + (barRect.Height - balMetrics.HeightDip) * 0.5f),
            balLayout,
            balBrush,
            DrawTextOptions.EnableColorFont);
    }

    private static void DrawLedgerRow(
        ID2D1DeviceContext context,
        TextLayoutCache textCache,
        LedgerRowPlan row,
        float ledgerLeft,
        float ledgerWidth,
        double virtualScrollBottom,
        float activeBottomY,
        float viewportScale,
        float metricScale,
        float baseAlpha,
        bool isNewest,
        double t,
        bool reducedMotion)
    {
        float appear = reducedMotion
            ? 1f
            : NativeFamilyTextRenderer.SmoothStep01((float)((t - row.StartSeconds) / 0.18));
        float rowAlpha = baseAlpha * appear;
        if (rowAlpha <= 0.004f)
        {
            return;
        }

        float slideY = (isNewest && !reducedMotion)
            ? (1f - NativeFamilyTextRenderer.EaseOutCubic((float)((t - row.StartSeconds) / LiftDurationSeconds))) * 7f * viewportScale
            : 0f;

        float topY = (float)(activeBottomY + (row.StaticTopDip - virtualScrollBottom)) + slideY;
        Rect cardRect = new(ledgerLeft, topY, ledgerWidth, row.RowHeightDip);
        float radius = 16.5f * viewportScale;
        RoundedRectangle cardRr = new() { Rect = cardRect, RadiusX = radius, RadiusY = radius };

        bool isActivelyRevealing = isNewest && t <= row.EndSeconds + 0.15;

        // Card fill gradient & crisp 1px border
        RgbaColor fillTop = isNewest ? RgbaColor.FromHex("#202432") : RgbaColor.FromHex("#181B24");
        RgbaColor fillBottom = isNewest ? RgbaColor.FromHex("#191C28") : RgbaColor.FromHex("#14161E");
        RgbaColor borderCol = isActivelyRevealing
            ? RgbaColor.FromHex("#586488", 0.58f)
            : RgbaColor.FromHex("#2E3346", 0.44f);

        using ID2D1GradientStopCollection stops = context.CreateGradientStopCollection(
        [
            new GradientStop { Position = 0f, Color = fillTop.ToColor4(rowAlpha) },
            new GradientStop { Position = 1f, Color = fillBottom.ToColor4(rowAlpha) }
        ]);
        using ID2D1LinearGradientBrush cardFill = context.CreateLinearGradientBrush(
            new LinearGradientBrushProperties
            {
                StartPoint = new Vector2(cardRect.Left, cardRect.Top),
                EndPoint = new Vector2(cardRect.Left, cardRect.Bottom)
            },
            stops);
        using ID2D1SolidColorBrush cardBorder = context.CreateSolidColorBrush(borderCol.ToColor4(rowAlpha));

        context.FillRoundedRectangle(cardRr, cardFill);
        context.DrawRoundedRectangle(cardRr, cardBorder, MathF.Max(1.0f, 1.05f * viewportScale));

        // 1. Left Monogram Avatar Circle
        float padX = 18f * viewportScale;
        float avatarRadius = 22.5f * metricScale;
        Vector2 avatarCenter = new(cardRect.Left + padX + avatarRadius, cardRect.Top + cardRect.Height * 0.5f);

        var pal = AvatarPalettes[row.PaletteIndex % AvatarPalettes.Length];
        using ID2D1SolidColorBrush avBg = context.CreateSolidColorBrush(pal.Bg.ToColor4(rowAlpha));
        using ID2D1SolidColorBrush avRing = context.CreateSolidColorBrush(pal.Ring.ToColor4(rowAlpha));
        using ID2D1SolidColorBrush avFg = context.CreateSolidColorBrush(pal.Fg.ToColor4(rowAlpha));

        Ellipse avEllipse = new(avatarCenter, avatarRadius, avatarRadius);
        context.FillEllipse(avEllipse, avBg);
        context.DrawEllipse(avEllipse, avRing, MathF.Max(1.0f, 1.25f * viewportScale));

        (IDWriteTextLayout monoLayout, TextMeasurement monoMetrics) = textCache.GetMeasuredLayout(
            text: row.Monogram,
            fontFamilyName: row.FontFamily,
            fontSizeDip: 15.5f * metricScale,
            maxWidthDip: avatarRadius * 2f,
            maxHeightDip: avatarRadius * 2f,
            fontWeight: FontWeight.Bold,
            wordWrapping: WordWrapping.NoWrap);

        context.DrawTextLayout(
            new Vector2(avatarCenter.X - monoMetrics.WidthDip * 0.5f - monoMetrics.LeftDip, avatarCenter.Y - monoMetrics.HeightDip * 0.5f),
            monoLayout,
            avFg,
            DrawTextOptions.EnableColorFont);

        // 2. Right Restrained Sample Amount Treatment + Settlement Status
        (IDWriteTextLayout amtLayout, TextMeasurement amtMetrics) = textCache.GetMeasuredLayout(
            text: row.AmountText,
            fontFamilyName: row.FontFamily,
            fontSizeDip: 18.5f * metricScale,
            maxWidthDip: 140f * metricScale,
            maxHeightDip: 36f * metricScale,
            fontWeight: FontWeight.SemiBold,
            wordWrapping: WordWrapping.NoWrap);

        float amtRight = cardRect.Right - padX;
        float amtTop = cardRect.Top + 15f * metricScale;

        if (row.IsCredit)
        {
            float pillPadX = 9f * metricScale;
            float pillPadY = 3.5f * metricScale;
            Rect amtPill = new(
                amtRight - amtMetrics.WidthDip - pillPadX * 2f,
                amtTop - pillPadY,
                amtMetrics.WidthDip + pillPadX * 2f,
                amtMetrics.HeightDip + pillPadY * 2f);
            RoundedRectangle amtRr = new() { Rect = amtPill, RadiusX = 8f * metricScale, RadiusY = 8f * metricScale };

            using ID2D1SolidColorBrush creditBg = context.CreateSolidColorBrush(RgbaColor.FromHex("#152E24").ToColor4(rowAlpha));
            using ID2D1SolidColorBrush creditFg = context.CreateSolidColorBrush(RgbaColor.FromHex("#7EE4B8").ToColor4(rowAlpha));
            context.FillRoundedRectangle(amtRr, creditBg);
            context.DrawTextLayout(
                new Vector2(amtPill.Left + pillPadX - amtMetrics.LeftDip, amtTop),
                amtLayout,
                creditFg,
                DrawTextOptions.EnableColorFont);
        }
        else
        {
            using ID2D1SolidColorBrush debitFg = context.CreateSolidColorBrush(RgbaColor.FromHex("#ECEFF8").ToColor4(rowAlpha));
            context.DrawTextLayout(
                new Vector2(amtRight - amtMetrics.WidthDip - amtMetrics.LeftDip, amtTop),
                amtLayout,
                debitFg,
                DrawTextOptions.EnableColorFont);
        }

        string statusLabel = (isNewest && t < row.Words[^1].StartSeconds + 0.08) ? "Authorizing" : "Settled";
        (IDWriteTextLayout stLayout, TextMeasurement stMetrics) = textCache.GetMeasuredLayout(
            text: statusLabel,
            fontFamilyName: row.FontFamily,
            fontSizeDip: 12.2f * metricScale,
            maxWidthDip: 130f * metricScale,
            maxHeightDip: 24f * metricScale,
            fontWeight: FontWeight.Medium,
            wordWrapping: WordWrapping.NoWrap);

        RgbaColor stCol = statusLabel == "Authorizing"
            ? RgbaColor.FromHex("#D6B27C")
            : RgbaColor.FromHex("#707890");
        using ID2D1SolidColorBrush stBrush = context.CreateSolidColorBrush(stCol.ToColor4(rowAlpha));
        context.DrawTextLayout(
            new Vector2(amtRight - stMetrics.WidthDip - stMetrics.LeftDip, amtTop + amtMetrics.HeightDip + 4.5f * metricScale),
            stLayout,
            stBrush,
            DrawTextOptions.EnableColorFont);

        // 3. Center Word-by-Word Timed Lyric + Category Subtitle
        float textLeft = avatarCenter.X + avatarRadius + 16f * viewportScale;
        float lyricTop = cardRect.Top + 14f * metricScale;

        IDWriteTextLayout lyricLayout = textCache.GetOrCreateLayout(
            text: row.Text,
            fontFamilyName: row.FontFamily,
            fontSizeDip: row.LyricFontSizeDip,
            maxWidthDip: row.MaxLyricWidthDip,
            maxHeightDip: row.RowHeightDip * 2f,
            fontWeight: FontWeight.SemiBold,
            wordWrapping: WordWrapping.Wrap,
            lineSpacingDip: row.LyricLineSpacingDip,
            baselineDip: row.LyricBaselineDip);

        Vector2 lyricOrigin = new(textLeft - row.LyricLeftOffsetDip, lyricTop);
        NativeFamilyTextRenderer.DrawTimedText(
            context,
            lyricLayout,
            row.Text,
            row.Words,
            lyricOrigin,
            settledColor: RgbaColor.FromHex("#F0F2FA"),
            activeColor: RgbaColor.FromHex("#FFFFFF"),
            unrevealedColor: RgbaColor.FromHex("#484E64", 0.24f),
            baseAlpha: rowAlpha,
            timeSeconds: t,
            reducedMotion: reducedMotion);

        float subTop = lyricTop + row.LyricHeightDip + 4.5f * metricScale;
        (IDWriteTextLayout subLayout, TextMeasurement subMetrics) = textCache.GetMeasuredLayout(
            text: row.SubtitleText,
            fontFamilyName: row.FontFamily,
            fontSizeDip: 13.5f * metricScale,
            maxWidthDip: row.MaxLyricWidthDip,
            maxHeightDip: 24f * metricScale,
            fontWeight: FontWeight.Medium,
            wordWrapping: WordWrapping.NoWrap);

        using ID2D1SolidColorBrush subBrush = context.CreateSolidColorBrush(RgbaColor.FromHex("#828A9E").ToColor4(rowAlpha));
        context.DrawTextLayout(
            new Vector2(textLeft - subMetrics.LeftDip, subTop),
            subLayout,
            subBrush,
            DrawTextOptions.EnableColorFont);
    }

    private static List<LedgerRowPlan> BuildLedgerRows(
        TextLayoutCache textCache,
        in SceneFrameState state,
        string fontFamily,
        float ledgerWidth,
        float viewportScale,
        float metricScale)
    {
        IReadOnlyList<LyricLine> lines = state.Document.Lines;
        List<LedgerRowPlan> rows = new(lines.Count);

        float padX = 18f * viewportScale;
        float avatarRadius = 22.5f * metricScale;
        float amountColumnWidth = 112f * metricScale;
        float maxLyricWidth = MathF.Max(80f, ledgerWidth - padX * 2f - avatarRadius * 2f - 16f * viewportScale - amountColumnWidth);

        float lyricFontSize = 21.5f * metricScale;
        float lyricLineSpacing = 27.5f * metricScale;
        float lyricBaseline = 22.0f * metricScale;

        bool isDemo = string.Equals(state.Document.TrackId, DemoFixture.DemoTrackId, StringComparison.Ordinal);
        float staticCursorY = 0f;

        for (int i = 0; i < lines.Count; i++)
        {
            LyricLine line = lines[i];
            if (string.IsNullOrWhiteSpace(line.Text) && line.Words.Count == 0)
            {
                continue;
            }

            if (rows.Count > 0)
            {
                staticCursorY += 10.5f * viewportScale;
            }

            (string normText, List<NativeFamilyTextRenderer.WordSpan> spans) =
                NativeFamilyTextRenderer.BuildWordSpans(line.Text, line.Words, line.StartSeconds, line.EndSeconds);

            (_, TextMeasurement lyricMetrics) = textCache.GetMeasuredLayout(
                text: normText,
                fontFamilyName: fontFamily,
                fontSizeDip: lyricFontSize,
                maxWidthDip: maxLyricWidth,
                maxHeightDip: 500f,
                fontWeight: FontWeight.SemiBold,
                wordWrapping: WordWrapping.Wrap,
                lineSpacingDip: lyricLineSpacing,
                baselineDip: lyricBaseline);

            float lyricH = MathF.Max(lyricLineSpacing, lyricMetrics.HeightDip);
            float rowH = 14f * metricScale + lyricH + 4.5f * metricScale + 18f * metricScale + 14f * metricScale;

            string monogram = BuildMonogram(normText, i);
            string amountText;
            bool isCredit;
            if (isDemo && i < DemoAmounts.Length)
            {
                (amountText, isCredit) = DemoAmounts[i];
            }
            else
            {
                DeterministicRng rng = new(state.DeterministicSeed, state.Document.TrackId, i, salt: 0x4D4E59);
                isCredit = line.Speaker == SpeakerRole.Outgoing || (line.Speaker == SpeakerRole.Default && rng.NextFloat() < 0.28f);
                int dollars = rng.NextInt(4, 96);
                int cents = rng.NextInt(0, 4) * 25;
                amountText = $"{(isCredit ? "+" : "-")}${dollars}.{cents:00}";
            }

            string subtitle = line.Attachment is { Kind: AttachmentKind.LocationMap } loc && !string.IsNullOrWhiteSpace(loc.PlaceCaption)
                ? $"{loc.PlaceCaption} · Tap to Pay"
                : SampleCategories[i % SampleCategories.Length];

            rows.Add(new LedgerRowPlan(
                Index: rows.Count,
                Text: normText,
                StartSeconds: line.StartSeconds,
                EndSeconds: line.EndSeconds,
                Words: spans,
                FontFamily: fontFamily,
                LyricFontSizeDip: lyricFontSize,
                LyricLineSpacingDip: lyricLineSpacing,
                LyricBaselineDip: lyricBaseline,
                MaxLyricWidthDip: maxLyricWidth,
                LyricLeftOffsetDip: lyricMetrics.LeftDip,
                LyricHeightDip: lyricH,
                RowHeightDip: rowH,
                StaticTopDip: staticCursorY,
                StaticBottomDip: staticCursorY + rowH,
                Monogram: monogram,
                AmountText: amountText,
                IsCredit: isCredit,
                SubtitleText: subtitle,
                PaletteIndex: i));

            staticCursorY += rowH;
        }

        return rows;
    }

    private static string BuildMonogram(string text, int index)
    {
        char first = '\0';
        char second = '\0';
        bool inWord = false;

        foreach (char c in text)
        {
            if (char.IsLetterOrDigit(c))
            {
                if (!inWord)
                {
                    if (first == '\0')
                    {
                        first = char.ToUpperInvariant(c);
                    }
                    else if (second == '\0')
                    {
                        second = char.ToUpperInvariant(c);
                        break;
                    }
                    inWord = true;
                }
            }
            else if (char.IsWhiteSpace(c))
            {
                inWord = false;
            }
        }

        if (first == '\0')
        {
            return "AL";
        }
        if (second == '\0')
        {
            char fallback = (char)('A' + (index * 5 + 3) % 26);
            return $"{first}{fallback}";
        }
        return $"{first}{second}";
    }

    private static float ComputeMasterAlpha(
        IReadOnlyList<LedgerRowPlan> rows,
        int latestStarted,
        double t,
        double durationSeconds,
        bool isPlainText)
    {
        if (isPlainText)
        {
            return 1f;
        }

        LedgerRowPlan current = rows[latestStarted];
        if (latestStarted == rows.Count - 1)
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

    private sealed record LedgerRowPlan(
        int Index,
        string Text,
        double StartSeconds,
        double EndSeconds,
        IReadOnlyList<NativeFamilyTextRenderer.WordSpan> Words,
        string FontFamily,
        float LyricFontSizeDip,
        float LyricLineSpacingDip,
        float LyricBaselineDip,
        float MaxLyricWidthDip,
        float LyricLeftOffsetDip,
        float LyricHeightDip,
        float RowHeightDip,
        float StaticTopDip,
        float StaticBottomDip,
        string Monogram,
        string AmountText,
        bool IsCredit,
        string SubtitleText,
        int PaletteIndex);
}
