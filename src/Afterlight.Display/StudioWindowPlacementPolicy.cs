namespace Afterlight.Display;

/// <summary>
/// Persisted Studio window logical placement in DIPs.
/// </summary>
public sealed record SavedStudioPlacement(
    double LeftDip,
    double TopDip,
    double WidthDip,
    double HeightDip,
    bool IsMaximized = false,
    string? LastMonitorStableId = null);

/// <summary>
/// Computed, work-area-clamped Studio window placement ready to apply to the native WPF/Win32 Studio window.
/// </summary>
public sealed record StudioPlacementResult(
    ScreenRectDip BoundsDip,
    string TargetMonitorStableId,
    string TargetMonitorDeviceName,
    double TargetDpiScale,
    bool IsMaximized,
    bool WasClamped,
    bool WasRescuedFromOffscreen,
    bool UseCompactControlsOverflow);

/// <summary>
/// Sizes, centers, clamps, and rescues the Afterlight Studio window across mixed-DPI displays,
/// tight laptop panels (1366x768 @ 100% and 1920x1080 @ 150% = 1280x720 DIPs), negative virtual
/// coordinates, and live dock/undock transitions.
/// </summary>
public static class StudioWindowPlacementPolicy
{
    public const double PreferredWidthDip = 1060.0;
    public const double PreferredHeightDip = 680.0;
    public const double SafeMinWidthDip = 860.0;
    public const double SafeMinHeightDip = 560.0;
    public const double HorizontalWorkAreaMarginDip = 32.0;
    public const double VerticalWorkAreaMarginDip = 28.0;
    public const double TitleBarHeightDip = 36.0;
    public const double MinVisibleTitleBarWidthDip = 120.0;
    public const double CompactControlsWidthThresholdDip = 960.0;

    public static StudioPlacementResult ComputeInitialPlacement(
        IReadOnlyList<DisplayMonitorInfo> activeDisplays,
        SavedStudioPlacement? savedPlacement = null)
    {
        DisplayMonitorInfo fallbackMonitor = SelectPrimaryOrBuiltInDisplay(activeDisplays);

        if (savedPlacement is not null &&
            savedPlacement.WidthDip > 0.0 &&
            savedPlacement.HeightDip > 0.0 &&
            double.IsFinite(savedPlacement.LeftDip) &&
            double.IsFinite(savedPlacement.TopDip))
        {
            var savedRect = new ScreenRectDip(
                savedPlacement.LeftDip,
                savedPlacement.TopDip,
                savedPlacement.WidthDip,
                savedPlacement.HeightDip);

            StudioPlacementResult restored = EnsureVisibleOnActiveTopology(
                savedRect,
                activeDisplays,
                savedPlacement.IsMaximized);

            return restored;
        }

        ScreenRectDip workArea = fallbackMonitor.WorkAreaDip;
        (double width, double height, bool sizeClamped) = ComputeInitialSizeForWorkArea(workArea);

        double left = Math.Round(workArea.X + ((workArea.Width - width) * 0.5), 2);
        double top = Math.Round(workArea.Y + ((workArea.Height - height) * 0.5), 2);
        var bounds = new ScreenRectDip(left, top, width, height);

        return new StudioPlacementResult(
            BoundsDip: bounds,
            TargetMonitorStableId: fallbackMonitor.StableId,
            TargetMonitorDeviceName: fallbackMonitor.DeviceName,
            TargetDpiScale: fallbackMonitor.DpiScale,
            IsMaximized: false,
            WasClamped: sizeClamped,
            WasRescuedFromOffscreen: false,
            UseCompactControlsOverflow: width < CompactControlsWidthThresholdDip);
    }

