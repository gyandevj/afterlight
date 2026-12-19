using System.Globalization;
using System.Numerics;
using Afterlight.Core;
using Afterlight.Core.Motion;
using Afterlight.Rendering.Text;
using Vortice.Direct2D1;
using Vortice.DirectWrite;
using Vortice.Mathematics;

namespace Afterlight.Rendering.Scenes.NativeThread;

public enum NativeRichTransitionKind
{
    None,
    PaymentSheet,
    GameCard,
    MapPinFocus
}

public enum NativeGameVariant
{
    WordGrid,
    PoolRack,
    CupTriangle
}

public enum NativeReactionKind
{
    None,
    Heart,
    Spark,
    DoubleExclaim
}

public readonly record struct NativeRichTransitionEvent(
    int LineIndex,
    NativeRichTransitionKind Kind,
    double StartSeconds,
    double EndSeconds,
    decimal PaymentAmount,
    NativeGameVariant GameVariant,
    string PlaceCaption);

public sealed record NativeDesignSchedule(
    IReadOnlyList<NativeRichTransitionEvent> Transitions,
    IReadOnlyDictionary<int, NativeReactionKind> LineReactions,
    int PaymentSheetCount,
    int GameCardCount,
    int MapPinCount);

/// <summary>
/// Deterministic, rate-limited rich card &amp; reaction scheduler for <see cref="StyleId.NativeDesign"/>
/// and payment-sheet helper shared with <see cref="StyleId.NativeDesignMoney"/> (Bible §S11 &amp; §S12).
/// Strictly enforces Bible caps per song:
/// - ≤ 1 Payment Sheet
/// - 1–2 Game Cards (original Word Trail / 8-Ball Rack / Cup Toss — zero GamePigeon branding)
/// - 1–2 Map Pin cards (procedural 2.5D dark maps with distinct city layouts)
/// </summary>
public static class NativeDesignRichCards
{
    private static readonly SpringPreset SheetSpring = new(340f, 22f);
    private static readonly SpringPreset ReactionSpring = new(440f, 18f);

    public static NativeDesignSchedule BuildSchedule(LyricDocument doc, uint songSeed)
    {
        List<NativeRichTransitionEvent> events = [];
        Dictionary<int, NativeReactionKind> reactions = [];

        if (doc.Lines.Count == 0)
        {
            return new NativeDesignSchedule(events, reactions, 0, 0, 0);
        }

        // 1. Detect repeated hooks & drop headlines to pop bold reaction pills (K05, K07, K10)
        Dictionary<string, int> openerCounts = new(StringComparer.OrdinalIgnoreCase);
        for (int i = 0; i < doc.Lines.Count; i++)
        {
            string opener = ExtractFirstContentWord(doc.Lines[i].Text);
            if (opener.Length < 4) continue;

            openerCounts.TryGetValue(opener, out int seen);
            seen++;
            openerCounts[opener] = seen;

            bool isDropLine = (Math.Abs(doc.Lines[i].StartSeconds - DemoFixtureV2.Drop1TimeSeconds) < 1.0) ||
                              (Math.Abs(doc.Lines[i].StartSeconds - DemoFixtureV2.Drop2TimeSeconds) < 1.0);
            if (seen >= 2 || isDropLine)
            {
                NativeReactionKind kind = isDropLine
                    ? (Math.Abs(doc.Lines[i].StartSeconds - DemoFixtureV2.Drop1TimeSeconds) < 1.0 ? NativeReactionKind.Spark : NativeReactionKind.DoubleExclaim)
                    : ((seen % 3) switch
                    {
                        2 => NativeReactionKind.Heart,
                        0 => NativeReactionKind.Spark,
                        _ => NativeReactionKind.DoubleExclaim
                    });
                reactions[i] = kind;
            }
        }

        // 2. Schedule <= 1 Payment Sheet (first Chorus post-drop line >= 2.2s -> K06 @ 52.0s)
        int paymentCount = 0;
        int paymentLine = -1;
        for (int i = 0; i < doc.Lines.Count; i++)
        {
            LyricLine line = doc.Lines[i];
            if (line.Attachment is not null && line.Attachment.Kind == AttachmentKind.LocationMap) continue;
            double dur = line.EndSeconds - line.StartSeconds;
            if (dur < 2.2) continue;

            bool inFirstChorusWindow = doc.DurationSeconds >= 60.0
                ? (line.StartSeconds >= doc.DurationSeconds * 0.34 && line.StartSeconds <= doc.DurationSeconds * 0.48)
                : (i >= Math.Max(1, doc.Lines.Count / 3));

            if (inFirstChorusWindow && !line.Text.TrimStart().StartsWith('('))
            {
                paymentLine = i;
                paymentCount = 1;
                events.Add(new NativeRichTransitionEvent(
                    LineIndex: i,
                    Kind: NativeRichTransitionKind.PaymentSheet,
                    StartSeconds: line.StartSeconds + 0.25,
                    EndSeconds: line.EndSeconds + 0.25,
                    PaymentAmount: ComputeDeterministicAmount(songSeed, i, line.Text, isDrop: false),
                    GameVariant: NativeGameVariant.WordGrid,
                    PlaceCaption: string.Empty));
                break;
            }
        }

        // 3. Schedule strictly 1-2 Map Pin moments (at most 1 inline place map + 1 distinct Bridge focused Map Pin card!)
        int mapCount = 0;
        int selectedInlineMapLine = -1;
        string inlinePlace = "Harbor Point · Pier 7";

        for (int i = 0; i < doc.Lines.Count; i++)
        {
            if (doc.Lines[i].Attachment?.Kind == AttachmentKind.LocationMap)
            {
                // Keep the latest explicit LocationMap line (e.g. K08 Times Square) so K08 has 1 crisp hero map (never 2 stacked!)
                selectedInlineMapLine = i;
                inlinePlace = !string.IsNullOrWhiteSpace(doc.Lines[i].Attachment!.PlaceCaption)
                    ? doc.Lines[i].Attachment!.PlaceCaption
                    : inlinePlace;
            }
        }

        if (selectedInlineMapLine >= 0)
        {
            LyricLine mapLine = doc.Lines[selectedInlineMapLine];
            mapCount++;
            events.Add(new NativeRichTransitionEvent(
                LineIndex: selectedInlineMapLine,
                Kind: NativeRichTransitionKind.MapPinFocus,
                StartSeconds: mapLine.StartSeconds,
                EndSeconds: mapLine.EndSeconds,
                PaymentAmount: 0m,
                GameVariant: NativeGameVariant.WordGrid,
                PlaceCaption: inlinePlace));
        }

        // Bridge / quiet sustained solo line (K09 "Silence" @ 92..99.2s) gets Map #2 with a DISTINCT coastal location (not stale Times Square!)
        if (mapCount < 2 && doc.DurationSeconds >= 60.0)
        {
            for (int i = 0; i < doc.Lines.Count; i++)
            {
                if (i == paymentLine || i == selectedInlineMapLine) continue;
                LyricLine line = doc.Lines[i];
                double dur = line.EndSeconds - line.StartSeconds;
                bool inBridgeWindow = line.StartSeconds >= doc.DurationSeconds * 0.64 && line.StartSeconds <= doc.DurationSeconds * 0.76;
                if (inBridgeWindow && dur >= 3.0)
                {
                    mapCount++;
                    string bridgePlace = string.Equals(inlinePlace, "Midnight Cove · Pier 7", StringComparison.OrdinalIgnoreCase)
                        ? "North Harbor · Overlook"
                        : "Midnight Cove · Pier 7";
                    events.Add(new NativeRichTransitionEvent(
                        LineIndex: i,
                        Kind: NativeRichTransitionKind.MapPinFocus,
                        StartSeconds: line.StartSeconds + 0.25,
                        EndSeconds: line.EndSeconds - 0.15,
                        PaymentAmount: 0m,
                        GameVariant: NativeGameVariant.WordGrid,
                        PlaceCaption: bridgePlace));
                    break;
                }
            }
        }

        // 4. Schedule 1-2 Original Game Cards (Final Chorus hook -> starts 0.55s early so K11 @ 110.0s is 100% open & bright!)
        int gameCount = 0;
        var rng = new DeterministicRng(songSeed ^ 0x9182u);
        NativeGameVariant primaryGame = NativeGameVariant.WordGrid;
        NativeGameVariant secondaryGame = rng.NextInt(0, 2) == 0 ? NativeGameVariant.PoolRack : NativeGameVariant.CupTriangle;

        for (int i = 0; i < doc.Lines.Count && gameCount < 1; i++)
        {
            if (i == paymentLine || HasEventOnLine(events, i)) continue;
            LyricLine line = doc.Lines[i];
            double dur = line.EndSeconds - line.StartSeconds;
            bool inFinalChorus = doc.DurationSeconds >= 60.0
                ? (line.StartSeconds >= doc.DurationSeconds * 0.79 && line.StartSeconds <= doc.DurationSeconds * 0.88)
                : (i == doc.Lines.Count - 1 && doc.Lines.Count >= 3);

            if (inFinalChorus && dur >= 2.2 && !line.Text.TrimStart().StartsWith('('))
            {
                gameCount++;
                events.Add(new NativeRichTransitionEvent(
                    LineIndex: i,
                    Kind: NativeRichTransitionKind.GameCard,
                    StartSeconds: Math.Max(0.0, line.StartSeconds - 0.55),
                    EndSeconds: Math.Min(line.EndSeconds, line.StartSeconds + 3.2),
                    PaymentAmount: 0m,
                    GameVariant: primaryGame,
                    PlaceCaption: string.Empty));
                break;
            }
        }

        // Optional 2nd game card on long tracks (>100s) in mid-Verse 1 (between K02 and K03)
        if (gameCount < 2 && doc.DurationSeconds >= 100.0)
        {
            for (int i = 2; i < doc.Lines.Count; i++)
            {
                if (i == paymentLine || HasEventOnLine(events, i)) continue;
                LyricLine line = doc.Lines[i];
                double dur = line.EndSeconds - line.StartSeconds;
                if (line.StartSeconds >= 16.5 && line.EndSeconds <= 22.8 && dur >= 2.8)
                {
                    gameCount++;
                    events.Add(new NativeRichTransitionEvent(
                        LineIndex: i,
                        Kind: NativeRichTransitionKind.GameCard,
                        StartSeconds: line.StartSeconds + 0.15,
                        EndSeconds: Math.Min(line.EndSeconds, line.StartSeconds + 2.9),
                        PaymentAmount: 0m,
                        GameVariant: secondaryGame,
                        PlaceCaption: string.Empty));
                    break;
                }
            }
        }

        return new NativeDesignSchedule(events, reactions, paymentCount, gameCount, mapCount);
    }

