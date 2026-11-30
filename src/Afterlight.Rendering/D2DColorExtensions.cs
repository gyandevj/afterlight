using Afterlight.Core;
using Vortice.Mathematics;

namespace Afterlight.Rendering;

public static class D2DColorExtensions
{
    public static Color4 ToColor4(this RgbaColor color) =>
        new(color.R, color.G, color.B, color.A);

    public static Color4 ToColor4(this RgbaColor color, float alphaMultiplier) =>
        new(color.R, color.G, color.B, Math.Clamp(color.A * alphaMultiplier, 0f, 1f));
}
