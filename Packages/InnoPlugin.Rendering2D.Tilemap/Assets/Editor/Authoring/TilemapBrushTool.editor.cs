using System;
using System.Text.Json;
using InnoEditor.Interactions;
using InnoEditor.Scene;
using InnoEngine.Input;
using InnoEngine.Mathematics;
using InnoEngine.Scene;

namespace Inno.Plugin.Rendering2D.Tilemap;

/// <summary>
/// Converts Scene 2D pointer gestures into one shared scene property edit per Tilemap stroke.
/// </summary>
[EditorSceneTool("inno.rendering2d.tilemap.brush", "Tile Palette Brush", "inno.rendering2d.core.scene")]
public sealed class TilemapBrushTool(
    SceneEdits sceneEdits,
    TilePaletteSession palette
) : IEditorSceneTool
{
    /// <inheritdoc/>
    public IEditorSceneToolSession Open(EditorSceneToolContext context) => new Session(context.viewport, sceneEdits, palette);

    private sealed class Session(
        EditorSceneModeContext viewport,
        SceneEdits sceneEdits,
        TilePaletteSession palette
    ) : IEditorSceneToolSession
    {
        private Drag? m_drag;

        public EditorSceneInputResult HandleInput(EditorSceneInput input)
        {
            try
            {
                return input.phase switch
                {
                    EditorSceneInputPhase.Down when input.changedButton == MouseButton.Left => Begin(input),
                    EditorSceneInputPhase.Move when m_drag is { } drag => Update(input, drag),
                    EditorSceneInputPhase.Up when input.changedButton == MouseButton.Left && m_drag is { } drag => End(input, drag),
                    _ => default
                };
            }
            catch (InvalidOperationException exception)
            {
                Release();
                palette.error = exception.Message;
                return new EditorSceneInputResult(true, release: true);
            }
        }

        public void Cancel(EditorSceneCancelReason reason) => Release();

        public void Dispose() => Release();

        private EditorSceneInputResult Begin(EditorSceneInput input)
        {
            Tilemap2D? target = palette.target is { isDestroyed: false } pinned
                ? pinned : TilePaletteSession.FindTilemap(viewport.selection.selectedTarget);
            if (target is null || !sceneEdits.CanEdit(target) || target.FindGrid() is not { } grid
                || viewport.coordinates is not { } converter)
            {
                return default;
            }
            GridCell address = Cell(input, target.gameObject.transform, grid, converter);
            TileBrushMode mode = palette.mode;
            if (mode == TileBrushMode.Pick)
            {
                if (target.TryGetCell(address, out TilemapCell cell))
                {
                    palette.brush = cell;
                    palette.mode = TileBrushMode.Paint;
                }
                return new EditorSceneInputResult(true, focus: true);
            }
            if ((mode is TileBrushMode.Paint or TileBrushMode.BoxFill or TileBrushMode.FloodFill) && palette.brush.tile is null)
            {
                return default;
            }
            if (mode == TileBrushMode.Move && (palette.selectionTarget != target || palette.selectionStart is null
                || palette.selectionEnd is null))
            {
                return default;
            }
            palette.error = null;
            var drag = new Drag(new TileBrushStroke(target), grid, converter, mode, palette.brush, address);
            m_drag = drag;
            Paint(drag, address);
            return new EditorSceneInputResult(true, capture: true, focus: true);
        }

        private static EditorSceneInputResult Update(
            EditorSceneInput input,
            Drag drag
        ) {
            if (drag.stroke.target.isDestroyed || drag.grid.isDestroyed)
            {
                throw new InvalidOperationException("The Tilemap or Grid is no longer available.");
            }
            Paint(drag, Cell(input, drag.stroke.target.gameObject.transform, drag.grid, drag.converter));
            return new EditorSceneInputResult(true);
        }

        private EditorSceneInputResult End(
            EditorSceneInput input,
            Drag drag
        ) {
            Tilemap2D target = drag.stroke.target;
            if (target.isDestroyed || drag.grid.isDestroyed || !sceneEdits.CanEdit(target))
            {
                Release();
                return new EditorSceneInputResult(true, release: true);
            }
            GridCell address = Cell(input, target.gameObject.transform, drag.grid, drag.converter);
            Paint(drag, address);
            switch (drag.mode)
            {
                case TileBrushMode.BoxFill:
                    drag.stroke.Box(drag.start, address, drag.brush);
                    break;
                case TileBrushMode.FloodFill:
                    drag.stroke.Flood(drag.start, drag.brush);
                    break;
                case TileBrushMode.Select:
                    palette.selectionStart = drag.start;
                    palette.selectionEnd = address;
                    palette.selectionTarget = target;
                    break;
                case TileBrushMode.Move when palette.selectionStart is { } from && palette.selectionEnd is { } to:
                    drag.stroke.Move(from, to, address);
                    break;
            }
            if (drag.stroke.Finish() is { } cells)
            {
                ScenePropertyAssignment assignment = sceneEdits.CreatePropertyAssignment(target, nameof(Tilemap2D.cells), cells);
                EditorActionResult result = viewport.edits.Execute(new EditorActionRequest(
                    SceneActionIDs.SET_PROPERTY,
                    "Inno.Editor.Scene/Inno.Editor.Scene.ScenePropertyAssignment",
                    JsonSerializer.Serialize(assignment),
                    [EditorObjectReference.Capture(target)]
                ));
                if (!result.succeeded)
                {
                    palette.error = result.message;
                }
                else if (drag.mode == TileBrushMode.Move)
                {
                    palette.selectionStart = null;
                    palette.selectionEnd = null;
                    palette.selectionTarget = null;
                }
            }
            m_drag = null;
            return new EditorSceneInputResult(true, release: true);
        }

        private void Release()
        {
            m_drag?.stroke.Cancel();
            m_drag = null;
        }

        private static void Paint(
            Drag drag,
            GridCell address
        ) {
            if (drag.mode is TileBrushMode.Paint or TileBrushMode.Erase)
            {
                drag.stroke.Line(drag.previous, address, drag.mode == TileBrushMode.Paint ? drag.brush : null);
            }
            drag.previous = address;
        }

        private static GridCell Cell(
            EditorSceneInput input,
            Transform transform,
            Grid2D grid,
            IEditorViewportCoordinateConverter converter
        ) {
            Vector2 world = converter.ScreenToWorld(input.position);
            Vector3 origin = transform.worldPosition;
            Vector3 right = transform.TransformPoint(Vector3.RIGHT) - origin;
            Vector3 up = transform.TransformPoint(Vector3.UP) - origin;
            float determinant = right.x * up.y - right.y * up.x;
            if (MathF.Abs(determinant) < 0.000001f)
            {
                throw new InvalidOperationException("The Grid is edge-on to Scene 2D.");
            }
            float x = world.x - origin.x;
            float y = world.y - origin.y;
            return grid.LocalToCell(new Vector3(
                (x * up.y - y * up.x) / determinant,
                (y * right.x - x * right.y) / determinant,
                0
            ));
        }

        private sealed class Drag(
            TileBrushStroke stroke,
            Grid2D grid,
            IEditorViewportCoordinateConverter converter,
            TileBrushMode mode,
            TilemapCell brush,
            GridCell start
        ) {
            internal TileBrushStroke stroke { get; } = stroke;
            internal Grid2D grid { get; } = grid;
            internal IEditorViewportCoordinateConverter converter { get; } = converter;
            internal TileBrushMode mode { get; } = mode;
            internal TilemapCell brush { get; } = brush;
            internal GridCell start { get; } = start;
            internal GridCell previous { get; set; } = start;
        }
    }
}
