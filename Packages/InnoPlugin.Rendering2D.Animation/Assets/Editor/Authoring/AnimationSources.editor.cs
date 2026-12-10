using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using InnoEditor.Assets;
using InnoEngine.Assets;

namespace Inno.Plugin.Rendering2D.Animation;

[AssetCreationMenu(
    "rendering2d.animation.create-clip",
    "Rendering 2D/Animation Clip",
    ".ispriteclip2d",
    "New Animation Clip",
    showInCreateMenu = false
)]
public sealed class SpriteClipCreationTemplate : AssetCreationTemplate<SpriteClip2D>;

[AssetCreationMenu(
    "rendering2d.animation.create-controller",
    "Rendering 2D/Animator Controller",
    ".ianimatorcontroller",
    "New Animator Controller",
    showInCreateMenu = false
)]
public sealed class SpriteAnimatorControllerCreationTemplate : AssetCreationTemplate<SpriteAnimatorController2D>;

[AssetImporter("rendering2d.animation.clip")]
internal sealed class SpriteClipImporter : AnimationSourceImporter<SpriteClip2D>
{
    public override IReadOnlyList<string> supportedExtensions { get; } = [".ispriteclip2d"];
}

[AssetImporter("rendering2d.animation.controller")]
internal sealed class SpriteAnimatorControllerImporter : AnimationSourceImporter<SpriteAnimatorController2D>
{
    public override IReadOnlyList<string> supportedExtensions { get; } = [AnimationDocuments.EXTENSION, ".ianimatorcontroller"];
}

internal abstract class AnimationSourceImporter<TAsset> : AssetImporter<TAsset>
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
        return ValueTask.FromResult<ReadOnlyMemory<byte>?>(
            NativeAssetSourceSerialization.Export(asset, context.services)
        );
    }
}
