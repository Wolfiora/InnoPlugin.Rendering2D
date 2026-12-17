using System;
using System.Collections.Generic;
using System.Linq;
using InnoEngine.Assets;
using InnoEngine.Mathematics;
using InnoEngine.Reflection;
using InnoEngine.Serialization;

namespace Inno.Plugin.Rendering2D;

/// <summary>
/// Stores stable ordinary, animated, and rule-tile definitions.
/// </summary>
[StableTypeID("193daaa8-f8d5-47aa-a771-f5f58bb880c2")]
public sealed class TileSet2DAsset : AssetObject
{
    private TileDefinition2D[] m_tiles = [];

    /// <summary>
    /// Gets or sets tile definitions in stable identity order.
    /// </summary>
    [SerializableProperty]
    public TileDefinition2D[] tiles
    {
        get => m_tiles;
        set => m_tiles = value?.OrderBy(static candidate => candidate.id).ToArray() ?? [];
    }

    /// <summary>
    /// Tries to resolve a tile by stable identity.
    /// </summary>
    /// <param name="id">
    /// Tile identity.
    /// </param>
    /// <param name="tile">
    /// Receives the matching tile definition.
    /// </param>
    /// <returns>
    /// <see langword="true"/> when a tile is defined.
    /// </returns>
    public bool TryGetTile(
        int id,
        out TileDefinition2D tile
    ) {
        int low = 0;
        int high = m_tiles.Length - 1;
        while (low <= high)
        {
            int middle = low + (high - low) / 2;
            int comparison = m_tiles[middle].id.CompareTo(id);
            if (comparison == 0)
            {
                tile = m_tiles[middle];
                return true;
            }
            if (comparison < 0)
            {
                low = middle + 1;
            }
            else
            {
                high = middle - 1;
            }
        }
        tile = default;
        return false;
    }

    /// <summary>
    /// Replaces tile definitions after validating identities and visual data.
    /// </summary>
    /// <param name="tiles">
    /// Complete tile definition set.
    /// </param>
    /// <exception cref="ArgumentException">
    /// Thrown when an identity, visual, animation, or rule is invalid.
    /// </exception>
    public void SetTiles(IEnumerable<TileDefinition2D> tiles)
    {
        ArgumentNullException.ThrowIfNull(tiles);
        TileDefinition2D[] values = tiles.ToArray();
        if (values.Any(static value => value.id < 0 || !HasVisual(value)))
        {
            throw new ArgumentException("Tiles require non-negative IDs and at least one assigned visual.", nameof(tiles));
        }
        if (values.Select(static value => value.id).Distinct().Count() != values.Length)
        {
            throw new ArgumentException("Tile IDs must be unique.", nameof(tiles));
        }
        if (values.Any(static value => (
            value.animation is not null
            && value.animation.Any(static frame => !frame.sprite.isAssigned || !float.IsFinite(frame.duration) || frame.duration <= 0f)
        ))
        ) {
            throw new ArgumentException("Animated tile frames require assigned sprites and positive durations.", nameof(tiles));
        }
        if (values.Any(static value => (
            value.rules is not null
            && value.rules.Any(static rule => !rule.sprite.isAssigned)
        ))
        ) {
            throw new ArgumentException("Rule-tile results require assigned sprites.", nameof(tiles));
        }
        m_tiles = values.OrderBy(static value => value.id).ToArray();
    }

    private static bool HasVisual(TileDefinition2D tile)
        => tile.sprite.isAssigned
           || tile.animation is { Length: > 0 }
           || tile.rules is { Length: > 0 };
}
