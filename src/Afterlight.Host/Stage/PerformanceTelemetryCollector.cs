using System.Diagnostics;

namespace Afterlight.Host.Stage;

public sealed record OutputSurfaceTelemetry(
    string StableId,
    string FriendlyName,
    int WidthPx,
    int HeightPx,
    double DpiScale,
    int MonitorRefreshRateHz,
    bool RenderLyrics,
    bool RenderEdgeLight,
    bool IsClickThrough);

public sealed record PerformanceTelemetrySnapshot(
    string GpuAdapterDescription,
    bool IsHardwareAccelerated,
    int TargetFps,
    bool IsBatteryMode30Fps,
    int EnabledOutputCount,
    long TotalRenderedFrames,
    long DroppedFrameCount,
    double AverageFrameTimeMs,
    double P95FrameTimeMs,
    double P99FrameTimeMs,
    double ProcessCpuPercent,
    double WorkingSetMegabytes,
    IReadOnlyList<OutputSurfaceTelemetry> ActiveOutputs);

/// <summary>
/// Zero-steady-state-allocation ring-buffer frame-time, dropped-frame, CPU %, and memory telemetry collector
/// reporting hardware resolution, scale, refresh rate, enabled output count, and GPU adapter.
/// </summary>
public sealed class PerformanceTelemetryCollector
{
    private const int WindowCapacity = 360;

    private readonly object _gate = new();
    private readonly double[] _frameTimesMs = new double[WindowCapacity];
    private readonly Process _currentProcess = Process.GetCurrentProcess();

    private int _writeIndex;
    private int _sampleCount;
    private long _totalFrames;
    private long _droppedFrames;
    private TimeSpan _lastCpuTotalTime;
    private long _lastCpuWallTicks;
    private double _cachedCpuPercent;

    public PerformanceTelemetryCollector()
    {
        _lastCpuTotalTime = _currentProcess.TotalProcessorTime;
        _lastCpuWallTicks = Stopwatch.GetTimestamp();
    }

    public void RecordFrame(double frameDurationMs, double targetBudgetMs)
    {
        lock (_gate)
        {
            _frameTimesMs[_writeIndex] = frameDurationMs;
            _writeIndex = (_writeIndex + 1) % WindowCapacity;
            if (_sampleCount < WindowCapacity)
            {
                _sampleCount++;
            }

            _totalFrames++;
            if (frameDurationMs > targetBudgetMs * 1.65)
            {
                _droppedFrames++;
            }
        }
    }

    public PerformanceTelemetrySnapshot CaptureSnapshot(
        string gpuAdapterDescription,
        bool isHardwareAccelerated,
        int targetFps,
        bool isBatteryMode30Fps,
        IReadOnlyList<OutputSurfaceTelemetry> activeOutputs)
    {
        double avgMs = 0.0;
        double p95Ms = 0.0;
        double p99Ms = 0.0;
        long totalFrames;
        long droppedFrames;
        double cpuPercent;

        lock (_gate)
        {
            totalFrames = _totalFrames;
            droppedFrames = _droppedFrames;

            if (_sampleCount > 0)
            {
                double[] copy = new double[_sampleCount];
                for (int i = 0; i < _sampleCount; i++)
                {
                    copy[i] = _frameTimesMs[i];
                }

                Array.Sort(copy);
                avgMs = Math.Round(copy.Average(), 3);
                p95Ms = Math.Round(copy[Math.Clamp((int)Math.Floor((_sampleCount - 1) * 0.95), 0, _sampleCount - 1)], 3);
                p99Ms = Math.Round(copy[Math.Clamp((int)Math.Floor((_sampleCount - 1) * 0.99), 0, _sampleCount - 1)], 3);
            }

            long nowTicks = Stopwatch.GetTimestamp();
            double wallElapsedSec = (double)(nowTicks - _lastCpuWallTicks) / Stopwatch.Frequency;
            if (wallElapsedSec >= 0.25)
            {
                _currentProcess.Refresh();
                TimeSpan currentCpu = _currentProcess.TotalProcessorTime;
                double cpuDeltaSec = (currentCpu - _lastCpuTotalTime).TotalSeconds;
                _cachedCpuPercent = Math.Clamp((cpuDeltaSec / (wallElapsedSec * Math.Max(1, Environment.ProcessorCount))) * 100.0, 0.0, 100.0);
                _lastCpuTotalTime = currentCpu;
                _lastCpuWallTicks = nowTicks;
            }
            cpuPercent = Math.Round(_cachedCpuPercent, 2);
        }

        double workingSetMb = Math.Round(Environment.WorkingSet / (1024.0 * 1024.0), 2);

        return new PerformanceTelemetrySnapshot(
            GpuAdapterDescription: gpuAdapterDescription,
            IsHardwareAccelerated: isHardwareAccelerated,
            TargetFps: targetFps,
            IsBatteryMode30Fps: isBatteryMode30Fps,
            EnabledOutputCount: activeOutputs.Count,
            TotalRenderedFrames: totalFrames,
            DroppedFrameCount: droppedFrames,
            AverageFrameTimeMs: avgMs,
            P95FrameTimeMs: p95Ms,
            P99FrameTimeMs: p99Ms,
            ProcessCpuPercent: cpuPercent,
            WorkingSetMegabytes: workingSetMb,
            ActiveOutputs: activeOutputs);
    }
}
