using Afterlight.Core;
using Afterlight.Display;
using Afterlight.Host.Stage;
using Afterlight.Host.SystemServices;
using Afterlight.Media;
using Afterlight.Rendering;
using Afterlight.Rendering.Platform;

namespace Afterlight.Host;

/// <summary>
/// Top-level runtime coordinator uniting display routing, multi-monitor DirectComposition stage surfaces,
/// GSMTC media sessions + lyric resolution, WASAPI loopback, system tray, global shortcuts, power/lock guards,
/// and optional Idle stage.
/// Closing the Studio window while a show is active keeps the tray and presentation alive;
/// calling <see cref="QuitApplication"/> tears down every window, hotkey, audio buffer, and power request cleanly.
/// </summary>
public sealed class AfterlightApplicationHost : IDisposable
{
    private bool _disposed;

    public AfterlightApplicationHost(
        UserSettingsStore settingsStore,
        IDisplayTopologyProvider topologyProvider,
        IMediaSessionProvider mediaSessionProvider,
        IEnumerable<ILyricProvider>? lyricProviders = null,
        GpuRenderDevice? sharedGpu = null,
        StageOutputSurfaceFactory? stageSurfaceFactory = null,
        bool enableNativeTrayIcon = true,
        bool enableGlobalShortcuts = true,
        bool enableDemoHardwareAudio = true)
    {
        SettingsStore = settingsStore ?? throw new ArgumentNullException(nameof(settingsStore));
        TopologyProvider = topologyProvider ?? throw new ArgumentNullException(nameof(topologyProvider));

        SharedClock = new MediaClock();
        Routing = new DisplayRoutingController(TopologyProvider, SettingsStore, SharedClock);
        DemoAudio = new DemoAudioController(SharedClock, enableHardwareAudioOutput: enableDemoHardwareAudio);
        LyricResolver = new LyricResolver(SettingsStore, lyricProviders);
        LoopbackAnalyzer = new WasapiLoopbackAnalyzer();
        PaletteCrossfader = new PaletteCrossfader();

        MediaService = new WindowsMediaSessionService(
            mediaSessionProvider ?? throw new ArgumentNullException(nameof(mediaSessionProvider)),
            SettingsStore,
            SharedClock,
            LyricResolver,
            DemoAudio);

        StageHost = new MultiMonitorStageHost(
            Routing,
            MediaService,
            sharedGpuDevice: sharedGpu,
            loopbackAnalyzer: LoopbackAnalyzer,
            paletteCrossfader: PaletteCrossfader,
            surfaceFactory: stageSurfaceFactory);

        AfterlightUserSettings initial = Routing.GetSettingsSnapshot();

        PowerGuard = new PowerAndSessionGuard(SharedClock, StageHost);
        PowerGuard.KeepScreenAwakeUserEnabled = initial.KeepScreenAwakeWhilePlaying;
        PowerGuard.ReducedMotionManualOverride = initial.ReducedMotionOverride;
        PowerGuard.SessionResumedOrUnlocked += (_, _) => _ = MediaService.RefreshSessionsAsync();

        IdleStage = new IdleStageController(queryIsSessionLocked: () => PowerGuard.IsSessionLocked);
        IdleStage.IdleStageEntered += (_, _) => Routing.ShowPresentation();
        IdleStage.IdleStageExited += (_, wasActiveBefore) => Routing.SetShowActive(wasActiveBefore);

        TrayService = new SystemTrayService(Routing, SettingsStore, createNativeIcon: enableNativeTrayIcon);
        TrayService.OpenStudioRequested += (_, _) => OpenStudioRequested?.Invoke(this, EventArgs.Empty);
        TrayService.StyleSelected += (_, style) => StageHost.ActiveStyle = style;
        TrayService.KeepScreenAwakeToggled += (_, enabled) =>
        {
            PowerGuard.KeepScreenAwakeUserEnabled = enabled;
            SyncPowerGuardConditions();
        };
        TrayService.ToggleImmersiveRequested += (_, _) =>
        {
            bool anyImmersive = Routing.ActiveOutputs.Any(static o => o.SurfaceMode == PresentationSurfaceMode.ImmersiveFullscreen);
            if (anyImmersive)
            {
                StageHost.ExitImmersiveFullscreen();
            }
            else
            {
                DisplayMonitorInfo? target = Routing.ActiveDisplays.FirstOrDefault(static d => !d.IsPrimary)
                    ?? Routing.ActiveDisplays.FirstOrDefault();
                if (target is not null)
                {
                    StageHost.TryEnterImmersiveFullscreen(target.StableId, userExplicitlyConfirmedPrimary: true);
                }
            }
        };
        TrayService.QuitRequested += (_, _) => QuitApplication();

        if (enableGlobalShortcuts)
        {
            Shortcuts = new GlobalShortcutService(autoStart: true);
            Shortcuts.TogglePresentationRequested += (_, _) => Routing.SetShowActive(!Routing.IsShowActive);
            Shortcuts.OpenStudioRequested += (_, _) => OpenStudioRequested?.Invoke(this, EventArgs.Empty);
        }

        StageHost.OpenStudioRequested += (_, _) => OpenStudioRequested?.Invoke(this, EventArgs.Empty);
        StageHost.PresentationStateChanged += (_, _) => SyncPowerGuardConditions();
        MediaService.StateChanged += (_, _) => SyncPowerGuardConditions();

        SyncPowerGuardConditions();
    }

    public event EventHandler? OpenStudioRequested;
    public event EventHandler? ApplicationQuitCompleted;

    public UserSettingsStore SettingsStore { get; }
    public IDisplayTopologyProvider TopologyProvider { get; }
    public MediaClock SharedClock { get; }
    public DisplayRoutingController Routing { get; }
    public DemoAudioController DemoAudio { get; }
    public LyricResolver LyricResolver { get; }
    public WasapiLoopbackAnalyzer LoopbackAnalyzer { get; }
    public PaletteCrossfader PaletteCrossfader { get; }
    public WindowsMediaSessionService MediaService { get; }
    public MultiMonitorStageHost StageHost { get; }
    public PowerAndSessionGuard PowerGuard { get; }
    public IdleStageController IdleStage { get; }
    public SystemTrayService TrayService { get; }
    public GlobalShortcutService? Shortcuts { get; }

    public bool IsQuitCompleted { get; private set; }

    public void QuitApplication()
    {
        if (IsQuitCompleted)
        {
            return;
        }

        IsQuitCompleted = true;
        Dispose();
        ApplicationQuitCompleted?.Invoke(this, EventArgs.Empty);
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;

        Shortcuts?.Dispose();
        TrayService.Dispose();
        IdleStage.Dispose();
        PowerGuard.Dispose();
        LoopbackAnalyzer.Dispose();
        DemoAudio.Dispose();
        StageHost.Dispose();
        MediaService.Dispose();
        LyricResolver.Dispose();
        Routing.Dispose();
    }

    private void SyncPowerGuardConditions()
    {
        bool presentationVisible = Routing.IsShowActive && Routing.ActiveOutputs.Count > 0;
        bool mediaPlaying = !SharedClock.Sample().IsPaused;
        PowerGuard.UpdateRuntimeConditions(presentationVisible, mediaPlaying);
    }
}
