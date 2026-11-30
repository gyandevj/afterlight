using System.Globalization;

namespace Afterlight.Display;

/// <summary>
/// Pure helper for constructing hardware-stable monitor identities and classifying internal panels
/// from Win32 <c>QueryDisplayConfig</c> target descriptors, without depending on transient <c>\\.\DISPLAYx</c> indices.
/// </summary>
public static class DisplayIdentityBuilder
{
    public const uint OutputTechLvds = 6u;
    public const uint OutputTechDisplayPortEmbedded = 11u;
    public const uint OutputTechUdiEmbedded = 13u;
    public const uint OutputTechInternal = 0x80000000u;

    public static bool IsInternalOutputTechnology(uint outputTechnology) =>
        outputTechnology is OutputTechInternal
            or OutputTechDisplayPortEmbedded
            or OutputTechLvds
            or OutputTechUdiEmbedded;

    /// <summary>
    /// Builds a deterministic, hardware-stable monitor identifier.
    /// Prioritizes the PnP monitor device path (stripping <c>\\?\</c> and trailing interface GUID)
    /// plus EDID vendor/product codes when available, falling back to adapter+target or normalized GDI name
    /// only on virtual/headless display drivers that lack PnP monitor descriptors.
    /// </summary>
    public static string BuildStableId(
        string? monitorDevicePath,
        bool edidIdsValid,
        ushort edidManufactureId,
        ushort edidProductCodeId,
        uint connectorInstance,
        uint outputTechnology,
        uint adapterLowPart = 0,
        int adapterHighPart = 0,
        uint targetId = 0,
        string? fallbackGdiDeviceName = null)
    {
        string? normalizedPath = NormalizeMonitorDevicePath(monitorDevicePath);
        if (!string.IsNullOrEmpty(normalizedPath))
        {
            if (edidIdsValid && (edidManufactureId != 0 || edidProductCodeId != 0))
            {
                return string.Create(
                    CultureInfo.InvariantCulture,
                    $"path:{normalizedPath}|edid:{edidManufactureId:X4}-{edidProductCodeId:X4}");
            }

            return $"path:{normalizedPath}";
        }

        if (edidIdsValid && (edidManufactureId != 0 || edidProductCodeId != 0))
        {
            return string.Create(
                CultureInfo.InvariantCulture,
                $"edid:{edidManufactureId:X4}-{edidProductCodeId:X4}|conn:{connectorInstance}|tech:{outputTechnology:X}");
        }

        if (targetId != 0 || adapterLowPart != 0 || adapterHighPart != 0)
        {
            return string.Create(
                CultureInfo.InvariantCulture,
                $"target:{adapterHighPart:X8}{adapterLowPart:X8}:{targetId:X}|tech:{outputTechnology:X}");
        }

        string cleanGdi = NormalizeGdiDeviceName(fallbackGdiDeviceName);
        return $"gdi:{cleanGdi}";
    }

    public static string ResolveFriendlyName(
        string? edidFriendlyName,
        bool isBuiltIn,
        string? enumDisplayDeviceString,
        int fallbackOrdinal)
    {
        if (isBuiltIn)
        {
            // Laptop eDP/LVDS panels often expose raw OEM panel SKUs (e.g. "ATNA40CU05-0", "BOE0900")
            // in EDID descriptors; Windows Display Settings presents internal panels as "Built-in Display".
            if (!string.IsNullOrWhiteSpace(edidFriendlyName) &&
                edidFriendlyName.Contains("Display", StringComparison.OrdinalIgnoreCase))
            {
                return edidFriendlyName.Trim();
            }

            return "Built-in Display";
        }

        if (!string.IsNullOrWhiteSpace(edidFriendlyName))
        {
            return edidFriendlyName.Trim();
        }

        if (!string.IsNullOrWhiteSpace(enumDisplayDeviceString))
        {
            string trimmed = enumDisplayDeviceString.Trim();
            if (!trimmed.Equals("Generic PnP Monitor", StringComparison.OrdinalIgnoreCase) &&
                !trimmed.Equals("Generic Non-PnP Monitor", StringComparison.OrdinalIgnoreCase))
            {
                return trimmed;
            }
        }

        return string.Create(CultureInfo.InvariantCulture, $"Display {Math.Max(1, fallbackOrdinal)}");
    }

    public static string? NormalizeMonitorDevicePath(string? rawPath)
    {
        if (string.IsNullOrWhiteSpace(rawPath))
        {
            return null;
        }

        ReadOnlySpan<char> span = rawPath.AsSpan().Trim();
        if (span.StartsWith(@"\\?\", StringComparison.Ordinal))
        {
            span = span[4..];
        }
        else if (span.StartsWith(@"\??\", StringComparison.Ordinal))
        {
            span = span[4..];
        }

        // Strip trailing "#{interface-guid}" if present so casing/guid formatting differences never split IDs.
        int braceIdx = span.LastIndexOf("#{", StringComparison.Ordinal);
        if (braceIdx > 0 && span[^1] == '}')
        {
            span = span[..braceIdx];
        }

        if (span.IsEmpty)
        {
            return null;
        }

        return span.ToString().ToUpperInvariant();
    }

    public static string NormalizeGdiDeviceName(string? deviceName)
    {
        if (string.IsNullOrWhiteSpace(deviceName))
        {
            return "DISPLAY_UNKNOWN";
        }

        ReadOnlySpan<char> span = deviceName.AsSpan().Trim();
        if (span.StartsWith(@"\\.\", StringComparison.Ordinal))
        {
            span = span[4..];
        }

        int nullIdx = span.IndexOf('\0');
        if (nullIdx >= 0)
        {
            span = span[..nullIdx];
        }

        return span.IsEmpty ? "DISPLAY_UNKNOWN" : span.ToString().ToUpperInvariant();
    }
}
