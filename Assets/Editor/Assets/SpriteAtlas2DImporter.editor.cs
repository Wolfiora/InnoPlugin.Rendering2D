using System;
using System.Collections.Generic;
using System.Linq;
using InnoEditor.Assets;
using InnoEditor.Rendering.Assets;
using InnoEngine.Assets;

namespace Inno.Plugin.Rendering2D;

[AssetImporter(Rendering2DIds.spriteAtlasImporter)]
internal sealed class SpriteAtlas2DImporter() : NativeAssetImporter<SpriteAtlas2DAsset>(".ispriteatlas2d"), INativeAssetBaker
{
    /// <inheritdoc/>
    public void Bake(
        AssetObject asset,
        Func<Guid, ReadOnlyMemory<byte>> readSource,
        IDictionary<string, byte[]> outputs
    ) {
        SpriteAtlas2DAsset atlas = (SpriteAtlas2DAsset)asset;
        SpriteAtlasCompositionResult2D composition = SpriteAtlasComposer2D.Compose(
            atlas,
            texture => readSource(texture.identity.persistentID)
        );
        atlas.SetPages(composition.pages.Select(static page => page.page));
        atlas.SetRegions(composition.regions);
        foreach (SpriteAtlasComposedPage2D page in composition.pages)
        {
            outputs.Add(page.page.colorSourceOutputName, page.colorPngBytes);
            if (page.normalPngBytes is not null)
            {
                outputs.Add(page.page.normalSourceOutputName, page.normalPngBytes);
            }
            if (page.emissionPngBytes is not null)
            {
                outputs.Add(page.page.emissionSourceOutputName, page.emissionPngBytes);
            }
        }
        new RenderTextureArtifactManifest(atlas).Write(outputs);
    }
}
