using InnoEditor.Interactions;
using InnoEditor.Scene;

namespace Inno.Plugin.Rendering2D.Lighting;

/// <summary>
/// Edits the selected Freeform Light 2D polygon in Scene 2D.
/// </summary>
[EditorSceneTool("inno.rendering2d.lighting.light-shape", "Edit Light Shape", "inno.rendering2d.core.scene")]
public sealed class LightShapeTool : IEditorSceneTool
{
    private readonly SceneEdits m_sceneEdits;

    /// <summary>
    /// Creates the tool using shared scene edits.
    /// </summary>
    /// <param name="sceneEdits">
    /// The current workspace's scene editing service.
    /// </param>
    public LightShapeTool(SceneEdits sceneEdits)
    {
        m_sceneEdits = sceneEdits;
    }

    /// <inheritdoc/>
    public IEditorSceneToolSession Open(EditorSceneToolContext context)
        => new ShapeToolSession<Light2D>(
            context.viewport,
            m_sceneEdits,
            nameof(Light2D.shape),
            "Edit Light Shape",
            static light => light.lightType == LightType2D.Freeform ? light.shape : null
        );
}
