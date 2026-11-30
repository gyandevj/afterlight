using System.Net;
using System.Net.Http.Headers;
using System.Text;
using Afterlight.Core;
using Afterlight.Display;
using Xunit;

namespace Afterlight.Media.Tests;

public sealed class LrclibMatcherAndResolverTests
{
    [Fact]
    public void TrackMatcher_DistinguishesLiveAcousticSpedUpCleanExplicit_AndSurfacesAmbiguousEditions()
    {
        var studioQuery = new TrackQuery("Midnight City", "M83", "Hurry Up, We're Dreaming", DurationSeconds: 243.0);

        var candidates = new List<LyricCandidate>
        {
            new("live-1", "Midnight City (Live at Coachella)", "M83", "Live Album", 295.0, false, "[00:10.00]Live crowd", null),
            new("sped-1", "Midnight City - Sped Up", "M83", "TikTok Edits", 198.0, false, "[00:05.00]Fast", null),
            new("acoustic-1", "Midnight City (Acoustic)", "M83", "Sessions", 241.0, false, "[00:08.00]Guitar", null),
            new("studio-orig", "Midnight City", "M83", "Hurry Up, We're Dreaming", 243.0, false, "[00:14.00]Waiting in a car", null)
        };

        TrackMatchSelection studioSelection = TrackMatcher.SelectCandidates(studioQuery, candidates);
        Assert.NotNull(studioSelection.BestMatch);
        Assert.Equal("studio-orig", studioSelection.BestMatch!.Candidate.CandidateId);
        Assert.False(studioSelection.IsAmbiguous);

        // Conversely, when playing the Live recording, the Live candidate wins!
        var liveQuery = new TrackQuery("Midnight City (Live at Coachella)", "M83", "Live Album", DurationSeconds: 294.0);
        TrackMatchSelection liveSelection = TrackMatcher.SelectCandidates(liveQuery, candidates);
        Assert.NotNull(liveSelection.BestMatch);
        Assert.Equal("live-1", liveSelection.BestMatch!.Candidate.CandidateId);

        // Two close studio editions (Standard Album vs Deluxe Edition with identical base title & 1s duration delta) -> Ambiguous!
        var closeEditions = new List<LyricCandidate>
        {
            new("ed-std", "Paper Moons", "Afterlight", "Midnight Standard", 210.0, false, "[00:01.00]Line A", null),
            new("ed-dlx", "Paper Moons", "Afterlight", "Midnight Deluxe", 210.5, false, "[00:01.20]Line B", null)
        };

        var neutralQuery = new TrackQuery("Paper Moons", "Afterlight", Album: "", DurationSeconds: 210.0);
        TrackMatchSelection ambig = TrackMatcher.SelectCandidates(neutralQuery, closeEditions);
        Assert.True(ambig.IsAmbiguous);
        Assert.Equal(2, ambig.AmbiguousAlternatives.Count);

        // Once user remembers "ed-dlx", ambiguity disappears and "ed-dlx" is selected deterministically!
        TrackMatchSelection remembered = TrackMatcher.SelectCandidates(neutralQuery, closeEditions, rememberedCandidateId: "ed-dlx");
        Assert.False(remembered.IsAmbiguous);
        Assert.Equal("ed-dlx", remembered.BestMatch!.Candidate.CandidateId);
    }

