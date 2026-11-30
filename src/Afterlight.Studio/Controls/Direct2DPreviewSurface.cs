using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Afterlight.Core;
using Afterlight.Rendering;
using Afterlight.Rendering.Capture;
using Afterlight.Rendering.Lighting;
using Afterlight.Rendering.Platform;
using Afterlight.Studio.Models;

namespace Afterlight.Studio.Controls;

/// <summary>
/// Renders live Studio preview frames and authentic 13-style gallery thumbnails on the exact
/// Direct2D1 + DirectWrite GPU path (<see cref="StageCompositor"/>) used by live presentation overlays.
/// </summary>
public sealed class Direct2DPreviewRenderer : IDisposable
{
    private readonly GpuRenderDevice _gpu;
    private readonly StageCompositor _compositor;
    private readonly SceneRegistry _registry;
    private readonly bool _ownsGpu;

    private OffscreenRenderTarget? _mainTarget;
    private WriteableBitmap? _mainBitmap;
    private byte[] _mainBuffer = [];

    private OffscreenRenderTarget? _thumbTarget;
    private byte[] _thumbBuffer = [];
    private bool _disposed;

    public Direct2DPreviewRenderer(GpuRenderDevice? sharedGpu = null, SceneRegistry? sharedRegistry = null)
    {
        if (sharedGpu is null)
        {
            _gpu = new GpuRenderDevice();
            _ownsGpu = true;
        }
        else
        {
            _gpu = sharedGpu;
            _ownsGpu = false;
        }

        _registry = sharedRegistry ?? new SceneRegistry();
        _compositor = new StageCompositor(_gpu);
    }

    public GpuRenderDevice Gpu => _gpu;
    public SceneRegistry Registry => _registry;
    public StageCompositor Compositor => _compositor;

    public WriteableBitmap RenderPreviewFrame(
        StyleId styleId,
        LyricDocument document,
        double timeSeconds,
        bool isPaused,
        int widthPx,
        int heightPx,
        float dpiScale,
        float textSizeScale,
        string fontFamilyName,
        PalettePreset palette,
        bool reducedMotion,
        StageLayerMode layerMode,
        in PerimeterLightOptions lightOptions,
        float audioEnvelope,
        float audioTransient)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        int safeW = Math.Clamp(widthPx, 160, 3840);
        int safeH = Math.Clamp(heightPx, 90, 2160);
        float safeDpi = dpiScale > 0.1f ? dpiScale : 1f;

        _gpu.RecoverIfDeviceLost();

        if (_mainTarget is null || _mainTarget.WidthPx != safeW || _mainTarget.HeightPx != safeH || MathF.Abs(_mainTarget.DpiScale - safeDpi) > 0.01f)
        {
            _mainTarget?.Dispose();
            _mainTarget = new OffscreenRenderTarget(_gpu, safeW, safeH, safeDpi);
            _mainBitmap = new WriteableBitmap(safeW, safeH, 96.0 * safeDpi, 96.0 * safeDpi, PixelFormats.Bgr32, null);
            _mainBuffer = new byte[safeW * safeH * 4];
        }

        _registry.TryGet(styleId, out ISceneRenderer? renderer);
        // Fallback to Constellation if a style renderer is still being compiled in an isolated test
        if (renderer is null)
        {
            _registry.TryGet(StyleId.Constellation, out renderer);
        }

        SceneFrameState frameState = new(
            Document: document,
            TimeSeconds: timeSeconds,
            IsPaused: isPaused,
            WidthDip: safeW / safeDpi,
            HeightDip: safeH / safeDpi,
            DpiScale: safeDpi,
            TextSizeScale: textSizeScale,
            FontFamilyName: fontFamilyName,
            Palette: palette,
            ReducedMotion: reducedMotion,
            DeterministicSeed: DemoFixture.DefaultDeterministicSeed,
            AudioEnvelope: audioEnvelope,
            AudioTransient: audioTransient);

