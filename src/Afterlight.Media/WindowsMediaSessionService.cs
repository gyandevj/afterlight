using Afterlight.Core;
using Afterlight.Display;
using Windows.Media.Control;
using Windows.Storage.Streams;

namespace Afterlight.Media;

public enum MediaPlaybackState
{
    Closed,
    Stopped,
    Paused,
    Playing,
    Buffering
}

public enum StudioMediaStatusKind
{
    Demo,
    Live,
    Paused,
    LookingUpLyrics,
    NoTiming,
    UnavailableTimeline
}

public enum KnownMusicServiceKind
{
    Other,
    Spotify,
    AppleMusic,
    Tidal,
    MusicBee,
    Foobar2000,
    Vlc,
    Browser
}

public sealed record MediaTransportCapabilities(
    bool CanPlay,
    bool CanPause,
    bool CanSkipNext,
    bool CanSkipPrevious,
    bool CanSeek);

public sealed record MediaSessionSnapshot(
    string SessionAppId,
    string DisplaySourceName,
    KnownMusicServiceKind ServiceKind,
    string Title,
    string Artist,
    string Album,
    MediaPlaybackState PlaybackState,
    double ReportedPositionSeconds,
    double DurationSeconds,
    DateTimeOffset TimelineLastUpdatedUtc,
    double PlaybackRate,
    MediaTransportCapabilities Capabilities,
    byte[]? ThumbnailBytes = null,
    bool ForceUnreliableTimeline = false);

public sealed record DedicatedMusicServicePopoverStatus(
    KnownMusicServiceKind Service,
    bool IsDetected,
    bool IsSelected,
    bool IsPinned,
    MediaPlaybackState PlaybackState,
    string TrackTitle,
    string Artist,
    bool HasReliableTimeline,
    double TimingNudgeSeconds,
    string TimingNudgeSignExplanation);

/// <summary>
/// Injectable Windows media-session abstraction enabling deterministic unit tests of mid-track startup,
/// source priority, rapid track skips, pause/seek, and remote/frozen timeline detection,
/// backed in production by <see cref="WindowsGsmtcSessionProvider"/>.
/// </summary>
public interface IMediaSessionProvider : IDisposable
{
    event EventHandler? SessionsUpdated;

    Task<IReadOnlyList<MediaSessionSnapshot>> GetSessionsAsync(CancellationToken cancellationToken = default);

    Task<bool> TryPlayAsync(string sessionAppId);
    Task<bool> TryPauseAsync(string sessionAppId);
    Task<bool> TryTogglePlayPauseAsync(string sessionAppId);
    Task<bool> TrySkipNextAsync(string sessionAppId);
    Task<bool> TrySkipPreviousAsync(string sessionAppId);
    Task<bool> TrySeekToAsync(string sessionAppId, double positionSeconds);
}

/// <summary>
/// Real WinRT <see cref="GlobalSystemMediaTransportControlsSessionManager"/> provider subscribing to
/// session-list, media-properties, playback-info, and timeline changes on Windows 10/11.
/// </summary>
public sealed class WindowsGsmtcSessionProvider : IMediaSessionProvider
{
    private readonly object _gate = new();
    private GlobalSystemMediaTransportControlsSessionManager? _manager;
    private readonly List<GlobalSystemMediaTransportControlsSession> _subscribedSessions = [];
    private bool _disposed;

    public event EventHandler? SessionsUpdated;

    public async Task<IReadOnlyList<MediaSessionSnapshot>> GetSessionsAsync(CancellationToken cancellationToken = default)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        GlobalSystemMediaTransportControlsSessionManager? manager = await EnsureManagerAsync().ConfigureAwait(false);
        if (manager is null)
        {
            return [];
        }

        IReadOnlyList<GlobalSystemMediaTransportControlsSession> sessions;
        try
        {
            sessions = manager.GetSessions();
        }
        catch
        {
            return [];
        }

        RebindSessionEvents(sessions);

        var snapshots = new List<MediaSessionSnapshot>(sessions.Count);
        foreach (GlobalSystemMediaTransportControlsSession session in sessions)
        {
            cancellationToken.ThrowIfCancellationRequested();
            MediaSessionSnapshot? snap = await ReadSessionSnapshotAsync(session, cancellationToken).ConfigureAwait(false);
            if (snap is not null)
            {
                snapshots.Add(snap);
            }
        }