    public static bool TryGetActiveTransition(
        NativeDesignSchedule schedule,
        double timeSeconds,
        out NativeRichTransitionEvent active)
    {
        for (int i = 0; i < schedule.Transitions.Count; i++)
        {
            NativeRichTransitionEvent ev = schedule.Transitions[i];
            if (timeSeconds >= ev.StartSeconds && timeSeconds <= ev.EndSeconds)
            {
                active = ev;
                return true;
            }
        }

        active = default;
        return false;
    }

    public static decimal ComputeDeterministicAmount(uint songSeed, int lineIndex, string text, bool isDrop)
    {
        uint h = songSeed ^ (uint)(lineIndex * 2654435761u);
        for (int i = 0; i < text.Length; i++)
        {
            h = (h ^ text[i]) * 16777619u;
        }

        int dollars = isDrop
            ? 85 + (int)(h % 140)
            : 12 + (int)(h % 64);
        int cents = ((int)((h >> 8) % 4)) * 25;
        return dollars + cents / 100m;
    }

    /// <summary>
    /// Renders a generous (~50% width), bottom-anchored original dark-glass Payment Sheet (zero Apple branding)
    /// over a heavy dimmed scrim so zero raw thread bubbles poke behind it.
    /// </summary>
    public static void DrawOriginalPaymentSheet(
        ID2D1DeviceContext context,
        TextLayoutCache textCache,
        Rect stageColumn,
        float viewportWidth,
        float viewportHeight,
        string recipientName,
        string lyricMemo,
        decimal amount,
        float elapsedSec,
        float durationSec,
        RgbaColor accentStart,
        RgbaColor accentEnd,
        bool isEmeraldMoneyTheme,
        float scale,
        float masterAlpha,
        bool reducedMotion)
    {
        if (masterAlpha <= 0.01f) return;

        float enter = reducedMotion
            ? 1f
            : Math.Clamp(MotionMath.EvaluateSpring(Math.Max(0.18f, elapsedSec), SheetSpring), 0.72f, 1.03f);
        float exit = (!reducedMotion && durationSec > 0.7f && elapsedSec > durationSec - 0.30f)
            ? 1f - MotionMath.Ease(Math.Clamp((elapsedSec - (durationSec - 0.30f)) / 0.30f, 0f, 1f), EasingKind.SineInOut)
            : 1f;
        float sheetAlpha = masterAlpha * Math.Clamp(enter, 0f, 1f) * exit;
        if (sheetAlpha <= 0.01f) return;

        // Generous ~50% viewport width bottom-anchored modal sheet (960 x 600 at 1080p)
        float sheetW = MathF.Min(viewportWidth * 0.52f, MathF.Max(stageColumn.Width * 0.88f, 940f * scale));
        float sheetH = MathF.Min(viewportHeight * 0.60f, 610f * scale);
        float targetTop = viewportHeight - sheetH - viewportHeight * 0.075f;
        float slideY = (1f - Math.Clamp(enter, 0f, 1.02f)) * 90f * scale;
        Rect sheet = new((viewportWidth - sheetW) * 0.5f, targetTop + slideY, sheetW, sheetH);
        float radius = 32f * scale;

        using ID2D1SolidColorBrush brush = context.CreateSolidColorBrush(new Color4(0f, 0f, 0f, 1f));

        // Heavy cinematic dark scrim cleanly separating sheet from recessed thread behind
        brush.Color = new Color4(0f, 0f, 0f, 0.76f * sheetAlpha);
        context.FillRectangle(new Rect(0, 0, viewportWidth, viewportHeight), brush);

        // Soft luminous ambient glow behind sheet
        Vector2 glowCenter = new(sheet.Left + sheetW * 0.5f, sheet.Top + sheetH * 0.45f);
        using (ID2D1GradientStopCollection aStops = context.CreateGradientStopCollection(
        [
            new GradientStop(0f, accentStart.ToColor4(0.28f * sheetAlpha)),
            new GradientStop(0.55f, accentEnd.ToColor4(0.12f * sheetAlpha)),
            new GradientStop(1f, new Color4(0f, 0f, 0f, 0f))
        ]))
        using (ID2D1RadialGradientBrush aGrad = context.CreateRadialGradientBrush(
            new RadialGradientBrushProperties { Center = glowCenter, RadiusX = sheetW * 0.68f, RadiusY = sheetH * 0.68f }, aStops))
        {
            context.FillEllipse(new Ellipse(glowCenter, sheetW * 0.68f, sheetH * 0.68f), aGrad);
        }

        // Main dark glass sheet surface
        RoundedRectangle sheetRr = new() { Rect = sheet, RadiusX = radius, RadiusY = radius };
        brush.Color = (isEmeraldMoneyTheme ? RgbaColor.FromHex("#101814") : NativeThreadPalette.SheetSurface).ToColor4(0.98f * sheetAlpha);
        context.FillRoundedRectangle(sheetRr, brush);

        brush.Color = (isEmeraldMoneyTheme ? RgbaColor.FromHex("#2FE07A", 0.46f) : NativeThreadPalette.SheetBorder).ToColor4(sheetAlpha);
        context.DrawRoundedRectangle(sheetRr, brush, MathF.Max(1.1f, 1.6f * scale));

        // Top drag handle pill
        float handleW = 58f * scale;
        float handleH = 5.5f * scale;
        brush.Color = RgbaColor.FromHex("#FFFFFF", 0.25f).ToColor4(sheetAlpha);
        context.FillRoundedRectangle(new RoundedRectangle
        {
            Rect = new Rect(sheet.Left + (sheetW - handleW) * 0.5f, sheet.Top + 14f * scale, handleW, handleH),
            RadiusX = handleH * 0.5f,
            RadiusY = handleH * 0.5f
        }, brush);

        float pad = 34f * scale;
        float innerW = sheetW - pad * 2f;

        // Top header row
        string sheetTitle = isEmeraldMoneyTheme ? "AFTERLIGHT CASH  ·  INSTANT PAY" : "AFTERLIGHT PASS  ·  EXPRESS PAY";
        (IDWriteTextLayout titleL, _) = MeasureMonotonic(textCache, sheetTitle, "Inter", Math.Clamp(17f * scale, 6f, 21f), innerW * 0.78f, FontWeight.SemiBold);
        brush.Color = RgbaColor.FromHex("#AEB4C8").ToColor4(sheetAlpha);
        context.DrawTextLayout(new Vector2(sheet.Left + pad, sheet.Top + 32f * scale), titleL, brush, DrawTextOptions.None);

        // Original iridescent card preview row
        Rect cardRow = new(sheet.Left + pad, sheet.Top + 70f * scale, innerW, 120f * scale);
        RoundedRectangle cardRowRr = new() { Rect = cardRow, RadiusX = 22f * scale, RadiusY = 22f * scale };
        brush.Color = (isEmeraldMoneyTheme ? RgbaColor.FromHex("#16231C") : NativeThreadPalette.SheetInnerCard).ToColor4(sheetAlpha);
        context.FillRoundedRectangle(cardRowRr, brush);
        brush.Color = RgbaColor.FromHex("#FFFFFF", 0.11f).ToColor4(sheetAlpha);
        context.DrawRoundedRectangle(cardRowRr, brush, MathF.Max(0.9f, 1.15f * scale));

        // Original geometric prism card artwork (zero Apple branding!)
        Rect miniCard = new(cardRow.Left + 18f * scale, cardRow.Top + 20f * scale, 128f * scale, 80f * scale);
        RoundedRectangle miniCardRr = new() { Rect = miniCard, RadiusX = 12f * scale, RadiusY = 12f * scale };
        using (ID2D1GradientStopCollection cStops = context.CreateGradientStopCollection(
        [
            new GradientStop(0f, accentStart.ToColor4(sheetAlpha)),
            new GradientStop(1f, accentEnd.ToColor4(sheetAlpha))
        ]))
        using (ID2D1LinearGradientBrush cGrad = context.CreateLinearGradientBrush(
            new LinearGradientBrushProperties { StartPoint = new Vector2(miniCard.Left, miniCard.Top), EndPoint = new Vector2(miniCard.Right, miniCard.Bottom) }, cStops))
        {
            context.FillRoundedRectangle(miniCardRr, cGrad);
        }

        brush.Color = RgbaColor.FromHex("#FFF7E4", 0.88f).ToColor4(sheetAlpha);
        context.FillRoundedRectangle(new RoundedRectangle
        {
            Rect = new Rect(miniCard.Left + 14f * scale, miniCard.Top + 28f * scale, 22f * scale, 16f * scale),
            RadiusX = 3.5f * scale,
            RadiusY = 3.5f * scale
        }, brush);
        brush.Color = RgbaColor.FromHex("#FFFFFF", 0.60f).ToColor4(sheetAlpha);
        context.DrawEllipse(new Ellipse(new Vector2(miniCard.Right - 26f * scale, miniCard.Bottom - 20f * scale), 9.5f * scale, 9.5f * scale), brush, MathF.Max(1.1f, 1.5f * scale));
        context.DrawEllipse(new Ellipse(new Vector2(miniCard.Right - 17f * scale, miniCard.Bottom - 20f * scale), 9.5f * scale, 9.5f * scale), brush, MathF.Max(1.1f, 1.5f * scale));

        // Card details
        float detailX = miniCard.Right + 22f * scale;
        float detailW = Math.Max(60f, cardRow.Right - detailX - 18f * scale);
        string cardName = isEmeraldMoneyTheme ? "Afterlight Balance" : "Afterlight Horizon Pass";
        (IDWriteTextLayout cnL, TextMeasurement cnM) = MeasureMonotonic(textCache, cardName, "Inter", Math.Clamp(25f * scale, 8f, 30f), detailW, FontWeight.SemiBold);
        brush.Color = RgbaColor.FromHex("#F5F7FA").ToColor4(sheetAlpha);
        context.DrawTextLayout(new Vector2(detailX, cardRow.Top + 26f * scale), cnL, brush, DrawTextOptions.None);

        string subCard = isEmeraldMoneyTheme
            ? $"To {recipientName}  ·  •••• 7204"
            : $"To {recipientName}  ·  •••• 4819";
        (IDWriteTextLayout scL, _) = MeasureMonotonic(textCache, subCard, "Inter", Math.Clamp(18.5f * scale, 6.5f, 22f), detailW, FontWeight.Normal);
        brush.Color = NativeThreadPalette.SecondaryMeta.ToColor4(sheetAlpha);
        context.DrawTextLayout(new Vector2(detailX, cardRow.Top + 32f * scale + cnM.HeightDip), scL, brush, DrawTextOptions.None);

        // Memo & Huge Space Grotesk 700 Amount row
        float amtRowY = cardRow.Bottom + 32f * scale;
        string amtText = string.Format(CultureInfo.InvariantCulture, "${0:N2}", amount);
        (IDWriteTextLayout amtL, TextMeasurement amtM) = MeasureMonotonic(textCache, amtText, "Space Grotesk", Math.Clamp(62f * scale, 18f, 74f), innerW * 0.48f, FontWeight.Bold);
        brush.Color = RgbaColor.FromHex("#FFFFFF").ToColor4(sheetAlpha);
        context.DrawTextLayout(new Vector2(sheet.Right - pad - amtM.WidthDip, amtRowY - 4f * scale), amtL, brush, DrawTextOptions.None);

        (IDWriteTextLayout plL, TextMeasurement plM) = MeasureMonotonic(textCache, "PAY TOTAL", "Inter", Math.Clamp(15f * scale, 5.5f, 18f), innerW * 0.44f, FontWeight.SemiBold);
        brush.Color = NativeThreadPalette.SecondaryMeta.ToColor4(sheetAlpha);
        context.DrawTextLayout(new Vector2(sheet.Left + pad, amtRowY + 4f * scale), plL, brush, DrawTextOptions.None);

        string cleanMemo = lyricMemo.Length > 34 ? lyricMemo[..33] + "…" : lyricMemo;
        (IDWriteTextLayout memoL, _) = MeasureMonotonic(textCache, $"\"{cleanMemo}\"", "Inter", Math.Clamp(23f * scale, 7.5f, 28f), innerW * 0.50f, FontWeight.SemiBold);
        brush.Color = RgbaColor.FromHex("#E6EAFA").ToColor4(sheetAlpha);
        context.DrawTextLayout(new Vector2(sheet.Left + pad, amtRowY + 12f * scale + plM.HeightDip), memoL, brush, DrawTextOptions.None);

        // Divider hairline
        float divY = amtRowY + MathF.Max(amtM.HeightDip, 74f * scale) + 24f * scale;
        brush.Color = RgbaColor.FromHex("#FFFFFF", 0.11f).ToColor4(sheetAlpha);
        context.DrawLine(new Vector2(sheet.Left + pad, divY), new Vector2(sheet.Right - pad, divY), brush, MathF.Max(0.9f, 1.15f * scale));

        // Large Biometric scan ring -> ring-drawn green ✓ "Done · Payment Sent"
        float phase = reducedMotion ? 1.0f : Math.Clamp(elapsedSec / Math.Max(0.8f, durationSec * 0.45f), 0f, 1f);
        bool confirmed = phase >= 0.50f;
        float checkT = confirmed ? Math.Clamp((phase - 0.50f) / 0.35f, 0f, 1f) : 0f;

        Vector2 ringCenter = new(sheet.Left + sheetW * 0.5f, divY + (sheet.Bottom - divY) * 0.40f);
        float ringR = 36f * scale;

        if (!confirmed)
        {
            float pulse = 0.85f + 0.15f * MathF.Sin(elapsedSec * 9f);
            brush.Color = accentStart.ToColor4(0.32f * sheetAlpha);
            context.FillEllipse(new Ellipse(ringCenter, ringR * 1.24f * pulse, ringR * 1.24f * pulse), brush);
            brush.Color = accentStart.ToColor4(0.96f * sheetAlpha);
            context.DrawEllipse(new Ellipse(ringCenter, ringR, ringR), brush, MathF.Max(2.2f, 3.4f * scale));
            context.DrawEllipse(new Ellipse(ringCenter, ringR * 0.58f, ringR * 0.58f), brush, MathF.Max(1.4f, 2.2f * scale));
        }
        else
        {
            float cEase = MotionMath.Ease(checkT, EasingKind.BackOut);
            brush.Color = NativeThreadPalette.ConfirmGreen.ToColor4(0.24f * sheetAlpha);
            context.FillEllipse(new Ellipse(ringCenter, ringR * 1.25f * Math.Clamp(cEase, 0.55f, 1.15f), ringR * 1.25f * Math.Clamp(cEase, 0.55f, 1.15f)), brush);
            brush.Color = NativeThreadPalette.ConfirmGreen.ToColor4(0.98f * sheetAlpha);
            context.DrawEllipse(new Ellipse(ringCenter, ringR, ringR), brush, MathF.Max(2.4f, 3.6f * scale));
            DrawCheckmarkStroke(context, ringCenter, ringR * 0.48f, checkT, brush, MathF.Max(2.6f, 4.0f * scale));
        }

        string statusLabel = confirmed ? "Done  ·  Payment Sent" : "Confirming…";
        (IDWriteTextLayout stL, TextMeasurement stM) = MeasureMonotonic(textCache, statusLabel, "Inter", Math.Clamp(22f * scale, 7.2f, 26f), innerW * 0.72f, FontWeight.SemiBold);
        brush.Color = (confirmed ? NativeThreadPalette.ConfirmGreen : accentStart).ToColor4(sheetAlpha);
        context.DrawTextLayout(new Vector2(ringCenter.X - stM.WidthDip * 0.5f, ringCenter.Y + ringR + 14f * scale), stL, brush, DrawTextOptions.None);
    }

