using System.Numerics;
using Afterlight.Core;
using Afterlight.Core.Color;
using Afterlight.Core.Motion;
using Afterlight.Core.Typography;
using Afterlight.Rendering.Icons;
using Afterlight.Rendering.Scenes.Shared;
using Afterlight.Rendering.Text;
using Vortice.Direct2D1;
using Vortice.DirectWrite;
using Vortice.Mathematics;
using Vortice.WIC;

namespace Afterlight.Rendering.Scenes.Classic;

/// <summary>
/// S3 Visual (Bible S3):
/// Joyful, loud, confident title card with importance-driven tiers (T1-T4, hero 16-22%),
/// Bricolage Grotesque 800 + Nunito 700, Fluent 3D / ColorEmoji / CuteVector icons,
/// P0 color wash + P1 ghosted background icon + P2 multi-row poster stack.
/// </summary>
public sealed class VisualSceneRenderer : ISceneRenderer, IDisposable
{
    private readonly RichIconRenderer _iconRenderer = new();
    private readonly KineticWordChoreographer _choreographer = new();
    private ID2D1SolidColorBrush? _brush;
    private ID2D1RadialGradientBrush? _washBrush;
    private ID2D1GradientStopCollection? _washStops;
    private int _washLineIndex = int.MinValue;
    private bool _disposed;

    public IconVisualStyle IconStyle { get; set; } = IconVisualStyle.Fluent3D;
    public IWICImagingFactory? WicFactory { get; set; }

    public StyleId StyleId => StyleId.Visual;
    public string DisplayName => "Visual";
    public string FamilyName => "Classic";
    public string Description => "Bold multi-tier typography paired with Fluent 3D / color emoji beside key words.";
    public bool PreservesCuratedPalette => false;
    public LookProfile? DefaultLookProfile => LookProfile.ForStyle(StyleId.Visual);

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

        float w = state.WidthDip;
        float h = state.HeightDip;
        uint songSeed = SeedHelper.ComputeSongSeed(state.Document.TrackId, state.DeterministicSeed);
        ScenePalette pal = state.ResolvedPalette ?? OklchColorEngine.FromPreset(state.Palette, StyleId.Visual, phrase.LineIndex, songSeed);
        _brush ??= context.CreateSolidColorBrush(new Color4(1f, 1f, 1f, 1f));

        // Build LyricWord list for importance tiering
        var lyricWords = new LyricWord[phrase.Words.Count];
        var tokens = new string[phrase.Words.Count];
        for (int i = 0; i < phrase.Words.Count; i++)
        {
            ClassicWordCue c = phrase.Words[i];
            lyricWords[i] = new LyricWord(c.Text, c.StartSeconds, c.EndSeconds, c.IndexInPhrase);
            tokens[i] = c.Text;
        }

        TypeTier[] tiers = WordImportanceScorer.AssignPhraseTiers(lyricWords, state.AudioEnvelope, state.IsDropActive);

        // Resolve per-word icon (phrase window -> literal Unicode emoji -> single word),
        // skipping consecutive duplicate semantic icons so adjacent words don't repeat identical suns/stars.
        var icons = new (SemanticIconKind Kind, string? LiteralEmoji)[phrase.Words.Count];
        SemanticIconKind primaryIcon = SemanticIconKind.None;
        SemanticIconKind prevMatchedKind = SemanticIconKind.None;
        for (int i = 0; i < phrase.Words.Count; i++)
        {
            SemanticIconKind kind = SemanticIconKind.None;
            string? literal = null;
            if (IconDictionary.TryExtractUnicodeEmoji(tokens[i], out string em, out SemanticIconKind mapped))
            {
                literal = em;
                kind = mapped;
            }
            else if (IconDictionary.TryMatchPhraseWindow(tokens, i, out SemanticIconKind phraseKind))
            {
                kind = phraseKind;
            }
            else if (IconDictionary.TryMatch(tokens[i], out SemanticIconKind wordKind))
            {
                kind = wordKind;
            }

            if (literal is null && kind != SemanticIconKind.None && kind == prevMatchedKind)
            {
                kind = SemanticIconKind.None;
            }
            else if (kind != SemanticIconKind.None)
            {
                prevMatchedKind = kind;
            }

            icons[i] = (kind, literal);
            if (primaryIcon == SemanticIconKind.None && kind != SemanticIconKind.None) primaryIcon = kind;
        }

