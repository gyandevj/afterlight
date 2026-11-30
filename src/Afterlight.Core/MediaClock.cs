using System.Diagnostics;

namespace Afterlight.Core;

public enum ClockReliability
{
    Authoritative,
    OfflineDemo,
    UnreliableTimeline,
    AwaitingResync
}

public readonly record struct MediaClockSnapshot(
    string TrackId,
    double RawPositionSeconds,
    double EffectiveLyricTimeSeconds,
    double DurationSeconds,
    bool IsPaused,
    double PlaybackRate,
    double TimingNudgeSeconds,
    ClockReliability Reliability);

/// <summary>
/// Thread-safe monotonic media clock kept outside the UI thread.
/// Anchors authoritative player timeline positions against a monotonic stopwatch,
/// freezes cleanly on pause/buffering, snaps on seeks, gently decays minor drift,
/// and applies timing nudge (positive nudge = "Later", i.e. lyrics light later).
/// </summary>
public sealed class MediaClock
{
    public const double SeekSnapThresholdSeconds = 0.32;
    public const double DriftIgnoreThresholdSeconds = 0.015;
    public const double DriftHalfLifeSeconds = 0.25;
    public const double MaxSampleAgeCompensationSeconds = 2.5;

    private readonly object _gate = new();
    private readonly Func<long> _getTicks;
    private readonly double _tickFrequency;
    private readonly Func<DateTimeOffset> _getUtcNow;

    private string _trackId = string.Empty;
    private double _anchorPositionSeconds;
    private long _anchorTicks;
    private double _durationSeconds;
    private double _playbackRate = 1.0;
    private bool _isPaused = true;
    private bool _isLooping;
    private double _driftOffsetSeconds;
    private long _driftAnchorTicks;
    private double _timingNudgeSeconds;
    private DateTimeOffset _lastAuthoritativeUtc = DateTimeOffset.MinValue;
    private ClockReliability _reliability = ClockReliability.OfflineDemo;

    public MediaClock(
        Func<long>? getMonotonicTicks = null,
        long? tickFrequency = null,
        Func<DateTimeOffset>? getUtcNow = null)
    {
        _getTicks = getMonotonicTicks ?? Stopwatch.GetTimestamp;
        _tickFrequency = tickFrequency ?? Stopwatch.Frequency;
        _getUtcNow = getUtcNow ?? (() => DateTimeOffset.UtcNow);
        _anchorTicks = _getTicks();
        _driftAnchorTicks = _anchorTicks;
    }

    public double TimingNudgeSeconds
    {
        get { lock (_gate) return _timingNudgeSeconds; }
        set
        {
            double clamped = Math.Clamp(Math.Round(value * 10.0) / 10.0, -1.0, 1.0);
            lock (_gate) _timingNudgeSeconds = clamped;
        }
    }

    public bool IsLooping
    {
        get { lock (_gate) return _isLooping; }
        set { lock (_gate) _isLooping = value; }
    }

    public void ResetTimingNudge() => TimingNudgeSeconds = 0.0;

    public void StartDemo(string trackId, double durationSeconds, double initialPositionSeconds = 0.0, bool paused = false, bool loop = true)
    {
        lock (_gate)
        {
            long nowTicks = _getTicks();
            _trackId = trackId;
            _durationSeconds = Math.Max(0.0, durationSeconds);
            _anchorPositionSeconds = ClampPosition(initialPositionSeconds, _durationSeconds, loop);
            _anchorTicks = nowTicks;
            _playbackRate = 1.0;
            _isPaused = paused;
            _isLooping = loop;
            _driftOffsetSeconds = 0.0;
            _driftAnchorTicks = nowTicks;
            _lastAuthoritativeUtc = DateTimeOffset.MinValue;
            _reliability = ClockReliability.OfflineDemo;
        }
    }

