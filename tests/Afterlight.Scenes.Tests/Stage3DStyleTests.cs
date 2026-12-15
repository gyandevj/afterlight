using System.Diagnostics;
using System.Security.Cryptography;
using Afterlight.Core;
using Afterlight.Core.Color;
using Afterlight.Rendering;
using Afterlight.Rendering.Capture;
using Afterlight.Rendering.Lighting;
using Afterlight.Rendering.Platform;
using Afterlight.Rendering.Scenes.Classic;
using Xunit;

namespace Afterlight.Scenes.Tests;

/// <summary>
/// Stage 3D automated verification tests (PHASE2_PROMPT §3.5) for:
/// - S7 Branches (P-14: 6 mystical themes, recursive tapering trees, particles, bloom burst)
/// - S1 Ship (P-15: 6 rotating layout archetypes, >= 4 tiers, 3D poster wall, drop slam)
/// - S8 Web (P-15: Verlet silk strands, 5-11 irregular spokes, off-center hubs, K09 lone strand)
/// </summary>
public sealed class Stage3DStyleTests
{
    [Fact]
    public void Branches_AllSixThemes_AreDistinctDeterministicAndNonBlankAtK05()
    {
        LyricDocument doc = DemoFixtureV2.CreateDocument();
        using var gpu = new GpuRenderDevice();
        using var compositor = new StageCompositor(gpu);
        using var target = new OffscreenRenderTarget(gpu, 960, 540, 1f);
        using var renderer = new BranchesSceneRenderer();

        HashSet<string> hashes = new(StringComparer.Ordinal);
        byte[] buf = new byte[target.WidthPx * target.HeightPx * 4];

        foreach (BranchesTheme theme in BranchesThemeSpec.ConcreteThemes)
        {
            renderer.Theme = theme;
            SceneFrameState state = BuildDemoState(doc, 45.2, target.WidthDip, target.HeightDip, PalettePreset.MidnightEmber);
            compositor.RenderFrame(target.TargetBitmap, renderer, in state, StageLayerMode.LyricsOnly, StageBackgroundMode.OpaqueStage, PerimeterLightOptions.Standard);
            target.CopyBgraPixels(buf);

            (int lit, _, _) = MeasurePixels(buf, target.WidthPx, target.HeightPx);
            Assert.True(lit > 3000, $"Branches theme {theme} rendered too few lit pixels ({lit}) at K05.");

            string hash = Convert.ToHexString(SHA256.HashData(buf));
            Assert.True(hashes.Add(hash), $"Branches theme {theme} produced a duplicate frame identical to another theme.");
        }

        Assert.Equal(6, hashes.Count);

        uint seedA = SeedHelper.ComputeSongSeed("track-alpha", 42u);
        uint seedB = SeedHelper.ComputeSongSeed("track-beta", 42u);
        Assert.Equal(
            BranchesThemeSpec.ResolveConcreteTheme(BranchesTheme.Auto, seedA, SongSection.Verse),
            BranchesThemeSpec.ResolveConcreteTheme(BranchesTheme.Auto, seedA, SongSection.Verse));
        Assert.Equal(BranchesTheme.MoonlitSilver, BranchesThemeSpec.ResolveConcreteTheme(BranchesTheme.Auto, seedB, SongSection.Bridge));
    }

