using System.Numerics;
using Afterlight.Core;
using Afterlight.Rendering.Text;
using Vortice.Direct2D1;
using Vortice.DirectWrite;
using Vortice.Mathematics;

namespace Afterlight.Rendering.Scenes.Classic;

/// <summary>
/// Ship scene renderer (<see cref="StyleId.Ship"/>):
/// Builds an asymmetric wall of up to five recent words in shallow 3D.
/// Each word lands on its cue and joins the stack while the plane yaws gently around a stable focal point.
/// Alternating lengths and deterministic offsets make the edges ragged, and an occasional word carries a flat highlight strip.
/// </summary>
public sealed class ShipSceneRenderer : ISceneRenderer
{
    private const int MaxVisibleStackWords = 5;

    public StyleId StyleId => StyleId.Ship;
    public string DisplayName => "Ship";
    public string FamilyName => "Classic";
    public string Description => "An asymmetric wall of five recent words yaws gently in shallow 3D with occasional flat highlight strips.";
    public bool PreservesCuratedPalette => false;

    public void Render(
        ID2D1DeviceContext context,
        IDWriteFactory writeFactory,
        TextLayoutCache textCache,
        in SceneFrameState state)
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
        float baseFontSize = Math.Clamp(h * 0.068f * textScale, 24f, 118f);

        int activeIdx = phrase.ActiveWordIndex;
        int startIdx = Math.Max(0, activeIdx - (MaxVisibleStackWords - 1));
        int visibleCount = activeIdx - startIdx + 1;

        // Smooth stack upward scroll when more than 5 words have arrived in the phrase
        float scrollOffsetRows = 0f;
        if (activeIdx >= MaxVisibleStackWords)
        {
            ClassicWordCue newest = phrase.Words[activeIdx];
            float entry = ClassicSceneTimingHelper.ComputeWordEntryProgress(in newest, state.TimeSeconds, 0.18f, state.ReducedMotion);
            scrollOffsetRows = 1f - entry;
        }

        // Shallow 3D yaw & pitch around stable focal point (quiet enough to read across a room; 0 under ReducedMotion)
        double t = state.TimeSeconds;
        float yawAngle = state.ReducedMotion ? 0f : (0.11f + MathF.Sin((float)(t * 0.52 + 0.4)) * 0.14f); // visible shallow 3D yaw
        float pitchAngle = state.ReducedMotion ? 0f : (0.03f + MathF.Cos((float)(t * 0.36)) * 0.042f);
        float cosYaw = MathF.Cos(yawAngle);
        float sinYaw = MathF.Sin(yawAngle);

        Vector2 focalCenter = new(w * 0.48f, h * 0.50f);
        float rowPitchDip = baseFontSize * 1.46f;
        float stackTopY = focalCenter.Y - ((visibleCount - 1 - scrollOffsetRows) * 0.5f) * rowPitchDip;

        Matrix3x2 prevTransform = context.Transform;

        int highlightedIndex = ChooseHighlightWordIndex(phrase.Words, startIdx, activeIdx);

