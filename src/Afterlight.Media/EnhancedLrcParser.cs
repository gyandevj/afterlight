using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using Afterlight.Core;

namespace Afterlight.Media;

public sealed record LyricDiagnostic(
    int LineNumber,
    int ColumnNumber,
    string Message,
    bool IsError,
    string? SourcePath = null)
{
    public override string ToString() =>
        string.IsNullOrWhiteSpace(SourcePath)
            ? $"Line {LineNumber}, Col {ColumnNumber}: {Message}"
            : $"{SourcePath}({LineNumber},{ColumnNumber}): {Message}";
}

public sealed record LyricParseResult(
    LyricDocument? Document,
    IReadOnlyList<LyricDiagnostic> Diagnostics)
{
    public bool IsSuccess => Document is not null && !Diagnostics.Any(static d => d.IsError);
}

/// <summary>
/// Parses Enhanced LRC (with inline <c>&lt;mm:ss.xx&gt;</c> word timestamps), ordinary line-synced LRC
/// (<c>[mm:ss.xx]</c>, multi-timestamp chorus lines, <c>[offset:]</c>, duet <c>v1:</c>/<c>v2:</c>,
/// UTF-8/UTF-16 BOMs, RTL Arabic/Hebrew, CJK, and emoji), and plain untimed lyric text into <see cref="LyricDocument"/>.
/// </summary>
public static partial class EnhancedLrcParser
{
    [GeneratedRegex(@"^\[(?<key>[A-Za-z]+)\s*:\s*(?<val>.*?)\]\s*$", RegexOptions.CultureInvariant)]
    private static partial Regex MetadataTagRegex();

    [GeneratedRegex(@"\[(?<h>\d{1,2}:)?(?<m>\d{1,3}):(?<s>\d{1,2})(?:[.:](?<f>\d{1,3}))?\]", RegexOptions.CultureInvariant)]
    private static partial Regex LineTimestampRegex();

    [GeneratedRegex(@"<(?<h>\d{1,2}:)?(?<m>\d{1,3}):(?<s>\d{1,2})(?:[.:](?<f>\d{1,3}))?>", RegexOptions.CultureInvariant)]
    private static partial Regex InlineWordTimestampRegex();

    public static LyricParseResult ParseFile(
        string filePath,
        string trackId,
        string fallbackTitle = "",
        string fallbackArtist = "",
        string fallbackAlbum = "",
        double fallbackDurationSeconds = 0.0)
    {
        if (string.IsNullOrWhiteSpace(filePath) || !File.Exists(filePath))
        {
            return new LyricParseResult(
                null,
                [new LyricDiagnostic(1, 1, $"Lyric file not found: '{filePath}'.", IsError: true, SourcePath: filePath)]);
        }

        byte[] rawBytes;
        try
        {
            rawBytes = File.ReadAllBytes(filePath);
        }
        catch (Exception ex)
        {
            return new LyricParseResult(
                null,
                [new LyricDiagnostic(1, 1, $"Failed to read lyric file: {ex.Message}", IsError: true, SourcePath: filePath)]);
        }

        string text = DecodeBytesWithBomDetection(rawBytes);
        return Parse(
            text,
            trackId,
            fallbackTitle: string.IsNullOrWhiteSpace(fallbackTitle) ? Path.GetFileNameWithoutExtension(filePath) : fallbackTitle,
            fallbackArtist: fallbackArtist,
            fallbackAlbum: fallbackAlbum,
            fallbackDurationSeconds: fallbackDurationSeconds,
            isUserVerifiedSource: true,
            sourcePath: filePath);
    }

    public static string DecodeBytesWithBomDetection(ReadOnlySpan<byte> bytes)
    {
        if (bytes.IsEmpty)
        {
            return string.Empty;
        }

        if (bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF)
        {
            return Encoding.UTF8.GetString(bytes[3..]);
        }

        if (bytes.Length >= 2 && bytes[0] == 0xFF && bytes[1] == 0xFE)
        {
            return Encoding.Unicode.GetString(bytes[2..]);
        }

        if (bytes.Length >= 2 && bytes[0] == 0xFE && bytes[1] == 0xFF)
        {
            return Encoding.BigEndianUnicode.GetString(bytes[2..]);
        }

        return Encoding.UTF8.GetString(bytes);
    }

