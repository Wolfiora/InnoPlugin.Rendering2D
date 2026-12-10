using InnoEditor.Assets;

namespace Inno.Plugin.Rendering2D.Tilemap;

/// <summary>
/// Creates an editable Tile source.
/// </summary>
[AssetCreationMenu("rendering2d.tilemap.create-tile", "Rendering 2D/Tilemap/Tile", ".itile2d", "New Tile")]
public sealed class TileCreationTemplate : AssetCreationTemplate<TileAsset>;

/// <summary>
/// Creates an editable Rule Tile source.
/// </summary>
[AssetCreationMenu("rendering2d.tilemap.create-rule-tile", "Rendering 2D/Tilemap/Rule Tile", ".iruletile2d", "New Rule Tile")]
public sealed class RuleTileCreationTemplate : AssetCreationTemplate<RuleTileAsset>;

/// <summary>
/// Creates an editable Tile Palette source.
/// </summary>
[AssetCreationMenu("rendering2d.tilemap.create-palette", "Rendering 2D/Tilemap/Tile Palette", ".itilepalette2d", "New Tile Palette")]
public sealed class TilePaletteCreationTemplate : AssetCreationTemplate<TilePaletteAsset>;
