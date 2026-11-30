using System.Numerics;
using Afterlight.Core;
using Afterlight.Rendering.Scenes.Shared;
using Afterlight.Rendering.Text;
using Vortice.Direct2D1;
using Vortice.DirectWrite;
using Vortice.Mathematics;

namespace Afterlight.Rendering.Scenes.Classic;

/// <summary>
/// Visual scene renderer (<see cref="StyleId.Visual"/>):
/// Composes a restrained centered stack where a matched semantic symbol from <see cref="IconDictionary"/>
/// arrives beside a concrete noun or action on its cue with consistent stroke weight and gentle scale-in.
/// Words without a suitable symbol still form a complete balanced scene.
/// </summary>
public sealed class VisualSceneRenderer : ISceneRenderer
{
    private const int MaxStackRows = 4;

    public StyleId StyleId => StyleId.Visual;
    public string DisplayName => "Visual";
    public string FamilyName => "Classic";
    public string Description => "A restrained centered typographic stack where matched vector symbols arrive beside concrete nouns and actions.";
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
        float heroFontSize = Math.Clamp(h * 0.068f * textScale, 24f, 114f);
        float contextFontSize = heroFontSize * 0.58f;
        float maxWordWidth = w * 0.66f;

        int activeIdx = phrase.ActiveWordIndex;
        int startIdx = Math.Max(0, activeIdx - (MaxStackRows - 1));
        int count = activeIdx - startIdx + 1;

        ClassicWordCue activeWord = phrase.Words[activeIdx];
        float activeEntry = ClassicSceneTimingHelper.ComputeWordEntryProgress(in activeWord, state.TimeSeconds, 0.16f, state.ReducedMotion);
        float liftFraction = (activeIdx >= MaxStackRows && !state.ReducedMotion) ? (1f - activeEntry) : 0f;

        // Pre-measure visible stack items so vertical centering is balanced and steady
        Span<float> rowHeights = stackalloc float[count];
        float totalHeight = 0f;
        float rowGap = heroFontSize * 0.34f;

        for (int i = 0; i < count; i++)
        {
            int wordIdx = startIdx + i;
            bool isCurrent = wordIdx == activeIdx;
            float hEst = isCurrent ? heroFontSize * 1.18f : contextFontSize * 1.18f;
            rowHeights[i] = hEst;
            totalHeight += hEst;
            if (i > 0)
            {
                totalHeight += rowGap;
            }
        }

        float currentY = (h - totalHeight) * 0.50f + liftFraction * (contextFontSize * 0.75f);
        Matrix3x2 prevTransform = context.Transform;

        for (int i = 0; i < count; i++)
        {
            int wordIdx = startIdx + i;
            ClassicWordCue word = phrase.Words[wordIdx];
            bool isCurrent = wordIdx == activeIdx;
            int age = activeIdx - wordIdx;

            float entry = ClassicSceneTimingHelper.ComputeWordEntryProgress(in word, state.TimeSeconds, 0.17f, state.ReducedMotion);
            float targetFontSize = isCurrent ? heroFontSize : contextFontSize;
            FontWeight weight = isCurrent ? FontWeight.SemiBold : FontWeight.Medium;

            (IDWriteTextLayout layout, TextMeasurement metrics) = ShipSceneRenderer.MeasureClampedSingleLine(
                textCache,
                word.Text,
                state.FontFamilyName,
                targetFontSize,
                maxWordWidth,
                weight);

            bool hasIcon = word.Icon != SemanticIconKind.None;
            float iconSize = hasIcon ? (metrics.HeightDip * 0.76f) : 0f;
            float iconGap = hasIcon ? (metrics.HeightDip * 0.28f) : 0f;
            float totalRowWidth = metrics.WidthDip + iconGap + iconSize;

            float rowCenterY = currentY + rowHeights[i] * 0.5f;
            currentY += rowHeights[i] + rowGap;

            float ageAlpha = age switch
            {
                0 => 1.00f,
                1 => 0.62f,
                2 => 0.42f,
                _ => 0.26f
            };

            if (i == 0 && activeIdx >= MaxStackRows)
            {
                ageAlpha *= (0.35f + 0.65f * liftFraction);
            }

            float alpha = Math.Clamp(entry * ageAlpha * phrase.PhraseFadeAlpha, 0f, 1f);
            float ySlide = (isCurrent && !state.ReducedMotion) ? (1f - entry) * 10f : 0f;

            float rowLeftX = (w - totalRowWidth) * 0.5f;
            Vector2 textTopLeft = new(rowLeftX, rowCenterY + ySlide - metrics.HeightDip * 0.5f);

            RgbaColor textColor = isCurrent
                ? state.Palette.PrimaryText
                : RgbaColor.Lerp(state.Palette.PrimaryText, state.Palette.SecondaryText, Math.Min(1f, 0.45f + age * 0.22f));

            using (ID2D1SolidColorBrush textBrush = context.CreateSolidColorBrush(textColor.ToColor4(alpha)))
            {
                context.DrawTextLayout(textTopLeft, layout, textBrush, DrawTextOptions.EnableColorFont);
            }

            if (hasIcon)
            {
                Vector2 iconCenter = new(
                    rowLeftX + metrics.WidthDip + iconGap + iconSize * 0.5f,
                    rowCenterY + ySlide);

                // Gentle scale-in on cue (0.68 -> 1.0)
                float iconScale = state.ReducedMotion ? 1f : (0.68f + 0.32f * entry);
                context.Transform = Matrix3x2.CreateScale(iconScale, iconScale, iconCenter) * prevTransform;

                RgbaColor iconColor = isCurrent
                    ? state.Palette.Highlight
                    : RgbaColor.Lerp(state.Palette.Highlight, state.Palette.SecondaryText, 0.45f);

                IconDictionary.DrawIcon(
                    context,
                    word.Icon,
                    iconCenter,
                    iconSize,
                    iconColor.ToColor4(alpha),
                    strokeWidthDip: Math.Max(1.4f, heroFontSize * 0.025f),
                    drawSubtleFrame: true);

                context.Transform = prevTransform;
            }
        }

        // Restrained horizontal baseline rule below the centered stack
        using ID2D1SolidColorBrush ruleBrush = context.CreateSolidColorBrush(state.Palette.SecondaryText.ToColor4(0.16f * phrase.PhraseFadeAlpha));
        float ruleW = heroFontSize * 1.4f;
        float ruleY = currentY + heroFontSize * 0.12f;
        context.DrawLine(new Vector2(w * 0.5f - ruleW * 0.5f, ruleY), new Vector2(w * 0.5f + ruleW * 0.5f, ruleY), ruleBrush, 1.0f);
    }
}
