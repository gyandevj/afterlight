using System.Numerics;
using Afterlight.Core;
using Afterlight.Rendering.Scenes.Shared;
using Afterlight.Rendering.Text;
using Vortice.Direct2D1;
using Vortice.DirectWrite;
using Vortice.Mathematics;

namespace Afterlight.Rendering.Scenes.Classic;

/// <summary>
/// Codestyle scene renderer (<see cref="StyleId.Codestyle"/>):
/// Turns the current phrase into a few lines of syntax-highlighted pseudo-code using a monospace typeface.
/// Preserves sung word order and readable words with sparse punctuation, indentation, thoughtful syntax colors,
/// grapheme-by-grapheme reveal within the active timed word, and a blinking red caret that waits during long holds.
/// Avoids terminal chrome and fake logs.
/// </summary>
public sealed class CodestyleSceneRenderer : ISceneRenderer
{
    internal const string MonospaceFontFamily = "Consolas";

    public StyleId StyleId => StyleId.Codestyle;
    public string DisplayName => "Codestyle";
    public string FamilyName => "Classic";
    public string Description => "Highlighted monospace pseudo-code with grapheme-timed reveal, sparse punctuation, and a blinking red caret.";
    public bool PreservesCuratedPalette => false;

    public void Render(
        ID2D1DeviceContext context,
        IDWriteFactory writeFactory,
        TextLayoutCache textCache,
        in SceneFrameState state)
    {
        RenderCodeBlock(context, textCache, in state, showVisualGutter: false);
    }

