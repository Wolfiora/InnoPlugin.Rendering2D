using InnoEditor.Assets;

namespace Inno.Plugin.Rendering2D;

/// <summary>
/// Applies Scene tool vertex drags to the detached polygon owner.
/// </summary>
[ElementEditor(typeof(Light2D))]
[ElementEditor(typeof(ShadowCaster2D))]
public sealed class PolygonSceneTool2D : IElementEditor
{
    /// <inheritdoc/>
    public bool presentsInspector => false;

    /// <inheritdoc/>
    public AssetEditorPage Edit(
        AssetEditorFrame frame,
        object element
    ) {
        bool moved = !frame.readOnly && SceneTools2D.MoveVertex(frame.input, element);
        return new AssetEditorPage([], moved ? frame.EncodeElement(element) : null);
    }
}
