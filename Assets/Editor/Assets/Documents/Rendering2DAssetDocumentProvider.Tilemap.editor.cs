using System;
using System.Collections.Generic;
using System.Linq;
using InnoEditor.Assets;
using InnoEngine.Assets;
using InnoEngine.Mathematics;

using CellSize = InnoEngine.Mathematics.Vector2;

namespace Inno.Plugin.Rendering2D;

public sealed partial class Rendering2DAssetDocumentProvider
{
    private sealed class TilemapDraft : Draft
    {
        private Tilemap2DAsset m_asset = null!;
        private int m_layerID;
        private int m_tileID;
        private int m_originX;
        private int m_originY;
        private float m_zoom = 1f;
        private PaintTool m_tool;
        private bool m_flipX;
        private bool m_flipY;
        private int m_turns;
        private InnoEngine.Mathematics.Color m_tint = InnoEngine.Mathematics.Color.WHITE;
        private string? m_stroke;
        private TilemapPosition2D m_start;
        private TilemapPosition2D m_end;
        private TilemapPosition2D? m_lastCell;
        private TilemapSelection2D? m_selection;
        private TilemapStampCell2D[] m_stamp = [];
        private string m_newLayer = "Layer";
        private string m_tileSearch = string.Empty;

        protected override AssetObject Build(AssetObject source)
        {
            m_asset = (Tilemap2DAsset)source;
            if (!m_asset.layers.Any(layer => layer.id == m_layerID) && m_asset.layers.Length > 0)
            {
                m_layerID = m_asset.layers[0].id;
            }

            m_changed = Draw();
            InspectorProperty tiles = ui.Property(nameof(m_asset.tileSet), "Tile Set");
            TileSet2DAsset? tileSet = tiles.Get<TileSet2DAsset?>();
            if (ui.Asset(tiles.label, ref tileSet))
            {
                tiles.Set(tileSet);
            }

            if (tileSet is null || tileSet.isMissing || tileSet.tiles.Length == 0)
            {
                ui.Label("Assign a Tile Set with at least one tile to begin painting. Missing cells are preserved.");
                return m_asset;
            }

            if (!tileSet.TryGetTile(m_tileID, out _))
            {
                m_tileID = tileSet.tiles[0].id;
            }
            if (ui.input.control is SceneTools2D.PAINT or SceneTools2D.ERASE && ui.input.path.Length > 0)
            {
                PaintScene(ui.input);
            }
            DrawPalette(tileSet);
            ParticleKeys2DDrawer.Tint(ui, "Brush Tint", ref m_tint);
            DrawCanvas(tileSet);
            return m_asset;
        }

        protected override void Release() => m_asset = null!;

        private bool Draw()
        {
            bool changed = false;
            ui.Heading("Map");
            ui.Label("Sparse cells retain their identities; only visible cells are drawn by the editor.");
            float x = m_asset.cellSize.x;
            float y = m_asset.cellSize.y;
            ui.Edit(ui.Property(nameof(m_asset.layout), "Grid Layout"));
            float gapX = m_asset.cellGap.x;
            float gapY = m_asset.cellGap.y;
            bool geometry = ui.Float("Cell Width", ref x, 0.0001f, 100000f);
            geometry |= ui.Float("Cell Height", ref y, 0.0001f, 100000f);
            geometry |= ui.Float("Horizontal Gap", ref gapX, -x + 0.0001f, 100000f);
            geometry |= ui.Float("Vertical Gap", ref gapY, -y + 0.0001f, 100000f);
            ui.Edit(ui.Property(nameof(m_asset.chunkSize), "Chunk Size"), minimum: 1, maximum: 256);
            if (geometry)
            {
                m_asset.cellGap = new CellSize(MathF.Max(-x + 0.0001f, gapX), MathF.Max(-y + 0.0001f, gapY));
                m_asset.cellSize = new CellSize(x, y);
                changed = true;
            }

            ui.Heading("Layers");
            ui.Label("Choose the painting layer. Deleting a layer with cells is disabled to preserve its content.");
            TilemapLayer2D[] layers = m_asset.layers;
            int selected = Array.FindIndex(layers, layer => layer.id == m_layerID);
            if (ui.Choice("Layer", ref selected, layers.Select(layer => layer.name).ToArray()))
            {
                m_layerID = layers[selected].id;
            }
            if (selected >= 0)
            {
                string name = layers[selected].name ?? string.Empty;
                bool visible = layers[selected].visible;
                int order = layers[selected].order;
                bool edited = ui.Text("Name", ref name);
                edited |= ui.Toggle("Visible", ref visible);
                edited |= ui.Integer("Order", ref order);
                if (edited)
                {
                    layers[selected].name = name;
                    layers[selected].visible = visible;
                    layers[selected].order = order;
                    m_asset.layers = layers;
                    changed = true;
                }

                bool occupied = m_asset.chunks.Any(chunk => chunk.layerId == m_layerID && chunk.cells.Length > 0);
                if (!occupied && ui.Button("Delete Empty Layer"))
                {
                    m_asset.layers = layers.Where(layer => layer.id != m_layerID).ToArray();
                    m_layerID = m_asset.layers.Length == 0 ? 0 : m_asset.layers[0].id;
                    changed = true;
                }
            }

            _ = ui.Text("New Layer", ref m_newLayer);
            if (ui.Button("Add Layer"))
            {
                int id = 0;
                while (layers.Any(layer => layer.id == id))
                {
                    id = checked(id + 1);
                }
                m_asset.layers =
                [
                    ..layers,
                    new TilemapLayer2D
                    {
                        id = id,
                        name = m_newLayer.Trim(),
                        visible = true,
                        order = layers.Length
                    }
                ];
                m_layerID = id;
                changed = true;
            }

            return changed;
        }

