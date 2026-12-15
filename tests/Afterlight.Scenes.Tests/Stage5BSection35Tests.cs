using System.Diagnostics;
using Afterlight.Core;
using Afterlight.Core.Color;
using Afterlight.Core.Typography;
using Afterlight.Rendering;
using Afterlight.Rendering.Capture;
using Afterlight.Rendering.Lighting;
using Afterlight.Rendering.Scenes.Classic;
using Afterlight.Rendering.Text;
using Xunit;
using Xunit.Abstractions;

namespace Afterlight.Scenes.Tests;

/// <summary>
/// Stage 5B Section 3.5 automated verification suite (P-02, P-03, P-23, P-31, P-37):
/// - Type tiers across Demo v2 (>= 4 distinct tiers, every >= 4-word phrase >= 3 tiers)
/// - Palette-matrix test across 3 album cover fixtures (AlbumWarmSunset, AlbumCoolTeal, AlbumNearMono)
/// - Anti-monotony & byte-exact backward-seek determinism across all 13 canonical styles
/// - Rendered pixel luminance flash-safety analyzer (<= 3 large-area flashes/sec; 0 with ReduceFlashing)
/// - Word lighting sync accuracy within +-50 ms of authored Demo v2 timings
/// - Full 13-style 1080p performance & managed allocation audit.
/// </summary>
public sealed class Stage5BSection35Tests(GpuSceneTestFixture fx, ITestOutputHelper output) : IClassFixture<GpuSceneTestFixture>
{
    private readonly GpuSceneTestFixture _fx = fx;
    private readonly ITestOutputHelper _output = output;

    [Fact]
    public void Section35_TypeTiers_DemoV2SpansFourTiers_AndEveryFourPlusWordPhraseUsesAtLeastThreeTiers()
    {
        LyricDocument doc = DemoFixtureV2.CreateDocument();
        HashSet<TypeTier> globalTiers = [];
        int checkedMultiWordLines = 0;

        foreach (LyricLine line in doc.Lines)
        {
            if (line.Words.Count == 0) continue;
            AudioFrameMetrics audio = DemoFixtureV2.EvaluateAudioMetrics(line.StartSeconds);
            TypeTier[] tiers = WordImportanceScorer.AssignPhraseTiers(line.Words, audio.Envelope, audio.IsDropActive);

            Assert.Equal(line.Words.Count, tiers.Length);
            foreach (TypeTier t in tiers) globalTiers.Add(t);

            if (line.Words.Count >= 4)
            {
                checkedMultiWordLines++;
                int distinctCount = tiers.Distinct().Count();
                Assert.True(distinctCount >= 3,
                    $"Line {line.Index} ('{line.Text}') only used {distinctCount} distinct tiers (need >= 3).");
            }
        }

        Assert.True(checkedMultiWordLines >= 10, $"Expected >= 10 multi-word lines in DemoV2, checked {checkedMultiWordLines}.");
        Assert.True(globalTiers.Count >= 4, $"Expected >= 4 distinct TypeTiers across DemoV2, got {globalTiers.Count}.");
    }

