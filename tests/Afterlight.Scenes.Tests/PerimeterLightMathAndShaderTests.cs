using Afterlight.Core;
using Afterlight.Rendering;
using Afterlight.Rendering.Capture;
using Afterlight.Rendering.Lighting;
using Afterlight.Rendering.Platform;
using Xunit;

namespace Afterlight.Scenes.Tests;

public sealed class PerimeterLightMathAndShaderTests
{
    [Fact]
    public void PerimeterArcMath_CornerMapping_IsMonotonicAndContinuous()
    {
        const float w = 1920f;
        const float h = 1080f;
        const float r = 24f;
        float p = PerimeterArcMath.ComputePerimeterLength(w, h, r);
        Assert.True(p > 2f * (w + h - 4f * r));

        // Trace top-right corner from just before corner onto right edge
        float sBeforeCorner = PerimeterArcMath.MapPointToArcLength(w * 0.5f - r - 10f, -h * 0.5f, w * 0.5f, h * 0.5f, r);
        float sMidCorner = PerimeterArcMath.MapPointToArcLength(w * 0.5f - r * 0.29f, -h * 0.5f + r * 0.29f, w * 0.5f, h * 0.5f, r);
        float sAfterCorner = PerimeterArcMath.MapPointToArcLength(w * 0.5f, -h * 0.5f + r + 10f, w * 0.5f, h * 0.5f, r);

        Assert.True(sBeforeCorner < sMidCorner, $"Expected {sBeforeCorner} < {sMidCorner}");
        Assert.True(sMidCorner < sAfterCorner, $"Expected {sMidCorner} < {sAfterCorner}");
    }

    [Fact]
    public void PerimeterArcMath_WrapArcDistance_IsSymmetricAndBoundedByHalfPerimeter()
    {
        const float p = 6000f;
        float d1 = PerimeterArcMath.WrapArcDistance(5950f, 30f, p);
        float d2 = PerimeterArcMath.WrapArcDistance(30f, 5950f, p);
        Assert.Equal(80f, d1, precision: 2);
        Assert.Equal(d1, d2, precision: 2);
    }

    [Fact]
    public void PerimeterArcMath_ComputeLobeCenter_IsContinuousAcrossPerimeterWrap()
    {
        const float p = 6000f;
        const float tRev = 12.0f;
        float sJustBefore = PerimeterArcMath.ComputeLobeCenter(0f, 1, p, tRev, 11.99);
        float sJustAfter = PerimeterArcMath.ComputeLobeCenter(0f, 1, p, tRev, 12.01);

        float wrapDelta = PerimeterArcMath.WrapArcDistance(sJustBefore, sJustAfter, p);
        float expectedDelta = (p / tRev) * 0.02f;
        Assert.Equal(expectedDelta, wrapDelta, precision: 1);
    }

    [Fact]
    public void PerimeterLightRenderer_RendersOrbitAndDropFrames_WithoutThrowing()
    {
        using var gpu = new GpuRenderDevice();
        using var compositor = new StageCompositor(gpu);
        using var target = new OffscreenRenderTarget(gpu, 1280, 720, 1f);
        var doc = DemoFixtureV2.CreateDocument();
        AudioFrameMetrics dropMetrics = DemoFixtureV2.EvaluateAudioMetrics(45.2);

        var state = new SceneFrameState(
            Document: doc,
            TimeSeconds: 45.2,
            IsPaused: false,
            WidthDip: target.WidthDip,
            HeightDip: target.HeightDip,
            DpiScale: 1f,
            TextSizeScale: 1f,
            FontFamilyName: "Segoe UI Variable",
            Palette: PalettePreset.AlbumWarmSunset,
            ReducedMotion: false,
            DeterministicSeed: DemoFixture.DefaultDeterministicSeed,
            AudioEnvelope: dropMetrics.Envelope,
            AudioTransient: dropMetrics.Transient,
            Bass: dropMetrics.Bass,
            Mid: dropMetrics.Mid,
            High: dropMetrics.High,
            Rms: dropMetrics.Rms,
            Beat: dropMetrics.Beat,
            BuildAmount: dropMetrics.BuildAmount,
            DropIntensity: dropMetrics.DropIntensity,
            IsDropActive: dropMetrics.IsDropActive,
            Section: dropMetrics.Section,
            SectionProgress: dropMetrics.SectionProgress);

        compositor.RenderFrame(
            target.TargetBitmap,
            sceneRenderer: null,
            in state,
            StageLayerMode.LightOnly,
            StageBackgroundMode.OpaqueStage,
            PerimeterLightOptions.Standard with { Preset = PerimeterLightPreset.Aurora, Mode = PerimeterLightMode.Orbit });
    }
}
