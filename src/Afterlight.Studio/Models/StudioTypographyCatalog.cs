using System.Windows.Media;
using Afterlight.Core;

namespace Afterlight.Studio.Models;

public sealed record TypographyPersonalitySlot(
    string SlotId,
    string ReferenceName,
    string RoleDescription,
    string ResolvedWindowsFamily,
    bool IsFallbackFace);

public sealed record StyleCatalogMetadata(
    StyleId StyleId,
    string DisplayName,
    string FamilyName,
    string ShortDescription,
    bool PreservesCuratedPalette,
    double ThumbnailSampleTimeSeconds,
    string ThumbnailPalettePreset);

/// <summary>
/// Resolves the 7 reference typeface personalities against real installed Windows system fonts
/// (reporting the exact face in use) and provides complete metadata for all 13 lyric styles.
/// </summary>
public static class StudioTypographyCatalog
{
    private static IReadOnlyList<TypographyPersonalitySlot>? _cachedSlots;

    public static IReadOnlyList<TypographyPersonalitySlot> GetTypographySlots()
    {
        if (_cachedSlots is not null)
        {
            return _cachedSlots;
        }

        HashSet<string> installed = new(StringComparer.OrdinalIgnoreCase);
        try
        {
            foreach (FontFamily fam in Fonts.SystemFontFamilies)
            {
                if (!string.IsNullOrWhiteSpace(fam.Source))
                {
                    installed.Add(fam.Source.Trim());
                }
                foreach (string localName in fam.FamilyNames.Values)
                {
                    if (!string.IsNullOrWhiteSpace(localName))
                    {
                        installed.Add(localName.Trim());
                    }
                }
            }
        }
        catch
        {
            // Fallback gracefully if font enumeration fails in a headless session.
        }

        _cachedSlots =
        [
            ResolveSlot(
                installed,
                slotId: "modern-sans",
                referenceName: "SF Pro",
                role: "Crisp neo-grotesque UI sans",
                candidates: ["Segoe UI Variable Text", "Segoe UI Variable Display", "Segoe UI"]),
            ResolveSlot(
                installed,
                slotId: "rounded-sans",
                referenceName: "SF Rounded",
                role: "Warm friendly rounded sans",
                candidates: ["Nunito", "Arial Rounded MT Bold", "Segoe Print", "Trebuchet MS", "Segoe UI"]),
            ResolveSlot(
                installed,
                slotId: "editorial-serif",
                referenceName: "New York",
                role: "Literary high-legibility serif",
                candidates: ["Source Serif 4", "Sitka Text", "Georgia", "Cambria"]),
            ResolveSlot(
                installed,
                slotId: "neutral-grotesk",
                referenceName: "Helvetica Neue",
                role: "Neutral Swiss grotesk",
                candidates: ["Arial", "Segoe UI"]),
            ResolveSlot(
                installed,
                slotId: "humanist-sans",
                referenceName: "Avenir Next",
                role: "Balanced geometric-humanist sans",
                candidates: ["Lato", "Candara", "Calibri", "Corbel", "Segoe UI"]),
            ResolveSlot(
                installed,
                slotId: "geometric-sans",
                referenceName: "Futura",
                role: "Pure geometric display sans",
                candidates: ["Jost", "Century Gothic", "Bahnschrift", "Trebuchet MS", "Segoe UI"]),
            ResolveSlot(
                installed,
                slotId: "high-contrast-serif",
                referenceName: "Didot",
                role: "High-contrast modern editorial serif",
                candidates: ["Bodoni Moda", "Bodoni MT", "Didot", "Constantia", "Palatino Linotype", "Georgia"]),
        ];

        return _cachedSlots;
    }

