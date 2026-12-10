using Inno.Plugin.Rendering2D.Sprites;

namespace Inno.Plugin.Rendering2D.Tilemap;

/// <summary>
/// Describes the Tile visual after applying a matching neighbor rule.
/// </summary>
/// <param name="sprite">
/// The selected Sprite, if one was authored.
/// </param>
/// <param name="quarterTurns">
/// The clockwise orientation in quarter turns.
/// </param>
/// <param name="flipX">
/// Whether to mirror the Sprite horizontally before rotation.
/// </param>
/// <param name="flipY">
/// Whether to mirror the Sprite vertically before rotation.
/// </param>
public readonly record struct TileVisual(
    SpriteAsset? sprite,
    int quarterTurns,
    bool flipX,
    bool flipY
);
