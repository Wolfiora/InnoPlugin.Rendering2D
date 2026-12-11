using System;
using System.Collections.Generic;
using System.Text.Json;
using InnoEditor.Interactions;
using InnoEditor.Scene;
using InnoEngine.Input;
using InnoEngine.Mathematics;
using InnoEngine.Scene;

namespace Inno.Plugin.Rendering2D.Core;

/// <summary>
/// Moves and resizes the selected transform in its editing plane.
/// </summary>
[EditorSceneTool("inno.rendering2d.core.rect", "Rect Tool", Scene2DMode.ID)]
public sealed class RectTool : IEditorSceneTool
{
    private const string ASSIGNMENTS = "Inno.Editor.Scene/Inno.Editor.Scene.ScenePropertyAssignments";
    private static readonly Color S_HANDLE = new(0.27f, 0.76f, 0.9f, 1f);
    private static readonly Vector2[] S_CORNERS = [new(-0.5f, -0.5f), new(0.5f, -0.5f), new(0.5f, 0.5f), new(-0.5f, 0.5f)];
    private readonly SceneEdits m_sceneEdits;

    /// <summary>
    /// Creates a tool using the scene's editability rules.
    /// </summary>
    public RectTool(SceneEdits sceneEdits)
    {
        m_sceneEdits = sceneEdits;
    }

    /// <inheritdoc/>
    public IEditorSceneToolSession Open(EditorSceneToolContext context) => new Session(context.viewport, m_sceneEdits);

    internal static void AddOutline(
        List<EditorSceneOverlayLine> lines,
        IEditorViewportCoordinateConverter coordinates,
        Transform transform
    ) {
        for (int index = 0; index < S_CORNERS.Length; index++)
        {
            Vector2 point = Project(coordinates, transform, S_CORNERS[index]);
            Vector2 next = Project(coordinates, transform, S_CORNERS[(index + 1) % S_CORNERS.Length]);
            lines.Add(new EditorSceneOverlayLine(point, next, S_HANDLE));
            Vector2 topLeft = point - new Vector2(3, 3);
            Vector2 bottomRight = point + new Vector2(3, 3);
            Vector2 topRight = new(bottomRight.x, topLeft.y);
            Vector2 bottomLeft = new(topLeft.x, bottomRight.y);
            lines.Add(new EditorSceneOverlayLine(topLeft, topRight, S_HANDLE));
            lines.Add(new EditorSceneOverlayLine(topRight, bottomRight, S_HANDLE));
            lines.Add(new EditorSceneOverlayLine(bottomRight, bottomLeft, S_HANDLE));
            lines.Add(new EditorSceneOverlayLine(bottomLeft, topLeft, S_HANDLE));
        }
    }

    private static Vector2 Project(
        IEditorViewportCoordinateConverter coordinates,
        Transform transform,
        Vector2 local
    ) {
        Vector3 world = transform.TransformPoint(new Vector3(local.x, local.y, 0));
        return coordinates.WorldToScreen(new Vector2(world.x, world.y));
    }

    private sealed class Session : IEditorSceneToolSession
    {
        private readonly EditorSceneModeContext m_viewport;
        private readonly SceneEdits m_sceneEdits;
        private readonly Scene2DMode.Session m_mode;
        private Drag? m_drag;

        internal Session(
            EditorSceneModeContext viewport,
            SceneEdits sceneEdits
        ) {
            m_viewport = viewport;
            m_sceneEdits = sceneEdits;
            m_mode = (Scene2DMode.Session)viewport.coordinates!;
            m_mode.showRect = true;
        }

        public EditorSceneInputResult HandleInput(EditorSceneInput input)
        {
            switch (input.phase)
            {
                case EditorSceneInputPhase.Down when input.changedButton == MouseButton.Left:
                    return Begin(input);
                case EditorSceneInputPhase.Move when m_drag is { } drag:
                    Update(input, drag);
                    return new EditorSceneInputResult(true);
                case EditorSceneInputPhase.Up when m_drag is { } ending && input.changedButton == MouseButton.Left:
                    Update(input, ending);
                    m_drag = null;
                    return new EditorSceneInputResult(true, release: true);
                default:
                    return default;
            }
        }

        public void Cancel(EditorSceneCancelReason reason) => m_drag = null;

        public void Dispose() => m_mode.showRect = false;

