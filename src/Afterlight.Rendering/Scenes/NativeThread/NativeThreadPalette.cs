using Afterlight.Core;

namespace Afterlight.Rendering.Scenes.NativeThread;

/// <summary>
/// Bible §S11 curated palette constants for <see cref="StyleId.NativeDesign"/> (Iteration 2 calibrated):
/// pure <c>#000000</c> background, dark charcoal-plum incoming bubbles (<c>#26252A</c>),
/// rich deepened periwinkle outgoing gradient (<c>#5D75F7</c> → <c>#2B50DC</c>) for &gt; 6:1 crisp ink contrast,
/// high-legibility unsung words (<c>#B2B6C4</c> / <c>#DCE6FF</c>), warm lead cream (<c>#FFF8EB</c>),
/// and secondary metadata (<c>#8E8E93</c>).
/// </summary>
internal static class NativeThreadPalette
{
    // Incoming dark charcoal-plum bubble (Bible §S11: #26252A)
    public static readonly RgbaColor IncomingFillTop = RgbaColor.FromHex("#2E2D36");
    public static readonly RgbaColor IncomingFillBottom = RgbaColor.FromHex("#24232A");
    public static readonly RgbaColor IncomingBorderRest = RgbaColor.FromHex("#454454", 0.78f);
    public static readonly RgbaColor IncomingBorderActive = RgbaColor.FromHex("#7B82B2", 0.90f);
    public static readonly RgbaColor IncomingTopHighlight = RgbaColor.FromHex("#FFFFFF", 0.14f);
    public static readonly RgbaColor IncomingTextFuture = RgbaColor.FromHex("#B2B6C4");
    public static readonly RgbaColor IncomingTextSettled = RgbaColor.FromHex("#F2F2F7");
    public static readonly RgbaColor IncomingTextActive = RgbaColor.FromHex("#FFF8EB");

    // Outgoing vibrant periwinkle gradient (calibrated for >6:1 white & >4.6:1 unsung lavender contrast!)
    public static readonly RgbaColor OutgoingFillTop = RgbaColor.FromHex("#5D75F7");
    public static readonly RgbaColor OutgoingFillBottom = RgbaColor.FromHex("#2B50DC");
    public static readonly RgbaColor OutgoingBorderRest = RgbaColor.FromHex("#9AB0FF", 0.55f);
    public static readonly RgbaColor OutgoingBorderActive = RgbaColor.FromHex("#D6E0FF", 0.82f);
    public static readonly RgbaColor OutgoingTopHighlight = RgbaColor.FromHex("#FFFFFF", 0.28f);
    public static readonly RgbaColor OutgoingTextFuture = RgbaColor.FromHex("#DCE6FF");
    public static readonly RgbaColor OutgoingTextSettled = RgbaColor.FromHex("#F4F7FF");
    public static readonly RgbaColor OutgoingTextActive = RgbaColor.FromHex("#FFFFFF");

    // Backing-vocal cool blue-gray reply accent
    public static readonly RgbaColor BackingTextSettled = RgbaColor.FromHex("#E2EBFF");
    public static readonly RgbaColor BackingTextActive = RgbaColor.FromHex("#FFFFFF");

    // Metadata / timestamps / receipts (Bible §S11: #8E8E93)
    public static readonly RgbaColor SecondaryMeta = RgbaColor.FromHex("#9898A2");
    public static readonly RgbaColor HeaderSurface = RgbaColor.FromHex("#15161F");
    public static readonly RgbaColor HeaderBorder = RgbaColor.FromHex("#35384D", 0.88f);
    public static readonly RgbaColor LiveDotGreen = RgbaColor.FromHex("#2FE07A");

    // Reaction tapback pills (bold, luminous, readable at 160x90)
    public static readonly RgbaColor ReactionPillBg = RgbaColor.FromHex("#1F2130");
    public static readonly RgbaColor ReactionPillBorder = RgbaColor.FromHex("#626A94", 0.95f);
    public static readonly RgbaColor ReactionHeart = RgbaColor.FromHex("#FF527C");
    public static readonly RgbaColor ReactionSpark = RgbaColor.FromHex("#FFC052");
    public static readonly RgbaColor ReactionPeriwinkle = RgbaColor.FromHex("#8EA4FF");

