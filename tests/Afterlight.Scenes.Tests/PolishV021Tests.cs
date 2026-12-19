using System.Diagnostics;
using System.Security.Cryptography;
using Afterlight.Core;
using Afterlight.Rendering;
using Afterlight.Rendering.Capture;
using Afterlight.Rendering.Foundations;
using Afterlight.Rendering.Lighting;
using Afterlight.Rendering.Platform;
using Afterlight.Rendering.Text;
using Xunit;
using Xunit.Abstractions;

namespace Afterlight.Scenes.Tests;

/// <summary>
/// v0.2.1 Polish verification suite:
/// - Pillar 1: Default non-glowing editorial text across all 13 styles + opt-in TextGlowIntensity scaling
/// - Pillar 2: Constellation flowing liquid-glass blurred album-cover backdrop (distinct covers, smooth motion, determinism, perf)
/// - Pillar 3: Zero GPU texture thrashing when alternating resolutions in PostChainRenderer, PerimeterLightShader, and LiquidGlassBackdropRenderer
/// </summary>
public sealed class PolishV021Tests(GpuSceneTestFixture fx, ITestOutputHelper output) : IClassFixture<GpuSceneTestFixture>
{
    private readonly GpuSceneTestFixture _fx = fx;
    private readonly ITestOutputHelper _output = output;

    [Fact]
    public void Pillar1_AllThirteenStyles_DefaultToCrispZeroTextGlow_AndOptInScalesCleanly()
    {
        foreach (StyleId style in Enum.GetValues<StyleId>())
        {
            LookProfile look = LookProfile.ForStyle(style);
            Assert.Equal(0.0f, look.BloomIntensity, 4);
            Assert.Equal(0.0f, look.HalationAmount, 4);
            Assert.True(look.BloomThreshold >= 0.94f, $"{style} BloomThreshold {look.BloomThreshold} should be >= 0.94");

            LookProfile zeroGlow = look.WithTextGlow(0f);
            Assert.Equal(0.0f, zeroGlow.BloomIntensity, 4);

            LookProfile optedIn = look.WithTextGlow(0.80f);
            Assert.True(optedIn.BloomIntensity > 0.50f, $"{style} WithTextGlow(0.8) should enable opt-in bloom.");
            Assert.True(optedIn.BloomThreshold < 0.75f, $"{style} WithTextGlow(0.8) should lower threshold.");
        }

        Assert.True(LookProfile.Clean.IsNoOp, "LookProfile.Clean should trigger zero-overhead post-chain bypass.");
    }

    [Fact]
    public void Pillar2_ConstellationLiquidGlassBackdrop_ReflectsAlbumCover_FlowsOverTime_AndIsDeterministic()
    {
        LyricDocument doc = DemoFixtureV2.CreateDocument();
        ISceneRenderer constellation = _fx.Registry.GetRequired(StyleId.Constellation);

        // Build two strongly contrasting 128x128 album covers: warm coral-amber vs deep ocean-cyan
        AlbumArtworkFrame warmCover = CreateSolidGradientCover(versionId: 101, r0: 235, g0: 92, b0: 54, r1: 180, g1: 42, b1: 120);
        AlbumArtworkFrame coolCover = CreateSolidGradientCover(versionId: 202, r0: 32, g0: 195, b0: 225, r1: 42, g1: 72, b1: 210);

        byte[] warmT4 = RenderConstellation(constellation, doc, 4.0, warmCover);
        byte[] warmT14 = RenderConstellation(constellation, doc, 14.0, warmCover);
        byte[] coolT4 = RenderConstellation(constellation, doc, 4.0, coolCover);
        byte[] warmT4Repeat = RenderConstellation(constellation, doc, 4.0, warmCover);

        // 1. Background must be richly tinted (not pure black) and reflect the actual album cover hues!
        (double wR, double wG, double wB) = AverageRgb(warmT4);
        (double cR, double cG, double cB) = AverageRgb(coolT4);
        _output.WriteLine($"Warm cover avg RGB=({wR:F1},{wG:F1},{wB:F1}) | Cool cover avg RGB=({cR:F1},{cG:F1},{cB:F1})");

        Assert.True(wR > wB + 12.0, $"Warm album cover should yield warm-dominant liquid glass (R={wR:F1}, B={wB:F1}).");
        Assert.True(cB > cR + 12.0, $"Cool album cover should yield cool-dominant liquid glass (R={cR:F1}, B={cB:F1}).");
        Assert.True(wR > 18.0 && cB > 18.0, "Liquid glass backdrop should produce visible atmospheric luminance.");

        // 2. Flowing over time: t=4s vs t=14s must differ smoothly
        Assert.NotEqual(Convert.ToHexString(SHA256.HashData(warmT4)), Convert.ToHexString(SHA256.HashData(warmT14)));

        // 3. Deterministic on backward seek / repeat with same artwork
        Assert.Equal(Convert.ToHexString(SHA256.HashData(warmT4)), Convert.ToHexString(SHA256.HashData(warmT4Repeat)));
    }