        return snapshots;
    }

    public async Task<bool> TryPlayAsync(string sessionAppId) =>
        await InvokeTransportAsync(sessionAppId, static s => s.TryPlayAsync().AsTask()).ConfigureAwait(false);

    public async Task<bool> TryPauseAsync(string sessionAppId) =>
        await InvokeTransportAsync(sessionAppId, static s => s.TryPauseAsync().AsTask()).ConfigureAwait(false);

    public async Task<bool> TryTogglePlayPauseAsync(string sessionAppId) =>
        await InvokeTransportAsync(sessionAppId, static s => s.TryTogglePlayPauseAsync().AsTask()).ConfigureAwait(false);

    public async Task<bool> TrySkipNextAsync(string sessionAppId) =>
        await InvokeTransportAsync(sessionAppId, static s => s.TrySkipNextAsync().AsTask()).ConfigureAwait(false);

    public async Task<bool> TrySkipPreviousAsync(string sessionAppId) =>
        await InvokeTransportAsync(sessionAppId, static s => s.TrySkipPreviousAsync().AsTask()).ConfigureAwait(false);

    public async Task<bool> TrySeekToAsync(string sessionAppId, double positionSeconds)
    {
        long ticks = TimeSpan.FromSeconds(Math.Max(0.0, positionSeconds)).Ticks;
        return await InvokeTransportAsync(sessionAppId, s => s.TryChangePlaybackPositionAsync(ticks).AsTask()).ConfigureAwait(false);
    }

    public void Dispose()
    {
        lock (_gate)
        {
            if (_disposed) return;
            _disposed = true;
            UnsubscribeAllSessionsLocked();
            if (_manager is not null)
            {
                try { _manager.SessionsChanged -= OnManagerSessionsChanged; } catch { }
                _manager = null;
            }
        }
    }

    private async Task<GlobalSystemMediaTransportControlsSessionManager?> EnsureManagerAsync()
    {
        lock (_gate)
        {
            if (_manager is not null)
            {
                return _manager;
            }
        }

        try
        {
            GlobalSystemMediaTransportControlsSessionManager created =
                await GlobalSystemMediaTransportControlsSessionManager.RequestAsync();

            lock (_gate)
            {
                if (_disposed)
                {
                    return null;
                }

                if (_manager is null)
                {
                    _manager = created;
                    _manager.SessionsChanged += OnManagerSessionsChanged;
                }

                return _manager;
            }
        }
        catch
        {
            return null;
        }
    }

    private async Task<bool> InvokeTransportAsync(
        string sessionAppId,
        Func<GlobalSystemMediaTransportControlsSession, Task<bool>> action)
    {
        if (string.IsNullOrWhiteSpace(sessionAppId))
        {
            return false;
        }

        GlobalSystemMediaTransportControlsSessionManager? manager = await EnsureManagerAsync().ConfigureAwait(false);
        if (manager is null)
        {
            return false;
        }

        try
        {
            GlobalSystemMediaTransportControlsSession? target = manager.GetSessions()
                .FirstOrDefault(s => string.Equals(s.SourceAppUserModelId, sessionAppId, StringComparison.OrdinalIgnoreCase));

            return target is not null && await action(target).ConfigureAwait(false);
        }
        catch
        {
            return false;
        }
    }

    private static async Task<MediaSessionSnapshot?> ReadSessionSnapshotAsync(
        GlobalSystemMediaTransportControlsSession session,
        CancellationToken ct)
    {
        try
        {
            string appId = session.SourceAppUserModelId ?? string.Empty;
            if (string.IsNullOrWhiteSpace(appId))
            {
                return null;
            }

            GlobalSystemMediaTransportControlsSessionPlaybackInfo? playbackInfo = session.GetPlaybackInfo();
            GlobalSystemMediaTransportControlsSessionTimelineProperties? timeline = session.GetTimelineProperties();
            GlobalSystemMediaTransportControlsSessionMediaProperties? mediaProps =
                await session.TryGetMediaPropertiesAsync();

            ct.ThrowIfCancellationRequested();

            byte[]? thumbBytes = null;
            if (mediaProps?.Thumbnail is not null)
            {
                thumbBytes = await TryReadThumbnailBytesAsync(mediaProps.Thumbnail).ConfigureAwait(false);
            }

            MediaPlaybackState state = playbackInfo?.PlaybackStatus switch
            {
                GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing => MediaPlaybackState.Playing,
                GlobalSystemMediaTransportControlsSessionPlaybackStatus.Paused => MediaPlaybackState.Paused,
                GlobalSystemMediaTransportControlsSessionPlaybackStatus.Changing => MediaPlaybackState.Buffering,
                GlobalSystemMediaTransportControlsSessionPlaybackStatus.Stopped => MediaPlaybackState.Stopped,
                _ => MediaPlaybackState.Closed
            };

            var controls = playbackInfo?.Controls;
            var capabilities = new MediaTransportCapabilities(
                CanPlay: controls?.IsPlayEnabled ?? false,
                CanPause: controls?.IsPauseEnabled ?? false,
                CanSkipNext: controls?.IsNextEnabled ?? false,
                CanSkipPrevious: controls?.IsPreviousEnabled ?? false,
                CanSeek: controls?.IsPlaybackPositionEnabled ?? false);

            double durationSec = timeline is not null
                ? Math.Max(0.0, (timeline.EndTime - timeline.StartTime).TotalSeconds)
                : 0.0;

            double posSec = timeline is not null
                ? Math.Max(0.0, (timeline.Position - timeline.StartTime).TotalSeconds)
                : 0.0;

            DateTimeOffset lastUpdated = timeline?.LastUpdatedTime ?? DateTimeOffset.MinValue;
            double rate = playbackInfo?.PlaybackRate ?? 1.0;

            (KnownMusicServiceKind serviceKind, string friendlySource) = WindowsMediaSessionService.ClassifyAppId(appId);

            return new MediaSessionSnapshot(
                SessionAppId: appId,
                DisplaySourceName: friendlySource,
                ServiceKind: serviceKind,
                Title: mediaProps?.Title?.Trim() ?? string.Empty,
                Artist: mediaProps?.Artist?.Trim() ?? string.Empty,
                Album: mediaProps?.AlbumTitle?.Trim() ?? string.Empty,
                PlaybackState: state,
                ReportedPositionSeconds: posSec,
                DurationSeconds: durationSec,
                TimelineLastUpdatedUtc: lastUpdated,
                PlaybackRate: rate,
                Capabilities: capabilities,
                ThumbnailBytes: thumbBytes);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch
        {
            return null;
        }
    }

    private static async Task<byte[]?> TryReadThumbnailBytesAsync(IRandomAccessStreamReference thumbnailRef)
    {
        try
        {
            using IRandomAccessStreamWithContentType stream = await thumbnailRef.OpenReadAsync();
            if (stream.Size == 0 || stream.Size > 8 * 1024 * 1024)
            {
                return null;
            }

            uint count = (uint)stream.Size;
            using var reader = new DataReader(stream);
            uint loaded = await reader.LoadAsync(count);
            if (loaded == 0)
            {
                return null;
            }

            byte[] bytes = new byte[loaded];
            reader.ReadBytes(bytes);
            return bytes;
        }
        catch
        {
            return null;
        }
    }

    private void RebindSessionEvents(IReadOnlyList<GlobalSystemMediaTransportControlsSession> sessions)
    {
        lock (_gate)
        {
            if (_disposed) return;
            UnsubscribeAllSessionsLocked();

            foreach (GlobalSystemMediaTransportControlsSession s in sessions)
            {
                try
                {
                    s.MediaPropertiesChanged += OnSessionSubPropertyChanged;
                    s.PlaybackInfoChanged += OnSessionSubPropertyChanged;
                    s.TimelinePropertiesChanged += OnSessionSubPropertyChanged;
                    _subscribedSessions.Add(s);
                }
                catch
                {
                    // Ignore transient COM session teardown races.
                }
            }
        }
    }

    private void UnsubscribeAllSessionsLocked()
    {
        foreach (GlobalSystemMediaTransportControlsSession s in _subscribedSessions)
        {
            try
            {
                s.MediaPropertiesChanged -= OnSessionSubPropertyChanged;
                s.PlaybackInfoChanged -= OnSessionSubPropertyChanged;
                s.TimelinePropertiesChanged -= OnSessionSubPropertyChanged;
            }
            catch
            {
                // Ignore.
            }
        }
        _subscribedSessions.Clear();
    }

    private void OnManagerSessionsChanged(GlobalSystemMediaTransportControlsSessionManager sender, SessionsChangedEventArgs args) =>
        SessionsUpdated?.Invoke(this, EventArgs.Empty);

    private void OnSessionSubPropertyChanged(GlobalSystemMediaTransportControlsSession sender, object args) =>
        SessionsUpdated?.Invoke(this, EventArgs.Empty);
}

