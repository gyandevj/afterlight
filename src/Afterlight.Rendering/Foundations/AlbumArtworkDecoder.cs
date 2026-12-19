using System.Collections.Concurrent;
using System.IO;
using System.Security.Cryptography;
using Afterlight.Core;
using Afterlight.Rendering.Platform;
using Vortice.WIC;

namespace Afterlight.Rendering.Foundations;

/// <summary>
/// Decodes real playing album cover bytes (from GSMTC Spotify/Apple Music thumbnails)
/// or synthesizes a lush multi-pool cover from the active <see cref="PalettePreset"/>
/// into a lightweight 128×128 BGRA <see cref="AlbumArtworkFrame"/> cached per track change.
/// Zero per-frame allocations.
/// </summary>
public static class AlbumArtworkDecoder
{
    public const int TargetSize = 128;

    private readonly record struct SyntheticKey(string Name, uint Seed, uint PrimaryRgba, uint SecondaryRgba, uint HighlightRgba);

    private static long s_nextVersion = 1;
    private static readonly ConcurrentDictionary<SyntheticKey, AlbumArtworkFrame> s_syntheticCache = new();

    /// <summary>
    /// Decodes encoded PNG/JPG/BMP album artwork bytes into a 128×128 BGRA32 <see cref="AlbumArtworkFrame"/>
    /// using WIC (zero WPF dependency). Returns null if bytes are empty or corrupt.
    /// </summary>
    public static AlbumArtworkFrame? TryDecodeFromBytes(IWICImagingFactory wicFactory, byte[]? encodedBytes)
    {
        if (encodedBytes is null || encodedBytes.Length < 16)
        {
            return null;
        }

        try
        {
            using var ms = new MemoryStream(encodedBytes, writable: false);
            using IWICStream wicStream = wicFactory.CreateStream(ms);
            using IWICBitmapDecoder decoder = wicFactory.CreateDecoderFromStream(wicStream, DecodeOptions.CacheOnLoad);
            using IWICBitmapFrameDecode frame = decoder.GetFrame(0);
            using IWICBitmapScaler scaler = wicFactory.CreateBitmapScaler();
            scaler.Initialize(frame, TargetSize, TargetSize, BitmapInterpolationMode.Fant);

            using IWICFormatConverter converter = wicFactory.CreateFormatConverter();
            converter.Initialize(
                scaler,
                Vortice.WIC.PixelFormat.Format32bppBGRA,
                BitmapDitherType.None,
                null!,
                0.0,
                BitmapPaletteType.Custom);

            byte[] bgra = new byte[TargetSize * TargetSize * 4];
            converter.CopyPixels(TargetSize * 4, bgra);

            ulong version = ComputeVersionId(encodedBytes);
            return new AlbumArtworkFrame(version, TargetSize, TargetSize, bgra);
        }
        catch
        {
            return null;
        }
    }

    /// <summary>
    /// Generates a cached, deterministic 128×128 painterly multi-blob album cover from the
    /// active <see cref="PalettePreset"/> + song seed when no external album artwork is available.
    /// </summary>
    public static AlbumArtworkFrame GetOrCreateSynthetic(PalettePreset palette, uint seed)
    {
        static uint Pack(RgbaColor c) =>
            ((uint)(byte)Math.Clamp(c.R * 255f, 0f, 255f) << 24) |
            ((uint)(byte)Math.Clamp(c.G * 255f, 0f, 255f) << 16) |
            ((uint)(byte)Math.Clamp(c.B * 255f, 0f, 255f) << 8) |
            (uint)(byte)Math.Clamp(c.A * 255f, 0f, 255f);

        var key = new SyntheticKey(palette.Name, seed, Pack(palette.EdgePrimary), Pack(palette.EdgeSecondary), Pack(palette.Highlight));
        if (s_syntheticCache.TryGetValue(key, out AlbumArtworkFrame? existing))
        {
            return existing;
        }
        return s_syntheticCache.GetOrAdd(key, _ => BuildSynthetic(palette, seed));
    }

