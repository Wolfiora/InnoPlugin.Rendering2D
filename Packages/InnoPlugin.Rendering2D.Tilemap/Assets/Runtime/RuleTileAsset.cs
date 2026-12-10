using InnoEngine.Reflection;
using InnoEngine.Serialization;

namespace Inno.Plugin.Rendering2D.Tilemap;

/// <summary>
/// Defines ordered neighbor rules with an inherited default Tile visual.
/// </summary>
[StableTypeID("cb80e80e-44e0-49fc-b2ba-fe13d360cad7")]
public sealed class RuleTileAsset : TileAsset
{
    /// <summary>
    /// Gets or sets the ordered rules. The first match supplies the cell's Sprite.
    /// </summary>
    [SerializableProperty]
    public TileRule[] rules { get; set; } = [];
}
