using Inno.Plugin.Rendering2D.Sprites;
using InnoEngine.Serialization;

namespace Inno.Plugin.Rendering2D.Tilemap;

/// <summary>
/// Defines one ordered neighbor rule and its matching Sprite output.
/// </summary>
public sealed class TileRule
{
    /// <summary>
    /// Gets or sets eight neighbor conditions in row-major order from top left, excluding the center.
    /// </summary>
    [SerializableProperty]
    public TileNeighbor[] neighbors { get; set; } = new TileNeighbor[8];

    /// <summary>
    /// Gets or sets the transformations considered when matching this rule.
    /// </summary>
    [SerializableProperty]
    public TileRuleTransform transform { get; set; }

    /// <summary>
    /// Gets or sets how the rule selects a Sprite from its ordered list.
    /// </summary>
    [SerializableProperty]
    public TileRuleOutput output { get; set; }

    /// <summary>
    /// Gets or sets the Sprite list used for fixed, random or animated output.
    /// </summary>
    [SerializableProperty]
    public SpriteAsset?[] sprites { get; set; } = [];
}

/// <summary>
/// Describes the expected Tile at one neighbor offset.
/// </summary>
public enum TileNeighbor
{
    /// <summary>
    /// Accepts any neighbor, including an empty cell.
    /// </summary>
    Any,

    /// <summary>
    /// Accepts the same Tile asset.
    /// </summary>
    Same,

    /// <summary>
    /// Accepts another occupied Tile asset.
    /// </summary>
    Other,

    /// <summary>
    /// Accepts any occupied cell.
    /// </summary>
    Occupied,

    /// <summary>
    /// Accepts an empty cell.
    /// </summary>
    Empty
}

/// <summary>
/// Describes additional orientations allowed when testing neighbors.
/// </summary>
public enum TileRuleTransform
{
    /// <summary>
    /// Uses the authored orientation only.
    /// </summary>
    Fixed,

    /// <summary>
    /// Tests all four quarter turns starting at the authored orientation.
    /// </summary>
    Rotated,

    /// <summary>
    /// Tests the authored orientation and its horizontal mirror.
    /// </summary>
    MirrorX,

    /// <summary>
    /// Tests the authored orientation and its vertical mirror.
    /// </summary>
    MirrorY
}

/// <summary>
/// Describes how a matching rule chooses its Sprite.
/// </summary>
public enum TileRuleOutput
{
    /// <summary>
    /// Uses the first Sprite in the list.
    /// </summary>
    Fixed,

    /// <summary>
    /// Uses a deterministic, cell-specific Sprite.
    /// </summary>
    Random,

    /// <summary>
    /// Loops the Sprite list at the Tilemap's animation frame rate.
    /// </summary>
    Animation
}
