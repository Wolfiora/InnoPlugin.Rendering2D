using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using InnoEditor.Assets;
using InnoEngine.Assets;

namespace Inno.Plugin.Rendering2D.Tilemap;

[AssetImporter("rendering2d.tilemap.tile")]
internal sealed class TileImporter : TileNativeImporter<TileAsset>
{
    public override IReadOnlyList<string> supportedExtensions { get; } = [".itile2d"];
}

[AssetImporter("rendering2d.tilemap.rule-tile")]
internal sealed class RuleTileImporter : TileNativeImporter<RuleTileAsset>
{
    public override IReadOnlyList<string> supportedExtensions { get; } = [".iruletile2d"];
}

[AssetImporter("rendering2d.tilemap.palette")]
internal sealed class TilePaletteImporter : TileNativeImporter<TilePaletteAsset>
{
    public override IReadOnlyList<string> supportedExtensions { get; } = [".itilepalette2d"];
}

internal abstract class TileNativeImporter<TAsset> : AssetImporter<TAsset>
    where TAsset : AssetObject, new()
{
    protected override ValueTask ImportAsync(
        AssetImportContext context,
        AssetImportWriter<TAsset> output,
        CancellationToken cancellationToken
    ) {
        cancellationToken.ThrowIfCancellationRequested();
        TAsset asset = NativeAssetSourceSerialization.Import<TAsset>(
            context.sourceBytes.Span,
            context.services,
            out IReadOnlyList<AssetDependency> dependencies
        );
        output.SetAsset(asset);
        foreach (AssetDependency dependency in dependencies)
        {
            output.DependsOnAsset(dependency);
        }
        return output.WriteArtifactAsync("runtime", context.sourceBytes, cancellationToken: cancellationToken);
    }

    protected override ValueTask<ReadOnlyMemory<byte>?> ExportAsync(
        AssetExportContext context,
        TAsset asset,
        CancellationToken cancellationToken
    ) {
        cancellationToken.ThrowIfCancellationRequested();
        return ValueTask.FromResult<ReadOnlyMemory<byte>?>(NativeAssetSourceSerialization.Export(asset, context.services));
    }
}
