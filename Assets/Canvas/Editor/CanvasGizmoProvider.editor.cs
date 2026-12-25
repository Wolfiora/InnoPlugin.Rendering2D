using System;
using InnoEditor.Annotations;
using InnoEditor.Rendering;
using InnoEngine.Mathematics;
using InnoEngine.Scene;
using InnoEngine.Settings;

namespace Inno.Plugin.Rendering2D.Canvas;

/// <summary>
/// Contributes selectable world Canvas icons and selected virtual-resolution bounds.
/// </summary>
[EditorGizmoProviderExtension("inno.canvas.scene-gizmos")]
public sealed class CanvasGizmoProvider : EditorGizmoProvider
{
    /// <inheritdoc/>
    public override void Collect(
        EditorGizmoContext context,
        IEditorGizmoSink sink
    ) {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(sink);
        float pixelsPerUnit = Settings.Get<CanvasProjectSettings>(CanvasProjectSettings.id)
            .logicalPixelsPerWorldUnit;
        foreach (GameScene scene in context.content.GetValues<GameScene>())
        {
            if (scene.isDestroyed)
            {
                continue;
            }
            foreach (Canvas canvas in scene.GetComponents<Canvas>())
            {
                if (!canvas.isActiveAndEnabled || canvas.screenSpace)
                {
                    continue;
                }
                GameObject owner = canvas.gameObject;
                sink.Icon(owner.identity, owner.transform.worldPosition, IconIDs.CANVAS);
                if (owner.identity.runtimeIdentity != context.selected)
                {
                    continue;
                }
                float halfWidth = canvas.referenceWidth / pixelsPerUnit * 0.5f;
                float halfHeight = canvas.referenceHeight / pixelsPerUnit * 0.5f;
                Vector3[] corners =
                [
                    owner.transform.TransformPoint(new Vector3(-halfWidth, -halfHeight, 0f)),
                    owner.transform.TransformPoint(new Vector3(halfWidth, -halfHeight, 0f)),
                    owner.transform.TransformPoint(new Vector3(halfWidth, halfHeight, 0f)),
                    owner.transform.TransformPoint(new Vector3(-halfWidth, halfHeight, 0f))
                ];
                for (int index = 0; index < corners.Length; index++)
                {
                    sink.Line(corners[index], corners[(index + 1) % corners.Length]);
                }
            }
        }
    }
}