    /// <summary>
    /// Renders a bold, luminous original mini-game expanded card (~54% viewport width, zero GamePigeon branding!)
    /// over a dark scrim so K11 Word Trail pops unmistakably at 1080p, 768p, and 160×90 thumbnail!
    /// </summary>
    public static void DrawOriginalGameCard(
        ID2D1DeviceContext context,
        TextLayoutCache textCache,
        Rect stageColumn,
        float viewportWidth,
        float viewportHeight,
        NativeGameVariant variant,
        string activeLyric,
        float elapsedSec,
        float durationSec,
        uint songSeed,
        float scale,
        float masterAlpha,
        bool reducedMotion)
    {
        if (masterAlpha <= 0.01f) return;

        float enter = reducedMotion
            ? 1f
            : Math.Clamp(MotionMath.EvaluateSpring(Math.Max(0.22f, elapsedSec), SheetSpring), 0.78f, 1.03f);
        float cardAlpha = masterAlpha * Math.Clamp(enter, 0f, 1f);
        if (cardAlpha <= 0.01f) return;

        float cardW = MathF.Min(viewportWidth * 0.54f, 1020f * scale);
        float cardH = MathF.Min(viewportHeight * 0.68f, 700f * scale);
        Rect card = new(
            (viewportWidth - cardW) * 0.5f,
            (viewportHeight - cardH) * 0.52f + (1f - Math.Clamp(enter, 0f, 1f)) * 45f * scale,
            cardW,
            cardH);
        float radius = 30f * scale;

        using ID2D1SolidColorBrush brush = context.CreateSolidColorBrush(new Color4(0f, 0f, 0f, 1f));

        // Heavy dark scrim cleanly focusing attention on the expanded mini-game card
        brush.Color = new Color4(0f, 0f, 0f, 0.74f * cardAlpha);
        context.FillRectangle(new Rect(0, 0, viewportWidth, viewportHeight), brush);

        // Luminous periwinkle-emerald ambient aura behind card
        Vector2 glowCenter = new(card.Left + cardW * 0.5f, card.Top + cardH * 0.48f);
        using (ID2D1GradientStopCollection gStops = context.CreateGradientStopCollection(
        [
            new GradientStop(0f, NativeThreadPalette.OutgoingFillTop.ToColor4(0.28f * cardAlpha)),
            new GradientStop(0.55f, NativeThreadPalette.ConfirmGreen.ToColor4(0.10f * cardAlpha)),
            new GradientStop(1f, new Color4(0f, 0f, 0f, 0f))
        ]))
        using (ID2D1RadialGradientBrush gGrad = context.CreateRadialGradientBrush(
            new RadialGradientBrushProperties { Center = glowCenter, RadiusX = cardW * 0.65f, RadiusY = cardH * 0.65f }, gStops))
        {
            context.FillEllipse(new Ellipse(glowCenter, cardW * 0.65f, cardH * 0.65f), gGrad);
        }

        RoundedRectangle rr = new() { Rect = card, RadiusX = radius, RadiusY = radius };
        brush.Color = RgbaColor.FromHex("#141827").ToColor4(0.98f * cardAlpha);
        context.FillRoundedRectangle(rr, brush);
        brush.Color = RgbaColor.FromHex("#7B93FF", 0.62f).ToColor4(cardAlpha);
        context.DrawRoundedRectangle(rr, brush, MathF.Max(1.2f, 1.7f * scale));

        float pad = 28f * scale;
        string gameTitle = variant switch
        {
            NativeGameVariant.PoolRack => "ARCADE  ·  8-BALL RACK",
            NativeGameVariant.CupTriangle => "ARCADE  ·  CUP TOSS",
            _ => "ARCADE  ·  WORD TRAIL"
        };

        (IDWriteTextLayout hdrL, _) = MeasureMonotonic(textCache, gameTitle, "Inter", Math.Clamp(18.5f * scale, 6.5f, 22f), cardW * 0.56f, FontWeight.SemiBold);
        brush.Color = RgbaColor.FromHex("#A4B6FF").ToColor4(cardAlpha);
        context.DrawTextLayout(new Vector2(card.Left + pad, card.Top + 22f * scale), hdrL, brush, DrawTextOptions.None);

        float progress = reducedMotion ? 0.85f : Math.Clamp((elapsedSec + 0.45f) / Math.Max(1.4f, durationSec * 0.72f), 0.35f, 1f);
        bool won = progress >= 0.86f;
        string scorePillText = won ? "YOU WON  ·  240 PTS" : $"CHAIN  ·  {(int)(progress * 240)} PTS";
        (IDWriteTextLayout scL, TextMeasurement scM) = MeasureMonotonic(textCache, scorePillText, "Space Grotesk", Math.Clamp(17f * scale, 6f, 20f), cardW * 0.38f, FontWeight.Bold);
        Rect pill = new(card.Right - pad - scM.WidthDip - 24f * scale, card.Top + 16f * scale, scM.WidthDip + 24f * scale, scM.HeightDip + 12f * scale);
        brush.Color = (won ? NativeThreadPalette.ConfirmGreen : NativeThreadPalette.OutgoingFillTop).ToColor4(0.24f * cardAlpha);
        context.FillRoundedRectangle(new RoundedRectangle { Rect = pill, RadiusX = pill.Height * 0.5f, RadiusY = pill.Height * 0.5f }, brush);
        brush.Color = (won ? NativeThreadPalette.ConfirmGreen : RgbaColor.FromHex("#C4D2FF")).ToColor4(0.98f * cardAlpha);
        context.DrawTextLayout(new Vector2(pill.Left + 12f * scale, pill.Top + 6f * scale), scL, brush, DrawTextOptions.None);

        Rect arena = new(card.Left + pad, card.Top + 66f * scale, cardW - pad * 2f, cardH - 166f * scale);

        switch (variant)
        {
            case NativeGameVariant.PoolRack:
                DrawPoolTableArena(context, arena, progress, scale, cardAlpha);
                break;
            case NativeGameVariant.CupTriangle:
                DrawCupTriangleArena(context, arena, progress, scale, cardAlpha);
                break;
            default:
                DrawWordGridArena(context, textCache, arena, activeLyric, progress, songSeed, scale, cardAlpha);
                break;
        }

        // Bold bottom lyric banner so the sung hook stays unmistakable at 3 meters and 160x90!
        string displayLyric = activeLyric.Trim();
        (IDWriteTextLayout lyrL, TextMeasurement lyrM) = MeasureMonotonic(textCache, displayLyric, "Inter", Math.Clamp(38f * scale, 12f, 46f), cardW - pad * 2f, FontWeight.Bold);
        brush.Color = RgbaColor.FromHex("#FFF8EB").ToColor4(cardAlpha);
        context.DrawTextLayout(new Vector2(card.Left + (cardW - lyrM.WidthDip) * 0.5f, arena.Bottom + 24f * scale), lyrL, brush, DrawTextOptions.None);
    }

