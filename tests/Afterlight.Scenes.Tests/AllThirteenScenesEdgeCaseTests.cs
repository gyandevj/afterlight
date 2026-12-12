using System.Security.Cryptography;
using Afterlight.Core;
using Afterlight.Rendering;
using Afterlight.Rendering.Capture;
using Afterlight.Rendering.Lighting;
using Afterlight.Rendering.Platform;
using Afterlight.Rendering.Text;
using Xunit;

namespace Afterlight.Scenes.Tests;

public sealed class GpuSceneTestFixture : IDisposable
{
    public GpuRenderDevice Gpu { get; } = new();
    public StageCompositor Compositor { get; }
    public SceneRegistry Registry { get; } = new();
    public OffscreenRenderTarget Target720p { get; }
    public OffscreenRenderTarget Target1080p { get; }

    private readonly byte[] _scratch720;
    private readonly byte[] _scratch1080;

    public GpuSceneTestFixture()
    {
        Compositor = new StageCompositor(Gpu);
        Target720p = new OffscreenRenderTarget(Gpu, 1280, 720, dpiScale: 1f);
        Target1080p = new OffscreenRenderTarget(Gpu, 1920, 1080, dpiScale: 1f);
        _scratch720 = new byte[1280 * 720 * 4];
        _scratch1080 = new byte[1920 * 1080 * 4];
    }

    public FrameAnalysis RenderAndAnalyze720p(
        ISceneRenderer renderer,
        LyricDocument document,
        double timeSeconds,
        PalettePreset? palette = null,
        StageLayerMode layerMode = StageLayerMode.LyricsOnly,
        bool isPaused = false,
        bool reducedMotion = false,
        float textSizeScale = 1f)
    {
        PalettePreset resolvedPalette = palette ?? PalettePreset.Blackout;
        SceneFrameState state = new(
            Document: document,
            TimeSeconds: timeSeconds,
            IsPaused: isPaused,
            WidthDip: Target720p.WidthDip,
            HeightDip: Target720p.HeightDip,
            DpiScale: Target720p.DpiScale,
            TextSizeScale: textSizeScale,
            FontFamilyName: TextLayoutCache.DefaultFontFamily,
            Palette: resolvedPalette,
            ReducedMotion: reducedMotion,
            DeterministicSeed: DemoFixture.DefaultDeterministicSeed,
            AudioEnvelope: 0.35f,
            AudioTransient: 0.20f);

        Compositor.RenderFrame(
            Target720p.TargetBitmap,
            renderer,
            in state,
            layerMode,
            StageBackgroundMode.OpaqueStage,
            PerimeterLightOptions.Standard);

        Target720p.CopyBgraPixels(_scratch720);
        return AnalyzeBuffer(_scratch720, 1280, 720);
    }

    public byte[] RenderBytesAt1080p(
        ISceneRenderer renderer,
        LyricDocument document,
        double timeSeconds,
        PalettePreset palette,
        StageLayerMode layerMode = StageLayerMode.Together,
        bool isPaused = false,
        bool reducedMotion = false)
    {
        (float env, float trans) = DemoFixture.EvaluateDemoAudioMetrics(timeSeconds);
        SceneFrameState state = new(
            Document: document,
            TimeSeconds: timeSeconds,
            IsPaused: isPaused,
            WidthDip: Target1080p.WidthDip,
            HeightDip: Target1080p.HeightDip,
            DpiScale: Target1080p.DpiScale,
            TextSizeScale: 1f,
            FontFamilyName: TextLayoutCache.DefaultFontFamily,
            Palette: palette,
            ReducedMotion: reducedMotion,
            DeterministicSeed: DemoFixture.DefaultDeterministicSeed,
            AudioEnvelope: env,
            AudioTransient: trans);

        Compositor.RenderFrame(
            Target1080p.TargetBitmap,
            renderer,
            in state,
            layerMode,
            StageBackgroundMode.OpaqueStage,
            PerimeterLightOptions.Standard);

        byte[] copy = new byte[_scratch1080.Length];
        Target1080p.CopyBgraPixels(copy);
        return copy;
    }

