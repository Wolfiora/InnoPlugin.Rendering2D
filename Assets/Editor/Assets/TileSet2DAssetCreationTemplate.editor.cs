using InnoEditor.Assets;

namespace Inno.Plugin.Rendering2D;

/// <summary>
/// Creates an empty authorable Tile Set source.
/// </summary>
[AssetCreationMenu(
    Rendering2DIds.tileSetCreation,
    "Rendering 2D/World/Tile Set",
    ".itileset2d",
    "New Tile Set",
    groupOrder: 300,
    itemOrder: 100,
    separatorBeforeGroup: true
)]
public sealed class TileSet2DAssetCreationTemplate : AssetCreationTemplate<TileSet2DAsset>;
