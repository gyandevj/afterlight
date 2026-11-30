using Afterlight.Core;
using Afterlight.Rendering.Text;
using Vortice.Direct2D1;
using Vortice.DirectWrite;

namespace Afterlight.Rendering.Scenes.Classic;

/// <summary>
/// Codestyle Visual scene renderer (<see cref="StyleId.CodestyleVisual"/>):
/// Retains the monospace pseudo-code layout, grapheme timing, and blinking red caret of <see cref="CodestyleSceneRenderer"/>,
/// and aligns contextual vector glyphs beside selected rows inside a narrow left gutter.
/// Keeps caret, indentation, and syntax legible even at the smallest text setting.
/// </summary>
public sealed class CodestyleVisualSceneRenderer : ISceneRenderer
{
    public StyleId StyleId => StyleId.CodestyleVisual;
    public string DisplayName => "Codestyle Visual";
    public string FamilyName => "Classic";
    public string Description => "Monospace pseudo-code with contextual semantic glyphs aligned to a narrow left gutter.";
    public bool PreservesCuratedPalette => false;

    public void Render(
        ID2D1DeviceContext context,
        IDWriteFactory writeFactory,
        TextLayoutCache textCache,
        in SceneFrameState state)
    {
        CodestyleSceneRenderer.RenderCodeBlock(context, textCache, in state, showVisualGutter: true);
    }
}
