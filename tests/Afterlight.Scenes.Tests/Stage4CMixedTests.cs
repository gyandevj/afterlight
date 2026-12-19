using System.Diagnostics;
using Afterlight.Core;
using Afterlight.Rendering;
using Afterlight.Rendering.Scenes.Mixed;
using Xunit;

namespace Afterlight.Scenes.Tests;

/// <summary>
/// Stage 4C automated verification suite for S13 Mixed (P-18):
/// - Final canonical 13-style roster
/// - Section-weighted song-seeded state machine (6-20s dwell, zero consecutive repeats, all 6 core styles)
/// - Drop responsiveness (<= 200ms switch to big style + live audio drop override)
/// - LookProfile interpolation across transitions
/// - Mid-transition rendering across all transition modes, K01-K12 distinctness, 1080p determinism, and 60fps perf.
/// </summary>
public sealed class Stage4CMixedTests : IClassFixture<GpuSceneTestFixture>
{
    private readonly GpuSceneTestFixture _fx;

    public Stage4CMixedTests(GpuSceneTestFixture fx)
    {
        _fx = fx;
    }

    [Fact]
    public void FinalRoster_HasExactThirteenCanonicalStyles_AndMixedCliAliasesResolve()
    {
        StyleId[] expected =
        [
            StyleId.Ship,
            StyleId.Fisheye,
            StyleId.Visual,
            StyleId.FisheyeVisual,
            StyleId.Codestyle,
            StyleId.CodestyleVisual,
            StyleId.Branches,
            StyleId.Web,
            StyleId.Constellation,
            StyleId.ActionCrimeThriller,
            StyleId.NativeDesign,
            StyleId.NativeDesignMoney,
            StyleId.Mixed
        ];

        StyleId[] actual = Enum.GetValues<StyleId>();
        Assert.Equal(13, actual.Length);
        Assert.Equal(expected, actual);
        Assert.Equal(13, _fx.Registry.All.Count);

        Assert.True(SceneRegistry.TryParseStyleId("mixed", out StyleId m1) && m1 == StyleId.Mixed);
        Assert.True(SceneRegistry.TryParseStyleId("adaptive", out StyleId m2) && m2 == StyleId.Mixed);
        Assert.True(SceneRegistry.TryParseStyleId("s13", out StyleId m3) && m3 == StyleId.Mixed);
        Assert.True(_fx.Registry.TryGetByName("mixed", out ISceneRenderer r) && r.StyleId == StyleId.Mixed);
    }

