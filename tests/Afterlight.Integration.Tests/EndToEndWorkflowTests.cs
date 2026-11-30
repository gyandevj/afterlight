using System.IO;
using System.IO.Compression;
using System.Runtime.InteropServices;
using System.Text;
using Afterlight.Core;
using Afterlight.Display;
using Afterlight.Host;
using Afterlight.Host.Stage;
using Afterlight.Host.SystemServices;
using Afterlight.Installer;
using Afterlight.Media;
using Afterlight.Rendering;
using Afterlight.Rendering.Lighting;
using Afterlight.Rendering.Platform;
using Microsoft.Win32;
using Xunit;
using Xunit.Abstractions;

namespace Afterlight.Integration.Tests;

public sealed class EndToEndWorkflowTests(ITestOutputHelper output)
{
    private const uint WS_EX_TRANSPARENT = 0x00000020u;
    private const uint WS_EX_LAYERED = 0x00080000u;
    private const uint WS_EX_NOACTIVATE = 0x08000000u;
    private const uint WM_NCHITTEST = 0x0084u;
    private const int HTTRANSPARENT = -1;

    private const string Main240Id = "path:DISPLAY#ACR1238#UID100|edid:7204-1238";
    private const string External2Id = "path:DISPLAY#DELA1C2#UID200|edid:10AC-A1C2";
    private const string LaptopId = "path:DISPLAY#SDC419C#UID300|edid:834C-419C";

    [Fact]
    public void Workflow1_CleanSingleDisplayFirstLaunch_RealDirectCompositionClickThroughOverlay_PreservesFocus_PassesHitTest_AndZeroIdleBusyLoop()
    {
        using var scope = new IsolatedProfileScope();
        var store = new UserSettingsStore(scope.AppDataPath);

        var singleLaptop = DisplayMonitorInfo.Create(
            stableId: LaptopId,
            deviceName: @"\\.\DISPLAY1",
            friendlyName: "Built-in Display",
            isBuiltIn: true,
            isPrimary: true,
            boundsPx: new ScreenRectPx(80, 80, 640, 360),
            workAreaPx: new ScreenRectPx(80, 80, 640, 320),
            dpiScale: 1.0,
            refreshRateHz: 60);

        var topology = new MutableTopologyProvider(singleLaptop);
        using var sessionProvider = new MutableMediaSessionProvider();
        using var appHost = new AfterlightApplicationHost(
            store,
            topology,
            sessionProvider,
            enableNativeTrayIcon: false,
            enableGlobalShortcuts: false,
            enableDemoHardwareAudio: false);

        appHost.MediaService.SwitchToDemoMode(initialPositionSeconds: 5.9, paused: false);

        // 1. Clean 1-screen first launch: auto-targets single laptop for Lyrics + EdgeLight, skips screen picker,
        //    and render loop is completely stopped (0% busy loop) while hidden!
        Assert.False(appHost.Routing.ShouldPromptForScreenSelection);
        Assert.False(appHost.StageHost.IsRenderLoopRunning);
        Assert.Equal(0, appHost.StageHost.ActiveSurfaceCount);

        IntPtr foregroundBefore = GetForegroundWindow();

        // 2. User clicks "Show lyrics" (1 action) -> opens real DirectComposition click-through HWND!
        appHost.Routing.ShowPresentation();
        Assert.True(appHost.StageHost.IsRenderLoopRunning);
        Assert.Equal(1, appHost.StageHost.ActiveSurfaceCount);

        IStageOutputSurface surface = Assert.Single(appHost.StageHost.GetActiveSurfacesSnapshot());
        Assert.NotEqual(IntPtr.Zero, surface.Handle);
        Assert.Equal(PresentationSurfaceMode.ClickThroughOverlay, surface.SurfaceMode);

        // Verify exact Win32 click-through & no-activate extended window styles + HTTRANSPARENT pointer pass-through!
        uint exStyle = surface.ExtendedWindowStyles;
        Assert.NotEqual(0u, exStyle & WS_EX_LAYERED);
        Assert.NotEqual(0u, exStyle & WS_EX_TRANSPARENT);
        Assert.NotEqual(0u, exStyle & WS_EX_NOACTIVATE);

        int hitTest = (int)SendMessageW(surface.Handle, WM_NCHITTEST, IntPtr.Zero, (IntPtr)((120 << 16) | 120));
        Assert.Equal(HTTRANSPARENT, hitTest);

        // Showing the click-through overlay NEVER steals foreground focus!
        IntPtr foregroundAfter = GetForegroundWindow();
        Assert.Equal(foregroundBefore, foregroundAfter);
        Assert.NotEqual(surface.Handle, foregroundAfter);

        // Render synchronized GPU frame and capture real hardware telemetry.
        int renderedOutputs = appHost.StageHost.RenderSingleSynchronizedTick();
        Assert.Equal(1, renderedOutputs);

        PerformanceTelemetrySnapshot telemetry = appHost.StageHost.CaptureTelemetrySnapshot();
        output.WriteLine($"GPU='{telemetry.GpuAdapterDescription}', HW={telemetry.IsHardwareAccelerated}, AvgMs={telemetry.AverageFrameTimeMs:F2}, MemMB={telemetry.WorkingSetMegabytes:F1}");
        Assert.True(telemetry.TotalRenderedFrames >= 1);
        Assert.Equal(60, telemetry.TargetFps);

        // 30 fps Battery Mode toggle check
        appHost.StageHost.BatteryMode30Fps = true;
        Assert.Equal(30, appHost.StageHost.TargetFps);

        // Hiding presentation tears down stage HWND and stops render loop completely (0% busy loop)!
        appHost.Routing.HidePresentation();
        Assert.False(appHost.StageHost.IsRenderLoopRunning);
        Assert.Equal(0, appHost.StageHost.ActiveSurfaceCount);
    }