        for (int idx = startIdx; idx <= activeIdx; idx++)
        {
            ClassicWordCue word = phrase.Words[idx];
            int ageFromActive = activeIdx - idx;
            int slotInWindow = idx - startIdx;

            float entryProgress = ClassicSceneTimingHelper.ComputeWordEntryProgress(in word, t, 0.16f, state.ReducedMotion);
            if (entryProgress <= 0.001f)
            {
                continue;
            }

            DeterministicRng rng = new(state.DeterministicSeed, state.Document.TrackId, phrase.LineIndex, salt: idx * 37 + 11);

            // Asymmetric ragged horizontal offset + slight scale cadence per row
            float raggedStep = ((idx % 4) switch
            {
                0 => -0.92f,
                1 => 0.64f,
                2 => -0.34f,
                _ => 0.42f
            }) + rng.NextFloat(-0.22f, 0.24f);

            float rowFontScale = (idx == activeIdx) ? 1.08f : (0.88f + 0.07f * (idx % 2));
            float desiredFontSize = baseFontSize * rowFontScale;

            // Occasional deterministic flat highlight strip (1 focal word per stack)
            bool hasHighlightStrip = idx == highlightedIndex;

            FontWeight weight = (idx == activeIdx || hasHighlightStrip) ? FontWeight.Bold : FontWeight.SemiBold;
            float maxAllowedWidth = w * 0.72f;

            (IDWriteTextLayout layout, TextMeasurement metrics) = MeasureClampedSingleLine(
                textCache,
                word.Text,
                state.FontFamilyName,
                desiredFontSize,
                maxAllowedWidth,
                weight);

            float rowCenterY = stackTopY + (slotInWindow - scrollOffsetRows) * rowPitchDip;
            float rowLeftX = focalCenter.X - (metrics.WidthDip * 0.42f) + raggedStep * baseFontSize * 1.55f;

            // Clamp horizontally inside safe margins
            float safeMarginX = w * 0.09f;
            rowLeftX = Math.Clamp(rowLeftX, safeMarginX, Math.Max(safeMarginX, w - safeMarginX - metrics.WidthDip));

            // Shallow 3D projection: each row sits on the gently yawing plane with subtle Z depth offset
            float zRow = (rowLeftX + metrics.WidthDip * 0.5f - focalCenter.X) * sinYaw +
                         (rowCenterY - focalCenter.Y) * pitchAngle * 42f -
                         ageFromActive * 16f +
                         (1f - entryProgress) * (state.ReducedMotion ? 0f : 38f);

            float perspective = 1100f / Math.Max(450f, 1100f - zRow);
            float scaleX = cosYaw * perspective;
            float scaleY = perspective;
            float skewY = sinYaw * 0.085f;
            float skewX = -pitchAngle * 0.09f;

            float ageFade = ageFromActive switch
            {
                0 => 1.00f,
                1 => 0.86f,
                2 => 0.72f,
                3 => 0.56f,
                _ => 0.40f
            };

            // Oldest word at top of 5-word window fades as a 6th word pushes in
            if (slotInWindow == 0 && activeIdx >= MaxVisibleStackWords)
            {
                ageFade *= (0.35f + 0.65f * scrollOffsetRows);
            }

            float alpha = Math.Clamp(entryProgress * ageFade * phrase.PhraseFadeAlpha, 0f, 1f);
            float liftY = state.ReducedMotion ? 0f : (1f - entryProgress) * 14f;

            Vector2 rowAnchor = new(rowLeftX + metrics.WidthDip * 0.5f, rowCenterY + liftY);
            Matrix3x2 planeMatrix = new(
                scaleX, skewY,
                skewX, scaleY,
                rowAnchor.X - rowAnchor.X * scaleX - rowAnchor.Y * skewX,
                rowAnchor.Y - rowAnchor.X * skewY - rowAnchor.Y * scaleY);

            context.Transform = planeMatrix * prevTransform;

            Vector2 textTopLeft = new(rowLeftX, rowCenterY + liftY - metrics.HeightDip * 0.5f);

            if (hasHighlightStrip)
            {
                float padX = baseFontSize * 0.24f;
                float padY = -baseFontSize * 0.04f;
                float stripW = (metrics.WidthDip + padX * 2f) * (state.ReducedMotion ? 1f : (0.35f + 0.65f * entryProgress));
                Rect stripRect = new(
                    textTopLeft.X - padX,
                    textTopLeft.Y - padY,
                    stripW,
                    metrics.HeightDip + padY * 2f);

                // Subtle 3D drop plate behind highlight strip
                Rect shadowRect = new(stripRect.X + 4f, stripRect.Y + 4f, stripRect.Width, stripRect.Height);
                using (ID2D1SolidColorBrush shadowBrush = context.CreateSolidColorBrush(new Color4(0.03f, 0.03f, 0.05f, 0.55f * alpha)))
                {
                    ClassicSceneTimingHelper.FillRoundedBox(context, shadowRect, 4f, shadowBrush);
                }

                Color4 stripColor = state.Palette.Highlight.ToColor4(0.94f * alpha);
                using (ID2D1SolidColorBrush stripBrush = context.CreateSolidColorBrush(stripColor))
                {
                    ClassicSceneTimingHelper.FillRoundedBox(context, stripRect, 4f, stripBrush);
                }

                // High-contrast dark ink on the flat highlight strip
                Color4 inkColor = new(0.05f, 0.04f, 0.07f, alpha);
                using ID2D1SolidColorBrush inkBrush = context.CreateSolidColorBrush(inkColor);
                context.DrawTextLayout(textTopLeft, layout, inkBrush, DrawTextOptions.EnableColorFont);
            }
            else
            {
                RgbaColor baseTextColor = (idx == activeIdx)
                    ? state.Palette.PrimaryText
                    : RgbaColor.Lerp(state.Palette.PrimaryText, state.Palette.SecondaryText, Math.Min(1f, ageFromActive * 0.28f));

                using ID2D1SolidColorBrush textBrush = context.CreateSolidColorBrush(baseTextColor.ToColor4(alpha));
                context.DrawTextLayout(textTopLeft, layout, textBrush, DrawTextOptions.EnableColorFont);
            }
        }

        context.Transform = prevTransform;
    }

    private static int ChooseHighlightWordIndex(IReadOnlyList<ClassicWordCue> words, int startIdx, int activeIdx)
    {
        int bestIdx = activeIdx;
        int bestScore = -1;
        for (int i = startIdx; i <= activeIdx; i++)
        {
            int len = words[i].Text.Length;
            int score = len * 2 + ((i % 3 == 0) ? 5 : 0) + (i == activeIdx ? 3 : 0);
            if (score > bestScore)
            {
                bestScore = score;
                bestIdx = i;
            }
        }
        return bestIdx;
    }

    internal static (IDWriteTextLayout Layout, TextMeasurement Metrics) MeasureClampedSingleLine(
        TextLayoutCache textCache,
        string text,
        string fontFamily,
        float desiredFontSizeDip,
        float maxAllowedWidthDip,
        FontWeight weight)
    {
        (IDWriteTextLayout layout, TextMeasurement metrics) = textCache.GetMeasuredLayout(
            text,
            fontFamily,
            desiredFontSizeDip,
            maxWidthDip: 8192f,
            maxHeightDip: 2048f,
            fontWeight: weight,
            wordWrapping: WordWrapping.NoWrap);

        if (metrics.WidthDip > maxAllowedWidthDip && metrics.WidthDip > 1f)
        {
            float scale = Math.Max(0.28f, maxAllowedWidthDip / metrics.WidthDip);
            float clampedSize = Math.Max(14f, desiredFontSizeDip * scale);
            return textCache.GetMeasuredLayout(
                text,
                fontFamily,
                clampedSize,
                maxWidthDip: 8192f,
                maxHeightDip: 2048f,
                fontWeight: weight,
                wordWrapping: WordWrapping.NoWrap);
        }

        return (layout, metrics);
    }
}