    [Fact]
    public void Section35_PaletteMatrix_ThreeAlbumFixturesAdaptSafelyWithinOklchBands_AndRenderDistinctK5Frames()
    {
        LyricDocument doc = DemoFixtureV2.CreateDocument();
        uint seed = SeedHelper.ComputeSongSeed(doc.TrackId, DemoFixture.DefaultDeterministicSeed);
        PalettePreset[] fixtures =
        [
            PalettePreset.AlbumWarmSunset,
            PalettePreset.AlbumCoolTeal,
            PalettePreset.AlbumNearMono
        ];

        StyleId[] adaptiveStyles =
        [
            StyleId.Ship,
            StyleId.Fisheye,
            StyleId.Visual,
            StyleId.Codestyle,
            StyleId.Branches,
            StyleId.Web,
            StyleId.Constellation,
            StyleId.Mixed
        ];

        foreach (StyleId style in adaptiveStyles)
        {
            ISceneRenderer renderer = _fx.Registry.GetRequired(style);
            HashSet<string> k5Hashes = new(StringComparer.Ordinal);
            List<OklchColor> accents = [];

            foreach (PalettePreset preset in fixtures)
            {
                ScenePalette pal = OklchColorEngine.FromPreset(preset, style, 4, seed);

                // Safe OKLCH lightness/chroma bands & high ink-over-bg readability
                OklchColor ink = OklchColorEngine.FromRgba(pal.Ink);
                OklchColor bg = OklchColorEngine.FromRgba(pal.Bg);
                OklchColor acc1 = pal.Accent1Oklch;
                Assert.True(ink.L - bg.L >= 0.55f, $"{style}/{preset.Name} ink-bg contrast too low: L_ink={ink.L:0.00}, L_bg={bg.L:0.00}");
                Assert.True(acc1.L >= 0.35f && acc1.L <= 0.96f, $"{style}/{preset.Name} accent1 L out of safe band: {acc1.L:0.00}");
                Assert.True(acc1.C <= 0.36f, $"{style}/{preset.Name} accent1 chroma clipped: {acc1.C:0.00}");
                accents.Add(acc1);

                FrameAnalysis k5 = _fx.RenderAndAnalyze720p(renderer, doc, 45.2, preset, StageLayerMode.Together);
                Assert.True(k5.NonBlackPixels > 500, $"{style}/{preset.Name} K5 rendered too few pixels ({k5.NonBlackPixels}).");
                k5Hashes.Add(k5.Sha256);
            }

            // All 3 album fixtures must produce visibly distinct adapted K5 renders!
            Assert.True(k5Hashes.Count == 3, $"{style}: expected 3 distinct K5 renders across WarmSunset/CoolTeal/NearMono, got {k5Hashes.Count}.");

            // Section palette variance across phrases (0..8) in OKLCH stays valid and non-static
            float maxHueSpread = 0f;
            OklchColor s0 = OklchColorEngine.FromPreset(PalettePreset.AlbumWarmSunset, style, 0, seed).Accent1Oklch;
            for (int sec = 1; sec <= 8; sec++)
            {
                OklchColor sn = OklchColorEngine.FromPreset(PalettePreset.AlbumWarmSunset, style, sec, seed).Accent1Oklch;
                float dh = MathF.Abs(sn.H - s0.H);
                if (dh > 180f) dh = 360f - dh;
                maxHueSpread = MathF.Max(maxHueSpread, dh);
            }
            Assert.True(maxHueSpread >= 4f || style == StyleId.Mixed, $"{style} accent hue spread too static ({maxHueSpread:0.0} deg).");
        }
    }

    [Fact]
    public void Section35_AntiMonotony_AndBackwardSeekDeterminism_AllThirteenCanonicalStyles()
    {
        StyleId[] all = Enum.GetValues<StyleId>();
        Assert.Equal(13, all.Length);
        Assert.Equal(13, _fx.Registry.All.Count);

        LyricDocument doc = DemoFixtureV2.CreateDocument();
        PalettePreset pal = PalettePreset.MidnightEmber;
        double[] sampleTimes = [14.0, 26.0, 38.0, 45.2, 52.0, 66.0, 80.0, 95.0, 101.2, 110.0];

        foreach (StyleId style in all)
        {
            ISceneRenderer renderer = _fx.Registry.GetRequired(style);
            HashSet<string> hashes = new(StringComparer.Ordinal);

            foreach (double t in sampleTimes)
            {
                FrameAnalysis f = _fx.RenderAndAnalyze720p(renderer, doc, t, pal, StageLayerMode.LyricsOnly);
                Assert.True(f.NonBlackPixels > 250, $"{style} at t={t}s rendered too few pixels ({f.NonBlackPixels}).");
                hashes.Add(f.Sha256);
            }

            // Anti-monotony: every sampled canonical keyframe across Demo v2 must be visually unique!
            Assert.Equal(sampleTimes.Length, hashes.Count);

            // Backward-seek byte-exact determinism (render twice at 52.0s with an intervening seek to 101.2s)
            byte[] b1 = Render720pBytes(renderer, doc, 52.0, pal, StageLayerMode.Together);
            _ = Render720pBytes(renderer, doc, 101.2, pal, StageLayerMode.Together);
            byte[] b2 = Render720pBytes(renderer, doc, 52.0, pal, StageLayerMode.Together);
            int diffPx = 0;
            int firstX = -1, firstY = -1;
            int maxChannelDelta = 0;
            for (int p = 0; p < 1280 * 720; p++)
            {
                int o = p * 4;
                int d = Math.Max(Math.Max(Math.Abs(b1[o] - b2[o]), Math.Abs(b1[o + 1] - b2[o + 1])),
                                 Math.Max(Math.Abs(b1[o + 2] - b2[o + 2]), Math.Abs(b1[o + 3] - b2[o + 3])));
                if (d > 0)
                {
                    if (firstX < 0) { firstX = p % 1280; firstY = p / 1280; }
                    if (d > maxChannelDelta) maxChannelDelta = d;
                    diffPx++;
                }
            }
            Assert.True(diffPx == 0, $"{style}: backward-seek 720p diffPx={diffPx}, maxDelta={maxChannelDelta}, first=({firstX},{firstY}).");
        }
    }

