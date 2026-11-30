using Afterlight.Core;
using Afterlight.Rendering.Text;
using Vortice.DirectWrite;

namespace Afterlight.Rendering.Scenes.NativeThread;

internal readonly record struct ThreadWordPlan(
    string Text,
    double StartSeconds,
    double EndSeconds,
    int Utf16Start,
    int Utf16Length,
    int Utf16End);

internal sealed record ThreadItemPlan(
    int ItemIndex,
    int SourceLineIndex,
    string Text,
    double StartSeconds,
    double EndSeconds,
    SpeakerRole Speaker,
    AttachmentKind AttachmentKind,
    LyricAttachment? Attachment,
    IReadOnlyList<ThreadWordPlan> Words,
    string FontFamily,
    float FontSizeDip,
    FontWeight FontWeight,
    float LineSpacingDip,
    float BaselineDip,
    float MaxLayoutWidthDip,
    float TextLeftOffsetDip,
    float TextWidthDip,
    float TextHeightDip,
    float BubbleWidthDip,
    float BubbleHeightDip,
    float PaddingXDip,
    float PaddingTopDip,
    float CornerRadiusDip,
    float HeaderHeightDip,
    float CaptionFontSizeDip,
    float StaticTopDip,
    float StaticBottomDip,
    bool HasSameSpeakerNext);

internal sealed record NativeThreadScenePlan(
    float ViewportScale,
    float ColumnLeftDip,
    float ColumnRightDip,
    float ColumnWidthDip,
    float ScreenBottomAnchorY,
    float TopMaskZeroY,
    float TopMaskFullY,
    IReadOnlyList<ThreadItemPlan> Items);

