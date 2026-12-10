using System.Linq;
using InnoEditor.Assets;
using InnoEngine.Assets;

namespace Inno.Plugin.Rendering2D;
internal sealed partial class Rendering2DAssetDocumentProvider
{
    private sealed class TilemapDraft(Tilemap2DAsset asset) : Draft
    {
        private readonly Tilemap2DAsset m_asset = CopyContent(asset);
        internal override byte[] Capture() => EditorAssets.EncodeNative(m_asset);
        internal override void Restore(byte[] bytes)
        {
            Tilemap2DAsset restored = EditorAssets.DecodeNative<Tilemap2DAsset>(bytes);
            m_asset.tileSet = restored.tileSet;
            m_asset.cellSize = restored.cellSize;
            m_asset.chunkSize = restored.chunkSize;
            m_asset.layers = restored.layers;
            m_asset.chunks = restored.chunks;
        }

        internal override bool Save(AssetPath path)
        {
            m_asset.SetLayers(m_asset.layers);
            return Rendering2DAssets.SaveTilemap(path, CopyContent(m_asset));
        }

        private static Tilemap2DAsset CopyContent(Tilemap2DAsset source) => new()
        {
            tileSet = source.tileSet,
            cellSize = source.cellSize,
            chunkSize = source.chunkSize,
            layers = source.layers.ToArray(),
            chunks = source.chunks.Select(chunk => chunk with { cells = chunk.cells?.ToArray() ?? [] }).ToArray()
        };
    }
}
