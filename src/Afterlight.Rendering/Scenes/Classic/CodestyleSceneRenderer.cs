using System.Globalization;
using System.Numerics;
using Afterlight.Core;
using Afterlight.Core.Color;
using Afterlight.Core.Motion;
using Afterlight.Rendering.Icons;
using Afterlight.Rendering.Scenes.Shared;
using Afterlight.Rendering.Text;
using Vortice.Direct2D1;
using Vortice.Direct2D1.Effects;
using Vortice.DirectWrite;
using Vortice.DXGI;
using Vortice.Mathematics;
using Vortice.WIC;

namespace Afterlight.Rendering.Scenes.Classic;

/// <summary>
/// Shared cinematic code-editor core for S5 Codestyle and S6 Codestyle Visual (Bible S5/S6 — Iteration 3).
/// - IDE ghost-autocomplete preview of untyped word remainder + closing quote ahead of the red block caret
///   so freeze-frames never show truncated mid-word fragments while preserving live character-by-character typing.
/// - True hardware GaussianBlur DoF on P0 ghost lines via isolated secondary ID2D1DeviceContext (100% deterministic!)
///   with smooth top/bottom vertical alpha fade (zero half-sliced top ghost lines, zero stippling).
/// - Contiguous line numbers with zero skipped gaps, always-closed blocks (including K03 & K12), feathered
///   active-line aura, subtle keyword glow, bold K05 & K10 full-height Compile Sweep, K04 build tension,
///   calm K09 breakdown, and dimmed K12 outro with closing `}` + fading caret.
/// - S6 adds centered section-responsive frosted obsidian glass card with directional 1px specular rim,
///   visible outer dual-blob reactive aurora, diverse Fluent 3D gutter icons, and semantic micro-tag inline hint chips.
/// </summary>
internal sealed class CodestyleSceneCore : IDisposable
{
    internal const string CodeFontFamily = "JetBrains Mono";
    internal const string GutterFontFamily = "Space Grotesk";

    private static readonly SpringPreset ScrollSpring = new(260f, 30f);
    private static readonly SpringPreset ChipPopSpring = new(420f, 18f);

    private readonly RichIconRenderer _iconRenderer = new();
    private readonly GradientStop[] _stopScratch3 = new GradientStop[3];
    private readonly GradientStop[] _stopScratch4 = new GradientStop[4];
    private readonly CodestyleLinePlan[] _visibleRowsScratch = new CodestyleLinePlan[16];

    private ID2D1SolidColorBrush? _brush;
    private ID2D1DeviceContext? _p0Ctx;
    private ID2D1Bitmap1? _p0Bmp;
    private GaussianBlur? _p0Blur;
    private IntPtr _cachedDevicePtr;
    private int _p0W;
    private int _p0H;

    private SnippetCacheKey _cachedKey;
    private CodestyleSnippetPlan? _cachedSnippet;
    private bool _disposed;

    public IconVisualStyle IconStyle { get; set; } = IconVisualStyle.Fluent3D;
    public IWICImagingFactory? WicFactory { get; set; }

