using InnoEngine.Mathematics;
using InnoEngine.Reflection;
using InnoEngine.Serialization;

namespace Inno.Plugin.Rendering2D.Tilemap;

/// <summary>
/// Stores one occupied address and its visual overrides in a scene Tilemap or Tile Palette.
/// </summary>
[StableTypeID("67d9232a-f450-403a-ac1b-0ca47260dd54")]
public record struct TilemapCell
{
    /// <summary>
    /// Gets the signed horizontal logical coordinate.
    /// </summary>
    [SerializableProperty]
    public int x { get; set; }

    /// <summary>
    /// Gets the signed vertical logical coordinate.
    /// </summary>
    [SerializableProperty]
    public int y { get; set; }

    /// <summary>
    /// Gets the signed depth logical coordinate.
    /// </summary>
    [SerializableProperty]
    public int z { get; set; }

    /// <summary>
    /// Gets the assigned Tile asset.
    /// </summary>
    [SerializableProperty]
    public TileAsset? tile { get; set; }

    /// <summary>
    /// Gets the color multiplier for this cell.
    /// </summary>
    [SerializableProperty]
    public Color color { get; set; } = Color.WHITE;

    /// <summary>
    /// Gets the additional clockwise rotation in quarter turns.
    /// </summary>
    [SerializableProperty]
    public int quarterTurns { get; set; }

    /// <summary>
    /// Gets whether this cell mirrors its Sprite horizontally.
    /// </summary>
    [SerializableProperty]
    public bool flipX { get; set; }

    /// <summary>
    /// Gets whether this cell mirrors its Sprite vertically.
    /// </summary>
    [SerializableProperty]
    public bool flipY { get; set; }

    /// <summary>
    /// Gets the combined Grid address.
    /// </summary>
    public GridCell address => new(x, y, z);

    /// <summary>
    /// Initializes an unassigned cell with its default visual overrides.
    /// </summary>
    public TilemapCell() { }
}
