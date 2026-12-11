using System;
using InnoEngine.Mathematics;
using InnoEngine.References;
using InnoEngine.Scene;

namespace Inno.Plugin.Rendering2D.Core;

/// <summary>
/// Selects one active 2D camera for a host output.
/// </summary>
public static class OutputRouting2D
{
    /// <summary>
    /// Resolves an output by priority, then persistent identity.
    /// </summary>
    public static Camera2D? Select(
        ContentReadScope content,
        string output
    ) {
        Camera2D? best = null;
        foreach (GameScene scene in content.GetValues<GameScene>())
        {
        foreach (GameObject owner in scene.GetObjects())
        {
        foreach (Camera2D camera in owner.GetComponents<Camera2D>())
        {
            if (camera.isActiveAndEnabled
                && string.Equals(camera.output, output, StringComparison.Ordinal)
                && (best is null || camera.priority > best.priority
                    || camera.priority == best.priority
                    && camera.identity.persistentID.CompareTo(best.identity.persistentID) < 0)
            ) {
                best = camera;
            }
        }
        }
        }
        return best;
    }

    /// <summary>
    /// Creates an orthographic view looking along the supplied orientation's forward axis,
    /// including sprites on the camera plane.
    /// </summary>
    public static View2D CreateView(
        Vector3 position,
        Quaternion rotation,
        float halfHeight,
        float aspect
    ) => new(
        position,
        Matrix.CreateLookAt(
            position,
            position + Vector3.Transform(Vector3.FORWARD, rotation),
            Vector3.Transform(Vector3.UP, rotation)
        ),
        Matrix.CreateOrthographic(2f * halfHeight * aspect, 2f * halfHeight, 0f, 10000f)
    );
}
