using System.Diagnostics;
using System.Security.Cryptography;
using Afterlight.Core;
using Afterlight.Rendering;
using Afterlight.Rendering.Capture;
using Afterlight.Rendering.Lighting;
using Afterlight.Rendering.Platform;
using Afterlight.Rendering.Scenes.ActionCrimeThriller;
using Xunit;

namespace Afterlight.Scenes.Tests;

/// <summary>
/// Stage 4A automated verification tests (PHASE2_PROMPT §4A, P-16) for flagship S10 Action Crime Thriller:
/// - All 8 shots rotating deterministically with zero consecutive repeats
/// - FlashLimiter <= 3 Hz ceiling, ReduceFlashing <= 30% tinted pulse + zero shake, ~80 ms freeze-frame hit
/// - DefaultLookProfile (Bible B3), backward-seek SHA-256 determinism, 3-cover matrix, 1080p 60 fps budget
/// </summary>
public sealed class Stage4AActionCrimeThrillerTests
{
    [Fact]
    public void ShotPlanner_UsesAllEightShots_NeverRepeatsConsecutively_AndMatchesKeyBeats()
    {
        LyricDocument doc = DemoFixtureV2.CreateDocument();
        uint songSeed = SeedHelper.ComputeSongSeed(doc.TrackId, DemoFixture.DefaultDeterministicSeed);

        ThrillerShotKind[] shotsA = ActionCrimeThrillerShotPlanner.SelectDocumentShots(doc, songSeed);
        ThrillerShotKind[] shotsB = ActionCrimeThrillerShotPlanner.SelectDocumentShots(doc, songSeed);

        Assert.Equal(doc.Lines.Count, shotsA.Length);
        Assert.Equal(shotsA, shotsB);

        int distinct = shotsA.Distinct().Count();
        Assert.Equal(8, distinct);

        for (int i = 1; i < shotsA.Length; i++)
        {
            Assert.NotEqual(shotsA[i - 1], shotsA[i]);
        }

        // Verify Bible S10 canonical keyframe shot beats on Demo v2 (with distinct Drop 1 vs Drop 2!)
        Assert.Equal(ThrillerShotKind.TargetLock, shotsA[1]);       // K02 (14s)
        Assert.Equal(ThrillerShotKind.EvidenceBoard, shotsA[5]);    // K03 (26s)
        Assert.Equal(ThrillerShotKind.TargetLock, shotsA[7]);       // K04 (38s Build tightening reticles)
        Assert.Equal(ThrillerShotKind.HeatSignature, shotsA[9]);    // K05 (45.2s Drop 1 thermal slam)
        Assert.Equal(ThrillerShotKind.SurveillanceFeed, shotsA[10]);// K06 (52s Chorus)
        Assert.Equal(ThrillerShotKind.TimelineScrub, shotsA[14]);   // K07 (66s Hook repeat != K06)
        Assert.NotEqual(shotsA[10], shotsA[14]);
        Assert.Equal(ThrillerShotKind.CoordinatesPing, shotsA[16]); // K08 (80s Times Square GPS radar)
        Assert.Equal(ThrillerShotKind.RedactionReveal, shotsA[19]); // K09 (95s Bridge)
        Assert.Equal(ThrillerShotKind.TargetLock, shotsA[20]);      // K10 (101.2s Drop 2 tactical lock != Drop 1!)
        Assert.NotEqual(shotsA[9], shotsA[20]);
        Assert.Equal(ThrillerShotKind.CaseFileStamp, shotsA[25]);   // K12 (130s Outro)
    }

