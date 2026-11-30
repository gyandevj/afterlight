using Afterlight.Core;
using Afterlight.Rendering.Text;
using Vortice.Direct2D1;
using Vortice.DirectWrite;

namespace Afterlight.Rendering;

public interface ISceneRenderer
{
    StyleId StyleId { get; }
    string DisplayName { get; }
    string FamilyName { get; }
    string Description { get; }
    bool PreservesCuratedPalette { get; }
    LookProfile? DefaultLookProfile => null;

    void Render(
        ID2D1DeviceContext context,
        IDWriteFactory writeFactory,
        TextLayoutCache textCache,
        in SceneFrameState state);
}