        // P0: soft centered radial album-tinted wash (zero hard edge)
        if (_washBrush is null || _washLineIndex != phrase.LineIndex)
        {
            _washBrush?.Dispose();
            _washStops?.Dispose();
            _washStops = context.CreateGradientStopCollection(
            [
                new GradientStop(0.00f, new Color4(pal.Accent1.R, pal.Accent1.G, pal.Accent1.B, 1.0f)),
                new GradientStop(0.55f, new Color4(pal.Accent1.R, pal.Accent1.G, pal.Accent1.B, 0.35f)),
                new GradientStop(1.00f, new Color4(pal.Accent1.R, pal.Accent1.G, pal.Accent1.B, 0.0f))
            ]);
            _washBrush = context.CreateRadialGradientBrush(new RadialGradientBrushProperties(), _washStops);
            _washLineIndex = phrase.LineIndex;
        }
        float washRadius = MathF.Min(w, h) * 0.52f;
        _washBrush.Center = new Vector2(w * 0.5f, h * 0.5f);
        _washBrush.RadiusX = washRadius;
        _washBrush.RadiusY = washRadius;
        _washBrush.Opacity = 0.09f * phrase.PhraseFadeAlpha;
        context.FillEllipse(new Ellipse(new Vector2(w * 0.5f, h * 0.5f), washRadius, washRadius), _washBrush);

        // P1: subtle outer-corner ambient Fluent 3D icon (never overlapping center lyric rows)
        if (primaryIcon != SemanticIconKind.None)
        {
            Vector2 p1Center = (phrase.LineIndex % 2 == 0) ? new Vector2(w * 0.89f, h * 0.19f) : new Vector2(w * 0.11f, h * 0.81f);
            _iconRenderer.DrawIcon(context, textCache, WicFactory, primaryIcon, null, IconStyle,
                p1Center, h * 0.19f, 0.055f * phrase.PhraseFadeAlpha,
                rotationRadians: 0.08f * MathF.Sin((float)state.TimeSeconds * 0.6f));
        }

        // P2: Pack words into centered rows (2-4 per row, or 1-word hero with icon above)
        double t = state.TimeSeconds;
        Color4 ink = new(pal.Ink.R, pal.Ink.G, pal.Ink.B, phrase.PhraseFadeAlpha);
        // Unsung words stay clearly legible (>= 4.5:1 grayscale contrast) while still stepping back cleanly behind active ink
        Color4 ghost = new(pal.Ink.R, pal.Ink.G, pal.Ink.B, 0.92f * phrase.PhraseFadeAlpha);
        Color4 accent = new(pal.Accent1.R, pal.Accent1.G, pal.Accent1.B, phrase.PhraseFadeAlpha);

        if (phrase.Words.Count == 1)
        {
            float heroSize = Math.Clamp(h * 0.20f * state.TextSizeScale, 42f, h * 0.23f);
            WordChoreographyState cs = KineticWordChoreographer.Evaluate(t, phrase.Words[0].StartSeconds, phrase.Words[0].EndSeconds);
            if (icons[0].Kind != SemanticIconKind.None || icons[0].LiteralEmoji is not null)
            {
                float pop = MotionMath.EvaluateSpring((float)Math.Max(0.0, t - phrase.Words[0].StartSeconds), SpringPreset.Bouncy);
                _iconRenderer.DrawIcon(context, textCache, WicFactory, icons[0].Kind, icons[0].LiteralEmoji, IconStyle,
                    new Vector2(w * 0.5f, h * 0.32f), heroSize * 0.95f * (0.4f + 0.6f * pop), cs.Opacity * phrase.PhraseFadeAlpha);
            }
            _choreographer.DrawWord(context, textCache, phrase.Words[0].Text, "Bricolage Grotesque", heroSize, w * 0.5f, h * 0.60f, w * 0.84f, in cs, accent, ghost);
            return;
        }

        // Multi-word row packing
        int wordsPerRow = phrase.Words.Count <= 4 ? 2 : (phrase.Words.Count <= 8 ? 3 : 4);
        int rowCount = (phrase.Words.Count + wordsPerRow - 1) / wordsPerRow;
        float rowSpacing = MathF.Min(h * 0.22f, (h * 0.72f) / Math.Max(1, rowCount));
        float startY = h * 0.5f - (rowCount - 1) * rowSpacing * 0.5f;

