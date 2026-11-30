using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Afterlight.Core;
using Afterlight.Display;

namespace Afterlight.Media;

public enum LyricLookupStatus
{
    Resolved,
    AmbiguousMatchChoiceAvailable,
    NoMatch,
    Offline,
    Throttled,
    ImportError,
    UnavailableTimeline,
    Canceled
}

public enum FailureRecoveryAction
{
    None,
    RetryLookup,
    ChooseEditionMatch,
    ImportLocalLyricFile
}

public interface ILyricProvider
{
    string ProviderName { get; }

    Task<ProviderLookupResponse> LookupCandidatesAsync(TrackQuery query, CancellationToken cancellationToken);
}

public sealed record ProviderLookupResponse(
    LyricLookupStatus Status,
    IReadOnlyList<LyricCandidate> Candidates,
    TimeSpan? RetryAfter = null,
    string? DiagnosticMessage = null);

/// <summary>
/// Documented LRCLIB client (<c>GET /api/get</c> + fallback <c>/api/search</c>) with descriptive User-Agent,
/// rate-limit backoff (<see cref="LyricLookupStatus.Throttled"/>), offline detection, and zero embedded secrets.
/// </summary>
public sealed class LrclibClient : ILyricProvider, IDisposable
{
    public const string DefaultBaseUrl = "https://lrclib.net";
    public const string DefaultUserAgent = "Afterlight/1.0.0 (Windows Desktop; +https://lrclib.net)";

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        NumberHandling = JsonNumberHandling.AllowReadingFromString
    };

    private readonly HttpClient _httpClient;
    private readonly bool _ownsHttpClient;
    private DateTimeOffset _throttledUntilUtc = DateTimeOffset.MinValue;

    public LrclibClient(HttpClient? httpClient = null, Uri? baseUri = null)
    {
        if (httpClient is null)
        {
            _httpClient = new HttpClient
            {
                BaseAddress = baseUri ?? new Uri(DefaultBaseUrl),
                Timeout = TimeSpan.FromSeconds(8.0)
            };
            _ownsHttpClient = true;
        }
        else
        {
            _httpClient = httpClient;
            if (_httpClient.BaseAddress is null)
            {
                _httpClient.BaseAddress = baseUri ?? new Uri(DefaultBaseUrl);
            }
            _ownsHttpClient = false;
        }

        if (_httpClient.DefaultRequestHeaders.UserAgent.Count == 0)
        {
            _httpClient.DefaultRequestHeaders.UserAgent.ParseAdd(DefaultUserAgent);
        }
        _httpClient.DefaultRequestHeaders.Accept.Clear();
        _httpClient.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
    }

    public string ProviderName => "LRCLIB";

    public async Task<ProviderLookupResponse> LookupCandidatesAsync(TrackQuery query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        cancellationToken.ThrowIfCancellationRequested();

        DateTimeOffset now = DateTimeOffset.UtcNow;
        if (now < _throttledUntilUtc)
        {
            return new ProviderLookupResponse(
                LyricLookupStatus.Throttled,
                [],
                RetryAfter: _throttledUntilUtc - now,
                DiagnosticMessage: "LRCLIB rate limit active; waiting before next request.");
        }

        var candidates = new List<LyricCandidate>();
        bool canTryExactGet = !string.IsNullOrWhiteSpace(query.Title) &&
                              !string.IsNullOrWhiteSpace(query.Artist) &&
                              !string.IsNullOrWhiteSpace(query.Album) &&
                              query.DurationSeconds > 1.0;

        try
        {
            if (canTryExactGet)
            {
                string getUrl = BuildGetPath(query);
                using HttpResponseMessage getResp = await _httpClient.GetAsync(getUrl, cancellationToken).ConfigureAwait(false);
                if (getResp.StatusCode == HttpStatusCode.TooManyRequests)
                {
                    return HandleThrottledResponse(getResp);
                }

                if (getResp.IsSuccessStatusCode)
                {
                    string payload = await getResp.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
                    LrclibDto? dto = JsonSerializer.Deserialize<LrclibDto>(payload, JsonOptions);
                    if (dto is not null)
                    {
                        candidates.Add(MapDto(dto));
                    }
                }
            }

            // Always run /api/search when /api/get missed, when metadata was incomplete, or when checking ambiguous editions.
            string searchUrl = BuildSearchPath(query);
            using HttpResponseMessage searchResp = await _httpClient.GetAsync(searchUrl, cancellationToken).ConfigureAwait(false);
            if (searchResp.StatusCode == HttpStatusCode.TooManyRequests)
            {
                return candidates.Count > 0
                    ? new ProviderLookupResponse(LyricLookupStatus.Resolved, candidates)
                    : HandleThrottledResponse(searchResp);
            }

            if (searchResp.IsSuccessStatusCode)
            {
                string searchPayload = await searchResp.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
                List<LrclibDto>? searchDtos = JsonSerializer.Deserialize<List<LrclibDto>>(searchPayload, JsonOptions);
                if (searchDtos is not null)
                {
                    var seenIds = new HashSet<string>(candidates.Select(static c => c.CandidateId), StringComparer.OrdinalIgnoreCase);
                    foreach (LrclibDto dto in searchDtos)
                    {
                        LyricCandidate mapped = MapDto(dto);
                        if (seenIds.Add(mapped.CandidateId))
                        {
                            candidates.Add(mapped);
                        }
                    }
                }
            }

            return candidates.Count > 0
                ? new ProviderLookupResponse(LyricLookupStatus.Resolved, candidates)
                : new ProviderLookupResponse(LyricLookupStatus.NoMatch, [], DiagnosticMessage: "No matching lyrics found on LRCLIB.");
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (HttpRequestException ex)
        {
            return new ProviderLookupResponse(
                LyricLookupStatus.Offline,
                [],
                DiagnosticMessage: $"Network unavailable while reaching LRCLIB: {ex.Message}");
        }
        catch (JsonException ex)
        {
            return new ProviderLookupResponse(
                LyricLookupStatus.NoMatch,
                [],
                DiagnosticMessage: $"Unexpected LRCLIB response format: {ex.Message}");
        }
    }

    public void Dispose()
    {
        if (_ownsHttpClient)
        {
            _httpClient.Dispose();
        }
    }

    private ProviderLookupResponse HandleThrottledResponse(HttpResponseMessage response)
    {
        TimeSpan retry = response.Headers.RetryAfter?.Delta ?? TimeSpan.FromSeconds(15);
        _throttledUntilUtc = DateTimeOffset.UtcNow + retry;
        return new ProviderLookupResponse(
            LyricLookupStatus.Throttled,
            [],
            RetryAfter: retry,
            DiagnosticMessage: $"Rate-limited by LRCLIB (retry after {retry.TotalSeconds:F0}s).");
    }

    private static string BuildGetPath(TrackQuery query)
    {
        int roundedDuration = (int)Math.Round(query.DurationSeconds);
        return string.Create(
            CultureInfo.InvariantCulture,
            $"/api/get?track_name={Uri.EscapeDataString(query.Title)}&artist_name={Uri.EscapeDataString(query.Artist)}&album_name={Uri.EscapeDataString(query.Album)}&duration={roundedDuration}");
    }

    private static string BuildSearchPath(TrackQuery query)
    {
        if (!string.IsNullOrWhiteSpace(query.Title) && !string.IsNullOrWhiteSpace(query.Artist))
        {
            string url = $"/api/search?track_name={Uri.EscapeDataString(query.Title)}&artist_name={Uri.EscapeDataString(query.Artist)}";
            if (!string.IsNullOrWhiteSpace(query.Album))
            {
                url += $"&album_name={Uri.EscapeDataString(query.Album)}";
            }
            return url;
        }

        string combined = $"{query.Artist} {query.Title}".Trim();
        return $"/api/search?q={Uri.EscapeDataString(combined)}";
    }

    private static LyricCandidate MapDto(LrclibDto dto)
    {
        string id = dto.Id != 0
            ? dto.Id.ToString(CultureInfo.InvariantCulture)
            : $"{dto.ArtistName}:{dto.TrackName}:{dto.AlbumName}:{dto.Duration:F0}";

        return new LyricCandidate(
            CandidateId: id,
            TrackName: dto.TrackName ?? string.Empty,
            ArtistName: dto.ArtistName ?? string.Empty,
            AlbumName: dto.AlbumName ?? string.Empty,
            DurationSeconds: dto.Duration ?? 0.0,
            IsInstrumental: dto.Instrumental,
            SyncedLyrics: dto.SyncedLyrics,
            PlainLyrics: dto.PlainLyrics);
    }

    private sealed class LrclibDto
    {
        [JsonPropertyName("id")]
        public long Id { get; set; }

        [JsonPropertyName("trackName")]
        public string? TrackName { get; set; }

        [JsonPropertyName("artistName")]
        public string? ArtistName { get; set; }

        [JsonPropertyName("albumName")]
        public string? AlbumName { get; set; }

        [JsonPropertyName("duration")]
        public double? Duration { get; set; }

        [JsonPropertyName("instrumental")]
        public bool Instrumental { get; set; }

        [JsonPropertyName("syncedLyrics")]
        public string? SyncedLyrics { get; set; }

        [JsonPropertyName("plainLyrics")]
        public string? PlainLyrics { get; set; }
    }
}

