using Afterlight.Core;

namespace Afterlight.Rendering;

/// <summary>
/// Optional interface for adaptive scenes (such as <see cref="StyleId.Mixed"/>) whose
/// <see cref="LookProfile"/> changes dynamically over time and interpolates smoothly
/// across style transitions in <see cref="StageCompositor"/>.
/// </summary>
public interface IDynamicLookSceneRenderer
{
    LookProfile? ResolveLookProfile(in SceneFrameState state);

    /// <summary>
    /// Optionally returns a dynamically re-seeded and transition-interpolated
    /// <see cref="PalettePreset"/> for the perimeter light layer so perimeter color harmony
    /// shifts seamlessly alongside section/style transitions.
    /// </summary>
    PalettePreset? ResolvePerimeterPalette(in SceneFrameState state) => null;
}