    internal static void RenderCodeBlock(
        ID2D1DeviceContext context,
        TextLayoutCache textCache,
        in SceneFrameState state,
        bool showVisualGutter)
    {
        if (ClassicSceneTimingHelper.ShouldSkipRender(in state) ||
            !ClassicSceneTimingHelper.TryResolveActivePhrase(in state, out ClassicPhraseView phrase))
        {
            return;
        }

        textCache.SyncFrameContext(state.DpiScale, state.FontFamilyName);

        float w = state.WidthDip;
        float h = state.HeightDip;
        float textScale = Math.Clamp(state.TextSizeScale, 0.5f, 2.2f);
        // Enforce a legible minimum floor (>= 16 DIP) even at the smallest text-size setting
        float fontSize = Math.Clamp(h * 0.036f * textScale, 16f, 64f);
        float linePitch = fontSize * 1.62f;
        float indentStep = fontSize * 1.75f;

        IReadOnlyList<CodeRowPlan> rows = BuildPseudoCodeRows(phrase.Words);
        if (rows.Count == 0)
        {
            return;
        }

        float maxRowWidthAllowed = w * 0.72f;
        float estimatedBlockWidth = MeasureMaxCodeRowWidth(textCache, rows, fontSize, indentStep);
        if (estimatedBlockWidth > maxRowWidthAllowed && estimatedBlockWidth > 1f)
        {
            float shrink = Math.Max(15f / fontSize, maxRowWidthAllowed / estimatedBlockWidth);
            fontSize = Math.Max(15f, fontSize * shrink);
            linePitch = fontSize * 1.62f;
            indentStep = fontSize * 1.72f;
            estimatedBlockWidth = MeasureMaxCodeRowWidth(textCache, rows, fontSize, indentStep);
        }

        float gutterWidth = showVisualGutter ? Math.Max(36f, fontSize * 1.48f) : 0f;
        float gutterGap = showVisualGutter ? Math.Max(16f, fontSize * 0.65f) : 0f;
        float totalBlockWidth = gutterWidth + gutterGap + Math.Max(fontSize * 10f, estimatedBlockWidth);
        float totalBlockHeight = rows.Count * linePitch;

        float blockLeftX = Math.Max(w * 0.10f, (w - totalBlockWidth) * 0.5f);
        float codeOriginX = blockLeftX + gutterWidth + gutterGap;
        float blockTopY = (h - totalBlockHeight) * 0.5f;

        float alpha = phrase.PhraseFadeAlpha;

        // Thoughtful syntax palette harmonized with user palette
        RgbaColor keywordColor = RgbaColor.Lerp(RgbaColor.FromHex("#C792EA"), state.Palette.Highlight, 0.35f);
        RgbaColor callColor = RgbaColor.Lerp(RgbaColor.FromHex("#82AAFF"), state.Palette.PrimaryText, 0.22f);
        RgbaColor stringLitColor = RgbaColor.Lerp(RgbaColor.FromHex("#ECC48D"), state.Palette.PrimaryText, 0.30f);
        RgbaColor identColor = state.Palette.PrimaryText;
        RgbaColor punctColor = RgbaColor.Lerp(RgbaColor.FromHex("#636D83"), state.Palette.SecondaryText, 0.45f);
        RgbaColor caretRed = RgbaColor.FromHex("#FF4A5A");

        if (showVisualGutter)
        {
            float ruleX = blockLeftX + gutterWidth + gutterGap * 0.42f;
            using ID2D1SolidColorBrush guideBrush = context.CreateSolidColorBrush(punctColor.ToColor4(0.32f * alpha));
            context.DrawLine(
                new Vector2(ruleX, blockTopY - fontSize * 0.25f),
                new Vector2(ruleX, blockTopY + totalBlockHeight + fontSize * 0.15f),
                guideBrush,
                1.0f);
        }

        double t = state.TimeSeconds;
        int activeWordIdx = phrase.ActiveWordIndex;
        Vector2? caretPosition = null;
        float caretHeight = fontSize * 1.18f;
        bool isCaretWaitingHold = false;

        for (int rIdx = 0; rIdx < rows.Count; rIdx++)
        {
            CodeRowPlan row = rows[rIdx];
            float rowTopY = blockTopY + rIdx * linePitch;
            float cursorX = codeOriginX + row.IndentLevel * indentStep;

            bool rowStarted = activeWordIdx >= row.FirstWordIndex;
            bool rowContainsActive = activeWordIdx >= row.FirstWordIndex && activeWordIdx <= row.LastWordIndex;

            if (showVisualGutter && row.GutterIcon != SemanticIconKind.None)
            {
                float iconAlpha = rowStarted
                    ? (rowContainsActive ? 1.0f : 0.62f)
                    : 0.20f;
                RgbaColor iconTone = rowContainsActive ? state.Palette.Highlight : callColor;
                float iconSize = Math.Max(18f, fontSize * 0.88f);
                Vector2 iconCenter = new(blockLeftX + gutterWidth * 0.5f, rowTopY + fontSize * 0.58f);

                IconDictionary.DrawIcon(
                    context,
                    row.GutterIcon,
                    iconCenter,
                    iconSize,
                    iconTone.ToColor4(iconAlpha * alpha),
                    strokeWidthDip: Math.Max(1.5f, fontSize * 0.062f),
                    drawSubtleFrame: rowContainsActive);
            }

            if (!rowStarted)
            {
                continue;
            }

            for (int tIdx = 0; tIdx < row.Tokens.Count; tIdx++)
            {
                CodeToken token = row.Tokens[tIdx];

                if (token.WordIndex > activeWordIdx)
                {
                    break;
                }

                string displayStr = token.Text;
                bool isActiveWordToken = token.IsSungWord && token.WordIndex == activeWordIdx;

                if (isActiveWordToken)
                {
                    ClassicWordCue word = phrase.Words[token.WordIndex];
                    double elapsed = Math.Max(0.0, t - word.StartSeconds);
                    double wordDur = Math.Max(0.05, word.EndSeconds - word.StartSeconds);

                    // Type graphemes crisply over the initial portion of the cue, then let the caret wait during holds
                    int[] clusters = System.Globalization.StringInfo.ParseCombiningCharacters(word.Text);
                    int clusterCount = Math.Max(1, clusters.Length);
                    double typingWindow = state.ReducedMotion
                        ? 0.01
                        : Math.Min(wordDur * 0.68, Math.Max(0.07, clusterCount * 0.058));

                    float typeProgress = (float)Math.Clamp(elapsed / Math.Max(0.01, typingWindow), 0.0, 1.0);
                    (string revealedPrefix, _, _) = ClassicSceneTimingHelper.SliceGraphemes(word.Text, typeProgress);
                    displayStr = revealedPrefix;
                    isCaretWaitingHold = typeProgress >= 0.999f;
                }
                else if (!token.IsSungWord && token.AfterWordIndex == activeWordIdx)
                {
                    // Trailing punctuation after the active word appears only once all graphemes of the active word have typed
                    ClassicWordCue word = phrase.Words[activeWordIdx];
                    double elapsed = Math.Max(0.0, t - word.StartSeconds);
                    double wordDur = Math.Max(0.05, word.EndSeconds - word.StartSeconds);
                    int clusterCount = Math.Max(1, System.Globalization.StringInfo.ParseCombiningCharacters(word.Text).Length);
                    double typingWindow = state.ReducedMotion
                        ? 0.01
                        : Math.Min(wordDur * 0.68, Math.Max(0.07, clusterCount * 0.058));

                    if (elapsed < typingWindow)
                    {
                        break;
                    }
                }

                if (displayStr.Length == 0)
                {
                    if (isActiveWordToken)
                    {
                        caretPosition = new Vector2(cursorX, rowTopY);
                    }
                    continue;
                }

                (IDWriteTextLayout layout, TextMeasurement metrics) = textCache.GetMeasuredLayout(
                    displayStr,
                    MonospaceFontFamily,
                    fontSize,
                    maxWidthDip: 4096f,
                    maxHeightDip: 512f,
                    fontWeight: token.Role is SyntaxRole.Keyword or SyntaxRole.FunctionCall ? FontWeight.SemiBold : FontWeight.Regular,
                    wordWrapping: WordWrapping.NoWrap);

                RgbaColor roleColor = token.Role switch
                {
                    SyntaxRole.Keyword => keywordColor,
                    SyntaxRole.FunctionCall => callColor,
                    SyntaxRole.StringLiteral => stringLitColor,
                    SyntaxRole.Punctuation => punctColor,
                    _ => identColor
                };

                float tokenAlpha = (token.WordIndex < activeWordIdx && token.IsSungWord) ? 0.88f : 1.0f;
                using (ID2D1SolidColorBrush brush = context.CreateSolidColorBrush(roleColor.ToColor4(tokenAlpha * alpha)))
                {
                    context.DrawTextLayout(new Vector2(cursorX, rowTopY), layout, brush, DrawTextOptions.EnableColorFont);
                }

                cursorX += metrics.WidthIncludingTrailingWhitespaceDip;
                caretHeight = metrics.HeightDip;

                if (isActiveWordToken)
                {
                    caretPosition = new Vector2(cursorX + fontSize * 0.06f, rowTopY);
                }
            }
        }

        // Draw blinking red caret (#FF4A5A): solid while typing, smoothly blinking while waiting during holds, frozen on Pause
        if (caretPosition.HasValue)
        {
            float blinkAlpha = 1f;
            if (isCaretWaitingHold && !state.ReducedMotion && !state.IsPaused)
            {
                // ~1.1 Hz smooth square-ish pulse during hold
                float wave = MathF.Sin((float)(t * Math.PI * 2.2));
                blinkAlpha = Math.Clamp(0.55f + 0.65f * wave, 0.14f, 1.0f);
            }

            Vector2 cp = caretPosition.Value;
            float caretW = Math.Max(2.2f, fontSize * 0.095f);
            float caretH = Math.Max(fontSize * 1.04f, caretHeight * 0.92f);
            Rect caretRect = new(cp.X, cp.Y + caretHeight * 0.06f, caretW, caretH);

            // Soft red glow around caret
            using (ID2D1SolidColorBrush glowBrush = context.CreateSolidColorBrush(caretRed.ToColor4(0.22f * blinkAlpha * alpha)))
            {
                Rect glowRect = new(caretRect.X - 2.5f, caretRect.Y - 2f, caretRect.Width + 5f, caretRect.Height + 4f);
                ClassicSceneTimingHelper.FillRoundedBox(context, glowRect, 2f, glowBrush);
            }

            using (ID2D1SolidColorBrush caretBrush = context.CreateSolidColorBrush(caretRed.ToColor4(blinkAlpha * alpha)))
            {
                ClassicSceneTimingHelper.FillRoundedBox(context, caretRect, 1.2f, caretBrush);
            }
        }
    }

