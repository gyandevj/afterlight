using System.Globalization;
using System.Numerics;
using Afterlight.Core;
using Afterlight.Rendering.Scenes.Shared;
using Vortice.Direct2D1;
using Vortice.Mathematics;

namespace Afterlight.Rendering.Scenes.Classic;

internal readonly record struct ClassicWordCue(
    string Text,
    double StartSeconds,
    double EndSeconds,
    int IndexInPhrase,
    int LineIndex,
    SemanticIconKind Icon);

internal readonly record struct ClassicPhraseView(
    int LineIndex,
    string FullText,
    double StartSeconds,
    double EndSeconds,
    double DissipateEndSeconds,
    IReadOnlyList<ClassicWordCue> Words,
    int ActiveWordIndex,
    float PhraseFadeAlpha);

/// <summary>
/// Shared deterministic timing, phrase selection, line-synced/plain-text fallback word synthesis,
/// CJK/RTL grapheme cluster splitting, and rounded-geometry helpers for the 8 Classic lyric scenes.
/// Purely functional with respect to <see cref="SceneFrameState"/> so backward seeks are 100% deterministic.
/// </summary>
internal static class ClassicSceneTimingHelper
{
    public static bool ShouldSkipRender(in SceneFrameState state)
    {
        return state.Document.Lines.Count == 0 ||
               state.Document.Precision is TimingPrecision.Instrumental or TimingPrecision.None ||
               state.WidthDip <= 8f ||
               state.HeightDip <= 8f;
    }

    /// <summary>
    /// Resolves the active (or most recently active during a vocal gap) phrase at <c>state.TimeSeconds</c>,
    /// synthesizing deterministic word cues when the document only has line-level or plain-text timing.
    /// </summary>
    public static bool TryResolveActivePhrase(in SceneFrameState state, out ClassicPhraseView phrase)
    {
        phrase = default;
        IReadOnlyList<LyricLine> lines = state.Document.Lines;
        if (lines.Count == 0)
        {
            return false;
        }

        if (state.Document.Precision == TimingPrecision.PlainText)
        {
            LyricLine firstNonEmpty = lines.FirstOrDefault(l => !string.IsNullOrWhiteSpace(l.Text)) ?? lines[0];
            IReadOnlyList<ClassicWordCue> plainWords = BuildWordCues(firstNonEmpty, 0.0, 8.0);
            if (plainWords.Count == 0)
            {
                return false;
            }

            phrase = new ClassicPhraseView(
                LineIndex: firstNonEmpty.Index,
                FullText: firstNonEmpty.Text,
                StartSeconds: 0.0,
                EndSeconds: 8.0,
                DissipateEndSeconds: 8.5,
                Words: plainWords,
                ActiveWordIndex: plainWords.Count - 1,
                PhraseFadeAlpha: 1f);
            return true;
        }

        double t = state.TimeSeconds;
        int chosenIdx = -1;

        for (int i = 0; i < lines.Count; i++)
        {
            LyricLine line = lines[i];
            if (string.IsNullOrWhiteSpace(line.Text) && line.Words.Count == 0)
            {
                continue;
            }

            double nextStart = (i + 1 < lines.Count) ? lines[i + 1].StartSeconds : line.EndSeconds + 1.4;
            double gap = Math.Max(0.0, nextStart - line.EndSeconds);
            double holdWindow = Math.Min(1.25, gap * 0.92);
            double visibleEnd = Math.Min(nextStart - 0.02, line.EndSeconds + Math.Max(0.18, holdWindow));

            if (t >= line.StartSeconds - 0.04 && t <= visibleEnd)
            {
                chosenIdx = i;
                break;
            }

            if (t >= line.StartSeconds)
            {
                chosenIdx = i;
            }
        }

        if (chosenIdx < 0)
        {
            return false;
        }

        LyricLine selected = lines[chosenIdx];
        double nextLineStart = (chosenIdx + 1 < lines.Count) ? lines[chosenIdx + 1].StartSeconds : selected.EndSeconds + 1.4;
        double gapToNext = Math.Max(0.0, nextLineStart - selected.EndSeconds);
        double dissipateDur = gapToNext >= 0.45 ? Math.Min(0.45, gapToNext * 0.45) : Math.Min(0.20, Math.Max(0.06, gapToNext));
        double dissipateEnd = gapToNext >= 0.45
            ? Math.Min(nextLineStart - 0.04, selected.EndSeconds + Math.Min(1.15, gapToNext * 0.90))
            : nextLineStart;

        if (t > dissipateEnd + 0.02)
        {
            return false;
        }

        IReadOnlyList<ClassicWordCue> words = BuildWordCues(selected, selected.StartSeconds, selected.EndSeconds);
        if (words.Count == 0)
        {
            return false;
        }

        int activeWordIdx = 0;
        for (int i = 0; i < words.Count; i++)
        {
            if (t >= words[i].StartSeconds - 0.005)
            {
                activeWordIdx = i;
            }
        }

        float fadeAlpha = 1f;
        if (t < selected.StartSeconds)
        {
            fadeAlpha = Math.Clamp((float)((t - (selected.StartSeconds - 0.04)) / 0.04), 0f, 1f);
        }
        else if (dissipateDur > 0.01 && t > dissipateEnd - dissipateDur)
        {
            float outT = Math.Clamp((float)((dissipateEnd - t) / dissipateDur), 0f, 1f);
            fadeAlpha = SmoothStep(outT);
        }
        else if (t > selected.EndSeconds)
        {
            // Gentle vocal-gap dim before final dissipation
            float gapProgress = (float)Math.Clamp((t - selected.EndSeconds) / Math.Max(0.2, dissipateEnd - selected.EndSeconds), 0.0, 1.0);
            fadeAlpha = 1f - 0.32f * SmoothStep(gapProgress);
        }

        phrase = new ClassicPhraseView(
            LineIndex: selected.Index,
            FullText: selected.Text,
            StartSeconds: selected.StartSeconds,
            EndSeconds: selected.EndSeconds,
            DissipateEndSeconds: dissipateEnd,
            Words: words,
            ActiveWordIndex: activeWordIdx,
            PhraseFadeAlpha: fadeAlpha);
        return true;
    }

