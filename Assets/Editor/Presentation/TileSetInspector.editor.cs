using System;
using System.Linq;
using Avalonia.Controls;
using InnoEditor.Aavalonia;
using InnoEditor.Interactions;
using InnoEditor.Rendering;
using InnoEngine.Mathematics;
using InnoEngine.Rendering;

namespace Inno.Plugin.Rendering2D;

/// <summary>
/// Presents tile definitions, animation frames, and neighbor rules.
/// </summary>
/// <param name="previews">
/// Editor-owned sprite rendering.
/// </param>
/// <param name="controls">
/// Factory for view-lifetime preview surfaces.
/// </param>
[EditorInspector(typeof(TileSet2DAsset))]
public sealed class TileSetInspector(
    IEditorPreviewService previews,
    AvaloniaPreviewControls controls
) : Rendering2DDocumentInspector<TileSet2DAsset>
{
    /// <inheritdoc/>
    protected override void AddReferences(
        EditorPanelContent content,
        Rendering2DDocumentView<TileSet2DAsset> document,
        TileSet2DAsset value
    ) {
        foreach (TileDefinition2D tile in value.tiles)
        {
            document.Reference(content, Name(tile) + " Texture", tile.sprite.texture, (asset, next) =>
                ChangeTile(asset, tile.id, item => item with { sprite = new SpriteReference2D { texture = next } }));
            document.Reference(content, Name(tile) + " Atlas", tile.sprite.atlas, (asset, next) =>
                ChangeTile(asset, tile.id, item => item with
                {
                    sprite = new SpriteReference2D { atlas = next, regionId = next?.regions.FirstOrDefault().id ?? default }
                }));
        }
    }

    /// <inheritdoc/>
    protected override Control CreateView(
        Rendering2DDocumentView<TileSet2DAsset> document,
        TileSet2DAsset value,
        Action<Action> submit
    ) {
        var root = new Decorator();
        int selected = value.tiles.FirstOrDefault().id;
        Rebuild();
        return root;

        void Rebuild()
        {
            var view = new Rendering2DDocumentFields<TileSet2DAsset>(document, submit);
            root.Child = view.fields;
            view.Section("Tile Definitions");
            view.Button("Add Tile", () => Change("Add Tile", asset =>
            {
                int id = 0;
                while (asset.TryGetTile(id, out _))
                    id = checked(id + 1);
                selected = id;
                asset.tiles = [..asset.tiles, new TileDefinition2D { id = id, name = $"Tile {id}", color = Color.WHITE, animation = [], rules = [], metadata = "" }];
            }));
            if (value.tiles.Length == 0)
                return;
            int selectedIndex = Array.FindIndex(value.tiles, tile => tile.id == selected);
            TileDefinition2D tile = value.tiles[Math.Max(0, selectedIndex)];
            selected = tile.id;
            var picker = new ComboBox { ItemsSource = value.tiles.Select(Name).ToArray(), SelectedIndex = Math.Max(0, selectedIndex) };
            picker.SelectionChanged += (_, _) =>
            {
                if (picker.SelectedIndex >= 0)
                {
                    selected = value.tiles[picker.SelectedIndex].id;
                    Rebuild();
                }
            };
            view.Row("Tile", picker);
            if (document.context.modules.TryGet(out Rendering2DSpritePreviewModule? thumbnails))
                view.fields.Children.Add(thumbnails.CreateThumbnail(previews, controls, () => tile.sprite, 96));
            view.Text("Name", tile.name, (asset, next) => ChangeTile(asset, tile.id, item => item with { name = next }));
            view.Text("Metadata", tile.metadata, (asset, next) => ChangeTile(asset, tile.id, item => item with { metadata = next }));
            view.Button("Remove Tile", () => Change("Remove Tile", asset => asset.tiles = asset.tiles.Where(item => item.id != tile.id).ToArray()));
            view.Section("Animation");
            view.Button("Add Animation Frame", () => Change("Add Tile Frame", asset => ChangeTile(asset, tile.id, item => item with
            {
                animation = [..item.animation ?? [], new TileAnimationFrame2D { sprite = item.sprite, duration = 0.125f }]
            })));
            TileAnimationFrame2D[] frames = tile.animation ?? [];
            for (int i = 0; i < frames.Length; i++)
            {
                int index = i;
                view.Float($"Frame {i + 1} Duration", frames[i].duration, (asset, next) => ChangeTile(asset, tile.id, item =>
                {
                    if (index < item.animation.Length)
                        item.animation[index].duration = next;
                    return item;
                }), 0.004167m, 3600);
                view.Button($"Remove Frame {i + 1}", () => Change("Remove Tile Frame", asset => ChangeTile(asset, tile.id, item => item with
                {
                    animation = item.animation.Where((_, position) => position != index).ToArray()
                })));
            }

            view.Section("Neighbor Rules");
            view.Button("Add Rule", () => Change("Add Tile Rule", asset => ChangeTile(asset, tile.id, item => item with
            {
                rules = [..item.rules ?? [], new TileVisualRule2D { sprite = item.sprite, conditions = [] }]
            })));
            TileVisualRule2D[] rules = tile.rules ?? [];
            for (int i = 0; i < rules.Length; i++)
            {
                int index = i;
                TileVisualRule2D rule = rules[i];
                view.Integer($"Rule {i + 1} Priority", rule.priority, (asset, next) =>
                    ChangeRule(asset, tile.id, index, item => item with { priority = next }));
                for (int y = 1; y >= -1; y--)
                for (int x = -1; x <= 1; x++)
                {
                    if (x == 0 && y == 0)
                        continue;
                    int horizontal = x;
                    int vertical = y;
                    TileNeighborRule2D current = (rule.conditions ?? []).FirstOrDefault(item => item.x == x && item.y == y).rule;
                    view.Choice($"Neighbor ({x}, {y})", current, (asset, next) => ChangeRule(asset, tile.id, index, item =>
                    {
                        var conditions = (item.conditions ?? []).Where(condition =>
                            condition.x != horizontal || condition.y != vertical);
                        if (next != TileNeighborRule2D.Any)
                            conditions = conditions.Append(new TileNeighborCondition2D { x = horizontal, y = vertical, rule = next });
                        return item with { conditions = conditions.ToArray() };
                    }));
                }
                view.Button($"Remove Rule {i + 1}", () => Change("Remove Tile Rule", asset => ChangeTile(asset, tile.id, item => item with
                {
                    rules = item.rules.Where((_, position) => position != index).ToArray()
                })));
            }
        }

        void Change(
            string name,
            Action<TileSet2DAsset> edit
        ) {
            document.Edit(name, edit);
            value = document.Read() ?? value;
            Rebuild();
        }
    }

    private static string Name(TileDefinition2D tile) => string.IsNullOrWhiteSpace(tile.name) ? $"Tile {tile.id}" : tile.name;

    private static void ChangeTile(
        TileSet2DAsset asset,
        int id,
        Func<TileDefinition2D, TileDefinition2D> edit
    ) {
        int index = Array.FindIndex(asset.tiles, value => value.id == id);
        if (index >= 0)
            asset.tiles[index] = edit(asset.tiles[index]);
    }

    private static void ChangeRule(
        TileSet2DAsset asset,
        int tile,
        int index,
        Func<TileVisualRule2D, TileVisualRule2D> edit
    ) => ChangeTile(asset, tile, item =>
    {
        if (index < item.rules.Length)
            item.rules[index] = edit(item.rules[index]);
        return item;
    });
}
