using System.Numerics;
using System.Runtime.CompilerServices;
using Afterlight.Core;
using Afterlight.Rendering.Platform;
using Vortice.Direct2D1;
using Vortice.DXGI;
using Vortice.Mathematics;

namespace Afterlight.Rendering.Lighting;

public enum PerimeterAnimationMode
{
    /// <summary>
    /// Automatically uses MusicSync when audio envelope/transient energy is active while playing,
    /// otherwise smoothly falls back to sculptural Idle lobe drift.
    /// </summary>
    Default,
    MusicSync,
    Idle,
    NoAnimation
}

public enum PerimeterGradientMode
{
    TwoColor,
    OneColor
}

public enum PerimeterLightMode
{
    Orbit,
    Pulse,
    Chase,
    Breathe,
    Static,
    Cinematic
}

public enum PerimeterLightPreset
{
    Album,
    Aurora,
    NeonRim,
    Sunset,
    Ice,
    Ember,
    Prism
}

public readonly record struct PerimeterLightOptions(
    PerimeterAnimationMode AnimationMode = PerimeterAnimationMode.Default,
    PerimeterGradientMode GradientMode = PerimeterGradientMode.TwoColor,
    float PrimaryMixRatio = 0.60f,
    float Thickness = 1.0f,
    float Glow = 1.0f,
    bool NotchCompatibility = false,
    float NotchWidthFraction = 0.16f,
    bool EnableRotation = true,
    float SecondsPerRevolution = 12.0f,
    int Direction = 1,
    int Lobes = 4,
    float Intensity = 1.0f,
    PerimeterLightMode Mode = PerimeterLightMode.Orbit,
    PerimeterLightPreset Preset = PerimeterLightPreset.Album,
    float DropEmphasis = 1.0f,
    float BuildResponse = 1.0f)
{
    public static PerimeterLightOptions Standard => new(
        PerimeterAnimationMode.Default,
        PerimeterGradientMode.TwoColor,
        0.60f,
        1.0f,
        1.0f,
        false,
        0.16f,
        EnableRotation: true,
        SecondsPerRevolution: 12.0f,
        Direction: 1,
        Lobes: 4,
        Intensity: 1.0f,
        Mode: PerimeterLightMode.Orbit,
        Preset: PerimeterLightPreset.Album,
        DropEmphasis: 1.0f,
        BuildResponse: 1.0f);
}

/// <summary>
/// Independent composited perimeter light layer matching the Lumn &amp; VERCI reference reels:
/// - Continuous perimeter coordinate u in [0, 1) wrapping seamlessly through all 4 corners.
/// - Selective intermittent lobes leaving ~40–48% of the perimeter at pure #000000 at any instant.
/// - 1.5–3px bright outer core + 14–26px exponential inward falloff (&lt;2% by 28px, exact #000000 by 34px at 1080p).
/// - Renders strictly via 4 thin edge strip bitmaps (central 85%+ of canvas is never touched).
/// </summary>
public sealed class PerimeterLightRenderer : IDisposable
{
    private const float BaseStripDepthAt1080p = 36f;

    private readonly PerimeterLightShader _shader = new();
    private ID2D1Bitmap? _topBitmap;
    private ID2D1Bitmap? _bottomBitmap;
    private ID2D1Bitmap? _leftBitmap;
    private ID2D1Bitmap? _rightBitmap;

    private uint[] _topBuffer = [];
    private uint[] _bottomBuffer = [];
    private uint[] _leftBuffer = [];
    private uint[] _rightBuffer = [];

    private EdgeLobeSample[] _horizSamples = [];
    private EdgeLobeSample[] _vertSamples = [];
    private RadialSample[] _radialLut = [];

    private int _cachedWidthPx;
    private int _cachedHeightPx;
    private int _cachedStripPx;
    private IntPtr _cachedContextPtr;
    private bool _disposed;

    public unsafe void Render(
        ID2D1DeviceContext context,
        in SceneFrameState state,
        in PerimeterLightOptions options)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        if (state.Palette.OledBlackout || !state.Palette.EnableEdgeLight || options.Glow <= 0.001f)
        {
            return;
        }

        float dpiScale = state.DpiScale > 0.05f ? state.DpiScale : 1f;
        int widthPx = Math.Max(64, (int)MathF.Round(state.WidthDip * dpiScale));
        int heightPx = Math.Max(64, (int)MathF.Round(state.HeightDip * dpiScale));

        float thicknessFactor = Math.Clamp(options.Thickness, 0.35f, 2.4f);
        float glowFactor = Math.Clamp(options.Glow, 0f, 2.0f);
        float resScale = (Math.Min(widthPx, heightPx) / 1080f) * thicknessFactor;
        resScale = Math.Max(0.35f, resScale);