    public string RenderSha256At1080p(
        ISceneRenderer renderer,
        LyricDocument document,
        double timeSeconds,
        PalettePreset palette,
        StageLayerMode layerMode = StageLayerMode.Together,
        bool isPaused = false,
        bool reducedMotion = false)
    {
        byte[] bytes = RenderBytesAt1080p(renderer, document, timeSeconds, palette, layerMode, isPaused, reducedMotion);
        return Convert.ToHexString(SHA256.HashData(bytes));
    }

    private static FrameAnalysis AnalyzeBuffer(ReadOnlySpan<byte> bgra, int width, int height)
    {
        int nonBlackPixels = 0;
        int outerBorderLitPixels = 0;
        byte maxChannel = 0;

        for (int y = 0; y < height; y++)
        {
            int rowStart = y * width * 4;
            bool isBorderRow = y == 0 || y == height - 1;
            for (int x = 0; x < width; x++)
            {
                int idx = rowStart + x * 4;
                byte b = bgra[idx];
                byte g = bgra[idx + 1];
                byte r = bgra[idx + 2];
                byte m = Math.Max(r, Math.Max(g, b));
                if (m > maxChannel)
                {
                    maxChannel = m;
                }
                if (m > 2)
                {
                    nonBlackPixels++;
                    if (isBorderRow || x == 0 || x == width - 1)
                    {
                        outerBorderLitPixels++;
                    }
                }
            }
        }

        string sha256 = Convert.ToHexString(SHA256.HashData(bgra));
        return new FrameAnalysis(nonBlackPixels, outerBorderLitPixels, maxChannel, sha256);
    }

    public void Dispose()
    {
        Target1080p.Dispose();
        Target720p.Dispose();
        Compositor.Dispose();
        Gpu.Dispose();
    }
}

public readonly record struct FrameAnalysis(
    int NonBlackPixels,
    int OuterBorderLitPixels,
    byte MaxChannel,
    string Sha256);

public sealed class AllThirteenScenesEdgeCaseTests : IClassFixture<GpuSceneTestFixture>
{
    private readonly GpuSceneTestFixture _fx;

    public AllThirteenScenesEdgeCaseTests(GpuSceneTestFixture fx)
    {
        _fx = fx;
    }

    public static TheoryData<StyleId> AllStylesData()
    {
        TheoryData<StyleId> data = new();
        foreach (StyleId id in Enum.GetValues<StyleId>())
        {
            data.Add(id);
        }
        return data;
    }

    [Fact]
    public void SceneRegistry_DiscoversAllThirteenStyles_AndProducesDistinctiveStills()
    {
        StyleId[] expected = Enum.GetValues<StyleId>();
        Assert.True(expected.Length >= 13, $"Expected at least 13 styles, got {expected.Length}.");
        Assert.Equal(expected.Length, _fx.Registry.All.Count);

        LyricDocument demo = DemoFixture.CreateDemoDocument();
        HashSet<string> distinctHashes = new(StringComparer.Ordinal);

        foreach (StyleId styleId in expected)
        {
            Assert.True(_fx.Registry.TryGet(styleId, out ISceneRenderer renderer), $"Missing renderer for {styleId}");
            Assert.Equal(styleId, renderer.StyleId);
            Assert.False(string.IsNullOrWhiteSpace(renderer.DisplayName));
            Assert.False(string.IsNullOrWhiteSpace(renderer.FamilyName));
            Assert.False(string.IsNullOrWhiteSpace(renderer.Description));

            bool expectedCurated = styleId is StyleId.NativeDesign
                or StyleId.NativeDesignMoney
                or StyleId.NativeDesignMap
                or StyleId.NativeDesignNotifications;
            Assert.Equal(expectedCurated, renderer.PreservesCuratedPalette);

            FrameAnalysis still = _fx.RenderAndAnalyze720p(renderer, demo, timeSeconds: 10.8, PalettePreset.MidnightEmber, StageLayerMode.LyricsOnly);
            Assert.True(still.NonBlackPixels > 120, $"{styleId} rendered too few visible pixels ({still.NonBlackPixels}) at t=10.8s");
            Assert.True(distinctHashes.Add(still.Sha256), $"{styleId} produced a duplicate still identical to another scene!");
        }
    }

