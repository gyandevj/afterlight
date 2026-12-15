using Afterlight.Core;
using Afterlight.Rendering.Text;
using Vortice.Direct2D1;
using Vortice.DirectWrite;

namespace Afterlight.Rendering.Scenes.Classic;

/// <summary>
/// S2 Fisheye scene renderer (<see cref="StyleId.Fisheye"/>):
/// Glass-sphere optical lens with Syne 800 hero word (15-22% display height), steep curved C-arc
/// neighbor falloff, barrel distortion, rim chromatic aberration, P0 ghost context, and drop rim flare.
/// </summary>
public sealed class FisheyeSceneRenderer : ISceneRenderer, IDisposable
{
    private readonly FisheyeLensCore _core = new();

    public StyleId StyleId => StyleId.Fisheye;
    public string DisplayName => "Fisheye";
    public string FamilyName => "Classic";
    public string Description => "Glass-sphere optical lens magnifying the focus word while neighbors curve and taper along a spherical arc.";
    public bool PreservesCuratedPalette => false;
    public LookProfile? DefaultLookProfile => LookProfile.ForStyle(StyleId.Fisheye);

    public void Render(
        ID2D1DeviceContext context,
        IDWriteFactory writeFactory,
        TextLayoutCache textCache,
        in SceneFrameState state)
    {
        _core.Render(context, textCache, in state, StyleId.Fisheye, showIcons: false);
    }

    public void Dispose() => _core.Dispose();
}