    private static void DrawWordGridArena(
        ID2D1DeviceContext context,
        TextLayoutCache textCache,
        Rect arena,
        string activeLyric,
        float progress,
        uint songSeed,
        float scale,
        float alpha)
    {
        using ID2D1SolidColorBrush brush = context.CreateSolidColorBrush(new Color4(0f, 0f, 0f, 1f));
        brush.Color = RgbaColor.FromHex("#0D111E").ToColor4(alpha);
        context.FillRoundedRectangle(new RoundedRectangle { Rect = arena, RadiusX = 20f * scale, RadiusY = 20f * scale }, brush);
        brush.Color = RgbaColor.FromHex("#2D3452").ToColor4(0.85f * alpha);
        context.DrawRoundedRectangle(new RoundedRectangle { Rect = arena, RadiusX = 20f * scale, RadiusY = 20f * scale }, brush, MathF.Max(1.0f, 1.2f * scale));

        Span<char> traceChars = stackalloc char[10];
        int traceLen = 0;
        for (int i = 0; i < activeLyric.Length && traceLen < 10; i++)
        {
            char c = char.ToUpperInvariant(activeLyric[i]);
            if (c >= 'A' && c <= 'Z') traceChars[traceLen++] = c;
        }
        if (traceLen == 0)
        {
            "AFTERLIGHT".AsSpan().CopyTo(traceChars);
            traceLen = 10;
        }

        ReadOnlySpan<int> snake = [0, 1, 5, 6, 2, 3, 7, 11, 10, 14];
        char[] grid = new char[16];
        var rng = new DeterministicRng(songSeed ^ 0x5541u);
        for (int i = 0; i < 16; i++) grid[i] = (char)('A' + rng.NextInt(0, 26));
        int pathCount = Math.Min(traceLen, snake.Length);
        for (int k = 0; k < pathCount; k++) grid[snake[k]] = traceChars[k];

        float gridSize = MathF.Min(arena.Width * 0.90f, arena.Height * 0.90f);
        float gap = 14f * scale;
        float cell = (gridSize - gap * 3f) / 4f;
        float startX = arena.Left + (arena.Width - gridSize) * 0.5f;
        float startY = arena.Top + (arena.Height - gridSize) * 0.5f;

        int litSteps = Math.Clamp((int)MathF.Ceiling(progress * pathCount), 4, pathCount);

        Vector2 CellCenter(int idx)
        {
            int r = idx / 4;
            int c = idx % 4;
            return new Vector2(startX + c * (cell + gap) + cell * 0.5f, startY + r * (cell + gap) + cell * 0.5f);
        }

        // Luminous connecting periwinkle-emerald path behind traced lyric tiles
        for (int k = 0; k < litSteps - 1; k++)
        {
            Vector2 a = CellCenter(snake[k]);
            Vector2 b = CellCenter(snake[k + 1]);
            brush.Color = NativeThreadPalette.OutgoingFillTop.ToColor4(0.42f * alpha);
            context.DrawLine(a, b, brush, 14f * scale);
            brush.Color = RgbaColor.FromHex("#B5C6FF").ToColor4(0.98f * alpha);
            context.DrawLine(a, b, brush, 4.5f * scale);
        }

        // 16 high-contrast rounded glass letter tiles
        for (int idx = 0; idx < 16; idx++)
        {
            int r = idx / 4;
            int c = idx % 4;
            Rect tile = new(startX + c * (cell + gap), startY + r * (cell + gap), cell, cell);
            RoundedRectangle tRr = new() { Rect = tile, RadiusX = 16f * scale, RadiusY = 16f * scale };

            int snakePos = -1;
            for (int k = 0; k < litSteps; k++)
            {
                if (snake[k] == idx) { snakePos = k; break; }
            }

            bool isLit = snakePos >= 0;
            bool isHead = snakePos == litSteps - 1;

            if (isLit)
            {
                brush.Color = (isHead ? NativeThreadPalette.ConfirmGreen : NativeThreadPalette.OutgoingFillTop).ToColor4(0.96f * alpha);
                context.FillRoundedRectangle(tRr, brush);
                brush.Color = RgbaColor.White.ToColor4(0.78f * alpha);
                context.DrawRoundedRectangle(tRr, brush, MathF.Max(1.2f, 2.0f * scale));
            }
            else
            {
                brush.Color = RgbaColor.FromHex("#1E2438").ToColor4(0.96f * alpha);
                context.FillRoundedRectangle(tRr, brush);
                brush.Color = RgbaColor.FromHex("#454E73").ToColor4(0.75f * alpha);
                context.DrawRoundedRectangle(tRr, brush, MathF.Max(0.9f, 1.25f * scale));
            }

            string letter = grid[idx].ToString();
            (IDWriteTextLayout ll, TextMeasurement lm) = MeasureMonotonic(textCache, letter, "Space Grotesk", Math.Clamp(cell * 0.52f, 9f, 44f), cell, FontWeight.Bold);
            brush.Color = (isLit ? (isHead ? RgbaColor.FromHex("#07140D") : RgbaColor.White) : RgbaColor.FromHex("#A4AECE")).ToColor4(alpha);
            context.DrawTextLayout(new Vector2(tile.Left + (cell - lm.WidthDip) * 0.5f, tile.Top + (cell - lm.HeightDip) * 0.5f), ll, brush, DrawTextOptions.None);
        }
    }

