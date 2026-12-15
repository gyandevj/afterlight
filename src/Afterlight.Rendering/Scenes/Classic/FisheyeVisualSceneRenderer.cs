using Afterlight.Core;
using Afterlight.Rendering.Icons;
using Afterlight.Rendering.Text;
using Vortice.Direct2D1;
using Vortice.DirectWrite;
using Vortice.WIC;

namespace Afterlight.Rendering.Scenes.Classic;

/// <summary>
/// S4 Fisheye Visual (Bible S4):
/// Curved glass-sphere lens with 16-22% Syne hero focus word and Fluent 3D / ColorEmoji / CuteVector icons.
/// </summary>
public sealed class FisheyeVisualSceneRenderer : ISceneRenderer, IDisposable
{
    private readonly FisheyeLensCore _core = new();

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

    public StyleId StyleId => StyleId.FisheyeVisual;
    public string DisplayName => "Fisheye Visual";
    public string FamilyName => "Classic";
    public string Description => "Curved glass-sphere lens with dramatic hero swell and 3D icons.";
    public bool PreservesCuratedPalette => false;
    public LookProfile? DefaultLookProfile => LookProfile.ForStyle(StyleId.FisheyeVisual);

    public void Render(
        ID2D1DeviceContext context,
        IDWriteFactory writeFactory,
        TextLayoutCache textCache,
        in SceneFrameState state)
    {
        _core.Render(context, textCache, in state, StyleId.FisheyeVisual, showIcons: true);
    }

    public void Dispose() => _core.Dispose();
}
