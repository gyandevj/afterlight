using System.Numerics;
using Afterlight.Core;
using Afterlight.Rendering;
using Afterlight.Rendering.Capture;
using Afterlight.Rendering.Foundations;
using Afterlight.Rendering.Icons;
using Afterlight.Rendering.Lighting;
using Afterlight.Rendering.Platform;
using Afterlight.Rendering.Scenes.Constellation;
using Afterlight.Rendering.Scenes.Shared;
using Xunit;

namespace Afterlight.Scenes.Tests;

public sealed class Stage3BVisualAndIconTests
{
    [Fact]
    public void IconDictionary_Lexicon_200PlusCases_StopwordsAndUnicodeEmoji()
    {
        string[] positiveWords =
        [
            "moon", "moons", "moonlight", "night", "midnight", "star", "stars", "fire", "flame", "burn",
            "rain", "drop", "tears", "heart", "love", "crown", "king", "queen", "phone", "call",
            "ocean", "wave", "road", "street", "sun", "sunrise", "sunset", "gold", "lightning", "thunder",
            "cloud", "fog", "snow", "ice", "blossom", "sakura", "flower", "rose", "tree", "butterfly",
            "bird", "dove", "music", "headphones", "mic", "sing", "guitar", "clock", "hourglass", "wait",
            "key", "lock", "gem", "diamond", "money", "cash", "plane", "car", "drive", "rocket",
            "boat", "ship", "home", "house", "city", "skyline", "shibuya", "tokyo", "neon", "bridge",
            "window", "seat", "paper", "book", "bookmark", "compass", "map", "world", "pin", "light",
            "candle", "camera", "flash", "film", "tv", "mirror", "glass", "crystal", "ghost", "shadow",
            "cool", "angel", "eyes", "look", "footsteps", "walk", "trophy", "win", "party", "balloon",
            "ribbon", "promise", "afterlight", "horizon", "breathe", "silence", "月", "夜", "星", "光", "海", "愛"
        ];

        foreach (string w in positiveWords)
        {
            Assert.True(IconDictionary.TryMatch(w, out SemanticIconKind kind) && kind != SemanticIconKind.None,
                $"Expected icon match for '{w}'");
        }

        string[] stopwords = ["the", "a", "an", "and", "or", "but", "in", "on", "at", "to", "for", "of", "with", "i", "you", "we", "me", "my", "it", "this", "that"];
        foreach (string sw in stopwords)
        {
            Assert.False(IconDictionary.TryMatch(sw, out _), $"Stopword '{sw}' must not match an icon");
        }

        Assert.True(IconDictionary.TryMatchPhraseWindow(["Times", "Square"], 0, out SemanticIconKind ts) && ts == SemanticIconKind.City);
        Assert.True(IconDictionary.TryMatchPhraseWindow(["Shibuya", "Crossing"], 0, out SemanticIconKind sc) && sc == SemanticIconKind.Bridge);
        Assert.True(IconDictionary.TryMatchPhraseWindow(["broken", "heart"], 0, out SemanticIconKind bh) && bh == SemanticIconKind.BrokenHeart);

        foreach (string em in new[] { "✨", "🔥", "🌙", "❤️", "👑", "🌊", "💔", "💖", "📱", "⚡" })
        {
            Assert.True(IconDictionary.TryExtractUnicodeEmoji(em, out string cluster, out SemanticIconKind mk));
            Assert.False(string.IsNullOrEmpty(cluster));
            Assert.NotEqual(SemanticIconKind.None, mk);
        }

        Assert.False(IconDictionary.IsFamilyFriendlySafe("fuck", familyFriendly: true));
        Assert.True(IconDictionary.IsFamilyFriendlySafe("fuck", familyFriendly: false));
    }

