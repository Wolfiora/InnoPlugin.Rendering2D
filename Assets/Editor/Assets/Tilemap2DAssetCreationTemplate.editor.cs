using InnoEditor.Assets;

namespace Inno.Plugin.Rendering2D;

/// <summary>
/// Creates an empty authorable Tilemap source.
/// </summary>
[AssetCreationMenu(
    Rendering2DIds.tilemapCreation,
    "Rendering 2D/World/Tilemap",
    ".itilemap2d",
    "New Tilemap",
    groupOrder: 300,
    itemOrder: 200,
    separatorBeforeGroup: true
)]
public sealed class Tilemap2DAssetCreationTemplate : AssetCreationTemplate<Tilemap2DAsset>;