public sealed record LyricResolutionResult(
    string TrackIdentityKey,
    LyricLookupStatus Status,
    LyricDocument? Document,
    LyricDocument? RawLineSyncedDocument,
    TimingPrecision Precision,
    FailureRecoveryAction SuggestedAction,
    string StatusBadgeText,
    string? DiagnosticMessage,
    bool FromLocalCache,
    bool FromUserLinkedFile,
    IReadOnlyList<ScoredLyricCandidate> AmbiguousCandidates);

/// <summary>
/// Resolves lyrics across user-linked files (<c>.lrc</c> / <c>.ttml</c>), versioned local cache
/// (<c>%LOCALAPPDATA%\Afterlight\cache\lyrics-v1\</c>), optional word-timing providers, and LRCLIB.
/// Cancels in-flight lookups on rapid track skips and guarantees stale Track A results never overwrite Track B.
/// </summary>
public sealed class LyricResolver : IDisposable
{
    public const string CacheSchemaVersion = "lyrics-v1";

    private static readonly JsonSerializerOptions CacheJsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    private readonly object _gate = new();
    private readonly UserSettingsStore _settingsStore;
    private readonly IReadOnlyList<ILyricProvider> _providers;
    private readonly string _versionedCacheDir;

    private CancellationTokenSource? _inFlightCts;
    private long _activeGeneration;
    private string _activeTrackIdentityKey = string.Empty;
    private LyricResolutionResult? _currentResult;
    private bool _animateBetweenLineTimestamps;
    private bool _disposed;

