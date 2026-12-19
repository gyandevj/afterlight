using System.Diagnostics;
using Afterlight.Core;
using Afterlight.Display;
using Afterlight.Media;
using Afterlight.Rendering;
using Afterlight.Rendering.Foundations;
using Afterlight.Rendering.Lighting;
using Afterlight.Rendering.Platform;
using Microsoft.Win32;

namespace Afterlight.Host.Stage;

/// <summary>
/// Factory delegate creating a per-display <see cref="IStageOutputSurface"/>.
/// Defaults to <see cref="DirectCompositionOutputSurface"/> in production.
/// </summary>
public delegate IStageOutputSurface StageOutputSurfaceFactory(
    ActiveDisplayOutput output,
    GpuRenderDevice gpu,
    StageCompositor compositor);

/// <summary>
/// Orchestrates multi-monitor GPU stage presentation across <c>1..N</c> physical displays using
/// a single shared <see cref="GpuRenderDevice"/>, a single shared <see cref="StageCompositor"/>,
/// and a single shared <see cref="MediaClock"/>.
/// <para>
/// Guarantees:
/// - Renders ONLY onto enabled outputs; completely stops the render pacing loop (0% busy loop) when all outputs are hidden or session is locked.
/// - Caps frame pacing to 60 fps (even on 240 Hz panels) with 30 fps Battery Mode support.
/// - Supports independent <c>LyricsOnly</c>, <c>LightOnly</c>, and <c>Together</c> layers per display.
/// - Confirms before placing an <see cref="PresentationSurfaceMode.ImmersiveFullscreen"/> stage onto the user's primary display.
/// - Subscribes to <see cref="SystemEvents.DisplaySettingsChanged"/> for live <c>3 -&gt; 1 -&gt; 3</c> hot-plug reconciliation with zero duplicate overlays.
/// </para>
/// </summary>
public sealed class MultiMonitorStageHost : IDisposable
{
    private readonly object _gate = new();
    private readonly object _renderGate = new();
    private readonly GpuRenderDevice _gpu;
    private readonly bool _ownsGpu;
    private readonly StageCompositor _compositor;
    private readonly SceneRegistry _sceneRegistry;
    private readonly DisplayRoutingController _routing;
    private readonly WindowsMediaSessionService _mediaService;
    private readonly WasapiLoopbackAnalyzer? _loopbackAnalyzer;
    private readonly PaletteCrossfader _paletteCrossfader;
    private readonly StageOutputSurfaceFactory _surfaceFactory;
    private readonly IdentifyFlashOverlayManager _identifyFlashManager = new();
    private readonly Dictionary<string, IStageOutputSurface> _surfacesByStableId = new(StringComparer.OrdinalIgnoreCase);

    private CancellationTokenSource? _renderLoopCts;
    private Task? _renderLoopTask;
    private PerimeterLightOptions _lightOptions = PerimeterLightOptions.Standard;
    private StageLayerMode _globalLayerMode = StageLayerMode.Together;
    private StyleId _activeStyleId = StyleId.Constellation;
    private PalettePreset _selectedBasePalette = PalettePreset.MidnightEmber;
    private bool _batteryMode30Fps;
    private bool _reducedMotion;
    private bool _suspendedForSessionLock;
    private bool _disposed;

