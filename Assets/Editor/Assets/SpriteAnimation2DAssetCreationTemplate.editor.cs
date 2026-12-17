using InnoEditor.Assets;

namespace Inno.Plugin.Rendering2D;

/// <summary>
/// Creates an empty authorable Sprite Animation source.
/// </summary>
[AssetCreationMenu(
    Rendering2DIds.spriteAnimationCreation,
    "Rendering 2D/Sprites/Sprite Animation",
    ".ispriteanimation2d",
    "New Sprite Animation",
    groupOrder: 300,
    itemOrder: 200,
    separatorBeforeGroup: true
)]
public sealed class SpriteAnimation2DAssetCreationTemplate : AssetCreationTemplate<SpriteAnimation2DAsset>;