    public LyricResolver(
        UserSettingsStore settingsStore,
        IEnumerable<ILyricProvider>? providers = null,
        bool animateBetweenLineTimestamps = false)
    {
        ArgumentNullException.ThrowIfNull(settingsStore);
        _settingsStore = settingsStore;
        _providers = providers?.ToArray() ?? [new LrclibClient()];
        _animateBetweenLineTimestamps = animateBetweenLineTimestamps;
        _versionedCacheDir = Path.Combine(_settingsStore.RootDirectory, "cache", CacheSchemaVersion);
    }

    public event EventHandler<LyricResolutionResult>? ResultChanged;

    public string VersionedCacheDirectory => _versionedCacheDir;

    public LyricResolutionResult? CurrentResult
    {
        get { lock (_gate) return _currentResult; }
    }

    public bool AnimateBetweenLineTimestamps
    {
        get { lock (_gate) return _animateBetweenLineTimestamps; }
        set
        {
            LyricResolutionResult? updated = null;
            lock (_gate)
            {
                if (_animateBetweenLineTimestamps == value)
                {
                    return;
                }

                _animateBetweenLineTimestamps = value;
                if (_currentResult?.RawLineSyncedDocument is not null)
                {
                    LyricDocument effective = value
                        ? EstimatedWordsGenerator.GenerateEstimatedWords(_currentResult.RawLineSyncedDocument)
                        : _currentResult.RawLineSyncedDocument;

                    updated = _currentResult with
                    {
                        Document = effective,
                        Precision = effective.Precision,
                        StatusBadgeText = FormatPrecisionBadge(effective.Precision)
                    };
                    _currentResult = updated;
                }
            }

            if (updated is not null)
            {
                ResultChanged?.Invoke(this, updated);
            }
        }
    }

