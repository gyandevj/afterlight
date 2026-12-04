using Afterlight.Core;
using Afterlight.Rendering.Icons;
using Afterlight.Rendering.Text;
using Vortice.Direct2D1;
using Vortice.DirectWrite;
using Vortice.WIC;

namespace Afterlight.Rendering.Scenes.Classic;

/// <summary>
/// S6 Codestyle Visual scene renderer (<see cref="StyleId.CodestyleVisual"/>):
/// S5 Codestyle inside a floating frosted obsidian glass frame with 1 px specular edge,
/// reactive dual-blob OKLCH aurora backdrop, Fluent 3D icon gutter, and inline token hint chips.
/// </summary>
public sealed class CodestyleVisualSceneRenderer : ISceneRenderer, IDisposable
{
    private readonly CodestyleSceneCore _core = new();

    public IconVisualStyle IconStyle
    {
        get => _core.IconStyle;
        set => _core.IconStyle = value;
    }

    public IWICImagingFactory? WicFactory
    {
        get => _core.WicFactory;
        set => _core.WicFactory = value;
    }

    public StyleId StyleId => StyleId.CodestyleVisual;
    public string DisplayName => "Codestyle Visual";
    public string FamilyName => "Classic";
    public string Description => "Floating frosted code frame over reactive aurora with Fluent 3D icon gutter and inline hint chips.";
    public bool PreservesCuratedPalette => false;
    public LookProfile? DefaultLookProfile => LookProfile.ForStyle(StyleId.CodestyleVisual);

    public void Render(
        ID2D1DeviceContext context,
        IDWriteFactory writeFactory,
        TextLayoutCache textCache,
        in SceneFrameState state)
    {
        _core.Render(context, textCache, in state, StyleId.CodestyleVisual, visualMode: true);
    }

    public void Dispose() => _core.Dispose();
}