        private void DrawPalette(TileSet2DAsset tileSet)
        {
            ui.Heading("Tile Palette");
            ui.Text("Search", ref m_tileSearch);
            int columns = Math.Max(1, (int)(ui.width / 66));
            TileDefinition2D[] tiles = tileSet.tiles
                .Where(tile => TileSetDraft.TileName(tile).Contains(m_tileSearch, StringComparison.OrdinalIgnoreCase))
                .Take(128)
                .ToArray();
            ui.Add(new AssetEditorItem(ui.NextID("canvas"), "canvas", string.Empty, bounds: [ui.width, Math.Max(1, (tiles.Length + columns - 1) / columns) * 86]));
            for (int i = 0; i < tiles.Length; i++)
            {
                TileDefinition2D tile = tiles[i];
                string id = $"palette/{tile.id}";
                float x = i % columns * 66;
                float y = i / columns * 86;
                if (ui.input.control == id)
                {
                    m_tileID = tile.id;
                }
                SpritePreview2D.Draw(ui, tile.sprite, x, y, 62);
                ui.Add(new AssetEditorItem(string.Empty, "caption", TileSetDraft.TileName(tile), "#EEEEEE", [x, y + 62, 62, 20]));
                ui.Add(new AssetEditorItem(id, "hit", string.Empty, bounds: [x, y, 62, 82]));
                if (tile.id == m_tileID)
                {
                    ui.Add(new AssetEditorItem(string.Empty, "rect", string.Empty, "#FFAD37", [x, y, 62, 82]));
                }
            }
            ui.Add(new AssetEditorItem(ui.NextID("end"), "end", string.Empty));
            if (tileSet.TryGetTile(m_tileID, out TileDefinition2D selected))
            {
                SpritePreview2D.Draw(ui, selected.sprite, 100);
            }
        }

