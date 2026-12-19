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
/// Snapshot of parameters needed to render one Studio preview frame on the background GPU worker.
/// </summary>
public sealed record PreviewRenderRequest(
    StyleId StyleId,
    LyricDocument Document,
    double TimeSeconds,
    bool IsPaused,
    int WidthPx,
    int HeightPx,
    float DpiScale,
    float TextSizeScale,
    float TextGlowIntensity,
    string FontFamilyName,
    PalettePreset Palette,
    bool ReducedMotion,
    StageLayerMode LayerMode,
    PerimeterLightOptions LightOptions,
    float AudioEnvelope,
    float AudioTransient,
    AlbumArtworkFrame? AlbumArtwork = null);

/// <summary>
/// Renders live Studio preview frames and authentic 13-style gallery thumbnails on the exact
/// Direct2D1 + DirectWrite GPU path (<see cref="StageCompositor"/>) used by live presentation overlays.
/// Uses an asynchronous coalescing background GPU worker so the WPF UI thread NEVER blocks on
/// Direct3D staging readbacks (<c>Map(Read)</c>), a separate post-chain-free thumbnail compositor to
/// eliminate target thrashing, and reusable <see cref="WriteableBitmap"/> instances for StyleCards.
/// </summary>
public sealed class Direct2DPreviewRenderer : IDisposable
{
    private readonly GpuRenderDevice _gpu;
    private readonly StageCompositor _compositor;
    private readonly StageCompositor _thumbCompositor;
    private readonly SceneRegistry _registry;
    private readonly bool _ownsGpu;

    // Synchronous main preview resources (used for deterministic snapshots / tests)
    private OffscreenRenderTarget? _mainTarget;
    private WriteableBitmap? _mainBitmap;
    private byte[] _mainBuffer = [];

    // Async background preview worker state (eliminates UI-thread GPU Map(Read) stalls!)
    private readonly object _asyncLock = new();
    private readonly AutoResetEvent _asyncWake = new(false);
    private Thread? _asyncWorkerThread;
    private PreviewRenderRequest? _pendingRequest;
    private OffscreenRenderTarget? _asyncTarget;
    private byte[] _asyncScratch = [];
    private byte[]? _completedPixels;
    private int _completedW;
    private int _completedH;
    private float _completedDpi;
    private long _completedFrameSeq;
    private long _consumedFrameSeq;
    private WriteableBitmap? _asyncDisplayBitmap;
    private volatile bool _stopWorker;