    // Rich card / payment sheet / game card surfaces
    public static readonly RgbaColor SheetSurface = RgbaColor.FromHex("#131520");
    public static readonly RgbaColor SheetInnerCard = RgbaColor.FromHex("#1C2030");
    public static readonly RgbaColor SheetBorder = RgbaColor.FromHex("#495178", 0.90f);
    public static readonly RgbaColor ConfirmGreen = RgbaColor.FromHex("#2FE07A");

    // Integrated LocationMap card — dark twilight vector map + dark charcoal footer
    public static readonly RgbaColor MapWaterDeep = RgbaColor.FromHex("#0F1322");
    public static readonly RgbaColor MapWaterShallow = RgbaColor.FromHex("#171D34");
    public static readonly RgbaColor MapLandBase = RgbaColor.FromHex("#22253A");
    public static readonly RgbaColor MapLandElevated = RgbaColor.FromHex("#2A2E48");
    public static readonly RgbaColor MapBlockDark = RgbaColor.FromHex("#1A1D2F");
    public static readonly RgbaColor MapBlockLight = RgbaColor.FromHex("#2F3452");
    public static readonly RgbaColor MapShoreline = RgbaColor.FromHex("#4A537C", 0.65f);
    public static readonly RgbaColor MapMinorStreet = RgbaColor.FromHex("#47507A", 0.50f);
    public static readonly RgbaColor MapContourArc = RgbaColor.FromHex("#6B78B2", 0.24f);
    public static readonly RgbaColor MapArterialCasing = RgbaColor.FromHex("#5C482E");
    public static readonly RgbaColor MapArterialFill = RgbaColor.FromHex("#92744B");
    public static readonly RgbaColor MapArterialHighlight = RgbaColor.FromHex("#B59668", 0.58f);

    public static readonly RgbaColor MapPinPulse = RgbaColor.FromHex("#7B93FF");
    public static readonly RgbaColor MapPinShadow = RgbaColor.FromHex("#06070E", 0.62f);
    public static readonly RgbaColor MapPinFillTop = RgbaColor.FromHex("#8CA4FF");
    public static readonly RgbaColor MapPinFillBottom = RgbaColor.FromHex("#3F6BF5");
    public static readonly RgbaColor MapPinRim = RgbaColor.FromHex("#DCE6FF", 0.72f);
    public static readonly RgbaColor MapPinGlyph = RgbaColor.FromHex("#FFFFFF");

    // Attachment card lower footer
    public static readonly RgbaColor CardFooterFill = RgbaColor.FromHex("#1D1D26");
    public static readonly RgbaColor CardSeamLine = RgbaColor.FromHex("#3C3F56", 0.90f);
    public static readonly RgbaColor CardOuterBorder = RgbaColor.FromHex("#4F5472", 0.85f);
    public static readonly RgbaColor CardLyricSettled = RgbaColor.FromHex("#F2F2F7");
    public static readonly RgbaColor CardLyricActive = RgbaColor.FromHex("#FFF8EB");
    public static readonly RgbaColor CardCaptionText = RgbaColor.FromHex("#A4A8BA");
    public static readonly RgbaColor CardCaptionIcon = RgbaColor.FromHex("#8BA2FF");

    // AbstractCard (non-location audio/geometric attachment)
    public static readonly RgbaColor AbstractHeaderTop = RgbaColor.FromHex("#22253A");
    public static readonly RgbaColor AbstractHeaderBottom = RgbaColor.FromHex("#171928");
    public static readonly RgbaColor AbstractWavePrimary = RgbaColor.FromHex("#7B93FF", 0.90f);
    public static readonly RgbaColor AbstractWaveMuted = RgbaColor.FromHex("#4C547A", 0.45f);
    public static readonly RgbaColor AbstractAccentRing = RgbaColor.FromHex("#7B93FF", 0.36f);
}