        _compositor.RenderFrame(
            _mainTarget.TargetBitmap,
            renderer,
            in frameState,
            layerMode,
            StageBackgroundMode.OpaqueStage,
            in lightOptions);

        _mainTarget.CopyBgraPixels(_mainBuffer);
        _mainBitmap!.WritePixels(new Int32Rect(0, 0, safeW, safeH), _mainBuffer, safeW * 4, 0);
        return _mainBitmap;
    }

    public BitmapSource RenderGalleryThumbnail(
        StyleId styleId,
        LyricDocument demoDocument,
        double timeSeconds,
        int widthPx,
        int heightPx,
        string fontFamilyName,
        PalettePreset userPalette,
        bool freezeBitmap = true)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        int safeW = Math.Clamp(widthPx, 96, 640);
        int safeH = Math.Clamp(heightPx, 54, 360);

        _gpu.RecoverIfDeviceLost();

        if (_thumbTarget is null || _thumbTarget.WidthPx != safeW || _thumbTarget.HeightPx != safeH)
        {
            _thumbTarget?.Dispose();
            _thumbTarget = new OffscreenRenderTarget(_gpu, safeW, safeH, dpiScale: 1f);
            _thumbBuffer = new byte[safeW * safeH * 4];
        }

        StyleCatalogMetadata meta = StudioTypographyCatalog.GetMetadata(styleId);
        PalettePreset thumbPalette = meta.PreservesCuratedPalette
            ? PalettePreset.FromNameOrDefault(meta.ThumbnailPalettePreset, styleId)
            : userPalette;

        _registry.TryGet(styleId, out ISceneRenderer? renderer);
        if (renderer is null)
        {
            _registry.TryGet(StyleId.Constellation, out renderer);
        }

        // Render thumbnail at virtual 960x540 scaled by 0.5x DPI or crisp native DIPs with slight text boost for tile legibility
        SceneFrameState state = new(
            Document: demoDocument,
            TimeSeconds: timeSeconds,
            IsPaused: true,
            WidthDip: safeW * 2.2f,
            HeightDip: safeH * 2.2f,
            DpiScale: 1f / 2.2f,
            TextSizeScale: 1.12f,
            FontFamilyName: fontFamilyName,
            Palette: thumbPalette,
            ReducedMotion: false,
            DeterministicSeed: DemoFixture.DefaultDeterministicSeed,
            AudioEnvelope: 0.35f,
            AudioTransient: 0.15f);

        PerimeterLightOptions thumbLight = new(
            AnimationMode: PerimeterAnimationMode.Idle,
            GradientMode: PerimeterGradientMode.TwoColor,
            PrimaryMixRatio: 0.60f,
            Thickness: 1.15f,
            Glow: 0.90f);

        _compositor.RenderFrame(
            _thumbTarget.TargetBitmap,
            renderer,
            in state,
            StageLayerMode.Together,
            StageBackgroundMode.OpaqueStage,
            in thumbLight);

        _thumbTarget.CopyBgraPixels(_thumbBuffer);

        WriteableBitmap bmp = new(safeW, safeH, 96, 96, PixelFormats.Bgr32, null);
        bmp.WritePixels(new Int32Rect(0, 0, safeW, safeH), _thumbBuffer, safeW * 4, 0);
        if (freezeBitmap && bmp.CanFreeze)
        {
            bmp.Freeze();
        }
        return bmp;
    }

    public void ReleaseCachedResources()
    {
        if (_disposed)
        {
            return;
        }
        _thumbTarget?.Dispose();
        _thumbTarget = null;
        _mainTarget?.Dispose();
        _mainTarget = null;
        _mainBitmap = null;
        _mainBuffer = [];
        _thumbBuffer = [];
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }
        _disposed = true;
        _thumbTarget?.Dispose();
        _mainTarget?.Dispose();
        _compositor.Dispose();
        if (_ownsGpu)
        {
            _gpu.Dispose();
        }
    }
}