/// <summary>
/// Orchestrates GSMTC media session discovery, source pinning &amp; music-app prioritization,
/// Spotify &amp; Apple Music dedicated popover states, mid-track monotonic <see cref="MediaClock"/> anchoring,
/// transient <c>-1.0..+1.0s</c> timing nudge, unreliable/remote timeline detection (never silently substituting
/// demo lyrics in Live mode!), and automatic <see cref="LyricResolver"/> + <see cref="DemoAudioController"/> coordination.
/// </summary>
public sealed class WindowsMediaSessionService : IDisposable
{
    public const string TimingNudgeSignConventionText = "Later (+) lights words later; Earlier (-) lights words earlier.";
    public const double NudgeStepSeconds = 0.1;

    private readonly object _gate = new();
    private readonly IMediaSessionProvider _sessionProvider;
    private readonly UserSettingsStore _settingsStore;
    private readonly MediaClock _clock;
    private readonly LyricResolver _lyricResolver;
    private readonly DemoAudioController? _demoAudio;
    private readonly Func<DateTimeOffset> _getUtcNow;

    private List<MediaSessionSnapshot> _availableSessions = [];
    private MediaSessionSnapshot? _selectedSession;
    private string _lastLiveTrackIdentityKey = string.Empty;
    private bool _isDemoMode = true;
    private bool _isLookingUpLyrics;
    private bool _isSelectedTimelineReliable = true;
    private LyricDocument _demoDocument = DemoFixture.CreateDemoDocument();
    private LyricResolutionResult? _latestLiveLyricResult;
    private bool _disposed;

