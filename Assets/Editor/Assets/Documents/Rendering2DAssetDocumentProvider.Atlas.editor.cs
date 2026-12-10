using System;
using System.Collections.Generic;
using System.Linq;
using InnoEditor.Assets;
using InnoEngine.Assets;
using InnoEngine.Rendering;

namespace Inno.Plugin.Rendering2D;
internal sealed partial class Rendering2DAssetDocumentProvider
{
    private sealed class AtlasDraft(SpriteAtlas2DAsset asset) : Draft
    {
        private SpriteAtlasPackingSettings2D m_packing = asset.packing;
        private SpriteAtlasSource2D[] m_sources = asset.sources.ToArray();
        private SpriteAtlasPage2D[] m_pages = asset.pages.ToArray();
        private SpriteRegion2D[] m_regions = asset.regions.ToArray();
        private readonly List<SpriteAtlasSlice2D> m_slices = asset.slices.Select(CloneSlice).ToList();
        internal override byte[] Capture() => EditorAssets.EncodeNative(CreateAsset(normalize: false));
        internal override void Restore(byte[] bytes)
        {
            SpriteAtlas2DAsset restored = EditorAssets.DecodeNative<SpriteAtlas2DAsset>(bytes);
            m_packing = restored.packing;
            m_sources = restored.sources.ToArray();
            m_pages = restored.pages.ToArray();
            m_regions = restored.regions.ToArray();
            m_slices.Clear();
            m_slices.AddRange(restored.slices.Select(CloneSlice));
        }

        internal override bool Save(AssetPath path)
        {
            SpriteAtlas2DAsset value = CreateAsset(normalize: true);
            value.SetSlices(value.slices);
            return Rendering2DAssets.SaveAtlas(path, value);
        }

        private SpriteAtlas2DAsset CreateAsset(bool normalize)
        {
            SpriteAtlasPackingSettings2D packing = m_packing;
            if (normalize)
            {
                packing.maximumWidth = Math.Max(1, packing.maximumWidth);
                packing.maximumHeight = Math.Max(1, packing.maximumHeight);
                packing.padding = Math.Max(0, packing.padding);
                packing.extrude = Math.Max(0, packing.extrude);
            }

            return new SpriteAtlas2DAsset
            {
                packing = packing,
                sources = m_sources,
                slices = m_slices.Select(CloneSlice).ToArray(),
                pages = m_pages,
                regions = m_regions
            };
        }
        private static SpriteAtlasSlice2D CloneSlice(SpriteAtlasSlice2D source)
        {
            source.outline = source.outline?.ToArray() ?? [];
            return source;
        }
    }
}
