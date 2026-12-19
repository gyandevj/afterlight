using System.Globalization;

namespace Afterlight.Core;

public enum StyleId
{
    Ship,
    Fisheye,
    Visual,
    FisheyeVisual,
    Codestyle,
    CodestyleVisual,
    Branches,
    Web,
    Constellation,
    ActionCrimeThriller,
    NativeDesign,
    NativeDesignMoney,
    Mixed
}

public enum SpeakerRole
{
    Default,
    Incoming,
    Outgoing
}

public enum AttachmentKind
{
    None,
    LocationMap,
    AbstractCard
}

public enum TimingPrecision
{
    WordVerified,
    WordProvider,
    WordEstimated,
    LineSynced,
    PlainText,
    Instrumental,
    None
}

public readonly record struct RgbaColor(float R, float G, float B, float A = 1f)
{
    public static RgbaColor Transparent => new(0f, 0f, 0f, 0f);
    public static RgbaColor Black => new(0f, 0f, 0f, 1f);
    public static RgbaColor White => new(1f, 1f, 1f, 1f);

    public RgbaColor WithAlpha(float alpha) => new(R, G, B, Math.Clamp(alpha, 0f, 1f));

    public RgbaColor MultiplyAlpha(float factor) => new(R, G, B, Math.Clamp(A * factor, 0f, 1f));

    public static RgbaColor Lerp(RgbaColor a, RgbaColor b, float t)
    {
        t = Math.Clamp(t, 0f, 1f);
        return new RgbaColor(
            a.R + (b.R - a.R) * t,
            a.G + (b.G - a.G) * t,
            a.B + (b.B - a.B) * t,
            a.A + (b.A - a.A) * t);
    }

    public static RgbaColor FromBytes(byte r, byte g, byte b, byte a = 255) =>
        new(r / 255f, g / 255f, b / 255f, a / 255f);

    public static RgbaColor FromHex(string hex, float alpha = 1f)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(hex);
        ReadOnlySpan<char> span = hex.AsSpan().Trim();
        if (span.StartsWith("#"))
        {
            span = span[1..];
        }

        if (span.Length == 6)
        {
            byte r = byte.Parse(span[..2], NumberStyles.HexNumber, CultureInfo.InvariantCulture);
            byte g = byte.Parse(span.Slice(2, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture);
            byte b = byte.Parse(span.Slice(4, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture);
            return new RgbaColor(r / 255f, g / 255f, b / 255f, Math.Clamp(alpha, 0f, 1f));
        }

        if (span.Length == 8)
        {
            byte r = byte.Parse(span[..2], NumberStyles.HexNumber, CultureInfo.InvariantCulture);
            byte g = byte.Parse(span.Slice(2, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture);
            byte b = byte.Parse(span.Slice(4, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture);
            byte a = byte.Parse(span.Slice(6, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture);
            return new RgbaColor(r / 255f, g / 255f, b / 255f, (a / 255f) * Math.Clamp(alpha, 0f, 1f));
        }

        if (span.Length == 3)
        {
            int r = int.Parse(span[..1], NumberStyles.HexNumber, CultureInfo.InvariantCulture);
            int g = int.Parse(span.Slice(1, 1), NumberStyles.HexNumber, CultureInfo.InvariantCulture);
            int b = int.Parse(span.Slice(2, 1), NumberStyles.HexNumber, CultureInfo.InvariantCulture);
            return new RgbaColor((r * 17) / 255f, (g * 17) / 255f, (b * 17) / 255f, Math.Clamp(alpha, 0f, 1f));
        }

        throw new FormatException($"Invalid hex color '{hex}'. Expected #RRGGBB or #RRGGBBAA.");
    }
}

public sealed record LyricWord(
    string Text,
    double StartSeconds,
    double EndSeconds,
    int IndexInLine);

public sealed record LyricAttachment(
    AttachmentKind Kind,
    string PlaceCaption,
    double Latitude,
    double Longitude,
    int RouteSeed);

public sealed record LyricLine(
    int Index,
    string Text,
    double StartSeconds,
    double EndSeconds,
    IReadOnlyList<LyricWord> Words,
    SpeakerRole Speaker = SpeakerRole.Default,
    LyricAttachment? Attachment = null);

public sealed record LyricDocument(
    string TrackId,
    string Title,
    string Artist,
    string Album,
    double DurationSeconds,
    TimingPrecision Precision,
    IReadOnlyList<LyricLine> Lines);

public sealed record PalettePreset(
    string Name,
    RgbaColor Background,
    RgbaColor PrimaryText,
    RgbaColor Highlight,
    RgbaColor SecondaryText,
    RgbaColor EdgePrimary,
    RgbaColor EdgeSecondary,
    bool EnableEdgeLight,
    bool OledBlackout)
{
    public static PalettePreset MidnightEmber { get; } = new(
        Name: "MidnightEmber",
        Background: RgbaColor.Black,
        PrimaryText: RgbaColor.FromHex("#EAE7F0"),
        Highlight: RgbaColor.FromHex("#D896A4"),
        SecondaryText: RgbaColor.FromHex("#9A98A6"),
        EdgePrimary: RgbaColor.FromHex("#F4826A"),
        EdgeSecondary: RgbaColor.FromHex("#B8483A"),
        EnableEdgeLight: true,
        OledBlackout: false);

    public static PalettePreset VioletThread { get; } = new(
        Name: "VioletThread",
        Background: RgbaColor.Black,
        PrimaryText: RgbaColor.FromHex("#EDE0C6"),
        Highlight: RgbaColor.FromHex("#727FB2"),
        SecondaryText: RgbaColor.FromHex("#9E8864"),
        EdgePrimary: RgbaColor.FromHex("#E03A9E"),
        EdgeSecondary: RgbaColor.FromHex("#9B3DFF"),
        EnableEdgeLight: true,
        OledBlackout: false);

    public static PalettePreset Blackout { get; } = new(
        Name: "Blackout",
        Background: RgbaColor.Black,
        PrimaryText: RgbaColor.FromHex("#EAE7F0"),
        Highlight: RgbaColor.FromHex("#D896A4"),
        SecondaryText: RgbaColor.FromHex("#9A98A6"),
        EdgePrimary: RgbaColor.Transparent,
        EdgeSecondary: RgbaColor.Transparent,
        EnableEdgeLight: false,
        OledBlackout: true);

    public static PalettePreset ConstellationCalibration { get; } = new(
        Name: "ConstellationCalibration",
        Background: RgbaColor.Black,
        PrimaryText: RgbaColor.FromHex("#EAE7F0"),
        Highlight: RgbaColor.FromHex("#D896A4"),
        SecondaryText: RgbaColor.FromHex("#9A98A6"),
        EdgePrimary: RgbaColor.FromHex("#F4826A"),
        EdgeSecondary: RgbaColor.FromHex("#B8483A"),
        EnableEdgeLight: true,
        OledBlackout: false);

    public static PalettePreset AlbumWarmSunset { get; } = new(
        Name: "Sunset",
        Background: RgbaColor.Black,
        PrimaryText: RgbaColor.FromHex("#F9F4EC"),
        Highlight: RgbaColor.FromHex("#FFB36B"),
        SecondaryText: RgbaColor.FromHex("#C8A89A"),
        EdgePrimary: RgbaColor.FromHex("#FF6B8E"),
        EdgeSecondary: RgbaColor.FromHex("#7B5BFF"),
        EnableEdgeLight: true,
        OledBlackout: false);

    public static PalettePreset AlbumCoolTeal { get; } = new(
        Name: "Teal",
        Background: RgbaColor.Black,
        PrimaryText: RgbaColor.FromHex("#EFF6FA"),
        Highlight: RgbaColor.FromHex("#5FFFD0"),
        SecondaryText: RgbaColor.FromHex("#8AA8BA"),
        EdgePrimary: RgbaColor.FromHex("#4FD1FF"),
        EdgeSecondary: RgbaColor.FromHex("#6B7BFF"),
        EnableEdgeLight: true,
        OledBlackout: false);

    public static PalettePreset AlbumNearMono { get; } = new(
        Name: "Mono",
        Background: RgbaColor.Black,
        PrimaryText: RgbaColor.FromHex("#F5F5F7"),
        Highlight: RgbaColor.FromHex("#D4D8E2"),
        SecondaryText: RgbaColor.FromHex("#8A8E99"),
        EdgePrimary: RgbaColor.FromHex("#C4CBD8"),
        EdgeSecondary: RgbaColor.FromHex("#6C7382"),
        EnableEdgeLight: true,
        OledBlackout: false);

    public static IReadOnlyList<PalettePreset> BuiltInPresets { get; } =
    [
        MidnightEmber,
        VioletThread,
        Blackout,
        ConstellationCalibration,
        AlbumWarmSunset,
        AlbumCoolTeal,
        AlbumNearMono
    ];

    public static PalettePreset FromNameOrDefault(string? name, StyleId? styleHint = null)
    {
        if (!string.IsNullOrWhiteSpace(name))
        {
            string normalized = name.Trim().Replace("-", "", StringComparison.Ordinal).Replace("_", "", StringComparison.Ordinal);
            foreach (PalettePreset preset in BuiltInPresets)
            {
                if (string.Equals(preset.Name, normalized, StringComparison.OrdinalIgnoreCase))
                {
                    return preset;
                }
            }

            if (normalized.Equals("ember", StringComparison.OrdinalIgnoreCase) ||
                normalized.Equals("midnight", StringComparison.OrdinalIgnoreCase))
            {
                return MidnightEmber;
            }

            if (normalized.Equals("violet", StringComparison.OrdinalIgnoreCase) ||
                normalized.Equals("thread", StringComparison.OrdinalIgnoreCase) ||
                normalized.Equals("pink", StringComparison.OrdinalIgnoreCase))
            {
                return VioletThread;
            }

            if (normalized.Equals("calibration", StringComparison.OrdinalIgnoreCase))
            {
                return ConstellationCalibration;
            }

            if (normalized.Equals("warm", StringComparison.OrdinalIgnoreCase) ||
                normalized.Equals("sunset", StringComparison.OrdinalIgnoreCase))
            {
                return AlbumWarmSunset;
            }

            if (normalized.Equals("cool", StringComparison.OrdinalIgnoreCase) ||
                normalized.Equals("teal", StringComparison.OrdinalIgnoreCase))
            {
                return AlbumCoolTeal;
            }

            if (normalized.Equals("mono", StringComparison.OrdinalIgnoreCase) ||
                normalized.Equals("monochrome", StringComparison.OrdinalIgnoreCase))
            {
                return AlbumNearMono;
            }
        }

        return styleHint switch
        {
            StyleId.NativeDesign => VioletThread,
            StyleId.NativeDesignMoney => AlbumCoolTeal,
            _ => MidnightEmber
        };
    }
}

public enum SongSection
{
    Intro,
    Verse,
    PreChorus,
    Chorus,
    Bridge,
    Outro
}

public readonly record struct AudioFrameMetrics(
    float Bass,
    float Mid,
    float High,
    float Rms,
    float Beat,
    float BuildAmount,
    float DropIntensity,
    bool IsDropActive,
    SongSection Section,
    float SectionProgress,
    float Envelope,
    float Transient);

/// <summary>
/// Immutable downscaled BGRA album artwork snapshot passed to GPU backdrop shaders
/// (such as Constellation's liquid-glass flowing album background) with zero per-frame allocations.
/// </summary>
public sealed record AlbumArtworkFrame(
    ulong VersionId,
    int Width,
    int Height,
    byte[] BgraPixels);

public sealed record SceneFrameState(
    LyricDocument Document,
    double TimeSeconds,
    bool IsPaused,
    float WidthDip,
    float HeightDip,
    float DpiScale,
    float TextSizeScale,
    string FontFamilyName,
    PalettePreset Palette,
    bool ReducedMotion,
    uint DeterministicSeed,
    float AudioEnvelope = 0f,
    float AudioTransient = 0f,
    float Bass = 0f,
    float Mid = 0f,
    float High = 0f,
    float Rms = 0f,
    float Beat = 0f,
    float BuildAmount = 0f,
    float DropIntensity = 0f,
    bool IsDropActive = false,
    SongSection Section = SongSection.Verse,
    float SectionProgress = 0f,
    Afterlight.Core.Color.ScenePalette? ResolvedPalette = null,
    LookProfile? ActiveLook = null,
    QualityTier Quality = QualityTier.High,
    bool ReduceFlashing = false,
    float TextGlowIntensity = 0f,
    AlbumArtworkFrame? AlbumArtwork = null);