    public static IReadOnlyList<ClassicWordCue> BuildWordCues(LyricLine line, double fallbackStart, double fallbackEnd)
    {
        if (line.Words is { Count: > 0 })
        {
            List<ClassicWordCue> list = new(line.Words.Count);
            for (int i = 0; i < line.Words.Count; i++)
            {
                LyricWord w = line.Words[i];
                if (string.IsNullOrWhiteSpace(w.Text))
                {
                    continue;
                }
                IconDictionary.TryMatch(w.Text, out SemanticIconKind icon);
                double end = Math.Max(w.StartSeconds + 0.04, w.EndSeconds);
                list.Add(new ClassicWordCue(w.Text.Trim(), w.StartSeconds, end, list.Count, line.Index, icon));
            }

            if (list.Count > 0)
            {
                return list;
            }
        }

        // Synthesize word tokens for LineSynced / PlainText or space-free CJK scripts
        List<string> tokens = TokenizeLineText(line.Text);
        if (tokens.Count == 0)
        {
            return [];
        }

        double start = Math.Max(0.0, fallbackStart);
        double duration = Math.Max(0.25, fallbackEnd - start);
        double step = duration / tokens.Count;

        List<ClassicWordCue> synth = new(tokens.Count);
        for (int i = 0; i < tokens.Count; i++)
        {
            double ws = start + i * step;
            double we = (i == tokens.Count - 1) ? (start + duration) : (ws + step);
            IconDictionary.TryMatch(tokens[i], out SemanticIconKind icon);
            synth.Add(new ClassicWordCue(tokens[i], ws, Math.Max(ws + 0.04, we), i, line.Index, icon));
        }
        return synth;
    }

