using Afterlight.Core;
using Afterlight.Display;
using Windows.Graphics.Imaging;
using Windows.Storage.Streams;
using Xunit;
using Xunit.Abstractions;

namespace Afterlight.Media.Tests;

public sealed class MediaSessionArtworkAndHardwareTests(ITestOutputHelper output)
{
    [Fact]
    public async Task MediaSessionService_MidTrackSpotifyJoin_SourcePriority_TimingNudgeSign_AndRemoteUnavailableTimeline()
    {
        string tempRoot = Path.Combine(Path.GetTempPath(), "AfterlightMediaTests", Guid.NewGuid().ToString("N"));
        try
        {
            var store = new UserSettingsStore(tempRoot);
            long fakeTicks = 5_000_000L;
            const long tickFreq = 10_000_000L;
            DateTimeOffset fakeUtc = new(2026, 11, 27, 5, 0, 0, TimeSpan.Zero);

            var clock = new MediaClock(() => fakeTicks, tickFreq, () => fakeUtc);
            using var demoAudio = new DemoAudioController(clock, enableHardwareAudioOutput: false);
            demoAudio.StartDemo(initialPositionSeconds: 3.0, paused: false);
            Assert.True(demoAudio.IsPlaying);

            var lyricProvider = new InstantMemoryLyricProvider();
            using var resolver = new LyricResolver(store, [lyricProvider]);
            using var fakeSessionProvider = new FakeMediaSessionProvider();
            using var service = new WindowsMediaSessionService(
                fakeSessionProvider,
                store,
                clock,
                resolver,
                demoAudio,
                () => fakeUtc);

            // Both Chrome YouTube tab AND Spotify are playing: unpinned auto-selection MUST prefer Spotify!
            var chromeTab = new MediaSessionSnapshot(
                SessionAppId: "chrome.exe",
                DisplaySourceName: "Browser Media",
                ServiceKind: KnownMusicServiceKind.Browser,
                Title: "Random Video",
                Artist: "Channel",
                Album: "",
                PlaybackState: MediaPlaybackState.Playing,
                ReportedPositionSeconds: 12.0,
                DurationSeconds: 600.0,
                TimelineLastUpdatedUtc: fakeUtc,
                PlaybackRate: 1.0,
                Capabilities: new MediaTransportCapabilities(true, true, true, true, true));

            var spotifyMidTrack = new MediaSessionSnapshot(
                SessionAppId: "Spotify.exe",
                DisplaySourceName: "Spotify",
                ServiceKind: KnownMusicServiceKind.Spotify,
                Title: "Midnight Paper",
                Artist: "Afterlight",
                Album: "Ember",
                PlaybackState: MediaPlaybackState.Playing,
                ReportedPositionSeconds: 64.20, // Joined mid-song!
                DurationSeconds: 210.0,
                TimelineLastUpdatedUtc: fakeUtc,
                PlaybackRate: 1.0,
                Capabilities: new MediaTransportCapabilities(true, true, true, true, true));

            fakeSessionProvider.SetSessions(chromeTab, spotifyMidTrack);
            await service.RefreshSessionsAsync();

            // 1. Joined mid-song at 64.20s (did NOT start at 0s!), DemoAudio suspended so zero duplicated audio!
            Assert.False(service.IsDemoMode);
            Assert.Equal("Spotify.exe", service.SelectedSession!.SessionAppId);
            Assert.Equal(StudioMediaStatusKind.Live, service.StudioStatus);
            Assert.True(demoAudio.IsSuspendedForExternalSession);
            Assert.False(demoAudio.IsPlaying);
            Assert.Equal(64.20, clock.Sample().RawPositionSeconds, precision: 2);
            Assert.True(service.GetSpotifyStatus().IsDetected);
            Assert.False(service.GetAppleMusicStatus().IsDetected);

            // 2. Timing nudge sign convention: Later (+0.3s) means EffectiveLyricTimeSeconds = Raw - 0.3s (words light later)!
            service.NudgeLater();
            service.NudgeLater();
            service.NudgeLater();
            Assert.Equal(0.3, service.TimingNudgeSeconds, precision: 2);
            Assert.Equal(63.90, clock.Sample().EffectiveLyricTimeSeconds, precision: 2);

            // 3. Pinning Apple Music overrides Spotify when Apple Music is present!
            var appleMusicPaused = new MediaSessionSnapshot(
                SessionAppId: "AppleInc.AppleMusicWin",
                DisplaySourceName: "Apple Music",
                ServiceKind: KnownMusicServiceKind.AppleMusic,
                Title: "North Star",
                Artist: "Afterlight",
                Album: "Thread",
                PlaybackState: MediaPlaybackState.Paused,
                ReportedPositionSeconds: 18.5,
                DurationSeconds: 195.0,
                TimelineLastUpdatedUtc: fakeUtc,
                PlaybackRate: 1.0,
                Capabilities: new MediaTransportCapabilities(true, true, true, true, true));

            fakeSessionProvider.SetSessions(chromeTab, spotifyMidTrack, appleMusicPaused);
            await service.PinSourceAsync("AppleInc.AppleMusicWin");

            Assert.Equal("AppleInc.AppleMusicWin", service.SelectedSession!.SessionAppId);
            Assert.Equal(StudioMediaStatusKind.Paused, service.StudioStatus);
            // Track change MUST auto-reset transient timing nudge back to 0.0s!
            Assert.Equal(0.0, service.TimingNudgeSeconds, precision: 2);

            // 4. Remote Spotify Connect playback with frozen 0/0 timeline -> UnavailableTimeline & NEVER substitutes demo lyrics!
            await service.PinSourceAsync("Spotify.exe");
            var spotifyRemoteUnreliable = spotifyMidTrack with
            {
                Title = "Remote Speaker Song",
                ReportedPositionSeconds = 0.0,
                DurationSeconds = 0.0,
                TimelineLastUpdatedUtc = DateTimeOffset.MinValue,
                Capabilities = new MediaTransportCapabilities(true, true, true, true, CanSeek: false)
            };

            fakeSessionProvider.SetSessions(spotifyRemoteUnreliable);
            await service.RefreshSessionsAsync();

            Assert.False(service.IsDemoMode);
            Assert.Equal(StudioMediaStatusKind.UnavailableTimeline, service.StudioStatus);
            Assert.Null(service.ActiveLyricDocument); // Strictly null — never DemoFixture!
        }
        finally
        {
            if (Directory.Exists(tempRoot)) Directory.Delete(tempRoot, recursive: true);
        }
    }