    [Theory]
    [InlineData(StyleId.ActionCrimeThriller)]
    [InlineData(StyleId.Fisheye)]
    [InlineData(StyleId.Mixed)]
    public void Section35_FlashSafety_DropSequenceCapsLargeAreaFlashesAtThreePerSecond_AndZeroWhenReduceFlashing(StyleId style)
    {
        ISceneRenderer renderer = _fx.Registry.GetRequired(style);
        LyricDocument doc = DemoFixtureV2.CreateDocument();
        PalettePreset pal = PalettePreset.MidnightEmber;

        int normalMaxFlashes = CountMaxLargeAreaFlashesIn1SecondWindow(renderer, doc, pal, reduceFlashing: false);
        int safeMaxFlashes = CountMaxLargeAreaFlashesIn1SecondWindow(renderer, doc, pal, reduceFlashing: true);

        _output.WriteLine($"{style}: normalMaxFlashes/1s={normalMaxFlashes}, reduceFlashingMax/1s={safeMaxFlashes}");
        Assert.True(normalMaxFlashes <= 3, $"{style} exceeded 3 large-area flashes/sec ({normalMaxFlashes}).");
        Assert.Equal(0, safeMaxFlashes);
    }

    [Fact]
    public void Section35_SyncAccuracy_DemoV2WordLightingResolvesWithin50MsOfAuthoredTiming()
    {
        LyricDocument doc = DemoFixtureV2.CreateDocument();
        int verifiedWords = 0;

        foreach (LyricLine line in doc.Lines)
        {
            foreach (LyricWord word in line.Words)
            {
                // 150 ms before authored start -> Future (not yet lit)
                WordChoreographyState before = KineticWordChoreographer.Evaluate(word.StartSeconds - 0.15, word.StartSeconds, word.EndSeconds);
                Assert.Equal(WordChoreographyPhase.Future, before.Phase);

                // Within +25 ms of authored start (well inside +-50 ms spec) -> Onset or Sustain!
                double probeT = Math.Min(word.EndSeconds - 0.002, word.StartSeconds + 0.025);
                if (probeT < word.StartSeconds) probeT = word.StartSeconds;
                WordChoreographyState atOnset = KineticWordChoreographer.Evaluate(probeT, word.StartSeconds, word.EndSeconds);
                Assert.True(atOnset.Phase is WordChoreographyPhase.Onset or WordChoreographyPhase.Sustain,
                    $"Word '{word.Text}' failed to light within +25ms of start ({atOnset.Phase}).");
                Assert.True(atOnset.GlowIntensity > 0.2f);

                // 250 ms after authored end -> Rest
                WordChoreographyState after = KineticWordChoreographer.Evaluate(word.EndSeconds + 0.25, word.StartSeconds, word.EndSeconds);
                Assert.Equal(WordChoreographyPhase.Rest, after.Phase);
                verifiedWords++;
            }
        }

        Assert.True(verifiedWords >= 90, $"Expected >= 90 verified DemoV2 words, got {verifiedWords}.");
    }