    [Theory]
    [InlineData(IconVisualStyle.Fluent3D)]
    [InlineData(IconVisualStyle.ColorEmoji)]
    [InlineData(IconVisualStyle.CuteVector)]
    public void RichIconRenderer_AllThreeStyles_RenderNonEmptyPixels(IconVisualStyle style)
    {
        using var gpu = new GpuRenderDevice();
        using var compositor = new StageCompositor(gpu);
        using var target = new OffscreenRenderTarget(gpu, 256, 256, 1f);
        using var iconRenderer = new RichIconRenderer();

        var dc = gpu.D2DContext;
        dc.Target = target.TargetBitmap;
        dc.BeginDraw();
        dc.Clear(new Vortice.Mathematics.Color4(0f, 0f, 0f, 1f));
        iconRenderer.DrawIcon(dc, compositor.TextCache, null, SemanticIconKind.Moon, null, style, new Vector2(128, 128), 96f, 1f);
        dc.EndDraw();
        dc.Target = null;

        byte[] pxFull = new byte[256 * 256 * 4];
        target.CopyBgraPixels(pxFull);
        long sumFull = 0;
        int lit = 0;
        for (int i = 0; i < pxFull.Length; i += 4)
        {
            if (pxFull[i] > 5 || pxFull[i + 1] > 5 || pxFull[i + 2] > 5) lit++;
            sumFull += pxFull[i] + pxFull[i + 1] + pxFull[i + 2];
        }
        Assert.True(lit > 200, $"Icon style {style} rendered only {lit} lit pixels.");

        dc.Target = target.TargetBitmap;
        dc.BeginDraw();
        dc.Clear(new Vortice.Mathematics.Color4(0f, 0f, 0f, 1f));
        iconRenderer.DrawIcon(dc, compositor.TextCache, null, SemanticIconKind.Moon, null, style, new Vector2(128, 128), 96f, 0.12f);
        dc.EndDraw();
        dc.Target = null;

        byte[] pxDim = new byte[256 * 256 * 4];
        target.CopyBgraPixels(pxDim);
        long sumDim = 0;
        for (int i = 0; i < pxDim.Length; i += 4)
        {
            sumDim += pxDim[i] + pxDim[i + 1] + pxDim[i + 2];
        }
        Assert.True(sumDim < sumFull * 0.4, $"Icon style {style} did not attenuate at opacity 0.12 (dim={sumDim}, full={sumFull}).");
    }

    [Fact]
    public void ConstellationPhrasePlanner_UsesAtLeastFiveShapes_AndHeroToBodyRatioAtLeast6To1()
    {
        using var gpu = new GpuRenderDevice();
        using var compositor = new StageCompositor(gpu);
        var doc = DemoFixtureV2.CreateDocument();
        var plans = ConstellationPhrasePlanner.BuildDocumentPlan(
            doc, compositor.TextCache, 1920f, 1080f, 1f, "Inter Tight", DemoFixture.DefaultDeterministicSeed, false);

        Assert.True(plans.Select(static p => p.Shape).Distinct().Count() >= 5, "Constellation must use >= 5 distinct shapes across Demo v2");
        foreach (var p in plans)
        {
            float maxHero = p.Nodes.Max(static n => n.HeroFontSizeDip);
            float avgBody = p.Nodes.Average(static n => n.SmallFontSizeDip);
            float ratio = maxHero / avgBody;
            Assert.True(ratio >= 6.0f, $"Phrase {p.PhraseIndex} hero:body ratio {ratio:0.0} < 6.0");
        }
    }

    [Fact]
    public void StyleTransitionController_BlendsOver320Ms()
    {
        using var gpu = new GpuRenderDevice();
        using var compositor = new StageCompositor(gpu);
        using var target = new OffscreenRenderTarget(gpu, 640, 360, 1f);
        using var transition = new StyleTransitionController();
        var registry = new SceneRegistry();
        var doc = DemoFixtureV2.CreateDocument();
        var state = new SceneFrameState(doc, 45.2, false, target.WidthDip, target.HeightDip, 1f, 1f, "Inter Tight", PalettePreset.AlbumWarmSunset, false, DemoFixture.DefaultDeterministicSeed);

        transition.RenderWithTransition(gpu, compositor, target.TargetBitmap, registry.GetRequired(StyleId.Constellation), in state, StageLayerMode.LyricsOnly, StageBackgroundMode.OpaqueStage, PerimeterLightOptions.Standard, 0.0);
        Assert.False(transition.IsTransitioning);

        transition.RenderWithTransition(gpu, compositor, target.TargetBitmap, registry.GetRequired(StyleId.Visual), in state, StageLayerMode.LyricsOnly, StageBackgroundMode.OpaqueStage, PerimeterLightOptions.Standard, 0.16);
        Assert.True(transition.IsTransitioning);

        transition.RenderWithTransition(gpu, compositor, target.TargetBitmap, registry.GetRequired(StyleId.Visual), in state, StageLayerMode.LyricsOnly, StageBackgroundMode.OpaqueStage, PerimeterLightOptions.Standard, 0.60);
        Assert.False(transition.IsTransitioning);
    }
}