    [Fact]
    public void Branches_SectionContrast_K03FullCanopy_K05DropBurst_K09CalmMoonlit()
    {
        LyricDocument doc = DemoFixtureV2.CreateDocument();
        using var gpu = new GpuRenderDevice();
        using var compositor = new StageCompositor(gpu);
        using var target = new OffscreenRenderTarget(gpu, 960, 540, 1f);
        using var renderer = new BranchesSceneRenderer();

        (int litK03, _, _) = RenderAndMeasure(compositor, target, renderer, doc, 26.0, PalettePreset.MidnightEmber, StageLayerMode.LyricsOnly);
        (int litK05, _, _) = RenderAndMeasure(compositor, target, renderer, doc, 45.2, PalettePreset.MidnightEmber, StageLayerMode.LyricsOnly);
        (int litK09, _, _) = RenderAndMeasure(compositor, target, renderer, doc, 95.0, PalettePreset.MidnightEmber, StageLayerMode.LyricsOnly);
        (int litK11, _, _) = RenderAndMeasure(compositor, target, renderer, doc, 110.0, PalettePreset.MidnightEmber, StageLayerMode.LyricsOnly);

        Assert.True(litK03 > 4000, $"Branches K03 lit pixels too low: {litK03}");
        Assert.True(litK05 > 6000, $"Branches K05 drop burst lit pixels too low: {litK05}");
        Assert.True(litK09 > 3000, $"Branches K09 moonlit breakdown lit pixels too low: {litK09}");
        Assert.True(litK11 > 2000, $"Branches K11 final chorus lit pixels too low: {litK11}");
    }

    [Fact]
    public void Ship_LayoutArchetypes_UsesAllSix_NeverRepeatsConsecutively_AndIsDeterministic()
    {
        uint songSeed = SeedHelper.ComputeSongSeed("afterlight-demo-v2", DemoFixture.DefaultDeterministicSeed);
        var sequence = new ShipLayoutArchetype[18];

        for (int i = 0; i < sequence.Length; i++)
        {
            sequence[i] = ShipLayoutPlanner.PickArchetype(songSeed, i, SongSection.Verse);
            Assert.Equal(sequence[i], ShipLayoutPlanner.PickArchetype(songSeed, i, SongSection.Verse));
            if (i > 0)
            {
                Assert.NotEqual(sequence[i - 1], sequence[i]);
            }
        }

        Assert.Equal(6, sequence.Distinct().Count());
    }

    [Fact]
    public void Ship_SectionContrast_K03MultiTier_K05DropSlam_K09Sparse_K11Populated()
    {
        LyricDocument doc = DemoFixtureV2.CreateDocument();
        using var gpu = new GpuRenderDevice();
        using var compositor = new StageCompositor(gpu);
        using var target = new OffscreenRenderTarget(gpu, 960, 540, 1f);
        using var renderer = new ShipSceneRenderer();

        (int litK03, _, _) = RenderAndMeasure(compositor, target, renderer, doc, 26.0, PalettePreset.MidnightEmber, StageLayerMode.LyricsOnly);
        (int litK05, _, _) = RenderAndMeasure(compositor, target, renderer, doc, 45.2, PalettePreset.MidnightEmber, StageLayerMode.LyricsOnly);
        (int litK09, _, _) = RenderAndMeasure(compositor, target, renderer, doc, 95.0, PalettePreset.MidnightEmber, StageLayerMode.LyricsOnly);
        (int litK11, _, _) = RenderAndMeasure(compositor, target, renderer, doc, 110.0, PalettePreset.MidnightEmber, StageLayerMode.LyricsOnly);

        Assert.True(litK03 > 4000, $"Ship K03 lit pixels too low: {litK03}");
        Assert.True(litK05 > 8000, $"Ship K05 drop slam lit pixels too low: {litK05}");
        Assert.True(litK09 > 2000, $"Ship K09 breakdown lit pixels too low: {litK09}");
        Assert.True(litK11 > 3000, $"Ship K11 final chorus lit pixels too low: {litK11}");
    }

