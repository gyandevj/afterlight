using System.Numerics;
using Afterlight.Core;
using Afterlight.Rendering.Text;
using Vortice.Direct2D1;
using Vortice.DirectWrite;
using Vortice.Mathematics;

namespace Afterlight.Rendering.Scenes.Classic;

/// <summary>
/// Fisheye scene renderer (<see cref="StyleId.Fisheye"/>):
/// Places the preceding, current, and following words in a tight vertical stack along a steady reading axis.
/// The focus word swells as if beneath a convex optical lens while its neighbors taper, recede, and soften.
/// Interpolates the lens smoothly between baselines and caps width for long words.
/// </summary>
public sealed class FisheyeSceneRenderer : ISceneRenderer
{
    public StyleId StyleId => StyleId.Fisheye;
    public string DisplayName => "Fisheye";
    public string FamilyName => "Classic";
    public string Description => "A convex optical lens magnifies the focus word while preceding and following neighbors taper in a tight vertical stack.";
    public bool PreservesCuratedPalette => false;

    public void Render(
        ID2D1DeviceContext context,
        IDWriteFactory writeFactory,
        TextLayoutCache textCache,
        in SceneFrameState state)
    {
        RenderLensStack(context, textCache, in state, includeIcons: false);
    }

    internal static void RenderLensStack(
        ID2D1DeviceContext context,
        TextLayoutCache textCache,
        in SceneFrameState state,
        bool includeIcons)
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
        float focusFontSize = Math.Clamp(h * 0.088f * textScale, 28f, 142f);
        float maxWordWidth = w * (includeIcons ? 0.64f : 0.74f);

        float continuousLensIndex = ComputeSmoothLensFocusIndex(in phrase, state.TimeSeconds, state.ReducedMotion);
        Vector2 lensCenter = new(w * 0.50f, h * 0.50f);

        // Subtle optical convex lens field & crosshair ticks behind the focus baseline
        DrawOpticalLensField(context, lensCenter, focusFontSize, state.Palette, phrase.PhraseFadeAlpha);

        Matrix3x2 prevTransform = context.Transform;

        // Render neighbors within [-2.6, +2.6] of the continuous lens center, back-to-front so focus word draws last on top
        int minIdx = Math.Max(0, (int)MathF.Floor(continuousLensIndex - 2.6f));
        int maxIdx = Math.Min(phrase.Words.Count - 1, (int)MathF.Ceiling(continuousLensIndex + 2.6f));

        List<int> drawOrder = new(maxIdx - minIdx + 1);
        for (int i = minIdx; i <= maxIdx; i++)
        {
            drawOrder.Add(i);
        }
        drawOrder.Sort((a, b) => MathF.Abs(b - continuousLensIndex).CompareTo(MathF.Abs(a - continuousLensIndex)));

