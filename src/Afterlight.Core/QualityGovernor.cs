namespace Afterlight.Core;

public enum QualityTier
{
    Low = 0,
    Balanced = 1,
    High = 2,
    Ultra = 3
}

/// <summary>
/// Adaptive LOD quality governor (§3.7):
/// Auto mode watches 2s p95 frame time (>14ms x2 -> step down; <9ms for 10s -> step up).
/// </summary>
public sealed class QualityGovernor
{
    private QualityTier _currentTier = QualityTier.High;
    private QualityTier? _manualOverride;
    private int _consecutiveSlowWindows;
    private double _fastAccumulatedSeconds;

    public QualityTier ActiveTier => _manualOverride ?? _currentTier;
    public bool IsAuto => _manualOverride is null;

    public void SetManualOverride(QualityTier? tier) => _manualOverride = tier;

    public float BloomBufferScale => ActiveTier switch
    {
        QualityTier.Ultra => 0.50f,
        QualityTier.High => 0.50f,
        QualityTier.Balanced => 0.35f,
        _ => 0.25f
    };

    public float ParticleDensityScale => ActiveTier switch
    {
        QualityTier.Ultra => 1.0f,
        QualityTier.High => 0.85f,
        QualityTier.Balanced => 0.60f,
        _ => 0.35f
    };

    public bool EnableHalationAndCa => ActiveTier >= QualityTier.Balanced;

    public void ReportWindow(double p95FrameTimeMs, double windowDurationSeconds = 2.0)
    {
        if (_manualOverride is not null) return;

        if (p95FrameTimeMs > 14.0)
        {
            _fastAccumulatedSeconds = 0.0;
            _consecutiveSlowWindows++;
            if (_consecutiveSlowWindows >= 2 && _currentTier > QualityTier.Low)
            {
                _currentTier--;
                _consecutiveSlowWindows = 0;
            }
        }
        else if (p95FrameTimeMs < 9.0)
        {
            _consecutiveSlowWindows = 0;
            _fastAccumulatedSeconds += windowDurationSeconds;
            if (_fastAccumulatedSeconds >= 10.0 && _currentTier < QualityTier.Ultra)
            {
                _currentTier++;
                _fastAccumulatedSeconds = 0.0;
            }
        }
        else
        {
            _consecutiveSlowWindows = 0;
            _fastAccumulatedSeconds = 0.0;
        }
    }
}
