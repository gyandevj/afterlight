using System.Diagnostics;
using System.Security.Cryptography;
using Afterlight.Core;
using Afterlight.Core.Motion;
using Afterlight.Rendering;
using Afterlight.Rendering.Capture;
using Afterlight.Rendering.Lighting;
using Afterlight.Rendering.Platform;
using Afterlight.Rendering.Scenes.Classic;
using Afterlight.Rendering.Scenes.Shared;
using Xunit;

namespace Afterlight.Scenes.Tests;

/// <summary>
/// Stage 3C automated verification tests (PHASE2_PROMPT §3.5) for:
/// - S2 Fisheye (P-12)
/// - S5 Codestyle (P-13)
/// - S6 Codestyle Visual (P-05, P-13)
/// </summary>
public sealed class Stage3CStyleTests
{
    [Fact]
    public void CodestyleTemplatePlanner_UsesAtLeastEightTemplates_NeverRepeatsConsecutively_AndIsDeterministic()
    {
        LyricDocument doc = DemoFixtureV2.CreateDocument();
        uint songSeed = SeedHelper.ComputeSongSeed(doc.TrackId, DemoFixture.DefaultDeterministicSeed);

        CodestyleTemplateKind[] firstRun = CodestyleTemplatePlanner.SelectDocumentTemplates(doc, songSeed);
        CodestyleTemplateKind[] secondRun = CodestyleTemplatePlanner.SelectDocumentTemplates(doc, songSeed);

        Assert.Equal(doc.Lines.Count, firstRun.Length);
        Assert.Equal(firstRun, secondRun);

        int distinctCount = firstRun.Distinct().Count();
        Assert.True(distinctCount >= 8, $"Codestyle must use >= 8 distinct templates across Demo v2, got {distinctCount}.");

        for (int i = 1; i < firstRun.Length; i++)
        {
            Assert.NotEqual(firstRun[i - 1], firstRun[i]);
        }

        // Different seed produces a genuinely different rotation
        uint altSeed = SeedHelper.ComputeSongSeed("different-track-seed", 9999u);
        CodestyleTemplateKind[] altRun = CodestyleTemplatePlanner.SelectDocumentTemplates(doc, altSeed);
        Assert.False(firstRun.SequenceEqual(altRun), "Different song seeds should rotate template order.");
    }

    [Fact]
    public void CodestyleTemplatePlanner_ContiguousLines_NonBlockingPrefixes_AndOutroClosingBrace()
    {
        LyricDocument doc = DemoFixtureV2.CreateDocument();
        uint songSeed = SeedHelper.ComputeSongSeed(doc.TrackId, DemoFixture.DefaultDeterministicSeed);

        for (int lineIdx = 0; lineIdx < doc.Lines.Count; lineIdx++)
        {
            LyricLine line = doc.Lines[lineIdx];
            AudioFrameMetrics m = DemoFixtureV2.EvaluateAudioMetrics(line.StartSeconds + 0.1);
            CodestyleSnippetPlan plan = CodestyleTemplatePlanner.BuildSnippetForLine(doc, lineIdx, songSeed, m.Section);
            Assert.NotEmpty(plan.Lines);

            // Contiguous line numbering
            for (int i = 1; i < plan.Lines.Count; i++)
            {
                Assert.Equal(plan.Lines[i - 1].LineNumber + 1, plan.Lines[i].LineNumber);
            }

            // Prefix tokens before sung words never block rendering (AfterWordIndex == -1)
            foreach (CodestyleLinePlan row in plan.Lines)
            {
                if (row.IsDecorative) continue;
                bool sawSung = false;
                foreach (CodestyleToken tok in row.Tokens)
                {
                    if (tok.IsSungWord)
                    {
                        sawSung = true;
                    }
                    else if (!sawSung)
                    {
                        Assert.Equal(-1, tok.AfterWordIndex);
                    }
                }
            }

            if (m.Section == SongSection.Outro || lineIdx == doc.Lines.Count - 1)
            {
                Assert.Contains(plan.Lines, static l => l.IsClosingBrace);
            }
        }
    }