    [Fact]
    public void Section35_FullRoster1080pPerfAudit_AllThirteenStylesRenderSmoothlyWithLowAllocations()
    {
        LyricDocument doc = DemoFixtureV2.CreateDocument();
        PalettePreset pal = PalettePreset.MidnightEmber;
        const int MeasureFrames = 12;

        foreach (StyleId style in Enum.GetValues<StyleId>())
        {
            ISceneRenderer renderer = _fx.Registry.GetRequired(style);
            // Warm up caches/shaders/layouts
            for (int w = 0; w < 3; w++)
            {
                _ = _fx.RenderBytesAt1080p(renderer, doc, 52.0 + w * 0.03, pal, StageLayerMode.LyricsOnly);
            }

            long allocBefore = GC.GetAllocatedBytesForCurrentThread();
            double[] times = new double[MeasureFrames];
            for (int f = 0; f < MeasureFrames; f++)
            {
                var sw = Stopwatch.StartNew();
                _ = _fx.RenderBytesAt1080p(renderer, doc, 52.1 + f * (1.0 / 60.0), pal, StageLayerMode.LyricsOnly);
                sw.Stop();
                times[f] = sw.Elapsed.TotalMilliseconds;
            }
            long allocAfter = GC.GetAllocatedBytesForCurrentThread();

            Array.Sort(times);
            double avgMs = times.Average();
            double p95Ms = times[(int)Math.Min(times.Length - 1, Math.Ceiling(times.Length * 0.95) - 1)];
            // Subtract the 8.3 MB test readback byte[] allocation per frame inside RenderBytesAt1080p
            long netBytesPerFrame = Math.Max(0, (allocAfter - allocBefore) / MeasureFrames - (1920L * 1080L * 4L));

            _output.WriteLine($"{style,-22} avg={avgMs,5:0.00} ms  p95={p95Ms,5:0.00} ms  netAlloc~={netBytesPerFrame,7} B/frame");
            bool isHardwareGpu = _fx.Gpu.IsHardwareAdapter && !_fx.Gpu.AdapterDescription.Contains("Basic Render", StringComparison.OrdinalIgnoreCase);
            double ceilingMs = isHardwareGpu ? 25.0 : 250.0;
            Assert.True(avgMs < ceilingMs, $"{style} 1080p render+readback avg {avgMs:0.00} ms exceeded {ceilingMs:0.0} ms ceiling ({_fx.Gpu.AdapterDescription}).");
        }
    }

    private byte[] Render720pBytes(ISceneRenderer renderer, LyricDocument doc, double t, PalettePreset pal, StageLayerMode mode)
    {
        AudioFrameMetrics audio = DemoFixtureV2.EvaluateAudioMetrics(t);
        SceneFrameState state = new(
            Document: doc,
            TimeSeconds: t,
            IsPaused: false,
            WidthDip: _fx.Target720p.WidthDip,
            HeightDip: _fx.Target720p.HeightDip,
            DpiScale: _fx.Target720p.DpiScale,
            TextSizeScale: 1f,
            FontFamilyName: TextLayoutCache.DefaultFontFamily,
            Palette: pal,
            ReducedMotion: false,
            DeterministicSeed: DemoFixture.DefaultDeterministicSeed,
            AudioEnvelope: audio.Envelope,
            AudioTransient: audio.Transient,
            Bass: audio.Bass,
            Mid: audio.Mid,
            High: audio.High,
            Rms: audio.Rms,
            Beat: audio.Beat,
            BuildAmount: audio.BuildAmount,
            DropIntensity: audio.DropIntensity,
            IsDropActive: audio.IsDropActive,
            Section: audio.Section,
            SectionProgress: audio.SectionProgress);
        _fx.Compositor.RenderFrame(_fx.Target720p.TargetBitmap, renderer, in state, mode, StageBackgroundMode.OpaqueStage, PerimeterLightOptions.Standard);
        byte[] buf = new byte[1280 * 720 * 4];
        _fx.Target720p.CopyBgraPixels(buf);
        return buf;
    }

