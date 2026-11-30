using Afterlight.Core;
using Afterlight.Rendering.Lighting;
using Afterlight.Rendering.Platform;
using Afterlight.Rendering.Text;
using Vortice.Direct2D1;
using Vortice.Mathematics;

namespace Afterlight.Rendering;

public enum StageLayerMode
{
    Together,
    LyricsOnly,
    LightOnly
}

public enum StageBackgroundMode
{
    OpaqueStage,
    TransparentOverlay
}

/// <summary>
/// Unified frame compositor shared identically across live DirectComposition windows,
/// offscreen PNG frame captures, and H.264 MP4 motion captures.
/// </summary>
public sealed class StageCompositor : IDisposable
{
    private readonly GpuRenderDevice _gpu;
    private readonly TextLayoutCache _textCache;
    private readonly PerimeterLightRenderer _perimeterLight;
    private bool _disposed;

    public StageCompositor(GpuRenderDevice gpu)
    {
        _gpu = gpu ?? throw new ArgumentNullException(nameof(gpu));
        _textCache = new TextLayoutCache(gpu.WriteFactory);
        _perimeterLight = new PerimeterLightRenderer();
    }

    public TextLayoutCache TextCache => _textCache;
    public PerimeterLightRenderer PerimeterLight => _perimeterLight;

    public void RenderFrame(
        ID2D1Bitmap1 targetBitmap,
        ISceneRenderer? sceneRenderer,
        in SceneFrameState state,
        StageLayerMode layerMode = StageLayerMode.Together,
        StageBackgroundMode backgroundMode = StageBackgroundMode.OpaqueStage,
        in PerimeterLightOptions lightOptions = default)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        ID2D1DeviceContext context = _gpu.D2DContext;
        float dpiScale = state.DpiScale > 0.05f ? state.DpiScale : 1f;
        float dpi = 96f * dpiScale;

        _textCache.SyncFrameContext(dpiScale, state.FontFamilyName);

        context.Target = targetBitmap;
        context.SetDpi(dpi, dpi);
        context.AntialiasMode = AntialiasMode.PerPrimitive;
        context.TextAntialiasMode = TextAntialiasMode.Grayscale;
        context.Transform = System.Numerics.Matrix3x2.Identity;

        context.BeginDraw();
        try
        {
            Color4 clearColor = backgroundMode == StageBackgroundMode.TransparentOverlay
                ? new Color4(0f, 0f, 0f, 0f)
                : state.Palette.Background.ToColor4();

            context.Clear(clearColor);

            if (layerMode != StageLayerMode.LightOnly && sceneRenderer is not null)
            {
                context.Transform = System.Numerics.Matrix3x2.Identity;
                sceneRenderer.Render(context, _gpu.WriteFactory, _textCache, in state);
            }

            if (layerMode != StageLayerMode.LyricsOnly)
            {
                context.Transform = System.Numerics.Matrix3x2.Identity;
                PerimeterLightOptions effectiveLight = lightOptions.Thickness <= 0f
                    ? PerimeterLightOptions.Standard
                    : lightOptions;
                _perimeterLight.Render(_gpu, context, in state, in effectiveLight);
            }
        }
        finally
        {
            context.EndDraw();
            context.Target = null;
        }
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }
        _disposed = true;
        _perimeterLight.Dispose();
        _textCache.Dispose();
    }
}