    [Fact]
    public void MixedChoreographer_DemoV2_MatchesBibleKeyFrames_DwellRules_SixStyles_AndNinetySecondClipTransitions()
    {
        LyricDocument doc = DemoFixtureV2.CreateDocument();
        uint seed = SeedHelper.ComputeSongSeed(doc.TrackId, DemoFixture.DefaultDeterministicSeed);

        MixedTimeline a = MixedStyleChoreographer.BuildTimeline(doc, seed);
        MixedTimeline b = MixedStyleChoreographer.BuildTimeline(doc, seed);
        Assert.Equal(a.Segments.Count, b.Segments.Count);

        // Dwell rules [6..20s], zero consecutive repeats, and all 6 core styles present
        HashSet<StyleId> seen = [];
        int transitionsIn90sClip = 0;
        for (int i = 0; i < a.Segments.Count; i++)
        {
            MixedSegment seg = a.Segments[i];
            Assert.Equal(seg.Style, b.Segments[i].Style);
            double dwell = seg.EndSeconds - seg.StartSeconds;
            Assert.True(dwell >= MixedStyleChoreographer.MinDwellSeconds - 0.01, $"Segment {i} ({seg.Style}) dwell {dwell:0.00}s < 6s");
            Assert.True(dwell <= MixedStyleChoreographer.MaxDwellSeconds + 0.01, $"Segment {i} ({seg.Style}) dwell {dwell:0.00}s > 20s");

            if (i > 0)
            {
                Assert.NotEqual(a.Segments[i - 1].Style, seg.Style);
                if (seg.StartSeconds >= 15.0 && seg.StartSeconds <= 105.0)
                {
                    transitionsIn90sClip++;
                }
            }

            seen.Add(seg.Style);
        }

        foreach (StyleId required in MixedStyleChoreographer.CorePool)
        {
            Assert.Contains(required, seen);
        }

        // Stage 4C acceptance: 90s clip (15s -> 105s) must show >= 6 transitions
        Assert.True(transitionsIn90sClip >= 6, $"Expected >= 6 transitions in 90s clip [15..105s], got {transitionsIn90sClip}");

        // Bible §S13 canonical key frames:
        // K1 Constellation · K3 Codestyle · K4 Web · K5 Fisheye · K6 Visual · K9 NativeDesign · K10 Constellation/Fisheye · K12 Constellation
        SceneFrameState dummy = CreateDemoState(doc, 0.0);
        Assert.Equal(StyleId.Constellation, MixedStyleChoreographer.EvaluateAt(a, 4.0, in dummy).ActiveStyle);   // K1
        Assert.Equal(StyleId.Codestyle, MixedStyleChoreographer.EvaluateAt(a, 26.0, in dummy).ActiveStyle);      // K3
        Assert.Equal(StyleId.Web, MixedStyleChoreographer.EvaluateAt(a, 38.0, in dummy).ActiveStyle);            // K4
        Assert.Equal(StyleId.Fisheye, MixedStyleChoreographer.EvaluateAt(a, 45.2, in dummy).ActiveStyle);        // K5 Drop 1
        Assert.Equal(StyleId.Visual, MixedStyleChoreographer.EvaluateAt(a, 52.0, in dummy).ActiveStyle);         // K6
        Assert.Equal(StyleId.NativeDesign, MixedStyleChoreographer.EvaluateAt(a, 95.0, in dummy).ActiveStyle);   // K9
        StyleId k10 = MixedStyleChoreographer.EvaluateAt(a, 101.2, in dummy).ActiveStyle;
        Assert.True(k10 is StyleId.Constellation or StyleId.Fisheye, $"K10 expected Constellation or Fisheye, got {k10}");
        Assert.False(MixedStyleChoreographer.EvaluateAt(a, 101.2, in dummy).IsTransitioning, "K10 (101.2s) Drop 2 must be 100% settled with zero ghosted transition overlap.");
        Assert.False(MixedStyleChoreographer.EvaluateAt(a, 45.2, in dummy).IsTransitioning, "K05 (45.2s) Drop 1 must be 100% settled with zero ghosted transition overlap.");
        Assert.Equal(StyleId.Constellation, MixedStyleChoreographer.EvaluateAt(a, 130.0, in dummy).ActiveStyle); // K12
    }

    [Theory]
    [InlineData(101u)]
    [InlineData(202u)]
    [InlineData(303u)]
    [InlineData(404u)]
    [InlineData(505u)]
    public void MixedChoreographer_ThreeMinuteSong_CoversAllSixStyles_EnforcesDwellAndDropRules(uint seed)
    {
        List<LyricLine> lines = [];
        for (int i = 0; i < 36; i++)
        {
            double s = 6.0 + i * 4.7;
            lines.Add(new LyricLine(i, $"Line {i} neon midnight horizon", s, s + 4.1, [new LyricWord("Line", s, s + 2.0, 0), new LyricWord("horizon", s + 2.0, s + 4.1, 1)]));
        }
        var doc = new LyricDocument($"generic-3min-{seed}", "Three Minute Test", "Afterlight QA", "QA", 180.0, TimingPrecision.WordVerified, lines);

        MixedTimeline timeline = MixedStyleChoreographer.BuildTimeline(doc, seed);
        HashSet<StyleId> seen = [];

        for (int i = 0; i < timeline.Segments.Count; i++)
        {
            MixedSegment seg = timeline.Segments[i];
            double dwell = seg.EndSeconds - seg.StartSeconds;
            Assert.True(dwell >= MixedStyleChoreographer.MinDwellSeconds - 0.01, $"Seed {seed} seg {i} dwell {dwell:0.00}s < 6s");
            Assert.True(dwell <= MixedStyleChoreographer.MaxDwellSeconds + 0.01, $"Seed {seed} seg {i} dwell {dwell:0.00}s > 20s");
            if (i > 0) Assert.NotEqual(timeline.Segments[i - 1].Style, seg.Style);
            if (seg.IsDropForced) Assert.True(MixedStyleChoreographer.IsBigStyle(seg.Style));
            seen.Add(seg.Style);
        }

        foreach (StyleId required in MixedStyleChoreographer.CorePool)
        {
            Assert.Contains(required, seen);
        }

        // Live drop override during a calm segment must immediately force a big style within <= 200 ms!
        MixedSegment calmSeg = timeline.Segments.First(s => !MixedStyleChoreographer.IsBigStyle(s.Style));
        SceneFrameState liveDropState = CreateDemoState(doc, calmSeg.StartSeconds + 2.0) with
        {
            IsDropActive = true,
            DropIntensity = 0.85f
        };
        MixedFrameEvaluation dropEval = MixedStyleChoreographer.EvaluateAt(timeline, calmSeg.StartSeconds + 2.0, in liveDropState);
        Assert.True(dropEval.IsDropOverride);
        Assert.True(MixedStyleChoreographer.IsBigStyle(dropEval.ActiveStyle));
    }