    public static LyricParseResult Parse(
        string content,
        string trackId,
        string fallbackTitle = "",
        string fallbackArtist = "",
        string fallbackAlbum = "",
        double fallbackDurationSeconds = 0.0,
        bool isUserVerifiedSource = true,
        bool allowPlainTextFallback = false,
        string? sourcePath = null)
    {
        var diagnostics = new List<LyricDiagnostic>();
        if (string.IsNullOrWhiteSpace(content))
        {
            diagnostics.Add(new LyricDiagnostic(1, 1, "Lyric content is empty.", IsError: true, SourcePath: sourcePath));
            return new LyricParseResult(null, diagnostics);
        }

        // Strip leading UTF-8 BOM char if caller passed string directly.
        ReadOnlySpan<char> trimmedBom = content.AsSpan();
        if (!trimmedBom.IsEmpty && trimmedBom[0] == '\uFEFF')
        {
            content = trimmedBom[1..].ToString();
        }

        string title = fallbackTitle;
        string artist = fallbackArtist;
        string album = fallbackAlbum;
        double durationSeconds = Math.Max(0.0, fallbackDurationSeconds);
        double offsetSeconds = 0.0;

        string[] rawLines = content.Replace("\r\n", "\n", StringComparison.Ordinal).Replace('\r', '\n').Split('\n');
        var rawEntries = new List<PendingLrcEntry>();
        var plainLines = new List<(int LineNumber, string Text)>();
        bool sawAnyInlineWordCues = false;
        bool sawMalformedBracketTimestamp = false;

        for (int i = 0; i < rawLines.Length; i++)
        {
            int lineNumber = i + 1;
            string line = rawLines[i].Trim();
            if (string.IsNullOrEmpty(line))
            {
                continue;
            }

            MatchCollection lineMatches = LineTimestampRegex().Matches(line);
            if (lineMatches.Count == 0)
            {
                Match metaMatch = MetadataTagRegex().Match(line);
                if (metaMatch.Success)
                {
                    string key = metaMatch.Groups["key"].Value.ToLowerInvariant();
                    string val = metaMatch.Groups["val"].Value.Trim();

                    switch (key)
                    {
                        case "ti":
                            if (!string.IsNullOrEmpty(val)) title = val;
                            break;
                        case "ar":
                            if (!string.IsNullOrEmpty(val)) artist = val;
                            break;
                        case "al":
                            if (!string.IsNullOrEmpty(val)) album = val;
                            break;
                        case "length":
                            if (TryParseDurationTag(val, out double parsedLen))
                            {
                                durationSeconds = Math.Max(durationSeconds, parsedLen);
                            }
                            break;
                        case "offset":
                            if (double.TryParse(val, NumberStyles.Float, CultureInfo.InvariantCulture, out double offsetMs))
                            {
                                // Standard LRC [offset:+500] shifts lyric display earlier by 500ms (or subtracts/adds):
                                // Per LRC convention, positive offset in ms adds to timestamp or delays; apply +offsetMs/1000s.
                                offsetSeconds = offsetMs / 1000.0;
                            }
                            else
                            {
                                diagnostics.Add(new LyricDiagnostic(lineNumber, 1, $"Invalid [offset:{val}] value; expected milliseconds.", IsError: false, SourcePath: sourcePath));
                            }
                            break;
                    }

                    continue;
                }

                if (line.StartsWith('[') && line.Contains(':'))
                {
                    int closeIdx = line.IndexOf(']');
                    string badTag = closeIdx > 0 ? line[..(closeIdx + 1)] : line;
                    diagnostics.Add(new LyricDiagnostic(
                        lineNumber,
                        1,
                        $"Unrecognized or malformed LRC timestamp/tag '{badTag}'.",
                        IsError: !allowPlainTextFallback,
                        SourcePath: sourcePath));
                    sawMalformedBracketTimestamp = true;
                    continue;
                }

                plainLines.Add((lineNumber, line));
                continue;
            }

            // Verify all leading/inline [..] timestamps and locate start of lyric payload.
            int payloadStartIndex = 0;
            var lineStartTimes = new List<double>(lineMatches.Count);

            foreach (Match m in lineMatches)
            {
                if (m.Index == payloadStartIndex || string.IsNullOrWhiteSpace(line[payloadStartIndex..m.Index]))
                {
                    if (TryParseRegexMatchSeconds(m, out double ts))
                    {
                        lineStartTimes.Add(ts);
                    }
                    else
                    {
                        diagnostics.Add(new LyricDiagnostic(lineNumber, m.Index + 1, $"Out-of-range timestamp '{m.Value}'.", IsError: false, SourcePath: sourcePath));
                    }
                    payloadStartIndex = m.Index + m.Length;
                }
            }

            if (lineStartTimes.Count == 0)
            {
                continue;
            }

            string payload = payloadStartIndex < line.Length ? line[payloadStartIndex..].Trim() : string.Empty;
            (SpeakerRole speaker, string bodyAfterSpeaker) = ExtractSpeakerPrefix(payload);

            // Check for inline Enhanced LRC word timestamps <mm:ss.xx>.
            List<RawInlineWord>? inlineWords = TryExtractInlineWords(bodyAfterSpeaker, lineStartTimes[0], lineNumber, sourcePath, diagnostics);
            if (inlineWords is { Count: > 0 })
            {
                sawAnyInlineWordCues = true;
            }

            string cleanText = inlineWords is { Count: > 0 }
                ? JoinWordsPreservingScripts(inlineWords.Select(static w => w.Text))
                : InlineWordTimestampRegex().Replace(bodyAfterSpeaker, string.Empty).Trim();

            for (int tIdx = 0; tIdx < lineStartTimes.Count; tIdx++)
            {
                double baseStart = lineStartTimes[tIdx];
                double delta = baseStart - lineStartTimes[0];

                List<RawInlineWord>? shiftedWords = null;
                if (inlineWords is { Count: > 0 })
                {
                    shiftedWords = new List<RawInlineWord>(inlineWords.Count);
                    foreach (RawInlineWord w in inlineWords)
                    {
                        shiftedWords.Add(new RawInlineWord(
                            w.Text,
                            w.StartSeconds + delta,
                            w.ExplicitEndSeconds.HasValue ? w.ExplicitEndSeconds.Value + delta : null));
                    }
                }

                rawEntries.Add(new PendingLrcEntry(
                    SourceOrder: rawEntries.Count,
                    StartSeconds: baseStart,
                    CleanText: cleanText,
                    Speaker: speaker,
                    InlineWords: shiftedWords));
            }
        }

        if (rawEntries.Count == 0)
        {
            if (allowPlainTextFallback && plainLines.Count > 0 && !sawMalformedBracketTimestamp)
            {
                return BuildPlainTextDocument(trackId, title, artist, album, durationSeconds, plainLines, diagnostics);
            }

            if (!diagnostics.Any(static d => d.IsError))
            {
                diagnostics.Add(new LyricDiagnostic(
                    1,
                    1,
                    "No valid timed LRC lines were found.",
                    IsError: true,
                    SourcePath: sourcePath));
            }

            return new LyricParseResult(null, diagnostics);
        }

        // Sort chronologically while preserving file order for identical timestamps (e.g. simultaneous duet cues).
        rawEntries.Sort(static (a, b) =>
        {
            int cmp = a.StartSeconds.CompareTo(b.StartSeconds);
            return cmp != 0 ? cmp : a.SourceOrder.CompareTo(b.SourceOrder);
        });

        var finalLines = new List<LyricLine>(rawEntries.Count);
        for (int i = 0; i < rawEntries.Count; i++)
        {
            PendingLrcEntry entry = rawEntries[i];
            double adjustedLineStart = Math.Max(0.0, entry.StartSeconds + offsetSeconds);

            // Empty timed lines act solely as end-markers for the preceding line.
            if (string.IsNullOrWhiteSpace(entry.CleanText))
            {
                continue;
            }

            // Find next chronological marker to bound line end (handling overlapping duet lines gracefully).
            double? nextMarkerStart = null;
            for (int j = i + 1; j < rawEntries.Count; j++)
            {
                double candidateStart = Math.Max(0.0, rawEntries[j].StartSeconds + offsetSeconds);
                if (candidateStart > adjustedLineStart + 0.02)
                {
                    // If different speakers overlap closely (duet), allow a brief overlap rather than clipping immediately,
                    // unless the next marker is an empty end-tag or same speaker.
                    if (entry.Speaker != SpeakerRole.Default &&
                        rawEntries[j].Speaker != SpeakerRole.Default &&
                        rawEntries[j].Speaker != entry.Speaker &&
                        !string.IsNullOrWhiteSpace(rawEntries[j].CleanText))
                    {
                        continue;
                    }

                    nextMarkerStart = candidateStart;
                    break;
                }
            }

            double defaultEnd = nextMarkerStart
                ?? (durationSeconds > adjustedLineStart ? Math.Min(durationSeconds, adjustedLineStart + 6.0) : adjustedLineStart + 4.0);

            var builtWords = new List<LyricWord>();
            double computedLineEnd = defaultEnd;

            if (entry.InlineWords is { Count: > 0 })
            {
                for (int wIdx = 0; wIdx < entry.InlineWords.Count; wIdx++)
                {
                    RawInlineWord rw = entry.InlineWords[wIdx];
                    double wStart = Math.Max(adjustedLineStart, Math.Max(0.0, rw.StartSeconds + offsetSeconds));
                    double wEnd;

                    if (rw.ExplicitEndSeconds.HasValue)
                    {
                        wEnd = Math.Max(wStart + 0.04, rw.ExplicitEndSeconds.Value + offsetSeconds);
                    }
                    else if (wIdx + 1 < entry.InlineWords.Count)
                    {
                        double nextWStart = Math.Max(0.0, entry.InlineWords[wIdx + 1].StartSeconds + offsetSeconds);
                        wEnd = Math.Max(wStart + 0.04, nextWStart);
                    }
                    else
                    {
                        wEnd = Math.Max(wStart + 0.15, defaultEnd);
                    }

                    builtWords.Add(new LyricWord(rw.Text, Math.Round(wStart, 3), Math.Round(wEnd, 3), wIdx));
                    computedLineEnd = Math.Max(computedLineEnd, wEnd);
                }
            }
            else
            {
                computedLineEnd = Math.Max(adjustedLineStart + 0.20, defaultEnd);
            }

            finalLines.Add(new LyricLine(
                Index: finalLines.Count,
                Text: entry.CleanText,
                StartSeconds: Math.Round(adjustedLineStart, 3),
                EndSeconds: Math.Round(computedLineEnd, 3),
                Words: builtWords,
                Speaker: entry.Speaker,
                Attachment: null));

            durationSeconds = Math.Max(durationSeconds, computedLineEnd);
        }

        if (finalLines.Count == 0)
        {
            // Timed file with only blank timestamp markers -> Instrumental.
            var instDoc = new LyricDocument(
                TrackId: string.IsNullOrWhiteSpace(trackId) ? "unknown-track" : trackId,
                Title: title,
                Artist: artist,
                Album: album,
                DurationSeconds: durationSeconds,
                Precision: TimingPrecision.Instrumental,
                Lines: []);
            return new LyricParseResult(instDoc, diagnostics);
        }

        TimingPrecision precision = sawAnyInlineWordCues
            ? (isUserVerifiedSource ? TimingPrecision.WordVerified : TimingPrecision.WordProvider)
            : TimingPrecision.LineSynced;

        var doc = new LyricDocument(
            TrackId: string.IsNullOrWhiteSpace(trackId) ? "unknown-track" : trackId,
            Title: title,
            Artist: artist,
            Album: album,
            DurationSeconds: Math.Round(durationSeconds, 3),
            Precision: precision,
            Lines: finalLines);

        return new LyricParseResult(doc, diagnostics);
    }

