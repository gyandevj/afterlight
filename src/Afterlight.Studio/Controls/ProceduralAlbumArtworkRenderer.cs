using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Afterlight.Core;

namespace Afterlight.Studio.Controls;

/// <summary>
/// Generates original high-craft kinetic demo cover art ("Paper Moons — Afterlight Ensemble")
/// with zero external assets, and renders smooth masked push + parallax + light-sweep motion frames
/// for the Album Player's expanded Motion Art mode (honoring ReducedMotion).
/// </summary>
public static class ProceduralAlbumArtworkRenderer
{
    public static BitmapSource DecodeOrCreateDemoCover(byte[]? coverBytes, PalettePreset palette, double timeSeconds, bool reducedMotion)
    {
        if (coverBytes is { Length: > 32 })
        {
            try
            {
                using MemoryStream ms = new(coverBytes);
                BitmapImage img = new();
                img.BeginInit();
                img.CacheOption = BitmapCacheOption.OnLoad;
                img.StreamSource = ms;
                img.EndInit();
                img.Freeze();
                return img;
            }
            catch
            {
                // Fall back to procedural original artwork when thumbnail bytes are unreadable.
            }
        }

        return RenderProceduralDemoArtwork(512, 512, palette, timeSeconds, reducedMotion);
    }

    public static WriteableBitmap RenderProceduralDemoArtwork(
        int width,
        int height,
        PalettePreset palette,
        double timeSeconds,
        bool reducedMotion)
    {
        int w = Math.Max(64, width);
        int h = Math.Max(64, height);
        byte[] pixels = new byte[w * h * 4];

        float phase = reducedMotion ? 0.35f : (float)(timeSeconds * 0.42);
        RgbaColor p1 = palette.EdgePrimary.A > 0.05f ? palette.EdgePrimary : RgbaColor.FromHex("#F26A4E");
        RgbaColor p2 = palette.EdgeSecondary.A > 0.05f ? palette.EdgeSecondary : RgbaColor.FromHex("#D89AA2");
        RgbaColor hi = palette.Highlight;

        float orbitX = MathF.Cos(phase) * 0.07f;
        float orbitY = MathF.Sin(phase * 0.8f) * 0.05f;
        float sweepCenter = 0.5f + 0.38f * MathF.Sin(phase * 0.65f);

        for (int y = 0; y < h; y++)
        {
            float ny = (y + 0.5f) / h;
            for (int x = 0; x < w; x++)
            {
                float nx = (x + 0.5f) / w;

                // Deep nocturnal obsidian backdrop with warm directional ember horizon
                float r = 0.035f + 0.045f * (1f - ny);
                float g = 0.038f + 0.035f * (1f - ny);
                float b = 0.068f + 0.065f * (1f - ny);

                // Glowing eclipse moon disc + soft atmospheric corona
                float dx = nx - (0.50f + orbitX);
                float dy = ny - (0.46f + orbitY);
                float dist = MathF.Sqrt(dx * dx + dy * dy);

                float corona = MathF.Exp(-MathF.Max(0f, dist - 0.20f) * 8.5f) * 0.62f;
                r += p1.R * corona * 0.85f + hi.R * corona * 0.30f;
                g += p1.G * corona * 0.75f + hi.G * corona * 0.28f;
                b += p1.B * corona * 0.70f + hi.B * corona * 0.35f;

                // Smooth anti-aliased SDF coverage for the eclipse disc so expanded Motion Art has zero pixel stair-stepping
                float discCoverage = Math.Clamp((0.236f - dist) * (w * 0.45f), 0f, 1f);
                if (discCoverage > 0.001f)
                {
                    float shadowDx = nx - (0.465f + orbitX * 0.55f);
                    float shadowDy = ny - (0.435f + orbitY * 0.55f);
                    float shadowDist = MathF.Sqrt(shadowDx * shadowDx + shadowDy * shadowDy);
                    float crescent = SmoothStep01((shadowDist - 0.155f) * 12f);
                    float rim = MathF.Exp(-MathF.Abs(dist - 0.230f) * 95f);

                    float discR = Lerp(0.050f, p2.R * 0.95f + 0.12f, crescent) + rim * 0.38f;
                    float discG = Lerp(0.044f, p2.G * 0.88f + 0.08f, crescent) + rim * 0.28f;
                    float discB = Lerp(0.068f, p2.B * 0.90f + 0.10f, crescent) + rim * 0.30f;

                    r = Lerp(r, discR, discCoverage);
                    g = Lerp(g, discG, discCoverage);
                    b = Lerp(b, discB, discCoverage);
                }

                // Delicate orbital ring arc
                float ringDx = (nx - 0.50f) * 1.0f;
                float ringDy = (ny - 0.52f) * 2.35f;
                float ringR = MathF.Sqrt(ringDx * ringDx + ringDy * ringDy);
                float arc = Math.Clamp(1f - MathF.Abs(ringR - 0.36f) * 75f, 0f, 1f) * (ny > 0.46f ? 0.55f : 0.18f);
                r += arc * 0.80f;
                g += arc * 0.72f;
                b += arc * 0.78f;

                // Subtle diagonal light pass (kinetic motion shimmer)
                float diag = (nx * 0.7f + ny * 0.3f) - sweepCenter;
                float lightPass = MathF.Exp(-diag * diag * 26f) * (reducedMotion ? 0.04f : 0.11f);
                r += lightPass * p1.R;
                g += lightPass * p1.G;
                b += lightPass * p2.B;

                // Subtle edge vignette
                float vx = (nx - 0.5f) * 2f;
                float vy = (ny - 0.5f) * 2f;
                float vig = Math.Clamp(1.08f - (vx * vx + vy * vy) * 0.26f, 0.45f, 1f);

                int idx = (y * w + x) * 4;
                pixels[idx + 0] = (byte)Math.Clamp(b * vig * 255f, 0f, 255f);
                pixels[idx + 1] = (byte)Math.Clamp(g * vig * 255f, 0f, 255f);
                pixels[idx + 2] = (byte)Math.Clamp(r * vig * 255f, 0f, 255f);
                pixels[idx + 3] = 255;
            }
        }

        WriteableBitmap bmp = new(w, h, 96, 96, PixelFormats.Bgr32, null);
        bmp.WritePixels(new Int32Rect(0, 0, w, h), pixels, w * 4, 0);
        bmp.Freeze();
        return bmp;
    }

    private static float Lerp(float a, float b, float t) => a + (b - a) * t;

    private static float SmoothStep01(float x)
    {
        x = Math.Clamp(x, 0f, 1f);
        return x * x * (3f - 2f * x);
    }
}