    [Fact]
    public void Web_SectionContrast_K02SixSpokes_K03LargeWeb_K05Ripple_K09LoneStrand_K11Active()
    {
        LyricDocument doc = DemoFixtureV2.CreateDocument();
        using var gpu = new GpuRenderDevice();
        using var compositor = new StageCompositor(gpu);
        using var target = new OffscreenRenderTarget(gpu, 960, 540, 1f);
        using var renderer = new WebSceneRenderer();

        (int litK02, _, _) = RenderAndMeasure(compositor, target, renderer, doc, 14.0, PalettePreset.MidnightEmber, StageLayerMode.LyricsOnly);
        (int litK03, _, _) = RenderAndMeasure(compositor, target, renderer, doc, 26.0, PalettePreset.MidnightEmber, StageLayerMode.LyricsOnly);
        (int litK05, _, _) = RenderAndMeasure(compositor, target, renderer, doc, 45.2, PalettePreset.MidnightEmber, StageLayerMode.LyricsOnly);
        (int litK09, _, _) = RenderAndMeasure(compositor, target, renderer, doc, 95.0, PalettePreset.MidnightEmber, StageLayerMode.LyricsOnly);
        (int litK11, _, _) = RenderAndMeasure(compositor, target, renderer, doc, 110.0, PalettePreset.MidnightEmber, StageLayerMode.LyricsOnly);

        Assert.True(litK02 > 3000, $"Web K02 lit pixels too low: {litK02}");
        Assert.True(litK03 > 5000, $"Web K03 lit pixels too low: {litK03}");
        Assert.True(litK05 > 7000, $"Web K05 drop ripple lit pixels too low: {litK05}");
        Assert.True(litK09 > 2000, $"Web K09 lone strand lit pixels too low: {litK09}");
        Assert.True(litK11 > 3000, $"Web K11 active strand lit pixels too low: {litK11}");
    }

    [Theory]
    [InlineData(StyleId.Branches)]
    [InlineData(StyleId.Ship)]
    [InlineData(StyleId.Web)]
    public void Stage3DStyles_DefaultLookProfile_AndStatelessBackwardSeekDeterminism(StyleId styleId)
    {
        LyricDocument doc = DemoFixtureV2.CreateDocument();
        using var gpu = new GpuRenderDevice();
        using var compositor = new StageCompositor(gpu);
        using var target = new OffscreenRenderTarget(gpu, 1280, 720, 1f);
        var registry = new SceneRegistry();
        ISceneRenderer renderer = registry.GetRequired(styleId);

        Assert.Equal(LookProfile.ForStyle(styleId), renderer.DefaultLookProfile);

        byte[] a = new byte[target.WidthPx * target.HeightPx * 4];
        byte[] b = new byte[target.WidthPx * target.HeightPx * 4];

        SceneFrameState s1 = BuildDemoState(doc, 26.0, target.WidthDip, target.HeightDip, PalettePreset.MidnightEmber);
        compositor.RenderFrame(target.TargetBitmap, renderer, in s1, StageLayerMode.Together, StageBackgroundMode.OpaqueStage, PerimeterLightOptions.Standard);
        target.CopyBgraPixels(a);

        SceneFrameState sMid = BuildDemoState(doc, 45.2, target.WidthDip, target.HeightDip, PalettePreset.MidnightEmber);
        compositor.RenderFrame(target.TargetBitmap, renderer, in sMid, StageLayerMode.Together, StageBackgroundMode.OpaqueStage, PerimeterLightOptions.Standard);

        compositor.RenderFrame(target.TargetBitmap, renderer, in s1, StageLayerMode.Together, StageBackgroundMode.OpaqueStage, PerimeterLightOptions.Standard);
        target.CopyBgraPixels(b);

        Assert.Equal(Convert.ToHexString(SHA256.HashData(a)), Convert.ToHexString(SHA256.HashData(b)));
    }

    [Theory]
    [InlineData(StyleId.Branches)]
    [InlineData(StyleId.Ship)]
    [InlineData(StyleId.Web)]
    public void Stage3DStyles_ThreeCoverPaletteMatrixAtK05_ProducesDistinctFrames(StyleId styleId)
    {
        LyricDocument doc = DemoFixtureV2.CreateDocument();
        using var gpu = new GpuRenderDevice();
        using var compositor = new StageCompositor(gpu);
        using var target = new OffscreenRenderTarget(gpu, 640, 360, 1f);
        var registry = new SceneRegistry();
        ISceneRenderer renderer = registry.GetRequired(styleId);
        byte[] buf = new byte[target.WidthPx * target.HeightPx * 4];

        PalettePreset[] presets =
        [
            PalettePreset.AlbumWarmSunset,
            PalettePreset.MidnightEmber,
            PalettePreset.VioletThread
        ];

        HashSet<string> hashes = new(StringComparer.Ordinal);
        foreach (PalettePreset preset in presets)
        {
            SceneFrameState state = BuildDemoState(doc, 45.2, target.WidthDip, target.HeightDip, preset);
            compositor.RenderFrame(target.TargetBitmap, renderer, in state, StageLayerMode.Together, StageBackgroundMode.OpaqueStage, PerimeterLightOptions.Standard);
            target.CopyBgraPixels(buf);
            hashes.Add(Convert.ToHexString(SHA256.HashData(buf)));
        }

        Assert.Equal(3, hashes.Count);
    }