    [Fact]
    public void Workflow2And3_ThreeDisplayIndependentRouting_PrimaryImmersiveSafeguard_AndLive3To1To3HotplugDuringPlayback()
    {
        using var scope = new IsolatedProfileScope();
        var store = new UserSettingsStore(scope.AppDataPath);

        long fakeTicks = 10_000_000L;
        const long tickFreq = 10_000_000L;
        DateTimeOffset fakeUtc = new(2026, 11, 27, 21, 0, 0, TimeSpan.Zero);

        var (main240, ext2, laptop) = CreateThreeDisplays();
        var topology = new MutableTopologyProvider(main240, ext2, laptop);
        var sharedClock = new MediaClock(() => fakeTicks, tickFreq, () => fakeUtc);
        sharedClock.StartDemo(DemoFixture.DemoTrackId, DemoFixture.DemoDurationSeconds, initialPositionSeconds: 4.20, paused: false, loop: true);

        using var routing = new DisplayRoutingController(topology, store, sharedClock, startShowActive: true);
        using var lyricResolver = new LyricResolver(store, []);
        using var sessionProvider = new MutableMediaSessionProvider();
        using var mediaService = new WindowsMediaSessionService(sessionProvider, store, sharedClock, lyricResolver);

        var createdSurfaces = new List<TrackingStageSurface>();
        using var stageHost = new MultiMonitorStageHost(
            routing,
            mediaService,
            surfaceFactory: (ao, _, _) =>
            {
                var s = new TrackingStageSurface(ao.StableId, ao.SurfaceMode, ao.Monitor.BoundsPx, ao.Monitor.DpiScale);
                createdSurfaces.Add(s);
                return s;
            });

        // Configure "My desk": 240Hz main = false/false, External #2 = true/true, Laptop = false/true.
        routing.SetDisplayRouting(Main240Id, lyricsEnabled: false, edgeLightEnabled: false);
        routing.SetDisplayRouting(External2Id, lyricsEnabled: true, edgeLightEnabled: true);
        routing.SetDisplayRouting(LaptopId, lyricsEnabled: false, edgeLightEnabled: true);

        Assert.Equal(2, stageHost.ActiveSurfaceCount);
        Assert.DoesNotContain(stageHost.GetActiveSurfacesSnapshot(), static s => s.StableId == Main240Id);

        // Primary display safeguard: entering ImmersiveFullscreen on 240Hz primary WITHOUT confirmation is blocked!
        bool confirmationPrompted = false;
        stageHost.ConfirmImmersiveOnPrimaryDisplay = _ =>
        {
            confirmationPrompted = true;
            return false; // User declines covering primary desktop
        };
        Assert.False(stageHost.TryEnterImmersiveFullscreen(Main240Id));
        Assert.True(confirmationPrompted);

        // Entering ImmersiveFullscreen on non-primary External #2 succeeds cleanly without prompt!
        Assert.True(stageHost.TryEnterImmersiveFullscreen(External2Id));
        Assert.Equal(
            PresentationSurfaceMode.ImmersiveFullscreen,
            stageHost.GetActiveSurfacesSnapshot().Single(static s => s.StableId == External2Id).SurfaceMode);

        // Place Studio window on External #2 at X=2900 DIPs.
        StudioPlacementResult? rescuedEventPayload = null;
        stageHost.StudioRescueRequested += (_, rescued) => rescuedEventPayload = rescued;
        routing.UpdateStudioWindowBounds(new ScreenRectDip(2900, 120, 1060, 680));

        // Render tick on 3 monitors (External #2 = Together, Laptop = LightOnly).
        Assert.Equal(2, stageHost.RenderSingleSynchronizedTick());
        TrackingStageSurface extSurface = (TrackingStageSurface)stageHost.GetActiveSurfacesSnapshot().Single(static s => s.StableId == External2Id);
        TrackingStageSurface lapSurface = (TrackingStageSurface)stageHost.GetActiveSurfacesSnapshot().Single(static s => s.StableId == LaptopId);
        Assert.Equal(StageLayerMode.Together, extSurface.LastLayerMode);
        Assert.Equal(StageLayerMode.LightOnly, lapSurface.LastLayerMode);
        Assert.Equal(extSurface.LastFrameTimeSeconds, lapSurface.LastFrameTimeSeconds, precision: 4);

        // === LIVE UNDOCK (3 -> 1) DURING PLAYBACK ===
        fakeTicks += 3 * tickFreq; // +3.0s -> 7.20s
        var undockedLaptop = DisplayMonitorInfo.Create(
            stableId: LaptopId,
            deviceName: @"\\.\DISPLAY1",
            friendlyName: "Built-in Display",
            isBuiltIn: true,
            isPrimary: true,
            boundsPx: new ScreenRectPx(0, 0, 1920, 1080),
            workAreaPx: new ScreenRectPx(0, 0, 1920, 1008),
            dpiScale: 1.5,
            refreshRateHz: 60);

        topology.SetDisplays(undockedLaptop);

        // Studio rescued onto laptop 1280x672 DIP work area!
        Assert.NotNull(rescuedEventPayload);
        Assert.True(rescuedEventPayload!.WasRescuedFromOffscreen);
        Assert.Equal(LaptopId, rescuedEventPayload.TargetMonitorStableId);

        // External #2 immersive surface disposed; Laptop hosts ONE temporary ClickThroughOverlay (Together)!
        Assert.True(extSurface.IsDisposed);
        IStageOutputSurface fallbackSurf = Assert.Single(stageHost.GetActiveSurfacesSnapshot());
        Assert.Equal(LaptopId, fallbackSurf.StableId);
        Assert.Equal(PresentationSurfaceMode.ClickThroughOverlay, fallbackSurf.SurfaceMode);

        Assert.Equal(1, stageHost.RenderSingleSynchronizedTick());
        Assert.Equal(StageLayerMode.Together, ((TrackingStageSurface)fallbackSurf).LastLayerMode);
        Assert.Equal(7.20, ((TrackingStageSurface)fallbackSurf).LastFrameTimeSeconds, precision: 3);

        // === LIVE REDOCK (1 -> 3) WITH SWAPPED \\.\DISPLAY NUMBERS ===
        fakeTicks += 2 * tickFreq; // +2.0s -> 9.20s
        var (swappedMain, swappedExt2, swappedLaptop) = CreateThreeDisplays(
            mainDev: @"\\.\DISPLAY3",
            extDev: @"\\.\DISPLAY1",
            lapDev: @"\\.\DISPLAY2");

        topology.SetDisplays(swappedLaptop, swappedExt2, swappedMain);

        // Temporary fallback removed; exact saved 3-display surfaces restored with ZERO duplicate overlays!
        Assert.Equal(2, stageHost.ActiveSurfaceCount);
        Assert.Equal(2, stageHost.GetActiveSurfacesSnapshot().Select(static s => s.StableId).Distinct().Count());
        Assert.DoesNotContain(stageHost.GetActiveSurfacesSnapshot(), static s => s.StableId == Main240Id);

        Assert.Equal(2, stageHost.RenderSingleSynchronizedTick());
        TrackingStageSurface restoredExt = (TrackingStageSurface)stageHost.GetActiveSurfacesSnapshot().Single(static s => s.StableId == External2Id);
        TrackingStageSurface restoredLap = (TrackingStageSurface)stageHost.GetActiveSurfacesSnapshot().Single(static s => s.StableId == LaptopId);
        Assert.Equal(StageLayerMode.Together, restoredExt.LastLayerMode);
        Assert.Equal(StageLayerMode.LightOnly, restoredLap.LastLayerMode);
        Assert.Equal(9.20, restoredExt.LastFrameTimeSeconds, precision: 3);

        // Deliberately hidden show stays hidden across 3 -> 1 -> 3!
        routing.HidePresentation();
        Assert.Equal(0, stageHost.ActiveSurfaceCount);
        topology.SetDisplays(undockedLaptop);
        Assert.Equal(0, stageHost.ActiveSurfaceCount);
        topology.SetDisplays(swappedMain, swappedExt2, swappedLaptop);
        Assert.Equal(0, stageHost.ActiveSurfaceCount);
    }

