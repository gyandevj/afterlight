using Xunit;
using Xunit.Abstractions;

namespace Afterlight.Display.Tests;

public sealed class WindowsDisplayHardwareTests(ITestOutputHelper output)
{
    [Fact]
    public void RealWindowsDisplayEnumerator_DiscoversValidDeduplicatedHardwareMonitorsOnCurrentMachine()
    {
        using var enumerator = new WindowsDisplayEnumerator();
        IReadOnlyList<DisplayMonitorInfo> firstPass = enumerator.GetActiveDisplays();
        IReadOnlyList<DisplayMonitorInfo> secondPass = enumerator.GetActiveDisplays();

        Assert.NotEmpty(firstPass);
        Assert.Equal(firstPass.Count, secondPass.Count);

        // Exactly one primary display on active Windows desktop topologies.
        Assert.Equal(1, firstPass.Count(static d => d.IsPrimary));

        // Zero duplicate StableIds or GDI DeviceNames.
        Assert.Equal(
            firstPass.Count,
            firstPass.Select(static d => d.StableId).Distinct(StringComparer.OrdinalIgnoreCase).Count());

        for (int i = 0; i < firstPass.Count; i++)
        {
            DisplayMonitorInfo m = firstPass[i];
            output.WriteLine(
                $"Monitor[{i}]: Friendly='{m.FriendlyName}', Device='{m.DeviceName}', StableId='{m.StableId}', " +
                $"BuiltIn={m.IsBuiltIn}, Primary={m.IsPrimary}, Px={m.BoundsPx.Width}x{m.BoundsPx.Height}@({m.BoundsPx.X},{m.BoundsPx.Y}), " +
                $"WorkDip={m.WorkAreaDip.Width}x{m.WorkAreaDip.Height}, Scale={m.DpiScale:F2}, Hz={m.RefreshRateHz}");

            Assert.False(string.IsNullOrWhiteSpace(m.StableId));
            Assert.False(string.IsNullOrWhiteSpace(m.DeviceName));
            Assert.False(string.IsNullOrWhiteSpace(m.FriendlyName));
            Assert.True(m.BoundsPx.Width > 0 && m.BoundsPx.Height > 0);
            Assert.True(m.WorkAreaPx.Width > 0 && m.WorkAreaPx.Height > 0);
            Assert.InRange(m.DpiScale, 0.5, 5.0);
            Assert.True(m.BoundsDip.Width > 0 && m.BoundsDip.Height > 0);
            Assert.True(m.WorkAreaDip.Width > 0 && m.WorkAreaDip.Height > 0);
            Assert.InRange(m.RefreshRateHz, 24, 1000);

            // StableId must be deterministic across repeated Win32 queries.
            Assert.Equal(m.StableId, secondPass[i].StableId);
        }
    }

    [Fact]
    public void DisplayIdentityBuilder_ProducesIdenticalStableIdWhenWindowsSwapsGdiDisplayNumbers()
    {
        const string pnpPathLower = @"\\?\display#dela1c2#5&1a2b3c4d&0&uid4352#{e6f07b5f-ee97-4a90-b076-33f57bf4eaa7}";
        const string pnpPathUpper = @"\\?\DISPLAY#DELA1C2#5&1A2B3C4D&0&UID4352#{E6F07B5F-EE97-4A90-B076-33F57BF4EAA7}";

        string idOnDisplay1 = DisplayIdentityBuilder.BuildStableId(
            monitorDevicePath: pnpPathLower,
            edidIdsValid: true,
            edidManufactureId: 0x10AC,
            edidProductCodeId: 0xA1C2,
            connectorInstance: 1,
            outputTechnology: 10u,
            fallbackGdiDeviceName: @"\\.\DISPLAY1");

        string idOnDisplay3 = DisplayIdentityBuilder.BuildStableId(
            monitorDevicePath: pnpPathUpper,
            edidIdsValid: true,
            edidManufactureId: 0x10AC,
            edidProductCodeId: 0xA1C2,
            connectorInstance: 1,
            outputTechnology: 10u,
            fallbackGdiDeviceName: @"\\.\DISPLAY3");

        Assert.Equal(idOnDisplay1, idOnDisplay3);
        Assert.DoesNotContain("DISPLAY1", idOnDisplay1, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("DISPLAY3", idOnDisplay3, StringComparison.OrdinalIgnoreCase);

        Assert.True(DisplayIdentityBuilder.IsInternalOutputTechnology(DisplayIdentityBuilder.OutputTechInternal));
        Assert.True(DisplayIdentityBuilder.IsInternalOutputTechnology(DisplayIdentityBuilder.OutputTechDisplayPortEmbedded));
        Assert.True(DisplayIdentityBuilder.IsInternalOutputTechnology(DisplayIdentityBuilder.OutputTechLvds));
        Assert.False(DisplayIdentityBuilder.IsInternalOutputTechnology(5u));  // HDMI
        Assert.False(DisplayIdentityBuilder.IsInternalOutputTechnology(10u)); // DisplayPort External

        // Internal laptop panels with raw OEM panel SKUs resolve cleanly to "Built-in Display".
        Assert.Equal("Built-in Display", DisplayIdentityBuilder.ResolveFriendlyName("ATNA40CU05-0", isBuiltIn: true, null, 1));
        Assert.Equal("XV272U W2", DisplayIdentityBuilder.ResolveFriendlyName("XV272U W2", isBuiltIn: false, null, 2));
    }
}