    public void Render(
        ID2D1DeviceContext context,
        TextLayoutCache textCache,
        in SceneFrameState state,
        StyleId styleId,
        bool visualMode)
    {
        if (ClassicSceneTimingHelper.ShouldSkipRender(in state))
        {
            return;
        }

        textCache.SyncFrameContext(state.DpiScale, state.FontFamilyName);
        EnsureDeviceResources(context);

        float w = state.WidthDip;
        float h = state.HeightDip;
        double t = state.TimeSeconds;
        uint songSeed = SeedHelper.ComputeSongSeed(state.Document.TrackId, state.DeterministicSeed);

        if (!ClassicSceneTimingHelper.TryResolveActivePhrase(in state, out ClassicPhraseView phrase))
        {
            if (state.Document.Precision == TimingPrecision.WordVerified &&
                state.Document.Lines.Count > 0 &&
                t >= 0.0 &&
                t < state.Document.Lines[0].StartSeconds)
            {
                RenderIntroEditor(context, textCache, in state, styleId, songSeed, visualMode);
            }
            return;
        }

        ScenePalette basePal = state.ResolvedPalette ?? OklchColorEngine.FromPreset(state.Palette, styleId, phrase.LineIndex, songSeed);
        ScenePalette pal = ApplyCodestyleOklchEvolution(basePal, state.Section, phrase.LineIndex, state.DropIntensity);
        CameraState cam = CameraRig.Evaluate(songSeed, phrase.LineIndex, in state);
        CodestyleSnippetPlan snippet = GetOrBuildSnippet(state.Document, in phrase, songSeed, state.Section);
        IReadOnlyList<CodestyleLinePlan> allLines = snippet.Lines;
        if (allLines.Count == 0) return;

        bool isBreakdown = state.Section == SongSection.Bridge;
        bool isOutro = state.Section == SongSection.Outro;
        bool isBuild = state.Section == SongSection.PreChorus;
        float dropBoost = state.DropIntensity;
        float buildTighten = isBuild ? MotionMath.Ease(state.SectionProgress, EasingKind.SineInOut) : 0f;

        // Genuine outro dimming on K12 while keeping >= 65% contrast + warm fading caret!
        float outroDim = isOutro ? (0.72f - 0.12f * MotionMath.Ease(state.SectionProgress, EasingKind.SineInOut)) : 1.0f;
        float alpha = phrase.PhraseFadeAlpha * cam.BrightnessScale * outroDim;
        if (alpha <= 0.01f) return;

        // Build contiguous visible row list (header + started body rows + closing brace) -> ZERO skipped line numbers!
        int activeWordIdx = phrase.ActiveWordIndex;
        int visibleCount = 0;
        int activeVisIdx = 0;
        for (int i = 0; i < allLines.Count && visibleCount < _visibleRowsScratch.Length; i++)
        {
            CodestyleLinePlan row = allLines[i];
            bool include = row.IsDecorative || activeWordIdx >= row.FirstWordIndex;
            if (!include) continue;
            if (!row.IsDecorative && activeWordIdx >= row.FirstWordIndex && activeWordIdx <= row.LastWordIndex)
            {
                activeVisIdx = visibleCount;
            }
            _visibleRowsScratch[visibleCount++] = row;
        }
        if (visibleCount == 0) return;

        // Section-responsive centered framing (K09 compact calm card, K12 recessed outro card, K02-K11 wide hero frame)
        float frameWFrac = visualMode
            ? (isBreakdown ? 0.66f : (isOutro ? 0.74f : 0.83f))
            : (isBreakdown ? 0.68f : 0.84f);
        float frameHFrac = visualMode
            ? (isBreakdown ? 0.44f : (isOutro ? 0.58f : 0.74f))
            : (isBreakdown ? 0.48f : 0.78f);

        float frameW = w * frameWFrac;
        float frameH = h * frameHFrac;
        float frameLeft = Math.Clamp((w - frameW) * 0.5f + cam.PanXDip * 0.40f + cam.ShakeXDip * 0.45f, w * 0.06f, w - frameW - w * 0.06f);
        float frameTop = Math.Clamp((h - frameH) * 0.5f + cam.PanYDip * 0.40f + cam.ShakeYDip * 0.45f, h * 0.08f, h - frameH - h * 0.08f);
        Rect frameRect = new(frameLeft, frameTop, frameW, frameH);

        float titleBarH = visualMode ? MathF.Max(22f, h * 0.044f) : 0f;
        Rect bodyRect = new(
            frameRect.Left + 2f,
            frameRect.Top + titleBarH + 2f,
            frameRect.Width - 4f,
            MathF.Max(40f, frameRect.Height - titleBarH - 4f));

        // =========================================================================
        // Backdrop: S6 visible outer dual-blob reactive aurora + frosted glass card
        //           S5 subtle deep #05060C Obsidian Aurora depth wash
        // =========================================================================
        if (visualMode)
        {
            DrawReactiveAuroraBackdrop(context, w, h, frameRect, t, pal, alpha, dropBoost, buildTighten, state.Beat, isBreakdown, state.ReducedMotion);
            DrawFloatingFrostedCodeFrame(context, textCache, frameRect, titleBarH, snippet.TemplateTag, pal, alpha, dropBoost, buildTighten);
        }
        else
        {
            DrawSubtleObsidianDepthWash(context, w, h, pal, alpha, dropBoost, buildTighten, isBreakdown);
        }

        // Typography sizing: active lyrics at 5.8-6.6% display height (Bible S5: 4.5-7%), boilerplate 0.76x subordinate!
        float textScale = Math.Clamp(state.TextSizeScale > 0.05f ? state.TextSizeScale : 1f, 0.55f, 1.85f);
        float lyricFontSize = Math.Clamp(h * (isBreakdown ? 0.064f : 0.060f) * textScale, h * 0.048f, h * 0.070f);
        float scaffoldFontSize = lyricFontSize * 0.76f;
        float linePitch = lyricFontSize * 1.54f;
        float indentStep = lyricFontSize * 1.12f;

        float padLeft = bodyRect.Width * 0.036f;
        float minimapW = MathF.Max(20f, bodyRect.Width * 0.048f);
        float minimapRightPad = MathF.Max(12f, bodyRect.Width * 0.026f);
        float minimapLeftX = bodyRect.Right - minimapRightPad - minimapW;
        float iconGutterW = visualMode ? lyricFontSize * 1.38f : 0f;
        float lineNumW = lyricFontSize * 1.58f;
        float hintChipReserve = visualMode ? lyricFontSize * 3.15f : lyricFontSize * 0.70f;

        float codeOriginX = bodyRect.Left + padLeft + iconGutterW + lineNumW + lyricFontSize * 0.28f;
        float maxCodeW = MathF.Max(bodyRect.Width * 0.40f, (minimapLeftX - bodyRect.Width * 0.022f) - codeOriginX - hintChipReserve);

        float maxMeasuredW = MeasureMaxLineWidth(textCache, _visibleRowsScratch, visibleCount, lyricFontSize, scaffoldFontSize, indentStep);
        if (maxMeasuredW > maxCodeW && maxMeasuredW > 1f)
        {
            float shrink = MathF.Max(0.72f, maxCodeW / maxMeasuredW);
            lyricFontSize = MathF.Max(h * 0.044f, lyricFontSize * shrink);
            scaffoldFontSize = lyricFontSize * 0.76f;
            linePitch = lyricFontSize * 1.54f;
            indentStep = lyricFontSize * 1.08f;
            iconGutterW = visualMode ? lyricFontSize * 1.38f : 0f;
            lineNumW = lyricFontSize * 1.58f;
            hintChipReserve = visualMode ? lyricFontSize * 3.15f : lyricFontSize * 0.70f;
            codeOriginX = bodyRect.Left + padLeft + iconGutterW + lineNumW + lyricFontSize * 0.28f;
            maxCodeW = MathF.Max(bodyRect.Width * 0.40f, (minimapLeftX - bodyRect.Width * 0.022f) - codeOriginX - hintChipReserve);
        }

        float iconColCenterX = bodyRect.Left + padLeft + iconGutterW * 0.46f;
        float gutterRuleX = bodyRect.Left + padLeft + iconGutterW + lineNumW - lyricFontSize * 0.22f;

        float smoothActiveRow = EvaluateSmoothActiveRow(_visibleRowsScratch, visibleCount, phrase.Words, activeVisIdx, t, state.ReducedMotion);
        float viewportCenterY = bodyRect.Top + bodyRect.Height * 0.50f;
        float baseBlockTopY = viewportCenterY - (smoothActiveRow + 0.5f) * linePitch;
        if (visibleCount <= 5)
        {
            float centeredTop = viewportCenterY - (visibleCount * linePitch) * 0.5f;
            baseBlockTopY = centeredTop * 0.68f + baseBlockTopY * 0.32f;
        }

        SyntaxColors colors = BuildObsidianAuroraPalette(pal);

        // =========================================================================
        // STRICT INTEGER-SNAPPED CLIP INSIDE CODE BODY (zero overflow or edge clip!)
        // =========================================================================
        Rect snappedClip = new(
            MathF.Floor(bodyRect.Left),
            MathF.Floor(bodyRect.Top),
            MathF.Ceiling(bodyRect.Width),
            MathF.Ceiling(bodyRect.Height));
        context.PushAxisAlignedClip(snappedClip, AntialiasMode.Aliased);
        try
        {
            // Subtle camera push on drops (+5%) and builds (+2.5%)
            Matrix3x2 prevTransform = context.Transform;
            if (!state.ReducedMotion && (dropBoost > 0.04f || buildTighten > 0.05f))
            {
                float punch = 1.0f + 0.050f * dropBoost + 0.024f * buildTighten;
                Vector2 zoomCenter = new(bodyRect.Left + bodyRect.Width * 0.44f, viewportCenterY);
                context.Transform = Matrix3x2.CreateScale(punch, punch, zoomCenter) * prevTransform;
            }

            // =====================================================================
            // P0: True Hardware Gaussian-Blurred Distant Lines with Vertical Edge Fade
            // =====================================================================
            if (!isBreakdown && (snippet.GhostAboveLines.Count > 0 || snippet.GhostBelowLines.Count > 0))
            {
                DrawBlurredP0GhostLines(
                    context, textCache, bodyRect,
                    snippet.GhostAboveLines, snippet.GhostBelowLines,
                    codeOriginX, baseBlockTopY, visibleCount, linePitch,
                    scaffoldFontSize * 0.90f, MathF.Min(maxCodeW, w * 0.52f), h, pal,
                    isOutro ? alpha * 0.55f : alpha);
            }

            // Subtle vertical gutter hairline
            _brush!.Color = new Color4(colors.Punctuation.R, colors.Punctuation.G, colors.Punctuation.B, (visualMode ? 0.28f : 0.24f) * alpha);
            context.DrawLine(
                new Vector2(gutterRuleX, bodyRect.Top + bodyRect.Height * 0.07f),
                new Vector2(gutterRuleX, bodyRect.Bottom - bodyRect.Height * 0.07f),
                _brush, 1.0f);

            // =====================================================================
            // Feathered Active-Line Aura (soft horizontal AND vertical edges!)
            // =====================================================================
            float activeRowTopY = baseBlockTopY + activeVisIdx * linePitch;
            DrawFeatheredActiveLineAura(context, bodyRect.Left + 8f, (minimapLeftX - bodyRect.Left) - 20f, activeRowTopY, linePitch, pal, alpha, dropBoost, buildTighten, state.Beat);

            // =====================================================================
            // P1 / P2 Code Rows with Contiguous Line Numbers & IDE Ghost-Autocomplete
            // =====================================================================
            float gutterFontSize = MathF.Max(9.5f, h * 0.020f);
            int baseLineNumber = allLines[0].LineNumber;
            Vector2? caretPos = null;
            float caretHeight = lyricFontSize * 1.12f;
            bool caretWaiting = false;

            for (int rIdx = 0; rIdx < visibleCount; rIdx++)
            {
                CodestyleLinePlan row = _visibleRowsScratch[rIdx];
                float rowTopY = baseBlockTopY + rIdx * linePitch;
                if (rowTopY + linePitch < bodyRect.Top - linePitch || rowTopY > bodyRect.Bottom + linePitch) continue;

                int rowDist = Math.Abs(rIdx - activeVisIdx);
                bool isActiveRow = rIdx == activeVisIdx;

                float depthDim = isActiveRow
                    ? 1.0f
                    : (row.IsClosingBrace ? (isOutro ? 0.85f : 0.56f) : (row.IsDecorative ? 0.58f : (rowDist == 1 ? 0.74f : 0.52f)));
                float rowAlpha = depthDim * alpha;

                // Strictly contiguous T0 Space Grotesk line number (zero skipped gaps!)
                string lineNumStr = (baseLineNumber + rIdx).ToString("00", CultureInfo.InvariantCulture);
                IDWriteTextLayout numLayout = textCache.GetOrCreateLayout(
                    lineNumStr, GutterFontFamily, gutterFontSize, lineNumW, linePitch,
                    FontWeight.SemiBold, wordWrapping: WordWrapping.NoWrap);
                TextMeasurement nm = TextLayoutCache.Measure(numLayout);
                RgbaColor numCol = isActiveRow ? pal.Glow1 : colors.Comment;
                _brush.Color = new Color4(numCol.R, numCol.G, numCol.B, (isActiveRow ? 0.96f : 0.52f) * alpha);
                context.DrawTextLayout(
                    new Vector2(gutterRuleX - lyricFontSize * 0.28f - nm.WidthDip, rowTopY + (linePitch - nm.HeightDip) * 0.44f),
                    numLayout, _brush, DrawTextOptions.EnableColorFont);

                // S6 Vibrant Diverse Fluent 3D Gutter Icon
                if (visualMode && (row.GutterIcon != SemanticIconKind.None || row.GutterLiteralEmoji is not null))
                {
                    float popScale = 1f;
                    if (!state.ReducedMotion && row.FirstWordIndex >= 0 && row.FirstWordIndex < phrase.Words.Count)
                    {
                        float elapsed = (float)Math.Max(0.0, t - phrase.Words[row.FirstWordIndex].StartSeconds);
                        popScale = 0.58f + 0.42f * MotionMath.EvaluateSpring(elapsed, ChipPopSpring);
                    }
                    float icSize = MathF.Max(14f, lyricFontSize * 0.90f * popScale);
                    float icAlpha = (isActiveRow ? 1.0f : 0.74f) * alpha;
                    Vector2 icCenter = new(iconColCenterX, rowTopY + linePitch * 0.48f);
                    _iconRenderer.DrawIcon(context, textCache, WicFactory, row.GutterIcon, row.GutterLiteralEmoji, IconStyle, icCenter, icSize, icAlpha);
                }

                float cursorX = codeOriginX + row.IndentLevel * indentStep;
                SemanticIconKind rowHintIcon = row.GutterIcon;
                string? rowHintEmoji = row.GutterLiteralEmoji;
                int rowHintWordIdx = row.FirstWordIndex;
                float caretEndX = 0f;
                bool drewTrailingPunct = false;

                for (int tIdx = 0; tIdx < row.Tokens.Count; tIdx++)
                {
                    CodestyleToken tok = row.Tokens[tIdx];

                    if (!row.IsDecorative && tok.WordIndex > activeWordIdx)
                    {
                        break;
                    }

                    string displayStr = tok.Text;
                    string? ghostRemainder = null;
                    bool isActiveWordTok = tok.IsSungWord && tok.WordIndex == activeWordIdx;

                    if (isActiveWordTok)
                    {
                        ClassicWordCue word = phrase.Words[tok.WordIndex];
                        double elapsed = Math.Max(0.0, t - word.StartSeconds);
                        double wordDur = Math.Max(0.05, word.EndSeconds - word.StartSeconds);
                        int clusterCount = Math.Max(1, StringInfo.ParseCombiningCharacters(word.Text).Length);
                        double typingWindow = state.ReducedMotion
                            ? 0.01
                            : Math.Min(wordDur * 0.54, Math.Max(0.07, clusterCount * 0.044));
                        float rawP = (float)Math.Clamp(elapsed / Math.Max(0.01, typingWindow), 0.0, 1.0);
                        float minOnset = dropBoost > 0.12f ? 0.65f : 0.42f;
                        float easedP = MathF.Max(minOnset, MotionMath.Ease(rawP, EasingKind.ExpoOut));
                        (string prefix, _, _) = ClassicSceneTimingHelper.SliceGraphemes(word.Text, easedP);
                        displayStr = prefix;
                        if (prefix.Length < word.Text.Length)
                        {
                            ghostRemainder = word.Text[prefix.Length..];
                        }
                        caretWaiting = rawP >= 0.99f;
                    }
                    else if (!row.IsDecorative && !tok.IsSungWord && tok.AfterWordIndex == activeWordIdx && tok.AfterWordIndex >= 0)
                    {
                        ClassicWordCue word = phrase.Words[activeWordIdx];
                        double elapsed = Math.Max(0.0, t - word.StartSeconds);
                        double wordDur = Math.Max(0.05, word.EndSeconds - word.StartSeconds);
                        int clusterCount = Math.Max(1, StringInfo.ParseCombiningCharacters(word.Text).Length);
                        double typingWindow = state.ReducedMotion
                            ? 0.01
                            : Math.Min(wordDur * 0.54, Math.Max(0.07, clusterCount * 0.044));
                        if (elapsed < typingWindow)
                        {
                            // Render closing quote/punct as faint ghost autocomplete so string never looks unclosed!
                            (IDWriteTextLayout ghostPunctLayout, TextMeasurement gpm) = textCache.GetMeasuredLayout(
                                tok.Text, CodeFontFamily, scaffoldFontSize, 1024f, linePitch * 1.4f, FontWeight.Normal, wordWrapping: WordWrapping.NoWrap);
                            float gpy = rowTopY + (lyricFontSize - scaffoldFontSize) * 0.72f;
                            float ghostPunctX = MathF.Max(cursorX, caretEndX + lyricFontSize * 0.04f);
                            _brush.Color = new Color4(colors.Punctuation.R, colors.Punctuation.G, colors.Punctuation.B, 0.38f * rowAlpha);
                            context.DrawTextLayout(new Vector2(ghostPunctX, gpy), ghostPunctLayout, _brush, DrawTextOptions.EnableColorFont);
                            cursorX = ghostPunctX + gpm.WidthIncludingTrailingWhitespaceDip;
                            drewTrailingPunct = true;
                            break;
                        }
                    }

                    if (!row.IsDecorative && !tok.IsSungWord && tok.AfterWordIndex >= 0)
                    {
                        drewTrailingPunct = true;
                    }

                    if (tok.IsSungWord && (tok.Icon != SemanticIconKind.None || tok.LiteralEmoji is not null))
                    {
                        rowHintIcon = tok.Icon;
                        rowHintEmoji = tok.LiteralEmoji;
                        rowHintWordIdx = tok.WordIndex;
                    }

                    if (displayStr.Length == 0)
                    {
                        if (isActiveWordTok) caretPos = new Vector2(cursorX, rowTopY);
                        continue;
                    }

                    bool isLyricContent = tok.IsSungWord || tok.Role == CodestyleSyntaxRole.StringLiteral;
                    float tokSize = isLyricContent ? lyricFontSize : scaffoldFontSize;
                    float yAdjust = (lyricFontSize - tokSize) * 0.72f;
                    FontWeight weight = isLyricContent
                        ? (isActiveWordTok ? FontWeight.Bold : FontWeight.SemiBold)
                        : (tok.Role == CodestyleSyntaxRole.Keyword ? FontWeight.Medium : FontWeight.Normal);

                    (IDWriteTextLayout layout, TextMeasurement tm) = textCache.GetMeasuredLayout(
                        displayStr, CodeFontFamily, tokSize, 4096f, linePitch * 1.5f, weight, wordWrapping: WordWrapping.NoWrap);

                    RgbaColor roleCol = ResolveTokenColor(tok.Role, colors, isActiveWordTok, dropBoost, pal);
                    // Active-word karaoke contrast: already-sung words sit at 0.76 alpha so active word pops!
                    float karaokeContrast = isLyricContent
                        ? (isActiveWordTok ? 1.0f : (tok.WordIndex < activeWordIdx ? 0.76f : 0.92f))
                        : 0.60f;
                    float tokAlpha = rowAlpha * karaokeContrast;

                    // Opt-in keyword/active-word glow (off at default TextGlowIntensity == 0 for crisp editorial text)
                    if (state.TextGlowIntensity > 0.01f)
                    {
                        if (tok.Role == CodestyleSyntaxRole.Keyword && (isActiveRow || rowDist <= 1))
                        {
                            DrawTightWordGlow(context, new Vector2(cursorX + tm.WidthDip * 0.5f, rowTopY + yAdjust + tm.HeightDip * 0.5f),
                                tm.WidthDip * 0.85f, tm.HeightDip * 0.85f, pal, tokAlpha * 0.55f * state.TextGlowIntensity, 0f);
                        }
                        else if (isActiveWordTok && isActiveRow)
                        {
                            DrawTightWordGlow(context, new Vector2(cursorX + tm.WidthDip * 0.5f, rowTopY + yAdjust + tm.HeightDip * 0.5f),
                                tm.WidthDip * 0.72f, tm.HeightDip * 0.68f, pal, alpha * 0.75f * state.TextGlowIntensity, dropBoost);
                        }
                    }

                    _brush.Color = new Color4(roleCol.R, roleCol.G, roleCol.B, tokAlpha);
                    context.DrawTextLayout(new Vector2(cursorX, rowTopY + yAdjust), layout, _brush, DrawTextOptions.EnableColorFont);

                    cursorX += tm.WidthIncludingTrailingWhitespaceDip;
                    if (isLyricContent && tm.HeightDip > 4f) caretHeight = tm.HeightDip;

                    if (isActiveWordTok)
                    {
                        float caretW = MathF.Max(4f, lyricFontSize * 0.36f);
                        caretPos = new Vector2(cursorX + lyricFontSize * 0.06f, rowTopY);
                        caretEndX = caretPos.Value.X + caretW;

                        // IDE Ghost-Autocomplete remainder ahead of caret (eliminates mid-word freeze fragments!)
                        if (!string.IsNullOrEmpty(ghostRemainder))
                        {
                            float ghostX = caretEndX + lyricFontSize * 0.05f;
                            (IDWriteTextLayout ghostRemLayout, TextMeasurement grm) = textCache.GetMeasuredLayout(
                                ghostRemainder, CodeFontFamily, lyricFontSize, 2048f, linePitch * 1.4f, FontWeight.Normal, wordWrapping: WordWrapping.NoWrap);
                            _brush.Color = new Color4(colors.StringLiteral.R, colors.StringLiteral.G, colors.StringLiteral.B, 0.36f * rowAlpha);
                            context.DrawTextLayout(new Vector2(ghostX, rowTopY + yAdjust), ghostRemLayout, _brush, DrawTextOptions.EnableColorFont);
                            cursorX = ghostX + grm.WidthIncludingTrailingWhitespaceDip;
                        }
                    }
                }

                // Consistent IDE auto-closed ghost delimiter on mid-row active strings (K02/K04/K05/K07/K10/K12!)
                if (!row.IsDecorative && isActiveRow && !drewTrailingPunct && row.Tokens.Count > 0)
                {
                    CodestyleToken lastTok = row.Tokens[^1];
                    if (!lastTok.IsSungWord && lastTok.AfterWordIndex >= 0 && !string.IsNullOrEmpty(lastTok.Text))
                    {
                        (IDWriteTextLayout ghostCloseLayout, TextMeasurement gcm) = textCache.GetMeasuredLayout(
                            lastTok.Text, CodeFontFamily, scaffoldFontSize, 1024f, linePitch * 1.4f, FontWeight.Normal, wordWrapping: WordWrapping.NoWrap);
                        float gcy = rowTopY + (lyricFontSize - scaffoldFontSize) * 0.72f;
                        float ghostCloseX = MathF.Max(cursorX, caretEndX + lyricFontSize * 0.05f);
                        _brush.Color = new Color4(colors.Punctuation.R, colors.Punctuation.G, colors.Punctuation.B, 0.36f * rowAlpha);
                        context.DrawTextLayout(new Vector2(ghostCloseX, gcy), ghostCloseLayout, _brush, DrawTextOptions.EnableColorFont);
                        cursorX = ghostCloseX + gcm.WidthIncludingTrailingWhitespaceDip;
                    }
                }

                // S6 Distinct Semantic Micro-Tag Inline Hint Chip (resolution-proportional font + icon-only fallback!)
                if (visualMode && !row.IsDecorative && (rowHintIcon != SemanticIconKind.None || rowHintEmoji is not null))
                {
                    float chipStartX = MathF.Max(cursorX, caretEndX) + lyricFontSize * 0.38f;
                    string chipTag = GetSemanticMicroTag(rowHintIcon);
                    float chipFontSize = MathF.Max(5.5f, lyricFontSize * 0.36f);
                    (IDWriteTextLayout tagLayout, TextMeasurement tagM) = textCache.GetMeasuredLayout(
                        chipTag, GutterFontFamily, chipFontSize, 240f, lyricFontSize, FontWeight.SemiBold, wordWrapping: WordWrapping.NoWrap);

                    float chipH = lyricFontSize * 0.94f;
                    float chipIconSz = chipH * 0.70f;
                    float fullChipW = chipIconSz + tagM.WidthDip + chipH * 0.62f;
                    float maxChipRight = minimapLeftX - bodyRect.Width * 0.016f;

                    bool fitsFull = chipStartX + fullChipW <= maxChipRight;
                    bool fitsIconOnly = !fitsFull && (chipStartX + chipH * 1.08f <= maxChipRight);

                    if (fitsFull || fitsIconOnly)
                    {
                        float chipScale = 1f;
                        if (!state.ReducedMotion && rowHintWordIdx >= 0 && rowHintWordIdx < phrase.Words.Count)
                        {
                            float elapsed = (float)Math.Max(0.0, t - phrase.Words[rowHintWordIdx].StartSeconds);
                            chipScale = 0.80f + 0.20f * MotionMath.EvaluateSpring(elapsed, ChipPopSpring);
                        }
                        float drawChipW = fitsFull ? fullChipW : chipH * 1.06f;
                        DrawInlineHintChip(
                            context, textCache,
                            new Rect(chipStartX, rowTopY + (linePitch - chipH) * 0.46f, drawChipW, chipH),
                            rowHintIcon, rowHintEmoji, fitsFull ? tagLayout : null, tagM, chipScale, pal, rowAlpha);
                    }
                }
            }

            // =====================================================================
            // Blinking Red Block Caret (#FF3B4E, 530ms cadence — flashing on drops!)
            // =====================================================================
            if (caretPos.HasValue)
            {
                float caretFade = isOutro ? 0.56f : 1.0f;
                DrawRedBlockCaret(context, caretPos.Value, lyricFontSize, caretHeight, t,
                    isWaiting: caretWaiting && !isBreakdown && !isOutro,
                    alpha * caretFade, dropBoost, isBreakdown || isOutro, state.ReducedMotion, state.IsPaused);
            }

            context.Transform = prevTransform;

            // =====================================================================
            // Bold Full-Height Feathered Obsidian Aurora Compile Sweep (BOTH K05 & K10!)
            // =====================================================================
            if (dropBoost > 0.08f && !state.ReduceFlashing)
            {
                DrawDropCompileSweep(context, bodyRect, t, pal, dropBoost, alpha);
            }

            // =====================================================================
            // Crisp Inset Right-Side Minimap
            // =====================================================================
            DrawInsetMinimap(context, minimapLeftX, minimapW, bodyRect, _visibleRowsScratch, visibleCount, activeVisIdx, pal, alpha, dropBoost);
        }
        finally
        {
            context.PopAxisAlignedClip();
        }
    }