    [Fact]
    public async Task Workflow4_LiveSpotifyLoop_MidTrack_PauseSeek_DoubleSkip_UnavailableTimeline_PlainText_Instrumental_AndOfflineImport()
    {
        using var scope = new IsolatedProfileScope();
        var store = new UserSettingsStore(scope.AppDataPath);

        long fakeTicks = 1_000_000L;
        const long tickFreq = 10_000_000L;
        DateTimeOffset fakeUtc = new(2026, 11, 27, 22, 0, 0, TimeSpan.Zero);

        var laptop = DisplayMonitorInfo.Create(
            stableId: LaptopId,
            deviceName: @"\\.\DISPLAY1",
            friendlyName: "Built-in Display",
            isBuiltIn: true,
            isPrimary: true,
            boundsPx: new ScreenRectPx(0, 0, 1920, 1080),
            workAreaPx: new ScreenRectPx(0, 0, 1920, 1008),
            dpiScale: 1.5,
            refreshRateHz: 60);

        var topology = new MutableTopologyProvider(laptop);
        var clock = new MediaClock(() => fakeTicks, tickFreq, () => fakeUtc);
        var trackAGate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        var catalogProvider = new ScenarioLyricProvider(trackAGate);
        using var resolver = new LyricResolver(store, [catalogProvider]);
        using var routing = new DisplayRoutingController(topology, store, clock, startShowActive: true);
        using var sessionProvider = new MutableMediaSessionProvider();
        using var mediaService = new WindowsMediaSessionService(sessionProvider, store, clock, resolver, getUtcNow: () => fakeUtc);

        TrackingStageSurface? activeSurf = null;
        using var stageHost = new MultiMonitorStageHost(
            routing,
            mediaService,
            surfaceFactory: (ao, _, _) => activeSurf = new TrackingStageSurface(ao.StableId, ao.SurfaceMode, ao.Monitor.BoundsPx, ao.Monitor.DpiScale));

        // 1. Spotify already mid-track at 52.4s -> joins at 52.4s (never resets to 0s!).
        var baseCaps = new MediaTransportCapabilities(true, true, true, true, true);
        var midTrack = new MediaSessionSnapshot(
            "Spotify.exe", "Spotify", KnownMusicServiceKind.Spotify,
            "Harbor Lights", "Afterlight", "Coast", MediaPlaybackState.Playing,
            ReportedPositionSeconds: 52.40, DurationSeconds: 200.0, TimelineLastUpdatedUtc: fakeUtc, PlaybackRate: 1.0, baseCaps);

        sessionProvider.SetSessions(midTrack);
        await mediaService.RefreshSessionsAsync();
        Assert.Equal(StudioMediaStatusKind.Live, mediaService.StudioStatus);
        Assert.Equal(52.40, clock.Sample().RawPositionSeconds, precision: 2);

        // 2. Pause freezes clock; Resume advances; Seek forward & backward snaps cleanly!
        await mediaService.PauseAsync();
        fakeTicks += 5 * tickFreq; // 5s pass while paused -> position stays frozen at 52.40s!
        Assert.Equal(52.40, clock.Sample().RawPositionSeconds, precision: 2);

        await mediaService.PlayAsync();
        await mediaService.SeekToAsync(88.0);
        Assert.Equal(88.0, clock.Sample().RawPositionSeconds, precision: 2);
        await mediaService.SeekToAsync(14.5);
        Assert.Equal(14.5, clock.Sample().RawPositionSeconds, precision: 2);

        // 3. Rapid skip twice (SlowStaleA -> SkipB -> FinalC): stale completion from A NEVER overwrites C!
        Task refreshA = mediaService.RefreshSessionsAsync();
        sessionProvider.SetSessions(midTrack with { Title = "SlowStaleA", ReportedPositionSeconds = 1.0 });
        Task taskA = mediaService.RefreshSessionsAsync();

        sessionProvider.SetSessions(midTrack with { Title = "SkipB", ReportedPositionSeconds = 1.0 });
        Task taskB = mediaService.RefreshSessionsAsync();

        sessionProvider.SetSessions(midTrack with { Title = "InstrumentalDrift", ReportedPositionSeconds = 10.0 });
        await mediaService.RefreshSessionsAsync();

        trackAGate.TrySetResult();
        await Task.WhenAll(refreshA, taskA, taskB);

        // 4. Instrumental track keeps Edge Light running (LightOnly) with zero lyric text!
        Assert.Equal(TimingPrecision.Instrumental, mediaService.ActiveLyricDocument!.Precision);
        stageHost.RenderSingleSynchronizedTick();
        Assert.Equal(StageLayerMode.LightOnly, activeSurf!.LastLayerMode);

        // 5. Plain-only lyric reports NoTiming for auto-sync while exposing PlainText document for manual reading!
        sessionProvider.SetSessions(midTrack with { Title = "PlainPoem", ReportedPositionSeconds = 5.0 });
        await mediaService.RefreshSessionsAsync();
        Assert.Equal(TimingPrecision.PlainText, mediaService.ActiveLyricDocument!.Precision);
        Assert.Equal(StudioMediaStatusKind.NoTiming, mediaService.StudioStatus);

        // 6. Remote playback without useful local timeline -> UnavailableTimeline & null ActiveLyricDocument (never demo!).
        sessionProvider.SetSessions(midTrack with
        {
            Title = "RemoteConnectTrack",
            ReportedPositionSeconds = 0.0,
            DurationSeconds = 0.0,
            TimelineLastUpdatedUtc = DateTimeOffset.MinValue,
            Capabilities = baseCaps with { CanSeek = false }
        });
        await mediaService.RefreshSessionsAsync();
        Assert.Equal(StudioMediaStatusKind.UnavailableTimeline, mediaService.StudioStatus);
        Assert.Null(mediaService.ActiveLyricDocument);

        // 7. Offline local Enhanced LRC import binds and activates WordVerified!
        string offlineLrc = Path.Combine(scope.AppDataPath, "offline_song.lrc");
        File.WriteAllText(offlineLrc, "[00:01.00]<00:01.00>Offline <00:01.80>verified<00:02.50>", Encoding.UTF8);
        var offlineQuery = new TrackQuery("OfflineBoundSong", "Afterlight", "Coast", 200.0);
        resolver.BindAndImportLocalFile(offlineQuery, offlineLrc);

        sessionProvider.SetSessions(midTrack with { Title = "OfflineBoundSong", ReportedPositionSeconds = 1.5, TimelineLastUpdatedUtc = fakeUtc });
        await mediaService.RefreshSessionsAsync();
        Assert.Equal(TimingPrecision.WordVerified, mediaService.ActiveLyricDocument!.Precision);
        Assert.Equal(StudioMediaStatusKind.Live, mediaService.StudioStatus);
    }

