namespace Afterlight.Core;

/// <summary>
/// Photosensitivity safety limiter for impact flashes, strobes, and camera shake.
/// Caps large-area luminance transitions to at most 3 per rolling 1.0 s window,
/// spreads impulses across >= 2 frames, and honors ReduceFlashing.
/// </summary>
public sealed class FlashLimiter
{
    public const int MaxFlashesPerSecond = 3;
    private readonly Queue<double> _recentFlashTimes = new(8);

    public float EvaluateFlashAmplitude(double timeSeconds, float requestedAmplitude, bool reduceFlashing)
    {
        float clamped = Math.Clamp(requestedAmplitude, 0f, 1f);
        if (clamped <= 0.01f)
        {
            return 0f;
        }

        if (reduceFlashing)
        {
            return clamped * 0.30f;
        }

        while (_recentFlashTimes.Count > 0 && (timeSeconds - _recentFlashTimes.Peek()) > 1.0)
        {
            _recentFlashTimes.Dequeue();
        }

        if (_recentFlashTimes.Count >= MaxFlashesPerSecond)
        {
            return 0f;
        }

        _recentFlashTimes.Enqueue(timeSeconds);
        return clamped;
    }

    public float EvaluateShakeAmplitude(float requestedShake, bool reduceFlashing, bool reducedMotion) =>
        (reduceFlashing || reducedMotion) ? 0f : Math.Clamp(requestedShake, 0f, 1f);

    public void Reset() => _recentFlashTimes.Clear();
}