    public WindowsMediaSessionService(
        IMediaSessionProvider sessionProvider,
        UserSettingsStore settingsStore,
        MediaClock clock,
        LyricResolver lyricResolver,
        DemoAudioController? demoAudioController = null,
        Func<DateTimeOffset>? getUtcNow = null)
    {
        ArgumentNullException.ThrowIfNull(sessionProvider);
        ArgumentNullException.ThrowIfNull(settingsStore);
        ArgumentNullException.ThrowIfNull(clock);
        ArgumentNullException.ThrowIfNull(lyricResolver);

        _sessionProvider = sessionProvider;
        _settingsStore = settingsStore;
        _clock = clock;
        _lyricResolver = lyricResolver;
        _demoAudio = demoAudioController;
        _getUtcNow = getUtcNow ?? (() => DateTimeOffset.UtcNow);

        _sessionProvider.SessionsUpdated += OnProviderSessionsUpdated;
        _lyricResolver.ResultChanged += OnLyricResolverResultChanged;
    }

    public event EventHandler? StateChanged;

    public MediaClock Clock => _clock;

    public LyricResolver Lyrics => _lyricResolver;

    public bool IsDemoMode
    {
        get { lock (_gate) return _isDemoMode; }
    }

    public IReadOnlyList<MediaSessionSnapshot> AvailableSessions
    {
        get { lock (_gate) return _availableSessions.ToArray(); }
    }

    public MediaSessionSnapshot? SelectedSession
    {
        get { lock (_gate) return _selectedSession; }
    }

    public double TimingNudgeSeconds => _clock.TimingNudgeSeconds;

    /// <summary>
    /// Returns the active lyric document for rendering.
    /// Strictly returns <c>null</c> in Live mode when lyrics are unresolved or timeline is unreliable —
    /// NEVER silently substitutes demo lyrics during Live playback!
    /// </summary>
    public LyricDocument? ActiveLyricDocument
    {
        get
        {
            lock (_gate)
            {
                if (_isDemoMode)
                {
                    return _demoDocument;
                }

                if (!_isSelectedTimelineReliable)
                {
                    return null;
                }

                return _latestLiveLyricResult?.Document;
            }
        }
    }

    public StudioMediaStatusKind StudioStatus
    {
        get
        {
            lock (_gate)
            {
                if (_isDemoMode || _selectedSession is null)
                {
                    return StudioMediaStatusKind.Demo;
                }

                if (!_isSelectedTimelineReliable)
                {
                    return StudioMediaStatusKind.UnavailableTimeline;
                }

                if (_isLookingUpLyrics)
                {
                    return StudioMediaStatusKind.LookingUpLyrics;
                }

                if (_latestLiveLyricResult is null ||
                    _latestLiveLyricResult.Precision is TimingPrecision.None or TimingPrecision.PlainText)
                {
                    return StudioMediaStatusKind.NoTiming;
                }

                if (_selectedSession.PlaybackState != MediaPlaybackState.Playing)
                {
                    return StudioMediaStatusKind.Paused;
                }

                return StudioMediaStatusKind.Live;
            }
        }
    }

