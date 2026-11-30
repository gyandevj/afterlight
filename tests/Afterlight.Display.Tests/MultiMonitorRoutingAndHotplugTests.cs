using System.Diagnostics;
using Afterlight.Core;
using Xunit;

namespace Afterlight.Display.Tests;

public sealed class MultiMonitorRoutingAndHotplugTests
{
    private const string Main240StableId = "path:DISPLAY#DEL4240#5&AAA111&0&UID100|edid:10AC-4240";
    private const string External2StableId = "path:DISPLAY#DELA1C2#5&BBB222&0&UID200|edid:10AC-A1C2";
    private const string LaptopStableId = "path:DISPLAY#BOE0900#4&CCC333&0&UID300|edid:09E5-0900";

    private static (DisplayMonitorInfo Main240, DisplayMonitorInfo External2, DisplayMonitorInfo Laptop) CreateDeskMonitors(
        string mainDevice = @"\\.\DISPLAY1",
        string ext2Device = @"\\.\DISPLAY2",
        string laptopDevice = @"\\.\DISPLAY3")
    {
        var main240 = DisplayMonitorInfo.Create(
            stableId: Main240StableId,
            deviceName: mainDevice,
            friendlyName: "AW2723DF",
            isBuiltIn: false,
            isPrimary: true,
            boundsPx: new ScreenRectPx(0, 0, 2560, 1440),
            workAreaPx: new ScreenRectPx(0, 0, 2560, 1392),
            dpiScale: 1.0,
            refreshRateHz: 240);

        var external2 = DisplayMonitorInfo.Create(
            stableId: External2StableId,
            deviceName: ext2Device,
            friendlyName: "DELL S2725QC",
            isBuiltIn: false,
            isPrimary: false,
            boundsPx: new ScreenRectPx(2560, 0, 3840, 2160),
            workAreaPx: new ScreenRectPx(2560, 0, 3840, 2088),
            dpiScale: 1.5,
            refreshRateHz: 60);

        var laptop = DisplayMonitorInfo.Create(
            stableId: LaptopStableId,
            deviceName: laptopDevice,
            friendlyName: "Built-in Display",
            isBuiltIn: true,
            isPrimary: false,
            boundsPx: new ScreenRectPx(-1920, 360, 1920, 1080),
            workAreaPx: new ScreenRectPx(-1920, 360, 1920, 1008),
            dpiScale: 1.5,
            refreshRateHz: 60);

        return (main240, external2, laptop);
    }

    private static DisplayMonitorInfo CreateUndockedLaptopMonitor(string deviceName = @"\\.\DISPLAY1") =>
        DisplayMonitorInfo.Create(
            stableId: LaptopStableId,
            deviceName: deviceName,
            friendlyName: "Built-in Display",
            isBuiltIn: true,
            isPrimary: true,
            boundsPx: new ScreenRectPx(0, 0, 1920, 1080),
            workAreaPx: new ScreenRectPx(0, 0, 1920, 1008),
            dpiScale: 1.5,
            refreshRateHz: 60);

