using System.Text;
using Afterlight.Core;

namespace Afterlight.Media;

/// <summary>
/// Generates bounded, natural-feeling word-level cue estimates (<see cref="TimingPrecision.WordEstimated"/>)
/// from line-synced lyrics (<see cref="TimingPrecision.LineSynced"/>) when the user opts into
/// "Animate between line timestamps".
/// Leaves instrumental gaps untouched, caps long trailing gaps, weights punctuation pauses,
/// tokenizes CJK scripts cleanly, and refuses to invent timelines for <see cref="TimingPrecision.PlainText"/>.
/// </summary>
public static class EstimatedWordsGenerator
{
    public const double MaxSecondsPerTokenCap = 0.72;
    public const double MinPhraseDurationSeconds = 0.45;
    public const double InterLineBreathReserveSeconds = 0.14;

    public static LyricDocument GenerateEstimatedWords(LyricDocument source)
    {
        ArgumentNullException.ThrowIfNull(source);

        // Never silently invent a whole-song timeline for PlainText, and never downgrade real word cues!
        if (source.Precision is TimingPrecision.PlainText
            or TimingPrecision.WordVerified
            or TimingPrecision.WordProvider
            or TimingPrecision.Instrumental
            or TimingPrecision.None
            || source.Lines.Count == 0)
        {
            return source;
        }

        var updatedLines = new List<LyricLine>(source.Lines.Count);

        for (int i = 0; i < source.Lines.Count; i++)
        {
            LyricLine line = source.Lines[i];
            if (line.Words.Count > 0)
            {
                updatedLines.Add(line);
                continue;
            }

            List<string> tokens = TokenizeLine(line.Text);
            if (tokens.Count == 0)
            {
                updatedLines.Add(line);
                continue;
            }

            double nextLineStart = i + 1 < source.Lines.Count
                ? source.Lines[i + 1].StartSeconds
                : (source.DurationSeconds > line.StartSeconds ? source.DurationSeconds : line.EndSeconds);

            double rawAvailable = Math.Max(0.20, Math.Min(line.EndSeconds, nextLineStart) - line.StartSeconds);
            if (rawAvailable > 1.0)
            {
                rawAvailable = Math.Max(0.85, rawAvailable - InterLineBreathReserveSeconds);
            }

            // Cap trailing gaps so a 15-second instrumental break after a 4-word line leaves silent instrumental space!
            double naturalCap = Math.Max(1.40, (tokens.Count * MaxSecondsPerTokenCap) + 0.65);
            double singingDuration = Math.Clamp(Math.Min(rawAvailable, naturalCap), Math.Min(MinPhraseDurationSeconds, rawAvailable), rawAvailable);
            double singingEnd = line.StartSeconds + singingDuration;

            var weights = new double[tokens.Count];
            var pauseWeights = new double[tokens.Count];
            double totalWeight = 0.0;

            for (int t = 0; t < tokens.Count; t++)
            {
                (double speakWeight, double holdPauseWeight) = ComputeTokenWeights(tokens[t], isLastToken: t == tokens.Count - 1);
                weights[t] = speakWeight;
                pauseWeights[t] = holdPauseWeight;
                totalWeight += speakWeight + holdPauseWeight;
            }

            if (totalWeight <= 0.0001)
            {
                totalWeight = tokens.Count;
                Array.Fill(weights, 1.0);
            }

            var estimatedWords = new List<LyricWord>(tokens.Count);
            double cursor = line.StartSeconds;

            for (int t = 0; t < tokens.Count; t++)
            {
                double speakShare = singingDuration * (weights[t] / totalWeight);
                double holdShare = singingDuration * (pauseWeights[t] / totalWeight);

                double wStart = cursor;
                double wEnd = t == tokens.Count - 1
                    ? singingEnd
                    : Math.Min(singingEnd, wStart + speakShare + (holdShare * 0.35));

                estimatedWords.Add(new LyricWord(
                    Text: tokens[t],
                    StartSeconds: Math.Round(wStart, 3),
                    EndSeconds: Math.Round(Math.Max(wStart + 0.04, wEnd), 3),
                    IndexInLine: t));

                cursor = Math.Min(singingEnd, cursor + speakShare + holdShare);
            }

            updatedLines.Add(line with
            {
                EndSeconds = Math.Round(singingEnd, 3),
                Words = estimatedWords
            });
        }

        return source with
        {
            Precision = TimingPrecision.WordEstimated,
            Lines = updatedLines
        };
    }

    public static List<string> TokenizeLine(string text)
    {
        var tokens = new List<string>();
        if (string.IsNullOrWhiteSpace(text))
        {
            return tokens;
        }

        string[] spaceChunks = text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
        var currentBuffer = new StringBuilder();

        foreach (string chunk in spaceChunks)
        {
            currentBuffer.Clear();
            for (int i = 0; i < chunk.Length; i++)
            {
                char c = chunk[i];
                if (EnhancedLrcParser.IsCjkIdeographOrKana(c))
                {
                    if (currentBuffer.Length > 0)
                    {
                        tokens.Add(currentBuffer.ToString());
                        currentBuffer.Clear();
                    }

                    // Attach trailing CJK punctuation directly to its character token.
                    var cjkToken = new StringBuilder();
                    cjkToken.Append(c);
                    while (i + 1 < chunk.Length && IsTrailingPunctuation(chunk[i + 1]))
                    {
                        cjkToken.Append(chunk[++i]);
                    }
                    tokens.Add(cjkToken.ToString());
                }
                else
                {
                    currentBuffer.Append(c);
                }
            }

            if (currentBuffer.Length > 0)
            {
                tokens.Add(currentBuffer.ToString());
            }
        }

        return tokens;
    }

    private static (double SpeakWeight, double PauseWeight) ComputeTokenWeights(string token, bool isLastToken)
    {
        int letterCount = 0;
        char lastPunct = '\0';

        foreach (char c in token)
        {
            if (char.IsLetterOrDigit(c))
            {
                letterCount += EnhancedLrcParser.IsCjkIdeographOrKana(c) ? 2 : 1;
            }
            else if (IsTrailingPunctuation(c))
            {
                lastPunct = c;
            }
        }

        double speakWeight = Math.Clamp(0.55 + (Math.Sqrt(Math.Max(1, letterCount)) * 0.42), 0.65, 2.60);
        if (isLastToken)
        {
            // Slight natural hold on the phrase-ending word.
            speakWeight += 0.35;
            return (speakWeight, 0.0);
        }

        double pauseWeight = lastPunct switch
        {
            ',' or '،' or '、' or ';' or ':' or '—' => 0.45,
            '.' or '?' or '!' or '…' or '。' or '！' or '？' => 0.75,
            _ => 0.0
        };

        return (speakWeight, pauseWeight);
    }

    private static bool IsTrailingPunctuation(char c) =>
        c is ',' or '.' or ';' or ':' or '!' or '?' or '…' or '—'
            or '،' or '。' or '、' or '！' or '？' or ')' or ']' or '"' or '”' or '’';
}
