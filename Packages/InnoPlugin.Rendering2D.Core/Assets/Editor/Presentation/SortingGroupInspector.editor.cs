using InnoEditor.Interactions;

namespace Inno.Plugin.Rendering2D.Core;

/// <summary>
/// Displays the sorting group's layer, order and hierarchy controls.
/// </summary>
[EditorInspector(typeof(SortingGroup2D))]
public sealed class SortingGroupInspector : EditorInspector
{
    /// <inheritdoc/>
    protected override void BuildContent(
        EditorPanelContent content,
        EditorInspectorTarget target,
        EditorContext context
    ) {
        content.AddPropertyRow(nameof(SortingGroup2D.sortingLayer));
        content.AddPropertyRow(nameof(SortingGroup2D.orderInLayer));
        content.AddPropertyRow(nameof(SortingGroup2D.sortAtRoot));
    }
}

[EditorPropertyDrawer(typeof(SortingGroup2D), nameof(SortingGroup2D.sortingLayer))]
internal sealed class SortingGroupLayerDrawer(EditorContext context) : SortingLayerDrawer(context);