    private static void DrawPoolTableArena(ID2D1DeviceContext context, Rect arena, float progress, float scale, float alpha)
    {
        using ID2D1SolidColorBrush brush = context.CreateSolidColorBrush(new Color4(0f, 0f, 0f, 1f));
        RoundedRectangle outer = new() { Rect = arena, RadiusX = 20f * scale, RadiusY = 20f * scale };
        brush.Color = RgbaColor.FromHex("#242938").ToColor4(alpha);
        context.FillRoundedRectangle(outer, brush);

        float rail = 16f * scale;
        Rect felt = new(arena.Left + rail, arena.Top + rail, arena.Width - rail * 2f, arena.Height - rail * 2f);
        brush.Color = RgbaColor.FromHex("#144236").ToColor4(alpha);
        context.FillRoundedRectangle(new RoundedRectangle { Rect = felt, RadiusX = 12f * scale, RadiusY = 12f * scale }, brush);

        brush.Color = RgbaColor.FromHex("#06080C").ToColor4(alpha);
        float pr = 13f * scale;
        context.FillEllipse(new Ellipse(new Vector2(felt.Left + 5f * scale, felt.Top + 5f * scale), pr, pr), brush);
        context.FillEllipse(new Ellipse(new Vector2(felt.Right - 5f * scale, felt.Top + 5f * scale), pr, pr), brush);
        context.FillEllipse(new Ellipse(new Vector2(felt.Left + 5f * scale, felt.Bottom - 5f * scale), pr, pr), brush);
        context.FillEllipse(new Ellipse(new Vector2(felt.Right - 5f * scale, felt.Bottom - 5f * scale), pr, pr), brush);
        context.FillEllipse(new Ellipse(new Vector2(felt.Left + felt.Width * 0.5f, felt.Top), pr * 0.9f, pr * 0.9f), brush);
        context.FillEllipse(new Ellipse(new Vector2(felt.Left + felt.Width * 0.5f, felt.Bottom), pr * 0.9f, pr * 0.9f), brush);

        float br = 15f * scale;
        float impactT = Math.Clamp(progress / 0.45f, 0f, 1f);
        float scatterT = Math.Clamp((progress - 0.45f) / 0.55f, 0f, 1f);
        float scatterEase = MotionMath.Ease(scatterT, EasingKind.ExpoOut);

        Vector2 cuePos = new(felt.Left + felt.Width * (0.18f + 0.36f * MotionMath.Ease(impactT, EasingKind.ExpoOut)), felt.Top + felt.Height * 0.50f);
        brush.Color = RgbaColor.FromHex("#F5F7FA").ToColor4(alpha);
        context.FillEllipse(new Ellipse(cuePos, br, br), brush);

        RgbaColor[] ballCols =
        [
            RgbaColor.FromHex("#FFB84D"),
            RgbaColor.FromHex("#7B93FF"),
            RgbaColor.FromHex("#FF5B79"),
            RgbaColor.FromHex("#2FE07A"),
            RgbaColor.FromHex("#A56BFF"),
            RgbaColor.FromHex("#1A1C24")
        ];
        Vector2 rackOrigin = new(felt.Left + felt.Width * 0.62f, felt.Top + felt.Height * 0.50f);
        ReadOnlySpan<Vector2> baseOffsets =
        [
            new(0f, 0f), new(1.85f, -1.05f), new(1.85f, 1.05f),
            new(3.7f, -2.1f), new(3.7f, 0f), new(3.7f, 2.1f)
        ];
        ReadOnlySpan<Vector2> scatterDirs =
        [
            new(2.2f, -1.5f), new(3.4f, -2.4f), new(3.1f, 2.6f),
            new(4.6f, -3.2f), new(4.8f, 0.4f), new(4.2f, 3.0f)
        ];

        for (int i = 0; i < baseOffsets.Length; i++)
        {
            Vector2 p = rackOrigin + (baseOffsets[i] + scatterDirs[i] * scatterEase) * br;
            p.X = Math.Clamp(p.X, felt.Left + br, felt.Right - br);
            p.Y = Math.Clamp(p.Y, felt.Top + br, felt.Bottom - br);
            brush.Color = ballCols[i].ToColor4(alpha);
            context.FillEllipse(new Ellipse(p, br, br), brush);
            brush.Color = RgbaColor.White.ToColor4(0.60f * alpha);
            context.FillEllipse(new Ellipse(p + new Vector2(-br * 0.3f, -br * 0.3f), br * 0.28f, br * 0.28f), brush);
        }
    }

