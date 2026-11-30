using System.Numerics;
using Afterlight.Core;
using Afterlight.Rendering.Text;
using Vortice.Direct2D1;
using Vortice.DirectWrite;
using Vortice.Mathematics;

namespace Afterlight.Rendering.Scenes.NativeFamily;

/// <summary>
/// Shared helper utilities for the Native Design scene family (<c>NativeDesignMoney</c>,
/// <c>NativeDesignMap</c>, <c>NativeDesignNotifications</c>): word-by-word DirectWrite reveal
/// with zero baseline/width jitter, UTF-16 word span mapping, and smooth easing functions.
/// </summary>
internal static class NativeFamilyTextRenderer
{
    internal readonly record struct WordSpan(
        string Text,
        double StartSeconds,
        double EndSeconds,
        int Utf16Start,
        int Utf16Length,
        int Utf16End);

    public static (string NormalizedText, List<WordSpan> Spans) BuildWordSpans(
        string? rawLineText,
        IReadOnlyList<LyricWord> words,
        double lineStart,
        double lineEnd)
    {
        if (words.Count == 0)
        {
            string clean = (rawLineText ?? string.Empty).Trim();
            List<WordSpan> single = [];
            if (clean.Length > 0)
            {
                single.Add(new WordSpan(clean, lineStart, lineEnd, 0, clean.Length, clean.Length));
            }
            return (clean, single);
        }

        string sourceText = rawLineText ?? string.Empty;
        List<WordSpan> mapped = new(words.Count);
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
            mapped.Add(new WordSpan(w.Text, w.StartSeconds, w.EndSeconds, found, w.Text.Length, end));
            searchPos = end;
        }

