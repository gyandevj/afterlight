using System.Numerics;
using Afterlight.Core;
using Vortice.Direct2D1;
using Vortice.Mathematics;

namespace Afterlight.Rendering.Foundations;

/// <summary>
/// Pooled struct-of-arrays particle engine (§4.4):
/// deterministic from seed + time (zero per-frame heap allocations, backward-seek safe),
/// 3-axis flutter, wind gusts, and depth-based size/alpha.
/// </summary>
public sealed class ParticleSystem : IDisposable
{
    public const int Capacity = 256;

    private readonly float[] _x0 = new float[Capacity];
    private readonly float[] _y0 = new float[Capacity];
    private readonly float[] _vx = new float[Capacity];
    private readonly float[] _vy = new float[Capacity];
    private readonly float[] _size = new float[Capacity];
    private readonly float[] _depth = new float[Capacity];
    private readonly float[] _phase = new float[Capacity];
    private readonly float[] _spin = new float[Capacity];
    private uint _seededFor = uint.MaxValue;
    private ID2D1SolidColorBrush? _brush;
    private bool _disposed;

    public void EnsureSeeded(uint seed)
    {
        if (_seededFor == seed) return;
        _seededFor = seed;
        var rng = new DeterministicRng(seed);
        for (int i = 0; i < Capacity; i++)
        {
            _x0[i] = rng.NextFloat(0f, 1f);
            _y0[i] = rng.NextFloat(0f, 1f);
            _vx[i] = rng.NextFloat(-0.025f, 0.025f);
            _vy[i] = rng.NextFloat(0.02f, 0.08f);
            _size[i] = rng.NextFloat(1.5f, 5.5f);
            _depth[i] = rng.NextFloat(0.25f, 1.0f);
            _phase[i] = rng.NextFloat(0f, 6.28318f);
            _spin[i] = rng.NextFloat(0.8f, 2.8f);
        }
    }

    public void Render(
        ID2D1DeviceContext context,
        uint seed,
        double timeSeconds,
        float widthDip,
        float heightDip,
        Color4 baseColor,
        float densityScale = 1.0f,
        float gustStrength = 0.0f)
    {
        EnsureSeeded(seed);
        _brush ??= context.CreateSolidColorBrush(baseColor);

        int count = Math.Clamp((int)(Capacity * Math.Clamp(densityScale, 0.1f, 1f)), 1, Capacity);
        float t = (float)timeSeconds;
        float wind = 0.015f * MathF.Sin(t * 0.45f) + gustStrength * 0.045f;

        Matrix3x2 prev = context.Transform;
        for (int i = 0; i < count; i++)
        {
            float d = _depth[i];
            float u = (_x0[i] + (_vx[i] + wind) * t * d) % 1f;
            float v = (_y0[i] + _vy[i] * t * d) % 1f;
            if (u < 0f) u += 1f;
            if (v < 0f) v += 1f;

            float x = u * widthDip;
            float y = v * heightDip;
            float flutter = MathF.Cos(t * _spin[i] + _phase[i]);
            float r = _size[i] * (0.5f + 0.7f * d);
            float alpha = baseColor.A * (0.18f + 0.65f * d) * (0.7f + 0.3f * MathF.Abs(flutter));

            _brush.Color = new Color4(baseColor.R, baseColor.G, baseColor.B, Math.Clamp(alpha, 0f, 1f));
            context.Transform = Matrix3x2.CreateScale(1f, 0.45f + 0.55f * MathF.Abs(flutter))
                * Matrix3x2.CreateRotation(0.35f * MathF.Sin(t * _spin[i] + _phase[i]))
                * Matrix3x2.CreateTranslation(x, y)
                * prev;
            context.FillEllipse(new Ellipse(Vector2.Zero, r, r), _brush);
        }
        context.Transform = prev;
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _brush?.Dispose();
    }
}