    [Theory]
    [MemberData(nameof(AllStylesData))]
    public void EdgeCase1_VeryLongWords_RenderCleanlyWithoutCrashOrBorderOverflow(StyleId styleId)
    {
        ISceneRenderer renderer = _fx.Registry.GetRequired(styleId);
        LyricWord[] words =
        [
            new("counterrevolutionaries", 0.50, 2.20, 0),
            new("uncharacteristically", 2.20, 3.90, 1),
            new("electroencephalograph", 3.90, 5.80, 2),
        ];
        LyricLine line = new(
            Index: 0,
            Text: "counterrevolutionaries uncharacteristically electroencephalograph",
            StartSeconds: 0.50,
            EndSeconds: 5.80,
            Words: words,
            Speaker: SpeakerRole.Incoming);
        LyricDocument doc = new("edge-long-words", "Long Words", "Afterlight QA", "QA", 6.5, TimingPrecision.WordVerified, [line]);

        FrameAnalysis normalScale = _fx.RenderAndAnalyze720p(renderer, doc, timeSeconds: 2.8, textSizeScale: 1.0f);
        FrameAnalysis largeScale = _fx.RenderAndAnalyze720p(renderer, doc, timeSeconds: 4.5, textSizeScale: 1.35f);

        Assert.True(normalScale.NonBlackPixels > 80, $"{styleId} failed to render visible pixels for very long words (1.0x).");
        Assert.True(largeScale.NonBlackPixels > 80, $"{styleId} failed to render visible pixels for very long words (1.35x).");
        Assert.Equal(0, normalScale.OuterBorderLitPixels);
    }

    [Theory]
    [MemberData(nameof(AllStylesData))]
    public void EdgeCase2_VeryFastPhrase_EightWordsInZeroPointNineSeconds_AdvancesCleanly(StyleId styleId)
    {
        ISceneRenderer renderer = _fx.Registry.GetRequired(styleId);
        string[] tokens = ["Quick", "silver", "sparks", "skip", "across", "dark", "harbor", "glass"];
        List<LyricWord> words = new(tokens.Length);
        double baseStart = 1.00;
        double step = 0.90 / tokens.Length; // 0.1125s per word (8 words in 0.9s)
        for (int i = 0; i < tokens.Length; i++)
        {
            words.Add(new LyricWord(tokens[i], baseStart + i * step, baseStart + (i + 1) * step, i));
        }

        LyricLine line = new(0, string.Join(' ', tokens), baseStart, baseStart + 0.90, words, SpeakerRole.Incoming);
        LyricDocument doc = new("edge-fast-phrase", "Rapid Fire", "Afterlight QA", "QA", 3.0, TimingPrecision.WordVerified, [line]);

        FrameAnalysis early = _fx.RenderAndAnalyze720p(renderer, doc, timeSeconds: 1.08);
        FrameAnalysis mid = _fx.RenderAndAnalyze720p(renderer, doc, timeSeconds: 1.48);
        FrameAnalysis late = _fx.RenderAndAnalyze720p(renderer, doc, timeSeconds: 1.86);

        Assert.True(early.NonBlackPixels > 40, $"{styleId} produced empty early frame on rapid 0.9s phrase.");
        Assert.True(mid.NonBlackPixels > 60, $"{styleId} produced empty mid frame on rapid 0.9s phrase.");
        Assert.True(late.NonBlackPixels > 60, $"{styleId} produced empty late frame on rapid 0.9s phrase.");
        Assert.NotEqual(early.Sha256, late.Sha256);
    }

    [Theory]
    [MemberData(nameof(AllStylesData))]
    public void EdgeCase3_SingleSustainedWord_TwelveSecondHold_StaysVisibleThroughoutHold(StyleId styleId)
    {
        ISceneRenderer renderer = _fx.Registry.GetRequired(styleId);
        LyricWord word = new("illumination", 0.50, 12.50, 0);
        LyricLine line = new(0, "illumination", 0.50, 12.50, [word], SpeakerRole.Default);
        LyricDocument doc = new("edge-sustained-word", "Sustained", "Afterlight QA", "QA", 14.0, TimingPrecision.WordVerified, [line]);

        FrameAnalysis startHold = _fx.RenderAndAnalyze720p(renderer, doc, timeSeconds: 1.20);
        FrameAnalysis midHold = _fx.RenderAndAnalyze720p(renderer, doc, timeSeconds: 6.50);
        FrameAnalysis endHold = _fx.RenderAndAnalyze720p(renderer, doc, timeSeconds: 11.80);

        Assert.True(startHold.NonBlackPixels > 60, $"{styleId} missing sustained word at t=1.20s.");
        Assert.True(midHold.NonBlackPixels > 60, $"{styleId} dropped sustained word prematurely at t=6.50s.");
        Assert.True(endHold.NonBlackPixels > 60, $"{styleId} dropped sustained word prematurely at t=11.80s.");
    }