    /// <summary>
    /// Reconciles an incoming timeline update from GSMTC or local audio playback.
    /// Rejects NaN/negative/stale samples, compensates sample age once, freezes on pause/buffering,
    /// snaps on track change or seeks, and blends minor drift smoothly.
    /// </summary>
    public bool TryApplyTimelineSample(
        string trackId,
        double reportedPositionSeconds,
        DateTimeOffset lastUpdatedUtc,
        double durationSeconds,
        bool isPlaying,
        double playbackRate = 1.0,
        bool isBuffering = false)
    {
        if (string.IsNullOrWhiteSpace(trackId) ||
            double.IsNaN(reportedPositionSeconds) ||
            double.IsInfinity(reportedPositionSeconds) ||
            reportedPositionSeconds < -0.5)
        {
            lock (_gate)
            {
                _reliability = ClockReliability.UnreliableTimeline;
            }
            return false;
        }

        if (double.IsNaN(playbackRate) || double.IsInfinity(playbackRate) || playbackRate < 0.0 || playbackRate > 8.0)
        {
            playbackRate = 1.0;
        }

        lock (_gate)
        {
            long nowTicks = _getTicks();
            bool trackChanged = !string.Equals(_trackId, trackId, StringComparison.Ordinal);

            if (!trackChanged && lastUpdatedUtc != DateTimeOffset.MinValue && lastUpdatedUtc < _lastAuthoritativeUtc - TimeSpan.FromMilliseconds(50))
            {
                // Reject out-of-order stale sample from an older event dispatch.
                return false;
            }

            double sanitizedDuration = double.IsFinite(durationSeconds) && durationSeconds > 0.0 ? durationSeconds : _durationSeconds;
            bool effectivelyPaused = !isPlaying || isBuffering || playbackRate <= 0.0001;

            double ageSeconds = 0.0;
            if (!effectivelyPaused && lastUpdatedUtc != DateTimeOffset.MinValue)
            {
                double rawAge = (_getUtcNow() - lastUpdatedUtc).TotalSeconds;
                if (rawAge > 0.0)
                {
                    ageSeconds = Math.Min(rawAge, MaxSampleAgeCompensationSeconds);
                }
            }

            double authoritativeNow = Math.Max(0.0, reportedPositionSeconds) + (effectivelyPaused ? 0.0 : ageSeconds * playbackRate);
            if (sanitizedDuration > 0.0)
            {
                authoritativeNow = Math.Min(authoritativeNow, sanitizedDuration);
            }

            if (trackChanged)
            {
                _trackId = trackId;
                _timingNudgeSeconds = 0.0;
                _isLooping = false;
                _anchorPositionSeconds = authoritativeNow;
                _anchorTicks = nowTicks;
                _driftOffsetSeconds = 0.0;
                _driftAnchorTicks = nowTicks;
            }
            else
            {
                double currentRendered = ComputeRawPositionLocked(nowTicks);
                double delta = currentRendered - authoritativeNow;

                _anchorPositionSeconds = authoritativeNow;
                _anchorTicks = nowTicks;

                if (effectivelyPaused || Math.Abs(delta) >= SeekSnapThresholdSeconds || _reliability == ClockReliability.AwaitingResync)
                {
                    // Snap cleanly on seeks, pause transitions, or post-sleep wake.
                    _driftOffsetSeconds = 0.0;
                    _driftAnchorTicks = nowTicks;
                }
                else if (Math.Abs(delta) > DriftIgnoreThresholdSeconds)
                {
                    // Preserve visual continuity and decay the small error smoothly.
                    _driftOffsetSeconds = delta;
                    _driftAnchorTicks = nowTicks;
                }
            }

            _durationSeconds = sanitizedDuration;
            _playbackRate = effectivelyPaused ? 0.0 : playbackRate;
            _isPaused = effectivelyPaused;
            if (lastUpdatedUtc != DateTimeOffset.MinValue)
            {
                _lastAuthoritativeUtc = lastUpdatedUtc;
            }
            _reliability = ClockReliability.Authoritative;
            return true;
        }
    }

    public void Seek(double positionSeconds)
    {
        lock (_gate)
        {
            long nowTicks = _getTicks();
            _anchorPositionSeconds = ClampPosition(positionSeconds, _durationSeconds, _isLooping);
            _anchorTicks = nowTicks;
            _driftOffsetSeconds = 0.0;
            _driftAnchorTicks = nowTicks;
        }
    }

    public void SetPaused(bool paused)
    {
        lock (_gate)
        {
            if (_isPaused == paused)
            {
                return;
            }

            long nowTicks = _getTicks();
            double current = ComputeRawPositionLocked(nowTicks);
            _anchorPositionSeconds = current;
            _anchorTicks = nowTicks;
            _driftOffsetSeconds = 0.0;
            _driftAnchorTicks = nowTicks;
            _isPaused = paused;
            if (!paused && _playbackRate <= 0.0001)
            {
                _playbackRate = 1.0;
            }
        }
    }

    public void MarkWakeFromSleep()
    {
        lock (_gate)
        {
            long nowTicks = _getTicks();
            // Freeze at the last known position rather than leaping across wall-clock sleep duration.
            _anchorTicks = nowTicks;
            _driftOffsetSeconds = 0.0;
            _driftAnchorTicks = nowTicks;
            if (_reliability == ClockReliability.Authoritative)
            {
                _reliability = ClockReliability.AwaitingResync;
            }
        }
    }

    public MediaClockSnapshot Sample()
    {
        lock (_gate)
        {
            long nowTicks = _getTicks();
            double rawPos = ComputeRawPositionLocked(nowTicks);
            // Positive nudge ("Later") delays lyric cues relative to audio: effective lyric clock is rawPos - nudge.
            double effectivePos = rawPos - _timingNudgeSeconds;
            if (_isLooping && _durationSeconds > 0.0)
            {
                effectivePos %= _durationSeconds;
                if (effectivePos < 0.0)
                {
                    effectivePos += _durationSeconds;
                }
            }
            else
            {
                effectivePos = Math.Max(0.0, effectivePos);
                if (_durationSeconds > 0.0)
                {
                    effectivePos = Math.Min(effectivePos, _durationSeconds);
                }
            }

            return new MediaClockSnapshot(
                _trackId,
                rawPos,
                effectivePos,
                _durationSeconds,
                _isPaused,
                _isPaused ? 0.0 : _playbackRate,
                _timingNudgeSeconds,
                _reliability);
        }
    }

    private double ComputeRawPositionLocked(long nowTicks)
    {
        double pos = _anchorPositionSeconds;
        if (!_isPaused && _playbackRate > 0.0)
        {
            double elapsed = Math.Max(0.0, (nowTicks - _anchorTicks) / _tickFrequency);
            pos += elapsed * _playbackRate;
        }

        if (Math.Abs(_driftOffsetSeconds) > 0.0005 && !_isPaused)
        {
            double driftAge = Math.Max(0.0, (nowTicks - _driftAnchorTicks) / _tickFrequency);
            double decay = Math.Pow(0.5, driftAge / DriftHalfLifeSeconds);
            pos += _driftOffsetSeconds * decay;
        }

        return ClampPosition(pos, _durationSeconds, _isLooping);
    }

    private static double ClampPosition(double position, double duration, bool loop)
    {
        if (loop && duration > 0.0)
        {
            double wrapped = position % duration;
            return wrapped < 0.0 ? wrapped + duration : wrapped;
        }

        double clamped = Math.Max(0.0, position);
        if (duration > 0.0)
        {
            clamped = Math.Min(clamped, duration);
        }
        return clamped;
    }
}