    [Fact]
    public async Task Workflow5_SingleInstanceIpc_PowerAndSessionLockGuard_IdleStage_Hotkeys_AndPerUserInstallerRoundTrip()
    {
        using var scope = new IsolatedProfileScope();

        // 1. SingleInstanceCoordinator IPC forwards secondary launch activation!
        string uniqueId = Guid.NewGuid().ToString("N")[..12];
        string? receivedPayload = null;
        var activatedTcs = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);

        using (var primary = new SingleInstanceCoordinator(uniqueId))
        {
            Assert.True(primary.IsPrimaryInstance);
            primary.SecondInstanceActivated += (_, msg) =>
            {
                receivedPayload = msg;
                activatedTcs.TrySetResult(msg);
            };

            using var secondary = new SingleInstanceCoordinator(uniqueId);
            Assert.False(secondary.IsPrimaryInstance);
            Assert.True(await secondary.SignalPrimaryInstanceAsync("OPEN_STUDIO"));

            string awaited = await activatedTcs.Task.WaitAsync(TimeSpan.FromSeconds(3));
            Assert.Equal("OPEN_STUDIO", awaited);
            Assert.Equal("OPEN_STUDIO", receivedPayload);
        }

        // 2. PowerAndSessionGuard scopes KeepScreenAwake strictly and suspends/restores across SessionLock/Unlock!
        var clock = new MediaClock();
        clock.StartDemo("demo", 20.0, paused: false);
        bool osAwakeHeld = false;