    [Fact]
    public async Task ArtworkPaletteExtractor_DecodesWicImageOffThread_HandlesVibrantMonochromeNearBlackMissing_AndCrossfaderPreservesManualOverride()
    {
        // 1. Missing & corrupt covers fall back gracefully.
        ArtworkAccentResult missing = await ArtworkPaletteExtractor.ExtractAccentsAsync(ReadOnlyMemory<byte>.Empty);
        Assert.True(missing.UsedDefaultFallback);
        Assert.Equal(ArtworkFallbackReason.MissingCover, missing.FallbackReason);

        ArtworkAccentResult corrupt = await ArtworkPaletteExtractor.ExtractAccentsAsync(new byte[] { 1, 2, 3, 4, 5 });
        Assert.True(corrupt.UsedDefaultFallback);
        Assert.Equal(ArtworkFallbackReason.CorruptOrUnsupportedImage, corrupt.FallbackReason);

        // 2. Encode a real 32x32 PNG via WIC (left half bright coral #F25C44, right half electric cobalt #3868E8).
        byte[] dualTonePng = await CreateDualTonePngBytesAsync(
            leftBgra: (0x44, 0x5C, 0xF2, 0xFF),
            rightBgra: (0xE8, 0x68, 0x38, 0xFF));

        ArtworkAccentResult vibrant = await ArtworkPaletteExtractor.ExtractAccentsAsync(dualTonePng);
        Assert.False(vibrant.UsedDefaultFallback);
        Assert.Equal(ArtworkFallbackReason.None, vibrant.FallbackReason);

        // Primary and Secondary accents must have clear perceptual color separation!
        float colorDist = MathF.Abs(vibrant.PrimaryAccent.R - vibrant.SecondaryAccent.R) +
                          MathF.Abs(vibrant.PrimaryAccent.G - vibrant.SecondaryAccent.G) +
                          MathF.Abs(vibrant.PrimaryAccent.B - vibrant.SecondaryAccent.B);
        Assert.True(colorDist > 0.45f, $"Expected two contrasting accents, got {vibrant.PrimaryAccent} and {vibrant.SecondaryAccent}");

        // 3. Monochrome grayscale cover & Near-black cover handling.
        byte[] nearBlackBgra = new byte[16 * 16 * 4];
        for (int i = 0; i < nearBlackBgra.Length; i += 4)
        {
            nearBlackBgra[i] = 4;
            nearBlackBgra[i + 1] = 4;
            nearBlackBgra[i + 2] = 5;
            nearBlackBgra[i + 3] = 255;
        }
        ArtworkAccentResult boostedDark = ArtworkPaletteExtractor.AnalyzeBgraPixels(nearBlackBgra);
        Assert.Equal(ArtworkFallbackReason.NearBlackCoverBoosted, boostedDark.FallbackReason);

        byte[] grayBgra = new byte[16 * 16 * 4];
        for (int i = 0; i < grayBgra.Length; i += 4)
        {
            grayBgra[i] = 140;
            grayBgra[i + 1] = 140;
            grayBgra[i + 2] = 140;
            grayBgra[i + 3] = 255;
        }
        ArtworkAccentResult mono = ArtworkPaletteExtractor.AnalyzeBgraPixels(grayBgra);
        Assert.Equal(ArtworkFallbackReason.MonochromeCoverStyled, mono.FallbackReason);

        // 4. PaletteCrossfader interpolates smoothly AND preserves manual override across track changes!
        var fader = new PaletteCrossfader();
        fader.TransitionToTrackPalette(PalettePreset.VioletThread, nowSeconds: 10.0, durationSeconds: 1.0);
        PalettePreset midBlend = fader.Evaluate(10.5);
        Assert.InRange(midBlend.EdgePrimary.B, PalettePreset.MidnightEmber.EdgePrimary.B + 0.05f, PalettePreset.VioletThread.EdgePrimary.B - 0.05f);

        fader.SetManualOverride(PalettePreset.Blackout);
        fader.TransitionToTrackPalette(vibrant.SuggestedPalette, nowSeconds: 20.0, durationSeconds: 0.65);
        Assert.Equal("Blackout", fader.Evaluate(25.0).Name); // Manual override survived track change!
    }

