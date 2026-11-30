using System.Globalization;
using System.Xml;
using System.Xml.Linq;
using Afterlight.Core;

namespace Afterlight.Media;

/// <summary>
/// Parses the documented lyric subset of W3C TTML (<c>&lt;tt&gt;</c> / <c>&lt;body&gt;</c> / <c>&lt;div&gt;</c> / <c>&lt;p&gt;</c>
/// with timed <c>&lt;span begin="" end=""&gt;</c> runs and <c>ttm:agent</c> duet speaker roles) into <see cref="LyricDocument"/>.
/// Reports exact XML line/column locations on malformed input.
/// </summary>
public static class TtmlLyricParser
{
    private static readonly XNamespace TtmlMetadataNs = "http://www.w3.org/ns/ttml#metadata";
    private static readonly XNamespace XmlNs = XNamespace.Xml;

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
                [new LyricDiagnostic(1, 1, $"TTML file not found: '{filePath}'.", IsError: true, SourcePath: filePath)]);
        }

        try
        {
            byte[] bytes = File.ReadAllBytes(filePath);
            string xmlText = EnhancedLrcParser.DecodeBytesWithBomDetection(bytes);
            return Parse(
                xmlText,
                trackId,
                fallbackTitle: string.IsNullOrWhiteSpace(fallbackTitle) ? Path.GetFileNameWithoutExtension(filePath) : fallbackTitle,
                fallbackArtist: fallbackArtist,
                fallbackAlbum: fallbackAlbum,
                fallbackDurationSeconds: fallbackDurationSeconds,
                isUserVerifiedSource: true,
                sourcePath: filePath);
        }
        catch (Exception ex)
        {
            return new LyricParseResult(
                null,
                [new LyricDiagnostic(1, 1, $"Failed reading TTML file: {ex.Message}", IsError: true, SourcePath: filePath)]);
        }
    }

    public static LyricParseResult Parse(
        string xmlContent,
        string trackId,
        string fallbackTitle = "",
        string fallbackArtist = "",
        string fallbackAlbum = "",
        double fallbackDurationSeconds = 0.0,
        bool isUserVerifiedSource = true,
        string? sourcePath = null)
    {
        var diagnostics = new List<LyricDiagnostic>();
        if (string.IsNullOrWhiteSpace(xmlContent))
        {
            diagnostics.Add(new LyricDiagnostic(1, 1, "TTML content is empty.", IsError: true, SourcePath: sourcePath));
            return new LyricParseResult(null, diagnostics);
        }

        XDocument xdoc;
        try
        {
            var readerSettings = new XmlReaderSettings
            {
                DtdProcessing = DtdProcessing.Prohibit,
                XmlResolver = null
            };
            using var stringReader = new StringReader(xmlContent.TrimStart('\uFEFF'));
            using var xmlReader = XmlReader.Create(stringReader, readerSettings);
            xdoc = XDocument.Load(xmlReader, LoadOptions.SetLineInfo | LoadOptions.PreserveWhitespace);
        }
        catch (XmlException xmlEx)
        {
            diagnostics.Add(new LyricDiagnostic(
                Math.Max(1, xmlEx.LineNumber),
                Math.Max(1, xmlEx.LinePosition),
                $"Invalid TTML XML: {xmlEx.Message}",
                IsError: true,
                SourcePath: sourcePath));
            return new LyricParseResult(null, diagnostics);
        }

        XElement? root = xdoc.Root;
        if (root is null || !string.Equals(root.Name.LocalName, "tt", StringComparison.OrdinalIgnoreCase))
        {
            diagnostics.Add(new LyricDiagnostic(1, 1, "Root element must be <tt>.", IsError: true, SourcePath: sourcePath));
            return new LyricParseResult(null, diagnostics);
        }

        // Map <ttm:agent xml:id="..."> declarations in <head> to Incoming / Outgoing speaker roles.
        var agentRoleMap = BuildAgentRoleMap(root);

        string title = fallbackTitle;
        XElement? titleEl = root.Descendants().FirstOrDefault(static e => e.Name.LocalName.Equals("title", StringComparison.OrdinalIgnoreCase));
        if (!string.IsNullOrWhiteSpace(titleEl?.Value))
        {
            title = titleEl.Value.Trim();
        }

        double durationSeconds = Math.Max(0.0, fallbackDurationSeconds);
        XElement? body = root.Elements().FirstOrDefault(static e => e.Name.LocalName.Equals("body", StringComparison.OrdinalIgnoreCase));
        if (body is not null && TryGetAttrTime(body, "dur", out double bodyDur))
        {
            durationSeconds = Math.Max(durationSeconds, bodyDur);
        }

        List<XElement> paragraphs = (body ?? root)
            .Descendants()
            .Where(static e => e.Name.LocalName.Equals("p", StringComparison.OrdinalIgnoreCase))
            .ToList();

        if (paragraphs.Count == 0)
        {
            diagnostics.Add(new LyricDiagnostic(1, 1, "TTML contains no <p> lyric lines.", IsError: true, SourcePath: sourcePath));
            return new LyricParseResult(null, diagnostics);
        }

        var lines = new List<LyricLine>(paragraphs.Count);
        bool sawTimedWordSpans = false;

        for (int pIdx = 0; pIdx < paragraphs.Count; pIdx++)
        {
            XElement p = paragraphs[pIdx];
            (int lineNum, int colNum) = GetLineInfo(p);

            SpeakerRole speaker = ResolveSpeaker(p, agentRoleMap);
            bool hasPBegin = TryGetAttrTime(p, "begin", out double pStart);
            bool hasPEnd = TryGetAttrTime(p, "end", out double pEnd);
            if (!hasPEnd && hasPBegin && TryGetAttrTime(p, "dur", out double pDur))
            {
                pEnd = pStart + pDur;
                hasPEnd = true;
            }

            List<XElement> timedSpans = p.Elements()
                .Where(static e => e.Name.LocalName.Equals("span", StringComparison.OrdinalIgnoreCase) &&
                                   (e.Attribute("begin") is not null || e.Attributes().Any(static a => a.Name.LocalName == "begin")))
                .ToList();

            var words = new List<LyricWord>();
            if (timedSpans.Count > 0)
            {
                sawTimedWordSpans = true;
                for (int sIdx = 0; sIdx < timedSpans.Count; sIdx++)
                {
                    XElement spanEl = timedSpans[sIdx];
                    string wordText = NormalizeInlineWhitespace(spanEl.Value);
                    if (string.IsNullOrEmpty(wordText))
                    {
                        continue;
                    }

                    if (!TryGetAttrTime(spanEl, "begin", out double wStart))
                    {
                        (int sLine, int sCol) = GetLineInfo(spanEl);
                        diagnostics.Add(new LyricDiagnostic(sLine, sCol, "Invalid begin time on <span>.", IsError: false, SourcePath: sourcePath));
                        continue;
                    }

                    double wEnd;
                    if (TryGetAttrTime(spanEl, "end", out double explicitEnd))
                    {
                        wEnd = Math.Max(wStart + 0.04, explicitEnd);
                    }
                    else if (TryGetAttrTime(spanEl, "dur", out double spanDur))
                    {
                        wEnd = Math.Max(wStart + 0.04, wStart + spanDur);
                    }
                    else if (sIdx + 1 < timedSpans.Count && TryGetAttrTime(timedSpans[sIdx + 1], "begin", out double nextStart))
                    {
                        wEnd = Math.Max(wStart + 0.04, nextStart);
                    }
                    else
                    {
                        wEnd = hasPEnd ? Math.Max(wStart + 0.08, pEnd) : wStart + 0.45;
                    }

                    words.Add(new LyricWord(wordText, Math.Round(wStart, 3), Math.Round(wEnd, 3), words.Count));
                }

                if (!hasPBegin && words.Count > 0)
                {
                    pStart = words[0].StartSeconds;
                    hasPBegin = true;
                }

                if (!hasPEnd && words.Count > 0)
                {
                    pEnd = words[^1].EndSeconds;
                    hasPEnd = true;
                }
            }

            if (!hasPBegin)
            {
                diagnostics.Add(new LyricDiagnostic(lineNum, colNum, "<p> element is missing a valid 'begin' timestamp.", IsError: false, SourcePath: sourcePath));
                continue;
            }

            string fullLineText = words.Count > 0
                ? EnhancedLrcParser.JoinWordsPreservingScripts(words.Select(static w => w.Text))
                : NormalizeInlineWhitespace(p.Value);

            if (string.IsNullOrEmpty(fullLineText))
            {
                continue;
            }

            if (!hasPEnd || pEnd <= pStart)
            {
                if (pIdx + 1 < paragraphs.Count && TryGetAttrTime(paragraphs[pIdx + 1], "begin", out double nextPBegin) && nextPBegin > pStart)
                {
                    pEnd = nextPBegin;
                }
                else
                {
                    pEnd = pStart + 4.0;
                }
            }

            lines.Add(new LyricLine(
                Index: lines.Count,
                Text: fullLineText,
                StartSeconds: Math.Round(pStart, 3),
                EndSeconds: Math.Round(pEnd, 3),
                Words: words,
                Speaker: speaker));

            durationSeconds = Math.Max(durationSeconds, pEnd);
        }

        if (lines.Count == 0)
        {
            diagnostics.Add(new LyricDiagnostic(1, 1, "No valid timed <p> lyric lines could be parsed from TTML.", IsError: true, SourcePath: sourcePath));
            return new LyricParseResult(null, diagnostics);
        }

        lines.Sort(static (a, b) => a.StartSeconds.CompareTo(b.StartSeconds));
        for (int i = 0; i < lines.Count; i++)
        {
            lines[i] = lines[i] with { Index = i };
        }

        TimingPrecision precision = sawTimedWordSpans
            ? (isUserVerifiedSource ? TimingPrecision.WordVerified : TimingPrecision.WordProvider)
            : TimingPrecision.LineSynced;

        var doc = new LyricDocument(
            TrackId: string.IsNullOrWhiteSpace(trackId) ? "unknown-track" : trackId,
            Title: title,
            Artist: fallbackArtist,
            Album: fallbackAlbum,
            DurationSeconds: Math.Round(durationSeconds, 3),
            Precision: precision,
            Lines: lines);

        return new LyricParseResult(doc, diagnostics);
    }

    public static bool TryParseTimeExpression(string? raw, out double seconds, double frameRate = 30.0)
    {
        seconds = 0.0;
        if (string.IsNullOrWhiteSpace(raw))
        {
            return false;
        }

        ReadOnlySpan<char> span = raw.AsSpan().Trim();
        if (span.EndsWith("ms", StringComparison.OrdinalIgnoreCase))
        {
            if (double.TryParse(span[..^2], NumberStyles.Float, CultureInfo.InvariantCulture, out double ms) && ms >= 0.0)
            {
                seconds = ms / 1000.0;
                return true;
            }
            return false;
        }

        if (span.EndsWith("s", StringComparison.OrdinalIgnoreCase))
        {
            return double.TryParse(span[..^1], NumberStyles.Float, CultureInfo.InvariantCulture, out seconds) && seconds >= 0.0;
        }

        if (span.EndsWith("m", StringComparison.OrdinalIgnoreCase))
        {
            if (double.TryParse(span[..^1], NumberStyles.Float, CultureInfo.InvariantCulture, out double mins) && mins >= 0.0)
            {
                seconds = mins * 60.0;
                return true;
            }
            return false;
        }

        string[] parts = span.ToString().Split(':');
        if (parts.Length == 2 &&
            int.TryParse(parts[0], NumberStyles.None, CultureInfo.InvariantCulture, out int m2) &&
            double.TryParse(parts[1], NumberStyles.Float, CultureInfo.InvariantCulture, out double s2))
        {
            seconds = (m2 * 60.0) + s2;
            return seconds >= 0.0;
        }

        if (parts.Length == 3 &&
            int.TryParse(parts[0], NumberStyles.None, CultureInfo.InvariantCulture, out int h3) &&
            int.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out int m3) &&
            double.TryParse(parts[2], NumberStyles.Float, CultureInfo.InvariantCulture, out double s3))
        {
            seconds = (h3 * 3600.0) + (m3 * 60.0) + s3;
            return seconds >= 0.0;
        }

        if (parts.Length == 4 &&
            int.TryParse(parts[0], NumberStyles.None, CultureInfo.InvariantCulture, out int h4) &&
            int.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out int m4) &&
            int.TryParse(parts[2], NumberStyles.None, CultureInfo.InvariantCulture, out int s4) &&
            double.TryParse(parts[3], NumberStyles.Float, CultureInfo.InvariantCulture, out double frames))
        {
            seconds = (h4 * 3600.0) + (m4 * 60.0) + s4 + (frames / Math.Max(1.0, frameRate));
            return seconds >= 0.0;
        }

        return double.TryParse(span, NumberStyles.Float, CultureInfo.InvariantCulture, out seconds) && seconds >= 0.0;
    }

    private static Dictionary<string, SpeakerRole> BuildAgentRoleMap(XElement root)
    {
        var map = new Dictionary<string, SpeakerRole>(StringComparer.OrdinalIgnoreCase)
        {
            ["v1"] = SpeakerRole.Incoming,
            ["v2"] = SpeakerRole.Outgoing
        };

        int personIndex = 0;
        foreach (XElement agent in root.Descendants().Where(static e => e.Name.LocalName.Equals("agent", StringComparison.OrdinalIgnoreCase)))
        {
            string? id = agent.Attribute(XmlNs + "id")?.Value ?? agent.Attribute("id")?.Value;
            if (string.IsNullOrWhiteSpace(id))
            {
                continue;
            }

            personIndex++;
            if (!map.ContainsKey(id))
            {
                map[id] = personIndex == 1 ? SpeakerRole.Incoming : SpeakerRole.Outgoing;
            }
        }

        return map;
    }

    private static SpeakerRole ResolveSpeaker(XElement element, Dictionary<string, SpeakerRole> agentMap)
    {
        XAttribute? agentAttr = element.Attribute(TtmlMetadataNs + "agent")
            ?? element.Attributes().FirstOrDefault(static a => a.Name.LocalName.Equals("agent", StringComparison.OrdinalIgnoreCase));

        if (agentAttr is not null && !string.IsNullOrWhiteSpace(agentAttr.Value))
        {
            string key = agentAttr.Value.Trim();
            if (agentMap.TryGetValue(key, out SpeakerRole mapped))
            {
                return mapped;
            }

            if (key.EndsWith('1')) return SpeakerRole.Incoming;
            if (key.EndsWith('2')) return SpeakerRole.Outgoing;
        }

        return SpeakerRole.Default;
    }

    private static bool TryGetAttrTime(XElement element, string attrLocalName, out double seconds)
    {
        XAttribute? attr = element.Attribute(attrLocalName)
            ?? element.Attributes().FirstOrDefault(a => a.Name.LocalName.Equals(attrLocalName, StringComparison.OrdinalIgnoreCase));

        return TryParseTimeExpression(attr?.Value, out seconds);
    }

    private static string NormalizeInlineWhitespace(string value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return string.Empty;
        }

        return string.Join(' ', value.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
    }

    private static (int Line, int Column) GetLineInfo(XObject node) =>
        node is IXmlLineInfo info && info.HasLineInfo()
            ? (Math.Max(1, info.LineNumber), Math.Max(1, info.LinePosition))
            : (1, 1);
}