    [Fact]
    public void ThreeMonitorSetup_DeduplicatesMonitors_FiresIdentify_AndPersistsIndependentTogglesAcrossSwappedDeviceNames()
    {
        using var tempScope = new TempUserAppDataScope();
        UserSettingsStore store = tempScope.CreateStore();

        var (main240, external2, laptop) = CreateDeskMonitors();

        // Include a duplicate entry from provider to verify controller strictly deduplicates by StableId.
        var provider = new FakeDisplayTopologyProvider(main240, external2, laptop, external2);

        using (var controller = new DisplayRoutingController(provider, store))
        {
            // Clean multi-monitor first launch prompts user to confirm/choose screen once.
            Assert.True(controller.ShouldPromptForScreenSelection);
            Assert.Equal(3, controller.DisplayItems.Count);
            Assert.Equal(3, controller.DisplayItems.Select(static d => d.StableId).Distinct(StringComparer.OrdinalIgnoreCase).Count());

            // Verify IdentifyDisplay event raises exact monitor & display number.
            IdentifyDisplayRequestedEventArgs? capturedIdentify = null;
            controller.IdentifyDisplayRequested += (_, args) => capturedIdentify = args;

            Assert.True(controller.RequestIdentifyDisplay(External2StableId, TimeSpan.FromSeconds(1.5)));
            Assert.NotNull(capturedIdentify);
            Assert.Equal(External2StableId, capturedIdentify!.StableId);
            Assert.Equal("DELL S2725QC", capturedIdentify.FriendlyName);
            Assert.Equal(TimeSpan.FromSeconds(1.5), capturedIdentify.Duration);

            // Configure "My desk": 240 Hz main = false/false, External #2 = true/true, Laptop = false/true.
            controller.SetDisplayRouting(Main240StableId, lyricsEnabled: false, edgeLightEnabled: false);
            controller.SetDisplayRouting(External2StableId, lyricsEnabled: true, edgeLightEnabled: true);
            controller.SetDisplayRouting(LaptopStableId, lyricsEnabled: false, edgeLightEnabled: true);

            Assert.False(controller.ShouldPromptForScreenSelection);

            controller.ShowPresentation();
            Assert.Equal(2, controller.ActiveOutputs.Count);
            Assert.DoesNotContain(controller.ActiveOutputs, static o => o.StableId == Main240StableId);

            ActiveDisplayOutput extOut = Assert.Single(controller.ActiveOutputs, static o => o.StableId == External2StableId);
            Assert.True(extOut.RenderLyrics);
            Assert.True(extOut.RenderEdgeLight);
            Assert.Equal(240, controller.DisplayItems.Single(static d => d.StableId == Main240StableId).RefreshRateHz);

            ActiveDisplayOutput lapOut = Assert.Single(controller.ActiveOutputs, static o => o.StableId == LaptopStableId);
            Assert.False(lapOut.RenderLyrics);
            Assert.True(lapOut.RenderEdgeLight);
        }

        // Relaunch app with swapped Windows \\.\DISPLAY numbers!
        var (reMain, reExt2, reLaptop) = CreateDeskMonitors(
            mainDevice: @"\\.\DISPLAY3",
            ext2Device: @"\\.\DISPLAY1",
            laptopDevice: @"\\.\DISPLAY2");

        var relaunchedProvider = new FakeDisplayTopologyProvider(reExt2, reLaptop, reMain);
        using var relaunched = new DisplayRoutingController(relaunchedProvider, store, startShowActive: true);

        Assert.False(relaunched.ShouldPromptForScreenSelection);
        Assert.Equal(2, relaunched.ActiveOutputs.Count);

        Assert.DoesNotContain(relaunched.ActiveOutputs, static o => o.StableId == Main240StableId);

        ActiveDisplayOutput restoredExt = Assert.Single(relaunched.ActiveOutputs, static o => o.StableId == External2StableId);
        Assert.Equal(@"\\.\DISPLAY1", restoredExt.DeviceName);
        Assert.True(restoredExt.RenderLyrics);
        Assert.True(restoredExt.RenderEdgeLight);
        Assert.False(restoredExt.IsTemporaryFallback);

        ActiveDisplayOutput restoredLap = Assert.Single(relaunched.ActiveOutputs, static o => o.StableId == LaptopStableId);
        Assert.Equal(@"\\.\DISPLAY2", restoredLap.DeviceName);
        Assert.False(restoredLap.RenderLyrics);
        Assert.True(restoredLap.RenderEdgeLight);
        Assert.False(restoredLap.IsTemporaryFallback);
    }