    /// <summary>
    /// Validates the current Studio window bounds against active display work areas.
    /// If the window's center or titlebar grab strip lies outside active work areas (for example,
    /// after unplugging an external monitor), immediately rescues and clamps it onto the remaining
    /// primary/laptop display's work area.
    /// </summary>
    public static StudioPlacementResult EnsureVisibleOnActiveTopology(
        ScreenRectDip currentBounds,
        IReadOnlyList<DisplayMonitorInfo> activeDisplays,
        bool isMaximized = false)
    {
        if (activeDisplays is null || activeDisplays.Count == 0)
        {
            var syntheticMonitor = CreateSyntheticFallbackMonitor();
            return ComputeInitialPlacement([syntheticMonitor]);
        }

        if (currentBounds.IsEmpty || !double.IsFinite(currentBounds.X) || !double.IsFinite(currentBounds.Y))
        {
            StudioPlacementResult fresh = ComputeInitialPlacement(activeDisplays);
            return fresh with { WasRescuedFromOffscreen = true, WasClamped = true };
        }

        DisplayMonitorInfo? reachableHost = FindReachableHostMonitor(currentBounds, activeDisplays);
        if (reachableHost is null)
        {
            DisplayMonitorInfo rescueTarget = SelectPrimaryOrBuiltInDisplay(activeDisplays);
            ScreenRectDip workArea = rescueTarget.WorkAreaDip;

            double minW = Math.Min(SafeMinWidthDip, workArea.Width);
            double minH = Math.Min(SafeMinHeightDip, workArea.Height);
            double maxW = Math.Max(minW, workArea.Width - HorizontalWorkAreaMarginDip);
            double maxH = Math.Max(minH, workArea.Height - VerticalWorkAreaMarginDip);

            double rescuedW = Math.Round(Math.Clamp(currentBounds.Width, minW, maxW), 2);
            double rescuedH = Math.Round(Math.Clamp(currentBounds.Height, minH, maxH), 2);
            double rescuedX = Math.Round(workArea.X + ((workArea.Width - rescuedW) * 0.5), 2);
            double rescuedY = Math.Round(workArea.Y + ((workArea.Height - rescuedH) * 0.5), 2);

            var rescuedBounds = new ScreenRectDip(rescuedX, rescuedY, rescuedW, rescuedH);
            return new StudioPlacementResult(
                BoundsDip: rescuedBounds,
                TargetMonitorStableId: rescueTarget.StableId,
                TargetMonitorDeviceName: rescueTarget.DeviceName,
                TargetDpiScale: rescueTarget.DpiScale,
                IsMaximized: isMaximized,
                WasClamped: rescuedBounds != currentBounds,
                WasRescuedFromOffscreen: true,
                UseCompactControlsOverflow: rescuedW < CompactControlsWidthThresholdDip);
        }

        ScreenRectDip hostWork = reachableHost.WorkAreaDip;
        double hostMinW = Math.Min(SafeMinWidthDip, hostWork.Width);
        double hostMinH = Math.Min(SafeMinHeightDip, hostWork.Height);

        double clampedW = Math.Round(Math.Clamp(currentBounds.Width, hostMinW, hostWork.Width), 2);
        double clampedH = Math.Round(Math.Clamp(currentBounds.Height, hostMinH, hostWork.Height), 2);

        double maxX = Math.Max(hostWork.X, hostWork.Right - clampedW);
        double maxY = Math.Max(hostWork.Y, hostWork.Bottom - clampedH);

        double clampedX = Math.Round(Math.Clamp(currentBounds.X, hostWork.X, maxX), 2);
        double clampedY = Math.Round(Math.Clamp(currentBounds.Y, hostWork.Y, maxY), 2);

        var clampedBounds = new ScreenRectDip(clampedX, clampedY, clampedW, clampedH);
        return new StudioPlacementResult(
            BoundsDip: clampedBounds,
            TargetMonitorStableId: reachableHost.StableId,
            TargetMonitorDeviceName: reachableHost.DeviceName,
            TargetDpiScale: reachableHost.DpiScale,
            IsMaximized: isMaximized,
            WasClamped: clampedBounds != currentBounds,
            WasRescuedFromOffscreen: false,
            UseCompactControlsOverflow: clampedW < CompactControlsWidthThresholdDip);
    }

    public static (double WidthDip, double HeightDip, bool WasClampedFromPreferred) ComputeInitialSizeForWorkArea(
        ScreenRectDip workArea)
    {
        double minW = Math.Min(SafeMinWidthDip, workArea.Width);
        double minH = Math.Min(SafeMinHeightDip, workArea.Height);

        double candidateW = Math.Min(PreferredWidthDip, workArea.Width - HorizontalWorkAreaMarginDip);
        double candidateH = Math.Min(PreferredHeightDip, workArea.Height - VerticalWorkAreaMarginDip);

        double width = Math.Round(Math.Clamp(candidateW, minW, workArea.Width), 2);
        double height = Math.Round(Math.Clamp(candidateH, minH, workArea.Height), 2);

        bool clamped = Math.Abs(width - PreferredWidthDip) > 0.01 || Math.Abs(height - PreferredHeightDip) > 0.01;
        return (width, height, clamped);
    }

    private static DisplayMonitorInfo? FindReachableHostMonitor(
        ScreenRectDip windowBounds,
        IReadOnlyList<DisplayMonitorInfo> activeDisplays)
    {
        double centerX = windowBounds.CenterX;
        double centerY = windowBounds.CenterY;

        for (int i = 0; i < activeDisplays.Count; i++)
        {
            DisplayMonitorInfo monitor = activeDisplays[i];
            ScreenRectDip work = monitor.WorkAreaDip;
            if (work.IsEmpty)
            {
                continue;
            }

            if (!work.Contains(centerX, centerY))
            {
                continue;
            }

            // Verify titlebar drag region is vertically inside work area and horizontally grabbable.
            bool titleBarVerticallyReachable =
                windowBounds.Y >= work.Y - 1.0 &&
                (windowBounds.Y + TitleBarHeightDip) <= work.Bottom + 1.0;

            double overlapLeft = Math.Max(windowBounds.X, work.X);
            double overlapRight = Math.Min(windowBounds.Right, work.Right);
            double minRequiredGrabWidth = Math.Min(MinVisibleTitleBarWidthDip, work.Width);
            bool titleBarHorizontallyReachable = (overlapRight - overlapLeft) >= minRequiredGrabWidth;

            if (titleBarVerticallyReachable && titleBarHorizontallyReachable)
            {
                return monitor;
            }
        }

        return null;
    }

    private static DisplayMonitorInfo SelectPrimaryOrBuiltInDisplay(IReadOnlyList<DisplayMonitorInfo>? activeDisplays)
    {
        if (activeDisplays is null || activeDisplays.Count == 0)
        {
            return CreateSyntheticFallbackMonitor();
        }

        return activeDisplays.FirstOrDefault(static d => d.IsPrimary)
            ?? activeDisplays.FirstOrDefault(static d => d.IsBuiltIn)
            ?? activeDisplays[0];
    }

    private static DisplayMonitorInfo CreateSyntheticFallbackMonitor() =>
        DisplayMonitorInfo.Create(
            stableId: "synthetic:primary",
            deviceName: @"\\.\DISPLAY1",
            friendlyName: "Built-in Display",
            isBuiltIn: true,
            isPrimary: true,
            boundsPx: new ScreenRectPx(0, 0, 1920, 1080),
            workAreaPx: new ScreenRectPx(0, 0, 1920, 1032),
            dpiScale: 1.0,
            refreshRateHz: 60);
}
