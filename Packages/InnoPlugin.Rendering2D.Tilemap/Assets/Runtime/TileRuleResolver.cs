using System;
using Inno.Plugin.Rendering2D.Sprites;

namespace Inno.Plugin.Rendering2D.Tilemap;

/// <summary>
/// Resolves ordered Rule Tile matches independently of the renderer and editor.
/// </summary>
public static class TileRuleResolver
{
    private static readonly GridCell[] OFFSETS =
    [
        new(-1, 1), new(0, 1), new(1, 1),
        new(-1, 0), new(1, 0),
        new(-1, -1), new(0, -1), new(1, -1)
    ];

    /// <summary>
    /// Gets the neighbor offset for a matrix index.
    /// </summary>
    /// <param name="index">
    /// A row-major index between zero and seven, excluding the center.
    /// </param>
    /// <returns>
    /// The signed neighbor offset relative to the center.
    /// </returns>
    public static GridCell GetOffset(int index) => OFFSETS[index];

    /// <summary>
    /// Selects the first matching visual for one Tilemap cell.
    /// </summary>
    /// <param name="tile">
    /// The occupied Tile at the center of the matrix.
    /// </param>
    /// <param name="cell">
    /// The center's signed coordinates.
    /// </param>
    /// <param name="readTile">
    /// A lookup for adjacent Tile references.
    /// </param>
    /// <param name="animationFrame">
    /// The current non-negative animation frame.
    /// </param>
    /// <returns>
    /// The selected Sprite and its local orientation, or the Tile's default visual.
    /// </returns>
    public static TileVisual Resolve(
        TileAsset tile,
        GridCell cell,
        Func<GridCell, TileAsset?> readTile,
        ulong animationFrame
    ) {
        ArgumentNullException.ThrowIfNull(tile);
        ArgumentNullException.ThrowIfNull(readTile);
        if (tile is RuleTileAsset ruleTile)
        {
            foreach (TileRule rule in ruleTile.rules)
            {
                int count = rule.transform switch
                {
                    TileRuleTransform.Rotated => 4,
                    TileRuleTransform.MirrorX or TileRuleTransform.MirrorY => 2,
                    _ => 1
                };
                for (int variation = 0; variation < count; variation++)
                {
                    int turns = rule.transform == TileRuleTransform.Rotated ? variation : 0;
                    bool mirrorX = rule.transform == TileRuleTransform.MirrorX && variation != 0;
                    bool mirrorY = rule.transform == TileRuleTransform.MirrorY && variation != 0;
                    if (Matches(tile, cell, readTile, rule.neighbors, turns, mirrorX, mirrorY))
                    {
                        SpriteAsset? sprite = SelectSprite(rule, cell, animationFrame);
                        return new TileVisual(sprite ?? tile.sprite, (tile.quarterTurns + turns) & 3,
                            tile.flipX ^ mirrorX, tile.flipY ^ mirrorY);
                    }
                }
            }
        }
        return new TileVisual(tile.sprite, tile.quarterTurns & 3, tile.flipX, tile.flipY);
    }

    private static bool Matches(
        TileAsset tile,
        GridCell cell,
        Func<GridCell, TileAsset?> readTile,
        TileNeighbor[] conditions,
        int turns,
        bool mirrorX,
        bool mirrorY
    ) {
        if (conditions.Length != OFFSETS.Length)
        {
            return false;
        }
        for (int index = 0; index < OFFSETS.Length; index++)
        {
            TileNeighbor condition = conditions[index];
            if (condition == TileNeighbor.Any)
            {
                continue;
            }
            GridCell offset = OFFSETS[index];
            int x = mirrorX ? -offset.x : offset.x;
            int y = mirrorY ? -offset.y : offset.y;
            (x, y) = turns switch
            {
                1 => (y, -x),
                2 => (-x, -y),
                3 => (-y, x),
                _ => (x, y)
            };
            long adjacentX = (long)cell.x + x;
            long adjacentY = (long)cell.y + y;
            TileAsset? neighbor = adjacentX is >= int.MinValue and <= int.MaxValue
                                  && adjacentY is >= int.MinValue and <= int.MaxValue
                ? readTile(new GridCell((int)adjacentX, (int)adjacentY, cell.z))
                : null;
            bool same = ReferenceEquals(tile, neighbor)
                        || (tile.identity.persistentID != Guid.Empty
                            && tile.identity.persistentID == neighbor?.identity.persistentID);
            bool matched = condition switch
            {
                TileNeighbor.Same => same,
                TileNeighbor.Other => neighbor is not null && !same,
                TileNeighbor.Occupied => neighbor is not null,
                TileNeighbor.Empty => neighbor is null,
                _ => false
            };
            if (!matched)
            {
                return false;
            }
        }
        return true;
    }

    private static SpriteAsset? SelectSprite(
        TileRule rule,
        GridCell cell,
        ulong frame
    ) {
        if (rule.sprites.Length == 0)
        {
            return null;
        }
        ulong index = rule.output switch
        {
            TileRuleOutput.Random => Hash(cell),
            TileRuleOutput.Animation => frame,
            _ => 0
        };
        return rule.sprites[(int)(index % (ulong)rule.sprites.Length)];
    }

    private static uint Hash(GridCell cell)
    {
        unchecked
        {
            uint hash = (2166136261u ^ (uint)cell.x) * 16777619u;
            hash = (hash ^ (uint)cell.y) * 16777619u;
            hash = (hash ^ (uint)cell.z) * 16777619u;
            return hash ^ (hash >> 16);
        }
    }
}