    [Fact]
    public void Live3To1To3TransitionDuringPlayback_RescuesStudio_DowngradesImmersiveToClickThroughFallback_KeepsClockSynced_AndRestoresCleanly()
    {
        using var tempScope = new TempUserAppDataScope();
        UserSettingsStore store = tempScope.CreateStore();

        long fakeTicks = 1_000_000L;
        long tickFreq = 10_000_000L; // 100ns ticks
        DateTimeOffset fakeUtc = new(2026, 11, 27, 4, 0, 0, TimeSpan.Zero);
        var sharedClock = new MediaClock(() => fakeTicks, tickFreq, () => fakeUtc);

        // Simulate Spotify already mid-song at 42.50s.
        Assert.True(sharedClock.TryApplyTimelineSample(
            trackId: "spotify:track:nightdrive",
            reportedPositionSeconds: 42.50,
            lastUpdatedUtc: fakeUtc,
            durationSeconds: 210.0,
            isPlaying: true,
            playbackRate: 1.0));

        LyricDocument doc = DemoFixture.CreateDemoDocument();
        var (main240, external2, laptop) = CreateDeskMonitors();
        var provider = new FakeDisplayTopologyProvider(main240, external2, laptop);

        using var controller = new DisplayRoutingController(provider, store, sharedClock, startShowActive: true);

        // Configure 3-monitor routing: 240Hz main clear, External #2 Lyrics+Light, Laptop Light-only.
        controller.SetDisplayRouting(Main240StableId, lyricsEnabled: false, edgeLightEnabled: false);
        controller.SetDisplayRouting(External2StableId, lyricsEnabled: true, edgeLightEnabled: true);
        controller.SetDisplayRouting(LaptopStableId, lyricsEnabled: false, edgeLightEnabled: true);

        // User moves Studio onto External #2 (X = 2800 DIPs) and explicitly enters ImmersiveFullscreen on External #2.
        StudioPlacementResult dockedStudio = controller.UpdateStudioWindowBounds(new ScreenRectDip(2800, 120, 1060, 680));
        Assert.Equal(External2StableId, dockedStudio.TargetMonitorStableId);
        Assert.False(dockedStudio.WasRescuedFromOffscreen);

        Assert.True(controller.SetSurfaceMode(External2StableId, PresentationSurfaceMode.ImmersiveFullscreen));
        Assert.Equal(
            PresentationSurfaceMode.ImmersiveFullscreen,
            controller.ActiveOutputs.Single(static o => o.StableId == External2StableId).SurfaceMode);

        // Verify synchronized clock across both active outputs before undock.
        fakeTicks += 2 * tickFreq; // +2.0s -> 44.50s
        IReadOnlyList<SynchronizedDisplayFrame> framesBeforeUndock = controller.SampleSynchronizedFrames(doc);
        Assert.Equal(2, framesBeforeUndock.Count);
        Assert.All(framesBeforeUndock, f => Assert.Equal(44.50, f.SceneFrame.TimeSeconds, precision: 3));

        // === LIVE UNDOCK (3 -> 1) WHILE SONG CONTINUES PLAYING ===
        fakeTicks += 3 * tickFreq; // +3.0s -> 47.50s
        DisplayMonitorInfo undockedLaptop = CreateUndockedLaptopMonitor(deviceName: @"\\.\DISPLAY1");
        provider.SetTopology(undockedLaptop);

        // 1. Studio window was at X=2800 on unplugged External #2 -> MUST be rescued onto Laptop's 1280x672 work area!
        StudioPlacementResult rescuedStudio = controller.CurrentStudioPlacement;
        Assert.True(rescuedStudio.WasRescuedFromOffscreen);
        Assert.Equal(LaptopStableId, rescuedStudio.TargetMonitorStableId);
        Assert.True(rescuedStudio.BoundsDip.X >= undockedLaptop.WorkAreaDip.X);
        Assert.True(rescuedStudio.BoundsDip.Y >= undockedLaptop.WorkAreaDip.Y);
        Assert.True(rescuedStudio.BoundsDip.Right <= undockedLaptop.WorkAreaDip.Right);
        Assert.True(rescuedStudio.BoundsDip.Bottom <= undockedLaptop.WorkAreaDip.Bottom);

        // 2. Exactly ONE active output on Laptop (zero duplicates), running BOTH Lyrics (fallback) + EdgeLight,
        //    and strictly forced to ClickThroughOverlay (NEVER ImmersiveFullscreen on fallback!).
        ActiveDisplayOutput fallbackOutput = Assert.Single(controller.ActiveOutputs);
        Assert.Equal(LaptopStableId, fallbackOutput.StableId);
        Assert.True(fallbackOutput.RenderLyrics);
        Assert.True(fallbackOutput.RenderEdgeLight);
        Assert.True(fallbackOutput.IsTemporaryFallback);
        Assert.True(fallbackOutput.IsLyricsFallback);
        Assert.False(fallbackOutput.IsEdgeLightFallback); // Laptop natively had EdgeLight enabled
        Assert.Equal(PresentationSurfaceMode.ClickThroughOverlay, fallbackOutput.SurfaceMode);
        Assert.True(fallbackOutput.IsClickThrough);
        Assert.False(fallbackOutput.TakesFocus);

        // 3. Shared clock never stuttered or reset across undock!
        SynchronizedDisplayFrame undockedFrame = Assert.Single(controller.SampleSynchronizedFrames(doc));
        Assert.Equal(47.50, undockedFrame.SceneFrame.TimeSeconds, precision: 3);

        // === LIVE REDOCK (1 -> 3) WITH SWAPPED \\.\DISPLAY NUMBERS WHILE SONG CONTINUES PLAYING ===
        fakeTicks += 4 * tickFreq; // +4.0s -> 51.50s
        var (swappedMain, swappedExt2, swappedLaptop) = CreateDeskMonitors(
            mainDevice: @"\\.\DISPLAY3",
            ext2Device: @"\\.\DISPLAY1",
            laptopDevice: @"\\.\DISPLAY2");

        provider.SetTopology(swappedLaptop, swappedExt2, swappedMain);

        // 1. Temporary fallback overlay on Laptop is removed; Laptop returns to saved Light-only (RenderLyrics == false)!
        Assert.Equal(2, controller.ActiveOutputs.Count);
        Assert.Equal(2, controller.ActiveOutputs.Select(static o => o.StableId).Distinct(StringComparer.OrdinalIgnoreCase).Count());
        Assert.Equal(2, controller.ActiveOutputs.Select(static o => o.DeviceName).Distinct(StringComparer.OrdinalIgnoreCase).Count());

        Assert.DoesNotContain(controller.ActiveOutputs, static o => o.StableId == Main240StableId);

        ActiveDisplayOutput redockedExt2 = Assert.Single(controller.ActiveOutputs, static o => o.StableId == External2StableId);
        Assert.Equal(@"\\.\DISPLAY1", redockedExt2.DeviceName);
        Assert.True(redockedExt2.RenderLyrics);
        Assert.True(redockedExt2.RenderEdgeLight);
        Assert.False(redockedExt2.IsTemporaryFallback);
        Assert.Equal(PresentationSurfaceMode.ClickThroughOverlay, redockedExt2.SurfaceMode);

        ActiveDisplayOutput redockedLaptop = Assert.Single(controller.ActiveOutputs, static o => o.StableId == LaptopStableId);
        Assert.Equal(@"\\.\DISPLAY2", redockedLaptop.DeviceName);
        Assert.False(redockedLaptop.RenderLyrics);
        Assert.True(redockedLaptop.RenderEdgeLight);
        Assert.False(redockedLaptop.IsTemporaryFallback);
        Assert.Equal(PresentationSurfaceMode.ClickThroughOverlay, redockedLaptop.SurfaceMode);

        // 2. Both restored outputs share the exact monotonic playhead (51.50s), and Laptop's frame disables lyric palette light override cleanly.
        IReadOnlyList<SynchronizedDisplayFrame> redockedFrames = controller.SampleSynchronizedFrames(doc);
        Assert.Equal(2, redockedFrames.Count);
        Assert.All(redockedFrames, f => Assert.Equal(51.50, f.SceneFrame.TimeSeconds, precision: 3));
    }

