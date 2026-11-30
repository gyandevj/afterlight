using Afterlight.Core;
using Afterlight.Rendering.Text;
using Vortice.Direct2D1;
using Vortice.DirectWrite;

namespace Afterlight.Rendering.Scenes.Classic;

/// <summary>
/// Fisheye Visual scene renderer (<see cref="StyleId.FisheyeVisual"/>):
/// Applies the moving convex optical lens to word-and-symbol groups.
/// Each semantic icon shares the baseline, apparent depth, and perspective of its word,
/// with icon space pre-reserved before the transition so neighboring terms never jump when an icon appears.
/// </summary>
public sealed class FisheyeVisualSceneRenderer : ISceneRenderer
{
    public StyleId StyleId => StyleId.FisheyeVisual;
    public string DisplayName => "Fisheye Visual";
    public string FamilyName => "Classic";
    public string Description => "Applies the moving convex lens to word-and-symbol lockups with pre-reserved icon geometry.";
    public bool PreservesCuratedPalette => false;

    public void Render(
        ID2D1DeviceContext context,
        IDWriteFactory writeFactory,
        TextLayoutCache textCache,
        in SceneFrameState state)
    {
        FisheyeSceneRenderer.RenderLensStack(context, textCache, in state, includeIcons: true);
    }
}
