using InnoEditor.Assets;

namespace Inno.Plugin.Rendering2D.Sprites;

/// <summary>
/// Creates a native companion asset for sprite regions.
/// </summary>
[AssetCreationMenu(
    "rendering2d.sprites.create-sheet",
    "Rendering 2D/Sprites/Sprite Sheet",
    ".ispritesheet2d",
    "New Sprite Sheet"
)]
public sealed class SpriteSheetCreationTemplate : AssetCreationTemplate<SpriteSheetAsset>;