    /// <summary>
    /// Links a user-chosen local <c>.lrc</c> or <c>.ttml</c> file to a track identity and resolves immediately.
    /// </summary>
    public LyricResolutionResult BindAndImportLocalFile(TrackQuery query, string filePath)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentException.ThrowIfNullOrWhiteSpace(filePath);

        string trackKey = query.BuildIdentityKey();
        LyricParseResult parsed = ParseLocalFileByExtension(filePath, trackKey, query);
        if (!parsed.IsSuccess || parsed.Document is null)
        {
            string err = parsed.Diagnostics.FirstOrDefault()?.ToString() ?? "Failed to import lyric file.";
            var failResult = new LyricResolutionResult(
                TrackIdentityKey: trackKey,
                Status: LyricLookupStatus.ImportError,
                Document: null,
                RawLineSyncedDocument: null,
                Precision: TimingPrecision.None,
                SuggestedAction: FailureRecoveryAction.ImportLocalLyricFile,
                StatusBadgeText: "Import error",
                DiagnosticMessage: err,
                FromLocalCache: false,
                FromUserLinkedFile: true,
                AmbiguousCandidates: []);

            PublishIfCurrent(trackKey, generation: null, failResult);
            return failResult;
        }

        AfterlightUserSettings settings = _settingsStore.Load();
        settings.TrackLyricFileBindings[trackKey] = Path.GetFullPath(filePath);
        _settingsStore.Save(settings);

        LyricResolutionResult okResult = BuildResolvedFromDocument(
            trackKey,
            parsed.Document,
            fromCache: false,
            fromUserFile: true,
            ambiguous: []);

