using InnoEditor.Assets;

namespace Inno.Plugin.Rendering2D;

/// <summary>
/// Creates an empty authorable Sprite Atlas source.
/// </summary>
[AssetCreationMenu(
    Rendering2DIds.spriteAtlasCreation,
    "Rendering 2D/Sprites/Sprite Atlas",
    ".ispriteatlas2d",
    "New Sprite Atlas",
    groupOrder: 300,
    itemOrder: 100,
    separatorBeforeGroup: true
)]
public sealed class SpriteAtlas2DAssetCreationTemplate : AssetCreationTemplate<SpriteAtlas2DAsset>;