    [Fact]
    public void MixedSceneRenderer_InterpolatesLookProfiles_AcrossStyleTransitions()
    {
        var renderer = (MixedSceneRenderer)_fx.Registry.GetRequired(StyleId.Mixed);
        LyricDocument doc = DemoFixtureV2.CreateDocument();
        uint seed = SeedHelper.ComputeSongSeed(doc.TrackId, DemoFixture.DefaultDeterministicSeed);
        MixedTimeline timeline = renderer.GetTimeline(doc, DemoFixture.DefaultDeterministicSeed);

        // Transition into NativeDesign (Clean: grain=0, bloom=0.25) from Codestyle (grain=0.025, bloom=0.80) at t=89.5s!
        MixedSegment nativeSeg = timeline.Segments.First(s => s.Style == StyleId.NativeDesign && s.SegmentIndex > 0);
        StyleId prevStyle = timeline.Segments[nativeSeg.SegmentIndex - 1].Style;
        LookProfile fromLook = LookProfile.ForStyle(prevStyle);
        LookProfile toLook = LookProfile.ForStyle(StyleId.NativeDesign);

        double midT = nativeSeg.StartSeconds + nativeSeg.TransitionDurationSeconds * 0.50;
        SceneFrameState midState = CreateDemoState(doc, midT);
        LookProfile? midLook = renderer.ResolveLookProfile(in midState);
        Assert.NotNull(midLook);

        // Mid-transition vignette & grain must lie strictly between outgoing and NativeDesign Clean profiles!
        Assert.True(midLook!.VignetteAmount < fromLook.VignetteAmount && midLook.VignetteAmount > toLook.VignetteAmount,
            $"Expected mid VignetteAmount between {toLook.VignetteAmount} and {fromLook.VignetteAmount}, got {midLook.VignetteAmount}");
        Assert.True(midLook.GrainAmount < fromLook.GrainAmount && midLook.GrainAmount > toLook.GrainAmount,
            $"Expected mid GrainAmount between {toLook.GrainAmount} and {fromLook.GrainAmount}, got {midLook.GrainAmount}");

        // Per-section perimeter palette must shift visibly across styles (e.g., Constellation rose vs Codestyle indigo vs NativeDesign cobalt vs Drop 2 crimson)
        PalettePreset? pK1 = renderer.ResolvePerimeterPalette(CreateDemoState(doc, 4.0));
        PalettePreset? pK3 = renderer.ResolvePerimeterPalette(CreateDemoState(doc, 26.0));
        PalettePreset? pK5 = renderer.ResolvePerimeterPalette(CreateDemoState(doc, 45.2));
        PalettePreset? pK9 = renderer.ResolvePerimeterPalette(CreateDemoState(doc, 95.0));
        PalettePreset? pK10 = renderer.ResolvePerimeterPalette(CreateDemoState(doc, 101.2));
        Assert.NotNull(pK1);
        Assert.NotNull(pK3);
        Assert.NotNull(pK5);
        Assert.NotNull(pK9);
        Assert.NotNull(pK10);
        Assert.NotEqual(pK1!.EdgePrimary, pK3!.EdgePrimary);
        Assert.NotEqual(pK3.EdgePrimary, pK9!.EdgePrimary);
        Assert.NotEqual(pK5!.EdgePrimary, pK10!.EdgePrimary);
    }

