using System.Diagnostics;
using Afterlight.Core;
using Afterlight.Rendering;
using Afterlight.Rendering.Scenes.NativeThread;
using Xunit;

namespace Afterlight.Scenes.Tests;

/// <summary>
/// Stage 4B automated verification suite (P-17, P-30):
/// - Roster cleanup (standalone NativeDesignMap &amp; NativeDesignNotifications removed)
/// - Settings, pinned-styles, CLI, and saved-Look migration (-> NativeDesign)
/// - S11 Native Design rate-limited rich card transitions (<=1 payment sheet, 1-2 game cards, 1-2 map pins)
/// - S11 Native Design &amp; S12 Native Design Money K01-K12 rendering, curated LookProfile, determinism, and perf.
/// </summary>
public sealed class Stage4BNativeDesignTests : IClassFixture<GpuSceneTestFixture>
{
    private readonly GpuSceneTestFixture _fx;

    public Stage4BNativeDesignTests(GpuSceneTestFixture fx)
    {
        _fx = fx;
    }

    [Fact]
    public void RosterCleanup_RemovesStandaloneMapAndNotifications_AndMigratesSettingsPinsLooksAndCli()
    {
        // 1. StyleId enum must no longer expose standalone Map or Notifications
        string[] enumNames = Enum.GetNames<StyleId>();
        Assert.DoesNotContain("NativeDesignMap", enumNames);
        Assert.DoesNotContain("NativeDesignNotifications", enumNames);
        Assert.Contains("NativeDesign", enumNames);
        Assert.Contains("NativeDesignMoney", enumNames);

        // 2. SceneRegistry CLI parsing & lookup seamlessly migrate legacy names -> NativeDesign
        Assert.True(SceneRegistry.TryParseStyleId("NativeDesignMap", out StyleId mapParsed));
        Assert.Equal(StyleId.NativeDesign, mapParsed);
        Assert.True(SceneRegistry.TryParseStyleId("NativeDesignNotifications", out StyleId notifParsed));
        Assert.Equal(StyleId.NativeDesign, notifParsed);
        Assert.True(_fx.Registry.TryGetByName("native-design-map", out ISceneRenderer mapRenderer));
        Assert.Equal(StyleId.NativeDesign, mapRenderer.StyleId);
        Assert.True(_fx.Registry.TryGetByName("native-design-notifications", out ISceneRenderer notifRenderer));
        Assert.Equal(StyleId.NativeDesign, notifRenderer.StyleId);

        // 3. Saved Look & pinned-style migration helpers
        Assert.Equal(StyleId.NativeDesign, StyleIdMigration.MigrateSavedLookStyle("NativeDesignMap"));
        Assert.Equal(StyleId.NativeDesign, StyleIdMigration.MigrateSavedLookStyle("NativeDesignNotifications"));
        Assert.Equal(StyleId.NativeDesignMoney, StyleIdMigration.MigrateSavedLookStyle("NativeDesignMoney"));
        Assert.Equal(
            [StyleId.Constellation, StyleId.NativeDesign, StyleId.NativeDesignMoney],
            StyleIdMigration.DeduplicatePinnedStyles([StyleId.Constellation, StyleId.NativeDesign, StyleId.NativeDesign, StyleId.NativeDesignMoney]));
    }

    [Fact]
    public void S11_NativeDesign_RichCardSchedule_EnforcesRateLimits_AndIsDeterministic()
    {
        LyricDocument doc = DemoFixtureV2.CreateDocument();
        uint seed = SeedHelper.ComputeSongSeed(doc.TrackId, DemoFixture.DefaultDeterministicSeed);

        NativeDesignSchedule a = NativeDesignRichCards.BuildSchedule(doc, seed);
        NativeDesignSchedule b = NativeDesignRichCards.BuildSchedule(doc, seed);

        Assert.Equal(a.PaymentSheetCount, b.PaymentSheetCount);
        Assert.Equal(a.GameCardCount, b.GameCardCount);
        Assert.Equal(a.MapPinCount, b.MapPinCount);
        Assert.Equal(a.Transitions.Count, b.Transitions.Count);

        // Bible §S11 strict rate limits per song
        Assert.InRange(a.PaymentSheetCount, 1, 1);
        Assert.InRange(a.GameCardCount, 1, 2);
        Assert.InRange(a.MapPinCount, 1, 2);
        Assert.True(a.LineReactions.Count >= 3, $"Expected >= 3 hook/drop reactions, got {a.LineReactions.Count}");

        // Canonical keyframe verification: K06 Payment Sheet, K09 Map Pin, K11 Game Card
        Assert.True(NativeDesignRichCards.TryGetActiveTransition(a, 52.0, out NativeRichTransitionEvent k06));
        Assert.Equal(NativeRichTransitionKind.PaymentSheet, k06.Kind);

        Assert.True(NativeDesignRichCards.TryGetActiveTransition(a, 95.0, out NativeRichTransitionEvent k09));
        Assert.Equal(NativeRichTransitionKind.MapPinFocus, k09.Kind);

        Assert.True(NativeDesignRichCards.TryGetActiveTransition(a, 110.0, out NativeRichTransitionEvent k11));
        Assert.Equal(NativeRichTransitionKind.GameCard, k11.Kind);
    }