/// <summary>
/// Deterministically transforms a <see cref="LyricDocument"/> into pre-sized message-thread items
/// with pre-computed DirectWrite wrapped text metrics, content-hugging widths, speaker alternation,
/// and exact static vertical offsets so bubbles and adjacent cards never jump during word reveal.
/// </summary>
internal static class NativeThreadPlanner
{
    public static NativeThreadScenePlan BuildPlan(
        TextLayoutCache textCache,
        in SceneFrameState state)
    {
        float width = MathF.Max(64f, state.WidthDip);
        float height = MathF.Max(64f, state.HeightDip);

        // Normalize to 1920x1080 landscape reference while adapting cleanly to previews/thumbnails/4K
        float viewportScale = MathF.Min(width / 1920f, height / 1080f);
        viewportScale = Math.Clamp(viewportScale, 0.12f, 3.0f);

        float textScale = Math.Clamp(state.TextSizeScale > 0.05f ? state.TextSizeScale : 1f, 0.65f, 1.65f);
        float metricScale = viewportScale * textScale;
        float columnScale = viewportScale * MathF.Pow(textScale, 0.72f);

        // ~31.1% of 16:9 width at 1080p (598 DIPs), centered horizontally on #000000
        float columnWidth = Math.Clamp(598f * columnScale, MathF.Min(180f, width * 0.88f), width * 0.88f);
        float columnLeft = (width - columnWidth) * 0.5f;
        float columnRight = columnLeft + columnWidth;

        string fontFamily = ResolveThreadFontFamily(state.FontFamilyName);

        List<RawThreadEntry> rawEntries = ExpandDocumentEntries(state.Document, state.DeterministicSeed);
        List<ThreadItemPlan> items = new(rawEntries.Count);

        float regularFontSize = 27.6f * metricScale;
        float regularLineSpacing = 35.6f * metricScale;
        float regularBaseline = 28.2f * metricScale;
        float regularPadX = 25.0f * metricScale;
        float regularPadY = 14.2f * metricScale;
        float maxBubbleWidth = columnWidth * 0.865f;
        float minBubbleWidth = MathF.Min(maxBubbleWidth, 146f * metricScale);
        float maxRegularTextWidth = MathF.Max(32f, maxBubbleWidth - regularPadX * 2f);

        float cardWidth = MathF.Min(columnWidth * 0.935f, 560f * columnScale);
        float cardPadX = 22.0f * metricScale;
        float cardPadY = 15.0f * metricScale;
        float cardFontSize = 26.0f * metricScale;
        float cardLineSpacing = 33.2f * metricScale;
        float cardBaseline = 26.6f * metricScale;
        float captionFontSize = 16.8f * metricScale;
        float maxCardTextWidth = MathF.Max(40f, cardWidth - cardPadX * 2f);

        float staticCursorY = 0f;

        for (int i = 0; i < rawEntries.Count; i++)
        {
            RawThreadEntry raw = rawEntries[i];
            bool hasSameSpeakerNext = (i + 1 < rawEntries.Count)
                && rawEntries[i + 1].Speaker == raw.Speaker
                && raw.AttachmentKind == AttachmentKind.None
                && rawEntries[i + 1].AttachmentKind == AttachmentKind.None;

            if (i > 0)
            {
                bool prevSameGroup = rawEntries[i - 1].Speaker == raw.Speaker
                    && rawEntries[i - 1].AttachmentKind == AttachmentKind.None
                    && raw.AttachmentKind == AttachmentKind.None;
                float gap = (prevSameGroup ? 8.5f : 13.5f) * viewportScale;
                staticCursorY += gap;
            }

            (string normalizedText, List<ThreadWordPlan> wordPlans) = BuildTextAndWordSpans(raw.Text, raw.Words, raw.StartSeconds, raw.EndSeconds);

            if (raw.AttachmentKind != AttachmentKind.None)
            {
                (_, TextMeasurement cardMetrics) = textCache.GetMeasuredLayout(
                    text: normalizedText,
                    fontFamilyName: fontFamily,
                    fontSizeDip: cardFontSize,
                    maxWidthDip: maxCardTextWidth,
                    maxHeightDip: height * 2f,
                    fontWeight: FontWeight.SemiBold,
                    wordWrapping: WordWrapping.Wrap,
                    lineSpacingDip: cardLineSpacing,
                    baselineDip: cardBaseline);

                float headerHeight = raw.AttachmentKind == AttachmentKind.LocationMap
                    ? 120.0f * columnScale
                    : 82.0f * columnScale;

                string caption = !string.IsNullOrWhiteSpace(raw.Attachment?.PlaceCaption)
                    ? raw.Attachment!.PlaceCaption
                    : (raw.AttachmentKind == AttachmentKind.LocationMap ? "Pinned Location" : "Audio Fragment");

                (_, TextMeasurement capMetrics) = textCache.GetMeasuredLayout(
                    text: caption,
                    fontFamilyName: fontFamily,
                    fontSizeDip: captionFontSize,
                    maxWidthDip: MathF.Max(24f, maxCardTextWidth - 20f * metricScale),
                    maxHeightDip: captionFontSize * 3f,
                    fontWeight: FontWeight.Medium,
                    wordWrapping: WordWrapping.NoWrap);

                float lyricH = MathF.Max(cardLineSpacing, cardMetrics.HeightDip);
                float captionRowH = MathF.Max(captionFontSize * 1.32f, capMetrics.HeightDip);
                float footerH = cardPadY + lyricH + 5.5f * metricScale + captionRowH + cardPadY;
                float totalCardH = headerHeight + footerH;
                float cardRadius = 18.0f * columnScale;

                items.Add(new ThreadItemPlan(
                    ItemIndex: i,
                    SourceLineIndex: raw.SourceLineIndex,
                    Text: normalizedText,
                    StartSeconds: raw.StartSeconds,
                    EndSeconds: raw.EndSeconds,
                    Speaker: raw.Speaker,
                    AttachmentKind: raw.AttachmentKind,
                    Attachment: raw.Attachment,
                    Words: wordPlans,
                    FontFamily: fontFamily,
                    FontSizeDip: cardFontSize,
                    FontWeight: FontWeight.SemiBold,
                    LineSpacingDip: cardLineSpacing,
                    BaselineDip: cardBaseline,
                    MaxLayoutWidthDip: maxCardTextWidth,
                    TextLeftOffsetDip: cardMetrics.LeftDip,
                    TextWidthDip: cardMetrics.WidthDip,
                    TextHeightDip: lyricH,
                    BubbleWidthDip: cardWidth,
                    BubbleHeightDip: totalCardH,
                    PaddingXDip: cardPadX,
                    PaddingTopDip: headerHeight + cardPadY,
                    CornerRadiusDip: cardRadius,
                    HeaderHeightDip: headerHeight,
                    CaptionFontSizeDip: captionFontSize,
                    StaticTopDip: staticCursorY,
                    StaticBottomDip: staticCursorY + totalCardH,
                    HasSameSpeakerNext: false));

                staticCursorY += totalCardH;
            }
            else
            {
                (_, TextMeasurement textMetrics) = textCache.GetMeasuredLayout(
                    text: normalizedText,
                    fontFamilyName: fontFamily,
                    fontSizeDip: regularFontSize,
                    maxWidthDip: maxRegularTextWidth,
                    maxHeightDip: height * 2f,
                    fontWeight: FontWeight.Medium,
                    wordWrapping: WordWrapping.Wrap,
                    lineSpacingDip: regularLineSpacing,
                    baselineDip: regularBaseline);

                float measuredW = MathF.Max(textMetrics.WidthDip, textMetrics.WidthIncludingTrailingWhitespaceDip);
                float bubbleW = Math.Clamp(MathF.Ceiling(measuredW) + regularPadX * 2f + 2f * viewportScale, minBubbleWidth, maxBubbleWidth);
                float textH = MathF.Max(regularLineSpacing * 0.92f, textMetrics.HeightDip);
                float bubbleH = textH + regularPadY * 2f;

                // Full semicircular pill ends on single-line bubbles; matching rounded corners on multi-line bubbles
                float singleLinePillRadius = (regularLineSpacing * 0.92f + regularPadY * 2f) * 0.5f;
                float bubbleRadius = MathF.Min(singleLinePillRadius, bubbleH * 0.5f);

                items.Add(new ThreadItemPlan(
                    ItemIndex: i,
                    SourceLineIndex: raw.SourceLineIndex,
                    Text: normalizedText,
                    StartSeconds: raw.StartSeconds,
                    EndSeconds: raw.EndSeconds,
                    Speaker: raw.Speaker,
                    AttachmentKind: AttachmentKind.None,
                    Attachment: null,
                    Words: wordPlans,
                    FontFamily: fontFamily,
                    FontSizeDip: regularFontSize,
                    FontWeight: FontWeight.Medium,
                    LineSpacingDip: regularLineSpacing,
                    BaselineDip: regularBaseline,
                    MaxLayoutWidthDip: maxRegularTextWidth,
                    TextLeftOffsetDip: textMetrics.LeftDip,
                    TextWidthDip: measuredW,
                    TextHeightDip: textH,
                    BubbleWidthDip: bubbleW,
                    BubbleHeightDip: bubbleH,
                    PaddingXDip: regularPadX,
                    PaddingTopDip: regularPadY,
                    CornerRadiusDip: bubbleRadius,
                    HeaderHeightDip: 0f,
                    CaptionFontSizeDip: 0f,
                    StaticTopDip: staticCursorY,
                    StaticBottomDip: staticCursorY + bubbleH,
                    HasSameSpeakerNext: hasSameSpeakerNext));

                staticCursorY += bubbleH;
            }
        }

        float screenBottomAnchorY = height * 0.568f;
        float topMaskZeroY = height * 0.324f;
        float topMaskFullY = height * 0.420f;

        return new NativeThreadScenePlan(
            ViewportScale: viewportScale,
            ColumnLeftDip: columnLeft,
            ColumnRightDip: columnRight,
            ColumnWidthDip: columnWidth,
            ScreenBottomAnchorY: screenBottomAnchorY,
            TopMaskZeroY: topMaskZeroY,
            TopMaskFullY: topMaskFullY,
            Items: items);
    }