    private void RenderIntroEditor(
        ID2D1DeviceContext context,
        TextLayoutCache textCache,
        in SceneFrameState state,
        StyleId styleId,
        uint songSeed,
        bool visualMode)
    {
        float w = state.WidthDip;
        float h = state.HeightDip;
        double t = state.TimeSeconds;
        double firstStart = state.Document.Lines[0].StartSeconds;
        float p = firstStart > 0.1 ? (float)Math.Clamp(t / firstStart, 0.0, 1.0) : 0.5f;
        float alpha = MotionMath.Ease(Math.Clamp(p / 0.25f, 0f, 1f), EasingKind.SineInOut) *
                      (1f - 0.45f * MotionMath.Ease(Math.Clamp((p - 0.80f) / 0.20f, 0f, 1f), EasingKind.SineInOut));
        if (alpha <= 0.01f) return;

        ScenePalette basePal = state.ResolvedPalette ?? OklchColorEngine.FromPreset(state.Palette, styleId, 0, songSeed);
        ScenePalette pal = ApplyCodestyleOklchEvolution(basePal, SongSection.Intro, 0, 0f);

        float fontSize = Math.Clamp(h * 0.056f, 14f, 68f);
        Rect frameRect = new(w * 0.16f, h * 0.29f, w * 0.68f, h * 0.42f);
        float titleBarH = visualMode ? MathF.Max(22f, h * 0.044f) : 0f;

        if (visualMode)
        {
            DrawReactiveAuroraBackdrop(context, w, h, frameRect, t, pal, alpha * 0.95f, 0f, 0f, state.Beat, false, state.ReducedMotion);
            DrawFloatingFrostedCodeFrame(context, textCache, frameRect, titleBarH, "afterlight.init", pal, alpha, 0f, 0f);
        }
        else
        {
            DrawSubtleObsidianDepthWash(context, w, h, pal, alpha, 0f, 0f, false);
        }

        float tx = frameRect.Left + frameRect.Width * 0.08f;
        float ty = frameRect.Top + titleBarH + (frameRect.Height - titleBarH) * 0.28f;

        string commentLine = $"// {state.Document.Title}";
        (IDWriteTextLayout l1, TextMeasurement _) = textCache.GetMeasuredLayout(
            commentLine, CodeFontFamily, fontSize * 0.78f, frameRect.Width * 0.82f, fontSize * 2f, FontWeight.Medium, wordWrapping: WordWrapping.NoWrap);
        _brush!.Color = new Color4(pal.Accent1.R * 0.45f + 0.55f, pal.Accent1.G * 0.45f + 0.55f, pal.Accent1.B * 0.45f + 0.55f, 0.84f * alpha);
        context.DrawTextLayout(new Vector2(tx, ty), l1, _brush, DrawTextOptions.EnableColorFont);

        string initLine = "stage.ready(\"listening\")";
        (IDWriteTextLayout l2, TextMeasurement m2) = textCache.GetMeasuredLayout(
            initLine, CodeFontFamily, fontSize, frameRect.Width * 0.82f, fontSize * 2f, FontWeight.SemiBold, wordWrapping: WordWrapping.NoWrap);
        float y2 = ty + fontSize * 1.48f;
        _brush.Color = new Color4(pal.Ink.R, pal.Ink.G, pal.Ink.B, 0.94f * alpha);
        context.DrawTextLayout(new Vector2(tx, y2), l2, _brush, DrawTextOptions.EnableColorFont);

        DrawRedBlockCaret(context, new Vector2(tx + m2.WidthDip + fontSize * 0.14f, y2), fontSize, m2.HeightDip, t,
            isWaiting: false, alpha, 0f, true, state.ReducedMotion, state.IsPaused);
    }