    public static TypographyPersonalitySlot MatchSlotOrDefault(string? savedFamilyName)
    {
        IReadOnlyList<TypographyPersonalitySlot> slots = GetTypographySlots();
        if (!string.IsNullOrWhiteSpace(savedFamilyName))
        {
            string trimmed = savedFamilyName.Trim();
            foreach (TypographyPersonalitySlot s in slots)
            {
                if (string.Equals(s.ResolvedWindowsFamily, trimmed, StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(s.ReferenceName, trimmed, StringComparison.OrdinalIgnoreCase) ||
                    trimmed.Contains(s.ResolvedWindowsFamily, StringComparison.OrdinalIgnoreCase) ||
                    s.ResolvedWindowsFamily.Contains(trimmed, StringComparison.OrdinalIgnoreCase))
                {
                    return s;
                }
            }
        }
        return slots[0];
    }

    public static string ResolveEditorialTitleFontFamily()
    {
        IReadOnlyList<TypographyPersonalitySlot> slots = GetTypographySlots();
        return slots.FirstOrDefault(s => s.SlotId == "editorial-serif")?.ResolvedWindowsFamily ?? "Georgia";
    }

    public static IReadOnlyList<StyleCatalogMetadata> AllStyleMetadata { get; } =
    [
        new(StyleId.Ship, "Ship", "Classic",
            "Asymmetric wall of recent words yawing gently in shallow 3D with occasional accent strips.",
            PreservesCuratedPalette: false, ThumbnailSampleTimeSeconds: 5.9, ThumbnailPalettePreset: "MidnightEmber"),
        new(StyleId.Fisheye, "Fisheye", "Classic",
            "Tight vertical triad where the active word swells beneath a smooth optical lens.",
            PreservesCuratedPalette: false, ThumbnailSampleTimeSeconds: 5.9, ThumbnailPalettePreset: "MidnightEmber"),
        new(StyleId.Visual, "Visual", "Classic",
            "Restrained centered stack pairing concrete nouns and actions with crisp vector glyphs.",
            PreservesCuratedPalette: false, ThumbnailSampleTimeSeconds: 5.9, ThumbnailPalettePreset: "MidnightEmber"),
        new(StyleId.FisheyeVisual, "Fisheye Visual", "Classic",
            "Moving convex lens over paired word-and-symbol groups with pre-reserved spacing.",
            PreservesCuratedPalette: false, ThumbnailSampleTimeSeconds: 5.9, ThumbnailPalettePreset: "MidnightEmber"),
        new(StyleId.Codestyle, "Codestyle", "Classic",
            "Syntax-highlighted lyric pseudo-code with grapheme cues and a blinking red caret.",
            PreservesCuratedPalette: false, ThumbnailSampleTimeSeconds: 5.2, ThumbnailPalettePreset: "MidnightEmber"),
        new(StyleId.CodestyleVisual, "Codestyle Visual", "Classic",
            "Syntax-highlighted code timing paired with contextual gutter glyphs.",
            PreservesCuratedPalette: false, ThumbnailSampleTimeSeconds: 5.2, ThumbnailPalettePreset: "MidnightEmber"),
        new(StyleId.Branches, "Branches", "Classic",
            "Organic central trunk growing alternating branches, nodes, and lyric labels in time.",
            PreservesCuratedPalette: false, ThumbnailSampleTimeSeconds: 5.9, ThumbnailPalettePreset: "MidnightEmber"),
        new(StyleId.Web, "Web", "Classic",
            "Radial hub, spokes, and sparse arcs lighting readable endpoints across open space.",
            PreservesCuratedPalette: false, ThumbnailSampleTimeSeconds: 5.9, ThumbnailPalettePreset: "MidnightEmber"),
        new(StyleId.Constellation, "Constellation", "Classic",
            "Words chart an irregular star path across open black with a rose-haloed active star.",
            PreservesCuratedPalette: false, ThumbnailSampleTimeSeconds: 5.9, ThumbnailPalettePreset: "MidnightEmber"),
        new(StyleId.ActionCrimeThriller, "Action Crime Thriller", "Flagship",
            "Noir-tactical thriller title sequence with 8 rotating dossier shots, target reticles, kinetic brackets, and flash-safe drop slams.",
            PreservesCuratedPalette: false, ThumbnailSampleTimeSeconds: 45.2, ThumbnailPalettePreset: "MidnightEmber"),
        new(StyleId.NativeDesign, "Native Design", "Native Design",
            "Floating message thread with word-timed bubbles, outgoing tail, and SF vector map card.",
            PreservesCuratedPalette: true, ThumbnailSampleTimeSeconds: 10.8, ThumbnailPalettePreset: "VioletThread"),
        new(StyleId.NativeDesignMoney, "Native Design Money", "Native Design",
            "Fictional wallet ledger where each timed lyric settles beside monograms and sample amounts.",
            PreservesCuratedPalette: true, ThumbnailSampleTimeSeconds: 14.8, ThumbnailPalettePreset: "VioletThread"),
        new(StyleId.NativeDesignMap, "Native Design Map", "Native Design",
            "Illustrated San Francisco route easing smoothly between pins and upright lyric callouts.",
            PreservesCuratedPalette: true, ThumbnailSampleTimeSeconds: 10.8, ThumbnailPalettePreset: "VioletThread"),
        new(StyleId.NativeDesignNotifications, "Native Design Notifications", "Native Design",
            "Translucent system-inspired notification cards stacking with compact headers and widgets.",
            PreservesCuratedPalette: true, ThumbnailSampleTimeSeconds: 14.8, ThumbnailPalettePreset: "VioletThread"),
    ];

    public static StyleCatalogMetadata GetMetadata(StyleId id) =>
        AllStyleMetadata.FirstOrDefault(m => m.StyleId == id) ?? AllStyleMetadata[8];

    private static TypographyPersonalitySlot ResolveSlot(
        HashSet<string> installed,
        string slotId,
        string referenceName,
        string role,
        string[] candidates)
    {
        for (int i = 0; i < candidates.Length; i++)
        {
            if (installed.Count == 0 || installed.Contains(candidates[i]))
            {
                return new TypographyPersonalitySlot(
                    SlotId: slotId,
                    ReferenceName: referenceName,
                    RoleDescription: role,
                    ResolvedWindowsFamily: candidates[i],
                    IsFallbackFace: i > 0);
            }
        }

        return new TypographyPersonalitySlot(
            SlotId: slotId,
            ReferenceName: referenceName,
            RoleDescription: role,
            ResolvedWindowsFamily: candidates[^1],
            IsFallbackFace: true);
    }
}