        if (allMatched && mapped.Count > 0)
        {
            return (sourceText, mapped);
        }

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
            mapped.Add(new WordSpan(w.Text, w.StartSeconds, w.EndSeconds, start, w.Text.Length, end));
        }

        return (sb.ToString(), mapped);
    }

    public static void DrawTimedText(
        ID2D1DeviceContext context,
        IDWriteTextLayout layout,
        string fullText,
        IReadOnlyList<WordSpan> words,
        Vector2 textOrigin,
        RgbaColor settledColor,
        RgbaColor activeColor,
        RgbaColor unrevealedColor,
        float baseAlpha,
        double timeSeconds,
        bool reducedMotion)
    {
        if (string.IsNullOrEmpty(fullText) || words.Count == 0 || baseAlpha <= 0.004f)
        {
            return;
        }

        // Optional subtle pre-placeholder ghost text if unrevealedColor.A > 0
        if (unrevealedColor.A > 0.004f)
        {
            using ID2D1SolidColorBrush ghostBrush = context.CreateSolidColorBrush(unrevealedColor.ToColor4(baseAlpha));
            context.DrawTextLayout(textOrigin, layout, ghostBrush, DrawTextOptions.EnableColorFont);
        }

        WordSpan lastWord = words[^1];
        double lastRevDur = ComputeWordRevealDuration(lastWord, reducedMotion);
        if (timeSeconds >= lastWord.EndSeconds + 0.12 && timeSeconds >= lastWord.StartSeconds + lastRevDur + 0.05)
        {
            using ID2D1SolidColorBrush fullBrush = context.CreateSolidColorBrush(settledColor.ToColor4(baseAlpha));
            context.DrawTextLayout(textOrigin, layout, fullBrush, DrawTextOptions.EnableColorFont);
            return;
        }

        int settledCount = 0;
        for (int i = 0; i < words.Count; i++)
        {
            WordSpan w = words[i];
            double revDur = ComputeWordRevealDuration(w, reducedMotion);
            bool isRevealed = timeSeconds >= w.StartSeconds + revDur;
            bool isPastActive = (i + 1 < words.Count && timeSeconds >= words[i + 1].StartSeconds + 0.08)
                || (timeSeconds >= w.EndSeconds + 0.12);
            if (isRevealed && isPastActive)
            {
                settledCount = i + 1;
            }
            else
            {
                break;
            }
        }

        if (settledCount > 0)
        {
            int settledEndUtf16 = words[settledCount - 1].Utf16End;
            IReadOnlyList<TextSpanBounds> prefixSpans = TextLayoutCache.HitTestRange(layout, 0, settledEndUtf16);
            using ID2D1SolidColorBrush settledBrush = context.CreateSolidColorBrush(settledColor.ToColor4(baseAlpha));
            DrawClippedSpans(context, layout, textOrigin, fullText, 0, settledEndUtf16, prefixSpans, settledBrush);
        }

        for (int i = settledCount; i < words.Count; i++)
        {
            WordSpan w = words[i];
            if (timeSeconds < w.StartSeconds)
            {
                break;
            }

            double revDur = ComputeWordRevealDuration(w, reducedMotion);
            float wordAlpha = reducedMotion
                ? 1f
                : SmoothStep01((float)((timeSeconds - w.StartSeconds) / revDur));

            if (wordAlpha <= 0.004f)
            {
                continue;
            }

            float activeMix = timeSeconds <= w.EndSeconds
                ? wordAlpha
                : 1f - SmoothStep01((float)((timeSeconds - w.EndSeconds) / 0.12));

            RgbaColor wordCol = RgbaColor.Lerp(settledColor, activeColor, activeMix);
            using ID2D1SolidColorBrush wordBrush = context.CreateSolidColorBrush(wordCol.ToColor4(baseAlpha * wordAlpha));

            IReadOnlyList<TextSpanBounds> spans = TextLayoutCache.HitTestRange(layout, w.Utf16Start, w.Utf16Length);
            DrawClippedSpans(context, layout, textOrigin, fullText, w.Utf16Start, w.Utf16End, spans, wordBrush);
        }
    }

    private static void DrawClippedSpans(
        ID2D1DeviceContext context,
        IDWriteTextLayout layout,
        Vector2 textOrigin,
        string fullText,
        int utf16Start,
        int utf16End,
        IReadOnlyList<TextSpanBounds> spans,
        ID2D1SolidColorBrush brush)
    {
        if (spans.Count == 0)
        {
            return;
        }

        float padLeft = (utf16Start == 0 || char.IsWhiteSpace(fullText[utf16Start - 1])) ? 2.5f : 0f;
        float padRight = (utf16End >= fullText.Length || char.IsWhiteSpace(fullText[utf16End])) ? 2.5f : 0f;
        const float padY = 4.0f;

        for (int s = 0; s < spans.Count; s++)
        {
            TextSpanBounds b = spans[s];
            if (b.WidthDip <= 0.01f || b.HeightDip <= 0.01f)
            {
                continue;
            }

            Rect clip = new(
                textOrigin.X + b.XDip - padLeft,
                textOrigin.Y + b.YDip - padY,
                b.WidthDip + padLeft + padRight,
                b.HeightDip + padY * 2f);

            context.PushAxisAlignedClip(clip, AntialiasMode.PerPrimitive);
            context.DrawTextLayout(textOrigin, layout, brush, DrawTextOptions.EnableColorFont);
            context.PopAxisAlignedClip();
        }
    }

    public static double ComputeWordRevealDuration(WordSpan w, bool reducedMotion)
    {
        if (reducedMotion)
        {
            return 0.001;
        }

        double wordDur = Math.Max(0.04, w.EndSeconds - w.StartSeconds);
        return Math.Clamp(wordDur * 0.28, 0.045, 0.105);
    }

    public static string ResolveFontFamily(string? requested) =>
        string.IsNullOrWhiteSpace(requested) ? TextLayoutCache.DefaultFontFamily : requested.Trim();

    public static float SmoothStep01(float x)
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

    private static bool NeedsSpaceBetween(char prev, char next)
    {
        if (char.IsWhiteSpace(prev) || char.IsWhiteSpace(next))
        {
            return false;
        }
        return !(IsCjk(prev) && IsCjk(next));
    }

    private static bool IsCjk(char c) =>
        (c >= '\u3040' && c <= '\u30FF') ||
        (c >= '\u3400' && c <= '\u9FFF') ||
        (c >= '\uF900' && c <= '\uFAFF') ||
        (c >= '\uAC00' && c <= '\uD7AF');
}
