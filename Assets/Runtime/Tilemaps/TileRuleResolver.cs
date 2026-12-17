using System;

namespace Inno.Plugin.Rendering2D;

/// <summary>
/// Evaluates tile appearance for both authoring previews and rendered cells.
/// </summary>
public static class TileRuleResolver
{
    /// <summary>
    /// Selects the applicable rule, then samples the requested image at the supplied time.
    /// </summary>
    /// <param name="map">
    /// Map containing the neighboring cells.
    /// </param>
    /// <param name="layerID">
    /// Layer to query for neighbor relationships.
    /// </param>
    /// <param name="cell">
    /// A copy of the stored cell. On return its orientation includes the matched rule transform.
    /// </param>
    /// <param name="tile">
    /// Definition associated with the cell.
    /// </param>
    /// <param name="seconds">
    /// Elapsed playback time. Use zero to preview the initial image.
    /// </param>
    /// <returns>
    /// The rule image or the tile's own animated or static sprite if no rule matches.
    /// </returns>
    public static SpriteReference2D Resolve(
        Tilemap2DAsset map,
        int layerID,
        ref TilemapCell2D cell,
        TileDefinition2D tile,
        float seconds
    ) {
        ArgumentNullException.ThrowIfNull(map);
        int bestPriority = int.MinValue;
        SpriteReference2D best = default;
        TilemapCell2D oriented = cell;
        foreach (TileVisualRule2D rule in tile.rules ?? [])
        {
            if (rule.priority < bestPriority || !rule.sprite.isAssigned)
            {
                continue;
            }

            int count = rule.transform switch
            {
                TileRuleTransform.Rotated => 4,
                TileRuleTransform.MirrorX or TileRuleTransform.MirrorY => 2,
                _ => 1
            };
            for (int i = 0; i < count; i++)
            {
                int turns = rule.transform == TileRuleTransform.Rotated ? i : 0;
                bool flipX = rule.transform == TileRuleTransform.MirrorX && i != 0;
                bool flipY = rule.transform == TileRuleTransform.MirrorY && i != 0;
                if (!Matches(map, layerID, cell, rule.conditions ?? [], turns, flipX, flipY))
                {
                    continue;
                }

                bestPriority = rule.priority;
                best = Select(rule, cell, layerID, seconds);
                oriented = cell;
                oriented.quarterTurns = (cell.quarterTurns + turns) & 3;
                oriented.flipX ^= flipX;
                oriented.flipY ^= flipY;
                break;
            }
        }
        if (best.isAssigned)
        {
            cell = oriented;
            return best;
        }

        TileAnimationFrame2D[] animation = tile.animation ?? [];
        if (animation.Length == 0)
        {
            return tile.sprite;
        }
        float totalDuration = 0f;
        for (int index = 0; index < animation.Length; index++)
        {
            totalDuration += MathF.Max(0.000001f, animation[index].duration);
        }
        float time = seconds % totalDuration;
        for (int index = 0; index < animation.Length; index++)
        {
            time -= MathF.Max(0.000001f, animation[index].duration);
            if (time <= 0f)
            {
                return animation[index].sprite;
            }
        }
        return animation[^1].sprite;
    }

    private static SpriteReference2D Select(
        TileVisualRule2D rule,
        TilemapCell2D cell,
        int layer,
        float seconds
    ) {
        if (rule.output == TileRuleOutput.Fixed || rule.variants is not { Length: > 0 } variants)
        {
            return rule.sprite;
        }
        uint hash = unchecked(((((2_166_136_261u ^ (uint)cell.x) * 16_777_619u) ^ (uint)cell.y) * 16_777_619u
                               ^ (uint)layer) * 16_777_619u);
        uint frame = rule.output == TileRuleOutput.Random
                     ? hash ^ (hash >> 16)
                     : (uint)(Math.Max(0f, seconds) * Math.Max(0f, rule.framesPerSecond));
        int index = (int)(frame % (uint)(variants.Length + 1));
        return index == 0 ? rule.sprite : variants[index - 1];
    }

    private static bool Matches(
        Tilemap2DAsset map,
        int layerID,
        TilemapCell2D cell,
        TileNeighborCondition2D[] conditions,
        int turns,
        bool flipX,
        bool flipY
    ) {
        foreach (TileNeighborCondition2D condition in conditions)
        {
            long dx = flipX ? -(long)condition.x : condition.x;
            long dy = flipY ? -(long)condition.y : condition.y;
            for (int i = 0; i < turns; i++)
            {
                (dx, dy) = (dy, -dx);
            }
            long x = cell.x + dx;
            long y = cell.y + dy;
            TilemapCell2D neighbor = default;
            bool occupied = x is >= int.MinValue and <= int.MaxValue && y is >= int.MinValue and <= int.MaxValue
                            && map.TryGetCell((int)x, (int)y, layerID, out neighbor);
            bool matches = condition.rule switch
            {
                TileNeighborRule2D.Any => true,
                TileNeighborRule2D.Same => occupied && neighbor.tileId == cell.tileId,
                TileNeighborRule2D.Other => occupied && neighbor.tileId != cell.tileId,
                TileNeighborRule2D.Different => !occupied || neighbor.tileId != cell.tileId,
                TileNeighborRule2D.Empty => !occupied,
                TileNeighborRule2D.Occupied => occupied,
                _ => false
            };
            if (!matches)
            {
                return false;
            }
        }
        return true;
    }
}