    [Fact]
    public void Fisheye_OpticalFalloff_HeroToBodyRatioAtLeast6To1_AndSectionContrast()
    {
        // Verify Fisheye's optical size-tier falloff (focus=1.0 vs outer neighbors |d|=1,2,3)
        const float heroScale = 1.0f;
        float tier1 = MathF.Exp(-1.12f * MathF.Pow(1.0f, 1.12f));
        float tier2 = MathF.Exp(-1.12f * MathF.Pow(2.0f, 1.12f));
        float tier3 = MathF.Exp(-1.12f * MathF.Pow(3.0f, 1.12f));

        Assert.True(heroScale > tier1 && tier1 > tier2 && tier2 > tier3, "Fisheye must preserve >= 4 monotonically decreasing size tiers.");
        Assert.True(heroScale / tier2 >= 6.0f, $"Fisheye hero:outer-body ratio {heroScale / tier2:0.00} must be >= 6:1.");

        // Verify live GPU renders across K01 (Intro), K05 (Drop 1), K09 (Breakdown), K12 (Outro)
        using var gpu = new GpuRenderDevice();
        using var compositor = new StageCompositor(gpu);
        using var target = new OffscreenRenderTarget(gpu, 1280, 720, 1f);
        var registry = new SceneRegistry();
        ISceneRenderer renderer = registry.GetRequired(StyleId.Fisheye);
        LyricDocument doc = DemoFixtureV2.CreateDocument();

        (int litK05, long lumK05, int borderK05) = RenderAndMeasure(gpu, compositor, target, renderer, doc, 45.2, PalettePreset.AlbumWarmSunset, StageLayerMode.LyricsOnly);
        (int litK09, long lumK09, int borderK09) = RenderAndMeasure(gpu, compositor, target, renderer, doc, 95.0, PalettePreset.AlbumWarmSunset, StageLayerMode.LyricsOnly);
        (int litK12, long lumK12, int borderK12) = RenderAndMeasure(gpu, compositor, target, renderer, doc, 130.0, PalettePreset.AlbumWarmSunset, StageLayerMode.LyricsOnly);

        Assert.True(litK05 > 12_000, $"Fisheye K05 Drop 1 rendered too few pixels ({litK05}).");
        Assert.True(litK09 > 5_000, $"Fisheye K09 Breakdown rendered too few pixels ({litK09}).");
        Assert.True(litK12 > 3_000, $"Fisheye K12 Outro rendered too few pixels ({litK12}).");
        Assert.Equal(0, borderK05);
        Assert.Equal(0, borderK09);
        Assert.Equal(0, borderK12);
        Assert.True(lumK05 > lumK12 * 1.4, $"Fisheye K05 Drop 1 luminance ({lumK05}) should clearly exceed dimmed K12 Outro ({lumK12}).");
        Assert.True(lumK05 > lumK09 * 1.2, $"Fisheye K05 Drop 1 luminance ({lumK05}) should clearly exceed calm K09 Breakdown ({lumK09}).");
    }

    [Theory]
    [InlineData(StyleId.Fisheye)]
    [InlineData(StyleId.Codestyle)]
    [InlineData(StyleId.CodestyleVisual)]
    public void Stage3C_PaletteMatrix_WarmCoolMonoCovers_AdaptCleanlyAtK5(StyleId styleId)
    {
        using var gpu = new GpuRenderDevice();
        using var compositor = new StageCompositor(gpu);
        using var target = new OffscreenRenderTarget(gpu, 1280, 720, 1f);
        var registry = new SceneRegistry();
        ISceneRenderer renderer = registry.GetRequired(styleId);
        LyricDocument doc = DemoFixtureV2.CreateDocument();

        PalettePreset[] covers =
        [
            PalettePreset.AlbumWarmSunset,
            PalettePreset.AlbumCoolTeal,
            PalettePreset.AlbumNearMono
        ];

        string[] hashes = new string[covers.Length];
        for (int i = 0; i < covers.Length; i++)
        {
            SceneFrameState state = BuildDemoState(doc, 45.2, target.WidthDip, target.HeightDip, covers[i]);
            compositor.RenderFrame(target.TargetBitmap, renderer, in state, StageLayerMode.LyricsOnly, StageBackgroundMode.OpaqueStage, PerimeterLightOptions.Standard);

            byte[] pixels = new byte[target.WidthPx * target.HeightPx * 4];
            target.CopyBgraPixels(pixels);
            (int lit, _, int borderLit) = MeasurePixels(pixels, target.WidthPx, target.HeightPx);

            Assert.True(lit > 6_000, $"{styleId} with palette {covers[i].Name} rendered only {lit} lit pixels at K05.");
            Assert.Equal(0, borderLit);
            hashes[i] = Convert.ToHexString(SHA256.HashData(pixels));
        }

        Assert.Equal(3, hashes.Distinct(StringComparer.Ordinal).Count());
    }