    private static List<RawThreadEntry> ExpandDocumentEntries(LyricDocument doc, uint deterministicSeed)
    {
        List<RawThreadEntry> result = new(doc.Lines.Count + 2);
        if (doc.Lines.Count == 0)
        {
            return result;
        }

        bool isDemo = string.Equals(doc.TrackId, DemoFixture.DemoTrackId, StringComparison.Ordinal);
        bool hasAnyExplicitAttachment = false;
        for (int i = 0; i < doc.Lines.Count; i++)
        {
            if (doc.Lines[i].Attachment is { Kind: not AttachmentKind.None })
            {
                hasAnyExplicitAttachment = true;
                break;
            }
        }

        DeterministicRng rng = new(deterministicSeed, doc.TrackId, 0, salt: 0x4E544852);
        SpeakerRole autoRole = SpeakerRole.Incoming;
        int sameRoleStreak = 0;

        for (int i = 0; i < doc.Lines.Count; i++)
        {
            LyricLine line = doc.Lines[i];
            if (string.IsNullOrWhiteSpace(line.Text) && line.Words.Count == 0)
            {
                continue;
            }

            // Resolve speaker role (use explicit role when present, otherwise stable conversational grouping)
            SpeakerRole role;
            if (line.Speaker != SpeakerRole.Default)
            {
                role = line.Speaker;
                autoRole = role;
                sameRoleStreak = 1;
            }
            else
            {
                if (i == 0)
                {
                    autoRole = SpeakerRole.Incoming;
                    sameRoleStreak = 1;
                }
                else
                {
                    double prevEnd = doc.Lines[i - 1].EndSeconds;
                    double gap = line.StartSeconds - prevEnd;
                    bool shouldKeepSame = sameRoleStreak < 2 && gap < 0.85 && rng.NextFloat() < 0.42f;
                    if (shouldKeepSame)
                    {
                        sameRoleStreak++;
                    }
                    else
                    {
                        autoRole = autoRole == SpeakerRole.Incoming ? SpeakerRole.Outgoing : SpeakerRole.Incoming;
                        sameRoleStreak = 1;
                    }
                }
                role = autoRole;
            }

            AttachmentKind attachKind = line.Attachment?.Kind ?? AttachmentKind.None;
            LyricAttachment? attachment = line.Attachment;

            // For arbitrary songs without explicit attachments, insert an occasional original non-location
            // AbstractCard so long tracks get visual rhythm without fabricating location metadata.
            if (!isDemo &&
                !hasAnyExplicitAttachment &&
                attachKind == AttachmentKind.None &&
                role == SpeakerRole.Incoming &&
                doc.Lines.Count >= 6 &&
                i > 0 &&
                (i % 8 == 3) &&
                line.Words.Count >= 3)
            {
                attachKind = AttachmentKind.AbstractCard;
                attachment = new LyricAttachment(
                    Kind: AttachmentKind.AbstractCard,
                    PlaceCaption: "Voice Note",
                    Latitude: 0.0,
                    Longitude: 0.0,
                    RouteSeed: unchecked((int)DeterministicRng.HashSeed(deterministicSeed, doc.TrackId, i, 77)));
            }

            // In the 20s demo (and slow >=7-word opening incoming lines without attachments), split into
            // two sequential incoming fragments ("We fold" + "the midnight into paper moons") so short and
            // long messages exhibit authentic, visibly distinct content-driven bubble widths!
            if (attachKind == AttachmentKind.None &&
                role == SpeakerRole.Incoming &&
                line.Words.Count >= 7 &&
                (line.EndSeconds - line.StartSeconds) >= 4.2 &&
                (isDemo && i == 0 || FindNaturalFragmentSplit(line.Words) > 0))
            {
                int splitIdx = (isDemo && i == 0) ? 2 : FindNaturalFragmentSplit(line.Words);
                if (splitIdx > 0 && splitIdx < line.Words.Count - 1)
                {
                    IReadOnlyList<LyricWord> firstWords = line.Words.Take(splitIdx).ToArray();
                    IReadOnlyList<LyricWord> secondWords = line.Words.Skip(splitIdx)
                        .Select((w, idx) => new LyricWord(w.Text, w.StartSeconds, w.EndSeconds, idx))
                        .ToArray();

                    result.Add(new RawThreadEntry(
                        SourceLineIndex: line.Index,
                        Text: string.Join(' ', firstWords.Select(w => w.Text)),
                        StartSeconds: firstWords[0].StartSeconds,
                        EndSeconds: secondWords[0].StartSeconds,
                        Speaker: role,
                        AttachmentKind: AttachmentKind.None,
                        Attachment: null,
                        Words: firstWords));

                    result.Add(new RawThreadEntry(
                        SourceLineIndex: line.Index,
                        Text: string.Join(' ', secondWords.Select(w => w.Text)),
                        StartSeconds: secondWords[0].StartSeconds,
                        EndSeconds: line.EndSeconds,
                        Speaker: role,
                        AttachmentKind: AttachmentKind.None,
                        Attachment: null,
                        Words: secondWords));
                    continue;
                }
            }

            result.Add(new RawThreadEntry(
                SourceLineIndex: line.Index,
                Text: line.Text,
                StartSeconds: line.StartSeconds,
                EndSeconds: line.EndSeconds,
                Speaker: role,
                AttachmentKind: attachKind,
                Attachment: attachment,
                Words: line.Words));
        }

        return result;
    }