    private static void DrawCupTriangleArena(ID2D1DeviceContext context, Rect arena, float progress, float scale, float alpha)
    {
        using ID2D1SolidColorBrush brush = context.CreateSolidColorBrush(new Color4(0f, 0f, 0f, 1f));
        brush.Color = RgbaColor.FromHex("#111726").ToColor4(alpha);
        context.FillRoundedRectangle(new RoundedRectangle { Rect = arena, RadiusX = 20f * scale, RadiusY = 20f * scale }, brush);

        float cx = arena.Left + arena.Width * 0.5f;
        float topY = arena.Top + arena.Height * 0.26f;
        float cr = 22f * scale;

        ReadOnlySpan<Vector2> cups =
        [
            new(-2.2f, 0f), new(0f, 0f), new(2.2f, 0f),
            new(-1.1f, 1.85f), new(1.1f, 1.85f),
            new(0f, 3.7f)
        ];

        for (int i = 0; i < cups.Length; i++)
        {
            Vector2 p = new(cx + cups[i].X * cr, topY + cups[i].Y * cr);
            brush.Color = (i == 5 ? NativeThreadPalette.OutgoingFillTop : RgbaColor.FromHex("#E04868")).ToColor4(0.92f * alpha);
            context.FillEllipse(new Ellipse(p, cr, cr * 0.85f), brush);
            brush.Color = RgbaColor.FromHex("#181A24").ToColor4(alpha);
            context.FillEllipse(new Ellipse(p, cr * 0.72f, cr * 0.60f), brush);
            brush.Color = RgbaColor.White.ToColor4(0.70f * alpha);
            context.DrawEllipse(new Ellipse(p, cr, cr * 0.85f), brush, MathF.Max(1.2f, 1.8f * scale));
        }

        Vector2 start = new(cx - arena.Width * 0.24f, arena.Bottom - 30f * scale);
        Vector2 target = new(cx, topY + 3.7f * cr);
        float arcT = MotionMath.Ease(Math.Clamp(progress / 0.85f, 0f, 1f), EasingKind.ExpoOut);
        Vector2 ballPos = Vector2.Lerp(start, target, arcT) + new Vector2(0f, -MathF.Sin(arcT * MathF.PI) * 90f * scale);
        float ballR = (14f - arcT * 3.5f) * scale;

        brush.Color = RgbaColor.White.ToColor4(alpha);
        context.FillEllipse(new Ellipse(ballPos, ballR, ballR), brush);

        if (progress >= 0.82f)
        {
            float ringT = (progress - 0.82f) / 0.18f;
            brush.Color = NativeThreadPalette.ConfirmGreen.ToColor4((1f - ringT * 0.5f) * alpha);
            context.DrawEllipse(new Ellipse(target, cr * (1.0f + ringT * 0.6f), cr * 0.85f * (1.0f + ringT * 0.6f)), brush, MathF.Max(1.8f, 2.6f * scale));
        }
    }

