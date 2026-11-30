namespace Afterlight.Display.Tests;

internal sealed class FakeDisplayTopologyProvider : IDisplayTopologyProvider
{
    private IReadOnlyList<DisplayMonitorInfo> _displays;

    public FakeDisplayTopologyProvider(params DisplayMonitorInfo[] initialDisplays)
    {
        _displays = initialDisplays;
    }

    public event EventHandler? TopologyChanged;

    public IReadOnlyList<DisplayMonitorInfo> GetActiveDisplays() => _displays;

    public void SetTopology(params DisplayMonitorInfo[] displays)
    {
        _displays = displays;
        TopologyChanged?.Invoke(this, EventArgs.Empty);
    }
}

internal sealed class TempUserAppDataScope : IDisposable
{
    public TempUserAppDataScope()
    {
        RootPath = Path.Combine(
            Path.GetTempPath(),
            "AfterlightDisplayTests",
            $"{DateTime.UtcNow:yyyyMMddHHmmss}_{Guid.NewGuid():N}");
    }

    public string RootPath { get; }

    public UserSettingsStore CreateStore() => new(RootPath);

    public void Dispose()
    {
        try
        {
            if (Directory.Exists(RootPath))
            {
                Directory.Delete(RootPath, recursive: true);
            }
        }
        catch
        {
            // Ignore best-effort temp cleanup failure.
        }
    }
}
