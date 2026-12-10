using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using InnoEditor.Assets;
using InnoEngine.Assets;

namespace Inno.Plugin.Rendering2D.Sprites;

[AssetImporter("rendering2d.sprites.sheet")]
internal sealed class SpriteSheetImporter : AssetImporter<SpriteSheetAsset>
{
    public override IReadOnlyList<string> supportedExtensions { get; } = [".ispritesheet2d"];

    protected override ValueTask ImportAsync(
        AssetImportContext context,
        AssetImportWriter<SpriteSheetAsset> output,
        CancellationToken cancellationToken
    ) {
        cancellationToken.ThrowIfCancellationRequested();
        SpriteSheetAsset sheet = NativeAssetSourceSerialization.Import<SpriteSheetAsset>(
            context.sourceBytes.Span,
            context.services,
            out IReadOnlyList<AssetDependency> dependencies
        );
        output.SetAsset(sheet);
        foreach (AssetDependency dependency in dependencies)
        {
            output.DependsOnAsset(dependency);
        }

        return output.WriteArtifactAsync(
            "runtime",
            context.sourceBytes,
            cancellationToken: cancellationToken
        );
    }

    protected override ValueTask<ReadOnlyMemory<byte>?> ExportAsync(
        AssetExportContext context,
        SpriteSheetAsset asset,
        CancellationToken cancellationToken
    ) {
        cancellationToken.ThrowIfCancellationRequested();
        return ValueTask.FromResult<ReadOnlyMemory<byte>?>(NativeAssetSourceSerialization.Export(
            asset,
            context.services
        ));
    }
}
