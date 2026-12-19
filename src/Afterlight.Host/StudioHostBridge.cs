using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Threading;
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
    private readonly bool _keepAliveInTray;
    private StudioWindow? _studioWindow;
    private readonly AlbumPlayerWindow _albumPlayerWindow;
    private bool _isShuttingDown;
    private bool _disposed;

    public StudioHostBridge(
        AfterlightApplicationHost appHost,
        bool enableBackgroundMediaDiscovery = true,
        bool startMinimizedInTray = false,
        bool keepAliveInTray = true)
    {
        _appHost = appHost ?? throw new ArgumentNullException(nameof(appHost));
        _keepAliveInTray = keepAliveInTray;

        // Give Studio its own independent preview GPU device & SceneRegistry (released on tray close)
        // so Studio previews NEVER contend on RenderSyncRoot with the 60 fps live desktop overlay!
        _studioVm = new StudioViewModel(
            settingsStore: _appHost.SettingsStore,
            displayRouting: _appHost.Routing,
            mediaService: _appHost.MediaService,
            demoAudio: _appHost.DemoAudio,
            loopbackAnalyzer: _appHost.LoopbackAnalyzer,
            sharedGpu: null,
            sharedRegistry: null,
            enableBackgroundDiscovery: enableBackgroundMediaDiscovery,
            deferUiResources: startMinimizedInTray);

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

        _appHost.TrayService.CustomFlyoutRequested += (_, pt) =>
            RunOnUi(() =>
            {
                if (_isShuttingDown || _disposed) return;
                var flyout = new TrayFlyoutWindow(_studioVm, ReopenAndFocusStudio, RequestFullApplicationShutdown);
                flyout.PositionNearScreenPoint(pt.ScreenX, pt.ScreenY);
                flyout.Show();
                flyout.Activate();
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

        // 4. StudioWindow is created lazily and truly disposed when closed to tray;
        //    if neither tray icon nor active show is present, closing Studio exits cleanly.
        ApplySnapshotToHost(_studioVm.CaptureLiveSettingsSnapshot());
    }

    public event EventHandler? ShutdownCompleted;

    public AfterlightApplicationHost AppHost => _appHost;
    public StudioViewModel ViewModel => _studioVm;
    public StudioWindow StudioWindow => EnsureStudioWindow();
    public bool IsStudioWindowOpen => _studioWindow is not null;
    public AlbumPlayerWindow AlbumPlayerWindow => _albumPlayerWindow;

    public void ShowInitialStudioWindow()
    {
        StudioWindow win = EnsureStudioWindow();
        win.Show();
        win.Activate();
    }

    public void CloseStudioToTray()
    {
        RunOnUi(() =>
        {
            if (_studioWindow is not null)
            {
                _studioWindow.Close();
            }
            else
            {
                _studioVm.ReleaseStudioUiResources();
                TrimMemoryToTray();
            }
        });
    }

    public void ReopenAndFocusStudio()
    {
        RunOnUi(() =>
        {
            if (_isShuttingDown || _disposed)
            {
                return;
            }

            StudioWindow win = EnsureStudioWindow();
            if (!win.IsVisible)
            {
                win.Show();
            }

            if (win.WindowState == WindowState.Minimized)
            {
                win.WindowState = WindowState.Normal;
            }

            win.Activate();
            win.Focus();
        });
    }

    private StudioWindow EnsureStudioWindow()
    {
        if (_studioWindow is not null)
        {
            return _studioWindow;
        }

        var win = new StudioWindow(_studioVm, ownsViewModel: false);
        win.Closed += OnStudioWindowClosed;
        _studioWindow = win;
        return win;
    }

    private void OnStudioWindowClosed(object? sender, EventArgs e)
    {
        if (sender is StudioWindow closed)
        {
            closed.Closed -= OnStudioWindowClosed;
        }
        _studioWindow = null;

        if (_isShuttingDown)
        {
            return;
        }

        if (_keepAliveInTray || _appHost.TrayService.IsTrayIconInstalled || _appHost.Routing.IsShowActive)
        {
            _studioVm.ReleaseStudioUiResources();
            Dispatcher.CurrentDispatcher.BeginInvoke(
                DispatcherPriority.ContextIdle,
                new Action(TrimMemoryToTray));
        }
        else
        {
            RequestFullApplicationShutdown();
        }
    }

    private static void TrimMemoryToTray()
    {
        GC.Collect(2, GCCollectionMode.Forced, blocking: true, compacting: true);
        GC.WaitForPendingFinalizers();
        GC.Collect(2, GCCollectionMode.Forced, blocking: true, compacting: true);
        try
        {
            SetProcessWorkingSetSize(Process.GetCurrentProcess().Handle, (IntPtr)(-1), (IntPtr)(-1));
        }
        catch
        {
            // Best-effort working-set trim.
        }
    }

    [DllImport("kernel32.dll")]
    private static extern bool SetProcessWorkingSetSize(IntPtr hProcess, IntPtr dwMinimumWorkingSetSize, IntPtr dwMaximumWorkingSetSize);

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
            try { _studioWindow?.ClosePermanently(); } catch { }
            _studioWindow = null;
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
        _appHost.StageHost.TextGlowIntensity = snap.TextGlowIntensity;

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