        private void DrawCanvas(TileSet2DAsset tileSet)
        {
            ui.Heading("Paint");
            ui.Label("Drag to paint or erase. Box and Select use the start and end cells. Fill stays inside the visible map.");
            if (!m_asset.layers.Any(layer => layer.id == m_layerID))
            {
                ui.Label("Add a layer before painting.");
                return;
            }

            _ = ui.Choice("Tool", ref m_tool);
            _ = ui.Float("Zoom", ref m_zoom, 0.5f, 3f);
            _ = ui.Integer("Origin X", ref m_originX, -1_000_000, 1_000_000);
            _ = ui.Integer("Origin Y", ref m_originY, -1_000_000, 1_000_000);
            _ = ui.Toggle("Flip X", ref m_flipX);
            _ = ui.Toggle("Flip Y", ref m_flipY);
            _ = ui.Integer("Quarter Turns", ref m_turns, 0, 3);
            if (ui.Button("Copy Selection") && m_selection is TilemapSelection2D selection)
            {
                m_stamp = TilemapEditing2D.Select(m_asset, m_layerID, selection)
                    .Select(cell => new TilemapStampCell2D(cell.x - selection.minimumX, cell.y - selection.minimumY, cell))
                    .ToArray();
                m_tool = PaintTool.Stamp;
            }

            float edge = 28f * m_zoom;
            int columns = Math.Clamp((int)(ui.width / (edge + 2f)), 1, 32);
            int rows = Math.Clamp((int)(220f / (edge + 2f)), 3, 24);
            var bounds = new TilemapSelection2D(m_originX, m_originY, m_originX + columns - 1, m_originY + rows - 1);
            float pitch = edge + 2;
            GridLayout layout = m_asset.layout;
            var grid = new Grid2D(Vector3.ONE, Vector3.ZERO, layout);
            float spanX = layout switch
            {
                GridLayout.Hexagon => columns + (rows - 1) * 0.5f,
                GridLayout.Rectangle => columns,
                _ => (columns + rows) * 0.5f
            };
            float spanY = layout switch
            {
                GridLayout.Hexagon => (rows - 1) * 0.75f + 1,
                GridLayout.Rectangle => rows,
                _ => (columns + rows) * 0.5f
            };
            bool diamond = layout is GridLayout.Isometric or GridLayout.IsometricZAsY;
            pitch = Math.Min(pitch, ui.width / spanX);
            float offsetX = (ui.width - spanX * pitch) / 2 + (diamond ? (rows - 1) * pitch * 0.5f : 0);
            edge = pitch * (layout == GridLayout.Rectangle ? 0.94f : 0.7f);
            float inset = (pitch - edge) / 2;
            ui.Add(new AssetEditorItem(ui.NextID("canvas"), "canvas", string.Empty, bounds: [ui.width, spanY * pitch]));
            for (int row = rows - 1; row >= 0; row--)
            {
                for (int column = 0; column < columns; column++)
                {
                    int x = m_originX + column;
                    int y = m_originY + row;
                    string id = $"cell/{x}/{y}";
                    Vector3 location = grid.CellToLocal(new GridCell(column, row));
                    float left = offsetX + location.x * pitch + inset;
                    float top = (spanY - 1 - location.y) * pitch + inset;
                    float[] area = [left, top, edge, edge];
                    if (ui.input.control == id)
                    {
                        Stroke(new TilemapPosition2D(x, y), pitch, bounds, grid);
                    }

                    ui.Add(new AssetEditorItem(string.Empty, "fill", string.Empty, "#393D42", area));
                    if (m_asset.TryGetCell(x, y, m_layerID, out TilemapCell2D cell))
                    {
                        if (tileSet.TryGetTile(cell.tileId, out TileDefinition2D tile))
                        {
                            ui.Add(new AssetEditorItem(string.Empty, "caption", TileSetDraft.TileName(tile)[..1], "#888888", area));
                            SpriteReference2D sprite = TileRuleResolver.Resolve(m_asset, m_layerID, ref cell, tile, 0);
                            SpritePreview2D.Draw(ui, sprite, left + 1, top + 1, edge - 2);
                        }
                        else
                        {
                            ui.Add(new AssetEditorItem(string.Empty, "caption", "?", "#F47575", area));
                        }
                    }

                    if (m_selection is TilemapSelection2D selected && selected.Contains(x, y))
                    {
                        ui.Add(new AssetEditorItem(string.Empty, "rect", string.Empty, "#FFAD37", area));
                    }
                    ui.Add(new AssetEditorItem(id, "hit", string.Empty, bounds: area));
                }
            }
            ui.Add(new AssetEditorItem(ui.NextID("end"), "end", string.Empty));

            ui.Label(
                $"Visible: ({bounds.minimumX}, {bounds.minimumY}) – ({bounds.maximumX}, {bounds.maximumY}) · {m_asset.chunks.Length} sparse chunks"
            );
            if (m_tool == PaintTool.Stamp && m_stamp.Length == 0)
            {
                ui.Label("Select occupied cells and Copy Selection before stamping.");
            }
        }

        private void PaintScene(AssetEditorInput input)
        {
            if (!m_asset.TryGetLayer(m_layerID, out TilemapLayer2D layer) || !layer.visible)
            {
                return;
            }
            Grid2D grid = m_asset.grid;
            List<TilemapPosition2D> stroke = [];
            TilemapPosition2D? last = null;
            foreach (AssetEditorPoint point in input.path)
            {
                GridCell cell = grid.LocalToCell(new Vector3(point.x, point.y, 0f), m_layerID);
                var position = new TilemapPosition2D(cell.x, cell.y);
                if (last == position)
                {
                    continue;
                }
                if (last is { } previous)
                {
                    if (Math.Abs((long)previous.x - position.x) + Math.Abs((long)previous.y - position.y) > 65_536 - stroke.Count)
                    {
                        throw new InvalidOperationException("The brush stroke exceeds the cell budget. Zoom in and try again.");
                    }
                    stroke.AddRange(TilemapEditing2D.Trace(previous, position).Skip(1));
                }
                else
                {
                    stroke.Add(position);
                }
                last = position;
            }
            if (input.control == SceneTools2D.ERASE)
            {
                _ = TilemapEditing2D.Erase(m_asset, m_layerID, stroke);
            }
            else
            {
                _ = TilemapEditing2D.PaintStroke(m_asset, m_layerID, stroke, PaintValue());
            }
            m_changed = true;
        }

