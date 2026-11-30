using Afterlight.Core;

namespace Afterlight.Rendering.Text;

public readonly record struct StyleFontPairing(string DisplayFamily, string TextFamily, string AccentFamily);

/// <summary>
/// Bible B4 per-style Display / Text / Accent font pairings using the bundled OFL font pack.
/// </summary>
public static class StyleFontPairings
{
    public static StyleFontPairing GetPairing(StyleId style) => style switch
    {
        StyleId.Constellation => new("Inter Tight", "Inter Tight", "Instrument Serif"),
        StyleId.Visual => new("Bricolage Grotesque", "Nunito", "Nunito"),
        StyleId.Fisheye or StyleId.FisheyeVisual => new("Syne", "Inter Tight", "Inter Tight"),
        StyleId.Codestyle or StyleId.CodestyleVisual => new("JetBrains Mono", "JetBrains Mono", "Space Grotesk"),
        StyleId.Branches => new("Fraunces", "Inter Tight", "Fraunces"),
        StyleId.Ship => new("Anton", "Inter Tight", "Playfair Display"),
        StyleId.Web => new("Instrument Serif", "Inter Tight", "Instrument Serif"),
        StyleId.NativeDesign => new("Inter", "Inter", "Inter"),
        StyleId.NativeDesignMoney => new("Space Grotesk", "Inter", "Space Grotesk"),
        _ => new("Inter Tight", "Inter Tight", "Instrument Serif")
    };
}