    private static AlbumArtworkFrame BuildSynthetic(PalettePreset palette, uint seed)
    {
        // Keep cache bounded
        if (s_syntheticCache.Count > 48)
        {
            s_syntheticCache.Clear();
        }

        RgbaColor c1 = palette.EdgePrimary.A > 0.05f ? palette.EdgePrimary : RgbaColor.FromHex("#F4826A");
        RgbaColor c2 = palette.EdgeSecondary.A > 0.05f ? palette.EdgeSecondary : RgbaColor.FromHex("#7B5BFF");
        RgbaColor c3 = palette.Highlight.A > 0.05f ? palette.Highlight : RgbaColor.FromHex("#D896A4");
        RgbaColor deep = new(
            Math.Clamp(c2.R * 0.08f + 0.01f, 0.01f, 0.10f),
            Math.Clamp(c2.G * 0.08f + 0.01f, 0.01f, 0.10f),
            Math.Clamp(c2.B * 0.16f + 0.02f, 0.02f, 0.16f),
            1f);

        // Deterministic lobe centers in opposing quadrants for lush contrasting color pools in liquid glass
        var rng = new DeterministicRng(seed ^ 0xA1B0C3u);
        float x1 = rng.NextFloat(0.10f, 0.28f), y1 = rng.NextFloat(0.12f, 0.32f);
        float x2 = rng.NextFloat(0.72f, 0.90f), y2 = rng.NextFloat(0.14f, 0.36f);
        float x3 = rng.NextFloat(0.18f, 0.42f), y3 = rng.NextFloat(0.70f, 0.90f);
        float x4 = rng.NextFloat(0.62f, 0.86f), y4 = rng.NextFloat(0.64f, 0.88f);

        byte[] bgra = new byte[TargetSize * TargetSize * 4];
        for (int y = 0; y < TargetSize; y++)
        {
            float ny = (y + 0.5f) / TargetSize;
            for (int x = 0; x < TargetSize; x++)
            {
                float nx = (x + 0.5f) / TargetSize;

                float d1 = (nx - x1) * (nx - x1) + (ny - y1) * (ny - y1);
                float d2 = (nx - x2) * (nx - x2) + (ny - y2) * (ny - y2);
                float d3 = (nx - x3) * (nx - x3) + (ny - y3) * (ny - y3);
                float d4 = (nx - x4) * (nx - x4) + (ny - y4) * (ny - y4);

                float w1 = MathF.Exp(-d1 * 7.5f);
                float w2 = MathF.Exp(-d2 * 6.8f);
                float w3 = MathF.Exp(-d3 * 7.2f);
                float w4 = MathF.Exp(-d4 * 5.2f);
                float sum = w1 + w2 + w3 + w4 + 0.55f;

                float r = (c1.R * w1 + c2.R * w2 + c3.R * w3 + deep.R * (w4 + 0.55f)) / sum;
                float g = (c1.G * w1 + c2.G * w2 + c3.G * w3 + deep.G * (w4 + 0.55f)) / sum;
                float b = (c1.B * w1 + c2.B * w2 + c3.B * w3 + deep.B * (w4 + 0.55f)) / sum;

                int idx = (y * TargetSize + x) * 4;
                bgra[idx + 0] = (byte)Math.Clamp(b * 255f, 0f, 255f);
                bgra[idx + 1] = (byte)Math.Clamp(g * 255f, 0f, 255f);
                bgra[idx + 2] = (byte)Math.Clamp(r * 255f, 0f, 255f);
                bgra[idx + 3] = 255;
            }
        }

        ulong version = (ulong)Interlocked.Increment(ref s_nextVersion) | (1UL << 62);
        return new AlbumArtworkFrame(version, TargetSize, TargetSize, bgra);
    }

    private static ulong ComputeVersionId(byte[] bytes)
    {
        Span<byte> hash = stackalloc byte[32];
        SHA256.HashData(bytes, hash);
        ulong v = BitConverter.ToUInt64(hash);
        return v == 0 ? 1UL : v;
    }
}