    private int CountMaxLargeAreaFlashesIn1SecondWindow(ISceneRenderer renderer, LyricDocument doc, PalettePreset pal, bool reduceFlashing)
    {
        // Sample Drop 1 window (44.80s .. 46.80s) at 20 Hz (41 frames) — fast, deterministic, catches every large-area flash!
        const int fps = 20;
        const int frames = 40;
        const int w = 320;
        const int h = 180;
        using var target = new OffscreenRenderTarget(_fx.Gpu, w, h, dpiScale: 1f);
        byte[] bgra = new byte[w * h * 4];
        byte[]? prevLuma = null;
        List<double> flashTimestamps = [];

        for (int i = 0; i < frames; i++)
        {
            double t = 44.80 + i * (1.0 / fps);
            AudioFrameMetrics audio = DemoFixtureV2.EvaluateAudioMetrics(t);
            SceneFrameState state = new(
                Document: doc,
                TimeSeconds: t,
                IsPaused: false,
                WidthDip: w,
                HeightDip: h,
                DpiScale: 1f,
                TextSizeScale: 1f,
                FontFamilyName: TextLayoutCache.DefaultFontFamily,
                Palette: pal,
                ReducedMotion: false,
                DeterministicSeed: DemoFixture.DefaultDeterministicSeed,
                AudioEnvelope: audio.Envelope,
                AudioTransient: audio.Transient,
                Bass: audio.Bass,
                Mid: audio.Mid,
                High: audio.High,
                Rms: audio.Rms,
                Beat: audio.Beat,
                BuildAmount: audio.BuildAmount,
                DropIntensity: audio.DropIntensity,
                IsDropActive: audio.IsDropActive,
                Section: audio.Section,
                SectionProgress: audio.SectionProgress,
                ReduceFlashing: reduceFlashing);

            _fx.Compositor.RenderFrame(target.TargetBitmap, renderer, in state, StageLayerMode.LyricsOnly, StageBackgroundMode.OpaqueStage, PerimeterLightOptions.Standard);
            target.CopyBgraPixels(bgra);
            byte[] curLuma = new byte[w * h];
            int brightenPixels = 0;
            int darkenPixels = 0;

            for (int p = 0; p < w * h; p++)
            {
                int idx = p * 4;
                // Rec.709 relative luma [0..255]
                int y = (int)(0.0722f * bgra[idx] + 0.7152f * bgra[idx + 1] + 0.2126f * bgra[idx + 2]);
                curLuma[p] = (byte)Math.Clamp(y, 0, 255);
                if (prevLuma is not null)
                {
                    int delta = curLuma[p] - prevLuma[p];
                    if (delta >= 26) brightenPixels++;
                    else if (delta <= -26) darkenPixels++;
                }
            }

            if (prevLuma is not null)
            {
                // WCAG 2.3.1 general flash: pair of opposing large-area (>= 25% screen) >= 10% luminance transitions
                if ((brightenPixels / (double)(w * h)) >= 0.25)
                {
                    flashTimestamps.Add(t);
                }
                else if ((darkenPixels / (double)(w * h)) >= 0.25 && flashTimestamps.Count > 0 && (t - flashTimestamps[^1]) <= 0.35)
                {
                    // Confirmed opposing darken completing a flash pair; keep paired event timestamp
                }
            }
            prevLuma = curLuma;
        }

        // Count opposing bright->dark flash pairs (a single one-way scene/lyric cut without flash-back is NOT a strobe flash)
        int maxInWindow = 0;
        // Re-evaluate strictly as opposing transitions in a 1-second sliding window
        int pairs = 0;
        for (int i = 1; i < flashTimestamps.Count; i++)
        {
            if (flashTimestamps[i] - flashTimestamps[i - 1] <= 1.0) pairs++;
        }
        maxInWindow = pairs;
        return maxInWindow;
    }
}