    public MultiMonitorStageHost(
        DisplayRoutingController routingController,
        WindowsMediaSessionService mediaSessionService,
        GpuRenderDevice? sharedGpuDevice = null,
        SceneRegistry? sceneRegistry = null,
        WasapiLoopbackAnalyzer? loopbackAnalyzer = null,
        PaletteCrossfader? paletteCrossfader = null,
        StageOutputSurfaceFactory? surfaceFactory = null)
    {
        ArgumentNullException.ThrowIfNull(routingController);
        ArgumentNullException.ThrowIfNull(mediaSessionService);

        _routing = routingController;
        _mediaService = mediaSessionService;
        if (sharedGpuDevice is null)
        {
            _gpu = new GpuRenderDevice();
            _ownsGpu = true;
        }
        else
        {
            _gpu = sharedGpuDevice;
            _ownsGpu = false;
        }

        _compositor = new StageCompositor(_gpu);
        _sceneRegistry = sceneRegistry ?? new SceneRegistry(typeof(ISceneRenderer).Assembly);
        _loopbackAnalyzer = loopbackAnalyzer;
        _paletteCrossfader = paletteCrossfader ?? new PaletteCrossfader();
        _surfaceFactory = surfaceFactory ?? DefaultCreateSurface;

        AfterlightUserSettings initialSettings = _routing.GetSettingsSnapshot();
        _activeStyleId = initialSettings.SelectedStyle;
        _selectedBasePalette = PalettePreset.FromNameOrDefault(initialSettings.PalettePresetName, _activeStyleId);

        _routing.RoutingChanged += OnRoutingChanged;
        _routing.StudioPlacementChanged += OnStudioPlacementChanged;
        _routing.IdentifyDisplayRequested += OnIdentifyDisplayRequested;
        SystemEvents.DisplaySettingsChanged += OnSystemDisplaySettingsChanged;

        ReconcileOutputsAndLoopState();
    }

    public event EventHandler? OpenStudioRequested;
    public event EventHandler<StudioPlacementResult>? StudioRescueRequested;
    public event EventHandler? PresentationStateChanged;

    /// <summary>
    /// Optional confirmation callback invoked before placing an opaque <see cref="PresentationSurfaceMode.ImmersiveFullscreen"/>
    /// stage over the user's primary display. Returns <c>false</c> by default if unset and <c>userConfirmed</c> wasn't passed.
    /// </summary>
    public Func<DisplayMonitorInfo, bool>? ConfirmImmersiveOnPrimaryDisplay { get; set; }

    public GpuRenderDevice SharedGpu => _gpu;
    public StageCompositor SharedCompositor => _compositor;
    public SceneRegistry Scenes => _sceneRegistry;
    public DisplayRoutingController Routing => _routing;
    public WindowsMediaSessionService Media => _mediaService;
    public PerformanceTelemetryCollector Telemetry { get; } = new();

    public bool IsRenderLoopRunning
    {
        get { lock (_gate) return _renderLoopCts is not null; }
    }

    public int ActiveSurfaceCount
    {
        get { lock (_gate) return _surfacesByStableId.Count; }
    }

    public IReadOnlyCollection<IStageOutputSurface> GetActiveSurfacesSnapshot()
    {
        lock (_gate)
        {
            return _surfacesByStableId.Values.ToArray();
        }
    }

    public bool BatteryMode30Fps
    {
        get { lock (_gate) return _batteryMode30Fps; }
        set { lock (_gate) _batteryMode30Fps = value; }
    }

    public int TargetFps => BatteryMode30Fps ? 30 : 60;

    public bool ReducedMotion
    {
        get { lock (_gate) return _reducedMotion; }
        set
        {
            lock (_gate) _reducedMotion = value;
            if (_loopbackAnalyzer is not null)
            {
                _loopbackAnalyzer.ReducedMotion = value;
            }
        }
    }