        using (var powerGuard = new PowerAndSessionGuard(clock, externalKeepAwakeHook: held => osAwakeHeld = held))
        {
            powerGuard.KeepScreenAwakeUserEnabled = true;
            powerGuard.UpdateRuntimeConditions(isPresentationVisible: true, isMediaPlaying: true);
            Assert.True(powerGuard.IsDisplayKeepAwakeActive);
            Assert.True(osAwakeHeld);

            // Pause immediately releases sleep request!
            powerGuard.UpdateRuntimeConditions(isPresentationVisible: true, isMediaPlaying: false);
            Assert.False(powerGuard.IsDisplayKeepAwakeActive);
            Assert.False(osAwakeHeld);

            // Playing + visible re-acquires; SessionLock immediately releases!
            powerGuard.UpdateRuntimeConditions(isPresentationVisible: true, isMediaPlaying: true);
            Assert.True(powerGuard.IsDisplayKeepAwakeActive);
            powerGuard.HandleSessionLockTransition(sessionLocked: true);
            Assert.False(powerGuard.IsDisplayKeepAwakeActive);

            powerGuard.HandleSessionLockTransition(sessionLocked: false);
            Assert.True(powerGuard.IsDisplayKeepAwakeActive);
        }
        Assert.False(osAwakeHeld); // Dispose releases cleanly!

        // 3. IdleStageController enters after timeout, respects fullscreen apps, and exits immediately on deliberate input!
        TimeSpan simulatedIdle = TimeSpan.Zero;
        bool fullscreenGameActive = false;
        bool locked = false;

        using (var idle = new IdleStageController(
            queryIsSessionLocked: () => locked,
            queryIdleDuration: () => simulatedIdle,
            queryOtherFullscreenOrScreensaverActive: () => fullscreenGameActive))
        {
            idle.IdleTimeout = TimeSpan.FromSeconds(10);
            idle.IsEnabled = true;

            // Blocked while fullscreen D3D game is active
            simulatedIdle = TimeSpan.FromSeconds(30);
            fullscreenGameActive = true;
            idle.EvaluateTick(currentPresentationActive: false);
            Assert.False(idle.IsIdleStageActive);

            // Enters when desktop is clear & unlocked
            fullscreenGameActive = false;
            idle.EvaluateTick(currentPresentationActive: false);
            Assert.True(idle.IsIdleStageActive);

            // Exits immediately on deliberate user mouse/key input!
            simulatedIdle = TimeSpan.FromMilliseconds(50);
            idle.EvaluateTick(currentPresentationActive: true);
            Assert.False(idle.IsIdleStageActive);
        }

        // 4. Per-User InstallerEngine install + registry + clean uninstall round-trip in isolated temp folder!
        string payloadZipPath = Path.Combine(scope.AppDataPath, "test-portable.zip");
        using (var zip = ZipFile.Open(payloadZipPath, ZipArchiveMode.Create))
        {
            ZipArchiveEntry exeEntry = zip.CreateEntry("Afterlight.exe");
            using var writer = new StreamWriter(exeEntry.Open(), Encoding.UTF8);
            writer.Write("MZ-stub-portable-binary");
        }

        string installDir = Path.Combine(scope.AppDataPath, "Programs", "Afterlight");
        string testRegKey = $@"Software\AfterlightTests\Uninstall_{Guid.NewGuid():N}";