    public DedicatedMusicServicePopoverStatus GetSpotifyStatus() =>
        BuildDedicatedServiceStatus(KnownMusicServiceKind.Spotify);

    public DedicatedMusicServicePopoverStatus GetAppleMusicStatus() =>
        BuildDedicatedServiceStatus(KnownMusicServiceKind.AppleMusic);

    public void SwitchToDemoMode(double initialPositionSeconds = 0.0, bool paused = false)
    {
        lock (_gate)
        {
            _isDemoMode = true;
            _selectedSession = null;
            _lastLiveTrackIdentityKey = string.Empty;
            _isLookingUpLyrics = false;
            _isSelectedTimelineReliable = true;
            _clock.ResetTimingNudge();
        }

        if (_demoAudio is not null)
        {
            _demoAudio.SetExternalSessionActive(false);
            _demoAudio.StartDemo(initialPositionSeconds, paused);
        }
        else
        {
            _clock.StartDemo(DemoFixture.DemoTrackId, DemoFixture.DemoDurationSeconds, initialPositionSeconds, paused, loop: true);
        }

        StateChanged?.Invoke(this, EventArgs.Empty);
    }

    public async Task PinSourceAsync(string? sessionAppId, CancellationToken cancellationToken = default)
    {
        AfterlightUserSettings settings = _settingsStore.Load();
        settings.PinnedMediaSourceAppId = string.IsNullOrWhiteSpace(sessionAppId) ? null : sessionAppId.Trim();
        _settingsStore.Save(settings);

        await RefreshSessionsAsync(cancellationToken).ConfigureAwait(false);
    }

    public void SetTimingNudge(double seconds)
    {
        _clock.TimingNudgeSeconds = seconds;
        StateChanged?.Invoke(this, EventArgs.Empty);
    }

    public void NudgeEarlier() => SetTimingNudge(_clock.TimingNudgeSeconds - NudgeStepSeconds);

    public void NudgeLater() => SetTimingNudge(_clock.TimingNudgeSeconds + NudgeStepSeconds);

    public void ResetTimingNudge() => SetTimingNudge(0.0);

    public async Task<bool> PlayAsync()
    {
        MediaSessionSnapshot? session = SelectedSession;
        if (IsDemoMode || session is null)
        {
            _demoAudio?.Resume();
            _clock.SetPaused(false);
            StateChanged?.Invoke(this, EventArgs.Empty);
            return true;
        }

        if (!session.Capabilities.CanPlay)
        {
            return false;
        }

        bool ok = await _sessionProvider.TryPlayAsync(session.SessionAppId).ConfigureAwait(false);
        if (ok)
        {
            _clock.SetPaused(false);
            StateChanged?.Invoke(this, EventArgs.Empty);
        }
        return ok;
    }

    public async Task<bool> PauseAsync()
    {
        MediaSessionSnapshot? session = SelectedSession;
        if (IsDemoMode || session is null)
        {
            _demoAudio?.Pause();
            _clock.SetPaused(true);
            StateChanged?.Invoke(this, EventArgs.Empty);
            return true;
        }

        if (!session.Capabilities.CanPause)
        {
            return false;
        }

        bool ok = await _sessionProvider.TryPauseAsync(session.SessionAppId).ConfigureAwait(false);
        if (ok)
        {
            _clock.SetPaused(true);
            StateChanged?.Invoke(this, EventArgs.Empty);
        }
        return ok;
    }

    public async Task<bool> SkipNextAsync()
    {
        MediaSessionSnapshot? session = SelectedSession;
        return !IsDemoMode &&
               session is { Capabilities.CanSkipNext: true } &&
               await _sessionProvider.TrySkipNextAsync(session.SessionAppId).ConfigureAwait(false);
    }

    public async Task<bool> SkipPreviousAsync()
    {
        MediaSessionSnapshot? session = SelectedSession;
        return !IsDemoMode &&
               session is { Capabilities.CanSkipPrevious: true } &&
               await _sessionProvider.TrySkipPreviousAsync(session.SessionAppId).ConfigureAwait(false);
    }

    public Task<bool> Rewind15SecondsAsync() => SeekRelativeAsync(-15.0);

    public Task<bool> FastForward15SecondsAsync() => SeekRelativeAsync(+15.0);

