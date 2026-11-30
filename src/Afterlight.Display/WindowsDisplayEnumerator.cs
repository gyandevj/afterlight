using System.Runtime.InteropServices;

namespace Afterlight.Display;

/// <summary>
/// Enumerates real active Windows displays via Win32 <c>EnumDisplayMonitors</c>, <c>GetMonitorInfoW</c>,
/// <c>GetDpiForMonitor</c>, <c>EnumDisplaySettingsExW</c>, and <c>QueryDisplayConfig</c>.
/// Deduplicates active physical displays by <see cref="DisplayMonitorInfo.StableId"/> so each monitor appears once.
/// </summary>
public sealed class WindowsDisplayEnumerator : IDisplayTopologyProvider, IDisposable
{
    private const int CCHDEVICENAME = 32;
    private const uint MONITORINFOF_PRIMARY = 0x00000001u;
    private const int MDT_EFFECTIVE_DPI = 0;
    private const int ENUM_CURRENT_SETTINGS = -1;
    private const uint QDC_ONLY_ACTIVE_PATHS = 0x00000002u;
    private const uint DISPLAYCONFIG_DEVICE_INFO_GET_SOURCE_NAME = 1u;
    private const uint DISPLAYCONFIG_DEVICE_INFO_GET_TARGET_NAME = 2u;
    private const uint DISPLAYCONFIG_MODE_INFO_TYPE_TARGET = 2u;
    private const int ERROR_SUCCESS = 0;
    private const int ERROR_INSUFFICIENT_BUFFER = 122;

    // DPI_AWARENESS_CONTEXT_PER_MONITOR_AWARE_V2 = (DPI_AWARENESS_CONTEXT)-4
    private static readonly IntPtr PerMonitorAwareV2Context = new(-4);

    private bool _disposed;

    public event EventHandler? TopologyChanged;

