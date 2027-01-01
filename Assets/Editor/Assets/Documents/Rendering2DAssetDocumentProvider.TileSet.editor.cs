using System;
using System.Linq;
using InnoEditor.Assets;
using InnoEngine.Assets;
using InnoEngine.Mathematics;

namespace Inno.Plugin.Rendering2D;

public sealed partial class Rendering2DAssetDocumentProvider
{
    private sealed class TileSetDraft : Draft
    {
        private TileDefinition2D[] m_tiles = [];
        private int m_selected;
        private int m_rule;
        private int m_frame;
        private string m_newName = "Grass";

        protected override AssetObject Build(AssetObject source)
        {
            TileSet2DAsset asset = (TileSet2DAsset)source;
            m_tiles = CloneTiles(asset.tiles);
            m_changed = Draw();
            DrawSprites();
            if (m_changed)
            {
                asset.tiles = m_tiles;
            }
            return asset;
        }

        protected override void Release() => m_tiles = [];

        internal static string TileName(TileDefinition2D tile) => string.IsNullOrWhiteSpace(tile.name) ? $"Tile {tile.id}" : tile.name;

        private void EditSprite(
            string label,
            SpriteReference2D value,
            Action<SpriteReference2D> assign
        ) {
            if (m_sprites.Edit(ui, label, ref value))
            {
                assign(value);
                m_changed = true;
            }
            SpritePreview2D.Draw(ui, value, 96);
        }

        private void DrawSprites()
        {
            if (m_tiles.Length == 0)
            {
                return;
            }
            m_selected = Math.Clamp(m_selected, 0, m_tiles.Length - 1);
            EditSprite("Sprite", Selected().sprite, value => Update(Selected() with { sprite = value }));
            var color = Selected().color;
            if (ParticleKeys2DDrawer.Tint(ui, "Tint", ref color))
            {
                Update(Selected() with { color = color });
                m_changed = true;
            }
            TileDefinition2D tile = Selected();
            if (tile.rules is { Length: > 0 })
            {
                m_rule = Math.Clamp(m_rule, 0, tile.rules.Length - 1);
                EditSprite("Rule Result", Selected().rules[m_rule].sprite, value =>
                {
                    TileDefinition2D current = Selected();
                    current.rules[m_rule].sprite = value;
                    Update(current);
                });
                TileVisualRule2D rule = tile.rules[m_rule];
                if (rule.output != TileRuleOutput.Fixed && rule.variants is { } variants)
                {
                    for (int i = 0; i < variants.Length; i++)
                    {
                        int index = i;
                        EditSprite($"Variant {i + 1}", variants[i], value => variants[index] = value);
                    }
                }
            }

            if (tile.animation is { Length: > 0 })
            {
                m_frame = Math.Clamp(m_frame, 0, tile.animation.Length - 1);
                EditSprite("Frame Sprite", Selected().animation[m_frame].sprite, value =>
                {
                    TileDefinition2D current = Selected();
                    current.animation[m_frame].sprite = value;
                    Update(current);
                });
            }
        }

