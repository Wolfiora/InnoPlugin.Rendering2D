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
            form.changed = Draw();
            DrawSprites();
            if (form.changed)
            {
                asset.tiles = m_tiles;
            }
            return asset;
        }

        protected override void Release() => m_tiles = [];

        internal static string TileName(TileDefinition2D tile) => string.IsNullOrWhiteSpace(tile.name) ? $"Tile {tile.id}" : tile.name;

        private void DrawSprites()
        {
            if (m_tiles.Length == 0)
            {
                return;
            }
            m_selected = Math.Clamp(m_selected, 0, m_tiles.Length - 1);
            form.Property("Sprite", Selected().sprite, value => Update(Selected() with { sprite = value }));
            form.Property("Tint", Selected().color, value => Update(Selected() with { color = value }));
            TileDefinition2D tile = Selected();
            if (tile.rules is { Length: > 0 })
            {
                m_rule = Math.Clamp(m_rule, 0, tile.rules.Length - 1);
                form.Property("Rule Result", Selected().rules[m_rule].sprite, value =>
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
                        form.Property($"Variant {i + 1}", variants[i], value => variants[index] = value);
                    }
                }
            }

            if (tile.animation is { Length: > 0 })
            {
                m_frame = Math.Clamp(m_frame, 0, tile.animation.Length - 1);
                form.Property("Frame Sprite", Selected().animation[m_frame].sprite, value =>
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
            form.Heading("Tile Definitions");
            form.Hint("Choose tiles by name. Map cells keep their numeric identities when a tile is renamed.");
            _ = form.Text("New Tile", ref m_newName);
            if (form.Button("Add Tile"))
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
                form.Hint("Add a tile and assign a sprite. Animated and rule variants are optional.");
                return changed;
            }

            m_selected = Math.Clamp(m_selected, 0, m_tiles.Length - 1);
            form.Index("Tile", ref m_selected, m_tiles.Select(TileName).ToArray());

            TileDefinition2D tile = Selected();
            string name = tile.name ?? string.Empty;
            if (form.Text("Name", ref name))
            {
                tile.name = name;
                changed = true;
            }

            if (form.Button("Remove Tile"))
            {
                m_tiles = m_tiles.Where((
                    _,
                    index
                ) => index != m_selected).ToArray();
                m_selected = Math.Max(0, m_selected - 1);
                return true;
            }

            form.Hint("Removing a definition preserves its map cells as unresolved tiles.");
            form.Heading("Animation");
            form.Hint("Variable-duration frames override the base sprite while the tile is visible.");
            tile.animation ??= [];
            if (form.Button("Add Animation Frame"))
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

            form.Index(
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
                if (form.Float("Duration (s)", ref duration, 1f / 240f, 3600f))
                {
                    tile.animation[m_frame].duration = duration;
                    changed = true;
                }

                if (form.Button("Remove Animation Frame"))
                {
                    tile.animation = tile.animation.Where((
                        _,
                        index
                    ) => index != m_frame).ToArray();
                    m_frame = Math.Max(0, m_frame - 1);
                    changed = true;
                }
            }

            form.Heading("Neighbor Rules");
            form.Hint("Click neighbor cells to cycle Any / Same / Different / Empty / Occupied / Other. Higher priority wins.");
            tile.rules ??= [];
            if (form.Button("Add Rule"))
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

            form.Index(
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
                if (form.Index("Rule Transform", ref orientation, Enum.GetNames<TileRuleTransform>())
                    | form.Index("Rule Output", ref output, Enum.GetNames<TileRuleOutput>())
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
                    if (form.Float("Images per second", ref rate, 0.01f, 240f))
                    {
                        rule.framesPerSecond = rate;
                        changed = true;
                    }
                }
                if (rule.output != TileRuleOutput.Fixed)
                {
                    rule.variants ??= [];
                    if (form.Button("Add Variant"))
                    {
                        rule.variants = [.. rule.variants, rule.sprite];
                        changed = true;
                    }
                    if (rule.variants.Length > 0 && form.Button("Remove Last Variant"))
                    {
                        rule.variants = rule.variants[..^1];
                        changed = true;
                    }
                }

                int priority = rule.priority;
                if (form.Integer("Priority", ref priority))
                {
                    rule.priority = priority;
                    changed = true;
                }

                System.Collections.Generic.List<TileNeighborCondition2D> conditions = (rule.conditions ?? []).ToList();
                float edge = MathF.Min(70f, MathF.Max(1f, (form.width - 8f) / 3f));
                form.Canvas(3 * (edge + 2));
                for (int y = 1; y >= -1; y--)
                {
                    for (int x = -1; x <= 1; x++)
                    {
                        float[] bounds = [(x + 1) * (edge + 2), (1 - y) * (edge + 2), edge, edge];
                        if (x == 0 && y == 0)
                        {
                            form.items.Add(new AssetEditorItem(string.Empty, "caption", "Tile", "#EEEEEE", bounds));
                            continue;
                        }

                        int found = conditions.FindIndex(item => item.x == x && item.y == y);
                        TileNeighborRule2D match = found < 0 ? TileNeighborRule2D.Any : conditions[found].rule;
                        string id = $"neighbor/{x}/{y}";
                        form.items.Add(new AssetEditorItem(id, "button", match.ToString(), "#EEEEEE", bounds));
                        if (form.input.control == id && form.input.value == "press")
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

                form.EndCanvas();
                rule.conditions = conditions.Where(item => item.rule != TileNeighborRule2D.Any).ToArray();
                tile.rules[m_rule] = rule;
                if (form.Button("Remove Rule"))
                {
                    tile.rules = tile.rules.Where((
                        _,
                        index
                    ) => index != m_rule).ToArray();
                    m_rule = Math.Max(0, m_rule - 1);
                    changed = true;
                }
            }

            form.Heading("Gameplay Metadata");
            form.Hint("Optional domain data. Rendering does not interpret it.");
            string metadata = tile.metadata ?? string.Empty;
            if (form.Text("Metadata", ref metadata))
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