    // Lightweight thumbnail resources (separate compositor, reusable per-style WriteableBitmaps)
    private OffscreenRenderTarget? _thumbTarget;
    private byte[] _thumbBuffer = [];
    private readonly Dictionary<StyleId, WriteableBitmap> _reusableThumbBitmaps = [];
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
        _thumbCompositor = new StageCompositor(_gpu) { EnablePostChain = false };
    }

    public GpuRenderDevice Gpu => _gpu;
    public SceneRegistry Registry => _registry;
    public StageCompositor Compositor => _compositor;
    public StageCompositor ThumbnailCompositor => _thumbCompositor;

    /// <summary>
    /// Enqueues the latest preview render request onto the background GPU worker without blocking
    /// the WPF UI thread. Coalesces rapid slider/timer ticks so only the freshest frame renders.
    /// </summary>
    public void ScheduleAsyncPreviewFrame(PreviewRenderRequest request)
    {
        if (_disposed) return;

        EnsureAsyncWorkerStarted();
        lock (_asyncLock)
        {
            _pendingRequest = request;
        }
        _asyncWake.Set();
    }

    /// <summary>
    /// Non-blocking WPF UI-thread consumer: copies the latest completed background GPU preview into
    /// a reusable <see cref="WriteableBitmap"/> (~0.15 ms RAM memcpy, zero GPU pipeline stall!).
    /// </summary>
    public bool TryConsumeLatestPreviewBitmap(out WriteableBitmap? bitmap)
    {
        bitmap = _asyncDisplayBitmap;
        if (_disposed) return false;

        byte[]? ready = null;
        int w = 0, h = 0;
        float dpi = 1f;
        long seq = 0;

        lock (_asyncLock)
        {
            if (_completedPixels is null || _completedFrameSeq == _consumedFrameSeq)
            {
                return false;
            }

            ready = _completedPixels;
            w = _completedW;
            h = _completedH;
            dpi = _completedDpi;
            seq = _completedFrameSeq;
            // Swap out buffer so worker allocates/reuses separately without tearing
            _completedPixels = null;
        }

        if (ready is null || w < 16 || h < 16) return false;

        if (_asyncDisplayBitmap is null ||
            _asyncDisplayBitmap.PixelWidth != w ||
            _asyncDisplayBitmap.PixelHeight != h ||
            Math.Abs(_asyncDisplayBitmap.DpiX - 96.0 * dpi) > 0.5)
        {
            _asyncDisplayBitmap = new WriteableBitmap(w, h, 96.0 * dpi, 96.0 * dpi, PixelFormats.Bgr32, null);
        }

        _asyncDisplayBitmap.WritePixels(new Int32Rect(0, 0, w, h), ready, w * 4, 0);
        _consumedFrameSeq = seq;
        bitmap = _asyncDisplayBitmap;
        return true;
    }

    private void EnsureAsyncWorkerStarted()
    {
        if (_asyncWorkerThread is not null || _disposed) return;
        lock (_asyncLock)
        {
            if (_asyncWorkerThread is not null || _disposed) return;
            _stopWorker = false;
            _asyncWorkerThread = new Thread(AsyncWorkerMain)
            {
                Name = "Afterlight.StudioPreviewWorker",
                IsBackground = true,
                Priority = ThreadPriority.BelowNormal
            };
            _asyncWorkerThread.Start();
        }
    }

    private void AsyncWorkerMain()
    {
        while (!_stopWorker && !_disposed)
        {
            _asyncWake.WaitOne(120);
            if (_stopWorker || _disposed) break;

            PreviewRenderRequest? req;
            lock (_asyncLock)
            {
                req = _pendingRequest;
                _pendingRequest = null;
            }
            if (req is null) continue;

            try
            {
                int safeW = Math.Clamp(req.WidthPx, 160, 1280);
                int safeH = Math.Clamp(req.HeightPx, 90, 720);
                float safeDpi = req.DpiScale > 0.1f ? req.DpiScale : 1f;

                _gpu.RecoverIfDeviceLost();

                if (_asyncTarget is null || _asyncTarget.WidthPx != safeW || _asyncTarget.HeightPx != safeH || MathF.Abs(_asyncTarget.DpiScale - safeDpi) > 0.01f)
                {
                    _asyncTarget?.Dispose();
                    _asyncTarget = new OffscreenRenderTarget(_gpu, safeW, safeH, safeDpi);
                    _asyncScratch = new byte[safeW * safeH * 4];
                }

                _registry.TryGet(req.StyleId, out ISceneRenderer? renderer);
                if (renderer is null)
                {
                    _registry.TryGet(StyleId.Constellation, out renderer);
                }

                SceneFrameState frameState = new(
                    Document: req.Document,
                    TimeSeconds: req.TimeSeconds,
                    IsPaused: req.IsPaused,
                    WidthDip: safeW / safeDpi,
                    HeightDip: safeH / safeDpi,
                    DpiScale: safeDpi,
                    TextSizeScale: req.TextSizeScale,
                    FontFamilyName: req.FontFamilyName,
                    Palette: req.Palette,
                    ReducedMotion: req.ReducedMotion,
                    DeterministicSeed: DemoFixture.DefaultDeterministicSeed,
                    AudioEnvelope: req.AudioEnvelope,
                    AudioTransient: req.AudioTransient,
                    TextGlowIntensity: req.TextGlowIntensity,
                    AlbumArtwork: req.AlbumArtwork);

                PerimeterLightOptions light = req.LightOptions;
                _compositor.RenderFrame(
                    _asyncTarget.TargetBitmap,
                    renderer,
                    in frameState,
                    req.LayerMode,
                    StageBackgroundMode.OpaqueStage,
                    in light);

                _asyncTarget.CopyBgraPixels(_asyncScratch);

                byte[] copy = new byte[safeW * safeH * 4];
                Buffer.BlockCopy(_asyncScratch, 0, copy, 0, copy.Length);

                lock (_asyncLock)
                {
                    _completedPixels = copy;
                    _completedW = safeW;
                    _completedH = safeH;
                    _completedDpi = safeDpi;
                    _completedFrameSeq++;
                }
            }
            catch
            {
                // Keep worker resilient across device resets or rapid disposal
            }
        }
    }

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
        float audioTransient,
        float textGlowIntensity = 0f,
        AlbumArtworkFrame? albumArtwork = null)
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
            AudioTransient: audioTransient,
            TextGlowIntensity: textGlowIntensity,
            AlbumArtwork: albumArtwork);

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
        bool freezeBitmap = true,
        float textGlowIntensity = 0f,
        AlbumArtworkFrame? albumArtwork = null)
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
            AudioTransient: 0.15f,
            TextGlowIntensity: textGlowIntensity,
            AlbumArtwork: albumArtwork);

        PerimeterLightOptions thumbLight = new(
            AnimationMode: PerimeterAnimationMode.Idle,
            GradientMode: PerimeterGradientMode.TwoColor,
            PrimaryMixRatio: 0.60f,
            Thickness: 1.15f,
            Glow: 0.90f);

        // Dedicated lightweight thumbnail compositor (EnablePostChain = false -> zero target thrashing!)
        _thumbCompositor.RenderFrame(
            _thumbTarget.TargetBitmap,
            renderer,
            in state,
            StageLayerMode.Together,
            StageBackgroundMode.OpaqueStage,
            in thumbLight);

        _thumbTarget.CopyBgraPixels(_thumbBuffer);

        if (!freezeBitmap)
        {
            if (!_reusableThumbBitmaps.TryGetValue(styleId, out WriteableBitmap? reused) ||
                reused.PixelWidth != safeW ||
                reused.PixelHeight != safeH)
            {
                reused = new WriteableBitmap(safeW, safeH, 96, 96, PixelFormats.Bgr32, null);
                _reusableThumbBitmaps[styleId] = reused;
            }
            reused.WritePixels(new Int32Rect(0, 0, safeW, safeH), _thumbBuffer, safeW * 4, 0);
            return reused;
        }

        WriteableBitmap bmp = new(safeW, safeH, 96, 96, PixelFormats.Bgr32, null);
        bmp.WritePixels(new Int32Rect(0, 0, safeW, safeH), _thumbBuffer, safeW * 4, 0);
        if (bmp.CanFreeze)
        {
            bmp.Freeze();
        }
        return bmp;
    }

    public void ReleaseCachedResources()
    {
        if (_disposed) return;

        StopAsyncWorker();
        _thumbTarget?.Dispose();
        _thumbTarget = null;
        _mainTarget?.Dispose();
        _mainTarget = null;
        _asyncTarget?.Dispose();
        _asyncTarget = null;
        _mainBitmap = null;
        _asyncDisplayBitmap = null;
        _mainBuffer = [];
        _thumbBuffer = [];
        _asyncScratch = [];
        lock (_asyncLock)
        {
            _pendingRequest = null;
            _completedPixels = null;
        }
        _reusableThumbBitmaps.Clear();
    }

    private void StopAsyncWorker()
    {
        _stopWorker = true;
        _asyncWake.Set();
        Thread? worker = _asyncWorkerThread;
        _asyncWorkerThread = null;
        if (worker is not null && worker.IsAlive && Thread.CurrentThread != worker)
        {
            try { worker.Join(TimeSpan.FromMilliseconds(350)); } catch { }
        }
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;

        StopAsyncWorker();
        _asyncWake.Dispose();
        _asyncTarget?.Dispose();
        _thumbTarget?.Dispose();
        _mainTarget?.Dispose();
        _thumbCompositor.Dispose();
        _compositor.Dispose();
        _reusableThumbBitmaps.Clear();
        if (_ownsGpu)
        {
            _gpu.Dispose();
        }
    }
}
