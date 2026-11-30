using Xunit;

namespace Afterlight.Display.Tests;

public sealed class StudioWindowPlacementTests
{
    [Fact]
    public void InitialPlacement_1366x768At100Percent_FitsCleanlyInsideWorkArea()
    {
        var laptop1366 = DisplayMonitorInfo.Create(
            stableId: "path:DISPLAY#AUO21EC#UID1",
            deviceName: @"\\.\DISPLAY1",
            friendlyName: "Built-in Display",
            isBuiltIn: true,
            isPrimary: true,
            boundsPx: new ScreenRectPx(0, 0, 1366, 768),
            workAreaPx: new ScreenRectPx(0, 0, 1366, 720), // 48px taskbar
            dpiScale: 1.0,
            refreshRateHz: 60);

        StudioPlacementResult placement = StudioWindowPlacementPolicy.ComputeInitialPlacement([laptop1366]);

        Assert.Equal(1060.0, placement.BoundsDip.Width);
        Assert.Equal(680.0, placement.BoundsDip.Height);
        Assert.True(placement.BoundsDip.Width >= StudioWindowPlacementPolicy.SafeMinWidthDip);
        Assert.True(placement.BoundsDip.Height >= StudioWindowPlacementPolicy.SafeMinHeightDip);
        Assert.True(placement.BoundsDip.X >= laptop1366.WorkAreaDip.X);
        Assert.True(placement.BoundsDip.Y >= laptop1366.WorkAreaDip.Y);
        Assert.True(placement.BoundsDip.Right <= laptop1366.WorkAreaDip.Right);
        Assert.True(placement.BoundsDip.Bottom <= laptop1366.WorkAreaDip.Bottom);
        Assert.False(placement.WasRescuedFromOffscreen);
    }

    [Fact]
    public void InitialPlacement_1920x1080At150PercentScaling_ClampsCleanlyInside1280x672WorkArea()
    {
        // 1920x1080 @ 150% = 1280x720 DIPs total; 72px physical taskbar = 48 DIPs -> 1280x672 DIP work area.
        var laptop1080Scaled150 = DisplayMonitorInfo.Create(
            stableId: "path:DISPLAY#BOE0A12#UID1",
            deviceName: @"\\.\DISPLAY1",
            friendlyName: "Built-in Display",
            isBuiltIn: true,
            isPrimary: true,
            boundsPx: new ScreenRectPx(0, 0, 1920, 1080),
            workAreaPx: new ScreenRectPx(0, 0, 1920, 1008),
            dpiScale: 1.5,
            refreshRateHz: 60);

        Assert.Equal(1280.0, laptop1080Scaled150.WorkAreaDip.Width);
        Assert.Equal(672.0, laptop1080Scaled150.WorkAreaDip.Height);

        StudioPlacementResult placement = StudioWindowPlacementPolicy.ComputeInitialPlacement([laptop1080Scaled150]);

        Assert.Equal(1060.0, placement.BoundsDip.Width);
        Assert.Equal(644.0, placement.BoundsDip.Height); // min(680, 672 - 28) = 644 >= 560 safe min
        Assert.True(placement.WasClamped);
        Assert.True(placement.BoundsDip.Width >= StudioWindowPlacementPolicy.SafeMinWidthDip);
        Assert.True(placement.BoundsDip.Height >= StudioWindowPlacementPolicy.SafeMinHeightDip);
        Assert.True(placement.BoundsDip.X >= laptop1080Scaled150.WorkAreaDip.X);
        Assert.True(placement.BoundsDip.Y >= laptop1080Scaled150.WorkAreaDip.Y);
        Assert.True(placement.BoundsDip.Right <= laptop1080Scaled150.WorkAreaDip.Right);
        Assert.True(placement.BoundsDip.Bottom <= laptop1080Scaled150.WorkAreaDip.Bottom);
    }

    [Fact]
    public void OffscreenStudio_NegativeCoordinatesAndUnreachableTitlebar_RescuesOntoRemainingLaptopWorkArea()
    {
        var leftExternal = DisplayMonitorInfo.Create(
            stableId: "path:DISPLAY#DELA1C2#LEFT",
            deviceName: @"\\.\DISPLAY2",
            friendlyName: "DELL S2725QC",
            isBuiltIn: false,
            isPrimary: false,
            boundsPx: new ScreenRectPx(-2560, 0, 2560, 1440),
            workAreaPx: new ScreenRectPx(-2560, 0, 2560, 1392),
            dpiScale: 1.0,
            refreshRateHz: 60);

        var laptop = DisplayMonitorInfo.Create(
            stableId: "path:DISPLAY#BOE0A12#LAPTOP",
            deviceName: @"\\.\DISPLAY1",
            friendlyName: "Built-in Display",
            isBuiltIn: true,
            isPrimary: true,
            boundsPx: new ScreenRectPx(0, 0, 1920, 1080),
            workAreaPx: new ScreenRectPx(0, 0, 1920, 1008),
            dpiScale: 1.5,
            refreshRateHz: 60);

        // Studio sits legitimately on the negative-coordinate external monitor while docked.
        var studioOnLeftExternal = new ScreenRectDip(-2100, 160, 1180, 740);
        StudioPlacementResult dockedCheck = StudioWindowPlacementPolicy.EnsureVisibleOnActiveTopology(
            studioOnLeftExternal,
            [laptop, leftExternal]);

        Assert.False(dockedCheck.WasRescuedFromOffscreen);
        Assert.Equal(leftExternal.StableId, dockedCheck.TargetMonitorStableId);

        // Unplug leftExternal -> Studio is now completely offscreen at X=-2100 and oversized (1180x740 vs 1280x672).
        StudioPlacementResult rescued = StudioWindowPlacementPolicy.EnsureVisibleOnActiveTopology(
            studioOnLeftExternal,
            [laptop]);

        Assert.True(rescued.WasRescuedFromOffscreen);
        Assert.Equal(laptop.StableId, rescued.TargetMonitorStableId);
        Assert.True(rescued.BoundsDip.X >= laptop.WorkAreaDip.X);
        Assert.True(rescued.BoundsDip.Y >= laptop.WorkAreaDip.Y);
        Assert.True(rescued.BoundsDip.Right <= laptop.WorkAreaDip.Right);
        Assert.True(rescued.BoundsDip.Bottom <= laptop.WorkAreaDip.Bottom);

        // Also verify unreachable titlebar (Y = -45 above top of screen while center is still inside work area) gets rescued.
        var unreachableTitleBarRect = new ScreenRectDip(100, -45, 960, 620);
        StudioPlacementResult titleRescued = StudioWindowPlacementPolicy.EnsureVisibleOnActiveTopology(
            unreachableTitleBarRect,
            [laptop]);

        Assert.True(titleRescued.WasRescuedFromOffscreen);
        Assert.True(titleRescued.BoundsDip.Y >= laptop.WorkAreaDip.Y);
    }
}