        private EditorSceneInputResult Begin(EditorSceneInput input)
        {
            if (!m_mode.canProject || Scene2DMode.GetSelection(m_viewport) is not { } target || !m_sceneEdits.CanEdit(target))
            {
                return default;
            }
            Vector2? corner = null;
            foreach (Vector2 candidate in S_CORNERS)
            {
                if ((Project(m_mode, target, candidate) - input.position).LengthSquared() < 64f)
                {
                    corner = candidate;
                    break;
                }
            }
            Vector3 origin = target.worldPosition;
            Vector3 axisX = target.TransformPoint(Vector3.RIGHT) - origin;
            Vector3 axisY = target.TransformPoint(Vector3.UP) - origin;
            float determinant = axisX.x * axisY.y - axisY.x * axisX.y;
            if (MathF.Abs(determinant) < 0.000001f)
            {
                return default;
            }
            Vector2 start = m_mode.ScreenToWorld(input.position);
            Vector2 offset = start - new Vector2(origin.x, origin.y);
            Vector2 inside = Solve(offset, axisX, axisY, determinant);
            if (corner is null && (MathF.Abs(inside.x) > 0.5f || MathF.Abs(inside.y) > 0.5f))
            {
                return default;
            }
            m_drag = new Drag(
                target,
                start,
                origin,
                target.localPosition,
                target.localScale,
                axisX,
                axisY,
                determinant,
                corner,
                m_mode.centerResize
            );
            m_viewport.edits.Begin(corner is null ? "Move 2D Object" : "Resize 2D Object");
            return new EditorSceneInputResult(true, capture: true, focus: true);
        }

        private void Update(
            EditorSceneInput input,
            Drag drag
        ) {
            if (drag.target.isDestroyed)
            {
                return;
            }
            Vector2 world = m_mode.ScreenToWorld(input.position);
            Vector2 delta = world - drag.start;
            if ((input.modifiers & (KeyModifier.Control | KeyModifier.Super)) != 0)
            {
                delta = new Vector2(MathF.Round(delta.x * 4f) * 0.25f, MathF.Round(delta.y * 4f) * 0.25f);
            }
            Vector3 offset = new(delta.x, delta.y, 0);
            Vector3 scale = drag.scale;
            if (drag.corner is { } corner)
            {
                Vector2 local = Solve(delta, drag.axisX, drag.axisY, drag.determinant);
                float anchor = drag.centered ? 1f : 2f;
                float factorX = Math.Max(0.01f, 1f + local.x / (anchor * corner.x));
                float factorY = Math.Max(0.01f, 1f + local.y / (anchor * corner.y));
                scale = new Vector3(scale.x * factorX, scale.y * factorY, scale.z);
                offset = drag.centered ? Vector3.ZERO
                    : drag.axisX * (corner.x * (factorX - 1f)) + drag.axisY * (corner.y * (factorY - 1f));
            }
            Vector3 position = offset == Vector3.ZERO ? drag.position
                : drag.target.parent is { } parent ? parent.InverseTransformPoint(drag.origin + offset) : drag.origin + offset;
            if (position == drag.target.localPosition && scale == drag.target.localScale)
            {
                return;
            }
            var assignments = new ScenePropertyAssignments
            {
                assignments =
                [
                    m_sceneEdits.CreatePropertyAssignment(drag.target, "localPosition", position),
                    m_sceneEdits.CreatePropertyAssignment(drag.target, "localScale", scale)
                ]
            };
            EditorActionResult result = m_viewport.edits.Execute(
                new EditorActionRequest(
                    SceneActionIDs.SET_PROPERTIES,
                    ASSIGNMENTS,
                    JsonSerializer.Serialize(assignments),
                    [EditorObjectReference.Capture(drag.target)]
                )
            );
            if (!result.succeeded)
            {
                throw new InvalidOperationException(result.message);
            }
        }

        private static Vector2 Solve(
            Vector2 offset,
            Vector3 x,
            Vector3 y,
            float determinant
        ) => new(
            (offset.x * y.y - offset.y * y.x) / determinant,
            (offset.y * x.x - offset.x * x.y) / determinant
        );

        private sealed record Drag(
            Transform target,
            Vector2 start,
            Vector3 origin,
            Vector3 position,
            Vector3 scale,
            Vector3 axisX,
            Vector3 axisY,
            float determinant,
            Vector2? corner,
            bool centered
        );
    }
}