    private static LyricParseResult BuildPlainTextDocument(
        string trackId,
        string title,
        string artist,
        string album,
        double durationSeconds,
        List<(int LineNumber, string Text)> plainLines,
        List<LyricDiagnostic> diagnostics)
    {
        var lines = new List<LyricLine>(plainLines.Count);
        for (int i = 0; i < plainLines.Count; i++)
        {
            (SpeakerRole speaker, string text) = ExtractSpeakerPrefix(plainLines[i].Text);
            if (string.IsNullOrWhiteSpace(text))
            {
                continue;
            }

            // PlainText strictly preserves 0.0 timestamps rather than silently inventing a timeline.
            lines.Add(new LyricLine(
                Index: lines.Count,
                Text: text,
                StartSeconds: 0.0,
                EndSeconds: 0.0,
                Words: [],
                Speaker: speaker));
        }

        var doc = new LyricDocument(
            TrackId: string.IsNullOrWhiteSpace(trackId) ? "unknown-track" : trackId,
            Title: title,
            Artist: artist,
            Album: album,
            DurationSeconds: durationSeconds,
            Precision: TimingPrecision.PlainText,
            Lines: lines);

        return new LyricParseResult(doc, diagnostics);
    }

    internal static (SpeakerRole Speaker, string CleanText) ExtractSpeakerPrefix(string raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
        {
            return (SpeakerRole.Default, string.Empty);
        }

        ReadOnlySpan<char> span = raw.AsSpan().Trim();
        if (span.StartsWith("v1:", StringComparison.OrdinalIgnoreCase) ||
            span.StartsWith("[v1]", StringComparison.OrdinalIgnoreCase) ||
            span.StartsWith("m:", StringComparison.OrdinalIgnoreCase))
        {
            int cut = span[0] == '[' ? 4 : (span[1] == ':' ? 2 : 3);
            return (SpeakerRole.Incoming, span[cut..].Trim().ToString());
        }

        if (span.StartsWith("v2:", StringComparison.OrdinalIgnoreCase) ||
            span.StartsWith("[v2]", StringComparison.OrdinalIgnoreCase) ||
            span.StartsWith("f:", StringComparison.OrdinalIgnoreCase))
        {
            int cut = span[0] == '[' ? 4 : (span[1] == ':' ? 2 : 3);
            return (SpeakerRole.Outgoing, span[cut..].Trim().ToString());
        }

        return (SpeakerRole.Default, span.ToString());
    }