    private static ScenePalette ApplyCodestyleOklchEvolution(
        ScenePalette basePal,
        SongSection section,
        int phraseIndex,
        float dropBoost)
    {
        float hue1 = section switch
        {
            SongSection.Intro => 216f,
            SongSection.Verse => 196f + ((phraseIndex * 29) % 54),
            SongSection.PreChorus => 272f + ((phraseIndex * 19) % 28),
            SongSection.Chorus => 292f + ((phraseIndex * 27) % 58),
            SongSection.Bridge => 232f,
            SongSection.Outro => 256f,
            _ => 220f
        };

        if (dropBoost > 0.15f)
        {
            // Equally luminous electric rose-gold (Drop 1) and electric aurora-cyan (Drop 2)
            hue1 = (phraseIndex % 2 == 0) ? 194f : 344f;
        }

        float hue2 = (hue1 + 76f) % 360f;
        OklchColor a1O = new(0.82f + 0.07f * dropBoost, 0.17f + 0.05f * dropBoost, hue1);
        OklchColor a2O = new(0.72f + 0.07f * dropBoost, 0.16f + 0.04f * dropBoost, hue2);
        OklchColor g1O = new(0.90f, 0.21f, hue1);
        OklchColor g2O = new(0.80f, 0.18f, hue2);

        return basePal with
        {
            Accent1 = RgbaColor.Lerp(basePal.Accent1, OklchColorEngine.ToRgbaGamutMapped(a1O), 0.80f),
            Accent2 = RgbaColor.Lerp(basePal.Accent2, OklchColorEngine.ToRgbaGamutMapped(a2O), 0.80f),
            Glow1 = RgbaColor.Lerp(basePal.Glow1, OklchColorEngine.ToRgbaGamutMapped(g1O), 0.80f),
            Glow2 = RgbaColor.Lerp(basePal.Glow2, OklchColorEngine.ToRgbaGamutMapped(g2O), 0.80f),
            Accent1Oklch = a1O,
            Accent2Oklch = a2O
        };
    }

    private void DrawSubtleObsidianDepthWash(
        ID2D1DeviceContext context,
        float w,
        float h,
        ScenePalette pal,
        float alpha,
        float dropBoost,
        float buildTighten,
        bool isCalm)
    {
        Vector2 c = new(w * 0.50f, h * 0.50f);
        float rx = MathF.Min(w * 0.44f, c.X - 8f);
        float ry = MathF.Min(h * 0.42f, c.Y - 8f);
        if (rx < 16f || ry < 16f) return;

        float peak = (isCalm ? 0.07f : 0.11f + 0.10f * dropBoost + 0.04f * buildTighten) * alpha;
        _stopScratch3[0] = new GradientStop(0.00f, new Color4(pal.Accent2.R * 0.35f + 0.03f, pal.Accent2.G * 0.35f + 0.04f, pal.Accent2.B * 0.45f + 0.09f, peak));
        _stopScratch3[1] = new GradientStop(0.55f, new Color4(0.025f, 0.030f, 0.065f, peak * 0.55f));
        _stopScratch3[2] = new GradientStop(1.00f, new Color4(0f, 0f, 0f, 0f));

        using ID2D1GradientStopCollection stops = context.CreateGradientStopCollection(_stopScratch3);
        using ID2D1RadialGradientBrush brush = context.CreateRadialGradientBrush(
            new RadialGradientBrushProperties { Center = c, GradientOriginOffset = Vector2.Zero, RadiusX = rx, RadiusY = ry }, stops);
        context.FillEllipse(new Ellipse(c, rx, ry), brush);
    }

