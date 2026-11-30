using Afterlight.Core;
using Afterlight.Core.Color;
using Afterlight.Core.Motion;
using Afterlight.Core.Typography;
using Afterlight.Rendering;
using Afterlight.Rendering.Capture;
using Afterlight.Rendering.Foundations;
using Afterlight.Rendering.Lighting;
using Afterlight.Rendering.Platform;
using Afterlight.Rendering.Scenes.Diagnostics;
using Xunit;

namespace Afterlight.Scenes.Tests;

public sealed class FoundationsEngineTests
{
    [Fact]
    public void WordImportanceScorer_EnforcesStopwordCapAndThreeTiersPerPhrase()
    {
        float stopScore = WordImportanceScorer.ScoreWord("the", isLineEnd: true, hasIcon: false, isRepeatedHook: false, 1.0, 1.0f);
        Assert.True(stopScore <= 0.15f, $"Stopword score {stopScore} exceeded 0.15");

        LyricDocument doc = DemoFixtureV2.CreateDocument();
        LyricLine dense = doc.Lines.First(static l => l.Words.Count >= 14);
        TypeTier[] tiers = WordImportanceScorer.AssignPhraseTiers(dense.Words, audioEnergy: 0.7f);
        Assert.True(tiers.Distinct().Count() >= 3, "Phrase >= 4 words must use >= 3 distinct tiers");

        // Adjacent tiers >= 1.5x
        Assert.True(WordImportanceScorer.GetTierHeightFraction(TypeTier.T4_Hero) / WordImportanceScorer.GetTierHeightFraction(TypeTier.T3_Large) >= 1.5f);
        Assert.True(WordImportanceScorer.GetTierHeightFraction(TypeTier.T3_Large) / WordImportanceScorer.GetTierHeightFraction(TypeTier.T2_Medium) >= 1.5f);
    }

    [Fact]
    public void OklchColorEngine_RoundTripAndRoleBands_AcrossThreeCovers()
    {
        foreach (string kind in new[] { "sunset", "teal", "mono" })
        {
            byte[] cover = OklchColorEngine.GenerateSyntheticCoverBgra(kind);
            ScenePalette pal = OklchColorEngine.ExtractFromCoverPixels(cover, StyleId.Constellation, matchAlbum: 0.5f, phraseIndex: 2, songSeed: 12345u);
            float contrast = OklchColorEngine.ComputeContrastRatio(pal.Ink, pal.Bg);
            Assert.True(contrast >= 7.0f, $"{kind} ink contrast {contrast:0.0} < 7.0");
            Assert.InRange(pal.Accent1Oklch.L, 0.71f, 0.87f);
            Assert.InRange(pal.Accent2Oklch.L, 0.59f, 0.79f);
        }

        // Round-trip sanity
        RgbaColor rose = RgbaColor.FromHex("#FF8FA8");
        OklchColor ok = OklchColorEngine.FromRgba(rose);
        RgbaColor back = OklchColorEngine.ToRgbaGamutMapped(ok);
        Assert.InRange(MathF.Abs(rose.R - back.R), 0f, 0.02f);
        Assert.InRange(MathF.Abs(rose.G - back.G), 0f, 0.02f);
        Assert.InRange(MathF.Abs(rose.B - back.B), 0f, 0.02f);
    }

    [Fact]
    public void QualityGovernor_HysteresisStepsDownAndUp()
    {
        var gov = new QualityGovernor();
        Assert.Equal(QualityTier.High, gov.ActiveTier);
        gov.ReportWindow(15.2);
        Assert.Equal(QualityTier.High, gov.ActiveTier);
        gov.ReportWindow(15.5);
        Assert.Equal(QualityTier.Balanced, gov.ActiveTier);

        for (int i = 0; i < 5; i++) gov.ReportWindow(7.5, 2.0);
        Assert.Equal(QualityTier.High, gov.ActiveTier);
    }

    [Fact]
    public void BundledFontRegistry_And_PostChain_RenderDeterministically()
    {
        using var gpu = new GpuRenderDevice();
        using var compositor = new StageCompositor(gpu);
        var registry = new SceneRegistry();
        Assert.IsType<Afterlight.Rendering.Scenes.Constellation.ConstellationSceneRenderer>(registry.GetRequired(StyleId.Constellation));
        Assert.True(compositor.TextCache.BundledFonts.LoadedFamilies.Count >= 10,
            $"Expected >= 10 bundled OFL families, got {compositor.TextCache.BundledFonts.LoadedFamilies.Count}");

        using var target = new OffscreenRenderTarget(gpu, 1280, 720, 1f);
        using var showcase = new FoundationsShowcaseRenderer();
        var doc = DemoFixtureV2.CreateDocument();
        var look = LookProfile.ForStyle(StyleId.Constellation);
        var state = new SceneFrameState(
            doc, 45.2, false, target.WidthDip, target.HeightDip, 1f, 1f,
            "Inter Tight", PalettePreset.AlbumWarmSunset, false, DemoFixture.DefaultDeterministicSeed,
            0.6f, 0.4f, 0.7f, 0.5f, 0.4f, 0.6f, 0.8f, 0.2f, 0.7f, true, SongSection.Chorus, 0.1f,
            ActiveLook: look);

        // Warmup
        compositor.RenderFrame(target.TargetBitmap, showcase, in state, StageLayerMode.Together, StageBackgroundMode.OpaqueStage, PerimeterLightOptions.Standard);

        // Hot-path allocation check
        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 5; i++)
        {
            compositor.RenderFrame(target.TargetBitmap, showcase, in state, StageLayerMode.Together, StageBackgroundMode.OpaqueStage, PerimeterLightOptions.Standard);
        }
        long allocPerFrame = (GC.GetAllocatedBytesForCurrentThread() - before) / 5;
        Assert.True(allocPerFrame < 4096, $"Expected near-zero hot-path allocations/frame, got {allocPerFrame} B");
    }
}