    private static List<RawInlineWord>? TryExtractInlineWords(
        string body,
        double lineStartSeconds,
        int lineNumber,
        string? sourcePath,
        List<LyricDiagnostic> diagnostics)
    {
        MatchCollection matches = InlineWordTimestampRegex().Matches(body);
        if (matches.Count == 0)
        {
            return null;
        }

        var words = new List<RawInlineWord>(matches.Count + 1);

        // Any text appearing before the first <mm:ss.xx> tag starts at lineStartSeconds.
        if (matches[0].Index > 0)
        {
            string leading = body[..matches[0].Index].Trim();
            if (!string.IsNullOrEmpty(leading))
            {
                if (TryParseRegexMatchSeconds(matches[0], out double firstTagSec))
                {
                    SplitSegmentIntoWords(leading, lineStartSeconds, firstTagSec, words);
                }
            }
        }

        for (int i = 0; i < matches.Count; i++)
        {
            Match current = matches[i];
            if (!TryParseRegexMatchSeconds(current, out double segStart))
            {
                diagnostics.Add(new LyricDiagnostic(
                    lineNumber,
                    current.Index + 1,
                    $"Invalid inline word timestamp '{current.Value}'.",
                    IsError: false,
                    SourcePath: sourcePath));
                continue;
            }

            int textStart = current.Index + current.Length;
            int textEnd = i + 1 < matches.Count ? matches[i + 1].Index : body.Length;
            string segmentText = textEnd > textStart ? body[textStart..textEnd].Trim() : string.Empty;

            if (string.IsNullOrEmpty(segmentText))
            {
                // Trailing <mm:ss.xx> end marker sets explicit end time on the previous word!
                if (words.Count > 0 && words[^1].ExplicitEndSeconds is null && segStart >= words[^1].StartSeconds)
                {
                    words[^1] = words[^1] with { ExplicitEndSeconds = segStart };
                }
                continue;
            }

            double? nextTagSec = null;
            if (i + 1 < matches.Count && TryParseRegexMatchSeconds(matches[i + 1], out double parsedNext))
            {
                nextTagSec = parsedNext;
            }

            SplitSegmentIntoWords(segmentText, segStart, nextTagSec, words);
        }

        return words.Count > 0 ? words : null;
    }