        PublishIfCurrent(trackKey, generation: null, okResult);
        return okResult;
    }

    /// <summary>
    /// Remembers the user's explicit edition pick when two candidates were ambiguous, and resolves immediately.
    /// </summary>
    public async Task<LyricResolutionResult> ChooseCandidateEditionAsync(
        TrackQuery query,
        string candidateId,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentException.ThrowIfNullOrWhiteSpace(candidateId);

        string trackKey = query.BuildIdentityKey();
        AfterlightUserSettings settings = _settingsStore.Load();
        settings.ChosenLyricCandidateIds[trackKey] = candidateId.Trim();
        _settingsStore.Save(settings);

        // Invalidate cached ambiguity for this track so fresh resolution applies the chosen edition.
        DeleteCachedEntry(trackKey);
        return await ResolveForTrackAsync(query, cancellationToken).ConfigureAwait(false);
    }

    public async Task<LyricResolutionResult> ResolveForTrackAsync(
        TrackQuery query,
        CancellationToken externalCancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);
        string trackKey = query.BuildIdentityKey();

        long myGeneration;
        CancellationTokenSource linkedCts;

        lock (_gate)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);

            // Cancel any stale in-flight lookup from previous track(s) immediately!
            _inFlightCts?.Cancel();
            _inFlightCts?.Dispose();

            _activeGeneration++;
            myGeneration = _activeGeneration;
            _activeTrackIdentityKey = trackKey;
            _inFlightCts = CancellationTokenSource.CreateLinkedTokenSource(externalCancellationToken);
            linkedCts = _inFlightCts;
        }

        CancellationToken ct = linkedCts.Token;

        try
        {
            AfterlightUserSettings settings = _settingsStore.Load();

            // 1. Highest priority: user-linked local verified lyric file!
            if (settings.TrackLyricFileBindings.TryGetValue(trackKey, out string? boundFilePath) &&
                !string.IsNullOrWhiteSpace(boundFilePath) &&
                File.Exists(boundFilePath))
            {
                LyricParseResult localParsed = ParseLocalFileByExtension(boundFilePath, trackKey, query);
                if (localParsed.IsSuccess && localParsed.Document is not null)
                {
                    LyricResolutionResult fileResult = BuildResolvedFromDocument(
                        trackKey,
                        localParsed.Document,
                        fromCache: false,
                        fromUserFile: true,
                        ambiguous: []);

                    PublishIfCurrent(trackKey, myGeneration, fileResult);
                    return fileResult;
                }
            }

            // 2. Versioned local cache (%LOCALAPPDATA%\Afterlight\cache\lyrics-v1\) for instant & offline resolution!
            settings.ChosenLyricCandidateIds.TryGetValue(trackKey, out string? rememberedCandidateId);
            if (TryLoadCachedCandidate(trackKey, out CachedLyricEnvelope? cachedEnvelope) && cachedEnvelope is not null)
            {
                LyricResolutionResult cachedResult = MaterializeCandidate(
                    trackKey,
                    query,
                    cachedEnvelope.Candidate,
                    fromCache: true,
                    ambiguous: []);

                PublishIfCurrent(trackKey, myGeneration, cachedResult);
                return cachedResult;
            }

            // 3. Query registered providers (preferring word-timing providers if present, then LRCLIB).
            ProviderLookupResponse? lastNonMatchResponse = null;
            for (int p = 0; p < _providers.Count; p++)
            {
                ct.ThrowIfCancellationRequested();
                ProviderLookupResponse response = await _providers[p].LookupCandidatesAsync(query, ct).ConfigureAwait(false);
                ct.ThrowIfCancellationRequested();

                if (response.Status == LyricLookupStatus.Resolved && response.Candidates.Count > 0)
                {
                    TrackMatchSelection match = TrackMatcher.SelectCandidates(query, response.Candidates, rememberedCandidateId);
                    if (match.BestMatch is not null)
                    {
                        if (!match.IsAmbiguous)
                        {
                            SaveCachedCandidate(trackKey, match.BestMatch.Candidate);
                        }

                        LyricResolutionResult resolved = MaterializeCandidate(
                            trackKey,
                            query,
                            match.BestMatch.Candidate,
                            fromCache: false,
                            ambiguous: match.AmbiguousAlternatives);

                        PublishIfCurrent(trackKey, myGeneration, resolved);
                        return resolved;
                    }
                }
                else
                {
                    lastNonMatchResponse = response;
                }
            }

            LyricLookupStatus finalStatus = lastNonMatchResponse?.Status is LyricLookupStatus.Offline or LyricLookupStatus.Throttled
                ? lastNonMatchResponse.Status
                : LyricLookupStatus.NoMatch;

            FailureRecoveryAction action = finalStatus switch
            {
                LyricLookupStatus.Offline or LyricLookupStatus.Throttled => FailureRecoveryAction.RetryLookup,
                _ => FailureRecoveryAction.ImportLocalLyricFile
            };

            string badge = finalStatus switch
            {
                LyricLookupStatus.Offline => "Offline",
                LyricLookupStatus.Throttled => "Throttled",
                _ => "No match"
            };

            var missResult = new LyricResolutionResult(
                TrackIdentityKey: trackKey,
                Status: finalStatus,
                Document: null,
                RawLineSyncedDocument: null,
                Precision: TimingPrecision.None,
                SuggestedAction: action,
                StatusBadgeText: badge,
                DiagnosticMessage: lastNonMatchResponse?.DiagnosticMessage ?? "No permitted timed lyrics matched this edition.",
                FromLocalCache: false,
                FromUserLinkedFile: false,
                AmbiguousCandidates: []);

            PublishIfCurrent(trackKey, myGeneration, missResult);
            return missResult;
        }
        catch (OperationCanceledException)
        {
            return new LyricResolutionResult(
                TrackIdentityKey: trackKey,
                Status: LyricLookupStatus.Canceled,
                Document: null,
                RawLineSyncedDocument: null,
                Precision: TimingPrecision.None,
                SuggestedAction: FailureRecoveryAction.None,
                StatusBadgeText: "Canceled",
                DiagnosticMessage: "Stale lyric lookup canceled on track change.",
                FromLocalCache: false,
                FromUserLinkedFile: false,
                AmbiguousCandidates: []);
        }
    }

    public void ClearCache()
    {
        lock (_gate)
        {
            if (Directory.Exists(_versionedCacheDir))
            {
                foreach (string file in Directory.EnumerateFiles(_versionedCacheDir, "*.json", SearchOption.TopDirectoryOnly))
                {
                    try { File.Delete(file); } catch { }
                }
            }

            _settingsStore.ClearLyricCache();
        }
    }

    public void Dispose()
    {
        lock (_gate)
        {
            if (_disposed) return;
            _disposed = true;
            _inFlightCts?.Cancel();
            _inFlightCts?.Dispose();
            _inFlightCts = null;
        }

        foreach (ILyricProvider provider in _providers)
        {
            if (provider is IDisposable disposable)
            {
                disposable.Dispose();
            }
        }
    }

    private LyricResolutionResult MaterializeCandidate(
        string trackKey,
        TrackQuery query,
        LyricCandidate candidate,
        bool fromCache,
        IReadOnlyList<ScoredLyricCandidate> ambiguous)
    {
        double duration = candidate.DurationSeconds > 0 ? candidate.DurationSeconds : query.DurationSeconds;

        if (candidate.IsInstrumental)
        {
            var instDoc = new LyricDocument(
                TrackId: trackKey,
                Title: query.Title,
                Artist: query.Artist,
                Album: query.Album,
                DurationSeconds: duration,
                Precision: TimingPrecision.Instrumental,
                Lines: []);

            return BuildResolvedFromDocument(trackKey, instDoc, fromCache, fromUserFile: false, ambiguous);
        }

        if (!string.IsNullOrWhiteSpace(candidate.SyncedLyrics))
        {
            LyricParseResult parsed = EnhancedLrcParser.Parse(
                candidate.SyncedLyrics,
                trackId: trackKey,
                fallbackTitle: query.Title,
                fallbackArtist: query.Artist,
                fallbackAlbum: query.Album,
                fallbackDurationSeconds: duration,
                isUserVerifiedSource: false,
                allowPlainTextFallback: true);

            if (parsed.Document is not null)
            {
                return BuildResolvedFromDocument(trackKey, parsed.Document, fromCache, fromUserFile: false, ambiguous);
            }
        }

        if (!string.IsNullOrWhiteSpace(candidate.PlainLyrics))
        {
            LyricParseResult plainParsed = EnhancedLrcParser.Parse(
                candidate.PlainLyrics,
                trackId: trackKey,
                fallbackTitle: query.Title,
                fallbackArtist: query.Artist,
                fallbackAlbum: query.Album,
                fallbackDurationSeconds: duration,
                isUserVerifiedSource: false,
                allowPlainTextFallback: true);

            if (plainParsed.Document is not null)
            {
                return BuildResolvedFromDocument(trackKey, plainParsed.Document, fromCache, fromUserFile: false, ambiguous);
            }
        }

        return new LyricResolutionResult(
            TrackIdentityKey: trackKey,
            Status: LyricLookupStatus.NoMatch,
            Document: null,
            RawLineSyncedDocument: null,
            Precision: TimingPrecision.None,
            SuggestedAction: FailureRecoveryAction.ImportLocalLyricFile,
            StatusBadgeText: "No timing",
            DiagnosticMessage: "Candidate contained no usable lyrics.",
            FromLocalCache: fromCache,
            FromUserLinkedFile: false,
            AmbiguousCandidates: ambiguous);
    }

    private LyricResolutionResult BuildResolvedFromDocument(
        string trackKey,
        LyricDocument rawDocument,
        bool fromCache,
        bool fromUserFile,
        IReadOnlyList<ScoredLyricCandidate> ambiguous)
    {
        bool useEstimated;
        lock (_gate)
        {
            useEstimated = _animateBetweenLineTimestamps;
        }

        LyricDocument? rawLineSynced = rawDocument.Precision == TimingPrecision.LineSynced ? rawDocument : null;
        LyricDocument effectiveDoc = rawDocument.Precision == TimingPrecision.LineSynced && useEstimated
            ? EstimatedWordsGenerator.GenerateEstimatedWords(rawDocument)
            : rawDocument;

        bool isAmbiguous = ambiguous.Count > 1;
        return new LyricResolutionResult(
            TrackIdentityKey: trackKey,
            Status: isAmbiguous ? LyricLookupStatus.AmbiguousMatchChoiceAvailable : LyricLookupStatus.Resolved,
            Document: effectiveDoc,
            RawLineSyncedDocument: rawLineSynced,
            Precision: effectiveDoc.Precision,
            SuggestedAction: isAmbiguous ? FailureRecoveryAction.ChooseEditionMatch : FailureRecoveryAction.None,
            StatusBadgeText: FormatPrecisionBadge(effectiveDoc.Precision),
            DiagnosticMessage: isAmbiguous ? $"{ambiguous.Count} plausible editions matched; choose once to lock selection." : null,
            FromLocalCache: fromCache,
            FromUserLinkedFile: fromUserFile,
            AmbiguousCandidates: ambiguous);
    }

    private void PublishIfCurrent(string trackKey, long? generation, LyricResolutionResult result)
    {
        bool published = false;
        lock (_gate)
        {
            if (_disposed)
            {
                return;
            }

            if (generation.HasValue &&
                (generation.Value != _activeGeneration ||
                 !string.Equals(trackKey, _activeTrackIdentityKey, StringComparison.Ordinal)))
            {
                // Stale request from an earlier skipped track — strictly drop!
                return;
            }

            _currentResult = result;
            published = true;
        }

        if (published)
        {
            ResultChanged?.Invoke(this, result);
        }
    }

    private static LyricParseResult ParseLocalFileByExtension(string filePath, string trackKey, TrackQuery query)
    {
        string ext = Path.GetExtension(filePath);
        if (ext.Equals(".ttml", StringComparison.OrdinalIgnoreCase) ||
            ext.Equals(".xml", StringComparison.OrdinalIgnoreCase))
        {
            return TtmlLyricParser.ParseFile(filePath, trackKey, query.Title, query.Artist, query.Album, query.DurationSeconds);
        }

        return EnhancedLrcParser.ParseFile(filePath, trackKey, query.Title, query.Artist, query.Album, query.DurationSeconds);
    }

    private string GetCacheFilePath(string trackKey)
    {
        byte[] hash = SHA256.HashData(Encoding.UTF8.GetBytes($"{CacheSchemaVersion}|{trackKey}"));
        return Path.Combine(_versionedCacheDir, $"{Convert.ToHexStringLower(hash)}.json");
    }

    private void SaveCachedCandidate(string trackKey, LyricCandidate candidate)
    {
        try
        {
            Directory.CreateDirectory(_versionedCacheDir);
            string dest = GetCacheFilePath(trackKey);
            string temp = $"{dest}.{Guid.NewGuid():N}.tmp";
            var envelope = new CachedLyricEnvelope(CacheSchemaVersion, DateTimeOffset.UtcNow, candidate);
            File.WriteAllText(temp, JsonSerializer.Serialize(envelope, CacheJsonOptions), Encoding.UTF8);
            File.Move(temp, dest, overwrite: true);
        }
        catch
        {
            // Non-fatal cache write failure.
        }
    }

    private bool TryLoadCachedCandidate(string trackKey, out CachedLyricEnvelope? envelope)
    {
        envelope = null;
        string path = GetCacheFilePath(trackKey);
        if (!File.Exists(path))
        {
            return false;
        }

        try
        {
            string json = File.ReadAllText(path, Encoding.UTF8);
            CachedLyricEnvelope? parsed = JsonSerializer.Deserialize<CachedLyricEnvelope>(json, CacheJsonOptions);
            if (parsed is null || !string.Equals(parsed.Version, CacheSchemaVersion, StringComparison.Ordinal))
            {
                return false;
            }

            envelope = parsed;
            return true;
        }
        catch
        {
            return false;
        }
    }

    private void DeleteCachedEntry(string trackKey)
    {
        string path = GetCacheFilePath(trackKey);
        try
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
        catch
        {
            // Ignore.
        }
    }

    public static string FormatPrecisionBadge(TimingPrecision precision) =>
        precision switch
        {
            TimingPrecision.WordVerified => "Verified words",
            TimingPrecision.WordProvider => "Synced words",
            TimingPrecision.WordEstimated => "Estimated words",
            TimingPrecision.LineSynced => "Synced lines",
            TimingPrecision.PlainText => "Plain text",
            TimingPrecision.Instrumental => "Instrumental",
            _ => "No timing"
        };

    private sealed record CachedLyricEnvelope(
        string Version,
        DateTimeOffset CachedAtUtc,
        LyricCandidate Candidate);
}