    [Fact]
    public async Task LyricResolver_RapidDoubleTrackSkip_CancelsStaleRequests_AndNeverAppliesTrackAWhileTrackCPlays()
    {
        string tempRoot = Path.Combine(Path.GetTempPath(), "AfterlightMediaTests", Guid.NewGuid().ToString("N"));
        try
        {
            var store = new UserSettingsStore(tempRoot);
            var slowTrackAGate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

            var provider = new ControlledDelayLyricProvider(async (query, ct) =>
            {
                if (query.Title == "Track A")
                {
                    // Wait until Track C has already resolved, ignoring token briefly to test generation guard too!
                    await slowTrackAGate.Task.ConfigureAwait(false);
                    return new ProviderLookupResponse(
                        LyricLookupStatus.Resolved,
                        [new LyricCandidate("id-A", "Track A", "Artist", "Album", 200, false, "[00:01.00]Stale Track A Lyric", null)]);
                }

                if (query.Title == "Track B")
                {
                    await Task.Delay(5000, ct).ConfigureAwait(false);
                }

                return new ProviderLookupResponse(
                    LyricLookupStatus.Resolved,
                    [new LyricCandidate("id-C", "Track C", "Artist", "Album", 180, false, "[00:01.00]Fresh Track C Lyric", null)]);
            });

            using var resolver = new LyricResolver(store, [provider]);

            var queryA = new TrackQuery("Track A", "Artist", "Album", 200);
            var queryB = new TrackQuery("Track B", "Artist", "Album", 190);
            var queryC = new TrackQuery("Track C", "Artist", "Album", 180);

            // Rapid double skip: A -> B -> C!
            Task<LyricResolutionResult> taskA = resolver.ResolveForTrackAsync(queryA);
            Task<LyricResolutionResult> taskB = resolver.ResolveForTrackAsync(queryB);
            LyricResolutionResult resC = await resolver.ResolveForTrackAsync(queryC);

            Assert.Equal(LyricLookupStatus.Resolved, resC.Status);
            Assert.Equal("Fresh Track C Lyric", resC.Document!.Lines[0].Text);

            // Now release slow Track A completion AFTER Track C is playing!
            slowTrackAGate.TrySetResult();
            LyricResolutionResult resB = await taskB;
            _ = await taskA;

            Assert.Equal(LyricLookupStatus.Canceled, resB.Status);

            // Resolver's active result MUST still be Track C — NEVER overwritten by Track A!
            Assert.NotNull(resolver.CurrentResult);
            Assert.Equal(queryC.BuildIdentityKey(), resolver.CurrentResult!.TrackIdentityKey);
            Assert.Equal("Fresh Track C Lyric", resolver.CurrentResult.Document!.Lines[0].Text);
        }
        finally
        {
            if (Directory.Exists(tempRoot)) Directory.Delete(tempRoot, recursive: true);
        }
    }

