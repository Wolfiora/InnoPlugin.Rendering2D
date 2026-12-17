using System;
using System.Collections.Generic;
using System.Globalization;
using InnoEditor.Assets;
using InnoEditor.Rendering;
using InnoEngine.Mathematics;
using InnoEngine.Scene;

namespace Inno.Plugin.Rendering2D;

internal static class SceneTools2D
{
    internal const string PAINT = "tilemap/paint";
    internal const string ERASE = "tilemap/erase";

    private const string VERTEX = "vertex/";

    internal static IReadOnlyList<EditorViewportControl> Collect(
        EditorViewportContext context,
        Rendering2DViewportFrame frame
    ) {
        if (context.selectedTarget is not GameObject owner || owner.scene.identity.persistentID != context.content.activeContent)
        {
            return [];
        }
        Matrix worldToClip = frame.projectionMatrix * frame.viewMatrix;
        Transform transform = owner.transform;
        Vector2 center = Project(Vector3.ZERO);
        Vector2 right = Project(new Vector3(1f, 0f, 0f)) - center;
        Vector2 up = Project(new Vector3(0f, 1f, 0f)) - center;
        float determinant = right.x * up.y - up.x * right.y;
        if (!float.IsFinite(determinant) || MathF.Abs(determinant) < 1E-12f)
        {
            return [];
        }

        var horizontal = new Vector2(up.y / determinant, -right.y / determinant);
        var vertical = new Vector2(-up.x / determinant, right.x / determinant);
        Vector2 origin = horizontal * -center.x - vertical * center.y;
        List<EditorViewportControl> tools = [];
        foreach (GameBehavior behavior in owner.GetComponents())
        {
            Guid id = behavior.identity.persistentID;
            switch (behavior)
            {
                case Light2D { kind: LightKind2D.Freeform, range: > 0f } light:
                    AddVertices(id, "light", "Edit Light Shape", light.shape, light.range);
                    break;
                case ShadowCaster2D caster:
                    AddVertices(id, "shadow", "Edit Shadow Outline", caster.shape, 1f);
                    break;
                case TilemapRenderer2D { tilemap: { isMissing: false } map }:
                    AddBrush(id, map.identity.persistentID, PAINT, "Tile Palette Brush");
                    AddBrush(id, map.identity.persistentID, ERASE, "Erase Tiles");
                    break;
            }
        }
        return tools;

        Vector2 Project(Vector3 point)
        {
            Vector3 world = transform.TransformPoint(point);
            Vector4 clip = Vector4.Transform(new Vector4(world.x, world.y, world.z, 1f), worldToClip);
            return new Vector2(0.5f + clip.x / (2f * clip.w), 0.5f - clip.y / (2f * clip.w));
        }

        void AddBrush(
            Guid elementID,
            Guid assetID,
            string control,
            string label
        ) => tools.Add(new EditorViewportControl(control, label, elementID, control, origin, horizontal, vertical, assetID: assetID));

        void AddVertices(
            Guid elementID,
            string tool,
            string label,
            Vector2[] shape,
            float scale
        ) {
            for (int index = 0; index < shape.Length; index++)
            {
                Vector2 handle = center + right * (shape[index].x * scale) + up * (shape[index].y * scale);
                tools.Add(
                    new EditorViewportControl(
                        tool,
                        label,
                        elementID,
                        VERTEX + index.ToString(CultureInfo.InvariantCulture),
                        origin / scale,
                        horizontal / scale,
                        vertical / scale,
                        handle
                    )
                );
            }
        }
    }

    internal static bool MoveVertex(
        AssetEditorInput input,
        object element
    ) {
        if (input.path.Length == 0 || !input.control.StartsWith(VERTEX, StringComparison.Ordinal)
            || !int.TryParse(input.control.AsSpan(VERTEX.Length), NumberStyles.None, CultureInfo.InvariantCulture, out int index)
        ) {
            return false;
        }
        Vector2[] points = element switch
        {
            Light2D { kind: LightKind2D.Freeform } light => [.. light.shape],
            ShadowCaster2D caster => [.. caster.shape],
            _ => []
        };
        if (index < 0 || index >= points.Length)
        {
            return false;
        }
        points[index] = new Vector2(input.x, input.y);
        if (element is Light2D freeform)
        {
            freeform.shape = points;
        }
        else if (element is ShadowCaster2D shadow)
        {
            shadow.shape = points;
        }
        return true;
    }
}
