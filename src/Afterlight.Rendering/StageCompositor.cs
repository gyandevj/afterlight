using Afterlight.Core;
using Afterlight.Rendering.Foundations;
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
    private readonly PostChainRenderer _postChain;
    private bool _disposed;

    public StageCompositor(GpuRenderDevice gpu)
    {
        _gpu = gpu ?? throw new ArgumentNullException(nameof(gpu));
        _textCache = new TextLayoutCache(gpu.WriteFactory);
        _perimeterLight = new PerimeterLightRenderer();
        _postChain = new PostChainRenderer();
    }

    public TextLayoutCache TextCache => _textCache;
    public PerimeterLightRenderer PerimeterLight => _perimeterLight;
    public PostChainRenderer PostChain => _postChain;

    public void RenderFrame(
        ID2D1Bitmap1 targetBitmap,
        ISceneRenderer? sceneRenderer,
        in SceneFrameState state,
        StageLayerMode layerMode = StageLayerMode.Together,
        StageBackgroundMode backgroundMode = StageBackgroundMode.OpaqueStage,
        in PerimeterLightOptions lightOptions = default)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        lock (_gpu.RenderSyncRoot)
        {
            RenderFrameLocked(targetBitmap, sceneRenderer, in state, layerMode, backgroundMode, in lightOptions);
        }
    }

    private void RenderFrameLocked(
        ID2D1Bitmap1 targetBitmap,
        ISceneRenderer? sceneRenderer,
        in SceneFrameState state,
        StageLayerMode layerMode,
        StageBackgroundMode backgroundMode,
        in PerimeterLightOptions lightOptions)
    {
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
                LookProfile? look = state.ActiveLook
                    ?? (sceneRenderer is IDynamicLookSceneRenderer dynamicLook ? dynamicLook.ResolveLookProfile(in state) : null)
                    ?? sceneRenderer.DefaultLookProfile;
                bool hasVisibleLyrics = state.Document.Lines.Count > 0 &&
                                        state.Document.Precision is not (TimingPrecision.None or TimingPrecision.Instrumental);

                if (look is not null &&
                    hasVisibleLyrics &&
                    backgroundMode == StageBackgroundMode.OpaqueStage &&
                    _postChain.TryBeginSceneTarget(_gpu, (int)MathF.Round(state.WidthDip * dpiScale), (int)MathF.Round(state.HeightDip * dpiScale), dpiScale, 0.5f, out ID2D1Bitmap1? sceneBmp) &&
                    sceneBmp is not null)
                {
                    context.EndDraw();
                    context.Target = sceneBmp;
                    context.BeginDraw();
                    context.Clear(new Color4(0f, 0f, 0f, 0f));
                    sceneRenderer.Render(context, _gpu.WriteFactory, _textCache, in state);
                    context.EndDraw();

                    ID2D1Bitmap1? graded = _postChain.ExecutePostChain(_gpu, in look, state.TimeSeconds, state.Quality);
                    context.Target = targetBitmap;
                    context.BeginDraw();
                    if (graded is not null)
                    {
                        context.DrawImage(
                            graded,
                            new System.Numerics.Vector2(0f, 0f),
                            new Rect(0f, 0f, state.WidthDip, state.HeightDip),
                            InterpolationMode.Linear,
                            CompositeMode.SourceOver);
                    }
                }
                else
                {
                    sceneRenderer.Render(context, _gpu.WriteFactory, _textCache, in state);
                }
            }

            if (layerMode != StageLayerMode.LyricsOnly)
            {
                context.Transform = System.Numerics.Matrix3x2.Identity;
                PerimeterLightOptions effectiveLight = lightOptions.Thickness <= 0f
                    ? PerimeterLightOptions.Standard
                    : lightOptions;
                PalettePreset? dynamicPerimeter = sceneRenderer is IDynamicLookSceneRenderer dynPerimeter
                    ? dynPerimeter.ResolvePerimeterPalette(in state)
                    : null;
                SceneFrameState perimeterState = dynamicPerimeter is not null
                    ? state with { Palette = dynamicPerimeter }
                    : state;
                _perimeterLight.Render(_gpu, context, in perimeterState, in effectiveLight);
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
        _postChain.Dispose();
        _perimeterLight.Dispose();
        _textCache.Dispose();
    }
}