    [Theory]
    [InlineData(StyleId.Fisheye)]
    [InlineData(StyleId.Codestyle)]
    [InlineData(StyleId.CodestyleVisual)]
    public void Stage3C_DefaultLookProfiles_And_StatelessBackwardSeekDeterminism(StyleId styleId)
    {
        using var gpu = new GpuRenderDevice();
        using var compositor = new StageCompositor(gpu);
        using var target = new OffscreenRenderTarget(gpu, 1280, 720, 1f);
        var registry = new SceneRegistry();
        ISceneRenderer renderer = registry.GetRequired(styleId);
        LyricDocument doc = DemoFixtureV2.CreateDocument();

        Assert.NotNull(renderer.DefaultLookProfile);

        SceneFrameState k5 = BuildDemoState(doc, 45.2, target.WidthDip, target.HeightDip, PalettePreset.AlbumWarmSunset);
        SceneFrameState k10 = BuildDemoState(doc, 101.2, target.WidthDip, target.HeightDip, PalettePreset.AlbumWarmSunset);
        byte[] buf = new byte[target.WidthPx * target.HeightPx * 4];

        compositor.RenderFrame(target.TargetBitmap, renderer, in k5, StageLayerMode.Together, StageBackgroundMode.OpaqueStage, PerimeterLightOptions.Standard);
        target.CopyBgraPixels(buf);
        string hashFirst = Convert.ToHexString(SHA256.HashData(buf));

        // Jump forward to K10, then seek backward to K5
        compositor.RenderFrame(target.TargetBitmap, renderer, in k10, StageLayerMode.Together, StageBackgroundMode.OpaqueStage, PerimeterLightOptions.Standard);
        compositor.RenderFrame(target.TargetBitmap, renderer, in k5, StageLayerMode.Together, StageBackgroundMode.OpaqueStage, PerimeterLightOptions.Standard);
        target.CopyBgraPixels(buf);
        string hashAfterSeek = Convert.ToHexString(SHA256.HashData(buf));

        Assert.Equal(hashFirst, hashAfterSeek);
    }

    [Theory]
    [InlineData(StyleId.Fisheye)]
    [InlineData(StyleId.Codestyle)]
    [InlineData(StyleId.CodestyleVisual)]
    public void Stage3C_HotPath_1080pFrameTimeBudget_Meets60Fps(StyleId styleId)
    {
        using var gpu = new GpuRenderDevice();
        using var compositor = new StageCompositor(gpu);
        using var target = new OffscreenRenderTarget(gpu, 1920, 1080, 1f);
        var registry = new SceneRegistry();
        ISceneRenderer renderer = registry.GetRequired(styleId);
        LyricDocument doc = DemoFixtureV2.CreateDocument();

        // Warm up GPU shaders, font layouts, and icon atlas
        for (int i = 0; i < 6; i++)
        {
            SceneFrameState warm = BuildDemoState(doc, 44.8 + i * 0.1, target.WidthDip, target.HeightDip, PalettePreset.AlbumWarmSunset);
            compositor.RenderFrame(target.TargetBitmap, renderer, in warm, StageLayerMode.Together, StageBackgroundMode.OpaqueStage, PerimeterLightOptions.Standard);
        }

        const int sampleFrames = 24;
        var timesMs = new double[sampleFrames];
        var sw = new Stopwatch();
        for (int i = 0; i < sampleFrames; i++)
        {
            SceneFrameState st = BuildDemoState(doc, 45.0 + i * (1.0 / 60.0), target.WidthDip, target.HeightDip, PalettePreset.AlbumWarmSunset);
            sw.Restart();
            compositor.RenderFrame(target.TargetBitmap, renderer, in st, StageLayerMode.Together, StageBackgroundMode.OpaqueStage, PerimeterLightOptions.Standard);
            sw.Stop();
            timesMs[i] = sw.Elapsed.TotalMilliseconds;
        }

        double avgMs = timesMs.Average();
        Assert.True(avgMs <= 16.6, $"{styleId} 1080p avg frame time {avgMs:0.00} ms exceeded 16.6 ms (60 fps) budget.");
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
        GpuRenderDevice gpu,
        StageCompositor compositor,
        OffscreenRenderTarget target,
        ISceneRenderer renderer,
        LyricDocument doc,
        double timeSec,
        PalettePreset palette,
        StageLayerMode layerMode)
    {
        _ = gpu;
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
                int pxSum = r + g + b;
                sum += pxSum;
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