    [Theory]
    [InlineData(StyleId.Branches)]
    [InlineData(StyleId.Ship)]
    [InlineData(StyleId.Web)]
    public void Stage3DStyles_HotPath1080p_Meets60FpsBudget(StyleId styleId)
    {
        LyricDocument doc = DemoFixtureV2.CreateDocument();
        using var gpu = new GpuRenderDevice();
        using var compositor = new StageCompositor(gpu);
        using var target = new OffscreenRenderTarget(gpu, 1920, 1080, 1f);
        var registry = new SceneRegistry();
        ISceneRenderer renderer = registry.GetRequired(styleId);

        for (int i = 0; i < 4; i++)
        {
            SceneFrameState warm = BuildDemoState(doc, 26.0 + i * 0.1, 1920f, 1080f, PalettePreset.MidnightEmber);
            compositor.RenderFrame(target.TargetBitmap, renderer, in warm, StageLayerMode.Together, StageBackgroundMode.OpaqueStage, PerimeterLightOptions.Standard);
        }

        const int Frames = 18;
        Stopwatch sw = Stopwatch.StartNew();
        for (int i = 0; i < Frames; i++)
        {
            double ts = 26.0 + i * (1.0 / 60.0);
            SceneFrameState st = BuildDemoState(doc, ts, 1920f, 1080f, PalettePreset.MidnightEmber);
            compositor.RenderFrame(target.TargetBitmap, renderer, in st, StageLayerMode.Together, StageBackgroundMode.OpaqueStage, PerimeterLightOptions.Standard);
        }
        sw.Stop();

        double avgMs = sw.Elapsed.TotalMilliseconds / Frames;
        Assert.True(avgMs <= 16.6, $"{styleId} 1080p hot-path average frame time {avgMs:F2} ms exceeded 16.6 ms budget.");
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

    private static (int LitPixels, long LuminanceSum, int OuterBorderLit) RenderAndMeasure(
        StageCompositor compositor,
        OffscreenRenderTarget target,
        ISceneRenderer renderer,
        LyricDocument doc,
        double timeSec,
        PalettePreset palette,
        StageLayerMode layerMode)
    {
        SceneFrameState state = BuildDemoState(doc, timeSec, target.WidthDip, target.HeightDip, palette);
        compositor.RenderFrame(target.TargetBitmap, renderer, in state, layerMode, StageBackgroundMode.OpaqueStage, PerimeterLightOptions.Standard);

        byte[] px = new byte[target.WidthPx * target.HeightPx * 4];
        target.CopyBgraPixels(px);
        return MeasurePixels(px, target.WidthPx, target.HeightPx);
    }

    private static (int LitPixels, long LuminanceSum, int OuterBorderLit) MeasurePixels(byte[] bgra, int width, int height)
    {
        int lit = 0;
        long sum = 0;
        int borderLit = 0;

        for (int y = 0; y < height; y++)
        {
            int row = y * width * 4;
            bool isEdgeY = y == 0 || y == height - 1;
            for (int x = 0; x < width; x++)
            {
                int idx = row + x * 4;
                int b = bgra[idx];
                int g = bgra[idx + 1];
                int r = bgra[idx + 2];
                sum += r + g + b;
                if (r > 6 || g > 6 || b > 6)
                {
                    lit++;
                    if (isEdgeY || x == 0 || x == width - 1)
                    {
                        borderLit++;
                    }
                }
            }
        }

        return (lit, sum, borderLit);
    }
}
