using Inno.Plugin.Rendering2D.Sprites;
using InnoEngine.Assets;
using InnoEngine.Mathematics;
using InnoEngine.Reflection;
using InnoEngine.Serialization;

namespace Inno.Plugin.Rendering2D.Tilemap;

/// <summary>
/// Defines one reusable visual for cells in a Tilemap.
/// </summary>
[StableTypeID("180dd86a-4781-4fee-a341-d14d28e895c6")]
public class TileAsset : AssetObject
{
    /// <summary>
    /// Gets or sets the Sprite displayed when no rule supplies a different Sprite.
    /// </summary>
    [SerializableProperty]
    public SpriteAsset? sprite { get; set; }

    /// <summary>
    /// Gets or sets the color multiplied with the Sprite color and Tilemap tint.
    /// </summary>
    [SerializableProperty]
    public Color color { get; set; } = Color.WHITE;

    /// <summary>
    /// Gets or sets the clockwise rotation in quarter turns.
    /// </summary>
    [SerializableProperty]
    public int quarterTurns { get; set; }

    /// <summary>
    /// Gets or sets whether to mirror the visual about the cell's vertical axis.
    /// </summary>
    [SerializableProperty]
    public bool flipX { get; set; }

    /// <summary>
    /// Gets or sets whether to mirror the visual about the cell's horizontal axis.
    /// </summary>
    [SerializableProperty]
    public bool flipY { get; set; }
}
