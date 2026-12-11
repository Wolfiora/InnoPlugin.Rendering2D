using InnoEditor.Interactions;

namespace Inno.Plugin.Rendering2D.Tilemap;

/// <summary>
/// Places the editable Grid fields in cell projection order.
/// </summary>
[EditorInspector(typeof(Grid2D))]
public sealed class GridInspector : EditorInspector
{
    /// <inheritdoc/>
    protected override void BuildContent(
        EditorPanelContent content,
        EditorInspectorTarget target,
        EditorContext context
    ) {
        content.AddPropertyRow(nameof(Grid2D.cellSize));
        content.AddPropertyRow(nameof(Grid2D.cellGap));
        content.AddPropertyRow(nameof(Grid2D.layout));
        content.AddPropertyRow(nameof(Grid2D.swizzle));
    }
}

/// <summary>
/// Shows the Tilemap's display properties; cell editing is owned by the Scene brush.
/// </summary>
[EditorInspector(typeof(Tilemap2D))]
public sealed class TilemapInspector : EditorInspector
{
    /// <inheritdoc/>
    protected override void BuildContent(
        EditorPanelContent content,
        EditorInspectorTarget target,
        EditorContext context
    ) {
        content.AddPropertyRow(nameof(Tilemap2D.animationFrameRate));
        content.AddPropertyRow(nameof(Tilemap2D.color));
        content.AddPropertyRow(nameof(Tilemap2D.tileAnchor));
    }
}

/// <summary>
/// Places material, rendering, mask and sort controls on the Tilemap Renderer.
/// </summary>
[EditorInspector(typeof(TilemapRenderer2D))]
public sealed class TilemapRendererInspector : EditorInspector
{
    /// <inheritdoc/>
    protected override void BuildContent(
        EditorPanelContent content,
        EditorInspectorTarget target,
        EditorContext context
    ) {
        content.AddPropertyRow(nameof(TilemapRenderer2D.sortOrder));
        content.AddPropertyRow(nameof(TilemapRenderer2D.mode));
        content.AddPropertyRow(nameof(TilemapRenderer2D.material));
        content.AddPropertyRow(nameof(TilemapRenderer2D.sortingLayer));
        content.AddPropertyRow(nameof(TilemapRenderer2D.orderInLayer));
        content.AddPropertyRow(nameof(TilemapRenderer2D.maskInteraction));
    }
}
