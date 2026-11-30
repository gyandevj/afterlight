using System.Numerics;
using Afterlight.Core;
using Afterlight.Core.Color;
using Afterlight.Rendering.Text;
using Vortice.Direct2D1;
using Vortice.DirectWrite;
using Vortice.Mathematics;

namespace Afterlight.Rendering.Scenes.Diagnostics;

/// <summary>
/// Stage 3A Palette Sampler debug scene: visualizes the 7 OKLCH role bands
/// (bg, ink, accent1, accent2, glow1, glow2, signal), OKLCH L/C/H values, and >= 7:1 contrast.
/// </summary>
public sealed class PaletteSamplerRenderer : ISceneRenderer, IDisposable
{
    private ID2D1SolidColorBrush? _brush;
    private bool _disposed;

    public StyleId StyleId => StyleId.Constellation;
    public string DisplayName => "Palette Sampler";
    public string FamilyName => "Diagnostics";
    public string Description => "OKLCH role bands and WCAG contrast verification.";
    public bool PreservesCuratedPalette => false;

    public void Render(
        ID2D1DeviceContext context,
        IDWriteFactory writeFactory,
        TextLayoutCache textCache,
        in SceneFrameState state)
    {
        float w = state.WidthDip;
        float h = state.HeightDip;
        ScenePalette pal = state.ResolvedPalette ?? OklchColorEngine.FromPreset(state.Palette, StyleId.Constellation, 0, state.DeterministicSeed);
        _brush ??= context.CreateSolidColorBrush(new Color4(1f, 1f, 1f, 1f));

        // Background tint
        _brush.Color = new Color4(pal.Bg.R, pal.Bg.G, pal.Bg.B, 1f);
        context.FillRectangle(new Rect(0, 0, w, h), _brush);

        (string Name, RgbaColor Color)[] roles =
        [
            ("bg", pal.Bg),
            ("ink", pal.Ink),
            ("accent1", pal.Accent1),
            ("accent2", pal.Accent2),
            ("glow1", pal.Glow1),
            ("glow2", pal.Glow2),
            ("signal", pal.Signal)
        ];

        float pad = w * 0.06f;
        float cardW = (w - pad * 2f - 6f * 14f) / 7f;
        float cardH = h * 0.34f;
        float topY = h * 0.34f;

        IDWriteTextLayout title = textCache.GetOrCreateLayout(
            $"PALETTE SAMPLER · {state.Palette.Name.ToUpperInvariant()} · Contrast {OklchColorEngine.ComputeContrastRatio(pal.Ink, pal.Bg):0.0}:1",
            "JetBrains Mono", h * 0.032f, w * 0.9f, h * 0.1f, FontWeight.SemiBold, wordWrapping: WordWrapping.NoWrap);
        _brush.Color = new Color4(pal.Ink.R, pal.Ink.G, pal.Ink.B, 1f);
        context.DrawTextLayout(new Vector2(pad, h * 0.18f), title, _brush);

        for (int i = 0; i < roles.Length; i++)
        {
            float x = pad + i * (cardW + 14f);
            RgbaColor c = roles[i].Color;
            OklchColor ok = OklchColorEngine.FromRgba(c);

            _brush.Color = new Color4(c.R, c.G, c.B, 1f);
            context.FillRoundedRectangle(new RoundedRectangle(new System.Drawing.RectangleF(x, topY, cardW, cardH), 12f, 12f), _brush);

            _brush.Color = new Color4(1f, 1f, 1f, 0.18f);
            context.DrawRoundedRectangle(new RoundedRectangle(new System.Drawing.RectangleF(x, topY, cardW, cardH), 12f, 12f), _brush, 1.5f);

            string label = $"{roles[i].Name}\nL {ok.L:0.00}\nC {ok.C:0.00}\nH {ok.H:0}°";
            IDWriteTextLayout cap = textCache.GetOrCreateLayout(label, "JetBrains Mono", h * 0.020f, cardW, h * 0.2f, FontWeight.Medium);
            _brush.Color = new Color4(pal.Ink.R, pal.Ink.G, pal.Ink.B, 0.9f);
            context.DrawTextLayout(new Vector2(x + 4f, topY + cardH + 14f), cap, _brush);
        }
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _brush?.Dispose();
    }
}