    public async Task<bool> SeekRelativeAsync(double deltaSeconds)
    {
        MediaClockSnapshot snap = _clock.Sample();
        double target = snap.DurationSeconds > 0
            ? Math.Clamp(snap.RawPositionSeconds + deltaSeconds, 0.0, snap.DurationSeconds)
            : Math.Max(0.0, snap.RawPositionSeconds + deltaSeconds);

        return await SeekToAsync(target).ConfigureAwait(false);
    }

    public async Task<bool> SeekToAsync(double positionSeconds)
    {
        MediaSessionSnapshot? session = SelectedSession;
        if (IsDemoMode || session is null)
        {
            _demoAudio?.Seek(positionSeconds);
            _clock.Seek(positionSeconds);
            StateChanged?.Invoke(this, EventArgs.Empty);
            return true;
        }

        if (!session.Capabilities.CanSeek)
        {
            return false;
        }

        bool ok = await _sessionProvider.TrySeekToAsync(session.SessionAppId, positionSeconds).ConfigureAwait(false);
        if (ok)
        {
            _clock.Seek(positionSeconds);
            StateChanged?.Invoke(this, EventArgs.Empty);
        }
        return ok;
    }

    /// <summary>
    /// Refreshes sessions from <see cref="IMediaSessionProvider"/>, selects the best session according to
    /// Pinned &gt; Playing Known Music App &gt; Compatible Session priority, updates <see cref="MediaClock"/>,
    /// and resolves lyrics when the live track changes.
    /// </summary>
    public async Task RefreshSessionsAsync(CancellationToken cancellationToken = default)
    {
        IReadOnlyList<MediaSessionSnapshot> discovered = await _sessionProvider.GetSessionsAsync(cancellationToken).ConfigureAwait(false);
        AfterlightUserSettings settings = _settingsStore.Load();

        MediaSessionSnapshot? chosen = SelectBestSession(discovered, settings.PinnedMediaSourceAppId);

        TrackQuery? queryToResolve = null;

        lock (_gate)
        {
            _availableSessions = [.. discovered];

            if (chosen is null || string.IsNullOrWhiteSpace(chosen.Title))
            {
                // No usable live media session -> stay in / fall back cleanly to Demo mode when nothing is selected.
                _selectedSession = chosen;
                if (chosen is null)
                {
                    _isDemoMode = true;
                    _lastLiveTrackIdentityKey = string.Empty;
                    _latestLiveLyricResult = null;
                    _isLookingUpLyrics = false;
                }

                _demoAudio?.SetExternalSessionActive(false);
            }
            else
            {
                _isDemoMode = false;
                _selectedSession = chosen;

                // Never duplicate Spotify/external audio with DemoAudioController!
                _demoAudio?.SetExternalSessionActive(true);

                var trackQuery = new TrackQuery(chosen.Title, chosen.Artist, chosen.Album, chosen.DurationSeconds);
                string trackKey = trackQuery.BuildIdentityKey();
                bool trackChanged = !string.Equals(_lastLiveTrackIdentityKey, trackKey, StringComparison.Ordinal);

                if (trackChanged)
                {
                    _lastLiveTrackIdentityKey = trackKey;
                    _latestLiveLyricResult = null;
                    _clock.ResetTimingNudge(); // Reset transient nudge on track change!
                    _isLookingUpLyrics = true;
                    queryToResolve = trackQuery;
                }

                bool timelineReliable = EvaluateTimelineReliability(chosen, _getUtcNow());
                _isSelectedTimelineReliable = timelineReliable;

                if (timelineReliable)
                {
                    bool isPlaying = chosen.PlaybackState == MediaPlaybackState.Playing;
                    bool isBuffering = chosen.PlaybackState == MediaPlaybackState.Buffering;

                    _isSelectedTimelineReliable = _clock.TryApplyTimelineSample(
                        trackId: trackKey,
                        reportedPositionSeconds: chosen.ReportedPositionSeconds,
                        lastUpdatedUtc: chosen.TimelineLastUpdatedUtc,
                        durationSeconds: chosen.DurationSeconds,
                        isPlaying: isPlaying,
                        playbackRate: chosen.PlaybackRate,
                        isBuffering: isBuffering);
                }
                else
                {
                    // Freeze clock and mark unreliable when remote/broken timeline is detected!
                    _clock.TryApplyTimelineSample(
                        trackId: trackKey,
                        reportedPositionSeconds: double.NaN,
                        lastUpdatedUtc: DateTimeOffset.MinValue,
                        durationSeconds: 0,
                        isPlaying: false);
                }
            }
        }

        StateChanged?.Invoke(this, EventArgs.Empty);

        if (queryToResolve is not null)
        {
            LyricResolutionResult result = await _lyricResolver.ResolveForTrackAsync(queryToResolve, cancellationToken).ConfigureAwait(false);
            if (result.Status != LyricLookupStatus.Canceled)
            {
                lock (_gate)
                {
                    if (string.Equals(_lastLiveTrackIdentityKey, result.TrackIdentityKey, StringComparison.Ordinal))
                    {
                        _latestLiveLyricResult = result;
                        _isLookingUpLyrics = false;
                    }
                }
                StateChanged?.Invoke(this, EventArgs.Empty);
            }
        }
    }

