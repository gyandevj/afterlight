namespace Afterlight.Display;

/// <summary>
/// Snapshot of an active physical display discovered on Windows, with hardware-stable identity
/// independent of transient <c>\\.\DISPLAYx</c> numbering.
/// </summary>
public sealed record DisplayMonitorInfo(
    string StableId,
    string DeviceName,
    string FriendlyName,
    bool IsBuiltIn,
    bool IsPrimary,
    ScreenRectPx BoundsPx,
    ScreenRectPx WorkAreaPx,
    double DpiScale,
    ScreenRectDip BoundsDip,
    ScreenRectDip WorkAreaDip,
    int RefreshRateHz,
    string? MonitorDevicePath = null,
    uint OutputTechnology = 0)
{
    public bool IsPortrait => BoundsPx.Height > BoundsPx.Width;

    public static DisplayMonitorInfo Create(
        string stableId,
        string deviceName,
        string friendlyName,
        bool isBuiltIn,
        bool isPrimary,
        ScreenRectPx boundsPx,
        ScreenRectPx workAreaPx,
        double dpiScale,
        int refreshRateHz,
        ScreenRectDip? boundsDip = null,
        ScreenRectDip? workAreaDip = null,
        string? monitorDevicePath = null,
        uint outputTechnology = 0)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(stableId);
        ArgumentException.ThrowIfNullOrWhiteSpace(deviceName);

        double safeScale = double.IsFinite(dpiScale) && dpiScale > 0.05 ? dpiScale : 1.0;
        int safeRefresh = refreshRateHz > 1 ? refreshRateHz : 60;
        string cleanName = string.IsNullOrWhiteSpace(friendlyName)
            ? (isBuiltIn ? "Built-in Display" : "External Display")
            : friendlyName.Trim();

        return new DisplayMonitorInfo(
            StableId: stableId.Trim(),
            DeviceName: deviceName.Trim(),
            FriendlyName: cleanName,
            IsBuiltIn: isBuiltIn,
            IsPrimary: isPrimary,
            BoundsPx: boundsPx,
            WorkAreaPx: workAreaPx,
            DpiScale: safeScale,
            BoundsDip: boundsDip ?? ScreenRectDip.FromPixels(boundsPx, safeScale),
            WorkAreaDip: workAreaDip ?? ScreenRectDip.FromPixels(workAreaPx, safeScale),
            RefreshRateHz: safeRefresh,
            MonitorDevicePath: string.IsNullOrWhiteSpace(monitorDevicePath) ? null : monitorDevicePath.Trim(),
            OutputTechnology: outputTechnology);
    }
}

/// <summary>
/// Injectable provider of active display topology and live hot-plug / scale / work-area change notifications.
/// </summary>
public interface IDisplayTopologyProvider
{
    IReadOnlyList<DisplayMonitorInfo> GetActiveDisplays();

    event EventHandler? TopologyChanged;
}