        private void Stroke(
            TilemapPosition2D start,
            float pitch,
            TilemapSelection2D bounds,
            Grid2D grid
        ) {
            if (ui.input.value == "press")
            {
                m_stroke = Guid.NewGuid().ToString("N");
                m_start = start;
                m_lastCell = null;
            }
            if (m_stroke is null || m_start != start)
            {
                return;
            }

            m_editGesture = m_stroke;
            float offset = grid.layout == GridLayout.Rectangle ? 0.5f : 0;
            GridCell delta = grid.LocalToCell(new Vector3(ui.input.x / pitch + offset, -ui.input.y / pitch + offset, 0));
            m_end = new TilemapPosition2D(
                Math.Clamp(start.x + delta.x, bounds.minimumX, bounds.maximumX),
                Math.Clamp(start.y + delta.y, bounds.minimumY, bounds.maximumY)
            );
            if (m_lastCell != m_end)
            {
                Paint(m_end);
                m_lastCell = m_end;
                m_changed |= m_tool is PaintTool.Brush or PaintTool.Erase;
            }
            if (ui.input.value == "release")
            {
                Finish(bounds);
                m_changed |= m_tool is PaintTool.Box or PaintTool.Fill or PaintTool.Move or PaintTool.Stamp;
                m_stroke = null;
                m_lastCell = null;
            }
        }

        private void Paint(TilemapPosition2D position)
        {
            if (m_tool == PaintTool.Brush)
            {
                _ = TilemapEditing2D.PaintStroke(
                    m_asset,
                    m_layerID,
                    TilemapEditing2D.Trace(m_lastCell ?? position, position),
                    PaintValue()
                );
            }
            else if (m_tool == PaintTool.Erase)
            {
                _ = TilemapEditing2D.Erase(m_asset, m_layerID, TilemapEditing2D.Trace(m_lastCell ?? position, position));
            }
            else if (m_tool == PaintTool.Pick && m_asset.TryGetCell(position.x, position.y, m_layerID, out TilemapCell2D cell))
            {
                m_tileID = cell.tileId;
                m_tint = cell.color;
                m_flipX = cell.flipX;
                m_flipY = cell.flipY;
                m_turns = cell.quarterTurns;
            }
            else if (m_tool == PaintTool.Select)
            {
                m_selection = new TilemapSelection2D(m_start.x, m_start.y, position.x, position.y);
            }
        }

        private void Finish(TilemapSelection2D bounds)
        {
            if (m_tool == PaintTool.Box)
            {
                _ = TilemapEditing2D.Box(m_asset, m_layerID, new TilemapSelection2D(m_start.x, m_start.y, m_end.x, m_end.y), PaintValue());
            }
            else if (m_tool == PaintTool.Fill)
            {
                _ = TilemapEditing2D.Fill(m_asset, m_layerID, m_start, bounds, PaintValue());
            }
            else if (m_tool == PaintTool.Move && m_selection is TilemapSelection2D selected)
            {
                int x = m_end.x - m_start.x;
                int y = m_end.y - m_start.y;
                _ = TilemapEditing2D.Move(m_asset, m_layerID, selected, x, y);
                m_selection = new TilemapSelection2D(
                    selected.minimumX + x,
                    selected.minimumY + y,
                    selected.maximumX + x,
                    selected.maximumY + y
                );
            }
            else if (m_tool == PaintTool.Stamp && m_stamp.Length > 0)
            {
                _ = TilemapEditing2D.Stamp(m_asset, m_layerID, m_end, m_stamp);
            }
        }

        private TilemapCell2D PaintValue()
            => new()
        {
            tileId = m_tileID,
            color = m_tint,
            flipX = m_flipX,
            flipY = m_flipY,
            quarterTurns = m_turns
        };

        private enum PaintTool
        {
            Brush,
            Erase,
            Pick,
            Box,
            Fill,
            Select,
            Move,
            Stamp
        }
    }
}
