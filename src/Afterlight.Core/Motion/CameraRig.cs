namespace Afterlight.Core.Motion;

public readonly record struct CameraState(
    float Zoom,
    float PanXDip,
    float PanYDip,
    float RollRadians,
    float ShakeXDip,
    float ShakeYDip,
    float BrightnessScale);

/// <summary>
/// Pure deterministic camera rig (Bible B6, B8):
/// slow dolly-in, handheld micro-sway, pre-drop inhale, drop hit-stop/punch-zoom/shake.
/// </summary>
public static class CameraRig
{
    public static CameraState Evaluate(uint songSeed, int phraseIndex, in SceneFrameState state)
    {
        if (state.ReducedMotion)
        {
            return new CameraState(1f, 0f, 0f, 0f, 0f, 0f, 1f);
        }

        double t = state.TimeSeconds;
        var rng = new DeterministicRng(SeedHelper.ComputePhraseSeed(songSeed, phraseIndex, "cam"));
        float phaseA = rng.NextFloat(0f, 6.283f);
        float phaseB = rng.NextFloat(0f, 6.283f);

        // Slow dolly + handheld micro-sway (+/- 0.15 deg roll, +/- 3 px)
        float dolly = state.Section switch
        {
            SongSection.PreChorus => 1.0f + 0.015f * state.SectionProgress,
            SongSection.Chorus => 1.02f + 0.01f * MathF.Sin((float)t * 0.6f),
            SongSection.Bridge => 1.0f,
            SongSection.Outro => MathF.Max(0.96f, 1.0f - 0.025f * state.SectionProgress),
            _ => 1.0f + 0.008f * MathF.Sin((float)t * 0.35f + phaseA)
        };

        float swayX = 2.6f * MathF.Sin((float)t * 0.9f + phaseA);
        float swayY = 2.2f * MathF.Cos((float)t * 0.7f + phaseB);
        float roll = (0.15f * MathF.PI / 180f) * MathF.Sin((float)t * 0.55f + phaseA);

        // Pre-drop inhale when BuildAmount > 0.65
        float inhaleZoom = 1.0f;
        float brightness = 1.0f;
        if (state.BuildAmount > 0.65f && !state.IsDropActive)
        {
            float k = (state.BuildAmount - 0.65f) / 0.35f;
            inhaleZoom = 1.0f - 0.03f * k;
            brightness = 1.0f - 0.15f * k;
        }

        // Drop punch-zoom + decaying shake (gated by ReduceFlashing)
        float dropPunch = state.DropIntensity > 0.01f ? (0.10f * state.DropIntensity) : 0f;
        float shakeX = 0f;
        float shakeY = 0f;
        if (!state.ReduceFlashing && state.DropIntensity > 0.05f)
        {
            float amp = state.HeightDip * 0.010f * state.DropIntensity;
            shakeX = amp * MathF.Sin((float)t * 73.0f + phaseA);
            shakeY = amp * MathF.Cos((float)t * 61.0f + phaseB);
        }

        return new CameraState(
            Zoom: dolly * inhaleZoom + dropPunch,
            PanXDip: swayX,
            PanYDip: swayY,
            RollRadians: roll,
            ShakeXDip: shakeX,
            ShakeYDip: shakeY,
            BrightnessScale: brightness);
    }
}