        foreach (int idx in drawOrder)
        {
            ClassicWordCue word = phrase.Words[idx];
            float rel = idx - continuousLensIndex; // < 0: preceding (above), 0: focus, > 0: following (below)
            float absRel = MathF.Abs(rel);
            if (absRel > 2.55f)
            {
                continue;
            }

            // Convex spherical lens magnification curve: focus swells to 1.0, neighbors at +-1 taper to ~0.46, +-2 to ~0.23
            float lensMag = MathF.Exp(-MathF.Pow(absRel / 1.06f, 1.55f));
            float scaleX = 0.20f + 0.80f * lensMag;
            // Spherical foreshortening: outer baselines compress vertically as if wrapping over a convex cylinder
            float curvatureCos = MathF.Cos(Math.Clamp(absRel / 2.85f, 0f, 1f) * (MathF.PI * 0.42f));
            float scaleY = scaleX * (0.66f + 0.34f * curvatureCos);

            // Non-linear vertical baseline spacing: swells open around the focus word, compresses tightly in the periphery
            float sign = MathF.Sign(rel);
            float compressedDist = MathF.Tanh(absRel * 0.82f) * 1.52f + absRel * 0.22f;
            float rowY = lensCenter.Y + sign * compressedDist * (focusFontSize * 0.92f);

            // Measure at focus resolution so layout metrics & reserved icon space NEVER jump during the transition
            (IDWriteTextLayout layout, TextMeasurement metrics) = ShipSceneRenderer.MeasureClampedSingleLine(
                textCache,
                word.Text,
                state.FontFamilyName,
                focusFontSize,
                maxWordWidth,
                FontWeight.Bold);

            // Reserve icon slot before transition in FisheyeVisual so neighboring terms never jump horizontally
            bool hasIcon = includeIcons && word.Icon != Shared.SemanticIconKind.None;
            float iconDiameter = hasIcon ? (metrics.HeightDip * 0.72f) : 0f;
            float iconGap = hasIcon ? (metrics.HeightDip * 0.26f) : 0f;
            float totalGroupWidth = metrics.WidthDip + iconGap + iconDiameter;

            // Steady vertical reading axis centered at lensCenter.X
            Vector2 rowOrigin = new(lensCenter.X, rowY);
            Matrix3x2 lensMatrix = new(
                scaleX, 0f,
                0f, scaleY,
                rowOrigin.X * (1f - scaleX),
                rowOrigin.Y * (1f - scaleY));

            context.Transform = lensMatrix * prevTransform;

            float neighborAlpha = MathF.Exp(-MathF.Pow(absRel / 1.25f, 1.75f));
            // Following words (+1, +2) stay slightly quieter until the lens arrives
            if (rel > 0.15f)
            {
                neighborAlpha *= 0.78f;
            }
            float finalAlpha = Math.Clamp((0.12f + 0.88f * neighborAlpha) * phrase.PhraseFadeAlpha, 0f, 1f);

            RgbaColor wordColor = absRel < 0.35f
                ? RgbaColor.Lerp(state.Palette.PrimaryText, state.Palette.SecondaryText, absRel / 0.35f * 0.25f)
                : RgbaColor.Lerp(state.Palette.PrimaryText, state.Palette.SecondaryText, Math.Clamp(0.35f + absRel * 0.38f, 0f, 1f));

            float groupLeftX = lensCenter.X - totalGroupWidth * 0.5f;
            Vector2 textTopLeft = new(groupLeftX, rowY - metrics.HeightDip * 0.52f);

            // Feather-soft radial focus bloom fading smoothly to 0 (no hard oval rim)
            if (absRel < 0.45f)
            {
                float focusWeight = 1f - (absRel / 0.45f);
                float gx = Math.Max(16f, totalGroupWidth * 0.66f);
                float gy = Math.Max(12f, metrics.HeightDip * 0.78f);
                GradientStop[] glowStops =
                [
                    new GradientStop(0.00f, state.Palette.Highlight.ToColor4(0.048f * focusWeight * finalAlpha)),
                    new GradientStop(0.50f, state.Palette.Highlight.ToColor4(0.016f * focusWeight * finalAlpha)),
                    new GradientStop(1.00f, new Color4(0f, 0f, 0f, 0f))
                ];
                using ID2D1GradientStopCollection glowStopCol = context.CreateGradientStopCollection(glowStops);
                using ID2D1RadialGradientBrush glowBrush = context.CreateRadialGradientBrush(
                    new RadialGradientBrushProperties
                    {
                        Center = lensCenter,
                        GradientOriginOffset = Vector2.Zero,
                        RadiusX = gx,
                        RadiusY = gy
                    },
                    glowStopCol);
                context.FillEllipse(new Ellipse(lensCenter, gx, gy), glowBrush);
            }

            using (ID2D1SolidColorBrush textBrush = context.CreateSolidColorBrush(wordColor.ToColor4(finalAlpha)))
            {
                context.DrawTextLayout(textTopLeft, layout, textBrush, DrawTextOptions.EnableColorFont);
            }

            if (hasIcon)
            {
                Vector2 iconCenter = new(
                    groupLeftX + metrics.WidthDip + iconGap + iconDiameter * 0.5f,
                    rowY);

                RgbaColor iconBase = absRel < 0.45f
                    ? state.Palette.Highlight
                    : RgbaColor.Lerp(state.Palette.Highlight, state.Palette.SecondaryText, Math.Clamp(absRel * 0.55f, 0f, 0.85f));

                Shared.IconDictionary.DrawIcon(
                    context,
                    word.Icon,
                    iconCenter,
                    iconDiameter,
                    iconBase.ToColor4(finalAlpha),
                    strokeWidthDip: Math.Max(1.4f, focusFontSize * 0.024f),
                    drawSubtleFrame: true);
            }
        }

        context.Transform = prevTransform;
    }

    private static float ComputeSmoothLensFocusIndex(in ClassicPhraseView phrase, double timeSeconds, bool reducedMotion)
    {
        int active = phrase.ActiveWordIndex;
        if (reducedMotion || active <= 0)
        {
            return active;
        }

        ClassicWordCue current = phrase.Words[active];
        double elapsed = timeSeconds - current.StartSeconds;
        double wordDur = Math.Max(0.04, current.EndSeconds - current.StartSeconds);
        double glideWindow = Math.Clamp(Math.Min(0.15, wordDur * 0.55), 0.03, 0.16);

        if (elapsed < glideWindow)
        {
            float t = ClassicSceneTimingHelper.EaseInOutCubic((float)(elapsed / glideWindow));
            return (active - 1) + t;
        }

        return active;
    }

    private static void DrawOpticalLensField(
        ID2D1DeviceContext context,
        Vector2 center,
        float focusFontSize,
        PalettePreset palette,
        float phraseAlpha)
    {
        if (phraseAlpha <= 0.02f)
        {
            return;
        }

        float rx = focusFontSize * 3.6f;
        float ry = focusFontSize * 1.95f;

        GradientStop[] stops =
        [
            new GradientStop(0.00f, palette.Highlight.ToColor4(0.036f * phraseAlpha)),
            new GradientStop(0.55f, palette.SecondaryText.ToColor4(0.012f * phraseAlpha)),
            new GradientStop(1.00f, new Color4(0f, 0f, 0f, 0f))
        ];

        using ID2D1GradientStopCollection stopCol = context.CreateGradientStopCollection(stops);
        RadialGradientBrushProperties props = new()
        {
            Center = center,
            GradientOriginOffset = Vector2.Zero,
            RadiusX = rx,
            RadiusY = ry
        };
        using ID2D1RadialGradientBrush radial = context.CreateRadialGradientBrush(props, stopCol);
        context.FillEllipse(new Ellipse(center, rx, ry), radial);
    }
}
