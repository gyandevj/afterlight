namespace Afterlight.Core.Motion;

public readonly record struct SpringPreset(float Stiffness, float Damping)
{
    public static SpringPreset Snappy => new(520f, 34f);
    public static SpringPreset Smooth => new(260f, 30f);
    public static SpringPreset Bouncy => new(380f, 17f);
    public static SpringPreset Heavy => new(140f, 26f);
    public static SpringPreset Whip => new(700f, 40f);
}

public enum EasingKind
{
    ExpoOut,
    BackOut,
    QuartInOut,
    SineInOut
}

/// <summary>
/// Shared analytical springs, easings, stagger, and anticipation-overshoot-settle helpers (Bible B6).
/// </summary>
public static class MotionMath
{
    public static float Ease(float t, EasingKind kind)
    {
        t = Math.Clamp(t, 0f, 1f);
        return kind switch
        {
            EasingKind.ExpoOut => t >= 1f ? 1f : 1f - MathF.Pow(2f, -10f * t),
            EasingKind.BackOut => BackOut(t),
            EasingKind.QuartInOut => t < 0.5f ? 8f * t * t * t * t : 1f - MathF.Pow(-2f * t + 2f, 4f) * 0.5f,
            EasingKind.SineInOut => -(MathF.Cos(MathF.PI * t) - 1f) * 0.5f,
            _ => t
        };
    }

    public static float BackOut(float t, float c1 = 1.70158f)
    {
        t = Math.Clamp(t, 0f, 1f);
        float c3 = c1 + 1f;
        float u = t - 1f;
        return 1f + c3 * u * u * u + c1 * u * u;
    }

    /// <summary>
    /// Closed-form unit-step response (0 -> 1) of a mass=1 damped harmonic oscillator.
    /// </summary>
    public static float EvaluateSpring(float elapsedSeconds, SpringPreset preset)
    {
        if (elapsedSeconds <= 0f) return 0f;
        if (elapsedSeconds >= 4.0f) return 1f;

        float k = MathF.Max(1f, preset.Stiffness);
        float c = MathF.Max(0.1f, preset.Damping);
        float wn = MathF.Sqrt(k);
        float zeta = c / (2f * wn);
        float t = elapsedSeconds;

        if (zeta < 0.999f)
        {
            float wd = wn * MathF.Sqrt(1f - zeta * zeta);
            float env = MathF.Exp(-zeta * wn * t);
            return 1f - env * (MathF.Cos(wd * t) + (zeta / MathF.Sqrt(1f - zeta * zeta)) * MathF.Sin(wd * t));
        }
        if (zeta > 1.001f)
        {
            float sq = MathF.Sqrt(zeta * zeta - 1f);
            float r1 = -wn * (zeta - sq);
            float r2 = -wn * (zeta + sq);
            float c1 = r2 / (r2 - r1);
            float c2 = -r1 / (r2 - r1);
            return 1f - (c1 * MathF.Exp(r1 * t) + c2 * MathF.Exp(r2 * t));
        }

        return 1f - MathF.Exp(-wn * t) * (1f + wn * t);
    }

    public static float StaggerProgress(double timeSeconds, double baseStart, int index, double staggerSeconds, double durationSeconds, EasingKind easing = EasingKind.ExpoOut)
    {
        double t0 = baseStart + index * staggerSeconds;
        if (durationSeconds <= 1e-4) return timeSeconds >= t0 ? 1f : 0f;
        float u = (float)Math.Clamp((timeSeconds - t0) / durationSeconds, 0.0, 1.0);
        return Ease(u, easing);
    }
}
