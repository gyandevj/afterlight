using System.Numerics;
using Afterlight.Core;
using Afterlight.Core.Motion;
using Afterlight.Rendering.Capture;
using Afterlight.Rendering.Lighting;
using Afterlight.Rendering.Platform;
using Vortice.Direct2D1;
using Vortice.Mathematics;

namespace Afterlight.Rendering.Foundations;

/// <summary>
/// 320ms depth-push crossfade controller for smooth style switching (P-41):
/// outgoing style scales 1.0 -> 0.90 while incoming scales 1.08 -> 1.0 with ExpoOut easing.
/// </summary>
public sealed class StyleTransitionController : IDisposable
{
    public const double TransitionDurationSeconds = 0.32;

    private ISceneRenderer? _outgoingRenderer;
    private ISceneRenderer? _activeRenderer;
    private double _transitionStartWallSeconds;
    private bool _isTransitioning;
    private OffscreenRenderTarget? _outTarget;
    private OffscreenRenderTarget? _inTarget;
    private bool _disposed;

    public bool IsTransitioning => _isTransitioning;

    public void NotifyStyle(ISceneRenderer nextRenderer, double wallTimeSeconds)
    {
        if (_activeRenderer is null)
        {
            _activeRenderer = nextRenderer;
            return;
        }

        if (_activeRenderer.StyleId == nextRenderer.StyleId)
        {
            return;
        }

        _outgoingRenderer = _activeRenderer;
        _activeRenderer = nextRenderer;
        _transitionStartWallSeconds = wallTimeSeconds;
        _isTransitioning = true;
    }

    public float EvaluateProgress(double wallTimeSeconds)
    {
        if (!_isTransitioning) return 1f;
        double elapsed = wallTimeSeconds - _transitionStartWallSeconds;
        if (elapsed >= TransitionDurationSeconds)
        {
            _isTransitioning = false;
            _outgoingRenderer = null;
            return 1f;
        }
        float u = (float)Math.Clamp(elapsed / TransitionDurationSeconds, 0.0, 1.0);
        return MotionMath.Ease(u, EasingKind.ExpoOut);
    }

    public void RenderWithTransition(
        GpuRenderDevice gpu,
        StageCompositor compositor,
        ID2D1Bitmap1 finalTarget,
        ISceneRenderer incomingRenderer,
        in SceneFrameState state,
        StageLayerMode layerMode,
        StageBackgroundMode backgroundMode,
        in PerimeterLightOptions lightOptions,
        double wallTimeSeconds)
    {
        NotifyStyle(incomingRenderer, wallTimeSeconds);
        float p = EvaluateProgress(wallTimeSeconds);

        if (!_isTransitioning || _outgoingRenderer is null || state.ReducedMotion)
        {
            compositor.RenderFrame(finalTarget, incomingRenderer, in state, layerMode, backgroundMode, in lightOptions);
            return;
        }

        int wPx = Math.Max(8, (int)MathF.Round(state.WidthDip * state.DpiScale));
        int hPx = Math.Max(8, (int)MathF.Round(state.HeightDip * state.DpiScale));
        EnsureTargets(gpu, wPx, hPx, state.DpiScale);

        compositor.RenderFrame(_outTarget!.TargetBitmap, _outgoingRenderer, in state, StageLayerMode.LyricsOnly, StageBackgroundMode.TransparentOverlay, in lightOptions);
        compositor.RenderFrame(_inTarget!.TargetBitmap, incomingRenderer, in state, StageLayerMode.LyricsOnly, StageBackgroundMode.TransparentOverlay, in lightOptions);

        ID2D1DeviceContext ctx = gpu.D2DContext;
        ctx.Target = finalTarget;
        ctx.BeginDraw();
        ctx.Clear(backgroundMode == StageBackgroundMode.TransparentOverlay ? new Color4(0f, 0f, 0f, 0f) : state.Palette.Background.ToColor4());

        Vector2 center = new(state.WidthDip * 0.5f, state.HeightDip * 0.5f);
        float outScale = 1.0f - 0.10f * p;
        float inScale = 1.08f - 0.08f * p;

        var fullRect = new Vortice.Mathematics.Rect(0, 0, state.WidthDip, state.HeightDip);
        ctx.Transform = Matrix3x2.CreateScale(outScale, outScale, center);
        ctx.DrawBitmap(_outTarget.TargetBitmap, fullRect, 1f - p, BitmapInterpolationMode.Linear, null);

        ctx.Transform = Matrix3x2.CreateScale(inScale, inScale, center);
        ctx.DrawBitmap(_inTarget.TargetBitmap, fullRect, p, BitmapInterpolationMode.Linear, null);

        ctx.Transform = Matrix3x2.Identity;
        ctx.EndDraw();
        ctx.Target = null;
    }

    private void EnsureTargets(GpuRenderDevice gpu, int w, int h, float dpi)
    {
        if (_outTarget is not null && _outTarget.WidthPx == w && _outTarget.HeightPx == h) return;
        _outTarget?.Dispose();
        _inTarget?.Dispose();
        _outTarget = new OffscreenRenderTarget(gpu, w, h, dpi);
        _inTarget = new OffscreenRenderTarget(gpu, w, h, dpi);
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _outTarget?.Dispose();
        _inTarget?.Dispose();
    }
}