    public static List<string> TokenizeLineText(string? text)
    {
        List<string> result = [];
        if (string.IsNullOrWhiteSpace(text))
        {
            return result;
        }

        string[] whitespaceParts = text.Trim().Split([' ', '\t', '\r', '\n'], StringSplitOptions.RemoveEmptyEntries);
        foreach (string part in whitespaceParts)
        {
            if (ContainsUnspacedCjk(part) && part.Length > 2)
            {
                // Group CJK characters into natural 1-2 character rhythmic tokens
                int idx = 0;
                while (idx < part.Length)
                {
                    int take = Math.Min(2, part.Length - idx);
                    result.Add(part.Substring(idx, take));
                    idx += take;
                }
            }
            else
            {
                result.Add(part);
            }
        }
        return result;
    }

    /// <summary>
    /// Splits a string into Unicode grapheme clusters (preserving surrogate pairs, combining marks,
    /// Arabic/Hebrew diacritics, and emoji ZWJ sequences) and returns the prefix of <paramref name="graphemeCount"/> clusters.
    /// </summary>
    public static (string Prefix, int TotalGraphemes, int RevealedGraphemes) SliceGraphemes(string text, float progress01)
    {
        if (string.IsNullOrEmpty(text))
        {
            return (string.Empty, 0, 0);
        }

        int[] indexes = StringInfo.ParseCombiningCharacters(text);
        int total = indexes.Length;
        if (total == 0 || progress01 >= 0.999f)
        {
            return (text, total, total);
        }

        int count = Math.Clamp((int)MathF.Ceiling(progress01 * total), 1, total);
        if (count >= total)
        {
            return (text, total, total);
        }

        int utf16End = indexes[count];
        return (text[..utf16End], total, count);
    }

    public static float ComputeWordEntryProgress(in ClassicWordCue word, double timeSeconds, float maxTransitionSeconds, bool reducedMotion)
    {
        double elapsed = timeSeconds - word.StartSeconds;
        if (elapsed <= 0.0)
        {
            return 0f;
        }

        double wordDur = Math.Max(0.04, word.EndSeconds - word.StartSeconds);
        double animWindow = reducedMotion
            ? Math.Min(0.06, wordDur * 0.35)
            : Math.Min(maxTransitionSeconds, wordDur * 0.65);
        animWindow = Math.Max(0.025, animWindow);

        float raw = Math.Clamp((float)(elapsed / animWindow), 0f, 1f);
        return EaseOutCubic(raw);
    }

    public static float SmoothStep(float x)
    {
        x = Math.Clamp(x, 0f, 1f);
        return x * x * (3f - 2f * x);
    }

    public static float EaseOutCubic(float x)
    {
        x = Math.Clamp(x, 0f, 1f);
        float inv = 1f - x;
        return 1f - inv * inv * inv;
    }

    public static float EaseInOutCubic(float x)
    {
        x = Math.Clamp(x, 0f, 1f);
        return x < 0.5f
            ? 4f * x * x * x
            : 1f - MathF.Pow(-2f * x + 2f, 3f) * 0.5f;
    }

    public static void FillRoundedBox(ID2D1DeviceContext context, Rect rect, float radius, ID2D1Brush brush)
    {
        float r = Math.Clamp(radius, 0f, Math.Min(rect.Width, rect.Height) * 0.5f);
        using ID2D1RoundedRectangleGeometry geo = context.Factory.CreateRoundedRectangleGeometry(new RoundedRectangle
        {
            Rect = rect,
            RadiusX = r,
            RadiusY = r
        });
        context.FillGeometry(geo, brush);
    }

    public static void DrawRoundedBox(ID2D1DeviceContext context, Rect rect, float radius, ID2D1Brush brush, float strokeWidth)
    {
        float r = Math.Clamp(radius, 0f, Math.Min(rect.Width, rect.Height) * 0.5f);
        using ID2D1RoundedRectangleGeometry geo = context.Factory.CreateRoundedRectangleGeometry(new RoundedRectangle
        {
            Rect = rect,
            RadiusX = r,
            RadiusY = r
        });
        context.DrawGeometry(geo, brush, strokeWidth);
    }

    private static bool ContainsUnspacedCjk(string s)
    {
        foreach (char c in s)
        {
            if ((c >= '\u4E00' && c <= '\u9FFF') ||
                (c >= '\u3040' && c <= '\u30FF') ||
                (c >= '\uAC00' && c <= '\uD7AF'))
            {
                return true;
            }
        }
        return false;
    }
}