    private static void SplitSegmentIntoWords(
        string segmentText,
        double startSeconds,
        double? endSeconds,
        List<RawInlineWord> target)
    {
        string[] spaceTokens = segmentText.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (spaceTokens.Length <= 1)
        {
            target.Add(new RawInlineWord(segmentText.Trim(), startSeconds, endSeconds));
            return;
        }

        double totalSpan = endSeconds.HasValue && endSeconds.Value > startSeconds
            ? endSeconds.Value - startSeconds
            : spaceTokens.Length * 0.25;

        double step = totalSpan / spaceTokens.Length;
        for (int i = 0; i < spaceTokens.Length; i++)
        {
            double wStart = startSeconds + (i * step);
            double? wEnd = i == spaceTokens.Length - 1 ? endSeconds : startSeconds + ((i + 1) * step);
            target.Add(new RawInlineWord(spaceTokens[i], wStart, wEnd));
        }
    }

    internal static string JoinWordsPreservingScripts(IEnumerable<string> tokens)
    {
        var sb = new StringBuilder();
        string? prev = null;
        foreach (string token in tokens)
        {
            if (string.IsNullOrEmpty(token))
            {
                continue;
            }

            if (prev is not null && NeedsSpaceBetween(prev, token))
            {
                sb.Append(' ');
            }

            sb.Append(token);
            prev = token;
        }

        return sb.ToString();
    }