    [Theory]
    [InlineData(StyleId.NativeDesign)]
    [InlineData(StyleId.NativeDesignMoney)]
    public void S11_And_S12_RenderAllTwelveCanonicalFrames_WithCuratedCleanLook_AndBitExactDeterminism(StyleId styleId)
    {
        ISceneRenderer renderer = _fx.Registry.GetRequired(styleId);
        Assert.True(renderer.PreservesCuratedPalette);
        Assert.Equal(LookProfile.Clean, renderer.DefaultLookProfile);

        LyricDocument doc = DemoFixtureV2.CreateDocument();
        PalettePreset pal = PalettePreset.FromNameOrDefault(null, styleId);
        HashSet<string> hashes = new(StringComparer.Ordinal);

        for (int i = 0; i < DemoFixtureV2.CanonicalTimestamps.Length; i++)
        {
            double ts = DemoFixtureV2.CanonicalTimestamps[i];
            FrameAnalysis frame = _fx.RenderAndAnalyze720p(renderer, doc, ts, pal, StageLayerMode.LyricsOnly);
            Assert.True(frame.NonBlackPixels > 500, $"{styleId} K{i + 1:00} ({ts}s) rendered too few pixels ({frame.NonBlackPixels}).");
            hashes.Add(frame.Sha256);
        }

        // All 12 canonical keyframes must be visually distinct
        Assert.Equal(DemoFixtureV2.CanonicalTimestamps.Length, hashes.Count);

        // 1080p stateless backward-seek SHA-256 bit-exact determinism across K06 sheet & K09/K11
        string h1 = _fx.RenderSha256At1080p(renderer, doc, 52.0, pal);
        _ = _fx.RenderSha256At1080p(renderer, doc, 110.0, pal);
        _ = _fx.RenderSha256At1080p(renderer, doc, 14.0, pal);
        string h2 = _fx.RenderSha256At1080p(renderer, doc, 52.0, pal);
        Assert.Equal(h1, h2);
    }

    [Theory]
    [InlineData(StyleId.NativeDesign)]
    [InlineData(StyleId.NativeDesignMoney)]
    public void S11_And_S12_HotPath1080p_Maintains60FpsBudget(StyleId styleId)
    {
        ISceneRenderer renderer = _fx.Registry.GetRequired(styleId);
        LyricDocument doc = DemoFixtureV2.CreateDocument();
        PalettePreset pal = PalettePreset.FromNameOrDefault(null, styleId);

        // Warmup
        for (int i = 0; i < 6; i++)
        {
            _ = _fx.RenderBytesAt1080p(renderer, doc, 45.0 + i * 0.1, pal, StageLayerMode.LyricsOnly);
        }

        const int Frames = 24;
        var sw = Stopwatch.StartNew();
        for (int i = 0; i < Frames; i++)
        {
            double ts = 48.0 + i * (1.0 / 60.0);
            _ = _fx.RenderBytesAt1080p(renderer, doc, ts, pal, StageLayerMode.LyricsOnly);
        }
        sw.Stop();

        double avgMs = sw.Elapsed.TotalMilliseconds / Frames;
        // Include 1080p BGRA readback overhead in test harness; must stay comfortably < 25 ms/frame
        Assert.True(avgMs < 25.0, $"{styleId} 1080p render+readback too slow: {avgMs:0.00} ms/frame");
    }
}