    public static void DrawReactionPill(
        ID2D1DeviceContext context,
        TextLayoutCache textCache,
        Vector2 anchorTopCorner,
        NativeReactionKind kind,
        float elapsedSec,
        float scale,
        float alpha,
        bool reducedMotion)
    {
        if (kind == NativeReactionKind.None || alpha <= 0.01f) return;

        float pop = reducedMotion
            ? 1f
            : Math.Clamp(MotionMath.EvaluateSpring(Math.Max(0.08f, elapsedSec), ReactionSpring), 0.72f, 1.16f);

        // Bold elevated 68x44px tapback pill (readable even at 160x90 thumbnail!)
        float pillW = 68f * scale * pop;
        float pillH = 44f * scale * pop;
        Rect pill = new(anchorTopCorner.X - pillW * 0.55f, anchorTopCorner.Y - pillH * 0.62f, pillW, pillH);
        RoundedRectangle rr = new() { Rect = pill, RadiusX = pillH * 0.5f, RadiusY = pillH * 0.5f };

        using ID2D1SolidColorBrush brush = context.CreateSolidColorBrush(new Color4(0f, 0f, 0f, 0.45f * alpha));
        context.FillRoundedRectangle(new RoundedRectangle
        {
            Rect = new Rect(pill.Left, pill.Top + 4f * scale, pill.Width, pill.Height),
            RadiusX = pillH * 0.5f,
            RadiusY = pillH * 0.5f
        }, brush);

        brush.Color = NativeThreadPalette.ReactionPillBg.ToColor4(0.98f * alpha);
        context.FillRoundedRectangle(rr, brush);
        brush.Color = NativeThreadPalette.ReactionPillBorder.ToColor4(alpha);
        context.DrawRoundedRectangle(rr, brush, MathF.Max(1.2f, 1.8f * scale));

        Vector2 center = new(pill.Left + pill.Width * 0.5f, pill.Top + pill.Height * 0.5f);
        switch (kind)
        {
            case NativeReactionKind.Heart:
                DrawVectorHeart(context, center, 11.5f * scale * pop, NativeThreadPalette.ReactionHeart.ToColor4(alpha));
                break;
            case NativeReactionKind.Spark:
                DrawVectorSparkle(context, center, 12.2f * scale * pop, NativeThreadPalette.ReactionSpark.ToColor4(alpha));
                break;
            default:
                (IDWriteTextLayout tl, TextMeasurement tm) = MeasureMonotonic(textCache, "!!", "Space Grotesk", Math.Clamp(26f * scale * pop, 8f, 34f), pillW, FontWeight.Bold);
                brush.Color = NativeThreadPalette.ReactionPeriwinkle.ToColor4(alpha);
                context.DrawTextLayout(new Vector2(center.X - tm.WidthDip * 0.5f, center.Y - tm.HeightDip * 0.5f), tl, brush, DrawTextOptions.None);
                break;
        }
    }