    private static float MeasureMaxCodeRowWidth(
        TextLayoutCache textCache,
        IReadOnlyList<CodeRowPlan> rows,
        float fontSize,
        float indentStep)
    {
        float maxW = 0f;
        for (int i = 0; i < rows.Count; i++)
        {
            CodeRowPlan r = rows[i];
            string fullRowText = string.Concat(r.Tokens.Select(tok => tok.Text));
            (_, TextMeasurement m) = textCache.GetMeasuredLayout(
                fullRowText,
                MonospaceFontFamily,
                fontSize,
                maxWidthDip: 8192f,
                maxHeightDip: 512f,
                fontWeight: FontWeight.SemiBold,
                wordWrapping: WordWrapping.NoWrap);

            float w = r.IndentLevel * indentStep + m.WidthIncludingTrailingWhitespaceDip + fontSize * 0.8f;
            if (w > maxW)
            {
                maxW = w;
            }
        }
        return maxW;
    }

    /// <summary>
    /// Formats the phrase's sung words in exact sung order into 1-4 indented lines of expressive pseudo-code
    /// with sparse punctuation and semantic gutter icon assignments.
    /// </summary>
    private static IReadOnlyList<CodeRowPlan> BuildPseudoCodeRows(IReadOnlyList<ClassicWordCue> words)
    {
        int n = words.Count;
        if (n == 0)
        {
            return [];
        }

        // Partition indices into natural 2-3 word pseudo-code clauses while strictly preserving word order 0..n-1
        List<(int Start, int Count, int Indent)> clauses = [];
        if (n == 1)
        {
            clauses.Add((0, 1, 0));
        }
        else if (n <= 3)
        {
            clauses.Add((0, 1, 0));
            clauses.Add((1, n - 1, 1));
        }
        else if (n <= 6)
        {
            clauses.Add((0, 2, 0));
            int mid = Math.Min(2, n - 2);
            clauses.Add((2, mid, 1));
            if (2 + mid < n)
            {
                clauses.Add((2 + mid, n - (2 + mid), 1));
            }
        }
        else
        {
            clauses.Add((0, 2, 0));
            int idx = 2;
            int indent = 1;
            while (idx < n)
            {
                int rem = n - idx;
                int take = rem <= 3 ? rem : 2;
                clauses.Add((idx, take, indent));
                idx += take;
                indent = Math.Min(2, indent + 1);
            }
        }

        List<CodeRowPlan> rows = new(clauses.Count);
        for (int cIdx = 0; cIdx < clauses.Count; cIdx++)
        {
            (int start, int count, int indent) = clauses[cIdx];
            int end = start + count - 1;
            bool isFirstRow = cIdx == 0;
            bool isLastRow = cIdx == clauses.Count - 1;

            List<CodeToken> tokens = [];
            SemanticIconKind rowIcon = SemanticIconKind.None;

            for (int i = start; i <= end; i++)
            {
                if (words[i].Icon != SemanticIconKind.None && rowIcon == SemanticIconKind.None)
                {
                    rowIcon = words[i].Icon;
                }
            }
            if (rowIcon == SemanticIconKind.None && isFirstRow)
            {
                rowIcon = SemanticIconKind.SparkStar;
            }

            if (isFirstRow)
            {
                if (count == 1)
                {
                    tokens.Add(new CodeToken(words[start].Text, SyntaxRole.FunctionCall, true, start, start));
                    tokens.Add(new CodeToken(n > 1 ? "(" : "()", SyntaxRole.Punctuation, false, start, start));
                }
                else
                {
                    // e.g. "We.fold(" or "Meet(me,"
                    tokens.Add(new CodeToken(words[start].Text, ClassifyWordRole(words[start].Text, 0), true, start, start));
                    tokens.Add(new CodeToken(".", SyntaxRole.Punctuation, false, start, start));
                    tokens.Add(new CodeToken(words[start + 1].Text, SyntaxRole.FunctionCall, true, start + 1, start + 1));
                    tokens.Add(new CodeToken("(", SyntaxRole.Punctuation, false, start + 1, start + 1));
                }
            }
            else
            {
                for (int i = start; i <= end; i++)
                {
                    int localIdx = i - start;
                    bool isQuoteClause = isLastRow && count >= 2;

                    if (isQuoteClause && localIdx == 0)
                    {
                        tokens.Add(new CodeToken("\"", SyntaxRole.Punctuation, false, i, i - 1));
                    }

                    SyntaxRole role = isQuoteClause
                        ? SyntaxRole.StringLiteral
                        : ClassifyWordRole(words[i].Text, localIdx);

                    tokens.Add(new CodeToken(words[i].Text, role, true, i, i));

                    if (i < end)
                    {
                        string sep = (!isQuoteClause && localIdx == 0 && count == 2) ? " => " : " ";
                        tokens.Add(new CodeToken(sep, SyntaxRole.Punctuation, false, i, i));
                    }
                    else if (isQuoteClause)
                    {
                        tokens.Add(new CodeToken("\"", SyntaxRole.Punctuation, false, i, i));
                    }
                }

                if (!isLastRow)
                {
                    tokens.Add(new CodeToken(",", SyntaxRole.Punctuation, false, end, end));
                }
                else if (clauses.Count > 1)
                {
                    tokens.Add(new CodeToken(")", SyntaxRole.Punctuation, false, end, end));
                }
            }

            rows.Add(new CodeRowPlan(indent, start, end, rowIcon, tokens));
        }

        return rows;
    }

    private static SyntaxRole ClassifyWordRole(string word, int posInClause)
    {
        if (word.Length <= 3 && posInClause == 0)
        {
            return SyntaxRole.Keyword;
        }
        return posInClause == 0 ? SyntaxRole.FunctionCall : SyntaxRole.Identifier;
    }

    private enum SyntaxRole
    {
        Keyword,
        FunctionCall,
        Identifier,
        StringLiteral,
        Punctuation
    }

    private readonly record struct CodeToken(
        string Text,
        SyntaxRole Role,
        bool IsSungWord,
        int WordIndex,
        int AfterWordIndex);

    private sealed record CodeRowPlan(
        int IndentLevel,
        int FirstWordIndex,
        int LastWordIndex,
        SemanticIconKind GutterIcon,
        IReadOnlyList<CodeToken> Tokens);
}