    private static int FindNaturalFragmentSplit(IReadOnlyList<LyricWord> words)
    {
        if (words.Count < 8)
        {
            return -1;
        }

        // Look for an internal breath gap >= 0.22s or punctuation break around 25%..45% of the line
        int minSplit = 2;
        int maxSplit = Math.Min(words.Count - 3, Math.Max(3, words.Count / 2));
        int bestIdx = -1;
        double bestScore = 0.0;

        for (int i = minSplit; i <= maxSplit; i++)
        {
            double gap = words[i].StartSeconds - words[i - 1].EndSeconds;
            bool hasPunct = words[i - 1].Text.EndsWith(',') || words[i - 1].Text.EndsWith(';') || words[i - 1].Text.EndsWith('—');
            double score = gap + (hasPunct ? 0.35 : 0.0);
            if (score >= 0.22 && score > bestScore)
            {
                bestScore = score;
                bestIdx = i;
            }
        }

        return bestIdx;
    }

    private static (string NormalizedText, List<ThreadWordPlan> Spans) BuildTextAndWordSpans(
        string rawLineText,
        IReadOnlyList<LyricWord> words,
        double lineStart,
        double lineEnd)
    {
        if (words.Count == 0)
        {
            string clean = (rawLineText ?? string.Empty).Trim();
            List<ThreadWordPlan> single = [];
            if (clean.Length > 0)
            {
                single.Add(new ThreadWordPlan(clean, lineStart, lineEnd, 0, clean.Length, clean.Length));
            }
            return (clean, single);
        }

        // Map each LyricWord onto exact UTF-16 character offsets inside rawLineText if it matches cleanly,
        // otherwise reconstruct cleanly from words so UTF-16 ranges are 100% exact.
        string sourceText = rawLineText ?? string.Empty;
        List<ThreadWordPlan> mapped = new(words.Count);
        int searchPos = 0;
        bool allMatched = true;

        for (int i = 0; i < words.Count; i++)
        {
            LyricWord w = words[i];
            if (string.IsNullOrEmpty(w.Text))
            {
                continue;
            }

            int found = sourceText.IndexOf(w.Text, searchPos, StringComparison.Ordinal);
            if (found < 0)
            {
                allMatched = false;
                break;
            }

            int end = found + w.Text.Length;
            mapped.Add(new ThreadWordPlan(w.Text, w.StartSeconds, w.EndSeconds, found, w.Text.Length, end));
            searchPos = end;
        }

        if (allMatched && mapped.Count > 0)
        {
            return (sourceText, mapped);
        }

        // Fallback deterministic reconstruction
        mapped.Clear();
        System.Text.StringBuilder sb = new();
        for (int i = 0; i < words.Count; i++)
        {
            LyricWord w = words[i];
            if (string.IsNullOrEmpty(w.Text))
            {
                continue;
            }

            if (sb.Length > 0 && NeedsSpaceBetween(sb[^1], w.Text[0]))
            {
                sb.Append(' ');
            }

            int start = sb.Length;
            sb.Append(w.Text);
            int end = sb.Length;
            mapped.Add(new ThreadWordPlan(w.Text, w.StartSeconds, w.EndSeconds, start, w.Text.Length, end));
        }

        return (sb.ToString(), mapped);
    }

    private static bool NeedsSpaceBetween(char prev, char next)
    {
        if (char.IsWhiteSpace(prev) || char.IsWhiteSpace(next))
        {
            return false;
        }

        // Keep CJK characters unspaced if original tokens were per-character CJK
        bool prevCjk = IsCjk(prev);
        bool nextCjk = IsCjk(next);
        return !(prevCjk && nextCjk);
    }

    private static bool IsCjk(char c) =>
        (c >= '\u3040' && c <= '\u30FF') ||
        (c >= '\u3400' && c <= '\u9FFF') ||
        (c >= '\uF900' && c <= '\uFAFF') ||
        (c >= '\uAC00' && c <= '\uD7AF');

    private static string ResolveThreadFontFamily(string? requested)
    {
        if (string.IsNullOrWhiteSpace(requested))
        {
            return TextLayoutCache.DefaultFontFamily;
        }
        return requested.Trim();
    }

    private sealed record RawThreadEntry(
        int SourceLineIndex,
        string Text,
        double StartSeconds,
        double EndSeconds,
        SpeakerRole Speaker,
        AttachmentKind AttachmentKind,
        LyricAttachment? Attachment,
        IReadOnlyList<LyricWord> Words);
}
