using System;
using System.Linq;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using InnoEditor.Aavalonia;
using InnoEditor.Interactions;
using InnoEditor.Rendering;
using InnoEngine.Mathematics;

namespace Inno.Plugin.Rendering2D;

/// <summary>
/// Presents native tilemap settings and a sparse map painting surface.
/// </summary>
/// <param name="previews">
/// Editor-owned sprite rendering.
/// </param>
/// <param name="controls">
/// Factory for the current presentation's preview surfaces.
/// </param>
[EditorInspector(typeof(Tilemap2DAsset))]
public sealed class TilemapInspector(
    IEditorPreviewService previews,
    AvaloniaPreviewControls controls
) : Rendering2DDocumentInspector<Tilemap2DAsset>
{
    /// <inheritdoc/>
    protected override void AddReferences(
        EditorPanelContent content,
        Rendering2DDocumentView<Tilemap2DAsset> document,
        Tilemap2DAsset value
    ) => document.Reference(content, "Tile Set", value.tileSet, (asset, next) => asset.tileSet = next);

    /// <inheritdoc/>
    protected override Control CreateView(
        Rendering2DDocumentView<Tilemap2DAsset> document,
        Tilemap2DAsset value,
        Action<Action> submit
    ) {
        var root = new Decorator();
        int layerID = value.layers.FirstOrDefault().id;
        int tileID = value.tileSet?.tiles.FirstOrDefault().id ?? 0;
        PaintTool tool = PaintTool.Brush;
        TilemapSelection2D? selection = null;
        TilemapStampCell2D[] stamp = [];
        TilemapPosition2D origin = default;
        int turns = 0;
        bool flipX = false;
        bool flipY = false;
        float red = 1;
        float green = 1;
        float blue = 1;
        float alpha = 1;
        Rebuild();
        return root;

        void Rebuild()
        {
            var view = new Rendering2DDocumentFields<Tilemap2DAsset>(document, submit);
            root.Child = view.fields;
            view.Section("Map");
            view.Float("Cell Width", value.cellSize.x, (asset, next) => asset.cellSize = new Vector2(next, asset.cellSize.y), 0.0001m, 100000);
            view.Float("Cell Height", value.cellSize.y, (asset, next) => asset.cellSize = new Vector2(asset.cellSize.x, next), 0.0001m, 100000);
            view.Integer("Chunk Size", value.chunkSize, (asset, next) => asset.chunkSize = next, 1, 256);
            view.Section("Layers");
            view.Button("Add Layer", () => Change("Add Tilemap Layer", asset =>
            {
                int id = 0;
                while (asset.layers.Any(layer => layer.id == id))
                    id = checked(id + 1);
                layerID = id;
                asset.layers = [..asset.layers, new TilemapLayer2D
                {
                    id = id,
                    name = $"Layer {asset.layers.Length + 1}",
                    visible = true,
                    color = InnoEngine.Mathematics.Color.WHITE,
                    order = asset.layers.Length
                }];
            }));
            if (value.layers.Length == 0)
                return;
            TilemapLayer2D[] layers = value.layers;
            int selectedLayer = Math.Max(0, Array.FindIndex(layers, layer => layer.id == layerID));
            layerID = layers[selectedLayer].id;
            var layerPicker = new ComboBox
            {
                ItemsSource = layers.Select(layer => layer.name).ToArray(),
                SelectedIndex = selectedLayer
            };
            layerPicker.SelectionChanged += (_, _) =>
            {
                if (layerPicker.SelectedIndex < 0)
                    return;
                layerID = layers[layerPicker.SelectedIndex].id;
                selection = null;
                Rebuild();
            };
            view.Row("Layer", layerPicker);
            TilemapLayer2D active = layers[selectedLayer];
            view.Text("Name", active.name, (asset, next) => SetLayer(asset, active.id, layer => layer with { name = next }));
            view.Integer("Order", active.order, (asset, next) => SetLayer(asset, active.id, layer => layer with { order = next }));
            view.Toggle("Visible", active.visible, (asset, next) => SetLayer(asset, active.id, layer => layer with { visible = next }));
            if (!value.chunks.Any(chunk => chunk.layerId == active.id && chunk.cells.Length > 0))
                view.Button("Delete Empty Layer", () => Change("Delete Empty Layer", asset =>
                {
                    if (!asset.chunks.Any(chunk => chunk.layerId == active.id && chunk.cells.Length > 0))
                        asset.layers = asset.layers.Where(layer => layer.id != active.id).ToArray();
                }));

            var canvas = new TileCanvas(() => value, active.id, () => origin, () => selection);
            view.Section("Tile Palette");
            TileDefinition2D[] tiles = value.tileSet?.tiles ?? [];
            var picker = new ComboBox
            {
                ItemsSource = tiles.Select(tile => string.IsNullOrWhiteSpace(tile.name) ? $"Tile {tile.id}" : tile.name).ToArray(),
                SelectedIndex = Array.FindIndex(tiles, tile => tile.id == tileID)
            };
            picker.SelectionChanged += (_, _) =>
            {
                if (picker.SelectedIndex >= 0)
                    tileID = tiles[picker.SelectedIndex].id;
            };
            view.Row("Tile", picker);
            if (document.context.modules.TryGet(out Rendering2DSpritePreviewModule? thumbnails))
                view.fields.Children.Add(thumbnails.CreateThumbnail(previews, controls, () =>
                    value.tileSet is { } set && set.TryGetTile(tileID, out TileDefinition2D tile) ? tile.sprite : default, 72));
            var tools = new ComboBox { ItemsSource = Enum.GetValues<PaintTool>(), SelectedItem = tool };
            tools.SelectionChanged += (_, _) =>
            {
                if (tools.SelectedItem is PaintTool next)
                    tool = next;
            };
            view.Row("Tool", tools);
            LocalNumber("Origin X", origin.x, -1000000, 1000000, 1, next => origin = origin with { x = (int)next });
            LocalNumber("Origin Y", origin.y, -1000000, 1000000, 1, next => origin = origin with { y = (int)next });
            LocalNumber("Quarter Turns", turns, 0, 3, 1, next => turns = (int)next);
            LocalNumber("Tint R", (decimal)red, 0, 1, 0.05m, next => red = (float)next);
            LocalNumber("Tint G", (decimal)green, 0, 1, 0.05m, next => green = (float)next);
            LocalNumber("Tint B", (decimal)blue, 0, 1, 0.05m, next => blue = (float)next);
            LocalNumber("Tint A", (decimal)alpha, 0, 1, 0.05m, next => alpha = (float)next);
            LocalToggle("Flip X", flipX, next => flipX = next);
            LocalToggle("Flip Y", flipY, next => flipY = next);
            view.Button("Copy Selection as Stamp", () =>
            {
                if (selection is not { } area)
                    return;
                stamp = TilemapEditing2D.Select(value, active.id, area)
                    .Select(cell => new TilemapStampCell2D(cell.x - area.minimumX, cell.y - area.minimumY, cell))
                    .ToArray();
                tool = PaintTool.Stamp;
                tools.SelectedItem = tool;
            }, mutates: false);
            view.fields.Children.Add(canvas);
            Guid gesture = default;
            TilemapPosition2D start = default;
            TilemapPosition2D previous = default;
            PaintTool activeTool = default;
            canvas.Begin = point =>
            {
                if (document.isReadOnly && tool is not (PaintTool.Pick or PaintTool.Select))
                    return;
                gesture = Guid.NewGuid();
                start = previous = point;
                activeTool = tool;
                if (activeTool is PaintTool.Brush or PaintTool.Erase)
                    Stroke(point, point, gesture);
            };
            canvas.Move = point =>
            {
                if (gesture == Guid.Empty || point == previous)
                    return;
                if (activeTool is PaintTool.Brush or PaintTool.Erase)
                    Stroke(previous, point, gesture);
                previous = point;
            };
            canvas.End = point =>
            {
                if (gesture == Guid.Empty)
                    return;
                Guid owner = gesture;
                gesture = default;
                TilemapPosition2D first = start;
                PaintTool mode = activeTool;
                submit(() =>
                {
                    switch (mode)
                    {
                        case PaintTool.Brush:
                        case PaintTool.Erase:
                            document.FinishGesture(owner);
                            break;
                        case PaintTool.Pick:
                            if (value.TryGetCell(point.x, point.y, active.id, out TilemapCell2D cell))
                            {
                                tileID = cell.tileId;
                                flipX = cell.flipX;
                                flipY = cell.flipY;
                                turns = cell.quarterTurns;
                                (red, green, blue, alpha) = (cell.color.r, cell.color.g, cell.color.b, cell.color.a);
                                Rebuild();
                            }
                            break;
                        case PaintTool.Select:
                            selection = Rectangle(first, point);
                            break;
                        case PaintTool.Box:
                            document.Edit("Box Paint Tiles", asset => TilemapEditing2D.Box(asset, active.id, Rectangle(first, point), Paint()));
                            break;
                        case PaintTool.Fill:
                            document.Edit("Fill Tiles", asset => TilemapEditing2D.Fill(asset, active.id, point, canvas.VisibleArea(), Paint()));
                            break;
                        case PaintTool.Move when selection is { } area:
                            document.Edit("Move Tiles", asset => TilemapEditing2D.Move(asset, active.id, area, point.x - first.x, point.y - first.y));
                            selection = null;
                            break;
                        case PaintTool.Stamp when stamp.Length > 0:
                            document.Edit("Stamp Tiles", asset => TilemapEditing2D.Stamp(asset, active.id, point, stamp));
                            break;
                    }
                    RefreshCanvas();
                });
            };

            void Stroke(
                TilemapPosition2D from,
                TilemapPosition2D to,
                Guid owner
            ) {
                PaintTool mode = activeTool;
                TilemapCell2D paint = Paint();
                TilemapPosition2D[] points = Line(from, to);
                submit(() =>
                {
                    document.Gesture(owner, mode == PaintTool.Erase ? "Erase Tiles" : "Paint Tiles", asset =>
                    {
                        if (mode == PaintTool.Erase)
                            _ = TilemapEditing2D.Erase(asset, active.id, points);
                        else
                            _ = TilemapEditing2D.PaintStroke(asset, active.id, points, paint);
                    });
                    RefreshCanvas();
                });
            }

            void LocalNumber(
                string label,
                decimal initial,
                decimal minimum,
                decimal maximum,
                decimal increment,
                Action<decimal> update
            ) {
                var numeric = new NumericUpDown { Minimum = minimum, Maximum = maximum, Increment = increment, Value = initial };
                numeric.ValueChanged += (_, args) =>
                {
                    if (args.NewValue is decimal next)
                    {
                        update(next);
                        canvas.InvalidateVisual();
                    }
                };
                view.Row(label, numeric);
            }

            void LocalToggle(
                string label,
                bool current,
                Action<bool> update
            ) {
                var check = new CheckBox { IsChecked = current };
                check.IsCheckedChanged += (_, _) => update(check.IsChecked == true);
                view.Row(label, check);
            }

            void RefreshCanvas()
            {
                value = document.Read() ?? value;
                canvas.InvalidateVisual();
            }
        }

        TilemapCell2D Paint() => new()
        {
            tileId = tileID,
            color = new InnoEngine.Mathematics.Color(red, green, blue, alpha),
            flipX = flipX,
            flipY = flipY,
            quarterTurns = turns
        };

        void Change(
            string name,
            Action<Tilemap2DAsset> edit
        ) {
            document.Edit(name, edit);
            value = document.Read() ?? value;
            Rebuild();
        }
    }

    private static void SetLayer(
        Tilemap2DAsset asset,
        int id,
        Func<TilemapLayer2D, TilemapLayer2D> edit
    ) => asset.layers = asset.layers.Select(layer => layer.id == id ? edit(layer) : layer).ToArray();

    private static TilemapSelection2D Rectangle(
        TilemapPosition2D start,
        TilemapPosition2D end
    ) => new(start.x, start.y, end.x, end.y);

    private static TilemapPosition2D[] Line(
        TilemapPosition2D from,
        TilemapPosition2D to
    ) {
        int count = Math.Max(Math.Abs(to.x - from.x), Math.Abs(to.y - from.y));
        if (count == 0)
            return [from];
        return Enumerable.Range(0, count + 1).Select(i => new TilemapPosition2D(
            from.x + (int)Math.Round((to.x - from.x) * (double)i / count),
            from.y + (int)Math.Round((to.y - from.y) * (double)i / count)
        )).ToArray();
    }

    private enum PaintTool { Brush, Erase, Pick, Box, Fill, Select, Move, Stamp }

    private sealed class TileCanvas(
        Func<Tilemap2DAsset> getMap,
        int layer,
        Func<TilemapPosition2D> getOrigin,
        Func<TilemapSelection2D?> getSelection
    ) : Control
    {
        private const int EDGE = 24;
        private bool m_captured;
        private TilemapPosition2D m_last;
        internal Action<TilemapPosition2D>? Begin { get; set; }
        internal Action<TilemapPosition2D>? Move { get; set; }
        internal Action<TilemapPosition2D>? End { get; set; }

        protected override Avalonia.Size MeasureOverride(Avalonia.Size availableSize)
            => new(double.IsFinite(availableSize.Width) ? availableSize.Width : 320, 320);

        internal TilemapSelection2D VisibleArea()
            => Rectangle(ToCell(default), ToCell(new Avalonia.Point(Math.Max(0, Bounds.Width - 1), Math.Max(0, Bounds.Height - 1))));

        public override void Render(DrawingContext context)
        {
            base.Render(context);
            using IDisposable clip = context.PushClip(new Avalonia.Rect(Bounds.Size));
            context.FillRectangle(Brushes.Transparent, new Avalonia.Rect(Bounds.Size));
            TilemapSelection2D area = VisibleArea();
            TilemapPosition2D origin = getOrigin();
            TilemapSelection2D? selection = getSelection();
            var gridPen = new Pen(Brushes.DimGray, 1);
            var selectedPen = new Pen(Brushes.Goldenrod, 2);
            Tilemap2DAsset map = getMap();
            for (int y = area.minimumY; y <= area.maximumY; y++)
            for (int x = area.minimumX; x <= area.maximumX; x++)
            {
                var rect = new Avalonia.Rect((x - origin.x) * EDGE, (y - origin.y) * EDGE, EDGE, EDGE);
                IBrush? fill = null;
                if (map.TryGetCell(x, y, layer, out TilemapCell2D cell))
                {
                    byte hue = (byte)((uint)cell.tileId * 67);
                    fill = new SolidColorBrush(Avalonia.Media.Color.FromRgb((byte)(90 + hue % 120), (byte)(95 + hue % 90), 145));
                }
                context.DrawRectangle(fill, selection?.Contains(x, y) == true ? selectedPen : gridPen, rect);
            }
        }

        protected override void OnPointerPressed(PointerPressedEventArgs args)
        {
            base.OnPointerPressed(args);
            if (!args.GetCurrentPoint(this).Properties.IsLeftButtonPressed)
                return;
            m_captured = true;
            m_last = ToCell(args.GetPosition(this));
            args.Pointer.Capture(this);
            Begin?.Invoke(m_last);
            args.Handled = true;
        }

        protected override void OnPointerMoved(PointerEventArgs args)
        {
            base.OnPointerMoved(args);
            if (!m_captured)
                return;
            m_last = ToCell(args.GetPosition(this));
            Move?.Invoke(m_last);
        }

        protected override void OnPointerReleased(PointerReleasedEventArgs args)
        {
            base.OnPointerReleased(args);
            if (!m_captured)
                return;
            m_captured = false;
            args.Pointer.Capture(null);
            End?.Invoke(ToCell(args.GetPosition(this)));
        }

        protected override void OnPointerCaptureLost(PointerCaptureLostEventArgs args)
        {
            base.OnPointerCaptureLost(args);
            if (!m_captured)
                return;
            m_captured = false;
            End?.Invoke(m_last);
        }

        private TilemapPosition2D ToCell(Avalonia.Point point)
        {
            TilemapPosition2D origin = getOrigin();
            return new TilemapPosition2D(
                origin.x + (int)(Math.Clamp(point.X, 0, Math.Max(0, Bounds.Width - 1)) / EDGE),
                origin.y + (int)(Math.Clamp(point.Y, 0, Math.Max(0, Bounds.Height - 1)) / EDGE)
            );
        }
    }
}