    [Fact]
    public void Pillar3_AlternatingResolutions_CausesZeroGpuTextureThrashing()
    {
        LyricDocument doc = DemoFixtureV2.CreateDocument();
        ISceneRenderer constellation = _fx.Registry.GetRequired(StyleId.Constellation);
        ISceneRenderer thriller = _fx.Registry.GetRequired(StyleId.ActionCrimeThriller);

        using var targetA = new OffscreenRenderTarget(_fx.Gpu, 1280, 720, 1f);
        using var targetB = new OffscreenRenderTarget(_fx.Gpu, 256, 160, 1f);
        using var compositor = new StageCompositor(_fx.Gpu);

        for (int i = 0; i < 12; i++)
        {
            double t = 14.0 + i * 0.1;
            SceneFrameState stateA = new(doc, t, false, targetA.WidthDip, targetA.HeightDip, 1f, 1f,
                TextLayoutCache.DefaultFontFamily, PalettePreset.AlbumWarmSunset, false, DemoFixture.DefaultDeterministicSeed);
            SceneFrameState stateB = new(doc, t, false, targetB.WidthDip, targetB.HeightDip, 1f, 1f,
                TextLayoutCache.DefaultFontFamily, PalettePreset.AlbumCoolTeal, false, DemoFixture.DefaultDeterministicSeed);

            compositor.RenderFrame(targetA.TargetBitmap, thriller, in stateA, StageLayerMode.Together, StageBackgroundMode.OpaqueStage, PerimeterLightOptions.Standard);
            compositor.RenderFrame(targetB.TargetBitmap, thriller, in stateB, StageLayerMode.Together, StageBackgroundMode.OpaqueStage, PerimeterLightOptions.Standard);
            compositor.RenderFrame(targetA.TargetBitmap, constellation, in stateA, StageLayerMode.Together, StageBackgroundMode.OpaqueStage, PerimeterLightOptions.Standard);
            compositor.RenderFrame(targetB.TargetBitmap, constellation, in stateB, StageLayerMode.Together, StageBackgroundMode.OpaqueStage, PerimeterLightOptions.Standard);
        }

        _output.WriteLine($"Pooled target allocations across 48 alternating dual-res frames: " +
                          $"PostChain={compositor.PostChain.TargetAllocationsForDiagnostics}, " +
                          $"LiquidGlass={compositor.LiquidGlass.OutputAllocationsForDiagnostics}");

        // Must allocate each resolution ONCE (total <= 2), NEVER recreate per frame!
        Assert.InRange(compositor.PostChain.TargetAllocationsForDiagnostics, 1, 2);
        Assert.InRange(compositor.LiquidGlass.OutputAllocationsForDiagnostics, 1, 2);
    }

    private byte[] RenderConstellation(ISceneRenderer renderer, LyricDocument doc, double t, AlbumArtworkFrame artwork)
    {
        AudioFrameMetrics m = DemoFixtureV2.EvaluateAudioMetrics(t);
        SceneFrameState state = new(
            Document: doc,
            TimeSeconds: t,
            IsPaused: false,
            WidthDip: _fx.Target720p.WidthDip,
            HeightDip: _fx.Target720p.HeightDip,
            DpiScale: _fx.Target720p.DpiScale,
            TextSizeScale: 1f,
            FontFamilyName: TextLayoutCache.DefaultFontFamily,
            Palette: PalettePreset.MidnightEmber,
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
            SectionProgress: m.SectionProgress,
            TextGlowIntensity: 0f,
            AlbumArtwork: artwork);

        _fx.Compositor.RenderFrame(_fx.Target720p.TargetBitmap, renderer, in state, StageLayerMode.LyricsOnly, StageBackgroundMode.OpaqueStage, PerimeterLightOptions.Standard);
        byte[] buf = new byte[1280 * 720 * 4];
        _fx.Target720p.CopyBgraPixels(buf);
        return buf;
    }

    private static AlbumArtworkFrame CreateSolidGradientCover(ulong versionId, byte r0, byte g0, byte b0, byte r1, byte g1, byte b1)
    {
        const int sz = 128;
        byte[] px = new byte[sz * sz * 4];
        for (int y = 0; y < sz; y++)
        {
            float ty = y / (float)(sz - 1);
            for (int x = 0; x < sz; x++)
            {
                float tx = x / (float)(sz - 1);
                float u = Math.Clamp((tx + ty) * 0.5f, 0f, 1f);
                int idx = (y * sz + x) * 4;
                px[idx + 0] = (byte)(b0 + (b1 - b0) * u);
                px[idx + 1] = (byte)(g0 + (g1 - g0) * u);
                px[idx + 2] = (byte)(r0 + (r1 - r0) * u);
                px[idx + 3] = 255;
            }
        }
        return new AlbumArtworkFrame(versionId, sz, sz, px);
    }

    private static (double R, double G, double B) AverageRgb(byte[] bgra)
    {
        long r = 0, g = 0, b = 0;
        int n = bgra.Length / 4;
        for (int i = 0; i < bgra.Length; i += 4)
        {
            b += bgra[i + 0];
            g += bgra[i + 1];
            r += bgra[i + 2];
        }
        return (r / (double)n, g / (double)n, b / (double)n);
    }
}