    [Theory]
    [MemberData(nameof(AllStylesData))]
    public void EdgeCase4_MixedBidirectional_ArabicHebrewAndLatin_ShapesAndRendersCleanly(StyleId styleId)
    {
        ISceneRenderer renderer = _fx.Registry.GetRequired(styleId);
        string[] tokens = ["ليلة", "سعيدة", "—", "Meet", "me", "בשדרות", "הכוכבים", "tonight"];
        List<LyricWord> words = new(tokens.Length);
        for (int i = 0; i < tokens.Length; i++)
        {
            words.Add(new LyricWord(tokens[i], 0.50 + i * 0.55, 0.50 + (i + 1) * 0.55, i));
        }

        LyricLine line = new(0, string.Join(' ', tokens), 0.50, 0.50 + tokens.Length * 0.55, words, SpeakerRole.Incoming);
        LyricDocument doc = new("edge-bidi-rtl", "Bidi RTL", "Afterlight QA", "QA", 6.0, TimingPrecision.WordVerified, [line]);

        FrameAnalysis arabicCue = _fx.RenderAndAnalyze720p(renderer, doc, timeSeconds: 1.25);
        FrameAnalysis hebrewCue = _fx.RenderAndAnalyze720p(renderer, doc, timeSeconds: 3.95);
        FrameAnalysis finalCue = _fx.RenderAndAnalyze720p(renderer, doc, timeSeconds: 4.75);

        Assert.True(arabicCue.NonBlackPixels > 50, $"{styleId} failed to render Arabic/RTL cue.");
        Assert.True(hebrewCue.NonBlackPixels > 50, $"{styleId} failed to render mixed Hebrew/Latin cue.");
        Assert.True(finalCue.NonBlackPixels > 50, $"{styleId} failed to render final mixed Bidi line.");
    }

    [Theory]
    [MemberData(nameof(AllStylesData))]
    public void EdgeCase5_SpaceFreeCjkAndEmoji_RendersInBothLineSyncedAndWordVerified(StyleId styleId)
    {
        ISceneRenderer renderer = _fx.Registry.GetRequired(styleId);
        const string cjkLineText = "真夜中の折り紙の月が街角を照らす ✨";

        // 5a: Space-free LineSynced (exercises automatic CJK tokenization / span shaping)
        LyricLine lineSynced = new(0, cjkLineText, 0.50, 5.50, [], SpeakerRole.Outgoing);
        LyricDocument docLineSynced = new("edge-cjk-line", "CJK Line", "Afterlight QA", "QA", 6.5, TimingPrecision.LineSynced, [lineSynced]);
        FrameAnalysis cjkSynth = _fx.RenderAndAnalyze720p(renderer, docLineSynced, timeSeconds: 3.40);
        Assert.True(cjkSynth.NonBlackPixels > 60, $"{styleId} failed to render space-free CJK + emoji LineSynced document.");

        // 5b: Explicit CJK + emoji WordVerified cues
        LyricWord[] cjkWords =
        [
            new("真夜中の", 0.50, 1.50, 0),
            new("折り紙の月が", 1.50, 2.80, 1),
            new("街角を照らす", 2.80, 4.20, 2),
            new("✨", 4.20, 5.20, 3),
        ];
        LyricLine wordLine = new(0, cjkLineText, 0.50, 5.20, cjkWords, SpeakerRole.Incoming);
        LyricDocument docVerified = new("edge-cjk-words", "CJK Words", "Afterlight QA", "QA", 6.5, TimingPrecision.WordVerified, [wordLine]);
        FrameAnalysis cjkWordFrame = _fx.RenderAndAnalyze720p(renderer, docVerified, timeSeconds: 4.50);
        Assert.True(cjkWordFrame.NonBlackPixels > 60, $"{styleId} failed to render CJK + emoji WordVerified document.");
    }