    /// <summary>
    /// Allows the application's Win32 <c>WM_DISPLAYCHANGE</c> / <c>WM_DPICHANGED</c> / <c>SystemEvents.DisplaySettingsChanged</c>
    /// hook to trigger immediate topology re-evaluation across subscribers.
    /// </summary>
    public void NotifyTopologyChanged()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        TopologyChanged?.Invoke(this, EventArgs.Empty);
    }

    public IReadOnlyList<DisplayMonitorInfo> GetActiveDisplays()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        IntPtr previousDpiContext = IntPtr.Zero;
        try
        {
            previousDpiContext = SetThreadDpiAwarenessContext(PerMonitorAwareV2Context);
        }
        catch
        {
            // Older/sandboxed hosts without SetThreadDpiAwarenessContext continue safely.
        }

        try
        {
            Dictionary<string, List<DisplayConfigTargetRecord>> configByGdiDevice = QueryActiveDisplayConfigTargets();
            List<RawMonitorSample> rawMonitors = EnumerateHMonitors();

            var results = new List<DisplayMonitorInfo>(rawMonitors.Count);
            var seenStableIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            for (int i = 0; i < rawMonitors.Count; i++)
            {
                RawMonitorSample raw = rawMonitors[i];
                string normalizedGdi = DisplayIdentityBuilder.NormalizeGdiDeviceName(raw.DeviceName);

                DisplayConfigTargetRecord? matchedTarget = null;
                if (configByGdiDevice.TryGetValue(normalizedGdi, out List<DisplayConfigTargetRecord>? candidates) &&
                    candidates.Count > 0)
                {
                    // Prefer an unused candidate first (handles multi-path adapters cleanly), otherwise primary candidate.
                    matchedTarget = candidates.FirstOrDefault(c => !seenStableIds.Contains(c.StableId)) ?? candidates[0];
                }

                bool isBuiltIn = matchedTarget?.IsBuiltIn ?? false;
                uint outputTech = matchedTarget?.OutputTechnology ?? 0u;
                string stableId = matchedTarget?.StableId
                    ?? DisplayIdentityBuilder.BuildStableId(
                        monitorDevicePath: null,
                        edidIdsValid: false,
                        edidManufactureId: 0,
                        edidProductCodeId: 0,
                        connectorInstance: 0,
                        outputTechnology: 0,
                        fallbackGdiDeviceName: raw.DeviceName);

                if (!seenStableIds.Add(stableId))
                {
                    // Deduplicate mirrored/overlapping pseudo-entries sharing the same physical monitor StableId.
                    continue;
                }

                string? fallbackDeviceString = string.IsNullOrWhiteSpace(matchedTarget?.EdidFriendlyName)
                    ? QueryGdiMonitorDeviceString(raw.DeviceName)
                    : null;

                string friendlyName = DisplayIdentityBuilder.ResolveFriendlyName(
                    matchedTarget?.EdidFriendlyName,
                    isBuiltIn,
                    fallbackDeviceString,
                    results.Count + 1);

                int refreshHz = QueryRefreshRateHz(raw.DeviceName, matchedTarget?.ConfigRefreshRateHz ?? 0);

                results.Add(DisplayMonitorInfo.Create(
                    stableId: stableId,
                    deviceName: raw.DeviceName,
                    friendlyName: friendlyName,
                    isBuiltIn: isBuiltIn,
                    isPrimary: raw.IsPrimary,
                    boundsPx: raw.BoundsPx,
                    workAreaPx: raw.WorkAreaPx,
                    dpiScale: raw.DpiScale,
                    refreshRateHz: refreshHz,
                    monitorDevicePath: matchedTarget?.MonitorDevicePath,
                    outputTechnology: outputTech));
            }

            // Deterministic ordering: Primary first, then Left-to-Right, Top-to-Bottom, then StableId.
            results.Sort(static (a, b) =>
            {
                int primaryCmp = b.IsPrimary.CompareTo(a.IsPrimary);
                if (primaryCmp != 0) return primaryCmp;

                int xCmp = a.BoundsPx.X.CompareTo(b.BoundsPx.X);
                if (xCmp != 0) return xCmp;

                int yCmp = a.BoundsPx.Y.CompareTo(b.BoundsPx.Y);
                if (yCmp != 0) return yCmp;

                return StringComparer.OrdinalIgnoreCase.Compare(a.StableId, b.StableId);
            });

            return results;
        }
        finally
        {
            if (previousDpiContext != IntPtr.Zero)
            {
                try
                {
                    SetThreadDpiAwarenessContext(previousDpiContext);
                }
                catch
                {
                    // Ignore restore failure.
                }
            }
        }
    }

    public void Dispose()
    {
        _disposed = true;
        TopologyChanged = null;
    }

    private static unsafe List<RawMonitorSample> EnumerateHMonitors()
    {
        var list = new List<RawMonitorSample>(4);

        MonitorEnumProc callback = (IntPtr hMonitor, IntPtr _, ref RECT lprcMonitor, IntPtr _) =>
        {
            MONITORINFOEXW info = default;
            info.cbSize = (uint)sizeof(MONITORINFOEXW);

            string deviceName;
            ScreenRectPx boundsPx;
            ScreenRectPx workAreaPx;
            bool isPrimary;

            if (GetMonitorInfoW(hMonitor, ref info))
            {
                deviceName = ExtractFixedString(info.szDevice, CCHDEVICENAME);
                if (string.IsNullOrWhiteSpace(deviceName))
                {
                    deviceName = $@"\\.\DISPLAY{list.Count + 1}";
                }

                boundsPx = new ScreenRectPx(
                    info.rcMonitor.Left,
                    info.rcMonitor.Top,
                    info.rcMonitor.Right - info.rcMonitor.Left,
                    info.rcMonitor.Bottom - info.rcMonitor.Top);

                workAreaPx = new ScreenRectPx(
                    info.rcWork.Left,
                    info.rcWork.Top,
                    info.rcWork.Right - info.rcWork.Left,
                    info.rcWork.Bottom - info.rcWork.Top);

                isPrimary = (info.dwFlags & MONITORINFOF_PRIMARY) != 0;
            }
            else
            {
                deviceName = $@"\\.\DISPLAY{list.Count + 1}";
                boundsPx = new ScreenRectPx(
                    lprcMonitor.Left,
                    lprcMonitor.Top,
                    lprcMonitor.Right - lprcMonitor.Left,
                    lprcMonitor.Bottom - lprcMonitor.Top);
                workAreaPx = boundsPx;
                isPrimary = list.Count == 0;
            }

            if (!boundsPx.IsEmpty)
            {
                double dpiScale = 1.0;
                try
                {
                    if (GetDpiForMonitor(hMonitor, MDT_EFFECTIVE_DPI, out uint dpiX, out uint _) == 0 && dpiX > 0)
                    {
                        dpiScale = Math.Round(dpiX / 96.0, 4);
                    }
                }
                catch
                {
                    dpiScale = 1.0;
                }

                list.Add(new RawMonitorSample(deviceName, isPrimary, boundsPx, workAreaPx.IsEmpty ? boundsPx : workAreaPx, dpiScale));
            }

            return true;
        };

        EnumDisplayMonitors(IntPtr.Zero, IntPtr.Zero, callback, IntPtr.Zero);
        GC.KeepAlive(callback);
        return list;
    }

    private static unsafe Dictionary<string, List<DisplayConfigTargetRecord>> QueryActiveDisplayConfigTargets()
    {
        var map = new Dictionary<string, List<DisplayConfigTargetRecord>>(StringComparer.OrdinalIgnoreCase);

        DISPLAYCONFIG_PATH_INFO[]? paths = null;
        DISPLAYCONFIG_MODE_INFO[]? modes = null;
        uint pathCount = 0;
        uint modeCount = 0;
        bool querySucceeded = false;

        for (int attempt = 0; attempt < 3; attempt++)
        {
            int sizeResult = GetDisplayConfigBufferSizes(QDC_ONLY_ACTIVE_PATHS, out pathCount, out modeCount);
            if (sizeResult != ERROR_SUCCESS || pathCount == 0)
            {
                return map;
            }

            paths = new DISPLAYCONFIG_PATH_INFO[pathCount];
            modes = new DISPLAYCONFIG_MODE_INFO[modeCount];

            int queryResult = QueryDisplayConfig(
                QDC_ONLY_ACTIVE_PATHS,
                ref pathCount,
                paths,
                ref modeCount,
                modes,
                IntPtr.Zero);

            if (queryResult == ERROR_SUCCESS)
            {
                querySucceeded = true;
                break;
            }

            if (queryResult != ERROR_INSUFFICIENT_BUFFER)
            {
                return map;
            }
        }

        if (!querySucceeded || paths is null)
        {
            return map;
        }

        for (uint i = 0; i < pathCount; i++)
        {
            ref readonly DISPLAYCONFIG_PATH_INFO path = ref paths[i];

            DISPLAYCONFIG_SOURCE_DEVICE_NAME sourceName = default;
            sourceName.header.type = DISPLAYCONFIG_DEVICE_INFO_GET_SOURCE_NAME;
            sourceName.header.size = (uint)sizeof(DISPLAYCONFIG_SOURCE_DEVICE_NAME);
            sourceName.header.adapterId = path.sourceInfo.adapterId;
            sourceName.header.id = path.sourceInfo.id;

            if (DisplayConfigGetDeviceInfo(&sourceName) != ERROR_SUCCESS)
            {
                continue;
            }

            string gdiDevice = ExtractFixedString(sourceName.viewGdiDeviceName, CCHDEVICENAME);
            string normalizedGdi = DisplayIdentityBuilder.NormalizeGdiDeviceName(gdiDevice);

            DISPLAYCONFIG_TARGET_DEVICE_NAME targetName = default;
            targetName.header.type = DISPLAYCONFIG_DEVICE_INFO_GET_TARGET_NAME;
            targetName.header.size = (uint)sizeof(DISPLAYCONFIG_TARGET_DEVICE_NAME);
            targetName.header.adapterId = path.targetInfo.adapterId;
            targetName.header.id = path.targetInfo.id;

            bool hasTargetName = DisplayConfigGetDeviceInfo(&targetName) == ERROR_SUCCESS;

            uint outputTech = hasTargetName ? targetName.outputTechnology : path.targetInfo.outputTechnology;
            bool edidValid = hasTargetName && (targetName.flags.value & 0x4u) != 0u;
            string? friendly = hasTargetName ? ExtractFixedString(targetName.monitorFriendlyDeviceName, 64) : null;
            string? devicePath = hasTargetName ? ExtractFixedString(targetName.monitorDevicePath, 128) : null;

            string stableId = DisplayIdentityBuilder.BuildStableId(
                monitorDevicePath: devicePath,
                edidIdsValid: edidValid,
                edidManufactureId: hasTargetName ? targetName.edidManufactureId : (ushort)0,
                edidProductCodeId: hasTargetName ? targetName.edidProductCodeId : (ushort)0,
                connectorInstance: hasTargetName ? targetName.connectorInstance : 0u,
                outputTechnology: outputTech,
                adapterLowPart: path.targetInfo.adapterId.LowPart,
                adapterHighPart: path.targetInfo.adapterId.HighPart,
                targetId: path.targetInfo.id,
                fallbackGdiDeviceName: gdiDevice);

            int configHz = ComputeConfigRefreshHz(in path, modes, modeCount);
            bool isBuiltIn = DisplayIdentityBuilder.IsInternalOutputTechnology(outputTech);

            var record = new DisplayConfigTargetRecord(
                StableId: stableId,
                EdidFriendlyName: string.IsNullOrWhiteSpace(friendly) ? null : friendly,
                MonitorDevicePath: string.IsNullOrWhiteSpace(devicePath) ? null : devicePath,
                OutputTechnology: outputTech,
                IsBuiltIn: isBuiltIn,
                ConfigRefreshRateHz: configHz);

            if (!map.TryGetValue(normalizedGdi, out List<DisplayConfigTargetRecord>? bucket))
            {
                bucket = new List<DisplayConfigTargetRecord>(1);
                map[normalizedGdi] = bucket;
            }

            bucket.Add(record);
        }

        return map;
    }

    private static int ComputeConfigRefreshHz(
        in DISPLAYCONFIG_PATH_INFO path,
        DISPLAYCONFIG_MODE_INFO[]? modes,
        uint modeCount)
    {
        if (path.targetInfo.refreshRate.Denominator > 0 && path.targetInfo.refreshRate.Numerator > 0)
        {
            int hz = (int)Math.Round((double)path.targetInfo.refreshRate.Numerator / path.targetInfo.refreshRate.Denominator);
            if (hz > 1)
            {
                return hz;
            }
        }

        uint idx = path.targetInfo.modeInfoIdx;
        if (modes is not null && idx < modeCount && modes[idx].infoType == DISPLAYCONFIG_MODE_INFO_TYPE_TARGET)
        {
            DISPLAYCONFIG_RATIONAL vSync = modes[idx].targetVideoSignalInfo.vSyncFreq;
            if (vSync.Denominator > 0 && vSync.Numerator > 0)
            {
                int hz = (int)Math.Round((double)vSync.Numerator / vSync.Denominator);
                if (hz > 1)
                {
                    return hz;
                }
            }
        }

        return 0;
    }

    private static unsafe int QueryRefreshRateHz(string deviceName, int fallbackConfigHz)
    {
        DEVMODEW devMode = default;
        devMode.dmSize = (ushort)sizeof(DEVMODEW);

        if (EnumDisplaySettingsExW(deviceName, ENUM_CURRENT_SETTINGS, ref devMode, 0) &&
            devMode.dmDisplayFrequency > 1)
        {
            return (int)devMode.dmDisplayFrequency;
        }

        return fallbackConfigHz > 1 ? fallbackConfigHz : 60;
    }

    private static unsafe string? QueryGdiMonitorDeviceString(string deviceName)
    {
        DISPLAY_DEVICEW displayDevice = default;
        displayDevice.cb = (uint)sizeof(DISPLAY_DEVICEW);

        if (EnumDisplayDevicesW(deviceName, 0, ref displayDevice, 0))
        {
            string str = ExtractFixedString(displayDevice.DeviceString, 128);
            if (!string.IsNullOrWhiteSpace(str))
            {
                return str;
            }
        }

        return null;
    }

    private static unsafe string ExtractFixedString(char* buffer, int maxChars)
    {
        int len = 0;
        while (len < maxChars && buffer[len] != '\0')
        {
            len++;
        }

        return len == 0 ? string.Empty : new string(buffer, 0, len).Trim();
    }

    private sealed record RawMonitorSample(
        string DeviceName,
        bool IsPrimary,
        ScreenRectPx BoundsPx,
        ScreenRectPx WorkAreaPx,
        double DpiScale);

    private sealed record DisplayConfigTargetRecord(
        string StableId,
        string? EdidFriendlyName,
        string? MonitorDevicePath,
        uint OutputTechnology,
        bool IsBuiltIn,
        int ConfigRefreshRateHz);

    private delegate bool MonitorEnumProc(IntPtr hMonitor, IntPtr hdcMonitor, ref RECT lprcMonitor, IntPtr dwData);

    [DllImport("user32.dll", ExactSpelling = true)]
    private static extern IntPtr SetThreadDpiAwarenessContext(IntPtr dpiContext);

    [DllImport("user32.dll", ExactSpelling = true)]
    private static extern bool EnumDisplayMonitors(
        IntPtr hdc,
        IntPtr lprcClip,
        MonitorEnumProc lpfnEnum,
        IntPtr dwData);

    [DllImport("user32.dll", ExactSpelling = true, CharSet = CharSet.Unicode)]
    private static extern unsafe bool GetMonitorInfoW(IntPtr hMonitor, ref MONITORINFOEXW lpmi);

    [DllImport("shcore.dll", ExactSpelling = true)]
    private static extern int GetDpiForMonitor(IntPtr hmonitor, int dpiType, out uint dpiX, out uint dpiY);

    [DllImport("user32.dll", ExactSpelling = true, CharSet = CharSet.Unicode)]
    private static extern unsafe bool EnumDisplaySettingsExW(
        string lpszDeviceName,
        int iModeNum,
        ref DEVMODEW lpDevMode,
        uint dwFlags);

    [DllImport("user32.dll", ExactSpelling = true, CharSet = CharSet.Unicode)]
    private static extern unsafe bool EnumDisplayDevicesW(
        string? lpDevice,
        uint iDevNum,
        ref DISPLAY_DEVICEW lpDisplayDevice,
        uint dwFlags);

    [DllImport("user32.dll", ExactSpelling = true)]
    private static extern int GetDisplayConfigBufferSizes(
        uint flags,
        out uint numPathArrayElements,
        out uint numModeInfoArrayElements);

    [DllImport("user32.dll", ExactSpelling = true)]
    private static extern int QueryDisplayConfig(
        uint flags,
        ref uint numPathArrayElements,
        [Out] DISPLAYCONFIG_PATH_INFO[] pathArray,
        ref uint numModeInfoArrayElements,
        [Out] DISPLAYCONFIG_MODE_INFO[] modeInfoArray,
        IntPtr currentTopologyId);

    [DllImport("user32.dll", ExactSpelling = true)]
    private static extern unsafe int DisplayConfigGetDeviceInfo(void* requestPacket);

    [StructLayout(LayoutKind.Sequential)]
    private struct RECT
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private unsafe struct MONITORINFOEXW
    {
        public uint cbSize;
        public RECT rcMonitor;
        public RECT rcWork;
        public uint dwFlags;
        public fixed char szDevice[CCHDEVICENAME];
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private unsafe struct DEVMODEW
    {
        public fixed char dmDeviceName[32];
        public ushort dmSpecVersion;
        public ushort dmDriverVersion;
        public ushort dmSize;
        public ushort dmDriverExtra;
        public uint dmFields;
        public int dmPositionX;
        public int dmPositionY;
        public uint dmDisplayOrientation;
        public uint dmDisplayFixedOutput;
        public short dmColor;
        public short dmDuplex;
        public short dmYResolution;
        public short dmTTOption;
        public short dmCollate;
        public fixed char dmFormName[32];
        public ushort dmLogPixels;
        public uint dmBitsPerPel;
        public uint dmPelsWidth;
        public uint dmPelsHeight;
        public uint dmDisplayFlags;
        public uint dmDisplayFrequency;
        public uint dmICMMethod;
        public uint dmICMIntent;
        public uint dmMediaType;
        public uint dmDitherType;
        public uint dmReserved1;
        public uint dmReserved2;
        public uint dmPanningWidth;
        public uint dmPanningHeight;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private unsafe struct DISPLAY_DEVICEW
    {
        public uint cb;
        public fixed char DeviceName[32];
        public fixed char DeviceString[128];
        public uint StateFlags;
        public fixed char DeviceID[128];
        public fixed char DeviceKey[128];
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct LUID
    {
        public uint LowPart;
        public int HighPart;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct DISPLAYCONFIG_RATIONAL
    {
        public uint Numerator;
        public uint Denominator;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct DISPLAYCONFIG_2DREGION
    {
        public uint cx;
        public uint cy;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct DISPLAYCONFIG_PATH_SOURCE_INFO
    {
        public LUID adapterId;
        public uint id;
        public uint modeInfoIdx;
        public uint statusFlags;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct DISPLAYCONFIG_PATH_TARGET_INFO
    {
        public LUID adapterId;
        public uint id;
        public uint modeInfoIdx;
        public uint outputTechnology;
        public uint rotation;
        public uint scaling;
        public DISPLAYCONFIG_RATIONAL refreshRate;
        public uint scanLineOrdering;
        public int targetAvailable;
        public uint statusFlags;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct DISPLAYCONFIG_PATH_INFO
    {
        public DISPLAYCONFIG_PATH_SOURCE_INFO sourceInfo;
        public DISPLAYCONFIG_PATH_TARGET_INFO targetInfo;
        public uint flags;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct DISPLAYCONFIG_VIDEO_SIGNAL_INFO
    {
        public ulong pixelRate;
        public DISPLAYCONFIG_RATIONAL hSyncFreq;
        public DISPLAYCONFIG_RATIONAL vSyncFreq;
        public DISPLAYCONFIG_2DREGION activeSize;
        public DISPLAYCONFIG_2DREGION totalSize;
        public uint videoStandard;
        public uint scanLineOrdering;
    }

    [StructLayout(LayoutKind.Explicit, Size = 64)]
    private struct DISPLAYCONFIG_MODE_INFO
    {
        [FieldOffset(0)]
        public uint infoType;

        [FieldOffset(4)]
        public uint id;

        [FieldOffset(8)]
        public LUID adapterId;

        [FieldOffset(16)]
        public DISPLAYCONFIG_VIDEO_SIGNAL_INFO targetVideoSignalInfo;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct DISPLAYCONFIG_DEVICE_INFO_HEADER
    {
        public uint type;
        public uint size;
        public LUID adapterId;
        public uint id;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private unsafe struct DISPLAYCONFIG_SOURCE_DEVICE_NAME
    {
        public DISPLAYCONFIG_DEVICE_INFO_HEADER header;
        public fixed char viewGdiDeviceName[CCHDEVICENAME];
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct DISPLAYCONFIG_TARGET_DEVICE_NAME_FLAGS
    {
        public uint value;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private unsafe struct DISPLAYCONFIG_TARGET_DEVICE_NAME
    {
        public DISPLAYCONFIG_DEVICE_INFO_HEADER header;
        public DISPLAYCONFIG_TARGET_DEVICE_NAME_FLAGS flags;
        public uint outputTechnology;
        public ushort edidManufactureId;
        public ushort edidProductCodeId;
        public uint connectorInstance;
        public fixed char monitorFriendlyDeviceName[64];
        public fixed char monitorDevicePath[128];
    }
}
