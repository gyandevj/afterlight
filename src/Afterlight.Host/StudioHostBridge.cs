using System.Windows;
using Afterlight.Core;
using Afterlight.Display;
using Afterlight.Host.Stage;
using Afterlight.Host.SystemServices;
using Afterlight.Studio.Models;
using Afterlight.Studio.ViewModels;
using Afterlight.Studio.Views;

namespace Afterlight.Host;

/// <summary>
/// Full two-way live wiring bridge between <see cref="AfterlightApplicationHost"/> (multi-monitor GPU stage,
/// system tray, global shortcuts, power/session lock guard, Idle stage, GSMTC + lyrics) and
/// <see cref="StudioWindow"/> + <see cref="AlbumPlayerWindow"/> + <see cref="StudioViewModel"/>.
/// Shares a single <c>GpuRenderDevice</c>, <c>SceneRegistry</c>, and <c>MediaClock</c> so switching styles
/// or adjusting settings applies instantaneously while preserving the exact playhead.
/// </summary>
public sealed class StudioHostBridge : IDisposable
{
    private readonly AfterlightApplicationHost _appHost;
    private readonly StudioViewModel _studioVm;
    private readonly StudioWindow _studioWindow;
    private readonly AlbumPlayerWindow _albumPlayerWindow;
    private bool _isShuttingDown;
    private bool _disposed;

    public StudioHostBridge(
        AfterlightApplicationHost appHost,
        bool enableBackgroundMediaDiscovery = true)
    {
        _appHost = appHost ?? throw new ArgumentNullException(nameof(appHost));

        // Share the single GpuRenderDevice, SceneRegistry, UserSettingsStore, DisplayRoutingController,
        // WindowsMediaSessionService, DemoAudioController, and WasapiLoopbackAnalyzer!
        _studioVm = new StudioViewModel(
            settingsStore: _appHost.SettingsStore,
            displayRouting: _appHost.Routing,
            mediaService: _appHost.MediaService,
            demoAudio: _appHost.DemoAudio,
            loopbackAnalyzer: _appHost.LoopbackAnalyzer,
            sharedGpu: _appHost.StageHost.SharedGpu,
            sharedRegistry: _appHost.StageHost.Scenes,
            enableBackgroundDiscovery: enableBackgroundMediaDiscovery);

        _studioWindow = new StudioWindow(_studioVm, ownsViewModel: false);
        _albumPlayerWindow = new AlbumPlayerWindow(_studioVm);

        // Primary-display ImmersiveFullscreen confirmation shared across both StageHost and Studio Screen popover!
        _appHost.StageHost.ConfirmImmersiveOnPrimaryDisplay = monitor =>
        {
            DisplaySelectionItem? item = _appHost.Routing.DisplayItems
                .FirstOrDefault(d => string.Equals(d.StableId, monitor.StableId, StringComparison.OrdinalIgnoreCase));
            if (item is not null && _studioVm.ConfirmPrimaryImmersiveCallback is not null)
            {
                return _studioVm.ConfirmPrimaryImmersiveCallback(item);
            }
            return false;
        };

        // 1. Studio -> StageHost / PowerGuard / IdleStage live propagation
        _studioVm.LiveSettingsChanged += OnStudioLiveSettingsChanged;
        _studioVm.ShowAlbumPlayerChanged += OnShowAlbumPlayerChanged;
        _studioVm.QuitRequested += (_, _) => RequestFullApplicationShutdown();

        // 2. Tray / Global Hotkeys / SingleInstance / Immersive HUD -> Studio propagation
        _appHost.OpenStudioRequested += (_, _) => ReopenAndFocusStudio();

        _appHost.TrayService.StyleSelected += (_, style) =>
            RunOnUi(() => _studioVm.ApplyStyleLive(style));

        _appHost.TrayService.TextSizeChanged += (_, scale) =>
            RunOnUi(() => _studioVm.TextSizeScale = scale);

        _appHost.TrayService.KeepScreenAwakeToggled += (_, enabled) =>
            RunOnUi(() => _studioVm.KeepScreenAwakeWhilePlaying = enabled);

        _appHost.TrayService.AboutRequested += (_, _) =>
            RunOnUi(() =>
            {
                ReopenAndFocusStudio();
                _studioVm.OpenPopover = StudioPopoverKind.About;
            });

        // 3. Idle Stage <-> AlbumPlayerWindow coordination
        _appHost.IdleStage.IdleStageEntered += (_, _) =>
            RunOnUi(() =>
            {
                _studioVm.IsMotionArtExpanded = _studioVm.UseExpandedMotionArtInIdleStage;
                if (!_albumPlayerWindow.IsVisible)
                {
                    _albumPlayerWindow.Show();
                }
            });

        _appHost.IdleStage.IdleStageExited += (_, _) =>
            RunOnUi(() =>
            {
                if (!_studioVm.ShowAlbumPlayerWindow && _albumPlayerWindow.IsVisible)
                {
                    _albumPlayerWindow.Hide();
                }
            });

        // 4. StudioWindow lifecycle:
        //    - If IsShowActive == true when user clicks 'X', StudioWindow.OnClosing cancels and hides to tray!
        //    - If IsShowActive == false when user clicks 'X', StudioWindow closes and shuts down cleanly!
        _studioWindow.Closed += (_, _) =>
        {
            if (!_isShuttingDown)
            {
                RequestFullApplicationShutdown();
            }
        };

        // Apply initial Studio snapshot immediately to StageHost, PowerGuard, and IdleStage.
        ApplySnapshotToHost(_studioVm.CaptureLiveSettingsSnapshot());
    }