    private void DrawReactiveAuroraBackdrop(
        ID2D1DeviceContext context,
        float w,
        float h,
        Rect frameRect,
        double t,
        ScenePalette pal,
        float alpha,
        float dropBoost,
        float buildTighten,
        float beat,
        bool isCalm,
        bool reducedMotion)
    {
        if (alpha <= 0.01f) return;

        float phase = reducedMotion ? 0.6f : (float)(t * 0.30);
        // Position the two aurora clouds near upper-left & lower-right of the frosted card so they visibly spill OUTSIDE even 83% cards!
        Vector2 c1 = new(
            Math.Clamp(frameRect.Left + frameRect.Width * (0.10f + 0.07f * MathF.Sin(phase)), w * 0.18f, w * 0.36f),
            Math.Clamp(frameRect.Top + frameRect.Height * (0.06f + 0.07f * MathF.Cos(phase * 0.8f)), h * 0.18f, h * 0.34f));
        Vector2 c2 = new(
            Math.Clamp(frameRect.Right - frameRect.Width * (0.10f + 0.07f * MathF.Cos(phase * 0.7f)), w * 0.64f, w * 0.82f),
            Math.Clamp(frameRect.Bottom - frameRect.Height * (0.06f + 0.07f * MathF.Sin(phase * 0.9f)), h * 0.66f, h * 0.82f));

        // Large atmospheric radii strictly inset from the 1px outer display edge so OuterBorderLitPixels == 0!
        float r1x = MathF.Min(w * 0.36f, MathF.Min(c1.X, w - c1.X) - 12f);
        float r1y = MathF.Min(h * 0.36f, MathF.Min(c1.Y, h - c1.Y) - 12f);
        float r2x = MathF.Min(w * 0.36f, MathF.Min(c2.X, w - c2.X) - 12f);
        float r2y = MathF.Min(h * 0.36f, MathF.Min(c2.Y, h - c2.Y) - 12f);

        float baseA = isCalm ? 0.18f : 0.32f;
        float a1 = (baseA + 0.18f * dropBoost + 0.07f * buildTighten + 0.04f * beat) * alpha;
        float a2 = (baseA * 0.90f + 0.16f * dropBoost + 0.06f * buildTighten + 0.035f * beat) * alpha;

        DrawRadialBlob(context, c1, r1x, r1y, pal.Accent1, a1);
        DrawRadialBlob(context, c2, r2x, r2y, pal.Accent2, a2);
    }

    private void DrawRadialBlob(ID2D1DeviceContext context, Vector2 c, float rx, float ry, RgbaColor col, float alpha)
    {
        if (rx < 12f || ry < 12f || alpha <= 0.003f) return;
        _stopScratch3[0] = new GradientStop(0.00f, new Color4(col.R, col.G, col.B, alpha));
        _stopScratch3[1] = new GradientStop(0.55f, new Color4(col.R, col.G, col.B, alpha * 0.44f));
        _stopScratch3[2] = new GradientStop(1.00f, new Color4(0f, 0f, 0f, 0f));

        using ID2D1GradientStopCollection stops = context.CreateGradientStopCollection(_stopScratch3);
        using ID2D1RadialGradientBrush brush = context.CreateRadialGradientBrush(
            new RadialGradientBrushProperties { Center = c, GradientOriginOffset = Vector2.Zero, RadiusX = rx, RadiusY = ry }, stops);
        context.FillEllipse(new Ellipse(c, rx, ry), brush);
    }

    private void DrawFloatingFrostedCodeFrame(
        ID2D1DeviceContext context,
        TextLayoutCache textCache,
        Rect frameRect,
        float titleBarH,
        string templateTag,
        ScenePalette pal,
        float alpha,
        float dropBoost,
        float buildTighten)
    {
        float radius = MathF.Max(10f, titleBarH * 0.42f);
        RoundedRectangle rr = new() { Rect = frameRect, RadiusX = radius, RadiusY = radius };

        // Translucent frosted obsidian glass fill (aurora visibly diffuses through glass while preserving >= 10:1 contrast!)
        _stopScratch3[0] = new GradientStop(0.00f, new Color4(0.078f, 0.092f, 0.152f, 0.68f * alpha));
        _stopScratch3[1] = new GradientStop(0.32f, new Color4(0.038f, 0.046f, 0.086f, 0.74f * alpha));
        _stopScratch3[2] = new GradientStop(1.00f, new Color4(0.022f, 0.026f, 0.052f, 0.78f * alpha));

        using (ID2D1GradientStopCollection fillStops = context.CreateGradientStopCollection(_stopScratch3))
        using (ID2D1LinearGradientBrush fillBrush = context.CreateLinearGradientBrush(
            new LinearGradientBrushProperties
            {
                StartPoint = new Vector2(frameRect.Left, frameRect.Top),
                EndPoint = new Vector2(frameRect.Left, frameRect.Bottom)
            }, fillStops))
        {
            context.FillRoundedRectangle(rr, fillBrush);
        }

        // Subtle titlebar hairline separator
        float dividerY = frameRect.Top + titleBarH;
        _brush!.Color = new Color4(0.88f, 0.92f, 1.00f, 0.14f * alpha);
        context.DrawLine(new Vector2(frameRect.Left + radius * 0.5f, dividerY), new Vector2(frameRect.Right - radius * 0.5f, dividerY), _brush, 1.0f);

        // Directional 1 px luminous specular rim (crisp white top-left highlight tapering to subtle aurora bottom-right)
        float rimBoost = 1f + 0.55f * dropBoost + 0.20f * buildTighten;
        _stopScratch4[0] = new GradientStop(0.00f, new Color4(1.00f, 1.00f, 1.00f, MathF.Min(0.88f, 0.60f * rimBoost) * alpha));
        _stopScratch4[1] = new GradientStop(0.28f, new Color4(pal.Glow1.R, pal.Glow1.G, pal.Glow1.B, MathF.Min(0.75f, 0.38f * rimBoost) * alpha));
        _stopScratch4[2] = new GradientStop(0.72f, new Color4(pal.Accent2.R, pal.Accent2.G, pal.Accent2.B, 0.15f * alpha));
        _stopScratch4[3] = new GradientStop(1.00f, new Color4(0.90f, 0.94f, 1.00f, 0.24f * alpha));

        using (ID2D1GradientStopCollection rimStops = context.CreateGradientStopCollection(_stopScratch4))
        using (ID2D1LinearGradientBrush rimBrush = context.CreateLinearGradientBrush(
            new LinearGradientBrushProperties
            {
                StartPoint = new Vector2(frameRect.Left, frameRect.Top),
                EndPoint = new Vector2(frameRect.Right, frameRect.Bottom)
            }, rimStops))
        {
            context.DrawRoundedRectangle(rr, rimBrush, 1.2f);
        }

        // Top specular glass highlight glint on drops (both K05 & K10 — vivid alpha 0.88 flare!)
        if (dropBoost > 0.10f)
        {
            _stopScratch3[0] = new GradientStop(0.00f, new Color4(pal.Glow1.R, pal.Glow1.G, pal.Glow1.B, 0f));
            _stopScratch3[1] = new GradientStop(0.50f, new Color4(1f, 0.98f, 1f, MathF.Min(0.92f, 0.88f * dropBoost) * alpha));
            _stopScratch3[2] = new GradientStop(1.00f, new Color4(pal.Glow1.R, pal.Glow1.G, pal.Glow1.B, 0f));
            using ID2D1GradientStopCollection topStops = context.CreateGradientStopCollection(_stopScratch3);
            using ID2D1LinearGradientBrush topBrush = context.CreateLinearGradientBrush(
                new LinearGradientBrushProperties
                {
                    StartPoint = new Vector2(frameRect.Left + frameRect.Width * 0.10f, frameRect.Top),
                    EndPoint = new Vector2(frameRect.Right - frameRect.Width * 0.10f, frameRect.Top)
                }, topStops);
            context.DrawLine(
                new Vector2(frameRect.Left + frameRect.Width * 0.10f, frameRect.Top + 0.5f),
                new Vector2(frameRect.Right - frameRect.Width * 0.10f, frameRect.Top + 0.5f),
                topBrush, 2.6f);
        }

        // Titlebar left accent dots + right Space Grotesk filename badge
        float dotR = MathF.Max(2.5f, titleBarH * 0.11f);
        float dotY = frameRect.Top + titleBarH * 0.50f;
        float dotX0 = frameRect.Left + radius * 1.1f;
        _brush.Color = new Color4(pal.Accent1.R, pal.Accent1.G, pal.Accent1.B, 0.60f * alpha);
        context.FillEllipse(new Ellipse(new Vector2(dotX0, dotY), dotR, dotR), _brush);
        _brush.Color = new Color4(pal.Accent2.R, pal.Accent2.G, pal.Accent2.B, 0.48f * alpha);
        context.FillEllipse(new Ellipse(new Vector2(dotX0 + dotR * 3.2f, dotY), dotR, dotR), _brush);
        _brush.Color = new Color4(0.75f, 0.80f, 0.92f, 0.32f * alpha);
        context.FillEllipse(new Ellipse(new Vector2(dotX0 + dotR * 6.4f, dotY), dotR, dotR), _brush);

        float tagSize = MathF.Max(9.5f, titleBarH * 0.42f);
        (IDWriteTextLayout tagLayout, TextMeasurement tm) = textCache.GetMeasuredLayout(
            templateTag, GutterFontFamily, tagSize, frameRect.Width * 0.35f, titleBarH, FontWeight.SemiBold, wordWrapping: WordWrapping.NoWrap);
        _brush.Color = new Color4(pal.Glow1.R * 0.55f + 0.45f, pal.Glow1.G * 0.55f + 0.45f, pal.Glow1.B * 0.55f + 0.45f, 0.80f * alpha);
        context.DrawTextLayout(
            new Vector2(frameRect.Right - tm.WidthDip - radius * 1.0f, frameRect.Top + (titleBarH - tm.HeightDip) * 0.48f),
            tagLayout, _brush, DrawTextOptions.EnableColorFont);
    }