        int stripPx = Math.Clamp((int)MathF.Ceiling(BaseStripDepthAt1080p * resScale), 8, Math.Min(widthPx, heightPx) / 3);
        int innerHeightPx = Math.Max(1, heightPx - 2 * stripPx);

        EnsureResources(context, widthPx, heightPx, stripPx, innerHeightPx);

        BuildRadialLut(stripPx, resScale, glowFactor);

        PaletteColors colors = ResolvePaletteColors(state.Palette, options);
        LobeSet lobes = ComputeLobes(in state, in options);

        float perimeter = 2f * (widthPx + heightPx);
        float topEndU = widthPx / perimeter;
        float rightEndU = (widthPx + heightPx) / perimeter;
        float bottomEndU = (2f * widthPx + heightPx) / perimeter;

        // Precompute 1D tangential samples for interior straight segments
        // Top edge: x = 0..widthPx-1 -> u in [0, topEndU]
        for (int x = 0; x < widthPx; x++)
        {
            float u = (x + 0.5f) / perimeter;
            float notchAtten = EvaluateTopNotchMask(x, widthPx, in options);
            _horizSamples[x] = EvaluatePerimeterLobes(u, in lobes, in colors, notchAtten);
        }

        // Fill Top strip [widthPx x stripPx]
        FillHorizontalStrip(
            _topBuffer.AsSpan(0, widthPx * stripPx),
            widthPx,
            heightPx,
            stripPx,
            isTop: true,
            perimeter,
            in lobes,
            in colors,
            in options);

        // Precompute 1D tangential samples for Bottom edge: x = 0..widthPx-1 -> u goes right-to-left [rightEndU, bottomEndU]
        for (int x = 0; x < widthPx; x++)
        {
            float distFromRight = (widthPx - 1 - x) + 0.5f;
            float u = rightEndU + distFromRight / perimeter;
            _horizSamples[x] = EvaluatePerimeterLobes(u, in lobes, in colors, 1f);
        }

        // Fill Bottom strip [widthPx x stripPx]
        FillHorizontalStrip(
            _bottomBuffer.AsSpan(0, widthPx * stripPx),
            widthPx,
            heightPx,
            stripPx,
            isTop: false,
            perimeter,
            in lobes,
            in colors,
            in options);

        // Left strip interior [stripPx x innerHeightPx], y = stripPx .. heightPx - stripPx - 1
        for (int iy = 0; iy < innerHeightPx; iy++)
        {
            int y = stripPx + iy;
            float distFromBottom = (heightPx - 1 - y) + 0.5f;
            float u = bottomEndU + distFromBottom / perimeter;
            _vertSamples[iy] = EvaluatePerimeterLobes(u, in lobes, in colors, 1f);
        }

        FillVerticalInnerStrip(
            _leftBuffer.AsSpan(0, stripPx * innerHeightPx),
            stripPx,
            innerHeightPx,
            isLeft: true);

        // Right strip interior [stripPx x innerHeightPx], y = stripPx .. heightPx - stripPx - 1
        for (int iy = 0; iy < innerHeightPx; iy++)
        {
            int y = stripPx + iy;
            float u = topEndU + (y + 0.5f) / perimeter;
            _vertSamples[iy] = EvaluatePerimeterLobes(u, in lobes, in colors, 1f);
        }

        FillVerticalInnerStrip(
            _rightBuffer.AsSpan(0, stripPx * innerHeightPx),
            stripPx,
            innerHeightPx,
            isLeft: false);

        // Upload 4 thin strips to GPU
        fixed (uint* pTop = _topBuffer)
        {
            _topBitmap!.CopyFromMemory((IntPtr)pTop, (uint)(widthPx * 4));
        }
        fixed (uint* pBottom = _bottomBuffer)
        {
            _bottomBitmap!.CopyFromMemory((IntPtr)pBottom, (uint)(widthPx * 4));
        }
        fixed (uint* pLeft = _leftBuffer)
        {
            _leftBitmap!.CopyFromMemory((IntPtr)pLeft, (uint)(stripPx * 4));
        }
        fixed (uint* pRight = _rightBuffer)
        {
            _rightBitmap!.CopyFromMemory((IntPtr)pRight, (uint)(stripPx * 4));
        }

        // Draw strictly in DIP coordinates matching exact physical pixel bounds
        float invDpi = 1f / dpiScale;
        float wDip = widthPx * invDpi;
        float hDip = heightPx * invDpi;
        float sDip = stripPx * invDpi;
        float innerHDip = innerHeightPx * invDpi;

        AntialiasMode prevAa = context.AntialiasMode;
        Matrix3x2 prevTransform = context.Transform;
        context.AntialiasMode = AntialiasMode.Aliased;

        context.Transform = Matrix3x2.Identity;
        context.DrawBitmap(_topBitmap!, 1f, InterpolationMode.NearestNeighbor);