    [Fact]
    public async Task LrclibClientAndResolver_HandleRateLimit_OfflineCacheRecovery_AndLocalVerifiedFilePriority()
    {
        string tempRoot = Path.Combine(Path.GetTempPath(), "AfterlightMediaTests", Guid.NewGuid().ToString("N"));
        try
        {
            var store = new UserSettingsStore(tempRoot);
            int networkMode = 0; // 0 = 200 OK, 1 = Offline exception, 2 = 429 Throttled

            var handler = new StubHttpMessageHandler(req =>
            {
                Assert.NotEmpty(req.Headers.UserAgent);

                if (networkMode == 1)
                {
                    throw new HttpRequestException("Simulated Wi-Fi disconnect.");
                }

                if (networkMode == 2)
                {
                    var throttled = new HttpResponseMessage(HttpStatusCode.TooManyRequests);
                    throttled.Headers.RetryAfter = new RetryConditionHeaderValue(TimeSpan.FromSeconds(30));
                    return throttled;
                }

                const string jsonPayload = """
                    {
                      "id": 98765,
                      "trackName": "Coastline",
                      "artistName": "Afterlight",
                      "albumName": "Horizon",
                      "duration": 205.0,
                      "instrumental": false,
                      "syncedLyrics": "[00:02.00]Provider synced line one\n[00:06.00]Provider synced line two",
                      "plainLyrics": "Provider synced line one\nProvider synced line two"
                    }
                    """;

                if (req.RequestUri!.AbsolutePath.EndsWith("/api/search", StringComparison.Ordinal))
                {
                    return new HttpResponseMessage(HttpStatusCode.OK)
                    {
                        Content = new StringContent($"[{jsonPayload}]", Encoding.UTF8, "application/json")
                    };
                }

                return new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent(jsonPayload, Encoding.UTF8, "application/json")
                };
            });

            using var httpClient = new HttpClient(handler) { BaseAddress = new Uri("https://lrclib.net") };
            using var lrclib = new LrclibClient(httpClient);
            using var resolver = new LyricResolver(store, [lrclib]);

            var coastQuery = new TrackQuery("Coastline", "Afterlight", "Horizon", 205.0);

            // 1. Online lookup caches LineSynced result in versioned cache (%LOCALAPPDATA%\...\cache\lyrics-v1).
            LyricResolutionResult online = await resolver.ResolveForTrackAsync(coastQuery);
            Assert.Equal(LyricLookupStatus.Resolved, online.Status);
            Assert.Equal(TimingPrecision.LineSynced, online.Precision);
            Assert.False(online.FromLocalCache);

            // Toggle AnimateBetweenLineTimestamps live -> switches to WordEstimated ("Estimated words")!
            resolver.AnimateBetweenLineTimestamps = true;
            Assert.Equal(TimingPrecision.WordEstimated, resolver.CurrentResult!.Precision);
            Assert.Equal("Estimated words", resolver.CurrentResult.StatusBadgeText);
            resolver.AnimateBetweenLineTimestamps = false;

            // 2. Go offline -> cached track STILL resolves from versioned local cache!
            networkMode = 1;
            LyricResolutionResult fromCacheOffline = await resolver.ResolveForTrackAsync(coastQuery);
            Assert.Equal(LyricLookupStatus.Resolved, fromCacheOffline.Status);
            Assert.True(fromCacheOffline.FromLocalCache);

            // Uncached track while offline reports Offline + RetryLookup action!
            var uncachedQuery = new TrackQuery("New Song", "Afterlight", "Horizon", 180.0);
            LyricResolutionResult offlineMiss = await resolver.ResolveForTrackAsync(uncachedQuery);
            Assert.Equal(LyricLookupStatus.Offline, offlineMiss.Status);
            Assert.Equal(FailureRecoveryAction.RetryLookup, offlineMiss.SuggestedAction);

            // 3. Rate-limited 429 reports Throttled!
            networkMode = 2;
            LyricResolutionResult throttled = await resolver.ResolveForTrackAsync(uncachedQuery);
            Assert.Equal(LyricLookupStatus.Throttled, throttled.Status);

            // 4. User links a verified Enhanced LRC file -> overrides cached LineSynced with WordVerified!
            string localLrcPath = Path.Combine(tempRoot, "coastline_verified.lrc");
            File.WriteAllText(localLrcPath, "[00:02.00]<00:02.00>Verified <00:02.60>word <00:03.20>cues<00:04.00>", Encoding.UTF8);

            LyricResolutionResult userBound = resolver.BindAndImportLocalFile(coastQuery, localLrcPath);
            Assert.Equal(LyricLookupStatus.Resolved, userBound.Status);
            Assert.True(userBound.FromUserLinkedFile);
            Assert.Equal(TimingPrecision.WordVerified, userBound.Precision);

            // ClearCache removes cached entries cleanly.
            resolver.ClearCache();
            Assert.Empty(Directory.GetFiles(resolver.VersionedCacheDirectory, "*.json"));
        }
        finally
        {
            if (Directory.Exists(tempRoot)) Directory.Delete(tempRoot, recursive: true);
        }
    }

    private sealed class ControlledDelayLyricProvider(
        Func<TrackQuery, CancellationToken, Task<ProviderLookupResponse>> callback) : ILyricProvider
    {
        public string ProviderName => "ControlledMock";

        public Task<ProviderLookupResponse> LookupCandidatesAsync(TrackQuery query, CancellationToken cancellationToken) =>
            callback(query, cancellationToken);
    }

    private sealed class StubHttpMessageHandler(Func<HttpRequestMessage, HttpResponseMessage> responder) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(responder(request));
    }
}
