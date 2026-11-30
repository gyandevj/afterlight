using Afterlight.Core;
using Windows.Graphics.Imaging;
using Windows.Storage.Streams;

namespace Afterlight.Media;

public enum ArtworkFallbackReason
{
    None,
    MissingCover,
    CorruptOrUnsupportedImage,
    NearBlackCoverBoosted,
    MonochromeCoverStyled
}

public sealed record ArtworkAccentResult(
    RgbaColor PrimaryAccent,
    RgbaColor SecondaryAccent,
    PalettePreset SuggestedPalette,
    ArtworkFallbackReason FallbackReason,
    bool UsedDefaultFallback);

/// <summary>
/// Extracts two contrasting, display-safe accent colors off the UI/render thread from cover thumbnail bytes
/// using Windows Imaging Component (<see cref="BitmapDecoder"/>).
/// Gracefully handles missing covers, corrupt thumbnails, monochrome covers, and near-black album art.
/// </summary>
public static class ArtworkPaletteExtractor
{
    private const uint SampleSize = 48;
    private const int HueBuckets = 24; // 15 degrees per bucket

    public static async Task<ArtworkAccentResult> ExtractAccentsAsync(
        ReadOnlyMemory<byte> coverBytes,
        PalettePreset? fallbackBasePreset = null,
        CancellationToken cancellationToken = default)
    {
        PalettePreset fallback = fallbackBasePreset ?? PalettePreset.MidnightEmber;
        if (coverBytes.IsEmpty)
        {
            return new ArtworkAccentResult(
                fallback.EdgePrimary,
                fallback.EdgeSecondary,
                fallback,
                ArtworkFallbackReason.MissingCover,
                UsedDefaultFallback: true);
        }

        // Run WIC decoding + clustering strictly off the caller/UI thread.
        return await Task.Run(async () =>
        {
            cancellationToken.ThrowIfCancellationRequested();
            byte[] bgraPixels;

            try
            {
                using var memStream = new InMemoryRandomAccessStream();
                using (var writer = new DataWriter(memStream))
                {
                    writer.WriteBytes(coverBytes.ToArray());
                    await writer.StoreAsync();
                    await writer.FlushAsync();
                    writer.DetachStream();
                }

                memStream.Seek(0);
                BitmapDecoder decoder = await BitmapDecoder.CreateAsync(memStream);
                cancellationToken.ThrowIfCancellationRequested();

                var transform = new BitmapTransform
                {
                    ScaledWidth = SampleSize,
                    ScaledHeight = SampleSize,
                    InterpolationMode = BitmapInterpolationMode.Linear
                };

                PixelDataProvider pixelData = await decoder.GetPixelDataAsync(
                    BitmapPixelFormat.Bgra8,
                    BitmapAlphaMode.Straight,
                    transform,
                    ExifOrientationMode.IgnoreExifOrientation,
                    ColorManagementMode.DoNotColorManage);

                bgraPixels = pixelData.DetachPixelData();
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch
            {
                return new ArtworkAccentResult(
                    fallback.EdgePrimary,
                    fallback.EdgeSecondary,
                    fallback,
                    ArtworkFallbackReason.CorruptOrUnsupportedImage,
                    UsedDefaultFallback: true);
            }

            cancellationToken.ThrowIfCancellationRequested();
            return AnalyzeBgraPixels(bgraPixels, fallback);
        }, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Pure pixel clustering entry point (also directly testable with synthetic BGRA buffers).
    /// </summary>
    public static ArtworkAccentResult AnalyzeBgraPixels(ReadOnlySpan<byte> bgraPixels, PalettePreset? fallbackBasePreset = null)
    {
        PalettePreset fallback = fallbackBasePreset ?? PalettePreset.MidnightEmber;
        if (bgraPixels.Length < 4)
        {
            return new ArtworkAccentResult(
                fallback.EdgePrimary,
                fallback.EdgeSecondary,
                fallback,
                ArtworkFallbackReason.MissingCover,
                UsedDefaultFallback: true);
        }

        var bucketWeight = new double[HueBuckets];
        var bucketSumR = new double[HueBuckets];
        var bucketSumG = new double[HueBuckets];
        var bucketSumB = new double[HueBuckets];

        int validCount = 0;
        int nearBlackCount = 0;
        double maxSaturation = 0.0;
        double avgLuminance = 0.0;

        for (int offset = 0; offset + 3 < bgraPixels.Length; offset += 4)
        {
            byte bByte = bgraPixels[offset];
            byte gByte = bgraPixels[offset + 1];
            byte rByte = bgraPixels[offset + 2];
            byte aByte = bgraPixels[offset + 3];

            if (aByte < 32)
            {
                continue;
            }

            float r = rByte / 255f;
            float g = gByte / 255f;
            float b = bByte / 255f;

            validCount++;
            double lum = (0.2126 * r) + (0.7152 * g) + (0.0722 * b);
            avgLuminance += lum;
            if (lum < 0.085)
            {
                nearBlackCount++;
            }

            RgbToHsv(r, g, b, out float hDeg, out float s, out float v);
            if (s > maxSaturation)
            {
                maxSaturation = s;
            }

            if (v < 0.08f || s < 0.08f)
            {
                continue;
            }

            // Favor vivid mid-to-bright colors while suppressing washed-out near-white glare.
            double weight = Math.Pow(s, 1.35) * (0.35 + (0.65 * Math.Sin(Math.Clamp(v, 0.1f, 0.96f) * Math.PI * 0.85)));
            int bucket = Math.Clamp((int)(hDeg / (360f / HueBuckets)), 0, HueBuckets - 1);
            bucketWeight[bucket] += weight;
            bucketSumR[bucket] += r * weight;
            bucketSumG[bucket] += g * weight;
            bucketSumB[bucket] += b * weight;
        }

        if (validCount == 0)
        {
            return new ArtworkAccentResult(
                fallback.EdgePrimary,
                fallback.EdgeSecondary,
                fallback,
                ArtworkFallbackReason.MissingCover,
                UsedDefaultFallback: true);
        }

        avgLuminance /= validCount;

        // 1. Near-black cover handling (>92% dark pixels and low average luminance)
        if (((double)nearBlackCount / validCount) >= 0.92 && avgLuminance < 0.075)
        {
            RgbaColor subtlePrimary = RgbaColor.FromHex("#D96B52");
            RgbaColor subtleSecondary = RgbaColor.FromHex("#6B7AB8");
            return new ArtworkAccentResult(
                subtlePrimary,
                subtleSecondary,
                BuildPaletteFromAccents("AlbumNearBlackBoost", subtlePrimary, subtleSecondary),
                ArtworkFallbackReason.NearBlackCoverBoosted,
                UsedDefaultFallback: false);
        }

        // 2. Monochrome / grayscale cover handling
        double totalChromaWeight = bucketWeight.Sum();
        if (maxSaturation < 0.11 || totalChromaWeight < 0.05)
        {
            RgbaColor monoPrimary = RgbaColor.FromHex("#DCE2EC");
            RgbaColor monoSecondary = RgbaColor.FromHex("#8592A8");
            return new ArtworkAccentResult(
                monoPrimary,
                monoSecondary,
                BuildPaletteFromAccents("AlbumMonochrome", monoPrimary, monoSecondary),
                ArtworkFallbackReason.MonochromeCoverStyled,
                UsedDefaultFallback: false);
        }

        // 3. Vibrant cover: locate dominant hue bucket, then locate strongest contrasting hue (>= 3 buckets = >= 45 deg away).
        int primaryBucket = 0;
        for (int i = 1; i < HueBuckets; i++)
        {
            if (bucketWeight[i] > bucketWeight[primaryBucket])
            {
                primaryBucket = i;
            }
        }

        RgbaColor rawPrimary = new(
            (float)(bucketSumR[primaryBucket] / bucketWeight[primaryBucket]),
            (float)(bucketSumG[primaryBucket] / bucketWeight[primaryBucket]),
            (float)(bucketSumB[primaryBucket] / bucketWeight[primaryBucket]),
            1f);

        int secondaryBucket = -1;
        double bestSecondaryScore = 0.0;
        for (int i = 0; i < HueBuckets; i++)
        {
            int circularDist = Math.Min(Math.Abs(i - primaryBucket), HueBuckets - Math.Abs(i - primaryBucket));
            if (circularDist < 3 || bucketWeight[i] <= 0.001)
            {
                continue;
            }

            double contrastBonus = 1.0 + (0.35 * (circularDist / (HueBuckets * 0.5)));
            double candidateScore = bucketWeight[i] * contrastBonus;
            if (candidateScore > bestSecondaryScore)
            {
                bestSecondaryScore = candidateScore;
                secondaryBucket = i;
            }
        }

        RgbaColor primary = NormalizeAccentForDisplay(rawPrimary, targetMinValue: 0.72f, targetMaxValue: 0.96f);
        RgbaColor secondary;

        if (secondaryBucket >= 0 && bestSecondaryScore >= bucketWeight[primaryBucket] * 0.08)
        {
            var rawSecondary = new RgbaColor(
                (float)(bucketSumR[secondaryBucket] / bucketWeight[secondaryBucket]),
                (float)(bucketSumG[secondaryBucket] / bucketWeight[secondaryBucket]),
                (float)(bucketSumB[secondaryBucket] / bucketWeight[secondaryBucket]),
                1f);
            secondary = NormalizeAccentForDisplay(rawSecondary, targetMinValue: 0.64f, targetMaxValue: 0.92f);
        }
        else
        {
            // Single-hue cover: synthesize a harmonious warm/cool companion shifted +42 degrees in hue.
            RgbToHsv(primary.R, primary.G, primary.B, out float h, out float s, out float v);
            float shiftedHue = (h + 42f) % 360f;
            secondary = HsvToRgb(shiftedHue, Math.Clamp(s * 0.88f, 0.35f, 0.92f), Math.Clamp(v * 0.86f, 0.62f, 0.90f));
        }

        return new ArtworkAccentResult(
            primary,
            secondary,
            BuildPaletteFromAccents("AlbumMatch", primary, secondary),
            ArtworkFallbackReason.None,
            UsedDefaultFallback: false);
    }

    private static PalettePreset BuildPaletteFromAccents(string name, RgbaColor primary, RgbaColor secondary)
    {
        // Keep lyric primary text crisp near-white while tinting Highlight & Edge ribbons with the cover accents.
        RgbaColor highlight = RgbaColor.Lerp(primary, RgbaColor.White, 0.22f);
        RgbaColor secondaryText = RgbaColor.Lerp(secondary, RgbaColor.FromHex("#9E9AA6"), 0.58f);

        return new PalettePreset(
            Name: name,
            Background: RgbaColor.Black,
            PrimaryText: RgbaColor.FromHex("#F0ECF2"),
            Highlight: highlight,
            SecondaryText: secondaryText,
            EdgePrimary: primary,
            EdgeSecondary: secondary,
            EnableEdgeLight: true,
            OledBlackout: false);
    }

    private static RgbaColor NormalizeAccentForDisplay(RgbaColor raw, float targetMinValue, float targetMaxValue)
    {
        RgbToHsv(raw.R, raw.G, raw.B, out float h, out float s, out float v);
        float clampedS = Math.Clamp(s, 0.35f, 0.94f);
        float clampedV = Math.Clamp(v, targetMinValue, targetMaxValue);
        return HsvToRgb(h, clampedS, clampedV);
    }

    private static void RgbToHsv(float r, float g, float b, out float hDeg, out float s, out float v)
    {
        float max = MathF.Max(r, MathF.Max(g, b));
        float min = MathF.Min(r, MathF.Min(g, b));
        float delta = max - min;

        v = max;
        s = max <= 0.0001f ? 0f : delta / max;

        if (delta <= 0.0001f)
        {
            hDeg = 0f;
            return;
        }

        if (max == r)
        {
            hDeg = 60f * (((g - b) / delta) % 6f);
        }
        else if (max == g)
        {
            hDeg = 60f * (((b - r) / delta) + 2f);
        }
        else
        {
            hDeg = 60f * (((r - g) / delta) + 4f);
        }

        if (hDeg < 0f)
        {
            hDeg += 360f;
        }
    }

    private static RgbaColor HsvToRgb(float hDeg, float s, float v)
    {
        float c = v * s;
        float x = c * (1f - MathF.Abs(((hDeg / 60f) % 2f) - 1f));
        float m = v - c;

        (float r1, float g1, float b1) = hDeg switch
        {
            < 60f => (c, x, 0f),
            < 120f => (x, c, 0f),
            < 180f => (0f, c, x),
            < 240f => (0f, x, c),
            < 300f => (x, 0f, c),
            _ => (c, 0f, x)
        };

        return new RgbaColor(
            Math.Clamp(r1 + m, 0f, 1f),
            Math.Clamp(g1 + m, 0f, 1f),
            Math.Clamp(b1 + m, 0f, 1f),
            1f);
    }
}

/// <summary>
/// Crossfades track-derived <see cref="PalettePreset"/> transitions gently while strictly preserving
/// manual user color overrides across track changes.
/// </summary>
public sealed class PaletteCrossfader
{
    private readonly object _gate = new();
    private PalettePreset _fromPalette = PalettePreset.MidnightEmber;
    private PalettePreset _toPalette = PalettePreset.MidnightEmber;
    private PalettePreset? _manualOverridePalette;
    private double _transitionStartSeconds;
    private double _transitionDurationSeconds = 0.65;

    public PalettePreset? ManualOverridePalette
    {
        get { lock (_gate) return _manualOverridePalette; }
    }

    public bool HasManualOverride
    {
        get { lock (_gate) return _manualOverridePalette is not null; }
    }

    public void SetManualOverride(PalettePreset? manualPalette)
    {
        lock (_gate)
        {
            _manualOverridePalette = manualPalette;
        }
    }

    public void ClearManualOverride() => SetManualOverride(null);

    public void TransitionToTrackPalette(PalettePreset nextTrackPalette, double nowSeconds, double durationSeconds = 0.65)
    {
        ArgumentNullException.ThrowIfNull(nextTrackPalette);

        lock (_gate)
        {
            PalettePreset currentBlended = EvaluateTrackPaletteLocked(nowSeconds);
            _fromPalette = currentBlended;
            _toPalette = nextTrackPalette;
            _transitionStartSeconds = nowSeconds;
            _transitionDurationSeconds = Math.Max(0.05, durationSeconds);
        }
    }

    public PalettePreset Evaluate(double nowSeconds)
    {
        lock (_gate)
        {
            if (_manualOverridePalette is not null)
            {
                return _manualOverridePalette;
            }

            return EvaluateTrackPaletteLocked(nowSeconds);
        }
    }

    private PalettePreset EvaluateTrackPaletteLocked(double nowSeconds)
    {
        if (_transitionDurationSeconds <= 0.001 || nowSeconds >= _transitionStartSeconds + _transitionDurationSeconds)
        {
            return _toPalette;
        }

        if (nowSeconds <= _transitionStartSeconds)
        {
            return _fromPalette;
        }

        float t = (float)Math.Clamp((nowSeconds - _transitionStartSeconds) / _transitionDurationSeconds, 0.0, 1.0);
        float smooth = t * t * (3f - (2f * t));

        return new PalettePreset(
            Name: _toPalette.Name,
            Background: RgbaColor.Lerp(_fromPalette.Background, _toPalette.Background, smooth),
            PrimaryText: RgbaColor.Lerp(_fromPalette.PrimaryText, _toPalette.PrimaryText, smooth),
            Highlight: RgbaColor.Lerp(_fromPalette.Highlight, _toPalette.Highlight, smooth),
            SecondaryText: RgbaColor.Lerp(_fromPalette.SecondaryText, _toPalette.SecondaryText, smooth),
            EdgePrimary: RgbaColor.Lerp(_fromPalette.EdgePrimary, _toPalette.EdgePrimary, smooth),
            EdgeSecondary: RgbaColor.Lerp(_fromPalette.EdgeSecondary, _toPalette.EdgeSecondary, smooth),
            EnableEdgeLight: _toPalette.EnableEdgeLight,
            OledBlackout: _toPalette.OledBlackout);
    }
}
