using System.Numerics;
using Afterlight.Core;
using Afterlight.Core.Color;
using Afterlight.Core.Motion;
using Afterlight.Rendering.Icons;
using Afterlight.Rendering.Scenes.Shared;
using Afterlight.Rendering.Text;
using Vortice.Direct2D1;
using Vortice.DirectWrite;
using Vortice.Mathematics;
using Vortice.WIC;

namespace Afterlight.Rendering.Scenes.Classic;

/// <summary>
/// Shared glass-sphere curved lens renderer for S2 Fisheye (no icons) and S4 Fisheye Visual (with icons).
/// Focus word swells to 16-22% height in Syne 800; neighbors follow s(d) = exp(-0.55 * |d|^1.3)
/// along a curved 3D sphere arc with barrel bulge and rim chromatic aberration.
/// </summary>
internal sealed class FisheyeLensCore : IDisposable
{
    private readonly RichIconRenderer _iconRenderer = new();
    private ID2D1SolidColorBrush? _brush;
    private bool _disposed;

    public IconVisualStyle IconStyle { get; set; } = IconVisualStyle.Fluent3D;
    public IWICImagingFactory? WicFactory { get; set; }

    public void Render(
        ID2D1DeviceContext context,
        TextLayoutCache textCache,
        in SceneFrameState state,
        StyleId styleId,
        bool showIcons)
    {
        if (ClassicSceneTimingHelper.ShouldSkipRender(in state) ||
            !ClassicSceneTimingHelper.TryResolveActivePhrase(in state, out ClassicPhraseView phrase))
        {
            return;
        }

        float w = state.WidthDip;
        float h = state.HeightDip;
        double t = state.TimeSeconds;
        uint songSeed = SeedHelper.ComputeSongSeed(state.Document.TrackId, state.DeterministicSeed);
        ScenePalette pal = state.ResolvedPalette ?? OklchColorEngine.FromPreset(state.Palette, styleId, phrase.LineIndex, songSeed);
        _brush ??= context.CreateSolidColorBrush(new Color4(1f, 1f, 1f, 1f));

        // Continuous focus index across the phrase
        float focusPos = phrase.ActiveWordIndex;
        if (phrase.ActiveWordIndex >= 0 && phrase.ActiveWordIndex < phrase.Words.Count)
        {
            ClassicWordCue aw = phrase.Words[phrase.ActiveWordIndex];
            double dur = Math.Max(0.05, aw.EndSeconds - aw.StartSeconds);
            float u = (float)Math.Clamp((t - aw.StartSeconds) / dur, 0.0, 1.0);
            focusPos = phrase.ActiveWordIndex + MotionMath.Ease(u, EasingKind.SineInOut) * 0.22f;
        }

        // Subtle glass-sphere rim highlight
        float lensR = MathF.Min(w, h) * 0.44f * (state.IsDropActive ? 0.95f : 1.0f);
        _brush.Color = new Color4(pal.Accent1.R, pal.Accent1.G, pal.Accent1.B, 0.05f * phrase.PhraseFadeAlpha);
        context.DrawEllipse(new Ellipse(new Vector2(w * 0.5f, h * 0.5f), lensR * 1.15f, lensR * 0.88f), _brush, 1.2f);

        float kBarrel = 0.42f + 0.16f * state.AudioEnvelope + (state.IsDropActive ? 0.12f : 0f);
        float maxHeroSize = Math.Clamp(h * (state.IsDropActive ? 0.215f : 0.185f) * state.TextSizeScale, 44f, h * 0.22f);

        for (int i = 0; i < phrase.Words.Count; i++)
        {
            float d = i - focusPos;
            float absD = MathF.Abs(d);
            if (absD > 3.6f) continue;

            // Steep Bible S2/S4 falloff: s(d) = exp(-0.78 * |d|^1.25)
            float s = MathF.Exp(-0.78f * MathF.Pow(absD, 1.25f));
            float fontSize = MathF.Max(11f, maxHeroSize * s);

            // Barrel distortion + curved 3D sphere arc (extra vertical clearance around hero word)
            float normY = d / 3.2f;
            float rBarrel = normY * (1f + kBarrel * normY * normY);
            float heroClearance = MathF.Sign(d) * h * 0.085f * MathF.Tanh(absD * 2.0f);
            float y = Math.Clamp(h * 0.5f + rBarrel * h * 0.36f + heroClearance, h * 0.09f, h * 0.91f);
            float xArc = MathF.Sin(d * 0.42f) * w * 0.075f * ((phrase.LineIndex % 2 == 0) ? 1f : -1f);
            float x = w * 0.5f + xArc;

            float foreshortenY = MathF.Max(0.45f, MathF.Cos(MathF.Min(1.1f, absD * 0.30f)));
            float alpha = Math.Clamp(s * 1.15f, 0.12f, 1.0f) * phrase.PhraseFadeAlpha;

            bool isFocus = absD < 0.55f;
            string font = isFocus ? "Syne" : "Inter Tight";
            FontWeight weight = isFocus ? FontWeight.ExtraBold : FontWeight.Medium;

            IDWriteTextLayout layout = textCache.GetOrCreateLayout(
                phrase.Words[i].Text, font, fontSize, w * 0.84f, h * 0.35f,
                weight, wordWrapping: WordWrapping.NoWrap);
            TextMeasurement m = TextLayoutCache.Measure(layout);
            float clampScale = m.WidthDip > w * 0.84f ? (w * 0.84f / m.WidthDip) : 1f;

            Vector2 wordCenter = new(x, y);
            Matrix3x2 prev = context.Transform;
            context.Transform = Matrix3x2.CreateScale(clampScale, clampScale * foreshortenY, wordCenter) * prev;

            Vector2 topLeft = new(x - m.WidthDip * 0.5f, y - m.HeightDip * 0.5f);

            // Rim chromatic aberration on outer neighbors
            if (absD > 0.7f)
            {
                float caOffset = MathF.Min(2.4f, absD * 0.8f);
                _brush.Color = new Color4(1f, 0.25f, 0.35f, alpha * 0.38f);
                context.DrawTextLayout(topLeft + new Vector2(-caOffset, 0f), layout, _brush, DrawTextOptions.EnableColorFont);
                _brush.Color = new Color4(0.25f, 0.65f, 1f, alpha * 0.38f);
                context.DrawTextLayout(topLeft + new Vector2(caOffset, 0f), layout, _brush, DrawTextOptions.EnableColorFont);
            }

            _brush.Color = isFocus
                ? new Color4(pal.Ink.R, pal.Ink.G, pal.Ink.B, alpha)
                : new Color4(pal.Accent1.R * 0.4f + pal.Ink.R * 0.6f, pal.Accent1.G * 0.4f + pal.Ink.G * 0.6f, pal.Accent1.B * 0.4f + pal.Ink.B * 0.6f, alpha);
            context.DrawTextLayout(topLeft, layout, _brush, DrawTextOptions.EnableColorFont);
            context.Transform = prev;

            if (showIcons)
            {
                SemanticIconKind kind = SemanticIconKind.None;
                string? literal = null;
                if (IconDictionary.TryExtractUnicodeEmoji(phrase.Words[i].Text, out string em, out SemanticIconKind mapped))
                {
                    literal = em;
                    kind = mapped;
                }
                else if (IconDictionary.TryMatch(phrase.Words[i].Text, out SemanticIconKind wordKind))
                {
                    kind = wordKind;
                }

                if (kind != SemanticIconKind.None || literal is not null)
                {
                    float icSize = fontSize * clampScale * 0.90f;
                    Vector2 icCenter = new(x + m.WidthDip * clampScale * 0.5f + icSize * 0.65f, y);
                    if (icCenter.X + icSize * 0.5f < w * 0.94f)
                    {
                        _iconRenderer.DrawIcon(context, textCache, WicFactory, kind, literal, IconStyle, icCenter, icSize, alpha);
                    }
                }
            }
        }
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _brush?.Dispose();
        _iconRenderer.Dispose();
    }
}
