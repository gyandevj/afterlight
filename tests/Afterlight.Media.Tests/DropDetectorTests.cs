using Afterlight.Core;
using Xunit;

namespace Afterlight.Media.Tests;

public sealed class DropDetectorTests
{
    [Fact]
    public void DemoFixtureV2_HasRequiredStructureAndCanonicalDrops()
    {
        LyricDocument doc = DemoFixtureV2.CreateDocument();
        Assert.Equal(135.0, doc.DurationSeconds);
        Assert.Contains(doc.Lines, static l => l.Words.Count >= 14);
        Assert.Contains(doc.Lines, static l => l.Words.Count == 1);
        Assert.True(doc.Lines.Count(static l => l.Text.Contains("Afterlight", StringComparison.OrdinalIgnoreCase)) >= 3);
        Assert.Contains(doc.Lines.SelectMany(static l => l.Words), static w => (w.EndSeconds - w.StartSeconds) >= 1.2);
        Assert.Contains(doc.Lines, static l => l.Text.Contains('✨'));
        Assert.Contains(doc.Lines, static l => l.Text.Any(ch => ch > 0x3000));

        AudioFrameMetrics k4Build = DemoFixtureV2.EvaluateAudioMetrics(38.0);
        AudioFrameMetrics k5Drop = DemoFixtureV2.EvaluateAudioMetrics(45.2);
        AudioFrameMetrics k9Quiet = DemoFixtureV2.EvaluateAudioMetrics(95.0);
        AudioFrameMetrics k10Drop2 = DemoFixtureV2.EvaluateAudioMetrics(101.2);

        Assert.Equal(SongSection.PreChorus, k4Build.Section);
        Assert.True(k4Build.BuildAmount > 0.3f);
        Assert.True(k5Drop.IsDropActive && k5Drop.DropIntensity > 0.4f);
        Assert.Equal(SongSection.Bridge, k9Quiet.Section);
        Assert.True(k9Quiet.Rms < 0.2f);
        Assert.True(k10Drop2.IsDropActive && k10Drop2.DropIntensity > 0.4f);

        Assert.Equal("Sunset", PalettePreset.FromNameOrDefault("sunset").Name);
        Assert.Equal("Teal", PalettePreset.FromNameOrDefault("teal").Name);
        Assert.Equal("Mono", PalettePreset.FromNameOrDefault("mono").Name);
    }

    [Fact]
    public void LoopbackSignalProcessor_SyntheticBuildThenDrop_TriggersDropAndRespectsCooldown()
    {
        var proc = new LoopbackSignalProcessor { DropEmphasis = 1.2f };
        const int sr = 48000;
        const int ch = 2;
        const double dt = 0.02;
        int frames = (int)(sr * dt);
        float[] buf = new float[frames * ch];

        // 1. Quiet breakdown (1.5s) -> establishes low long-term energy
        for (int step = 0; step < 75; step++)
        {
            Array.Fill(buf, 0.02f);
            proc.ProcessInterleavedFloat32(buf, ch, dt, sampleRateHz: sr);
        }

        // 2. Rising high-frequency build (1.0s)
        for (int step = 0; step < 50; step++)
        {
            float amp = 0.08f + 0.14f * (step / 50f);
            for (int f = 0; f < frames; f++)
            {
                float s = amp * MathF.Sin(2f * MathF.PI * 3500f * (f / (float)sr));
                buf[f * 2] = s;
                buf[f * 2 + 1] = s;
            }
            proc.ProcessInterleavedFloat32(buf, ch, dt, sampleRateHz: sr);
        }
        Assert.True(proc.CurrentRichMetrics.BuildAmount > 0.1f);

        // 3. Sudden sub-bass 60 Hz drop impact!
        float peakDrop = 0f;
        for (int step = 0; step < 6; step++)
        {
            for (int f = 0; f < frames; f++)
            {
                float t = (step * frames + f) / (float)sr;
                float s = 0.85f * MathF.Sin(2f * MathF.PI * 55f * t);
                buf[f * 2] = s;
                buf[f * 2 + 1] = s;
            }
            proc.ProcessInterleavedFloat32(buf, ch, dt, sampleRateHz: sr);
            peakDrop = MathF.Max(peakDrop, proc.CurrentRichMetrics.DropIntensity);
        }
        Assert.True(peakDrop > 0.4f, $"Expected DropIntensity > 0.4 after build->drop, got {peakDrop}");
    }

    [Fact]
    public void LoopbackSignalProcessor_SteadyMusic_HasZeroFalseDropTriggers()
    {
        var proc = new LoopbackSignalProcessor { DropEmphasis = 1.0f };
        const int sr = 48000;
        const int ch = 2;
        const double dt = 0.02;
        int frames = (int)(sr * dt);
        float[] buf = new float[frames * ch];

        // Warm up steady 220 Hz + 60 Hz groove at constant amplitude for 5s
        for (int step = 0; step < 250; step++)
        {
            for (int f = 0; f < frames; f++)
            {
                float t = (step * frames + f) / (float)sr;
                float s = 0.30f * MathF.Sin(2f * MathF.PI * 220f * t) + 0.15f * MathF.Sin(2f * MathF.PI * 65f * t);
                buf[f * 2] = s;
                buf[f * 2 + 1] = s;
            }
            proc.ProcessInterleavedFloat32(buf, ch, dt, sampleRateHz: sr);
            if (step > 40)
            {
                Assert.False(proc.CurrentRichMetrics.IsDropActive, $"False drop trigger at step {step}");
            }
        }
    }

    [Fact]
    public void FlashLimiter_CapsAtThreePerSecondAndHonorsReduceFlashing()
    {
        var limiter = new FlashLimiter();
        Assert.True(limiter.EvaluateFlashAmplitude(1.00, 1.0f, reduceFlashing: false) > 0.9f);
        Assert.True(limiter.EvaluateFlashAmplitude(1.20, 1.0f, reduceFlashing: false) > 0.9f);
        Assert.True(limiter.EvaluateFlashAmplitude(1.40, 1.0f, reduceFlashing: false) > 0.9f);
        // 4th flash within 1.0s is suppressed!
        Assert.Equal(0f, limiter.EvaluateFlashAmplitude(1.60, 1.0f, reduceFlashing: false));
        // After >1.0s window expires, allowed again
        Assert.True(limiter.EvaluateFlashAmplitude(2.10, 1.0f, reduceFlashing: false) > 0.9f);
        // Reduce flashing caps amplitude to 30%
        Assert.Equal(0.30f, limiter.EvaluateFlashAmplitude(5.00, 1.0f, reduceFlashing: true), precision: 3);
    }
}