    internal static bool NeedsSpaceBetween(string left, string right)
    {
        char lastLeft = left[^1];
        char firstRight = right[0];
        return !IsCjkIdeographOrKana(lastLeft) && !IsCjkIdeographOrKana(firstRight);
    }

    internal static bool IsCjkIdeographOrKana(char c) =>
        (c >= '\u3040' && c <= '\u30FF') || // Hiragana & Katakana
        (c >= '\u3400' && c <= '\u4DBF') || // CJK Extension A
        (c >= '\u4E00' && c <= '\u9FFF') || // CJK Unified Ideographs
        (c >= '\uF900' && c <= '\uFAFF') || // CJK Compatibility
        (c >= '\u3000' && c <= '\u303F');   // CJK Punctuation

    private static bool TryParseRegexMatchSeconds(Match match, out double seconds)
    {
        seconds = 0.0;
        int hours = 0;
        if (match.Groups["h"].Success)
        {
            ReadOnlySpan<char> hSpan = match.Groups["h"].ValueSpan.TrimEnd(':');
            if (!int.TryParse(hSpan, NumberStyles.None, CultureInfo.InvariantCulture, out hours))
            {
                return false;
            }
        }

        if (!int.TryParse(match.Groups["m"].ValueSpan, NumberStyles.None, CultureInfo.InvariantCulture, out int minutes) ||
            !int.TryParse(match.Groups["s"].ValueSpan, NumberStyles.None, CultureInfo.InvariantCulture, out int secs))
        {
            return false;
        }

        if (secs >= 60 && hours == 0 && minutes == 0)
        {
            return false;
        }

        double frac = 0.0;
        if (match.Groups["f"].Success)
        {
            ReadOnlySpan<char> fSpan = match.Groups["f"].ValueSpan;
            if (!int.TryParse(fSpan, NumberStyles.None, CultureInfo.InvariantCulture, out int rawFrac))
            {
                return false;
            }

            frac = fSpan.Length switch
            {
                1 => rawFrac / 10.0,
                2 => rawFrac / 100.0,
                _ => rawFrac / 1000.0
            };
        }

        seconds = (hours * 3600.0) + (minutes * 60.0) + secs + frac;
        return seconds >= 0.0 && double.IsFinite(seconds);
    }

    private static bool TryParseDurationTag(string val, out double seconds)
    {
        seconds = 0.0;
        string[] parts = val.Split(':', StringSplitOptions.TrimEntries);
        if (parts.Length == 2 &&
            int.TryParse(parts[0], NumberStyles.None, CultureInfo.InvariantCulture, out int m) &&
            double.TryParse(parts[1], NumberStyles.Float, CultureInfo.InvariantCulture, out double s))
        {
            seconds = (m * 60.0) + s;
            return seconds > 0.0;
        }

        return double.TryParse(val, NumberStyles.Float, CultureInfo.InvariantCulture, out seconds) && seconds > 0.0;
    }

    private sealed record RawInlineWord(string Text, double StartSeconds, double? ExplicitEndSeconds);

    private sealed record PendingLrcEntry(
        int SourceOrder,
        double StartSeconds,
        string CleanText,
        SpeakerRole Speaker,
        List<RawInlineWord>? InlineWords);
}
