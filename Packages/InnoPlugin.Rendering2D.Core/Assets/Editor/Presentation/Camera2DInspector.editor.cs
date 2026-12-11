using InnoEditor.Interactions;

namespace Inno.Plugin.Rendering2D.Core;

/// <summary>
/// Displays the active projection, output and background properties of a 2D camera.
/// </summary>
[EditorInspector(typeof(Camera2D))]
public sealed class Camera2DInspector : EditorInspector
{
    /// <inheritdoc/>
    protected override void BuildContent(
        EditorPanelContent content,
        EditorInspectorTarget target,
        EditorContext context
    ) {
        content.AddPropertyRow(nameof(Camera2D.orthographicSize));
        content.AddPropertyRow(nameof(Camera2D.output));
        content.AddPropertyRow(nameof(Camera2D.priority));
        content.AddPropertyRow(nameof(Camera2D.background));
    }
}
