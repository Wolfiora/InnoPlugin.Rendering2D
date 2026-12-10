using InnoEditor.Interactions;
using InnoEditor.Scene;

namespace Inno.Plugin.Rendering2D.Lighting;

/// <summary>
/// Edits the selected Shadow Caster 2D polygon in Scene 2D.
/// </summary>
[EditorSceneTool("inno.rendering2d.lighting.shadow-outline", "Edit Shadow Outline", "inno.rendering2d.core.scene")]
public sealed class ShadowOutlineTool : IEditorSceneTool
{
    private readonly SceneEdits m_sceneEdits;

    /// <summary>
    /// Creates the tool using shared scene edits.
    /// </summary>
    /// <param name="sceneEdits">
    /// The current workspace's scene editing service.
    /// </param>
    public ShadowOutlineTool(SceneEdits sceneEdits)
    {
        m_sceneEdits = sceneEdits;
    }

    /// <inheritdoc/>
    public IEditorSceneToolSession Open(EditorSceneToolContext context)
        => new ShapeToolSession<ShadowCaster2D>(
            context.viewport,
            m_sceneEdits,
            nameof(ShadowCaster2D.shape),
            "Edit Shadow Outline",
            static caster => caster.shape
        );
}