    [Fact]
    public void Live3To1To3Transition_WhenLaptopWasSavedCompletelyClear_RemovesLaptopOverlayCompletelyOnReconnect()
    {
        using var tempScope = new TempUserAppDataScope();
        UserSettingsStore store = tempScope.CreateStore();

        var (main240, external2, laptop) = CreateDeskMonitors();
        var provider = new FakeDisplayTopologyProvider(main240, external2, laptop);
        using var controller = new DisplayRoutingController(provider, store, startShowActive: true);

        controller.SetDisplayRouting(Main240StableId, lyricsEnabled: false, edgeLightEnabled: false);
        controller.SetDisplayRouting(External2StableId, lyricsEnabled: true, edgeLightEnabled: true);
        controller.SetDisplayRouting(LaptopStableId, lyricsEnabled: false, edgeLightEnabled: false);

        Assert.Single(controller.ActiveOutputs, static o => o.StableId == External2StableId);

        // Undock 3 -> 1: Laptop temporarily hosts BOTH Lyrics + EdgeLight as ClickThroughOverlay.
        provider.SetTopology(CreateUndockedLaptopMonitor());
        ActiveDisplayOutput fallback = Assert.Single(controller.ActiveOutputs);
        Assert.Equal(LaptopStableId, fallback.StableId);
        Assert.True(fallback.RenderLyrics);
        Assert.True(fallback.RenderEdgeLight);
        Assert.True(fallback.IsTemporaryFallback);
        Assert.Equal(PresentationSurfaceMode.ClickThroughOverlay, fallback.SurfaceMode);

        // Redock 1 -> 3: Laptop returns to completely clear (0 overlays on Laptop, 1 overlay on External #2).
        provider.SetTopology(main240, external2, laptop);
        ActiveDisplayOutput restored = Assert.Single(controller.ActiveOutputs);
        Assert.Equal(External2StableId, restored.StableId);
        Assert.False(restored.IsTemporaryFallback);
    }

