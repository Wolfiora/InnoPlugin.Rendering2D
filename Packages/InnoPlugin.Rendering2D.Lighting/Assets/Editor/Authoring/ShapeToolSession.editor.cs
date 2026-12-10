using System;
using System.Collections.Generic;
using System.Text.Json;
using InnoEditor.Interactions;
using InnoEditor.Scene;
using InnoEngine.Input;
using InnoEngine.Mathematics;
using InnoEngine.Scene;

namespace Inno.Plugin.Rendering2D.Lighting;

internal sealed class ShapeToolSession<T>(
    EditorSceneModeContext viewport,
    SceneEdits sceneEdits,
    string property,
    string undoName,
    Func<T, Vector2[]?> readShape
) : IEditorSceneToolSession
    where T : GameComponent
{
    private const float HIT_RADIUS_SQUARED = 64f;
    private const float HANDLE_RADIUS = 4f;
    private const string ASSIGNMENT = "Inno.Editor.Scene/Inno.Editor.Scene.ScenePropertyAssignment";

    private static readonly Color OUTLINE = new(0.27f, 0.76f, 0.9f, 1f);
    private static readonly Color DRAGGING = new(1f, 0.76f, 0.32f, 1f);

    private Drag? m_drag;

    public IReadOnlyList<EditorSceneOverlayLine> DescribeOverlay(EditorSceneViewSample sample)
    {
        if (sample.size.x <= 0f || sample.size.y <= 0f
            || viewport.coordinates is not { } coordinates
            || GetEditableTarget() is not { } target
            || readShape(target) is not { Length: >= 3 } shape
        ) {
            return [];
        }
        Drag? drag = m_drag is { } current && current.Matches(target, shape) ? current : null;
        var lines = new List<EditorSceneOverlayLine>(shape.Length * 5);
        Transform transform = target.transform;
        Vector2 previous = ProjectVertex(shape.Length - 1);
        for (int index = 0; index < shape.Length; index++)
        {
            Vector2 point = ProjectVertex(index);
            if (IsFinite(point))
            {
                if (IsFinite(previous))
                {
                    lines.Add(new EditorSceneOverlayLine(previous, point, OUTLINE));
                }
                AddHandle(lines, point, drag?.index == index ? DRAGGING : OUTLINE);
            }
            previous = point;
        }
        return lines;

        Vector2 ProjectVertex(int index)
            => Project(coordinates, transform, drag?.index == index ? drag.preview : shape[index]);
    }

    public EditorSceneInputResult HandleInput(EditorSceneInput input)
        => input.phase switch
    {
        EditorSceneInputPhase.Down when input.changedButton == MouseButton.Left => Begin(input.position),
        EditorSceneInputPhase.Move when m_drag is { } drag => Continue(input.position, drag, finish: false),
        EditorSceneInputPhase.Up when input.changedButton == MouseButton.Left && m_drag is { } drag
            => Continue(input.position, drag, finish: true),
        _ => default
    };

    public void Cancel(EditorSceneCancelReason reason) => m_drag = null;

    public void Dispose() => m_drag = null;

    private EditorSceneInputResult Begin(Vector2 screen)
    {
        if (GetEditableTarget() is not { } target
            || readShape(target) is not { Length: >= 3 } shape
            || viewport.coordinates is not { } coordinates
            || !TryLocal(target.transform, coordinates.ScreenToWorld(screen), out Vector2 start)
        ) {
            return default;
        }
        float nearest = HIT_RADIUS_SQUARED;
        int vertex = -1;
        Transform transform = target.transform;
        for (int index = 0; index < shape.Length; index++)
        {
            Vector2 point = Project(coordinates, transform, shape[index]);
            float distance = (point - screen).LengthSquared();
            if (distance < nearest)
            {
                nearest = distance;
                vertex = index;
            }
        }
        if (vertex < 0)
        {
            return default;
        }
        m_drag = new Drag(target, shape, vertex, start);
        return new EditorSceneInputResult(true, capture: true, focus: true);
    }

    private EditorSceneInputResult Continue(
        Vector2 screen,
        Drag drag,
        bool finish
    ) {
        if (GetEditableTarget() is not { } target || readShape(target) is not { } shape || !drag.Matches(target, shape)
            || viewport.coordinates is not { } coordinates
            || !TryLocal(target.transform, coordinates.ScreenToWorld(screen), out Vector2 position)
        ) {
            m_drag = null;
            return new EditorSceneInputResult(true, release: true);
        }
        drag.preview = drag.original + (position - drag.start);
        if (!finish)
        {
            return new EditorSceneInputResult(true);
        }
        m_drag = null;
        if (IsFinite(drag.preview) && drag.preview != drag.original)
        {
            Vector2[] edited = [..shape];
            edited[drag.index] = drag.preview;
            ScenePropertyAssignment assignment = sceneEdits.CreatePropertyAssignment(target, property, edited);
            viewport.edits.Begin(undoName);
            var request = new EditorActionRequest(
                SceneActionIDs.SET_PROPERTY,
                ASSIGNMENT,
                JsonSerializer.Serialize(assignment),
                [EditorObjectReference.Capture(target)]
            );
            EditorActionResult result = viewport.edits.Execute(request);
            if (!result.succeeded)
            {
                throw new InvalidOperationException(result.message);
            }
        }
        return new EditorSceneInputResult(true, release: true);
    }

    private T? GetEditableTarget()
    {
        if (viewport.selection.selectedTarget is T { isDestroyed: false } selected)
        {
            return sceneEdits.CanEdit(selected) ? selected : null;
        }
        if (viewport.selection.selectedTarget is not GameObject { isDestroyed: false } owner || !sceneEdits.CanEdit(owner))
        {
            return null;
        }
        foreach (T component in owner.GetComponents<T>())
        {
            if (!component.isDestroyed && readShape(component) is { Length: >= 3 })
            {
                return component;
            }
        }
        return null;
    }

    private static void AddHandle(
        List<EditorSceneOverlayLine> lines,
        Vector2 point,
        Color color
    ) {
        Vector2 top = point - new Vector2(0f, HANDLE_RADIUS);
        Vector2 right = point + new Vector2(HANDLE_RADIUS, 0f);
        Vector2 bottom = point + new Vector2(0f, HANDLE_RADIUS);
        Vector2 left = point - new Vector2(HANDLE_RADIUS, 0f);
        lines.Add(new EditorSceneOverlayLine(top, right, color));
        lines.Add(new EditorSceneOverlayLine(right, bottom, color));
        lines.Add(new EditorSceneOverlayLine(bottom, left, color));
        lines.Add(new EditorSceneOverlayLine(left, top, color));
    }

    private static bool TryLocal(
        Transform transform,
        Vector2 world,
        out Vector2 local
    ) {
        Vector3 origin = transform.worldPosition;
        Vector3 right = transform.TransformPoint(Vector3.RIGHT) - origin;
        Vector3 up = transform.TransformPoint(Vector3.UP) - origin;
        float determinant = right.x * up.y - right.y * up.x;
        if (!float.IsFinite(determinant) || MathF.Abs(determinant) < 0.000001f)
        {
            local = default;
            return false;
        }
        float x = world.x - origin.x;
        float y = world.y - origin.y;
        local = new Vector2((x * up.y - y * up.x) / determinant, (y * right.x - x * right.y) / determinant);
        return IsFinite(local);
    }

    private static bool IsFinite(Vector2 point) => float.IsFinite(point.x) && float.IsFinite(point.y);

    private static Vector2 Project(
        IEditorViewportCoordinateConverter coordinates,
        Transform transform,
        Vector2 local
    ) {
        Vector3 world = transform.TransformPoint(new Vector3(local.x, local.y, 0f));
        return coordinates.WorldToScreen(new Vector2(world.x, world.y));
    }

    private sealed class Drag(
        T target,
        Vector2[] shape,
        int index,
        Vector2 start
    ) {
        internal int index { get; } = index;
        internal Vector2 start { get; } = start;
        internal Vector2 original { get; } = shape[index];
        internal Vector2 preview { get; set; } = shape[index];

        internal bool Matches(
            T currentTarget,
            Vector2[] currentShape
        ) => ReferenceEquals(target, currentTarget) && ReferenceEquals(shape, currentShape) && currentShape[index] == original;
    }
}