        for (int r = 0; r < rowCount; r++)
        {
            int i0 = r * wordsPerRow;
            int i1 = Math.Min(phrase.Words.Count, i0 + wordsPerRow);
            int countInRow = i1 - i0;
            float rowY = startY + r * rowSpacing;

            // Measure row widths
            var widths = new float[countInRow];
            var fontSizes = new float[countInRow];
            var fonts = new string[countInRow];
            float totalRowW = 0f;
            float gap = w * 0.022f;

            for (int k = 0; k < countInRow; k++)
            {
                int idx = i0 + k;
                TypeTier tier = tiers[idx];
                float frac = tier switch
                {
                    TypeTier.T4_Hero => state.IsDropActive ? 0.21f : 0.17f,
                    TypeTier.T3_Large => 0.105f,
                    TypeTier.T2_Medium => 0.062f,
                    _ => 0.036f
                };
                fontSizes[k] = Math.Clamp(h * frac * state.TextSizeScale, 16f, h * 0.22f);
                fonts[k] = tier >= TypeTier.T3_Large ? "Bricolage Grotesque" : "Nunito";

                IDWriteTextLayout lay = textCache.GetOrCreateLayout(
                    phrase.Words[idx].Text, fonts[k], fontSizes[k], w * 0.82f, h * 0.3f,
                    tier >= TypeTier.T3_Large ? FontWeight.ExtraBold : FontWeight.Bold,
                    wordWrapping: WordWrapping.NoWrap);
                widths[k] = TextLayoutCache.Measure(lay).WidthDip;
                bool hasIc = icons[idx].Kind != SemanticIconKind.None || icons[idx].LiteralEmoji is not null;
                if (hasIc) widths[k] += fontSizes[k] * 1.30f;
                totalRowW += widths[k];
            }
            totalRowW += gap * Math.Max(0, countInRow - 1);
            float rowScale = totalRowW > w * 0.84f ? (w * 0.84f / totalRowW) : 1f;
            float cursorX = w * 0.5f - (totalRowW * rowScale) * 0.5f;

            for (int k = 0; k < countInRow; k++)
            {
                int idx = i0 + k;
                float slotW = widths[k] * rowScale;
                float fSize = fontSizes[k] * rowScale;
                bool hasIc = icons[idx].Kind != SemanticIconKind.None || icons[idx].LiteralEmoji is not null;
                float icSize = hasIc ? fSize * 0.86f : 0f;
                float icSlotW = hasIc ? fSize * 1.30f : 0f;
                bool iconLeads = (r % 2 == 1);

                WordChoreographyState rawCs = KineticWordChoreographer.Evaluate(t, phrase.Words[idx].StartSeconds, phrase.Words[idx].EndSeconds);
                WordChoreographyState cs = rawCs.Phase is WordChoreographyPhase.Future or WordChoreographyPhase.PreRoll
                    ? rawCs with { Opacity = MathF.Max(rawCs.Opacity, 0.58f) }
                    : rawCs;
                Color4 wordInk = tiers[idx] == TypeTier.T4_Hero ? accent : ink;

                float textCenterX = cursorX + (hasIc && iconLeads ? icSlotW : 0f) + (slotW - icSlotW) * 0.5f;
                _choreographer.DrawWord(context, textCache, phrase.Words[idx].Text, fonts[k], fSize, textCenterX, rowY, w * 0.84f, in cs, wordInk, ghost);

                if (hasIc)
                {
                    float pop = t >= phrase.Words[idx].StartSeconds
                        ? (0.4f + 0.6f * MotionMath.EvaluateSpring((float)(t - phrase.Words[idx].StartSeconds), SpringPreset.Bouncy))
                        : 0.85f;
                    float icAlpha = t >= phrase.Words[idx].StartSeconds ? cs.Opacity * phrase.PhraseFadeAlpha : 0.42f * phrase.PhraseFadeAlpha;
                    float bob = 2.0f * MathF.Sin((float)t * 3.2f + idx * 1.3f);
                    float icX = iconLeads ? (cursorX + icSize * 0.52f) : (cursorX + slotW - icSize * 0.52f);
                    _iconRenderer.DrawIcon(context, textCache, WicFactory, icons[idx].Kind, icons[idx].LiteralEmoji, IconStyle,
                        new Vector2(icX, rowY + bob), icSize * pop, icAlpha,
                        rotationRadians: (idx % 2 == 0 ? 1f : -1f) * 0.08f * (1f - Math.Clamp(pop, 0f, 1f)));
                }

                cursorX += slotW + gap * rowScale;
            }
        }
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _washBrush?.Dispose();
        _washStops?.Dispose();
        _brush?.Dispose();
        _choreographer.Dispose();
        _iconRenderer.Dispose();
    }
}