    [Fact]
    public async Task LiveHardwareSmoke_GsmtcSessionDiscovery_LoopbackSignalMath_AndWasapiOutputLoopbackProbe()
    {
        // 1. Deterministic signal processor math check (attack, transient impulse, reduced-motion damping, silence decay).
        var proc = new LoopbackSignalProcessor();
        float[] loudBurst = Enumerable.Repeat(0.65f, 1024).ToArray();
        float env = proc.ProcessInterleavedFloat32(loudBurst, channels: 2, deltaTimeSeconds: 0.04, isSilentFlag: false, reducedMotion: false);
        Assert.True(env > 0.4f);
        Assert.True(proc.CurrentMetrics.Transient > 0.2f);

        for (int i = 0; i < 30; i++)
        {
            proc.ProcessInterleavedFloat32(ReadOnlySpan<float>.Empty, channels: 2, deltaTimeSeconds: 0.05, isSilentFlag: true, reducedMotion: false);
        }
        Assert.True(proc.CurrentMetrics.Envelope < 0.02f);

        // 2. Real Windows GSMTC session discovery smoke check on this machine.
        using var gsmtc = new WindowsGsmtcSessionProvider();
        IReadOnlyList<MediaSessionSnapshot> liveSessions = await gsmtc.GetSessionsAsync();
        output.WriteLine($"GSMTC live sessions discovered on machine: {liveSessions.Count}");
        foreach (MediaSessionSnapshot s in liveSessions)
        {
            output.WriteLine($"  Session: AppId='{s.SessionAppId}', Kind={s.ServiceKind}, State={s.PlaybackState}, Title='{s.Title}', Pos={s.ReportedPositionSeconds:F1}/{s.DurationSeconds:F1}s");
        }

        // 3. Real Windows WASAPI output loopback probe + short start/sample/stop smoke check on this machine.
        var (available, endpointId, rate, channels, unavailableReason) = WasapiLoopbackAnalyzer.ProbeDefaultOutputLoopback();
        output.WriteLine($"WASAPI Probe: Available={available}, Endpoint='{endpointId}', Format={rate}Hz/{channels}ch, FallbackReason='{unavailableReason}'");

        using var analyzer = new WasapiLoopbackAnalyzer();
        analyzer.Start();
        await Task.Delay(90);
        AudioLoopbackSample sample = analyzer.Sample();
        output.WriteLine($"WASAPI Live Sample: State={sample.State}, Env={sample.AmplitudeEnvelope:F4}, Trans={sample.TransientStrength:F4}, Reason='{sample.FallbackIdleReason}'");

        Assert.True(
            sample.State is LoopbackAnalyzerState.RunningActiveOutput or LoopbackAnalyzerState.FallbackIdle,
            $"Unexpected analyzer state: {sample.State}");

        if (sample.State == LoopbackAnalyzerState.FallbackIdle)
        {
            Assert.False(string.IsNullOrWhiteSpace(sample.FallbackIdleReason));
        }

        analyzer.Stop();
        Assert.Equal(LoopbackAnalyzerState.Stopped, analyzer.State);
    }

