using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using InnoEditor.Assets;
using InnoEngine.Assets;
using InnoEngine.Mathematics;
using InnoEngine.Rendering;

namespace Inno.Plugin.Rendering2D.Sprites;

[AssetImporter("rendering2d.sprites.atlas")]
internal sealed class SpriteAtlasImporter : AssetImporter<SpriteAtlasAsset>
{
    public override IReadOnlyList<string> supportedExtensions { get; } = [".ispriteatlas2d"];

    protected override async ValueTask ImportAsync(
        AssetImportContext context,
        AssetImportWriter<SpriteAtlasAsset> output,
        CancellationToken cancellationToken
    ) {
        SpriteAtlasAsset atlas = NativeAssetSourceSerialization.Import<SpriteAtlasAsset>(
            context.sourceBytes.Span, context.services, out IReadOnlyList<AssetDependency> dependencies
        );
        output.SetAsset(atlas);
        foreach (AssetDependency dependency in dependencies)
        {
            output.DependsOnAsset(dependency);
            output.DependsOnArtifact(dependency.persistentID);
        }
        if (atlas.pageSize is < 32 or > 4096 || atlas.padding is < 0 or > 32
            || atlas.master is { isMissing: true }
            || atlas.master?.master is not null
            || atlas.master is not null && (!float.IsFinite(atlas.scale) || atlas.scale <= 0 || atlas.scale > 1))
        {
            throw new InvalidDataException("Atlas page size, padding, master or variant scale is invalid.");
        }
        SpriteAsset[] sprites = (atlas.master?.objects ?? atlas.objects)
            .Where(static sprite => sprite is { isMissing: false })
            .DistinctBy(static sprite => sprite.identity.persistentID)
            .OrderByDescending(static sprite => sprite.rect.height)
            .ThenBy(static sprite => sprite.identity.persistentID)
            .ToArray();
        var placements = new List<SpriteAtlasPlacement>();
        var pages = new List<Vector2Int>();
        var inputs = new Dictionary<Guid, SpriteRaster>();
        var page = new SpriteRaster(atlas.pageSize, atlas.pageSize);
        int x = 0;
        int y = 0;
        int row = 0;
        int usedWidth = 0;
        float scale = atlas.master is null ? 1 : atlas.scale;

        foreach (SpriteAsset sprite in sprites)
        {
            cancellationToken.ThrowIfCancellationRequested();
            RectInt source = sprite.rect;
            int width = Math.Max(1, (int)MathF.Round(source.width * scale));
            int height = Math.Max(1, (int)MathF.Round(source.height * scale));
            int paddedWidth = width + atlas.padding * 2;
            int paddedHeight = height + atlas.padding * 2;
            if (paddedWidth > atlas.pageSize || paddedHeight > atlas.pageSize)
            {
                throw new InvalidDataException($"Sprite '{sprite.identity.persistentID}' cannot fit on an atlas page.");
            }
            if (x + paddedWidth > atlas.pageSize)
            {
                x = 0;
                y += row;
                row = 0;
            }
            if (y + paddedHeight > atlas.pageSize)
            {
                await FinishPage(y + row).ConfigureAwait(false);
                page = new SpriteRaster(atlas.pageSize, atlas.pageSize);
                x = y = row = usedWidth = 0;
            }
            if (!inputs.TryGetValue(sprite.textureID, out SpriteRaster? image))
            {
                output.DependsOnArtifact(sprite.textureID);
                using ArtifactLease lease = context.AcquireArtifact(sprite.textureID, "source");
                image = SpritePng.DecodePng(lease.ReadAllBytes());
                inputs.Add(sprite.textureID, image);
            }
            for (int dy = 0; dy < paddedHeight; dy++)
            {
                for (int dx = 0; dx < paddedWidth; dx++)
                {
                    int sampleX = source.x + Math.Clamp(dx - atlas.padding, 0, width - 1) * source.width / width;
                    int sampleY = source.y + Math.Clamp(dy - atlas.padding, 0, height - 1) * source.height / height;
                    page.SetPixel(x + dx, y + dy, image, sampleX, sampleY);
                }
            }
            placements.Add(new SpriteAtlasPlacement
            {
                spriteID = sprite.identity.persistentID,
                page = pages.Count,
                rect = new RectInt(x + atlas.padding, y + atlas.padding, width, height)
            });
            x += paddedWidth;
            usedWidth = Math.Max(usedWidth, x);
            row = Math.Max(row, paddedHeight);
        }
        if (usedWidth > 0)
        {
            await FinishPage(y + row).ConfigureAwait(false);
        }
        atlas.pages = pages.ToArray();
        atlas.placements = placements.ToArray();
        if (!atlas.includeInBuild)
        {
            output.SetDeploymentScope(AssetDeploymentScope.AuthoringOnly);
        }
        await output.WriteArtifactAsync("runtime", ReadOnlyMemory<byte>.Empty, cancellationToken: cancellationToken).ConfigureAwait(false);

        async ValueTask FinishPage(int height)
        {
            var cropped = new SpriteRaster(usedWidth, height);
            for (int line = 0; line < height; line++)
            {
                Array.Copy(page.pixels, line * page.width * 4, cropped.pixels, line * usedWidth * 4, usedWidth * 4);
            }
            string name = SpriteAtlasAsset.GetSlot(pages.Count).sourceOutputName;
            await output.WriteArtifactAsync(
                name, SpritePng.EncodePng(cropped),
                atlas.includeInBuild ? AssetDeploymentScope.Runtime : AssetDeploymentScope.AuthoringOnly,
                cancellationToken
            ).ConfigureAwait(false);
            pages.Add(new Vector2Int(usedWidth, height));
        }
    }

    protected override ValueTask<ReadOnlyMemory<byte>?> ExportAsync(
        AssetExportContext context,
        SpriteAtlasAsset atlas,
        CancellationToken cancellationToken
    ) {
        cancellationToken.ThrowIfCancellationRequested();
        return ValueTask.FromResult<ReadOnlyMemory<byte>?>(NativeAssetSourceSerialization.Export(atlas, context.services));
    }
}

/// <summary>
/// Creates an empty Sprite Atlas source.
/// </summary>
[AssetCreationMenu("rendering2d.sprites.create-atlas", "Rendering 2D/Sprites/Sprite Atlas", ".ispriteatlas2d", "New Sprite Atlas")]
public sealed class SpriteAtlasCreationTemplate : AssetCreationTemplate<SpriteAtlasAsset>;
