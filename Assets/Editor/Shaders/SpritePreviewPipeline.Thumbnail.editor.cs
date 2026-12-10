using System;
using InnoEditor.Rendering;
using InnoEngine.Assets;
using InnoEngine.Mathematics;
using InnoEngine.Rendering;

namespace Inno.Plugin.Rendering2D;

public sealed partial class SpritePreviewPipeline
{
    internal static RenderDataChannelID thumbnailChannel => new(pipelineId + "/thumbnail");

    /// <summary>
    /// Creates an isolated preview composition for an assigned sprite.
    /// </summary>
    /// <param name="viewportID">
    /// Consumer-owned viewport identity.
    /// </param>
    /// <param name="pipeline">
    /// Stable pipeline configuration for this viewport.
    /// </param>
    /// <param name="sprite">
    /// Sprite to render.
    /// </param>
    /// <param name="pixels">
    /// Positive square target size in pixels.
    /// </param>
    /// <returns>
    /// Frame-local composition for the Editor preview service.
    /// </returns>
    public static EditorViewportComposition CreateThumbnail(
        string viewportID,
        RenderPipelineAsset pipeline,
        SpriteReference2D sprite,
        int pixels
    ) {
        var data = new RenderFrameData();
        data.Set(thumbnailChannel, new SpriteThumbnailRequest(sprite));
        return new EditorViewportComposition(
            viewportID,
            pixels,
            pixels,
            RenderTextureFormat.RGBA8,
            [new EditorViewportLayer(viewportID, pipeline, data, 0)]
        );
    }

    private bool TryPrepareThumbnail(
        RenderPipelineContext context,
        SpriteThumbnailRequest request,
        out RenderMaterialPass? material,
        out PersistentTextureHandle texture,
        out ReadOnlyMemory<byte> instanceBytes
    ) {
        material = null;
        texture = default;
        instanceBytes = default;
        SpriteReference2D sprite = request.sprite;
        SpriteRegion2D region;
        if (sprite.atlas is SpriteAtlas2DAsset atlas)
        {
            if (!atlas.TryGetRegion(sprite.regionId, out region) || region.pageIndex < 0 || region.pageIndex >= atlas.pages.Length || !context.resourceService.TryResolveTextureArtifact(atlas.GetPageTexture(region.pageIndex), out texture))
                return false;
        }
        else if (sprite.texture is TextureAsset source && context.resourceService.TryResolveTexture(source, out texture))
        {
            region = new SpriteRegion2D
            {
                uvRect = new Rect(0, 0, 1, 1),
                sourceSizePixels = new Vector2(source.width, source.height),
                trimmedSizePixels = new Vector2(source.width, source.height)
            };
        }
        else
            return false;
        if (!context.resourceService.TryResolveGraphicsMaterial(
            Assets.Load<MaterialAsset>(Assets.LocalPath(Rendering2DIds.defaultSpriteMaterialPath)),
            Rendering2DIds.spriteContract,
            Rendering2DIds.alphaRole,
            m_vertices,
            null,
            out material
        ) || material is null)
            return false;
        float largest = MathF.Max(region.sourceSizePixels.x, region.sourceSizePixels.y);
        if (!(largest > 0f) || !float.IsFinite(largest))
            return false;
        float scale = 1.8f / largest;
        float left = -region.sourceSizePixels.x * scale * 0.5f + region.trimOffsetPixels.x * scale;
        float bottom = -region.sourceSizePixels.y * scale * 0.5f + region.trimOffsetPixels.y * scale;
        float right = left + region.trimmedSizePixels.x * scale;
        float top = bottom + region.trimmedSizePixels.y * scale;
        Vector2 bottomLeft = MapUv(region, 0f, 0f);
        Vector2 bottomRight = MapUv(region, 1f, 0f);
        Vector2 topLeft = MapUv(region, 0f, 1f);
        instanceBytes = Floats([
            left, bottom, right, bottom, left, top,
            bottomLeft.x, bottomLeft.y, bottomRight.x, bottomRight.y, topLeft.x, topLeft.y,
            0, 0, 0, 0, 1, 1, 1, 1
        ]);
        return true;
    }

    private static Vector2 MapUv(
        SpriteRegion2D region,
        float x,
        float y
    ) => region.rotatedClockwise ? new Vector2(region.uvRect.x + y * region.uvRect.width, region.uvRect.y + x * region.uvRect.height) : new Vector2(region.uvRect.x + x * region.uvRect.width, region.uvRect.y + (1f - y) * region.uvRect.height);
}

internal sealed record SpriteThumbnailRequest(SpriteReference2D sprite);