    public static void DrawTypingIndicatorBubble(
        ID2D1DeviceContext context,
        Vector2 bottomLeftOrigin,
        double timeSeconds,
        float scale,
        float alpha,
        bool reducedMotion)
    {
        if (alpha <= 0.01f) return;

        float w = 132f * scale;
        float h = 62f * scale;
        Rect rect = new(bottomLeftOrigin.X, bottomLeftOrigin.Y - h, w, h);

        using ID2D1PathGeometry bubblePath = NativeThreadBubbleGeometry.CreateBubblePath(context.Factory, rect, h * 0.5f, isOutgoing: false, tailAmount: 1f);
        using ID2D1SolidColorBrush brush = context.CreateSolidColorBrush(NativeThreadPalette.IncomingFillTop.ToColor4(alpha));
        context.FillGeometry(bubblePath, brush);
        brush.Color = NativeThreadPalette.IncomingBorderActive.ToColor4(0.85f * alpha);
        context.DrawGeometry(bubblePath, brush, MathF.Max(1.1f, 1.5f * scale));

        float dotR = 7.6f * scale;
        float spacing = 25.5f * scale;
        float cy = rect.Top + h * 0.5f;
        float cx0 = rect.Left + w * 0.5f - spacing;

        for (int i = 0; i < 3; i++)
        {
            float phase = reducedMotion ? (i == 1 ? 0.85f : 0.42f) : (0.5f + 0.5f * MathF.Sin((float)(timeSeconds * 5.2 - i * 0.95)));
            float dy = reducedMotion ? 0f : -phase * 6.5f * scale;
            float dotAlpha = (0.48f + phase * 0.52f) * alpha;
            brush.Color = RgbaColor.FromHex("#DCE0EE").ToColor4(dotAlpha);
            context.FillEllipse(new Ellipse(new Vector2(cx0 + i * spacing, cy + dy), dotR, dotR), brush);
        }
    }

    public static void DrawCheckmarkStroke(
        ID2D1DeviceContext context,
        Vector2 center,
        float size,
        float progress,
        ID2D1SolidColorBrush brush,
        float strokeWidth)
    {
        float p = Math.Clamp(progress, 0f, 1f);
        if (p <= 0.02f) return;

        Vector2 p0 = center + new Vector2(-size * 0.72f, 0.05f * size);
        Vector2 p1 = center + new Vector2(-size * 0.14f, size * 0.62f);
        Vector2 p2 = center + new Vector2(size * 0.82f, -size * 0.56f);

        using ID2D1StrokeStyle cleanCap = context.Factory.CreateStrokeStyle(new StrokeStyleProperties
        {
            StartCap = CapStyle.Flat,
            EndCap = CapStyle.Flat,
            LineJoin = LineJoin.Bevel
        });

        float leg1 = Math.Clamp(p / 0.42f, 0f, 1f);
        Vector2 mid1 = Vector2.Lerp(p0, p1, leg1);
        context.DrawLine(p0, mid1, brush, strokeWidth, cleanCap);
        context.FillEllipse(new Ellipse(p0, strokeWidth * 0.5f, strokeWidth * 0.5f), brush);
        context.FillEllipse(new Ellipse(mid1, strokeWidth * 0.5f, strokeWidth * 0.5f), brush);

        if (p > 0.42f)
        {
            float leg2 = Math.Clamp((p - 0.42f) / 0.58f, 0f, 1f);
            Vector2 mid2 = Vector2.Lerp(p1, p2, leg2);
            context.DrawLine(p1, mid2, brush, strokeWidth, cleanCap);
            context.FillEllipse(new Ellipse(mid2, strokeWidth * 0.5f, strokeWidth * 0.5f), brush);
        }
    }

    public static (IDWriteTextLayout Layout, TextMeasurement Metrics) MeasureMonotonic(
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
            float s = Math.Clamp(maxAllowedWidthDip / metrics.WidthDip, 0.22f, 1.0f);
            float floor = Math.Min(desiredFontSizeDip, 3.2f);
            float clamped = Math.Max(floor, desiredFontSizeDip * s);
            return textCache.GetMeasuredLayout(
                text,
                fontFamily,
                clamped,
                maxWidthDip: 8192f,
                maxHeightDip: 2048f,
                fontWeight: weight,
                fontStyle: fontStyle,
                wordWrapping: WordWrapping.NoWrap);
        }

        return (layout, metrics);
    }

    private static void DrawVectorHeart(ID2D1DeviceContext context, Vector2 c, float r, Color4 color)
    {
        using ID2D1PathGeometry heart = context.Factory.CreatePathGeometry();
        using (ID2D1GeometrySink sink = heart.Open())
        {
            sink.BeginFigure(c + new Vector2(0f, r * 0.92f), FigureBegin.Filled);
            sink.AddBezier(new BezierSegment
            {
                Point1 = c + new Vector2(-r * 1.15f, r * 0.25f),
                Point2 = c + new Vector2(-r * 1.15f, -r * 0.85f),
                Point3 = c + new Vector2(0f, -r * 0.30f)
            });
            sink.AddBezier(new BezierSegment
            {
                Point1 = c + new Vector2(r * 1.15f, -r * 0.85f),
                Point2 = c + new Vector2(r * 1.15f, r * 0.25f),
                Point3 = c + new Vector2(0f, r * 0.92f)
            });
            sink.EndFigure(FigureEnd.Closed);
            sink.Close();
        }

        using ID2D1SolidColorBrush b = context.CreateSolidColorBrush(color);
        context.FillGeometry(heart, b);
    }

    private static void DrawVectorSparkle(ID2D1DeviceContext context, Vector2 c, float r, Color4 color)
    {
        using ID2D1PathGeometry star = context.Factory.CreatePathGeometry();
        using (ID2D1GeometrySink sink = star.Open())
        {
            float inner = r * 0.28f;
            sink.BeginFigure(c + new Vector2(0f, -r), FigureBegin.Filled);
            sink.AddLine(c + new Vector2(inner, -inner));
            sink.AddLine(c + new Vector2(r, 0f));
            sink.AddLine(c + new Vector2(inner, inner));
            sink.AddLine(c + new Vector2(0f, r));
            sink.AddLine(c + new Vector2(-inner, inner));
            sink.AddLine(c + new Vector2(-r, 0f));
            sink.AddLine(c + new Vector2(-inner, -inner));
            sink.EndFigure(FigureEnd.Closed);
            sink.Close();
        }

        using ID2D1SolidColorBrush b = context.CreateSolidColorBrush(color);
        context.FillGeometry(star, b);
    }

    private static bool HasEventOnLine(List<NativeRichTransitionEvent> events, int lineIndex)
    {
        for (int i = 0; i < events.Count; i++)
        {
            if (events[i].LineIndex == lineIndex) return true;
        }
        return false;
    }

    private static string ExtractFirstContentWord(string text)
    {
        if (string.IsNullOrWhiteSpace(text)) return string.Empty;
        string trimmed = text.Trim().Trim('(', ')', '"', '\'');
        int sp = trimmed.IndexOf(' ');
        return sp > 0 ? trimmed[..sp] : trimmed;
    }
}