    public static MediaSessionSnapshot? SelectBestSession(
        IReadOnlyList<MediaSessionSnapshot> sessions,
        string? pinnedSourceAppId)
    {
        if (sessions is null || sessions.Count == 0)
        {
            return null;
        }

        // 1. User's pinned source ALWAYS wins over active browser tabs or other apps when present!
        if (!string.IsNullOrWhiteSpace(pinnedSourceAppId))
        {
            MediaSessionSnapshot? pinned = sessions.FirstOrDefault(
                s => MatchesAppId(s.SessionAppId, pinnedSourceAppId));
            if (pinned is not null)
            {
                return pinned;
            }
        }

        // 2. Otherwise rank by: Playing Known Music App > Playing Compatible Session > Paused Known Music App > Paused Session.
        return sessions
            .OrderByDescending(static s => ComputeAutoSelectionPriority(s))
            .FirstOrDefault();
    }

    public static bool EvaluateTimelineReliability(MediaSessionSnapshot session, DateTimeOffset utcNow)
    {
        if (session.ForceUnreliableTimeline ||
            double.IsNaN(session.ReportedPositionSeconds) ||
            double.IsInfinity(session.ReportedPositionSeconds) ||
            session.ReportedPositionSeconds < -0.5)
        {
            return false;
        }

        // Remote playback / broken session signature: Playing track with zero duration, zero position, and no Seek/fresh timestamp.
        if (session.PlaybackState == MediaPlaybackState.Playing &&
            session.DurationSeconds <= 0.05 &&
            session.ReportedPositionSeconds <= 0.05)
        {
            bool staleOrMissingTimestamp =
                session.TimelineLastUpdatedUtc == DateTimeOffset.MinValue ||
                (utcNow - session.TimelineLastUpdatedUtc) > TimeSpan.FromMinutes(10);

            if (staleOrMissingTimestamp || !session.Capabilities.CanSeek)
            {
                return false;
            }
        }

        return true;
    }

    public static (KnownMusicServiceKind Kind, string DisplayName) ClassifyAppId(string? appId)
    {
        if (string.IsNullOrWhiteSpace(appId))
        {
            return (KnownMusicServiceKind.Other, "Media Player");
        }

        string lower = appId.ToLowerInvariant();
        if (lower.Contains("spotify", StringComparison.Ordinal))
            return (KnownMusicServiceKind.Spotify, "Spotify");
        if (lower.Contains("applemusic", StringComparison.Ordinal) || lower.Contains("itunes", StringComparison.Ordinal))
            return (KnownMusicServiceKind.AppleMusic, "Apple Music");
        if (lower.Contains("tidal", StringComparison.Ordinal))
            return (KnownMusicServiceKind.Tidal, "TIDAL");
        if (lower.Contains("musicbee", StringComparison.Ordinal))
            return (KnownMusicServiceKind.MusicBee, "MusicBee");
        if (lower.Contains("foobar2000", StringComparison.Ordinal))
            return (KnownMusicServiceKind.Foobar2000, "foobar2000");
        if (lower.Contains("vlc", StringComparison.Ordinal))
            return (KnownMusicServiceKind.Vlc, "VLC");
        if (lower.Contains("chrome", StringComparison.Ordinal) ||
            lower.Contains("msedge", StringComparison.Ordinal) ||
            lower.Contains("firefox", StringComparison.Ordinal) ||
            lower.Contains("brave", StringComparison.Ordinal))
            return (KnownMusicServiceKind.Browser, "Browser Media");

        string trimmedExe = Path.GetFileNameWithoutExtension(appId);
        return (KnownMusicServiceKind.Other, string.IsNullOrWhiteSpace(trimmedExe) ? appId : trimmedExe);
    }