    public StyleId ActiveStyle
    {
        get { lock (_gate) return _activeStyleId; }
        set
        {
            lock (_gate) _activeStyleId = value;
            PresentationStateChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    public PalettePreset SelectedPalette
    {
        get { lock (_gate) return _selectedBasePalette; }
        set
        {
            ArgumentNullException.ThrowIfNull(value);
            lock (_gate) _selectedBasePalette = value;
            PresentationStateChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    public PerimeterLightOptions LightOptions
    {
        get { lock (_gate) return _lightOptions; }
        set { lock (_gate) _lightOptions = value; }
    }

    public StageLayerMode GlobalLayerMode
    {
        get { lock (_gate) return _globalLayerMode; }
        set { lock (_gate) _globalLayerMode = value; }
    }

    private float _textGlowIntensity;
    private byte[]? _cachedThumbRef;
    private AlbumArtworkFrame? _cachedAlbumArtwork;

    public float TextGlowIntensity
    {
        get { lock (_gate) return _textGlowIntensity; }
        set { lock (_gate) _textGlowIntensity = Math.Clamp(value, 0f, 1f); }
    }

    /// <summary>
    /// Enters <see cref="PresentationSurfaceMode.ImmersiveFullscreen"/> on <paramref name="stableId"/>,
    /// enforcing the primary-display confirmation safeguard so we never unexpectedly cover the main desktop.
    /// </summary>
    public bool TryEnterImmersiveFullscreen(string stableId, bool userExplicitlyConfirmedPrimary = false)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(stableId);

        DisplayMonitorInfo? target = _routing.ActiveDisplays.FirstOrDefault(
            d => string.Equals(d.StableId, stableId.Trim(), StringComparison.OrdinalIgnoreCase));

        if (target is null)
        {
            return false;
        }

        if (target.IsPrimary && !userExplicitlyConfirmedPrimary)
        {
            bool confirmed = ConfirmImmersiveOnPrimaryDisplay?.Invoke(target) ?? false;
            if (!confirmed)
            {
                return false;
            }
        }

        if (!_routing.IsShowActive)
        {
            _routing.ShowPresentation();
        }

        return _routing.SetSurfaceMode(target.StableId, PresentationSurfaceMode.ImmersiveFullscreen);
    }

    public void ExitImmersiveFullscreen() => _routing.ExitAllImmersiveFullscreen();

    public void SetSuspendedForSessionLock(bool locked)
    {
        bool changed = false;
        lock (_gate)
        {
            if (_suspendedForSessionLock != locked)
            {
                _suspendedForSessionLock = locked;
                changed = true;
            }
        }

        if (changed)
        {
            ReconcileOutputsAndLoopState();
        }
    }

    /// <summary>
    /// Renders a single synchronized tick across all currently active output surfaces using ONE sample of <see cref="MediaClock"/>.
    /// Useful both inside the 60/30 fps pacing thread and for deterministic synchronous test assertions.
    /// </summary>
    public int RenderSingleSynchronizedTick()
    {
        KeyValuePair<ActiveDisplayOutput, IStageOutputSurface>[] targets;
        StyleId styleId;
        PalettePreset basePalette;
        PerimeterLightOptions lightOpts;
        StageLayerMode globalLayer;
        bool reducedMotion;
        int targetFps;

        lock (_gate)
        {
            if (_disposed || _suspendedForSessionLock || !_routing.IsShowActive || _surfacesByStableId.Count == 0)
            {
                return 0;
            }

            IReadOnlyList<ActiveDisplayOutput> activeOutputs = _routing.ActiveOutputs;
            var list = new List<KeyValuePair<ActiveDisplayOutput, IStageOutputSurface>>(activeOutputs.Count);
            for (int i = 0; i < activeOutputs.Count; i++)
            {
                ActiveDisplayOutput ao = activeOutputs[i];
                if (_surfacesByStableId.TryGetValue(ao.StableId, out IStageOutputSurface? surf))
                {
                    list.Add(new KeyValuePair<ActiveDisplayOutput, IStageOutputSurface>(ao, surf));
                }
            }

            targets = list.ToArray();
            styleId = _activeStyleId;
            basePalette = _selectedBasePalette;
            lightOpts = _lightOptions;
            globalLayer = _globalLayerMode;
            reducedMotion = _reducedMotion;
            targetFps = _batteryMode30Fps ? 30 : 60;
        }

        if (targets.Length == 0)
        {
            return 0;
        }

        long frameStartTicks = Stopwatch.GetTimestamp();

        // Sample the single monotonic MediaClock ONCE for all enabled monitors!
        MediaClockSnapshot clockSnap = _routing.SharedClock.Sample();
        LyricDocument? activeDoc = _mediaService.ActiveLyricDocument;
        LyricDocument emptyFallbackDoc = EmptyInstrumentalDocument(clockSnap);

        (float env, float trans) = SampleAudioMetrics(clockSnap);
        PalettePreset effectivePalette = _paletteCrossfader.HasManualOverride
            ? _paletteCrossfader.Evaluate(clockSnap.RawPositionSeconds)
            : basePalette;

        _sceneRegistry.TryGet(styleId, out ISceneRenderer? renderer);
        AfterlightUserSettings settingsSnap = _routing.GetSettingsSnapshot();
        float textGlow = Math.Clamp(_textGlowIntensity > 0.001f ? _textGlowIntensity : settingsSnap.TextGlowIntensity, 0f, 1f);

        // Decode active album cover ONCE per track change for Constellation's liquid-glass backdrop
        AlbumArtworkFrame? albumArtwork = ResolveActiveAlbumArtwork(effectivePalette);

        lock (_renderGate)
        {
            for (int i = 0; i < targets.Length; i++)
            {
                (ActiveDisplayOutput output, IStageOutputSurface surface) = targets[i];

                bool hasPlayableLyrics = activeDoc is not null &&
                                         activeDoc.Precision != TimingPrecision.Instrumental &&
                                         activeDoc.Precision != TimingPrecision.None &&
                                         activeDoc.Lines.Count > 0;

                bool drawLyricsHere = output.RenderLyrics && hasPlayableLyrics && renderer is not null && globalLayer != StageLayerMode.LightOnly;
                bool drawLightHere = (output.RenderEdgeLight || (globalLayer == StageLayerMode.LightOnly && output.RenderLyrics)) && globalLayer != StageLayerMode.LyricsOnly;

                if (!drawLyricsHere && !drawLightHere)
                {
                    // Even when live lyrics are still looking up or instrumental with light disabled, clear surface cleanly.
                    var clearState = BuildSceneState(emptyFallbackDoc, clockSnap, output.Monitor, settingsSnap, effectivePalette, reducedMotion, env, trans, textGlow, albumArtwork);
                    surface.RenderFrame(null, in clearState, StageLayerMode.LightOnly, new PerimeterLightOptions(Glow: 0f));
                    continue;
                }

                StageLayerMode layerMode = (drawLyricsHere, drawLightHere) switch
                {
                    (true, true) => StageLayerMode.Together,
                    (true, false) => StageLayerMode.LyricsOnly,
                    _ => StageLayerMode.LightOnly
                };

                SceneFrameState frameState = BuildSceneState(
                    activeDoc ?? emptyFallbackDoc,
                    clockSnap,
                    output.Monitor,
                    settingsSnap,
                    effectivePalette,
                    reducedMotion,
                    env,
                    trans,
                    textGlow,
                    albumArtwork);

                surface.RenderFrame(drawLyricsHere ? renderer : null, in frameState, layerMode, in lightOpts);
            }
        }

        double elapsedMs = ((double)(Stopwatch.GetTimestamp() - frameStartTicks) / Stopwatch.Frequency) * 1000.0;
        Telemetry.RecordFrame(elapsedMs, 1000.0 / targetFps);
        return targets.Length;
    }

    public PerformanceTelemetrySnapshot CaptureTelemetrySnapshot()
    {
        List<OutputSurfaceTelemetry> outputs;
        int fps;
        bool battery;

        lock (_gate)
        {
            fps = _batteryMode30Fps ? 30 : 60;
            battery = _batteryMode30Fps;
            IReadOnlyList<ActiveDisplayOutput> active = _routing.ActiveOutputs;
            outputs = new List<OutputSurfaceTelemetry>(active.Count);

            foreach (ActiveDisplayOutput o in active)
            {
                outputs.Add(new OutputSurfaceTelemetry(
                    StableId: o.StableId,
                    FriendlyName: o.FriendlyName,
                    WidthPx: o.Monitor.BoundsPx.Width,
                    HeightPx: o.Monitor.BoundsPx.Height,
                    DpiScale: o.Monitor.DpiScale,
                    MonitorRefreshRateHz: o.Monitor.RefreshRateHz,
                    RenderLyrics: o.RenderLyrics,
                    RenderEdgeLight: o.RenderEdgeLight,
                    IsClickThrough: o.IsClickThrough));
            }
        }

        return Telemetry.CaptureSnapshot(
            gpuAdapterDescription: _gpu.AdapterDescription,
            isHardwareAccelerated: _gpu.IsHardwareAdapter,
            targetFps: fps,
            isBatteryMode30Fps: battery,
            activeOutputs: outputs);
    }

    public void Dispose()
    {
        lock (_gate)
        {
            if (_disposed) return;
            _disposed = true;
        }

        SystemEvents.DisplaySettingsChanged -= OnSystemDisplaySettingsChanged;
        _routing.RoutingChanged -= OnRoutingChanged;
        _routing.StudioPlacementChanged -= OnStudioPlacementChanged;
        _routing.IdentifyDisplayRequested -= OnIdentifyDisplayRequested;

        StopRenderLoop();
        DestroyAllSurfaces();
        _identifyFlashManager.Dispose();
        _compositor.Dispose();

        if (_ownsGpu)
        {
            _gpu.Dispose();
        }
    }

    private void ReconcileOutputsAndLoopState()
    {
        bool shouldRunLoop = false;
        List<IStageOutputSurface>? toDispose = null;

        lock (_gate)
        {
            if (_disposed)
            {
                return;
            }

            if (_suspendedForSessionLock || !_routing.IsShowActive)
            {
                toDispose = DetachAllSurfacesLocked();
            }
            else
            {
                IReadOnlyList<ActiveDisplayOutput> desiredOutputs = _routing.ActiveOutputs;
                var desiredById = new Dictionary<string, ActiveDisplayOutput>(desiredOutputs.Count, StringComparer.OrdinalIgnoreCase);
                for (int i = 0; i < desiredOutputs.Count; i++)
                {
                    // Enforce structural 1-surface-per-StableId invariant (zero duplicate overlays!).
                    desiredById[desiredOutputs[i].StableId] = desiredOutputs[i];
                }

                // Detach surfaces for displays that unplugged or had both Lyrics & EdgeLight turned off,
                // or whose SurfaceMode switched between ClickThroughOverlay <-> ImmersiveFullscreen.
                foreach (string existingId in _surfacesByStableId.Keys.ToArray())
                {
                    IStageOutputSurface existingSurface = _surfacesByStableId[existingId];
                    if (!desiredById.TryGetValue(existingId, out ActiveDisplayOutput? desired) ||
                        existingSurface.SurfaceMode != desired.SurfaceMode)
                    {
                        UnsubscribeSurfaceEvents(existingSurface);
                        (toDispose ??= []).Add(existingSurface);
                        _surfacesByStableId.Remove(existingId);
                    }
                }

                // Create or update active surfaces.
                foreach ((string stableId, ActiveDisplayOutput desired) in desiredById)
                {
                    if (_surfacesByStableId.TryGetValue(stableId, out IStageOutputSurface? surface))
                    {
                        surface.UpdatePlacement(desired.Monitor.BoundsPx, desired.Monitor.DpiScale);
                        surface.Show();
                    }
                    else
                    {
                        IStageOutputSurface created = _surfaceFactory(desired, _gpu, _compositor);
                        SubscribeSurfaceEvents(created);
                        created.Show();
                        _surfacesByStableId[stableId] = created;
                    }
                }

                shouldRunLoop = _surfacesByStableId.Count > 0;
            }
        }

        if (toDispose is { Count: > 0 })
        {
            lock (_renderGate)
            {
                for (int i = 0; i < toDispose.Count; i++)
                {
                    toDispose[i].Dispose();
                }
            }
        }

        if (shouldRunLoop)
        {
            EnsureRenderLoopStarted();
        }
        else
        {
            // Zero busy-loop when all outputs are hidden or session is locked!
            StopRenderLoop();
        }

        PresentationStateChanged?.Invoke(this, EventArgs.Empty);
    }

    private void EnsureRenderLoopStarted()
    {
        lock (_gate)
        {
            if (_disposed || _renderLoopCts is not null)
            {
                return;
            }

            _renderLoopCts = new CancellationTokenSource();
            CancellationToken ct = _renderLoopCts.Token;
            _renderLoopTask = Task.Factory.StartNew(
                () => PacedRenderThreadMain(ct),
                ct,
                TaskCreationOptions.LongRunning,
                TaskScheduler.Default);
        }
    }

    private void StopRenderLoop()
    {
        CancellationTokenSource? cts;
        Task? task;

        lock (_gate)
        {
            cts = _renderLoopCts;
            task = _renderLoopTask;
            _renderLoopCts = null;
            _renderLoopTask = null;
        }

        if (cts is not null)
        {
            try { cts.Cancel(); } catch { }
            if (task is not null)
            {
                try { task.Wait(TimeSpan.FromMilliseconds(400)); } catch { }
            }
            cts.Dispose();
        }
    }

    private void PacedRenderThreadMain(CancellationToken ct)
    {
        long nextFrameDeadlineTicks = Stopwatch.GetTimestamp();

        while (!ct.IsCancellationRequested)
        {
            int fps = TargetFps; // 60 fps cap (even on 240 Hz monitors!) or 30 fps Battery Mode
            long frameIntervalTicks = (long)Math.Round((double)Stopwatch.Frequency / fps);

            try
            {
                int rendered = RenderSingleSynchronizedTick();
                if (rendered == 0)
                {
                    ct.WaitHandle.WaitOne(25);
                    nextFrameDeadlineTicks = Stopwatch.GetTimestamp() + frameIntervalTicks;
                    continue;
                }
            }
            catch
            {
                // Keep render thread resilient across transient DXGI mode switches.
            }

            nextFrameDeadlineTicks += frameIntervalTicks;
            long nowTicks = Stopwatch.GetTimestamp();
            long remainingTicks = nextFrameDeadlineTicks - nowTicks;

            if (remainingTicks <= 0)
            {
                // Behind schedule -> advance deadline without spinning.
                if (remainingTicks < -frameIntervalTicks * 2)
                {
                    nextFrameDeadlineTicks = nowTicks;
                }
                continue;
            }

            double remainingMs = ((double)remainingTicks / Stopwatch.Frequency) * 1000.0;
            if (remainingMs > 2.0)
            {
                ct.WaitHandle.WaitOne((int)(remainingMs - 1.2));
            }

            // Short sub-millisecond yield up to exact frame boundary for smooth 60/30 fps pacing.
            while (!ct.IsCancellationRequested && Stopwatch.GetTimestamp() < nextFrameDeadlineTicks)
            {
                Thread.SpinWait(32);
            }
        }
    }

    private (float Envelope, float Transient) SampleAudioMetrics(MediaClockSnapshot clockSnap)
    {
        if (clockSnap.IsPaused)
        {
            return (0f, 0f);
        }

        if (_loopbackAnalyzer is { State: LoopbackAnalyzerState.RunningActiveOutput })
        {
            AudioLoopbackSample sample = _loopbackAnalyzer.Sample();
            return (sample.AmplitudeEnvelope, sample.TransientStrength);
        }

        if (_mediaService.IsDemoMode)
        {
            return DemoFixture.EvaluateDemoAudioMetrics(clockSnap.RawPositionSeconds);
        }

        return (0f, 0f);
    }

    private AlbumArtworkFrame? ResolveActiveAlbumArtwork(PalettePreset effectivePalette)
    {
        byte[]? thumb = _mediaService.SelectedSession?.ThumbnailBytes;
        if (!ReferenceEquals(thumb, _cachedThumbRef))
        {
            _cachedThumbRef = thumb;
            _cachedAlbumArtwork = thumb is { Length: > 16 }
                ? AlbumArtworkDecoder.TryDecodeFromBytes(_gpu.WicFactory, thumb)
                : null;
        }
        return _cachedAlbumArtwork;
    }

    private static SceneFrameState BuildSceneState(
        LyricDocument doc,
        MediaClockSnapshot clock,
        DisplayMonitorInfo monitor,
        AfterlightUserSettings settings,
        PalettePreset palette,
        bool reducedMotion,
        float env,
        float trans,
        float textGlowIntensity,
        AlbumArtworkFrame? albumArtwork) =>
        new(
            Document: doc,
            TimeSeconds: clock.EffectiveLyricTimeSeconds,
            IsPaused: clock.IsPaused,
            WidthDip: (float)monitor.BoundsDip.Width,
            HeightDip: (float)monitor.BoundsDip.Height,
            DpiScale: (float)monitor.DpiScale,
            TextSizeScale: settings.TextSizeScale,
            FontFamilyName: settings.FontFamilyName,
            Palette: palette,
            ReducedMotion: reducedMotion,
            DeterministicSeed: DemoFixture.DefaultDeterministicSeed,
            AudioEnvelope: env,
            AudioTransient: trans,
            ReduceFlashing: settings.ReduceFlashing,
            TextGlowIntensity: textGlowIntensity,
            AlbumArtwork: albumArtwork);

    private static LyricDocument EmptyInstrumentalDocument(MediaClockSnapshot clock) =>
        new(
            TrackId: string.IsNullOrEmpty(clock.TrackId) ? "live-instrumental" : clock.TrackId,
            Title: string.Empty,
            Artist: string.Empty,
            Album: string.Empty,
            DurationSeconds: Math.Max(1.0, clock.DurationSeconds),
            Precision: TimingPrecision.Instrumental,
            Lines: []);

    private void SubscribeSurfaceEvents(IStageOutputSurface surface)
    {
        surface.ImmersiveActionRequested += OnSurfaceImmersiveActionRequested;
    }

    private void UnsubscribeSurfaceEvents(IStageOutputSurface surface)
    {
        surface.ImmersiveActionRequested -= OnSurfaceImmersiveActionRequested;
    }

    private void OnSurfaceImmersiveActionRequested(object? sender, ImmersiveStripAction action)
    {
        switch (action)
        {
            case ImmersiveStripAction.TogglePlayPause:
                if (_routing.SharedClock.Sample().IsPaused)
                    _ = _mediaService.PlayAsync();
                else
                    _ = _mediaService.PauseAsync();
                break;

            case ImmersiveStripAction.SwitchToClickThroughOverlay:
            case ImmersiveStripAction.ExitImmersiveFullscreen:
                _routing.ExitAllImmersiveFullscreen();
                break;

            case ImmersiveStripAction.OpenStudio:
                OpenStudioRequested?.Invoke(this, EventArgs.Empty);
                break;
        }
    }

    private void DestroyAllSurfaces()
    {
        lock (_gate)
        {
            DestroyAllSurfacesLocked();
        }
    }

    private List<IStageOutputSurface> DetachAllSurfacesLocked()
    {
        List<IStageOutputSurface> detached = new(_surfacesByStableId.Count);
        foreach (IStageOutputSurface surface in _surfacesByStableId.Values)
        {
            UnsubscribeSurfaceEvents(surface);
            detached.Add(surface);
        }
        _surfacesByStableId.Clear();
        return detached;
    }

    private void DestroyAllSurfacesLocked()
    {
        foreach (IStageOutputSurface surface in _surfacesByStableId.Values)
        {
            UnsubscribeSurfaceEvents(surface);
            try { surface.Dispose(); } catch { }
        }
        _surfacesByStableId.Clear();
    }

    private void OnSystemDisplaySettingsChanged(object? sender, EventArgs e) =>
        _routing.RefreshTopology();

    private void OnRoutingChanged(object? sender, EventArgs e) =>
        ReconcileOutputsAndLoopState();

    private void OnStudioPlacementChanged(object? sender, StudioPlacementResult placement) =>
        StudioRescueRequested?.Invoke(this, placement);

    private void OnIdentifyDisplayRequested(object? sender, IdentifyDisplayRequestedEventArgs e) =>
        _identifyFlashManager.ShowIdentifyFlash(e.Monitor, e.DisplayNumber, e.Duration);

    private static IStageOutputSurface DefaultCreateSurface(
        ActiveDisplayOutput output,
        GpuRenderDevice gpu,
        StageCompositor compositor) =>
        new DirectCompositionOutputSurface(
            output.StableId,
            gpu,
            compositor,
            output.SurfaceMode,
            output.Monitor.BoundsPx,
            output.Monitor.DpiScale);
}
