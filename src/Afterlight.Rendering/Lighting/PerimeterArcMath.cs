namespace Afterlight.Rendering.Lighting;

/// <summary>
/// Pure-math piecewise arc-length parameterization for rounded-rectangle screen perimeters (Bible B7).
/// Clockwise starting from top-left tangent point (x = -halfW + r, y = -halfH).
/// </summary>
public static class PerimeterArcMath
{
    public static float ComputePerimeterLength(float width, float height, float cornerRadius)
    {
        float r = Math.Clamp(cornerRadius, 0f, MathF.Min(width, height) * 0.5f);
        float straightW = MathF.Max(0f, width - 2f * r);
        float straightH = MathF.Max(0f, height - 2f * r);
        return 2f * (straightW + straightH) + (2f * MathF.PI * r);
    }

    /// <summary>
    /// Maps a point (px, py) centered at (0, 0) onto the nearest perimeter arc-length s in [0, P).
    /// Handles straight edges and all four rounded corners smoothly.
    /// </summary>
    public static float MapPointToArcLength(float px, float py, float halfW, float halfH, float cornerRadius)
    {
        float r = Math.Clamp(cornerRadius, 0.001f, MathF.Min(halfW, halfH));
        float ix = MathF.Max(0f, halfW - r);
        float iy = MathF.Max(0f, halfH - r);

        float topLen = 2f * ix;
        float rightLen = 2f * iy;
        float bottomLen = 2f * ix;
        float leftLen = 2f * iy;
        float qArc = 0.5f * MathF.PI * r;
        float totalP = topLen + rightLen + bottomLen + leftLen + 4f * qArc;

        // Clamp onto inner rectangle I = [-ix, ix] x [-iy, iy]
        float cx = Math.Clamp(px, -ix, ix);
        float cy = Math.Clamp(py, -iy, iy);
        float dx = px - cx;
        float dy = py - cy;

        // Corner arc when both axes exceed inner rectangle (or exact corner boundary)
        if (MathF.Abs(dx) > 1e-4f && MathF.Abs(dy) > 1e-4f)
        {
            float theta = MathF.Atan2(dy, dx); // [-pi, pi], y+ is down
            if (px >= ix && py <= -iy)
            {
                // Top-right corner: [-pi/2 .. 0]
                float a = Math.Clamp(theta - (-0.5f * MathF.PI), 0f, 0.5f * MathF.PI);
                return WrapArc(topLen + r * a, totalP);
            }
            if (px >= ix && py >= iy)
            {
                // Bottom-right corner: [0 .. pi/2]
                float a = Math.Clamp(theta, 0f, 0.5f * MathF.PI);
                return WrapArc(topLen + qArc + rightLen + r * a, totalP);
            }
            if (px <= -ix && py >= iy)
            {
                // Bottom-left corner: [pi/2 .. pi]
                float a = Math.Clamp(theta - (0.5f * MathF.PI), 0f, 0.5f * MathF.PI);
                return WrapArc(topLen + qArc + rightLen + qArc + bottomLen + r * a, totalP);
            }
            // Top-left corner: [-pi .. -pi/2]
            float tl = theta < 0f ? theta + MathF.PI : 0f;
            float aTl = Math.Clamp(tl, 0f, 0.5f * MathF.PI);
            return WrapArc(topLen + qArc + rightLen + qArc + bottomLen + qArc + leftLen + r * aTl, totalP);
        }

        // Straight edges (or interior closest edge)
        float distTop = MathF.Abs(py + halfH);
        float distBottom = MathF.Abs(py - halfH);
        float distLeft = MathF.Abs(px + halfW);
        float distRight = MathF.Abs(px - halfW);

        float minD = MathF.Min(MathF.Min(distTop, distBottom), MathF.Min(distLeft, distRight));
        if (MathF.Abs(minD - distTop) < 1e-4f)
        {
            return WrapArc(cx + ix, totalP);
        }
        if (MathF.Abs(minD - distRight) < 1e-4f)
        {
            return WrapArc(topLen + qArc + (cy + iy), totalP);
        }
        if (MathF.Abs(minD - distBottom) < 1e-4f)
        {
            return WrapArc(topLen + qArc + rightLen + qArc + (ix - cx), totalP);
        }
        return WrapArc(topLen + qArc + rightLen + qArc + bottomLen + qArc + (iy - cy), totalP);
    }

    public static float WrapArc(float s, float perimeter)
    {
        if (perimeter <= 1e-5f) return 0f;
        float m = s % perimeter;
        return m < 0f ? m + perimeter : m;
    }

    public static float WrapArcDistance(float sA, float sB, float perimeter)
    {
        if (perimeter <= 1e-5f) return 0f;
        float diff = MathF.Abs(WrapArc(sA, perimeter) - WrapArc(sB, perimeter));
        return MathF.Min(diff, perimeter - diff);
    }

    public static float ComputeLobeCenter(
        float initialArcS,
        int direction,
        float perimeter,
        float secondsPerRevolution,
        double timeSeconds)
    {
        if (perimeter <= 1e-5f) return 0f;
        float dir = direction >= 0 ? 1f : -1f;
        float tRev = Math.Clamp(secondsPerRevolution, 1.5f, 120f);
        double speed = perimeter / tRev;
        double raw = initialArcS + dir * speed * timeSeconds;
        return WrapArc((float)(raw % perimeter), perimeter);
    }
}