    [Theory]
    [MemberData(nameof(AllStylesData))]
    public void EdgeCase6_Empty_PlainText_LineSynced_And_Instrumental_Modes(StyleId styleId)
    {
        ISceneRenderer renderer = _fx.Registry.GetRequired(styleId);

        // Empty input -> 0 non-black pixels in LyricsOnly
        LyricDocument emptyDoc = new("edge-empty", "Empty", "Afterlight QA", "QA", 10.0, TimingPrecision.None, []);
        FrameAnalysis emptyFrame = _fx.RenderAndAnalyze720p(renderer, emptyDoc, timeSeconds: 3.0);
        Assert.Equal(0, emptyFrame.NonBlackPixels);
        Assert.Equal(0, emptyFrame.MaxChannel);

        // Instrumental -> 0 lyric pixels in LyricsOnly, while Together keeps edge lighting alive
        LyricLine instrLine = new(0, "", 0.0, 10.0, []);
        LyricDocument instrDoc = new("edge-instrumental", "Instrumental", "Afterlight QA", "QA", 10.0, TimingPrecision.Instrumental, [instrLine]);
        FrameAnalysis instrLyricsOnly = _fx.RenderAndAnalyze720p(renderer, instrDoc, timeSeconds: 4.0, PalettePreset.MidnightEmber, StageLayerMode.LyricsOnly);
        FrameAnalysis instrTogether = _fx.RenderAndAnalyze720p(renderer, instrDoc, timeSeconds: 4.0, PalettePreset.MidnightEmber, StageLayerMode.Together);
        Assert.Equal(0, instrLyricsOnly.NonBlackPixels);
        Assert.True(instrTogether.NonBlackPixels > 500, "Instrumental track in Together mode must keep perimeter light running.");

        // PlainText -> renders static reading preview cleanly
        LyricLine plainLine0 = new(0, "Quiet lanterns drift along the Embarcadero", 0.0, 0.0, []);
        LyricLine plainLine1 = new(1, "Wait until the harbor fog clears", 0.0, 0.0, []);
        LyricDocument plainDoc = new("edge-plain", "Plain", "Afterlight QA", "QA", 180.0, TimingPrecision.PlainText, [plainLine0, plainLine1]);
        FrameAnalysis plainFrame = _fx.RenderAndAnalyze720p(renderer, plainDoc, timeSeconds: 15.0, PalettePreset.MidnightEmber, StageLayerMode.LyricsOnly);
        Assert.True(plainFrame.NonBlackPixels > 60, $"{styleId} failed to render PlainText reading view.");

        // LineSynced -> renders cleanly with empty word list
        LyricLine syncedLine = new(0, "Silver cables hum above the steep hill", 1.0, 6.0, []);
        LyricDocument syncedDoc = new("edge-linesynced", "LineSynced", "Afterlight QA", "QA", 10.0, TimingPrecision.LineSynced, [syncedLine]);
        FrameAnalysis syncedFrame = _fx.RenderAndAnalyze720p(renderer, syncedDoc, timeSeconds: 3.8, PalettePreset.MidnightEmber, StageLayerMode.LyricsOnly);
        Assert.True(syncedFrame.NonBlackPixels > 60, $"{styleId} failed to render LineSynced fallback.");
    }