    public event EventHandler? ShutdownCompleted;

    public AfterlightApplicationHost AppHost => _appHost;
    public StudioViewModel ViewModel => _studioVm;
    public StudioWindow StudioWindow => _studioWindow;
    public AlbumPlayerWindow AlbumPlayerWindow => _albumPlayerWindow;

    public void ShowInitialStudioWindow()
    {
        _studioWindow.Show();
        _studioWindow.Activate();
    }

    public void ReopenAndFocusStudio()
    {
        RunOnUi(() =>
        {
            if (_isShuttingDown || _disposed)
            {
                return;
            }

            if (!_studioWindow.IsVisible)
            {
                _studioWindow.Show();
            }

            if (_studioWindow.WindowState == WindowState.Minimized)
            {
                _studioWindow.WindowState = WindowState.Normal;
            }

            _studioWindow.Activate();
            _studioWindow.Focus();
        });
    }

    public void RequestFullApplicationShutdown()
    {
        if (_isShuttingDown)
        {
            return;
        }
        _isShuttingDown = true;

        RunOnUi(() =>
        {
            try { _albumPlayerWindow.ClosePermanently(); } catch { }
            try { _studioWindow.ClosePermanently(); } catch { }
            try { _studioVm.Dispose(); } catch { }
            try { _appHost.QuitApplication(); } catch { }
            ShutdownCompleted?.Invoke(this, EventArgs.Empty);
        });
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }
        _disposed = true;
        RequestFullApplicationShutdown();
    }

    private void OnStudioLiveSettingsChanged(object? sender, StudioLiveSettingsSnapshot snap) =>
        ApplySnapshotToHost(snap);

    private void ApplySnapshotToHost(StudioLiveSettingsSnapshot snap)
    {
        _appHost.StageHost.ActiveStyle = snap.AppliedStyle;
        _appHost.StageHost.SelectedPalette = snap.EffectivePalette;
        _appHost.StageHost.LightOptions = snap.LightOptions;
        _appHost.StageHost.GlobalLayerMode = snap.LayerMode;
        _appHost.StageHost.BatteryMode30Fps = snap.BatteryMode30Fps;
        _appHost.StageHost.ReducedMotion = snap.EffectiveReducedMotion;

        _appHost.PowerGuard.KeepScreenAwakeUserEnabled = snap.KeepScreenAwakeWhilePlaying;
        _appHost.PowerGuard.ReducedMotionManualOverride = snap.ReducedMotionOverride;
        _appHost.PowerGuard.UpdateRuntimeConditions(
            isPresentationVisible: _appHost.Routing.IsShowActive && _appHost.Routing.ActiveOutputs.Count > 0,
            isMediaPlaying: !_appHost.SharedClock.Sample().IsPaused);

        _appHost.IdleStage.IdleTimeout = TimeSpan.FromMinutes(snap.IdleStageTimeoutMinutes);
        _appHost.IdleStage.PlayerLayout = snap.UseExpandedMotionArtInIdleStage
            ? IdleStagePlayerLayout.ExpandedMotionArt
            : IdleStagePlayerLayout.CompactAlbumPlayer;

        if (snap.EnableIdleStage)
        {
            _appHost.IdleStage.IsEnabled = true;
            _appHost.IdleStage.StartPolling();
        }
        else
        {
            _appHost.IdleStage.StopPolling();
            _appHost.IdleStage.IsEnabled = false;
        }
    }

    private void OnShowAlbumPlayerChanged(object? sender, bool visible)
    {
        RunOnUi(() =>
        {
            if (_isShuttingDown) return;
            if (visible)
            {
                _albumPlayerWindow.Show();
                _albumPlayerWindow.Activate();
            }
            else if (_albumPlayerWindow.IsVisible)
            {
                _albumPlayerWindow.Hide();
            }
        });
    }

    private static void RunOnUi(Action action)
    {
        if (Application.Current?.Dispatcher is { } disp && !disp.CheckAccess())
        {
            disp.Invoke(action);
        }
        else
        {
            action();
        }
    }
}
