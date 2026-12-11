using System;
using System.Buffers.Binary;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using InnoEditor.Assets;
using InnoEngine.Assets;
using InnoEngine.Mathematics;
using InnoEngine.Rendering;
using InnoEngine.Serialization;

namespace Inno.Plugin.Rendering2D.Sprites;

/// <summary>
/// Publishes typed Sprite children alongside PNG textures without replacing texture import.
/// </summary>
[AssetChildContributor(ID)]
public sealed class SpriteChildContributor : AssetChildContributor<TextureAsset>
{
    /// <summary>
    /// Identifies the durable source metadata owner.
    /// </summary>
    public const string ID = "rendering2d.sprites.texture";

    private static readonly Guid WHOLE_TEXTURE = new("ae531901-4d6a-4d14-a85d-52aa65d6d778");

    /// <inheritdoc/>
    public override ISerializable CreateSettings() => new SpriteTextureSettings();

    /// <inheritdoc/>
    protected override ValueTask ContributeAsync(
        AssetChildContext context,
        IAssetChildWriter children,
        CancellationToken cancellationToken
    ) {
        if (context.settings is not SpriteTextureSettings settings || settings.mode == SpriteImportMode.None
            || !string.Equals(context.source.extension, ".png", StringComparison.OrdinalIgnoreCase))
        {
            return ValueTask.CompletedTask;
        }

        ReadOnlySpan<byte> header = context.source.sourceBytes.Span;
        int width = BinaryPrimitives.ReadInt32BigEndian(header[16..]);
        int height = BinaryPrimitives.ReadInt32BigEndian(header[20..]);
        if (!float.IsFinite(settings.pixelsPerUnit) || settings.pixelsPerUnit <= 0)
        {
            throw new InvalidDataException("Pixels Per Unit must be finite and positive.");
        }

        if (settings.mode == SpriteImportMode.Single)
        {
            Add(new SpriteRegion
            {
                id = WHOLE_TEXTURE,
                name = Path.GetFileNameWithoutExtension(context.source.absolutePath),
                rect = new RectInt(0, 0, width, height),
                pivot = settings.pivot,
                outlines = settings.singleOutlines
            });
        }
        else if (settings.mode == SpriteImportMode.Multiple)
        {
            foreach (SpriteRegion region in settings.regions)
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (region.id == WHOLE_TEXTURE)
                {
                    throw new InvalidDataException("A sliced region cannot use the whole texture's identity.");
                }
                Add(region);
            }
        }
        return ValueTask.CompletedTask;

        void Add(SpriteRegion region)
        {
            RectInt rect = region.rect;
            if (rect.x < 0 || rect.y < 0 || rect.width <= 0 || rect.height <= 0
                || rect.x > width - rect.width || rect.y > height - rect.height)
            {
                throw new InvalidDataException($"Sprite '{region.name}' lies outside the source texture.");
            }
            children.Add(
                region.id,
                new SpriteAsset
                {
                    textureID = context.source.persistentID,
                    rect = rect,
                    pivot = region.pivot,
                    border = region.border,
                    outlines = region.outlines,
                    pixelsPerUnit = settings.pixelsPerUnit
                },
                new AssetChildPresentation(region.name)
            );
        }
    }
}