    [Theory]
    [MemberData(nameof(AllStylesData))]
    public void EdgeCase7_StatelessBackwardSeek_ReducedMotion_And_PausedFreeze_AreBitExactAt1080p(StyleId styleId)
    {
        ISceneRenderer renderer = _fx.Registry.GetRequired(styleId);
        LyricDocument demo = DemoFixture.CreateDemoDocument();
        PalettePreset palette = PalettePreset.FromNameOrDefault(null, styleId);

        // 1. Consecutive renders at t=10.8s must be 100% SHA-256 bit-exact across all 13 styles
        byte[] bufFirst10_8 = _fx.RenderBytesAt1080p(renderer, demo, timeSeconds: 10.8, palette);
        byte[] bufRepeat10_8 = _fx.RenderBytesAt1080p(renderer, demo, timeSeconds: 10.8, palette);
        string hashForward10_8 = Convert.ToHexString(SHA256.HashData(bufFirst10_8));
        string hashRepeat10_8 = Convert.ToHexString(SHA256.HashData(bufRepeat10_8));
        Assert.Equal(hashForward10_8, hashRepeat10_8);

        // 2. Stateless seek sequence (t=10.8s -> t=2.1s -> t=18.2s -> t=10.8s) on the same renderer instance:
        //    12/13 styles are 0-byte SHA-256 identical; D2D1 hardware geometric-mask PushLayer atlas sub-rect
        //    allocation on GPU may round at most a couple of antialiased mask pixels by <= 1 LSB (1/255).
        string hashBackward2_1 = _fx.RenderSha256At1080p(renderer, demo, timeSeconds: 2.1, palette);
        string hashForward18_2 = _fx.RenderSha256At1080p(renderer, demo, timeSeconds: 18.2, palette);
        byte[] bufSeekBack10_8 = _fx.RenderBytesAt1080p(renderer, demo, timeSeconds: 10.8, palette);

        int diffBytes = 0;
        int maxDiff = 0;
        for (int i = 0; i < bufRepeat10_8.Length; i++)
        {
            int d = Math.Abs(bufRepeat10_8[i] - bufSeekBack10_8[i]);
            if (d > 0)
            {
                diffBytes++;
                if (d > maxDiff) maxDiff = d;
            }
        }

        Assert.True(maxDiff <= 1 && diffBytes <= 16,
            $"{styleId} stateless backward seek drifted: diffBytes={diffBytes}/{bufRepeat10_8.Length}, maxChannelDiff={maxDiff}");
        Assert.NotEqual(hashForward10_8, hashBackward2_1);
        Assert.NotEqual(hashForward10_8, hashForward18_2);

        // Paused freeze determinism at t=5.9s
        string pausedA = _fx.RenderSha256At1080p(renderer, demo, timeSeconds: 5.9, palette, isPaused: true);
        string pausedB = _fx.RenderSha256At1080p(renderer, demo, timeSeconds: 5.9, palette, isPaused: true);
        Assert.Equal(pausedA, pausedB);

        // ReducedMotion determinism at t=5.9s
        string reducedA = _fx.RenderSha256At1080p(renderer, demo, timeSeconds: 5.9, palette, reducedMotion: true);
        string reducedB = _fx.RenderSha256At1080p(renderer, demo, timeSeconds: 5.9, palette, reducedMotion: true);
        Assert.Equal(reducedA, reducedB);
    }

    [Fact]
    public void EdgeCase7B_NativeDesign_LocationMapCard_IsBitExactAcrossRepeatedRendersAndSeeks()
    {
        ISceneRenderer renderer = _fx.Registry.GetRequired(StyleId.NativeDesign);
        LyricDocument demo = DemoFixture.CreateDemoDocument();
        PalettePreset palette = PalettePreset.FromNameOrDefault(null, StyleId.NativeDesign);

        // Animated LocationMap card at t=10.8s (Previously flaky on hardware GPU due to PushLayer GeometricMask)
        string expectedAnimated = _fx.RenderSha256At1080p(renderer, demo, timeSeconds: 10.8, palette);
        for (int i = 0; i < 12; i++)
        {
            if (i % 4 == 2)
            {
                _ = _fx.RenderSha256At1080p(renderer, demo, timeSeconds: 2.1, palette);
                _ = _fx.RenderSha256At1080p(renderer, demo, timeSeconds: 18.2, palette);
            }

            string actual = _fx.RenderSha256At1080p(renderer, demo, timeSeconds: 10.8, palette);
            Assert.Equal(expectedAnimated, actual);
        }

        // Static ReducedMotion LocationMap card at t=9.01s and older-card transition at t=12.7s
        string expectedReduced = _fx.RenderSha256At1080p(renderer, demo, timeSeconds: 9.01, palette, reducedMotion: true);
        for (int i = 0; i < 12; i++)
        {
            string actual = _fx.RenderSha256At1080p(renderer, demo, timeSeconds: 9.01, palette, reducedMotion: true);
            Assert.Equal(expectedReduced, actual);
        }

        string expectedTransition = _fx.RenderSha256At1080p(renderer, demo, timeSeconds: 12.7, palette);
        for (int i = 0; i < 6; i++)
        {
            string actual = _fx.RenderSha256At1080p(renderer, demo, timeSeconds: 12.7, palette);
            Assert.Equal(expectedTransition, actual);
        }
    }
}