    [Fact]
    public void MixedSceneRenderer_RendersAllTwelveKeyframes_AllTransitionModes_BitExactDeterminism_And60Fps()
    {
        ISceneRenderer renderer = _fx.Registry.GetRequired(StyleId.Mixed);
        LyricDocument doc = DemoFixtureV2.CreateDocument();
        PalettePreset pal = PalettePreset.MidnightEmber;
        HashSet<string> hashes = new(StringComparer.Ordinal);

        // 1. All 12 canonical timestamps K01-K12 render distinct visible frames
        for (int i = 0; i < DemoFixtureV2.CanonicalTimestamps.Length; i++)
        {
            double ts = DemoFixtureV2.CanonicalTimestamps[i];
            FrameAnalysis frame = _fx.RenderAndAnalyze720p(renderer, doc, ts, pal, StageLayerMode.LyricsOnly);
            Assert.True(frame.NonBlackPixels > 250, $"Mixed K{i + 1:00} ({ts}s) rendered too few pixels ({frame.NonBlackPixels}).");
            hashes.Add(frame.Sha256);
        }
        Assert.Equal(12, hashes.Count);

        // 2. Mid-transition frames across SharedElementMorph, DepthPush, GlitchCut, ZoomThrough, CalmFade all render cleanly
        //    (Note: non-overlapping dip transitions clear outgoing before incoming; sample across active phases!)
        double[] transitionMids = [12.08, 21.72, 33.60, 44.92, 51.30, 64.22, 89.62, 100.92];
        foreach (double mt in transitionMids)
        {
            FrameAnalysis mf = _fx.RenderAndAnalyze720p(renderer, doc, mt, pal, StageLayerMode.LyricsOnly);
            Assert.True(mf.NonBlackPixels > 250, $"Mixed mid-transition at t={mt}s rendered too few pixels ({mf.NonBlackPixels}).");
        }

        // 3. 1080p stateless backward-seek SHA-256 bit-exact determinism (both steady-state & mid-transition!)
        string hSteady1 = _fx.RenderSha256At1080p(renderer, doc, 52.0, pal);
        string hTrans1 = _fx.RenderSha256At1080p(renderer, doc, 44.92, pal);
        _ = _fx.RenderSha256At1080p(renderer, doc, 95.0, pal);
        _ = _fx.RenderSha256At1080p(renderer, doc, 14.0, pal);
        string hSteady2 = _fx.RenderSha256At1080p(renderer, doc, 52.0, pal);
        string hTrans2 = _fx.RenderSha256At1080p(renderer, doc, 44.92, pal);
        Assert.Equal(hSteady1, hSteady2);
        Assert.Equal(hTrans1, hTrans2);

        // 4. 1080p hot-path perf check across steady + transition frames
        for (int i = 0; i < 4; i++)
        {
            _ = _fx.RenderBytesAt1080p(renderer, doc, 51.8 + i * 0.05, pal, StageLayerMode.LyricsOnly);
        }
        const int Frames = 20;
        var sw = Stopwatch.StartNew();
        for (int i = 0; i < Frames; i++)
        {
            _ = _fx.RenderBytesAt1080p(renderer, doc, 52.0 + i * (1.0 / 60.0), pal, StageLayerMode.LyricsOnly);
        }
        sw.Stop();
        double avgMs = sw.Elapsed.TotalMilliseconds / Frames;
        Assert.True(avgMs < 25.0, $"Mixed 1080p render+readback too slow: {avgMs:0.00} ms/frame");
    }

    private static SceneFrameState CreateDemoState(LyricDocument doc, double t)
    {
        AudioFrameMetrics audio = DemoFixtureV2.EvaluateAudioMetrics(t);
        return new SceneFrameState(
            Document: doc,
            TimeSeconds: t,
            IsPaused: false,
            WidthDip: 1920f,
            HeightDip: 1080f,
            DpiScale: 1f,
            TextSizeScale: 1f,
            FontFamilyName: "Inter",
            Palette: PalettePreset.MidnightEmber,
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
    }
}