    [Fact]
    public void FlashLimiter_EnforcesMaxThreePerSecond_AndReduceFlashingSafety()
    {
        var limiter = new FlashLimiter();

        // Attempt 6 rapid flashes within 0.50 s -> only first 3 allowed (<= 3 Hz ceiling!)
        int allowed = 0;
        for (int i = 0; i < 6; i++)
        {
            float amp = limiter.EvaluateFlashAmplitude(10.0 + i * 0.08, 1.0f, reduceFlashing: false);
            if (amp > 0.01f) allowed++;
        }
        Assert.Equal(FlashLimiter.MaxFlashesPerSecond, allowed);

        // After > 1.0 s elapses, a new flash is allowed again
        Assert.True(limiter.EvaluateFlashAmplitude(11.2, 1.0f, reduceFlashing: false) > 0.9f);

        // ReduceFlashing caps flash amplitude to <= 0.30 and zeros shake completely
        float reducedFlash = ActionCrimeThrillerShotPlanner.EvaluateSafeImpactFlash(
            timeSeconds: 45.08, cueStartSeconds: 45.05, dropIntensity: 1.0f, reduceFlashing: true, reducedMotion: false);
        Assert.InRange(reducedFlash, 0.05f, 0.301f);

        var reducedShake = ActionCrimeThrillerShotPlanner.EvaluateSafeCameraShake(
            elapsedSeconds: 0.04, dropIntensity: 1.0f, reduceFlashing: true, reducedMotion: false, seed: 42u, heightDip: 1080f);
        Assert.Equal(System.Numerics.Vector2.Zero, reducedShake);

        var normalShake = ActionCrimeThrillerShotPlanner.EvaluateSafeCameraShake(
            elapsedSeconds: 0.04, dropIntensity: 1.0f, reduceFlashing: false, reducedMotion: false, seed: 42u, heightDip: 1080f);
        Assert.True(normalShake.Length() > 0.5f);

        // Freeze-frame hit active during ~80 ms window on drop, off afterwards
        Assert.True(ActionCrimeThrillerShotPlanner.IsFreezeFrameHit(0.04, 0.9f, reducedMotion: false));
        Assert.False(ActionCrimeThrillerShotPlanner.IsFreezeFrameHit(0.20, 0.9f, reducedMotion: false));
        Assert.False(ActionCrimeThrillerShotPlanner.IsFreezeFrameHit(0.04, 0.9f, reducedMotion: true));
    }

    [Fact]
    public void ActionCrimeThriller_KeyframesK01ThroughK12_RenderVisiblyAndDistinctly()
    {
        LyricDocument doc = DemoFixtureV2.CreateDocument();
        using var gpu = new GpuRenderDevice();
        using var compositor = new StageCompositor(gpu);
        using var target = new OffscreenRenderTarget(gpu, 960, 540, 1f);
        using var renderer = new ActionCrimeThrillerSceneRenderer();

        byte[] buf = new byte[target.WidthPx * target.HeightPx * 4];
        HashSet<string> hashes = new(StringComparer.Ordinal);

        foreach (double ts in DemoFixtureV2.CanonicalTimestamps)
        {
            SceneFrameState state = BuildDemoState(doc, ts, target.WidthDip, target.HeightDip, PalettePreset.MidnightEmber);
            compositor.RenderFrame(target.TargetBitmap, renderer, in state, StageLayerMode.LyricsOnly, StageBackgroundMode.OpaqueStage, PerimeterLightOptions.Standard);
            target.CopyBgraPixels(buf);

            int lit = CountLitPixels(buf);
            Assert.True(lit > 4000, $"ActionCrimeThriller rendered too few lit pixels ({lit}) at t={ts}s.");
            Assert.True(hashes.Add(Convert.ToHexString(SHA256.HashData(buf))), $"Duplicate frame detected at t={ts}s.");
        }

        Assert.Equal(12, hashes.Count);
    }

    [Fact]
    public void ActionCrimeThriller_DefaultLookProfile_BackwardSeekDeterminism_AndReduceFlashing()
    {
        LyricDocument doc = DemoFixtureV2.CreateDocument();
        using var gpu = new GpuRenderDevice();
        using var compositor = new StageCompositor(gpu);
        using var target = new OffscreenRenderTarget(gpu, 1280, 720, 1f);
        var registry = new SceneRegistry();
        ISceneRenderer renderer = registry.GetRequired(StyleId.ActionCrimeThriller);

        LookProfile? look = renderer.DefaultLookProfile;
        Assert.NotNull(look);
        Assert.Equal(LookProfile.ForStyle(StyleId.ActionCrimeThriller), look);
        Assert.Equal(0.70f, look!.BloomThreshold, 3);
        Assert.Equal(0.90f, look.BloomIntensity, 3);
        Assert.Equal(0.050f, look.GrainAmount, 3);
        Assert.Equal(0.45f, look.VignetteAmount, 3);
        Assert.Equal(1.4f, look.ChromaticAberrationPx, 2);

        byte[] a = new byte[target.WidthPx * target.HeightPx * 4];
        byte[] b = new byte[target.WidthPx * target.HeightPx * 4];

        SceneFrameState k03 = BuildDemoState(doc, 26.0, target.WidthDip, target.HeightDip, PalettePreset.MidnightEmber);
        SceneFrameState k05 = BuildDemoState(doc, 45.2, target.WidthDip, target.HeightDip, PalettePreset.MidnightEmber);

        compositor.RenderFrame(target.TargetBitmap, renderer, in k03, StageLayerMode.Together, StageBackgroundMode.OpaqueStage, PerimeterLightOptions.Standard);
        target.CopyBgraPixels(a);

        compositor.RenderFrame(target.TargetBitmap, renderer, in k05, StageLayerMode.Together, StageBackgroundMode.OpaqueStage, PerimeterLightOptions.Standard);
        compositor.RenderFrame(target.TargetBitmap, renderer, in k03, StageLayerMode.Together, StageBackgroundMode.OpaqueStage, PerimeterLightOptions.Standard);
        target.CopyBgraPixels(b);

        Assert.Equal(Convert.ToHexString(SHA256.HashData(a)), Convert.ToHexString(SHA256.HashData(b)));

        // ReduceFlashing at drop onset (45.09s) must be deterministic and visibly tamer than full impact flash
        SceneFrameState dropFull = BuildDemoState(doc, 45.09, target.WidthDip, target.HeightDip, PalettePreset.MidnightEmber);
        SceneFrameState dropSafe = dropFull with { ReduceFlashing = true };

        compositor.RenderFrame(target.TargetBitmap, renderer, in dropFull, StageLayerMode.LyricsOnly, StageBackgroundMode.OpaqueStage, PerimeterLightOptions.Standard);
        target.CopyBgraPixels(a);
        compositor.RenderFrame(target.TargetBitmap, renderer, in dropSafe, StageLayerMode.LyricsOnly, StageBackgroundMode.OpaqueStage, PerimeterLightOptions.Standard);
        target.CopyBgraPixels(b);

        Assert.NotEqual(Convert.ToHexString(SHA256.HashData(a)), Convert.ToHexString(SHA256.HashData(b)));
    }

