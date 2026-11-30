using Afterlight.Core;

namespace Afterlight.Rendering.Scenes.NativeThread;

/// <summary>
/// Curated palette constants for the Native Design message-thread lyric scene,
/// calibrated directly against <c>snapgram.io_yy54ppdsj2zr.mp4</c> reference frames.
/// Native Design preserves these curated colors across general lyric palette changes.
/// </summary>
internal static class NativeThreadPalette
{
    // Incoming dark amber / tobacco bubble
    public static readonly RgbaColor IncomingFillTop = RgbaColor.FromHex("#311E13");
    public static readonly RgbaColor IncomingFillBottom = RgbaColor.FromHex("#2A190F");
    public static readonly RgbaColor IncomingBorderRest = RgbaColor.FromHex("#4E3422", 0.36f);
    public static readonly RgbaColor IncomingBorderActive = RgbaColor.FromHex("#9A7B5C", 0.42f);
    public static readonly RgbaColor IncomingTextSettled = RgbaColor.FromHex("#EDE0C6");
    public static readonly RgbaColor IncomingTextActive = RgbaColor.FromHex("#F6ECD6");

    // Outgoing muted cool periwinkle-slate bubble
    public static readonly RgbaColor OutgoingFillTop = RgbaColor.FromHex("#7482B6");
    public static readonly RgbaColor OutgoingFillBottom = RgbaColor.FromHex("#6B78A6");
    public static readonly RgbaColor OutgoingBorderRest = RgbaColor.FromHex("#9BA8D8", 0.28f);
    public static readonly RgbaColor OutgoingBorderActive = RgbaColor.FromHex("#BDC8F0", 0.40f);
    public static readonly RgbaColor OutgoingTextSettled = RgbaColor.FromHex("#EEF1FA");
    public static readonly RgbaColor OutgoingTextActive = RgbaColor.FromHex("#FAFCFF");

    // Integrated LocationMap card — upper schematic twilight vector map
    public static readonly RgbaColor MapWaterDeep = RgbaColor.FromHex("#181626");
    public static readonly RgbaColor MapWaterShallow = RgbaColor.FromHex("#1F1D30");
    public static readonly RgbaColor MapLandBase = RgbaColor.FromHex("#29233A");
    public static readonly RgbaColor MapLandElevated = RgbaColor.FromHex("#312B45");
    public static readonly RgbaColor MapBlockDark = RgbaColor.FromHex("#221D31");
    public static readonly RgbaColor MapBlockLight = RgbaColor.FromHex("#362F4B");
    public static readonly RgbaColor MapShoreline = RgbaColor.FromHex("#433C5E", 0.65f);
    public static readonly RgbaColor MapMinorStreet = RgbaColor.FromHex("#474063", 0.52f);
    public static readonly RgbaColor MapContourArc = RgbaColor.FromHex("#626894", 0.22f);
    public static readonly RgbaColor MapArterialCasing = RgbaColor.FromHex("#594A38");
    public static readonly RgbaColor MapArterialFill = RgbaColor.FromHex("#7C684F");
    public static readonly RgbaColor MapArterialHighlight = RgbaColor.FromHex("#9A8366", 0.55f);

    // Map pin badge & subtle ground pulse ring
    public static readonly RgbaColor MapPinPulse = RgbaColor.FromHex("#7DA4D8");
    public static readonly RgbaColor MapPinShadow = RgbaColor.FromHex("#090810", 0.56f);
    public static readonly RgbaColor MapPinFillTop = RgbaColor.FromHex("#86ACE0");
    public static readonly RgbaColor MapPinFillBottom = RgbaColor.FromHex("#6C91C4");
    public static readonly RgbaColor MapPinRim = RgbaColor.FromHex("#C6DAF7", 0.62f);
    public static readonly RgbaColor MapPinGlyph = RgbaColor.FromHex("#F2E5CA");

    // Attachment card lower footer & AbstractCard header
    public static readonly RgbaColor CardFooterFill = RgbaColor.FromHex("#2A190F");
    public static readonly RgbaColor CardSeamLine = RgbaColor.FromHex("#432B1D", 0.72f);
    public static readonly RgbaColor CardOuterBorder = RgbaColor.FromHex("#4E3422", 0.42f);
    public static readonly RgbaColor CardLyricSettled = RgbaColor.FromHex("#F0E4CA");
    public static readonly RgbaColor CardLyricActive = RgbaColor.FromHex("#FAF0DC");
    public static readonly RgbaColor CardCaptionText = RgbaColor.FromHex("#9E8864");
    public static readonly RgbaColor CardCaptionIcon = RgbaColor.FromHex("#A8916C");

    // AbstractCard (non-location audio/geometric attachment)
    public static readonly RgbaColor AbstractHeaderTop = RgbaColor.FromHex("#262038");
    public static readonly RgbaColor AbstractHeaderBottom = RgbaColor.FromHex("#1D182B");
    public static readonly RgbaColor AbstractWavePrimary = RgbaColor.FromHex("#8A96CC", 0.85f);
    public static readonly RgbaColor AbstractWaveMuted = RgbaColor.FromHex("#596089", 0.45f);
    public static readonly RgbaColor AbstractAccentRing = RgbaColor.FromHex("#C59B76", 0.32f);
}
