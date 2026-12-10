using System;
using System.Linq;
using InnoEditor.Assets;
using InnoEngine.Assets;
using InnoEngine.Mathematics;

namespace Inno.Plugin.Rendering2D;
internal sealed partial class Rendering2DAssetDocumentProvider
{
    private sealed class TileSetDraft(TileSet2DAsset asset) : Draft
    {
        private TileDefinition2D[] m_tiles = CloneTiles(asset.tiles);
        internal override byte[] Capture() => EditorAssets.EncodeNative(new TileSet2DAsset { tiles = CloneTiles(m_tiles) });
        internal override void Restore(byte[] bytes) => m_tiles = CloneTiles(EditorAssets.DecodeNative<TileSet2DAsset>(bytes).tiles);
        internal override bool Save(AssetPath path)
        {
            var result = new TileSet2DAsset();
            result.SetTiles(CloneTiles(m_tiles));
            return Rendering2DAssets.SaveTileSet(path, result);
        }
        private static TileDefinition2D[] CloneTiles(TileDefinition2D[] source) => source.Select(tile => tile with { animation = tile.animation?.ToArray() ?? [], rules = tile.rules?.Select(rule => rule with { conditions = rule.conditions?.ToArray() ?? [] }).ToArray() ?? [] }).ToArray();
    }
}