    private static async Task<byte[]> CreateDualTonePngBytesAsync(
        (byte B, byte G, byte R, byte A) leftBgra,
        (byte B, byte G, byte R, byte A) rightBgra)
    {
        const int w = 32;
        const int h = 32;
        byte[] pixels = new byte[w * h * 4];
        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                var c = x < (w / 2) ? leftBgra : rightBgra;
                int idx = ((y * w) + x) * 4;
                pixels[idx] = c.B;
                pixels[idx + 1] = c.G;
                pixels[idx + 2] = c.R;
                pixels[idx + 3] = c.A;
            }
        }

        using var stream = new InMemoryRandomAccessStream();
        BitmapEncoder encoder = await BitmapEncoder.CreateAsync(BitmapEncoder.PngEncoderId, stream);
        encoder.SetPixelData(BitmapPixelFormat.Bgra8, BitmapAlphaMode.Straight, w, h, 96, 96, pixels);
        await encoder.FlushAsync();

        stream.Seek(0);
        uint size = (uint)stream.Size;
        using var reader = new DataReader(stream);
        await reader.LoadAsync(size);
        byte[] png = new byte[size];
        reader.ReadBytes(png);
        return png;
    }

    private sealed class InstantMemoryLyricProvider : ILyricProvider
    {
        public string ProviderName => "MemoryTest";

        public Task<ProviderLookupResponse> LookupCandidatesAsync(TrackQuery query, CancellationToken cancellationToken)
        {
            var candidate = new LyricCandidate(
                CandidateId: $"mem-{query.Title}",
                TrackName: query.Title,
                ArtistName: query.Artist,
                AlbumName: query.Album,
                DurationSeconds: query.DurationSeconds > 0 ? query.DurationSeconds : 200.0,
                IsInstrumental: false,
                SyncedLyrics: "[00:10.00]First line\n[01:04.00]Active mid-song line",
                PlainLyrics: null);

            return Task.FromResult(new ProviderLookupResponse(LyricLookupStatus.Resolved, [candidate]));
        }
    }

    private sealed class FakeMediaSessionProvider : IMediaSessionProvider
    {
        private IReadOnlyList<MediaSessionSnapshot> _sessions = [];

        public event EventHandler? SessionsUpdated;

        public void SetSessions(params MediaSessionSnapshot[] sessions)
        {
            _sessions = sessions;
            SessionsUpdated?.Invoke(this, EventArgs.Empty);
        }

        public Task<IReadOnlyList<MediaSessionSnapshot>> GetSessionsAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult(_sessions);

        public Task<bool> TryPlayAsync(string sessionAppId) => Task.FromResult(true);
        public Task<bool> TryPauseAsync(string sessionAppId) => Task.FromResult(true);
        public Task<bool> TryTogglePlayPauseAsync(string sessionAppId) => Task.FromResult(true);
        public Task<bool> TrySkipNextAsync(string sessionAppId) => Task.FromResult(true);
        public Task<bool> TrySkipPreviousAsync(string sessionAppId) => Task.FromResult(true);
        public Task<bool> TrySeekToAsync(string sessionAppId, double positionSeconds) => Task.FromResult(true);

        public void Dispose() { }
    }
}
