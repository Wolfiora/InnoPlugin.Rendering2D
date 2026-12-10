using InnoEngine.Assets;
using InnoEngine.Reflection;
using InnoEngine.Serialization;

namespace Inno.Plugin.Rendering2D.Tilemap;

/// <summary>
/// Stores reusable brush samples on a named Tile Palette grid.
/// </summary>
[StableTypeID("375e922b-38f2-4092-904f-1c54a19663f2")]
public sealed class TilePaletteAsset : AssetObject
{
    /// <summary>
    /// Gets or sets the ordered set of occupied palette cells.
    /// </summary>
    [SerializableProperty]
    public TilemapCell[] cells { get; set; } = [];
}