        private bool Draw()
        {
            bool changed = false;
            ui.Heading("Tile Definitions");
            ui.Label("Choose tiles by name. Map cells keep their numeric identities when a tile is renamed.");
            _ = ui.Text("New Tile", ref m_newName);
            if (ui.Button("Add Tile"))
            {
                int id = 0;
                while (m_tiles.Any(value => value.id == id))
                {
                    id = checked(id + 1);
                }
                m_tiles =
                [
                    ..m_tiles,
                    new TileDefinition2D
                    {
                        id = id,
                        name = m_newName.Trim(),
                        color = InnoEngine.Mathematics.Color.WHITE,
                        animation = [],
                        rules = [],
                        metadata = string.Empty
                    }
                ];
                m_selected = m_tiles.Length - 1;
                changed = true;
            }

            if (m_tiles.Length == 0)
            {
                ui.Label("Add a tile and assign a sprite. Animated and rule variants are optional.");
                return changed;
            }

            m_selected = Math.Clamp(m_selected, 0, m_tiles.Length - 1);
            ui.Choice("Tile", ref m_selected, m_tiles.Select(TileName).ToArray());

            TileDefinition2D tile = Selected();
            string name = tile.name ?? string.Empty;
            if (ui.Text("Name", ref name))
            {
                tile.name = name;
                changed = true;
            }

            if (ui.Button("Remove Tile"))
            {
                m_tiles = m_tiles.Where((
                    _,
                    index
                ) => index != m_selected).ToArray();
                m_selected = Math.Max(0, m_selected - 1);
                return true;
            }

            ui.Label("Removing a definition preserves its map cells as unresolved tiles.");
            ui.Heading("Animation");
            ui.Label("Variable-duration frames override the base sprite while the tile is visible.");
            tile.animation ??= [];
            if (ui.Button("Add Animation Frame"))
            {
                tile.animation =
                [
                    ..tile.animation,
                    new TileAnimationFrame2D
                    {
                        sprite = tile.sprite,
                        duration = 0.125f
                    }
                ];
                m_frame = tile.animation.Length - 1;
                changed = true;
            }

            ui.Choice(
                "Frame",
                ref m_frame,
                tile.animation.Select((
                    item,
                    index
                ) => $"Frame {index + 1} · {item.duration:0.###} s").ToArray()
            );

            if (tile.animation.Length > 0)
            {
                m_frame = Math.Clamp(m_frame, 0, tile.animation.Length - 1);
                float duration = tile.animation[m_frame].duration;
                if (ui.Float("Duration (s)", ref duration, 1f / 240f, 3600f))
                {
                    tile.animation[m_frame].duration = duration;
                    changed = true;
                }

                if (ui.Button("Remove Animation Frame"))
                {
                    tile.animation = tile.animation.Where((
                        _,
                        index
                    ) => index != m_frame).ToArray();
                    m_frame = Math.Max(0, m_frame - 1);
                    changed = true;
                }
            }

            ui.Heading("Neighbor Rules");
            ui.Label("Click neighbor cells to cycle Any / Same / Different / Empty / Occupied / Other. Higher priority wins.");
            tile.rules ??= [];
            if (ui.Button("Add Rule"))
            {
                tile.rules =
                [
                    ..tile.rules,
                    new TileVisualRule2D
                    {
                        sprite = tile.sprite,
                        conditions = []
                    }
                ];
                m_rule = tile.rules.Length - 1;
                changed = true;
            }

            ui.Choice(
                "Rule",
                ref m_rule,
                tile.rules.Select((
                    item,
                    index
                ) => $"Rule {index + 1} · priority {item.priority}").ToArray()
            );

            if (tile.rules.Length > 0)
            {
                m_rule = Math.Clamp(m_rule, 0, tile.rules.Length - 1);
                TileVisualRule2D rule = tile.rules[m_rule];
                int orientation = (int)rule.transform;
                int output = (int)rule.output;
                if (ui.Choice("Rule Transform", ref orientation, Enum.GetNames<TileRuleTransform>())
                    | ui.Choice("Rule Output", ref output, Enum.GetNames<TileRuleOutput>())
                ) {
                    rule.transform = (TileRuleTransform)orientation;
                    rule.output = (TileRuleOutput)output;
                    if (rule.output == TileRuleOutput.Animation && rule.framesPerSecond <= 0)
                    {
                        rule.framesPerSecond = 8f;
                    }
                    changed = true;
                }
                if (rule.output == TileRuleOutput.Animation)
                {
                    float rate = rule.framesPerSecond;
                    if (ui.Float("Images per second", ref rate, 0.01f, 240f))
                    {
                        rule.framesPerSecond = rate;
                        changed = true;
                    }
                }
                if (rule.output != TileRuleOutput.Fixed)
                {
                    rule.variants ??= [];
                    if (ui.Button("Add Variant"))
                    {
                        rule.variants = [.. rule.variants, rule.sprite];
                        changed = true;
                    }
                    if (rule.variants.Length > 0 && ui.Button("Remove Last Variant"))
                    {
                        rule.variants = rule.variants[..^1];
                        changed = true;
                    }
                }

                int priority = rule.priority;
                if (ui.Integer("Priority", ref priority))
                {
                    rule.priority = priority;
                    changed = true;
                }

                System.Collections.Generic.List<TileNeighborCondition2D> conditions = (rule.conditions ?? []).ToList();
                float edge = MathF.Min(70f, MathF.Max(1f, (ui.width - 8f) / 3f));
                ui.Add(new AssetEditorItem(ui.NextID("canvas"), "canvas", string.Empty, bounds: [ui.width, 3 * (edge + 2)]));
                for (int y = 1; y >= -1; y--)
                {
                    for (int x = -1; x <= 1; x++)
                    {
                        float[] bounds = [(x + 1) * (edge + 2), (1 - y) * (edge + 2), edge, edge];
                        if (x == 0 && y == 0)
                        {
                            ui.Add(new AssetEditorItem(string.Empty, "caption", "Tile", "#EEEEEE", bounds));
                            continue;
                        }

                        int found = conditions.FindIndex(item => item.x == x && item.y == y);
                        TileNeighborRule2D match = found < 0 ? TileNeighborRule2D.Any : conditions[found].rule;
                        string id = $"neighbor/{x}/{y}";
                        ui.Add(new AssetEditorItem(id, "button", match.ToString(), "#EEEEEE", bounds));
                        if (ui.input.control == id && ui.input.value == "press")
                        {
                            var condition = new TileNeighborCondition2D
                            {
                                x = x,
                                y = y,
                                rule = (TileNeighborRule2D)(((int)match + 1) % 6)
                            };
                            if (found < 0)
                            {
                                conditions.Add(condition);
                            }
                            else
                            {
                                conditions[found] = condition;
                            }
                            changed = true;
                        }
                    }
                }

                ui.Add(new AssetEditorItem(ui.NextID("end"), "end", string.Empty));
                rule.conditions = conditions.Where(item => item.rule != TileNeighborRule2D.Any).ToArray();
                tile.rules[m_rule] = rule;
                if (ui.Button("Remove Rule"))
                {
                    tile.rules = tile.rules.Where((
                        _,
                        index
                    ) => index != m_rule).ToArray();
                    m_rule = Math.Max(0, m_rule - 1);
                    changed = true;
                }
            }

            ui.Heading("Gameplay Metadata");
            ui.Label("Optional domain data. Rendering does not interpret it.");
            string metadata = tile.metadata ?? string.Empty;
            if (ui.Text("Metadata", ref metadata))
            {
                tile.metadata = metadata;
                changed = true;
            }

            Update(tile);
            return changed;
        }

        private TileDefinition2D Selected() => m_tiles[m_selected];

        private void Update(TileDefinition2D tile) => m_tiles[m_selected] = tile;

        private static TileDefinition2D[] CloneTiles(TileDefinition2D[] source)
            => source
                .Select(
                    tile => tile with
                    {
                        animation = tile.animation?.ToArray() ?? [],
                        rules = tile.rules?.Select(rule => rule with
                        {
                            conditions = rule.conditions?.ToArray() ?? [],
                            variants = rule.variants?.ToArray() ?? []
                        }).ToArray() ?? []
                    }
                )
                .ToArray();
    }
}
