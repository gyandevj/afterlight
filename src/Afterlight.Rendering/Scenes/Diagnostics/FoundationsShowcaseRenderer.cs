using System.Numerics;
using Afterlight.Core;
using Afterlight.Core.Color;
using Afterlight.Core.Motion;
using Afterlight.Core.Typography;
using Afterlight.Rendering.Foundations;
using Afterlight.Rendering.Text;
using Vortice.Direct2D1;
using Vortice.DirectWrite;
using Vortice.Mathematics;

namespace Afterlight.Rendering.Scenes.Diagnostics;

/// <summary>
/// Stage 3A Foundations showcase scene: demonstrates all 5 typography tiers (T0-T4),
/// bundled OFL font pairings, karaoke wipe, 4 depth planes (P0-P3) with DoF blur,
/// 3-axis fluttering particles, and high-energy glow emitters for tone-map verification.
/// </summary>
public sealed class FoundationsShowcaseRenderer : ISceneRenderer, IDisposable
{
    private readonly KineticWordChoreographer _choreographer = new();
    private readonly DepthPlaneCompositor _depth = new();
    private readonly ParticleSystem _particles = new();
    private ID2D1SolidColorBrush? _brush;
    private bool _disposed;

    public StyleId StyleId => StyleId.Constellation;
    public string DisplayName => "Foundations Showcase";
    public string FamilyName => "Diagnostics";
    public string Description => "Typography tiers, depth planes, particles, and LookProfile post-chain.";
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
        CameraState cam = CameraRig.Evaluate(state.DeterministicSeed, 0, in state);
        _brush ??= context.CreateSolidColorBrush(new Color4(1f, 1f, 1f, 1f));

        // P0: Background blurred atmospheric dust + large ghost word
        int pxW = Math.Max(4, (int)MathF.Round(w * state.DpiScale));
        int pxH = Math.Max(4, (int)MathF.Round(h * state.DpiScale));
        _depth.DrawBlurredPlane(context, pxW, pxH, DepthPlaneCompositor.GetBlurStdDev(DepthPlane.P0_Background), ctx =>
        {
            _brush.Color = new Color4(pal.Glow2.R, pal.Glow2.G, pal.Glow2.B, 0.35f);
            ctx.FillEllipse(new Ellipse(new Vector2(w * 0.25f + cam.PanXDip * 0.2f, h * 0.35f), w * 0.16f, w * 0.16f), _brush);
            _brush.Color = new Color4(pal.Glow1.R, pal.Glow1.G, pal.Glow1.B, 0.42f);
            ctx.FillEllipse(new Ellipse(new Vector2(w * 0.74f + cam.PanXDip * 0.2f, h * 0.62f), w * 0.14f, w * 0.14f), _brush);
        });

        // P1: Midground particles (3-axis flutter) + overlapping luminous glow emitters for tone-map QA
        _particles.Render(context, state.DeterministicSeed, state.TimeSeconds, w, h,
            new Color4(pal.Accent1.R, pal.Accent1.G, pal.Accent1.B, 0.55f),
            densityScale: 0.75f, gustStrength: state.DropIntensity);

        _brush.Color = new Color4(pal.Glow1.R, pal.Glow1.G, pal.Glow1.B, 0.85f);
        context.FillEllipse(new Ellipse(new Vector2(w * 0.82f, h * 0.28f), 42f, 42f), _brush);
        _brush.Color = new Color4(pal.Glow2.R, pal.Glow2.G, pal.Glow2.B, 0.85f);
        context.FillEllipse(new Ellipse(new Vector2(w * 0.85f, h * 0.31f), 36f, 36f), _brush);
        _brush.Color = new Color4(1.0f, 0.78f, 0.45f, 0.90f);
        context.FillEllipse(new Ellipse(new Vector2(w * 0.835f, h * 0.295f), 22f, 22f), _brush);

        // P2: Sharp foreground — 5 Typography Tiers (T0..T4) + bundled OFL pairings + karaoke wipe
        Color4 ink = new(pal.Ink.R, pal.Ink.G, pal.Ink.B, 1f);
        Color4 ghost = new(pal.Ink.R, pal.Ink.G, pal.Ink.B, 0.30f);
        Color4 accent = new(pal.Accent1.R, pal.Accent1.G, pal.Accent1.B, 1f);

        var t0 = KineticWordChoreographer.Evaluate(5.0, 1.0, 3.0);
        _choreographer.DrawWord(context, textCache, "T0 MICRO · JETBRAINS MONO", "JetBrains Mono", h * 0.018f, w * 0.50f, h * 0.14f, w, in t0, accent, ghost);

        var t1 = KineticWordChoreographer.Evaluate(5.0, 1.0, 3.0);
        _choreographer.DrawWord(context, textCache, "T1 Small · Inter Tight", "Inter Tight", h * 0.035f, w * 0.50f, h * 0.23f, w, in t1, ink, ghost);

        var t2 = KineticWordChoreographer.Evaluate(5.0, 1.0, 3.0);
        _choreographer.DrawWord(context, textCache, "T2 Medium · Instrument Serif", "Instrument Serif", h * 0.062f, w * 0.50f, h * 0.34f, w, in t2, ink, ghost);

        var t3 = KineticWordChoreographer.Evaluate(5.0, 1.0, 3.0);
        _choreographer.DrawWord(context, textCache, "T3 Large · Syne", "Syne", h * 0.105f, w * 0.50f, h * 0.49f, w, in t3, ink, ghost);

        // Hero T4 mid-karaoke-wipe
        var t4 = KineticWordChoreographer.Evaluate(4.55, 4.0, 5.2);
        _choreographer.DrawWord(context, textCache, "AFTERLIGHT", "Anton", h * 0.185f, w * 0.50f, h * 0.71f, w, in t4, accent, ghost);

        // P3: Near-foreground bokeh specks
        _depth.DrawBlurredPlane(context, pxW, pxH, 14f, ctx =>
        {
            _brush.Color = new Color4(pal.Glow1.R, pal.Glow1.G, pal.Glow1.B, 0.22f);
            ctx.FillEllipse(new Ellipse(new Vector2(w * 0.14f + cam.PanXDip * 1.45f, h * 0.80f), 42f, 42f), _brush);
            ctx.FillEllipse(new Ellipse(new Vector2(w * 0.86f + cam.PanXDip * 1.45f, h * 0.20f), 36f, 36f), _brush);
        });
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _brush?.Dispose();
        _particles.Dispose();
        _depth.Dispose();
        _choreographer.Dispose();
    }
}
