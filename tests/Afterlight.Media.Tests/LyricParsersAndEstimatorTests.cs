using System.Text;
using Afterlight.Core;
using Xunit;

namespace Afterlight.Media.Tests;

public sealed class LyricParsersAndEstimatorTests
{
    [Fact]
    public void EnhancedLrcParser_InlineWordTimestamps_Offset_MultiTimestampChorus_Duet_AndBoms_ParseCleanly()
    {
        const string lrc = """
            [ti:Paper Moons]
            [ar:Afterlight]
            [al:Midnight]
            [offset:+500]
            [00:01.00]v1: <00:01.00>We <00:01.50>fold <00:02.10>moons<00:03.00>
            [00:02.40]v2: <00:02.40>Hold <00:02.90>the <00:03.40>line<00:04.20>
            [00:05.00][00:15.00]<00:05.00>Echo <00:05.60>again<00:06.40>
            """;

        // Prepend UTF-16 LE BOM and verify BOM decoder + parser round-trip.
        byte[] preamble = Encoding.Unicode.GetPreamble();
        byte[] body = Encoding.Unicode.GetBytes(lrc);
        byte[] withUtf16Bom = [.. preamble, .. body];

        string decoded = EnhancedLrcParser.DecodeBytesWithBomDetection(withUtf16Bom);
        LyricParseResult result = EnhancedLrcParser.Parse(decoded, "track-1", isUserVerifiedSource: true);

        Assert.True(result.IsSuccess);
        Assert.NotNull(result.Document);
        Assert.Equal(TimingPrecision.WordVerified, result.Document!.Precision);
        Assert.Equal("Paper Moons", result.Document.Title);
        Assert.Equal(4, result.Document.Lines.Count); // 2 duet lines + 2 expanded chorus timestamps!

        // [offset:+500] shifts 1.00s -> 1.50s
        LyricLine first = result.Document.Lines[0];
        Assert.Equal(SpeakerRole.Incoming, first.Speaker);
        Assert.Equal(1.50, first.StartSeconds, precision: 2);
        Assert.Equal(3, first.Words.Count);
        Assert.Equal("We", first.Words[0].Text);
        Assert.Equal(3.50, first.Words[2].EndSeconds, precision: 2);

        // Overlapping v2 duet line preserved!
        LyricLine second = result.Document.Lines[1];
        Assert.Equal(SpeakerRole.Outgoing, second.Speaker);
        Assert.Equal(2.90, second.StartSeconds, precision: 2);

        // Expanded second chorus repeat at [00:15.00] + 0.50s offset = 15.50s!
        LyricLine chorusRepeat = result.Document.Lines[3];
        Assert.Equal(15.50, chorusRepeat.StartSeconds, precision: 2);
        Assert.Equal(16.10, chorusRepeat.Words[1].StartSeconds, precision: 2);
    }

    [Fact]
    public void EnhancedLrcParser_PreservesRtlArabicHebrew_CjkWithoutSpaces_AndEmoji()
    {
        const string multilingualLrc = """
            [00:01.00]<00:01.00>ليلة <00:01.60>midnight <00:02.20>هادئة 🌙
            [00:04.00]<00:04.00>שלום <00:04.70>coastline
            [00:07.00]<00:07.00>真夜中<00:07.60>を<00:08.00>折り畳む<00:09.10>
            """;

        LyricParseResult res = EnhancedLrcParser.Parse(multilingualLrc, "track-intl", isUserVerifiedSource: false);
        Assert.True(res.IsSuccess);
        Assert.NotNull(res.Document);
        Assert.Equal(TimingPrecision.WordProvider, res.Document!.Precision);
        Assert.Equal(3, res.Document.Lines.Count);

        Assert.Equal("ليلة midnight هادئة 🌙", res.Document.Lines[0].Text);
        Assert.Equal("שלום coastline", res.Document.Lines[1].Text);
        // CJK tokens joined without artificial ASCII spaces!
        Assert.Equal("真夜中を折り畳む", res.Document.Lines[2].Text);
        Assert.Equal(3, res.Document.Lines[2].Words.Count);
    }