    private void DrawBlurredP0GhostLines(
        ID2D1DeviceContext context,
        TextLayoutCache textCache,
        Rect bodyRect,
        IReadOnlyList<string> above,
        IReadOnlyList<string> below,
        float codeOriginX,
        float baseBlockTopY,
        int visibleLineCount,
        float linePitch,
        float ghostFontSize,
        float maxCodeW,
        float canvasH,
        ScenePalette pal,
        float alpha)
    {
        if (_p0Ctx is null) return;

        context.GetDpi(out float dpiX, out float dpiY);
        if (dpiX < 1f) dpiX = 96f;
        if (dpiY < 1f) dpiY = 96f;

        int pxW = Math.Max(32, (int)MathF.Ceiling(bodyRect.Width * (dpiX / 96f)));
        int pxH = Math.Max(32, (int)MathF.Ceiling(bodyRect.Height * (dpiY / 96f)));
        if (_p0Bmp is null || _p0W != pxW || _p0H != pxH)
        {
            _p0Bmp?.Dispose();
            _p0Bmp = _p0Ctx.CreateBitmap(
                new SizeI(pxW, pxH),
                IntPtr.Zero,
                0,
                new BitmapProperties1(
                    new Vortice.DCommon.PixelFormat(Format.B8G8R8A8_UNorm, Vortice.DCommon.AlphaMode.Premultiplied),
                    dpiX, dpiY, BitmapOptions.Target));
            _p0W = pxW;
            _p0H = pxH;
        }

        float localX = codeOriginX - bodyRect.Left;
        RgbaColor ghostCol = RgbaColor.Lerp(RgbaColor.FromHex("#7E8CBE"), pal.Accent2, 0.45f);
        float fadeMarginY = MathF.Max(26f, bodyRect.Height * 0.16f);

        // Render P0 onto isolated secondary ID2D1DeviceContext (zero stippling, 100% SHA-256 bit-exact!)
        _p0Ctx.Target = _p0Bmp;
        _p0Ctx.SetDpi(dpiX, dpiY);
        _p0Ctx.AntialiasMode = AntialiasMode.PerPrimitive;
        _p0Ctx.TextAntialiasMode = Vortice.Direct2D1.TextAntialiasMode.Grayscale;
        _p0Ctx.Transform = Matrix3x2.Identity;
        _p0Ctx.BeginDraw();
        try
        {
            _p0Ctx.Clear(new Color4(0f, 0f, 0f, 0f));
            using var gBrush = _p0Ctx.CreateSolidColorBrush(new Color4(ghostCol.R, ghostCol.G, ghostCol.B, 1f));

            for (int i = 0; i < above.Count; i++)
            {
                float y = (baseBlockTopY - linePitch * (1.10f + i * 0.94f)) - bodyRect.Top;
                // Strict top/bottom edge fade so ghost text NEVER gets half-sliced at the card top/bottom!
                if (y < fadeMarginY * 0.35f || y + ghostFontSize > bodyRect.Height - fadeMarginY * 0.35f) continue;
                float edgeFade = Math.Clamp(y / fadeMarginY, 0f, 1f) * Math.Clamp((bodyRect.Height - (y + ghostFontSize)) / fadeMarginY, 0f, 1f);
                float lineA = (0.28f / (1f + i * 0.32f)) * edgeFade * alpha;
                if (lineA <= 0.01f) continue;

                IDWriteTextLayout l = textCache.GetOrCreateLayout(above[i], CodeFontFamily, ghostFontSize, maxCodeW, ghostFontSize * 1.8f, FontWeight.Normal, wordWrapping: WordWrapping.NoWrap);
                gBrush.Color = new Color4(ghostCol.R, ghostCol.G, ghostCol.B, lineA);
                _p0Ctx.DrawTextLayout(new Vector2(localX, y), l, gBrush, DrawTextOptions.EnableColorFont);
            }

            for (int i = 0; i < below.Count; i++)
            {
                float y = (baseBlockTopY + visibleLineCount * linePitch + linePitch * (0.34f + i * 0.94f)) - bodyRect.Top;
                if (y < fadeMarginY * 0.35f || y + ghostFontSize > bodyRect.Height - fadeMarginY * 0.35f) continue;
                float edgeFade = Math.Clamp(y / fadeMarginY, 0f, 1f) * Math.Clamp((bodyRect.Height - (y + ghostFontSize)) / fadeMarginY, 0f, 1f);
                float lineA = (0.26f / (1f + i * 0.32f)) * edgeFade * alpha;
                if (lineA <= 0.01f) continue;

                IDWriteTextLayout l = textCache.GetOrCreateLayout(below[i], CodeFontFamily, ghostFontSize, maxCodeW, ghostFontSize * 1.8f, FontWeight.Normal, wordWrapping: WordWrapping.NoWrap);
                gBrush.Color = new Color4(ghostCol.R, ghostCol.G, ghostCol.B, lineA);
                _p0Ctx.DrawTextLayout(new Vector2(localX, y), l, gBrush, DrawTextOptions.EnableColorFont);
            }
        }
        finally
        {
            _p0Ctx.EndDraw();
            _p0Ctx.Target = null;
        }

        _p0Blur ??= new GaussianBlur(context);
        _p0Blur.SetInput(0, _p0Bmp, true);
        _p0Blur.StandardDeviation = Math.Clamp(canvasH * 0.0044f, 1.3f, 4.8f); // true silky Gaussian DoF blur!
        _p0Blur.Optimization = GaussianBlurOptimization.Speed;
        _p0Blur.BorderMode = BorderMode.Soft;
        context.DrawImage(_p0Blur, new Vector2(bodyRect.Left, bodyRect.Top));
    }

    private void DrawFeatheredActiveLineAura(
        ID2D1DeviceContext context,
        float leftX,
        float width,
        float rowTopY,
        float linePitch,
        ScenePalette pal,
        float alpha,
        float dropBoost,
        float buildTighten,
        float beat)
    {
        if (width < 20f || alpha <= 0.01f) return;

        // Soft elliptical aurora glow band (ZERO hard horizontal top/bottom rectangle borders!)
        Vector2 center = new(leftX + width * 0.42f, rowTopY + linePitch * 0.48f);
        float rx = width * 0.56f;
        float ry = linePitch * (0.86f + 0.28f * dropBoost);
        float peak = (0.16f + 0.22f * dropBoost + 0.06f * buildTighten + 0.03f * beat) * alpha;

        _stopScratch3[0] = new GradientStop(0.00f, new Color4(pal.Accent1.R, pal.Accent1.G, pal.Accent1.B, peak));
        _stopScratch3[1] = new GradientStop(0.55f, new Color4(pal.Accent2.R, pal.Accent2.G, pal.Accent2.B, peak * 0.42f));
        _stopScratch3[2] = new GradientStop(1.00f, new Color4(0f, 0f, 0f, 0f));

        using ID2D1GradientStopCollection stops = context.CreateGradientStopCollection(_stopScratch3);
        using ID2D1RadialGradientBrush brush = context.CreateRadialGradientBrush(
            new RadialGradientBrushProperties { Center = center, GradientOriginOffset = Vector2.Zero, RadiusX = rx, RadiusY = ry }, stops);
        context.FillEllipse(new Ellipse(center, rx, ry), brush);
    }

    private void DrawTightWordGlow(
        ID2D1DeviceContext context,
        Vector2 center,
        float wordW,
        float wordH,
        ScenePalette pal,
        float alpha,
        float dropBoost)
    {
        float rx = MathF.Max(14f, wordW * 0.52f);
        float ry = MathF.Max(10f, wordH * 0.56f);
        float peak = (0.10f + 0.14f * dropBoost) * alpha;

        _stopScratch3[0] = new GradientStop(0.00f, new Color4(pal.Glow1.R, pal.Glow1.G, pal.Glow1.B, peak));
        _stopScratch3[1] = new GradientStop(0.45f, new Color4(pal.Accent1.R, pal.Accent1.G, pal.Accent1.B, peak * 0.26f));
        _stopScratch3[2] = new GradientStop(1.00f, new Color4(0f, 0f, 0f, 0f));

        using ID2D1GradientStopCollection stops = context.CreateGradientStopCollection(_stopScratch3);
        using ID2D1RadialGradientBrush brush = context.CreateRadialGradientBrush(
            new RadialGradientBrushProperties { Center = center, GradientOriginOffset = Vector2.Zero, RadiusX = rx, RadiusY = ry }, stops);
        context.FillEllipse(new Ellipse(center, rx, ry), brush);
    }