    public void Dispose()
    {
        lock (_gate)
        {
            if (_disposed) return;
            _disposed = true;
            _sessionProvider.SessionsUpdated -= OnProviderSessionsUpdated;
            _lyricResolver.ResultChanged -= OnLyricResolverResultChanged;
        }
    }

    private DedicatedMusicServicePopoverStatus BuildDedicatedServiceStatus(KnownMusicServiceKind service)
    {
        AfterlightUserSettings settings = _settingsStore.Load();
        lock (_gate)
        {
            MediaSessionSnapshot? session = _availableSessions.FirstOrDefault(s => s.ServiceKind == service);
            bool isSelected = _selectedSession is not null && _selectedSession.ServiceKind == service && !_isDemoMode;
            bool isPinned = !string.IsNullOrWhiteSpace(settings.PinnedMediaSourceAppId) &&
                            session is not null &&
                            MatchesAppId(session.SessionAppId, settings.PinnedMediaSourceAppId);

            if (session is null)
            {
                return new DedicatedMusicServicePopoverStatus(
                    Service: service,
                    IsDetected: false,
                    IsSelected: false,
                    IsPinned: false,
                    PlaybackState: MediaPlaybackState.Closed,
                    TrackTitle: string.Empty,
                    Artist: string.Empty,
                    HasReliableTimeline: false,
                    TimingNudgeSeconds: _clock.TimingNudgeSeconds,
                    TimingNudgeSignExplanation: TimingNudgeSignConventionText);
            }

            bool reliable = EvaluateTimelineReliability(session, _getUtcNow());
            return new DedicatedMusicServicePopoverStatus(
                Service: service,
                IsDetected: true,
                IsSelected: isSelected,
                IsPinned: isPinned,
                PlaybackState: session.PlaybackState,
                TrackTitle: session.Title,
                Artist: session.Artist,
                HasReliableTimeline: reliable,
                TimingNudgeSeconds: _clock.TimingNudgeSeconds,
                TimingNudgeSignExplanation: TimingNudgeSignConventionText);
        }
    }

    private void OnProviderSessionsUpdated(object? sender, EventArgs e)
    {
        _ = RefreshSessionsAsync();
    }

    private void OnLyricResolverResultChanged(object? sender, LyricResolutionResult result)
    {
        bool changed = false;
        lock (_gate)
        {
            if (!_isDemoMode && string.Equals(_lastLiveTrackIdentityKey, result.TrackIdentityKey, StringComparison.Ordinal))
            {
                _latestLiveLyricResult = result;
                _isLookingUpLyrics = false;
                changed = true;
            }
        }

        if (changed)
        {
            StateChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    private static int ComputeAutoSelectionPriority(MediaSessionSnapshot s)
    {
        bool isPlaying = s.PlaybackState == MediaPlaybackState.Playing || s.PlaybackState == MediaPlaybackState.Buffering;
        bool isKnownMusicApp = s.ServiceKind is KnownMusicServiceKind.Spotify
            or KnownMusicServiceKind.AppleMusic
            or KnownMusicServiceKind.Tidal
            or KnownMusicServiceKind.MusicBee
            or KnownMusicServiceKind.Foobar2000
            or KnownMusicServiceKind.Vlc;

        int score = 0;
        if (isPlaying && isKnownMusicApp) score += 1000;
        else if (isPlaying && s.ServiceKind != KnownMusicServiceKind.Browser) score += 700;
        else if (isPlaying) score += 500;
        else if (isKnownMusicApp && !string.IsNullOrWhiteSpace(s.Title)) score += 300;
        else if (!string.IsNullOrWhiteSpace(s.Title)) score += 100;

        // Within known music apps, slightly favor Spotify (first live acceptance target) then Apple Music.
        if (s.ServiceKind == KnownMusicServiceKind.Spotify) score += 25;
        else if (s.ServiceKind == KnownMusicServiceKind.AppleMusic) score += 20;

        return score;
    }

    private static bool MatchesAppId(string candidateAppId, string pinnedAppId) =>
        string.Equals(candidateAppId, pinnedAppId, StringComparison.OrdinalIgnoreCase) ||
        candidateAppId.Contains(pinnedAppId, StringComparison.OrdinalIgnoreCase) ||
        pinnedAppId.Contains(candidateAppId, StringComparison.OrdinalIgnoreCase);
}