        try
        {
            InstallResult installRes = InstallerEngine.Install(new InstallOptions(
                CustomInstallDirectory: installDir,
                ExplicitPayloadZipPath: payloadZipPath,
                UninstallRegistrySubKey: testRegKey,
                CreateStartMenuShortcut: false,
                CreateDesktopShortcut: false,
                Silent: true));

            Assert.True(installRes.Succeeded, installRes.ErrorMessage);
            Assert.True(File.Exists(Path.Combine(installDir, "Afterlight.exe")));

            using (RegistryKey? reg = Registry.CurrentUser.OpenSubKey(testRegKey))
            {
                Assert.NotNull(reg);
                Assert.Equal("Afterlight", reg!.GetValue("DisplayName"));
            }

            Assert.True(InstallerEngine.Uninstall(
                customInstallDirectory: installDir,
                uninstallRegistrySubKey: testRegKey,
                removeShortcuts: false));

            Assert.False(Directory.Exists(installDir));
            Assert.Null(Registry.CurrentUser.OpenSubKey(testRegKey));
        }
        finally
        {
            Registry.CurrentUser.DeleteSubKeyTree(@"Software\AfterlightTests", throwOnMissingSubKey: false);
        }
    }

    [Fact]
    public void Workflow6_StudioHostLiveBridge_OneScreenHidesMonitorPicker_StyleSwitchPreservesClock_AndCloseToTrayVsQuit()
    {
        Exception? capturedError = null;

        var staThread = new Thread(() =>
        {
            try
            {
                using var scope = new IsolatedProfileScope();
                var store = new UserSettingsStore(scope.AppDataPath);

                // 1920x1080 @ 150% scaling = 1280x672 DIP work area on 1 laptop screen
                var singleLaptop = DisplayMonitorInfo.Create(
                    stableId: LaptopId,
                    deviceName: @"\\.\DISPLAY1",
                    friendlyName: "Built-in Display",
                    isBuiltIn: true,
                    isPrimary: true,
                    boundsPx: new ScreenRectPx(0, 0, 1920, 1080),
                    workAreaPx: new ScreenRectPx(0, 0, 1920, 1008),
                    dpiScale: 1.5,
                    refreshRateHz: 60);

                var topology = new MutableTopologyProvider(singleLaptop);
                using var sessionProvider = new MutableMediaSessionProvider();
                using var appHost = new AfterlightApplicationHost(
                    store,
                    topology,
                    sessionProvider,
                    stageSurfaceFactory: (ao, _, _) => new TrackingStageSurface(ao.StableId, ao.SurfaceMode, ao.Monitor.BoundsPx, ao.Monitor.DpiScale),
                    enableNativeTrayIcon: false,
                    enableGlobalShortcuts: false,
                    enableDemoHardwareAudio: false);

                using var bridge = new StudioHostBridge(appHost, enableBackgroundMediaDiscovery: false);

                // 1. Effortless 1-screen rule: [Choose display ▾] banner MUST be strictly hidden/collapsed on 1 screen,
                //    Studio bounds clamped cleanly inside 1280x672 DIP work area (1060x644)!
                Assert.False(bridge.StudioWindow.IsChooseDisplayBannerVisible);
                Assert.Equal(1060.0, bridge.StudioWindow.Width);
                Assert.Equal(644.0, bridge.StudioWindow.Height);
                Assert.Equal(StyleId.Constellation, appHost.StageHost.ActiveStyle);

                // 2. Clicking "Show lyrics" activates transparent ClickThroughOverlay on laptop immediately!
                bridge.ViewModel.ToggleShowPresentationCommand.Execute(null);
                Assert.True(appHost.Routing.IsShowActive);
                Assert.Equal(1, appHost.StageHost.ActiveSurfaceCount);
                Assert.Equal(
                    PresentationSurfaceMode.ClickThroughOverlay,
                    Assert.Single(appHost.StageHost.GetActiveSurfacesSnapshot()).SurfaceMode);

                // 3. Switching styles in Studio (and from System Tray) updates StageHost live while preserving exact MediaClock playhead!
                appHost.SharedClock.Seek(11.35);
                appHost.SharedClock.SetPaused(true);
                double playheadBefore = appHost.SharedClock.Sample().EffectiveLyricTimeSeconds;

                bridge.ViewModel.ApplyStyleLive(StyleId.NativeDesign);
                Assert.Equal(StyleId.NativeDesign, appHost.StageHost.ActiveStyle);
                Assert.Equal(playheadBefore, appHost.SharedClock.Sample().EffectiveLyricTimeSeconds, precision: 5);

                // Tray pinned-style command (2000 + StyleId.Codestyle) updates both StudioViewModel and StageHost!
                appHost.TrayService.ExecuteMenuCommand(2000 + (int)StyleId.Codestyle);
                Assert.Equal(StyleId.Codestyle, bridge.ViewModel.AppliedStyle);
                Assert.Equal(StyleId.Codestyle, appHost.StageHost.ActiveStyle);
                Assert.Equal(playheadBefore, appHost.SharedClock.Sample().EffectiveLyricTimeSeconds, precision: 5);

                // Global LayerMode switch (LightOnly) propagates from StudioViewModel -> StageHost!
                bridge.ViewModel.LayerMode = StageLayerMode.LightOnly;
                Assert.Equal(StageLayerMode.LightOnly, appHost.StageHost.GlobalLayerMode);

                // 4. Closing StudioWindow while show is active hides Studio to tray while keeping live presentation running;
                //    Quit tears down everything cleanly!
                bridge.StudioWindow.Close();
                Assert.False(bridge.StudioWindow.IsVisible);
                Assert.True(appHost.Routing.IsShowActive);
                Assert.False(appHost.IsQuitCompleted);

                bridge.RequestFullApplicationShutdown();
                Assert.True(appHost.IsQuitCompleted);
            }
            catch (Exception ex)
            {
                capturedError = ex;
            }
        });

        staThread.SetApartmentState(ApartmentState.STA);
        staThread.Start();
        staThread.Join();

        if (capturedError is not null)
        {
            System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(capturedError).Throw();
        }
    }

    private static (DisplayMonitorInfo Main240, DisplayMonitorInfo Ext2, DisplayMonitorInfo Laptop) CreateThreeDisplays(
        string mainDev = @"\\.\DISPLAY1",
        string extDev = @"\\.\DISPLAY2",
        string lapDev = @"\\.\DISPLAY3") =>
        (
            DisplayMonitorInfo.Create(Main240Id, mainDev, "XV272U W2", false, true, new ScreenRectPx(0, 0, 2560, 1440), new ScreenRectPx(0, 0, 2560, 1392), 1.0, 240),
            DisplayMonitorInfo.Create(External2Id, extDev, "DELL S2725QC", false, false, new ScreenRectPx(2560, 0, 2560, 1440), new ScreenRectPx(2560, 0, 2560, 1392), 1.0, 60),
            DisplayMonitorInfo.Create(LaptopId, lapDev, "Built-in Display", true, false, new ScreenRectPx(-1920, 0, 1920, 1080), new ScreenRectPx(-1920, 0, 1920, 1008), 1.5, 60)
        );

    [DllImport("user32.dll")]
    private static extern IntPtr GetForegroundWindow();

    [DllImport("user32.dll")]
    private static extern IntPtr SendMessageW(IntPtr hWnd, uint Msg, IntPtr wParam, IntPtr lParam);

    private sealed class IsolatedProfileScope : IDisposable
    {
        public IsolatedProfileScope()
        {
            AppDataPath = Path.Combine(
                Path.GetTempPath(),
                "AfterlightIntegrationTests",
                $"{DateTime.UtcNow:yyyyMMddHHmmss}_{Guid.NewGuid():N}");
            Directory.CreateDirectory(AppDataPath);
        }

        public string AppDataPath { get; }

        public void Dispose()
        {
            try
            {
                if (Directory.Exists(AppDataPath))
                {
                    Directory.Delete(AppDataPath, recursive: true);
                }
            }
            catch
            {
            }
        }
    }

    private sealed class MutableTopologyProvider(params DisplayMonitorInfo[] initial) : IDisplayTopologyProvider
    {
        private IReadOnlyList<DisplayMonitorInfo> _displays = initial;

        public event EventHandler? TopologyChanged;

        public IReadOnlyList<DisplayMonitorInfo> GetActiveDisplays() => _displays;

        public void SetDisplays(params DisplayMonitorInfo[] displays)
        {
            _displays = displays;
            TopologyChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    private sealed class MutableMediaSessionProvider : IMediaSessionProvider
    {
        private IReadOnlyList<MediaSessionSnapshot> _sessions = [];

        public event EventHandler? SessionsUpdated;

        public void SetSessions(params MediaSessionSnapshot[] sessions)
        {
            _sessions = sessions;
            SessionsUpdated?.Invoke(this, EventArgs.Empty);
        }

        public Task<IReadOnlyList<MediaSessionSnapshot>> GetSessionsAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult(_sessions);

        public Task<bool> TryPlayAsync(string sessionAppId)
        {
            _sessions = _sessions.Select(s => s.SessionAppId == sessionAppId ? s with { PlaybackState = MediaPlaybackState.Playing } : s).ToArray();
            return Task.FromResult(true);
        }

        public Task<bool> TryPauseAsync(string sessionAppId)
        {
            _sessions = _sessions.Select(s => s.SessionAppId == sessionAppId ? s with { PlaybackState = MediaPlaybackState.Paused } : s).ToArray();
            return Task.FromResult(true);
        }

        public Task<bool> TryTogglePlayPauseAsync(string sessionAppId) => Task.FromResult(true);
        public Task<bool> TrySkipNextAsync(string sessionAppId) => Task.FromResult(true);
        public Task<bool> TrySkipPreviousAsync(string sessionAppId) => Task.FromResult(true);
        public Task<bool> TrySeekToAsync(string sessionAppId, double positionSeconds) => Task.FromResult(true);

        public void Dispose() { }
    }

    private sealed class ScenarioLyricProvider(TaskCompletionSource slowGate) : ILyricProvider
    {
        public string ProviderName => "ScenarioCatalog";

        public async Task<ProviderLookupResponse> LookupCandidatesAsync(TrackQuery query, CancellationToken cancellationToken)
        {
            if (query.Title == "SlowStaleA")
            {
                await slowGate.Task.ConfigureAwait(false);
                return new ProviderLookupResponse(
                    LyricLookupStatus.Resolved,
                    [new LyricCandidate("a", "SlowStaleA", "Afterlight", "Coast", 200, false, "[00:01.00]Stale A", null)]);
            }

            if (query.Title == "SkipB")
            {
                await Task.Delay(3000, cancellationToken).ConfigureAwait(false);
            }

            if (query.Title == "InstrumentalDrift")
            {
                return new ProviderLookupResponse(
                    LyricLookupStatus.Resolved,
                    [new LyricCandidate("inst", "InstrumentalDrift", "Afterlight", "Coast", 200, IsInstrumental: true, null, null)]);
            }

            if (query.Title == "PlainPoem")
            {
                return new ProviderLookupResponse(
                    LyricLookupStatus.Resolved,
                    [new LyricCandidate("plain", "PlainPoem", "Afterlight", "Coast", 200, false, null, "Untimed verse one\nUntimed verse two")]);
            }

            return new ProviderLookupResponse(
                LyricLookupStatus.Resolved,
                [new LyricCandidate("harbor", query.Title, query.Artist, query.Album, 200, false, "[00:10.00]Harbor line one\n[00:50.00]Harbor mid-song line", null)]);
        }
    }

    [Fact]
    public void Stage1C_FullscreenEnterAndExit_WithActiveRenderLoop_CompletesWithin250Ms()
    {
        using var scope = new IsolatedProfileScope();
        var store = new UserSettingsStore(scope.AppDataPath);
        var clock = new MediaClock();

        var laptop = DisplayMonitorInfo.Create(
            stableId: LaptopId,
            deviceName: @"\\.\DISPLAY1",
            friendlyName: "Built-in Display",
            isBuiltIn: true,
            isPrimary: true,
            boundsPx: new ScreenRectPx(0, 0, 1920, 1080),
            workAreaPx: new ScreenRectPx(0, 0, 1920, 1040),
            dpiScale: 1.0,
            refreshRateHz: 60);

        var topology = new MutableTopologyProvider(laptop);
        using var resolver = new LyricResolver(store, []);
        using var routing = new DisplayRoutingController(topology, store, clock, startShowActive: true);
        using var sessionProvider = new MutableMediaSessionProvider();
        using var mediaService = new WindowsMediaSessionService(sessionProvider, store, clock, resolver);

        using var stageHost = new MultiMonitorStageHost(
            routing,
            mediaService,
            surfaceFactory: (ao, _, _) => new TrackingStageSurface(
                ao.StableId, ao.SurfaceMode, ao.Monitor.BoundsPx, ao.Monitor.DpiScale, simulatedRenderDelayMs: 35));

        stageHost.ConfirmImmersiveOnPrimaryDisplay = _ => true;
        Assert.True(stageHost.IsRenderLoopRunning);

        // Give the background render loop time to enter RenderFrame() with simulated GPU/Present latency.
        Thread.Sleep(50);

        var sw = System.Diagnostics.Stopwatch.StartNew();
        bool entered = stageHost.TryEnterImmersiveFullscreen(LaptopId, true);
        sw.Stop();

        Assert.True(entered);
        Assert.True(sw.ElapsedMilliseconds < 250, $"Fullscreen transition took {sw.ElapsedMilliseconds}ms (>= 250ms watchdog).");
        Assert.Equal(PresentationSurfaceMode.ImmersiveFullscreen, Assert.Single(stageHost.GetActiveSurfacesSnapshot()).SurfaceMode);

        sw.Restart();
        stageHost.ExitImmersiveFullscreen();
        sw.Stop();

        Assert.True(sw.ElapsedMilliseconds < 250, $"Fullscreen exit took {sw.ElapsedMilliseconds}ms (>= 250ms watchdog).");
        Assert.Equal(PresentationSurfaceMode.ClickThroughOverlay, Assert.Single(stageHost.GetActiveSurfacesSnapshot()).SurfaceMode);
    }

    [Theory]
    [InlineData(1.0)]
    [InlineData(1.25)]
    [InlineData(1.5)]
    [InlineData(2.0)]
    public void Stage1C_MixedDpiAndSurfaceMode_RenderSanity(double dpiScale)
    {
        using var gpu = new GpuRenderDevice();
        using var compositor = new StageCompositor(gpu);
        var doc = DemoFixture.CreateDemoDocument();
        var renderer = new Afterlight.Rendering.Scenes.Constellation.ConstellationSceneRenderer();

        int wPx = (int)Math.Round(1280 * dpiScale);
        int hPx = (int)Math.Round(720 * dpiScale);
        using var target = new Afterlight.Rendering.Capture.OffscreenRenderTarget(gpu, wPx, hPx, (float)dpiScale);

        var state = new SceneFrameState(
            Document: doc,
            TimeSeconds: 5.9,
            IsPaused: false,
            WidthDip: target.WidthDip,
            HeightDip: target.HeightDip,
            DpiScale: (float)dpiScale,
            TextSizeScale: 1.0f,
            FontFamilyName: "Segoe UI Variable",
            Palette: PalettePreset.MidnightEmber,
            ReducedMotion: false,
            DeterministicSeed: DemoFixture.DefaultDeterministicSeed,
            AudioEnvelope: 0.4f,
            AudioTransient: 0.2f);

        compositor.RenderFrame(target.TargetBitmap, renderer, in state, StageLayerMode.Together, StageBackgroundMode.OpaqueStage, new PerimeterLightOptions());
        compositor.RenderFrame(target.TargetBitmap, renderer, in state, StageLayerMode.Together, StageBackgroundMode.TransparentOverlay, new PerimeterLightOptions());

        Assert.Equal(wPx, target.WidthPx);
        Assert.Equal(hPx, target.HeightPx);
    }

    private sealed class TrackingStageSurface(
        string stableId,
        PresentationSurfaceMode mode,
        ScreenRectPx bounds,
        double dpiScale,
        int simulatedRenderDelayMs = 0) : IStageOutputSurface
    {
        public string StableId { get; } = stableId;
        public IntPtr Handle => new(0x1234);
        public PresentationSurfaceMode SurfaceMode { get; } = mode;
        public ScreenRectPx BoundsPx { get; private set; } = bounds;
        public double DpiScale { get; private set; } = dpiScale;
        public uint ExtendedWindowStyles => SurfaceMode == PresentationSurfaceMode.ClickThroughOverlay
            ? WS_EX_LAYERED | WS_EX_TRANSPARENT | WS_EX_NOACTIVATE
            : 0u;
        public bool IsVisible { get; private set; }
        public bool IsHudVisible => false;
        public bool IsDisposed { get; private set; }
        public StageLayerMode LastLayerMode { get; private set; }
        public double LastFrameTimeSeconds { get; private set; }

        public event EventHandler<ImmersiveStripAction>? ImmersiveActionRequested
        {
            add { }
            remove { }
        }

        public void UpdatePlacement(ScreenRectPx boundsPx, double scale)
        {
            BoundsPx = boundsPx;
            DpiScale = scale;
        }

        public void Show() => IsVisible = true;
        public void Hide() => IsVisible = false;

        public void RenderFrame(
            ISceneRenderer? sceneRenderer,
            in SceneFrameState state,
            StageLayerMode layerMode,
            in PerimeterLightOptions lightOptions)
        {
            if (simulatedRenderDelayMs > 0)
            {
                Thread.Sleep(simulatedRenderDelayMs);
            }
            LastLayerMode = layerMode;
            LastFrameTimeSeconds = state.TimeSeconds;
        }

        public void Dispose() => IsDisposed = true;
    }
}