    private void DrawInlineHintChip(
        ID2D1DeviceContext context,
        TextLayoutCache textCache,
        Rect chipRect,
        SemanticIconKind icon,
        string? literalEmoji,
        IDWriteTextLayout? tagLayout,
        TextMeasurement tagM,
        float popScale,
        ScenePalette pal,
        float alpha)
    {
        if (alpha <= 0.02f) return;

        Vector2 center = new(chipRect.Left + chipRect.Width * 0.5f, chipRect.Top + chipRect.Height * 0.5f);
        Matrix3x2 prev = context.Transform;
        if (MathF.Abs(popScale - 1f) > 0.005f)
        {
            context.Transform = Matrix3x2.CreateScale(popScale, popScale, center) * prev;
        }
        try
        {
            float h = chipRect.Height;
            RoundedRectangle pill = new() { Rect = chipRect, RadiusX = h * 0.48f, RadiusY = h * 0.48f };

            _brush!.Color = new Color4(pal.Accent1.R * 0.28f + 0.06f, pal.Accent1.G * 0.28f + 0.07f, pal.Accent1.B * 0.32f + 0.14f, 0.78f * alpha);
            context.FillRoundedRectangle(pill, _brush);

            _brush.Color = new Color4(pal.Glow1.R * 0.65f + 0.35f, pal.Glow1.G * 0.65f + 0.35f, pal.Glow1.B * 0.65f + 0.35f, 0.52f * alpha);
            context.DrawRoundedRectangle(pill, _brush, 1.0f);

            float icSize = h * 0.70f;
            Vector2 icCenter = tagLayout is null
                ? center
                : new Vector2(chipRect.Left + h * 0.24f + icSize * 0.5f, center.Y);
            _iconRenderer.DrawIcon(context, textCache, WicFactory, icon, literalEmoji, IconStyle, icCenter, icSize, alpha);

            if (tagLayout is not null)
            {
                _brush.Color = new Color4(pal.Glow1.R * 0.45f + 0.55f, pal.Glow1.G * 0.45f + 0.55f, pal.Glow1.B * 0.45f + 0.55f, 0.90f * alpha);
                context.DrawTextLayout(
                    new Vector2(icCenter.X + icSize * 0.54f, center.Y - tagM.HeightDip * 0.52f),
                    tagLayout, _brush, DrawTextOptions.EnableColorFont);
            }
        }
        finally
        {
            context.Transform = prev;
        }
    }

    private static string GetSemanticMicroTag(SemanticIconKind kind) => kind switch
    {
        SemanticIconKind.City => "city",
        SemanticIconKind.Bridge => "bridge",
        SemanticIconKind.Moon => "night",
        SemanticIconKind.MidnightStars => "stars",
        SemanticIconKind.Ghost => "shadow",
        SemanticIconKind.HeartPulse or SemanticIconKind.SparklingHeart => "heart",
        SemanticIconKind.OceanWave => "wave",
        SemanticIconKind.FlameSpark => "burn",
        SemanticIconKind.Lightning => "surge",
        SemanticIconKind.Rocket => "rise",
        SemanticIconKind.Crystal => "prism",
        SemanticIconKind.Gem => "gold",
        SemanticIconKind.Crown => "crown",
        SemanticIconKind.MusicNote or SemanticIconKind.Headphones => "echo",
        SemanticIconKind.Sun => "shine",
        SemanticIconKind.RainDrop or SemanticIconKind.Droplet => "rain",
        SemanticIconKind.Hourglass or SemanticIconKind.ClockTime => "time",
        _ => "cue"
    };

    private void DrawRedBlockCaret(
        ID2D1DeviceContext context,
        Vector2 pos,
        float fontSize,
        float caretHeight,
        double t,
        bool isWaiting,
        float alpha,
        float dropBoost,
        bool keepBright,
        bool reducedMotion,
        bool isPaused)
    {
        float blinkAlpha = 1.0f;
        if (isWaiting && !keepBright && !reducedMotion && !isPaused && dropBoost <= 0.1f)
        {
            double period = 0.530;
            float phase = (float)((t % (period * 2.0)) / (period * 2.0));
            float wave = MathF.Sin(phase * MathF.PI * 2f);
            blinkAlpha = Math.Clamp(0.62f + 0.45f * wave, 0.28f, 1.0f);
        }

        float caretW = MathF.Max(4.0f, fontSize * 0.36f);
        float caretH = MathF.Max(fontSize * 1.04f, caretHeight * 0.90f);
        Rect caretRect = new(pos.X, pos.Y + caretHeight * 0.06f, caretW, caretH);

        RgbaColor caretRed = RgbaColor.FromHex("#FF3B4E");
        RgbaColor caretCore = dropBoost > 0.15f
            ? RgbaColor.Lerp(caretRed, RgbaColor.FromHex("#FFE0E4"), 0.52f * dropBoost)
            : caretRed;
        float finalA = blinkAlpha * alpha;

        Vector2 cCenter = new(caretRect.Left + caretW * 0.5f, caretRect.Top + caretH * 0.5f);
        float glowR = MathF.Max(14f, fontSize * (1.05f + 0.95f * dropBoost));
        _stopScratch3[0] = new GradientStop(0.00f, new Color4(caretRed.R, caretRed.G, caretRed.B, (0.44f + 0.44f * dropBoost) * finalA));
        _stopScratch3[1] = new GradientStop(0.45f, new Color4(caretRed.R, caretRed.G, caretRed.B, 0.16f * finalA));
        _stopScratch3[2] = new GradientStop(1.00f, new Color4(0f, 0f, 0f, 0f));

        using (ID2D1GradientStopCollection stops = context.CreateGradientStopCollection(_stopScratch3))
        using (ID2D1RadialGradientBrush glowBrush = context.CreateRadialGradientBrush(
            new RadialGradientBrushProperties { Center = cCenter, GradientOriginOffset = Vector2.Zero, RadiusX = glowR, RadiusY = glowR * 1.15f }, stops))
        {
            context.FillEllipse(new Ellipse(cCenter, glowR, glowR * 1.15f), glowBrush);
        }

        _brush!.Color = new Color4(caretCore.R, caretCore.G, caretCore.B, finalA);
        RoundedRectangle rr = new() { Rect = caretRect, RadiusX = MathF.Max(1.5f, caretW * 0.16f), RadiusY = MathF.Max(1.5f, caretW * 0.16f) };
        context.FillRoundedRectangle(rr, _brush);
    }

    private void DrawInsetMinimap(
        ID2D1DeviceContext context,
        float mapLeft,
        float mapW,
        Rect bodyRect,
        CodestyleLinePlan[] visibleRows,
        int visibleCount,
        int activeVisIdx,
        ScenePalette pal,
        float alpha,
        float dropBoost)
    {
        float rowH = MathF.Max(2.0f, bodyRect.Height * 0.009f);
        float rowStep = rowH * 2.1f;
        int totalRows = visibleCount + 6;
        float mapH = totalRows * rowStep;
        float mapTop = bodyRect.Top + (bodyRect.Height - mapH) * 0.5f;

        float bandTop = mapTop + (3 + activeVisIdx - 0.6f) * rowStep;
        _brush!.Color = new Color4(pal.Accent1.R, pal.Accent1.G, pal.Accent1.B, (0.18f + 0.14f * dropBoost) * alpha);
        context.FillRectangle(new Rect(mapLeft - 3f, bandTop, mapW + 6f, rowStep * 2.2f), _brush);

        for (int i = 0; i < totalRows; i++)
        {
            float y = mapTop + i * rowStep;
            int lineIdx = i - 3;
            bool isCurr = lineIdx >= 0 && lineIdx < visibleCount;
            bool isAct = lineIdx == activeVisIdx;

            float indent = isCurr ? visibleRows[lineIdx].IndentLevel * (mapW * 0.14f) : ((i % 2) * mapW * 0.10f);
            float barW = isCurr
                ? MathF.Min(mapW - indent, MathF.Max(mapW * 0.28f, visibleRows[lineIdx].Tokens.Count * mapW * 0.095f))
                : mapW * (0.32f + 0.24f * ((i * 37) % 3) * 0.5f);

            RgbaColor c = isAct ? pal.Glow1 : (isCurr ? pal.Accent1 : pal.Accent2);
            float ba = (isAct ? 0.46f : (isCurr ? 0.24f : 0.12f)) * alpha;
            _brush.Color = new Color4(c.R, c.G, c.B, ba);
            context.FillRectangle(new Rect(mapLeft + indent, y, barW, rowH), _brush);
        }
    }