    [Fact]
    public void DeliberatelyHiddenShow_StaysHiddenWithZeroOverlays_AcrossUndockAndRedock()
    {
        using var tempScope = new TempUserAppDataScope();
        UserSettingsStore store = tempScope.CreateStore();

        var (main240, external2, laptop) = CreateDeskMonitors();
        var provider = new FakeDisplayTopologyProvider(main240, external2, laptop);
        using var controller = new DisplayRoutingController(provider, store, startShowActive: true);

        controller.SetDisplayRouting(Main240StableId, lyricsEnabled: false, edgeLightEnabled: false);
        controller.SetDisplayRouting(External2StableId, lyricsEnabled: true, edgeLightEnabled: true);
        controller.SetDisplayRouting(LaptopStableId, lyricsEnabled: false, edgeLightEnabled: true);

        // User deliberately hides presentation before unplugging.
        controller.HidePresentation();
        Assert.False(controller.IsShowActive);
        Assert.Empty(controller.ActiveOutputs);

        // Undock 3 -> 1: MUST remain hidden with zero overlays!
        provider.SetTopology(CreateUndockedLaptopMonitor());
        Assert.False(controller.IsShowActive);
        Assert.Empty(controller.ActiveOutputs);

        // Redock 1 -> 3: MUST still remain hidden with zero overlays until user clicks Show!
        provider.SetTopology(main240, external2, laptop);
        Assert.False(controller.IsShowActive);
        Assert.Empty(controller.ActiveOutputs);

        // Clicking Show again restores saved 3-display outputs immediately.
        controller.ShowPresentation();
        Assert.Equal(2, controller.ActiveOutputs.Count);
    }
}