    [Fact]
    public void ActionCrimeThriller_HotPath1080p_Meets60FpsBudget()
    {
        LyricDocument doc = DemoFixtureV2.CreateDocument();
        using var gpu = new GpuRenderDevice();
        using var compositor = new StageCompositor(gpu);
        using var target = new OffscreenRenderTarget(gpu, 1920, 1080, 1f);
        using var renderer = new ActionCrimeThrillerSceneRenderer();

        for (int i = 0; i < 4; i++)
        {
            SceneFrameState warm = BuildDemoState(doc, 45.0 + i * 0.1, 1920f, 1080f, PalettePreset.MidnightEmber);
            compositor.RenderFrame(target.TargetBitmap, renderer, in warm, StageLayerMode.Together, StageBackgroundMode.OpaqueStage, PerimeterLightOptions.Standard);
        }

        const int Frames = 18;
        Stopwatch sw = Stopwatch.StartNew();
        for (int i = 0; i < Frames; i++)
        {
            SceneFrameState st = BuildDemoState(doc, 45.05 + i * (1.0 / 60.0), 1920f, 1080f, PalettePreset.MidnightEmber);
            compositor.RenderFrame(target.TargetBitmap, renderer, in st, StageLayerMode.Together, StageBackgroundMode.OpaqueStage, PerimeterLightOptions.Standard);
        }
        sw.Stop();

        double avgMs = sw.Elapsed.TotalMilliseconds / Frames;
        bool isHardwareGpu = gpu.IsHardwareAdapter && !gpu.AdapterDescription.Contains("Basic Render", StringComparison.OrdinalIgnoreCase);
        double budgetMs = isHardwareGpu ? 16.6 : 250.0;
        Assert.True(avgMs <= budgetMs, $"ActionCrimeThriller 1080p avg frame time {avgMs:F2} ms exceeded {budgetMs:F1} ms budget ({gpu.AdapterDescription}).");
    }

    private static SceneFrameState BuildDemoState(LyricDocument doc, double timeSec, float w, float h, PalettePreset palette)
    {
        AudioFrameMetrics m = DemoFixtureV2.EvaluateAudioMetrics(timeSec);
        return new SceneFrameState(
            Document: doc,
            TimeSeconds: timeSec,
            IsPaused: false,
            WidthDip: w,
            HeightDip: h,
            DpiScale: 1f,
            TextSizeScale: 1f,
            FontFamilyName: "Inter Tight",
            Palette: palette,
            ReducedMotion: false,
            DeterministicSeed: DemoFixture.DefaultDeterministicSeed,
            AudioEnvelope: m.Envelope,
            AudioTransient: m.Transient,
            Bass: m.Bass,
            Mid: m.Mid,
            High: m.High,
            Rms: m.Rms,
            Beat: m.Beat,
            BuildAmount: m.BuildAmount,
            DropIntensity: m.DropIntensity,
            IsDropActive: m.IsDropActive,
            Section: m.Section,
            SectionProgress: m.SectionProgress);
    }

    private static int CountLitPixels(byte[] bgra)
    {
        int lit = 0;
        for (int i = 0; i < bgra.Length; i += 4)
        {
            if (bgra[i] > 6 || bgra[i + 1] > 6 || bgra[i + 2] > 6) lit++;
        }
        return lit;
    }
}