    private void DrawDropCompileSweep(
        ID2D1DeviceContext context,
        Rect bodyRect,
        double t,
        ScenePalette pal,
        float dropBoost,
        float alpha)
    {
        // Soft wide multi-layer luminous light curtain (equally vivid rose-gold K05 & cyan K10 — zero wireframe divider!)
        float sweepU = 0.5f + 0.5f * MathF.Sin((float)(t * 2.35));
        float beamCenterX = bodyRect.Left + bodyRect.Width * (0.44f + 0.26f * sweepU);
        float beamRy = bodyRect.Height * 0.68f;
        Vector2 beamCenter = new(beamCenterX, bodyRect.Top + bodyRect.Height * 0.50f);

        // Layer 1: Wide outer aurora veil
        float outerRx = bodyRect.Width * 0.26f;
        float outerPeak = 0.48f * dropBoost * alpha;
        _stopScratch3[0] = new GradientStop(0.00f, new Color4(pal.Glow1.R, pal.Glow1.G, pal.Glow1.B, outerPeak));
        _stopScratch3[1] = new GradientStop(0.48f, new Color4(pal.Accent1.R, pal.Accent1.G, pal.Accent1.B, outerPeak * 0.46f));
        _stopScratch3[2] = new GradientStop(1.00f, new Color4(0f, 0f, 0f, 0f));

        using (ID2D1GradientStopCollection stops = context.CreateGradientStopCollection(_stopScratch3))
        using (ID2D1RadialGradientBrush sweepBrush = context.CreateRadialGradientBrush(
            new RadialGradientBrushProperties { Center = beamCenter, GradientOriginOffset = Vector2.Zero, RadiusX = outerRx, RadiusY = beamRy }, stops))
        {
            context.FillEllipse(new Ellipse(beamCenter, outerRx, beamRy), sweepBrush);
        }

        // Layer 2: Soft feathered incandescent specular core ribbon (zero hard 1px divider!)
        float coreRx = MathF.Max(8f, bodyRect.Width * 0.042f);
        float corePeak = 0.54f * dropBoost * alpha;
        _stopScratch3[0] = new GradientStop(0.00f, new Color4(1.0f, 0.98f, 0.96f, corePeak));
        _stopScratch3[1] = new GradientStop(0.45f, new Color4(pal.Glow1.R, pal.Glow1.G, pal.Glow1.B, corePeak * 0.48f));
        _stopScratch3[2] = new GradientStop(1.00f, new Color4(0f, 0f, 0f, 0f));

        using (ID2D1GradientStopCollection coreStops = context.CreateGradientStopCollection(_stopScratch3))
        using (ID2D1RadialGradientBrush coreBrush = context.CreateRadialGradientBrush(
            new RadialGradientBrushProperties { Center = beamCenter, GradientOriginOffset = Vector2.Zero, RadiusX = coreRx, RadiusY = beamRy * 0.90f }, coreStops))
        {
            context.FillEllipse(new Ellipse(beamCenter, coreRx, beamRy * 0.90f), coreBrush);
        }
    }

    private CodestyleSnippetPlan GetOrBuildSnippet(LyricDocument doc, in ClassicPhraseView phrase, uint songSeed, SongSection section)
    {
        SnippetCacheKey key = new(doc, phrase.LineIndex, songSeed, section);
        if (_cachedSnippet is not null && _cachedKey.Equals(key))
        {
            return _cachedSnippet;
        }
        _cachedSnippet = CodestyleTemplatePlanner.BuildSnippet(doc, in phrase, songSeed, section);
        _cachedKey = key;
        return _cachedSnippet;
    }

    private static float MeasureMaxLineWidth(
        TextLayoutCache textCache,
        CodestyleLinePlan[] lines,
        int count,
        float lyricFontSize,
        float scaffoldFontSize,
        float indentStep)
    {
        float maxW = 0f;
        for (int r = 0; r < count; r++)
        {
            CodestyleLinePlan row = lines[r];
            float rowW = row.IndentLevel * indentStep;
            for (int t = 0; t < row.Tokens.Count; t++)
            {
                CodestyleToken tok = row.Tokens[t];
                bool isLyric = tok.IsSungWord || tok.Role == CodestyleSyntaxRole.StringLiteral;
                float sz = isLyric ? lyricFontSize : scaffoldFontSize;
                FontWeight fw = isLyric ? FontWeight.Bold : FontWeight.Normal;
                (_, TextMeasurement tm) = textCache.GetMeasuredLayout(
                    tok.Text, CodeFontFamily, sz, 4096f, sz * 2f, fw, wordWrapping: WordWrapping.NoWrap);
                rowW += tm.WidthIncludingTrailingWhitespaceDip;
            }
            if (rowW > maxW) maxW = rowW;
        }
        return maxW;
    }

    private static float EvaluateSmoothActiveRow(
        CodestyleLinePlan[] visibleRows,
        int visibleCount,
        IReadOnlyList<ClassicWordCue> words,
        int activeVisIdx,
        double t,
        bool reducedMotion)
    {
        if (reducedMotion || activeVisIdx <= 0 || activeVisIdx >= visibleCount)
        {
            return activeVisIdx;
        }

        int firstWord = visibleRows[activeVisIdx].FirstWordIndex;
        if (firstWord <= 0 || firstWord >= words.Count)
        {
            return activeVisIdx;
        }

        float elapsed = (float)Math.Max(0.0, t - words[firstWord].StartSeconds);
        float spring = MotionMath.EvaluateSpring(elapsed, ScrollSpring);
        return (activeVisIdx - 1) + spring;
    }

    private readonly record struct SyntaxColors(
        RgbaColor Keyword,
        RgbaColor FunctionOrType,
        RgbaColor StringLiteral,
        RgbaColor Identifier,
        RgbaColor Punctuation,
        RgbaColor Comment,
        RgbaColor NumberOrConst);

    private static SyntaxColors BuildObsidianAuroraPalette(ScenePalette pal)
    {
        return new SyntaxColors(
            Keyword: RgbaColor.Lerp(RgbaColor.FromHex("#B58CE0"), pal.Accent2, 0.30f),
            FunctionOrType: RgbaColor.Lerp(RgbaColor.FromHex("#79BCEE"), pal.Accent1, 0.30f),
            StringLiteral: RgbaColor.Lerp(RgbaColor.FromHex("#FFF5E0"), pal.Ink, 0.55f),
            Identifier: RgbaColor.Lerp(RgbaColor.FromHex("#B8C5E0"), pal.Ink, 0.25f),
            Punctuation: RgbaColor.FromHex("#7683A3"),
            Comment: RgbaColor.FromHex("#6B789B"),
            NumberOrConst: RgbaColor.Lerp(RgbaColor.FromHex("#F2B67C"), pal.Accent1, 0.30f));
    }

    private static RgbaColor ResolveTokenColor(
        CodestyleSyntaxRole role,
        in SyntaxColors c,
        bool isActiveWord,
        float dropBoost,
        ScenePalette pal)
    {
        if (isActiveWord)
        {
            return dropBoost > 0.12f
                ? RgbaColor.Lerp(pal.Ink, pal.Glow1, 0.16f * dropBoost)
                : pal.Ink;
        }

        return role switch
        {
            CodestyleSyntaxRole.Keyword => c.Keyword,
            CodestyleSyntaxRole.FunctionOrType => c.FunctionOrType,
            CodestyleSyntaxRole.StringLiteral => c.StringLiteral,
            CodestyleSyntaxRole.Punctuation => c.Punctuation,
            CodestyleSyntaxRole.Comment => c.Comment,
            CodestyleSyntaxRole.NumberOrConst => c.NumberOrConst,
            _ => c.Identifier
        };
    }

    private void EnsureDeviceResources(ID2D1DeviceContext context)
    {
        using ID2D1Device device = context.Device;
        if (_brush is null || _cachedDevicePtr != device.NativePointer)
        {
            _p0Blur?.Dispose();
            _p0Blur = null;
            _p0Bmp?.Dispose();
            _p0Bmp = null;
            _p0Ctx?.Dispose();
            _p0Ctx = device.CreateDeviceContext(DeviceContextOptions.None);
            _brush?.Dispose();
            _brush = context.CreateSolidColorBrush(new Color4(1f, 1f, 1f, 1f));
            _cachedDevicePtr = device.NativePointer;
            _p0W = 0;
            _p0H = 0;
        }
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _p0Blur?.Dispose();
        _p0Bmp?.Dispose();
        _p0Ctx?.Dispose();
        _brush?.Dispose();
        _iconRenderer.Dispose();
    }

    private readonly record struct SnippetCacheKey(
        LyricDocument Document,
        int LineIndex,
        uint SongSeed,
        SongSection Section);
}

/// <summary>
/// S5 Codestyle scene renderer (<see cref="StyleId.Codestyle"/>):
/// Cinematic code editor in JetBrains Mono (4.5-7% height) with 10 rotating deterministic templates,
/// Obsidian Aurora syntax palette, hardware Gaussian-blurred P0 depth plane, feathered active-line aura,
/// IDE ghost-autocomplete typing, blinking #FF3B4E red block caret, inset minimap, and full-height drop compile sweep.
/// </summary>
public sealed class CodestyleSceneRenderer : ISceneRenderer, IDisposable
{
    private readonly CodestyleSceneCore _core = new();

    public StyleId StyleId => StyleId.Codestyle;
    public string DisplayName => "Codestyle";
    public string FamilyName => "Classic";
    public string Description => "Cinematic JetBrains Mono code editor with 10 rotating syntax templates, active-line aura, and blinking red block caret.";
    public bool PreservesCuratedPalette => false;
    public LookProfile? DefaultLookProfile => LookProfile.ForStyle(StyleId.Codestyle);

    public void Render(
        ID2D1DeviceContext context,
        IDWriteFactory writeFactory,
        TextLayoutCache textCache,
        in SceneFrameState state)
    {
        _core.Render(context, textCache, in state, StyleId.Codestyle, visualMode: false);
    }

    public void Dispose() => _core.Dispose();
}