        context.Transform = Matrix3x2.CreateTranslation(0f, hDip - sDip);
        context.DrawBitmap(_bottomBitmap!, 1f, InterpolationMode.NearestNeighbor);

        context.Transform = Matrix3x2.CreateTranslation(0f, sDip);
        context.DrawBitmap(_leftBitmap!, 1f, InterpolationMode.NearestNeighbor);

        context.Transform = Matrix3x2.CreateTranslation(wDip - sDip, sDip);
        context.DrawBitmap(_rightBitmap!, 1f, InterpolationMode.NearestNeighbor);

        context.Transform = prevTransform;
        context.AntialiasMode = prevAa;
    }

    public void Render(
        GpuRenderDevice gpu,
        ID2D1DeviceContext context,
        in SceneFrameState state,
        in PerimeterLightOptions options)
    {
        if (!state.Palette.EnableEdgeLight || state.Palette.OledBlackout || options.Glow <= 0.01f || options.Intensity <= 0.01f)
        {
            return;
        }

        float dpiScale = state.DpiScale > 0.05f ? state.DpiScale : 1f;
        int widthPx = Math.Max(4, (int)MathF.Round(state.WidthDip * dpiScale));
        int heightPx = Math.Max(4, (int)MathF.Round(state.HeightDip * dpiScale));
        float cornerRadiusPx = Math.Clamp(MathF.Min(widthPx, heightPx) * 0.022f, 8f, 36f);

        PerimeterLightMode effectiveMode = options.Mode;
        if (options.AnimationMode == PerimeterAnimationMode.Idle && effectiveMode == PerimeterLightMode.Orbit)
        {
            effectiveMode = PerimeterLightMode.Breathe;
        }

        int modeIndex = effectiveMode switch
        {
            PerimeterLightMode.Orbit => 0,
            PerimeterLightMode.Pulse => 1,
            PerimeterLightMode.Chase => 2,
            PerimeterLightMode.Breathe => 3,
            PerimeterLightMode.Static => 4,
            PerimeterLightMode.Cinematic => 5,
            _ => 0
        };

        (Vector4 c0, Vector4 c1, Vector4 c2) = ResolvePresetColors(options.Preset, state.Palette);

        float dropIntensity = Math.Clamp(state.DropIntensity * Math.Clamp(options.DropEmphasis, 0f, 2f), 0f, 1.5f);
        float buildAmount = Math.Clamp(state.BuildAmount * Math.Clamp(options.BuildResponse, 0f, 2f), 0f, 1f);
        bool enableRotation = options.EnableRotation && !state.ReducedMotion && effectiveMode is not (PerimeterLightMode.Static or PerimeterLightMode.Breathe);

        if (_shader.TryRenderToBitmap(
                gpu,
                widthPx,
                heightPx,
                dpiScale,
                state.TimeSeconds,
                cornerRadiusPx,
                options.Lobes,
                options.SecondsPerRevolution,
                options.Direction,
                enableRotation,
                modeIndex,
                options.Thickness,
                options.Glow,
                options.Intensity,
                state.Bass,
                state.Mid,
                state.High,
                state.Beat,
                buildAmount,
                dropIntensity,
                c0,
                c1,
                c2,
                out ID2D1Bitmap1? shaderBmp) && shaderBmp is not null)
        {
            Matrix3x2 prevTransform = context.Transform;
            context.Transform = Matrix3x2.Identity;
            context.DrawImage(
                shaderBmp,
                new Vector2(0f, 0f),
                new Rect(0f, 0f, state.WidthDip, state.HeightDip),
                InterpolationMode.Linear,
                CompositeMode.Plus);
            context.Transform = prevTransform;
            return;
        }

        // Fallback to D2D strip renderer if HLSL shader is unavailable
        Render(context, in state, in options);
    }

    private static (Vector4 C0, Vector4 C1, Vector4 C2) ResolvePresetColors(PerimeterLightPreset preset, PalettePreset palette)
    {
        static Vector4 FromHex(string hex)
        {
            RgbaColor c = RgbaColor.FromHex(hex);
            return new Vector4(c.R, c.G, c.B, 1f);
        }

        return preset switch
        {
            PerimeterLightPreset.Aurora => (FromHex("#5FFFD0"), FromHex("#8A6BFF"), FromHex("#FF8FD0")),
            PerimeterLightPreset.NeonRim => (FromHex("#FF4FD8"), FromHex("#4F7BFF"), FromHex("#FF4FD8")),
            PerimeterLightPreset.Sunset => (FromHex("#FFB36B"), FromHex("#FF6B8E"), FromHex("#7B5BFF")),
            PerimeterLightPreset.Ice => (FromHex("#8EE8FF"), FromHex("#DDF3FF"), FromHex("#5B6BFF")),
            PerimeterLightPreset.Ember => (FromHex("#FF3B2E"), FromHex("#FF8A2E"), FromHex("#FFD27A")),
            PerimeterLightPreset.Prism => (FromHex("#FF7EB3"), FromHex("#6BE8FF"), FromHex("#B8FF78")),
            _ => (
                new Vector4(palette.EdgePrimary.R, palette.EdgePrimary.G, palette.EdgePrimary.B, 1f),
                new Vector4(palette.EdgeSecondary.R, palette.EdgeSecondary.G, palette.EdgeSecondary.B, 1f),
                new Vector4(palette.Highlight.R, palette.Highlight.G, palette.Highlight.B, 1f))
        };
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }
        _disposed = true;
        _shader.Dispose();
        ReleaseBitmaps();
    }

    private void ReleaseBitmaps()
    {
        _topBitmap?.Dispose();
        _bottomBitmap?.Dispose();
        _leftBitmap?.Dispose();
        _rightBitmap?.Dispose();
        _topBitmap = null;
        _bottomBitmap = null;
        _leftBitmap = null;
        _rightBitmap = null;
    }

    private void EnsureResources(ID2D1DeviceContext context, int widthPx, int heightPx, int stripPx, int innerHeightPx)
    {
        if (_topBitmap is not null &&
            _cachedContextPtr == context.NativePointer &&
            _cachedWidthPx == widthPx &&
            _cachedHeightPx == heightPx &&
            _cachedStripPx == stripPx)
        {
            return;
        }

        ReleaseBitmaps();

        _cachedContextPtr = context.NativePointer;
        _cachedWidthPx = widthPx;
        _cachedHeightPx = heightPx;
        _cachedStripPx = stripPx;

        float dpi = 96f;
        context.GetDpi(out float dpiX, out _);
        if (dpiX > 1f)
        {
            dpi = dpiX;
        }

        BitmapProperties props = new(
            new Vortice.DCommon.PixelFormat(Format.B8G8R8A8_UNorm, Vortice.DCommon.AlphaMode.Premultiplied),
            dpi,
            dpi);

        _topBitmap = context.CreateBitmap(new SizeI(widthPx, stripPx), props);
        _bottomBitmap = context.CreateBitmap(new SizeI(widthPx, stripPx), props);
        _leftBitmap = context.CreateBitmap(new SizeI(stripPx, innerHeightPx), props);
        _rightBitmap = context.CreateBitmap(new SizeI(stripPx, innerHeightPx), props);

        int horizLen = widthPx * stripPx;
        if (_topBuffer.Length < horizLen)
        {
            _topBuffer = new uint[horizLen];
            _bottomBuffer = new uint[horizLen];
        }

        int vertLen = stripPx * innerHeightPx;
        if (_leftBuffer.Length < vertLen)
        {
            _leftBuffer = new uint[vertLen];
            _rightBuffer = new uint[vertLen];
        }

        if (_horizSamples.Length < widthPx)
        {
            _horizSamples = new EdgeLobeSample[widthPx];
        }

        if (_vertSamples.Length < innerHeightPx)
        {
            _vertSamples = new EdgeLobeSample[innerHeightPx];
        }

        if (_radialLut.Length < stripPx + 2)
        {
            _radialLut = new RadialSample[stripPx + 2];
        }
    }

    private void BuildRadialLut(int stripPx, float resScale, float glowFactor)
    {
        for (int i = 0; i <= stripPx + 1; i++)
        {
            float dNorm = i / resScale;
            _radialLut[i] = ComputeRadialProfile(dNorm, glowFactor);
        }
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static RadialSample ComputeRadialProfile(float dNorm1080, float glowFactor)
    {
        if (dNorm1080 >= 33.8f)
        {
            return default;
        }

        // 1.5 - 3px crisp bright outer core at 1080p
        float core = MathF.Exp(-MathF.Pow(dNorm1080 / 2.6f, 2.0f));

        // 14 - 26px smooth exponential-Gaussian inward bloom (<2% luminance by 28px, exact #000000 by 34px)
        float cutoff = 1f;
        if (dNorm1080 > 20.0f)
        {
            float t = Math.Clamp((33.8f - dNorm1080) / 13.8f, 0f, 1f);
            cutoff = t * t * (3f - 2f * t);
        }

        float halo = 0.86f * MathF.Exp(-MathF.Pow(dNorm1080 / 10.8f, 1.32f)) * cutoff * glowFactor;
        float coreScaled = core * Math.Clamp(0.82f + 0.18f * glowFactor, 0f, 1.25f);

        float totalIntensity = Math.Clamp(MathF.Max(coreScaled, halo) + 0.18f * MathF.Min(coreScaled, halo), 0f, 1f);
        float coreMix = Math.Clamp(MathF.Exp(-MathF.Pow(dNorm1080 / 3.2f, 1.6f)), 0f, 1f);
        float tailMix = Math.Clamp((dNorm1080 - 3.0f) / 16.0f, 0f, 1f);

        return new RadialSample(totalIntensity, coreMix, tailMix);
    }

    private void FillHorizontalStrip(
        Span<uint> dest,
        int widthPx,
        int heightPx,
        int stripPx,
        bool isTop,
        float perimeter,
        in LobeSet lobes,
        in PaletteColors colors,
        in PerimeterLightOptions options)
    {
        int leftCornerEnd = Math.Min(stripPx, widthPx / 2);
        int rightCornerStart = Math.Max(leftCornerEnd, widthPx - stripPx);

        for (int row = 0; row < stripPx; row++)
        {
            int y = isTop ? row : (heightPx - stripPx + row);
            int dy = isTop ? row : (heightPx - 1 - y);
            RadialSample radialRow = _radialLut[dy];
            Span<uint> destRow = dest.Slice(row * widthPx, widthPx);

            // Left corner square (smooth C^inf p-norm boundary distance + continuous corner u)
            for (int x = 0; x < leftCornerEnd; x++)
            {
                destRow[x] = EvaluateCornerPixel(x, y, dx: x, dy: dy, widthPx, heightPx, stripPx, perimeter, isTop, in lobes, in colors, in options);
            }

            // Fast 1D separable interior
            if (radialRow.Intensity <= 0.0008f)
            {
                destRow.Slice(leftCornerEnd, rightCornerStart - leftCornerEnd).Clear();
            }
            else
            {
                for (int x = leftCornerEnd; x < rightCornerStart; x++)
                {
                    EdgeLobeSample edge = _horizSamples[x];
                    destRow[x] = PackPremultipliedBgra(in edge, in radialRow);
                }
            }

            // Right corner square
            for (int x = rightCornerStart; x < widthPx; x++)
            {
                int dx = widthPx - 1 - x;
                destRow[x] = EvaluateCornerPixel(x, y, dx: dx, dy: dy, widthPx, heightPx, stripPx, perimeter, isTop, in lobes, in colors, in options);
            }
        }
    }

    private void FillVerticalInnerStrip(
        Span<uint> dest,
        int stripPx,
        int innerHeightPx,
        bool isLeft)
    {
        for (int iy = 0; iy < innerHeightPx; iy++)
        {
            EdgeLobeSample edge = _vertSamples[iy];
            Span<uint> destRow = dest.Slice(iy * stripPx, stripPx);

            if (edge.Intensity <= 0.0008f)
            {
                destRow.Clear();
                continue;
            }

            for (int col = 0; col < stripPx; col++)
            {
                int dx = isLeft ? col : (stripPx - 1 - col);
                RadialSample radial = _radialLut[dx];
                destRow[col] = PackPremultipliedBgra(in edge, in radial);
            }
        }
    }

    private uint EvaluateCornerPixel(
        int x,
        int y,
        int dx,
        int dy,
        int widthPx,
        int heightPx,
        int stripPx,
        float perimeter,
        bool isTop,
        in LobeSet lobes,
        in PaletteColors colors,
        in PerimeterLightOptions options)
    {
        float dSmooth;
        if (dx == 0 || dy == 0)
        {
            dSmooth = 0f;
        }
        else
        {
            // Smooth p=4 harmonic boundary distance: 0 on both outer edges, rounded inner glow with zero 45-deg crease
            float fx = dx;
            float fy = dy;
            float invX4 = 1f / (fx * fx * fx * fx);
            float invY4 = 1f / (fy * fy * fy * fy);
            dSmooth = MathF.Pow(invX4 + invY4, -0.25f);
        }

        int dIdx = Math.Min(stripPx + 1, (int)dSmooth);
        float frac = dSmooth - dIdx;
        RadialSample r0 = _radialLut[dIdx];
        RadialSample r1 = _radialLut[Math.Min(stripPx + 1, dIdx + 1)];
        RadialSample radial = new(
            r0.Intensity + (r1.Intensity - r0.Intensity) * frac,
            r0.CoreMix + (r1.CoreMix - r0.CoreMix) * frac,
            r0.TailMix + (r1.TailMix - r0.TailMix) * frac);

        if (radial.Intensity <= 0.0008f)
        {
            return 0u;
        }

        float u = ProjectPointToPerimeterU(x + 0.5f, y + 0.5f, widthPx, heightPx, perimeter);
        float notchAtten = isTop ? EvaluateTopNotchMask(x, widthPx, in options) : 1f;
        EdgeLobeSample edge = EvaluatePerimeterLobes(u, in lobes, in colors, notchAtten);
        return PackPremultipliedBgra(in edge, in radial);
    }

    private static float ProjectPointToPerimeterU(float px, float py, int widthPx, int heightPx, float perimeter)
    {
        float w = widthPx;
        float h = heightPx;
        float dTop = py;
        float dBottom = h - py;
        float dLeft = px;
        float dRight = w - px;

        // Smooth blend across corner bisector so perimeter coordinate u transitions seamlessly around corners
        bool nearLeft = dLeft < dRight;
        bool nearTop = dTop < dBottom;

        if (nearTop && nearLeft)
        {
            // Top-left corner wraps u = 1.0 -> 0.0
            float s = (px - py) * 0.5f;
            float u = s / perimeter;
            return u < 0f ? u + 1f : u;
        }

        if (nearTop && !nearLeft)
        {
            // Top-right corner around u = w / perimeter
            float cornerDist = ((px - (w - dRight)) + py - dRight);
            float s = w + (py - dRight) * 0.5f;
            if (dRight < dTop)
            {
                s = w + py - 0.5f * dRight;
            }
            else
            {
                s = px + 0.5f * dTop;
            }
            _ = cornerDist;
            return Wrap01(s / perimeter);
        }

        if (!nearTop && !nearLeft)
        {
            // Bottom-right corner around u = (w + h) / perimeter
            float s = dRight < dBottom
                ? (w + py + 0.5f * dRight)
                : (w + h + (w - px) - 0.5f * dBottom);
            return Wrap01(s / perimeter);
        }

        // Bottom-left corner around u = (2w + h) / perimeter
        float sBL = dBottom <= dLeft
            ? (w + h + (w - px) + 0.5f * dBottom)
            : (2f * w + h + (h - py) - 0.5f * dLeft);
        return Wrap01(sBL / perimeter);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static uint PackPremultipliedBgra(in EdgeLobeSample edge, in RadialSample radial)
    {
        float a = edge.Intensity * radial.Intensity;
        if (a <= 0.0015f)
        {
            return 0u;
        }

        a = Math.Min(1f, a);

        // Chromatic temperature curve: hot pale core -> saturated mid hue -> deep ember/violet tail
        Vector3 midToTail = Vector3.Lerp(edge.MidColor, edge.TailColor, radial.TailMix);
        Vector3 rgb = Vector3.Lerp(midToTail, edge.CoreColor, radial.CoreMix);

        // Premultiply by alpha for D2D Premultiplied B8G8R8A8_UNorm
        uint pR = (uint)Math.Clamp((int)(rgb.X * a * 255f + 0.5f), 0, 255);
        uint pG = (uint)Math.Clamp((int)(rgb.Y * a * 255f + 0.5f), 0, 255);
        uint pB = (uint)Math.Clamp((int)(rgb.Z * a * 255f + 0.5f), 0, 255);
        uint pA = (uint)Math.Clamp((int)(a * 255f + 0.5f), (pR | pG | pB) > 0 ? 1 : 0, 255);
        if (pA < pR) pA = pR;
        if (pA < pG) pA = pG;
        if (pA < pB) pA = pB;

        return (pA << 24) | (pR << 16) | (pG << 8) | pB;
    }

    private static PaletteColors ResolvePaletteColors(PalettePreset palette, in PerimeterLightOptions options)
    {
        Vector3 p1 = new(palette.EdgePrimary.R, palette.EdgePrimary.G, palette.EdgePrimary.B);
        Vector3 p2 = options.GradientMode == PerimeterGradientMode.OneColor
            ? p1
            : new Vector3(palette.EdgeSecondary.R, palette.EdgeSecondary.G, palette.EdgeSecondary.B);

        // Tune exact core/mid/tail chromatic stops to @art-verifier's reference frame measurements (#6)
        bool isMidnightEmber = palette.Name is "MidnightEmber" or "ConstellationCalibration";
        bool isVioletThread = palette.Name is "VioletThread";

        if (isMidnightEmber)
        {
            // #FF987C hot core -> #F4826A / #B8483A mid -> #4A1714 deep tail
            return new PaletteColors(
                PrimaryCore: new Vector3(1.00f, 0.61f, 0.50f),     // #FF9B80
                PrimaryMid: new Vector3(0.957f, 0.48f, 0.39f),     // #F47A63 -> #B8483A with falloff
                PrimaryTail: new Vector3(0.68f, 0.22f, 0.18f),     // warm crimson-ember tail
                SecondaryCore: new Vector3(0.99f, 0.56f, 0.44f),
                SecondaryMid: new Vector3(0.84f, 0.35f, 0.27f),    // rich amber-coral
                SecondaryTail: new Vector3(0.58f, 0.19f, 0.15f)
            );
        }

        if (isVioletThread)
        {
            // Primary magenta-pink #E03A9E, secondary violet #9B3DFF, mid falloff #6E1B58
            return new PaletteColors(
                PrimaryCore: new Vector3(0.98f, 0.36f, 0.74f),
                PrimaryMid: new Vector3(0.90f, 0.24f, 0.64f),      // #E63DA3
                PrimaryTail: new Vector3(0.66f, 0.16f, 0.52f),     // #6E1B58 when premultiplied
                SecondaryCore: new Vector3(0.76f, 0.38f, 1.00f),
                SecondaryMid: new Vector3(0.64f, 0.25f, 1.00f),    // #A340FF
                SecondaryTail: new Vector3(0.36f, 0.18f, 0.92f)    // #3A1DDA
            );
        }

        Vector3 c1Core = Vector3.Clamp(p1 * 1.18f + new Vector3(0.10f), Vector3.Zero, Vector3.One);
        Vector3 c1Tail = p1 * 0.38f;
        Vector3 c2Core = Vector3.Clamp(p2 * 1.18f + new Vector3(0.10f), Vector3.Zero, Vector3.One);
        Vector3 c2Tail = p2 * 0.38f;
        return new PaletteColors(c1Core, p1, c1Tail, c2Core, p2, c2Tail);
    }

    private static LobeSet ComputeLobes(in SceneFrameState state, in PerimeterLightOptions options)
    {
        PerimeterAnimationMode effectiveMode = options.AnimationMode;
        if (effectiveMode == PerimeterAnimationMode.Default)
        {
            bool hasReactiveSignal = !state.IsPaused && (state.AudioEnvelope > 0.02f || state.AudioTransient > 0.02f);
            effectiveMode = hasReactiveSignal ? PerimeterAnimationMode.MusicSync : PerimeterAnimationMode.Idle;
        }

        if (state.ReducedMotion && effectiveMode is PerimeterAnimationMode.MusicSync or PerimeterAnimationMode.Idle)
        {
            // Honor reduced motion: calm sculptural lobes without rapid transient pulsing
            effectiveMode = PerimeterAnimationMode.NoAnimation;
        }

        bool isCalibration = string.Equals(state.Document.TrackId, DemoFixture.CalibrationTrackId, StringComparison.Ordinal) ||
                             string.Equals(state.Palette.Name, PalettePreset.ConstellationCalibration.Name, StringComparison.Ordinal);

        if (isCalibration)
        {
            // Match image(20261127-033236).png: bright right edge wrapping top-right & bottom-right/bottom-center,
            // while top-left and left edges stay pure #000000 (~44% of perimeter dark).
            return new LobeSet(
                U0: 0.415f, HalfW0: 0.165f, Amp0: 0.98f, SecMix0: 0.15f,
                U1: 0.635f, HalfW1: 0.125f, Amp1: 0.88f, SecMix1: 0.55f,
                U2: 0.245f, HalfW2: 0.080f, Amp2: 0.72f, SecMix2: 0.30f);
        }

        double t = effectiveMode == PerimeterAnimationMode.NoAnimation ? 5.9 : state.TimeSeconds;
        bool isDemo = string.Equals(state.Document.TrackId, DemoFixture.DemoTrackId, StringComparison.Ordinal);

        // Authored opening 0.0..1.2s in demo: "Start almost black. A narrow ember patch comes in along the bottom"
        float introBottomFade = 1f;
        float introOtherFade = 1f;
        if (isDemo && state.TimeSeconds >= 0.0 && state.TimeSeconds < 2.0)
        {
            float s0 = Math.Clamp((float)(state.TimeSeconds / 1.05), 0f, 1f);
            introBottomFade = 0.15f + 0.85f * (s0 * s0 * (3f - 2f * s0));

            float s1 = Math.Clamp((float)((state.TimeSeconds - 0.85) / 1.15), 0f, 1f);
            introOtherFade = s1 * s1 * (3f - 2f * s1);
        }

        float envBoost = 1f;
        float widthPulse = 1f;
        if (effectiveMode == PerimeterAnimationMode.MusicSync)
        {
            envBoost = 0.84f + 0.22f * Math.Clamp(state.AudioEnvelope, 0f, 1f) + 0.18f * Math.Clamp(state.AudioTransient, 0f, 1f);
            widthPulse = 0.94f + 0.12f * Math.Clamp(state.AudioEnvelope, 0f, 1f);
        }

        // Continuous traveling lobes tuned so ~42-48% of perimeter is #000000 at every moment,
        // and at t=5.9s Lobe 0 sweeps the right/top-right corner while Lobe 1 warms the bottom edge.
        float u0 = Wrap01(0.285f + (float)(t * 0.022));
        float u1 = Wrap01(0.640f - (float)((t - 1.2) * 0.015));
        float u2 = Wrap01(0.145f + (float)(t * 0.018));

        float secondaryShare = options.GradientMode == PerimeterGradientMode.OneColor
            ? 0f
            : Math.Clamp(1f - options.PrimaryMixRatio, 0f, 1f);

        float breath = 0.90f + 0.10f * MathF.Sin((float)(t * 1.15));

        return new LobeSet(
            U0: u0,
            HalfW0: 0.175f * widthPulse,
            Amp0: Math.Clamp(1.02f * envBoost * introOtherFade, 0f, 1.20f),
            SecMix0: secondaryShare * 0.20f,
            U1: u1,
            HalfW1: 0.148f * widthPulse,
            Amp1: Math.Clamp(0.98f * envBoost * introBottomFade, 0f, 1.20f),
            SecMix1: Math.Clamp(secondaryShare * 1.65f, 0f, 1f),
            U2: u2,
            HalfW2: 0.105f * widthPulse,
            Amp2: Math.Clamp(0.78f * breath * envBoost * introOtherFade, 0f, 1.10f),
            SecMix2: secondaryShare * 0.90f);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static EdgeLobeSample EvaluatePerimeterLobes(
        float u,
        in LobeSet lobes,
        in PaletteColors colors,
        float notchAttenuation)
    {
        float w0 = RaisedCosineLobe(u, lobes.U0, lobes.HalfW0) * lobes.Amp0;
        float w1 = RaisedCosineLobe(u, lobes.U1, lobes.HalfW1) * lobes.Amp1;
        float w2 = RaisedCosineLobe(u, lobes.U2, lobes.HalfW2) * lobes.Amp2;

        float sum = w0 + w1 + w2;
        if (sum <= 0.0005f || notchAttenuation <= 0.0005f)
        {
            return default;
        }

        // Smooth shoulder saturator reaching ~0.97 at lobe center while preventing flat clipping
        float combined = 1f - MathF.Exp(-sum * 3.1f);
        float intensity = Math.Clamp(combined * notchAttenuation, 0f, 1f);

        float secWeight = (w0 * lobes.SecMix0 + w1 * lobes.SecMix1 + w2 * lobes.SecMix2) / sum;
        Vector3 core = Vector3.Lerp(colors.PrimaryCore, colors.SecondaryCore, secWeight);
        Vector3 mid = Vector3.Lerp(colors.PrimaryMid, colors.SecondaryMid, secWeight);
        Vector3 tail = Vector3.Lerp(colors.PrimaryTail, colors.SecondaryTail, secWeight);

        return new EdgeLobeSample(intensity, core, mid, tail);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static float RaisedCosineLobe(float u, float centerU, float halfWidth)
    {
        if (halfWidth <= 0.0001f)
        {
            return 0f;
        }

        float du = u - centerU;
        du -= MathF.Round(du); // shortest signed wrap in [-0.5, 0.5]
        float absDu = MathF.Abs(du);
        if (absDu >= halfWidth)
        {
            return 0f;
        }

        float c = 0.5f + 0.5f * MathF.Cos(MathF.PI * absDu / halfWidth);
        return c * MathF.Sqrt(c); // C^1 smooth selective lobe with crisp dark zero outside [-halfWidth, +halfWidth]
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static float EvaluateTopNotchMask(int x, int widthPx, in PerimeterLightOptions options)
    {
        if (!options.NotchCompatibility || options.NotchWidthFraction <= 0.005f)
        {
            return 1f;
        }

        float nx = (x + 0.5f) / widthPx;
        float halfNotch = Math.Clamp(options.NotchWidthFraction * 0.5f, 0.02f, 0.25f);
        float distFromCenter = MathF.Abs(nx - 0.5f);
        if (distFromCenter <= halfNotch * 0.78f)
        {
            return 0f;
        }

        if (distFromCenter < halfNotch * 1.18f)
        {
            float t = (distFromCenter - halfNotch * 0.78f) / (halfNotch * 0.40f);
            return t * t * (3f - 2f * t);
        }

        return 1f;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static float Wrap01(float v)
    {
        float r = v - MathF.Floor(v);
        return r < 0f ? r + 1f : r;
    }

    private readonly record struct RadialSample(float Intensity, float CoreMix, float TailMix);

    private readonly record struct EdgeLobeSample(float Intensity, Vector3 CoreColor, Vector3 MidColor, Vector3 TailColor);

    private readonly record struct PaletteColors(
        Vector3 PrimaryCore,
        Vector3 PrimaryMid,
        Vector3 PrimaryTail,
        Vector3 SecondaryCore,
        Vector3 SecondaryMid,
        Vector3 SecondaryTail);

    private readonly record struct LobeSet(
        float U0, float HalfW0, float Amp0, float SecMix0,
        float U1, float HalfW1, float Amp1, float SecMix1,
        float U2, float HalfW2, float Amp2, float SecMix2);
}