    [Fact]
    public void EnhancedLrcAndTtmlParsers_ReportLineAndColumnDiagnosticsOnMalformedInput()
    {
        const string badLrc = "[bad:timestamp:99:99]\n[invalid_line";
        LyricParseResult badLrcRes = EnhancedLrcParser.Parse(badLrc, "t1", sourcePath: "broken.lrc");
        Assert.False(badLrcRes.IsSuccess);
        Assert.NotEmpty(badLrcRes.Diagnostics);
        Assert.Contains("broken.lrc", badLrcRes.Diagnostics[0].ToString(), StringComparison.OrdinalIgnoreCase);

        const string validTtml = """
            <?xml version="1.0" encoding="utf-8"?>
            <tt xmlns="http://www.w3.org/ns/ttml" xmlns:ttm="http://www.w3.org/ns/ttml#metadata">
              <head>
                <metadata>
                  <ttm:agent xml:id="singer1" type="person"/>
                  <ttm:agent xml:id="singer2" type="person"/>
                </metadata>
              </head>
              <body dur="00:20.00">
                <div>
                  <p begin="00:01.200" end="00:03.500" ttm:agent="singer1">
                    <span begin="1.2s" end="1.8s">We</span>
                    <span begin="1.8s" end="2.6s">fold</span>
                    <span begin="2.6s" end="3.5s">light</span>
                  </p>
                  <p begin="00:04.000" end="00:06.200" ttm:agent="singer2">
                    <span begin="4.0s" end="5.0s">Window</span>
                    <span begin="5.0s" end="6.2s">seat</span>
                  </p>
                </div>
              </body>
            </tt>
            """;

        LyricParseResult ttmlRes = TtmlLyricParser.Parse(validTtml, "ttml-track", isUserVerifiedSource: true);
        Assert.True(ttmlRes.IsSuccess);
        Assert.NotNull(ttmlRes.Document);
        Assert.Equal(TimingPrecision.WordVerified, ttmlRes.Document!.Precision);
        Assert.Equal(2, ttmlRes.Document.Lines.Count);
        Assert.Equal(SpeakerRole.Incoming, ttmlRes.Document.Lines[0].Speaker);
        Assert.Equal(SpeakerRole.Outgoing, ttmlRes.Document.Lines[1].Speaker);
        Assert.Equal(3, ttmlRes.Document.Lines[0].Words.Count);

        const string malformedXml = "<tt><body><p begin=\"1.0s\">Unclosed paragraph</body></tt>";
        LyricParseResult badTtml = TtmlLyricParser.Parse(malformedXml, "bad-ttml", sourcePath: "broken.ttml");
        Assert.False(badTtml.IsSuccess);
        Assert.True(badTtml.Diagnostics[0].LineNumber >= 1);
        Assert.True(badTtml.Diagnostics[0].ColumnNumber >= 1);
    }

    [Fact]
    public void EstimatedWordsGenerator_CapsLongInstrumentalGaps_HoldsOnPunctuation_TokenizesCjk_AndNeverEstimatesPlainText()
    {
        // Line 0 starts at 2.0s, Line 1 starts at 24.0s (a 22-second instrumental break!).
        const string lineLrc = """
            [00:02.00]Wait, hold the moon.
            [00:24.00]東京の夜空へ
            """;

        LyricParseResult lineParsed = EnhancedLrcParser.Parse(lineLrc, "est-track", fallbackDurationSeconds: 32.0);
        Assert.True(lineParsed.IsSuccess);
        Assert.Equal(TimingPrecision.LineSynced, lineParsed.Document!.Precision);

        LyricDocument estimated = EstimatedWordsGenerator.GenerateEstimatedWords(lineParsed.Document);
        Assert.Equal(TimingPrecision.WordEstimated, estimated.Precision);

        // 4 words starting at 2.0s MUST finish well before the 22s instrumental solo (capped < 6.5s, NOT 24.0s!).
        LyricLine line0 = estimated.Lines[0];
        Assert.Equal(4, line0.Words.Count);
        Assert.True(line0.EndSeconds < 6.5, $"Expected capped phrase end < 6.5s during instrumental gap, got {line0.EndSeconds:F2}s");
        Assert.True(line0.Words[^1].EndSeconds <= line0.EndSeconds + 0.001);

        // Comma after "Wait," creates a brief hold gap before "hold" starts!
        Assert.True(line0.Words[1].StartSeconds > line0.Words[0].EndSeconds, "Expected punctuation hold gap after 'Wait,'.");

        // CJK line without spaces is tokenized per CJK character!
        LyricLine cjkLine = estimated.Lines[1];
        Assert.Equal(6, cjkLine.Words.Count);

        // PlainText MUST NEVER have a timeline silently invented!
        LyricParseResult plainParsed = EnhancedLrcParser.Parse("First untimed line\nSecond untimed line", "plain-track", allowPlainTextFallback: true);
        Assert.Equal(TimingPrecision.PlainText, plainParsed.Document!.Precision);

        LyricDocument afterEstimateAttempt = EstimatedWordsGenerator.GenerateEstimatedWords(plainParsed.Document);
        Assert.Equal(TimingPrecision.PlainText, afterEstimateAttempt.Precision);
        Assert.All(afterEstimateAttempt.Lines, static l => Assert.Empty(l.Words));
    }
}
