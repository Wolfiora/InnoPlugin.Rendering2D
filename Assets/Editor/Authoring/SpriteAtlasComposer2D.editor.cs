using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using InnoEngine.Mathematics;
using InnoEngine.Rendering;

namespace Inno.Plugin.Rendering2D;

/// <summary>
/// Trims and composes authored PNG or TGA slices into deterministic multi-page atlas artifacts.
/// </summary>
public static class SpriteAtlasComposer2D
{
    /// <summary>
    /// Composes a complete atlas without retaining decoder or runtime GPU objects.
    /// </summary>
    /// <param name="atlas">
    /// Authored atlas settings, sources, and optional explicit slices.
    /// </param>
    /// <param name="readSource">
    /// Reads immutable bytes for one source texture.
    /// </param>
    /// <returns>
    /// Generated page metadata, PNG bytes, and stable regions.
    /// </returns>
    public static SpriteAtlasCompositionResult2D Compose(
        SpriteAtlas2DAsset atlas,
        Func<TextureAsset, ReadOnlyMemory<byte>> readSource
    ) {
        ArgumentNullException.ThrowIfNull(atlas);
        ArgumentNullException.ThrowIfNull(readSource);
        if (atlas.sources.Length == 0)
        {
            return new SpriteAtlasCompositionResult2D([], []);
        }

        var rasters = new AtlasRaster2D[atlas.sources.Length];
        bool hasNormalMaps = atlas.sources.Any(static source => source.normalMap is not null);
        bool hasEmissionMaps = atlas.sources.Any(static source => source.emissionMap is not null);
        AtlasRaster2D[]? normalRasters = hasNormalMaps ? new AtlasRaster2D[atlas.sources.Length] : null;
        AtlasRaster2D[]? emissionRasters = hasEmissionMaps ? new AtlasRaster2D[atlas.sources.Length] : null;
        for (int sourceIndex = 0; sourceIndex < atlas.sources.Length; sourceIndex++)
        {
            SpriteAtlasSource2D source = atlas.sources[sourceIndex];
            TextureAsset texture = source.texture
                                   ?? throw new InvalidOperationException($"Atlas source {sourceIndex} has no texture.");
            rasters[sourceIndex] = AtlasImageCodec2D.Decode(readSource(texture).Span, texture.sourceFormat);
            if (rasters[sourceIndex].width != texture.width || rasters[sourceIndex].height != texture.height)
            {
                throw new InvalidDataException(
                    $"Atlas source '{texture.assetPath}' decoded dimensions do not match its imported metadata."
                );
            }
            if (normalRasters is not null)
            {
                normalRasters[sourceIndex] = DecodeCompanion(
                    source.normalMap,
                    texture,
                    readSource,
                    128,
                    128,
                    255,
                    "normal"
                );
            }
            if (emissionRasters is not null)
            {
                emissionRasters[sourceIndex] = DecodeCompanion(
                    source.emissionMap,
                    texture,
                    readSource,
                    0,
                    0,
                    0,
                    "emission"
                );
            }
        }

        SpriteAtlasSlice2D[] slices = atlas.slices.Length == 0
                                      ? CreateWholeSourceSlices(atlas.sources, rasters)
                                      : atlas.slices.ToArray();
        ValidateSlices(slices, rasters);
        TrimmedSlice[] trimmed = slices
            .Select(slice => Trim(slice, rasters[slice.sourceIndex], atlas.packing.trimTransparent))
            .ToArray();
        SpriteAtlasPackResult2D packing = SpriteAtlasMaxRectsPacker2D.Pack(
            trimmed.Select(static value => new SpriteAtlasPackInput2D(value.slice.id.value, value.width, value.height)),
            atlas.packing
        );
        Dictionary<string, SpriteAtlasPlacement2D> placementByID = packing.placements.ToDictionary(
            static placement => placement.inputId,
            StringComparer.Ordinal
        );

        var pageRasters = new AtlasRaster2D[packing.pages.Count];
        AtlasRaster2D[]? pageNormalRasters = hasNormalMaps ? new AtlasRaster2D[packing.pages.Count] : null;
        AtlasRaster2D[]? pageEmissionRasters = hasEmissionMaps ? new AtlasRaster2D[packing.pages.Count] : null;
        var pageMetadata = new SpriteAtlasPage2D[packing.pages.Count];
        for (int pageIndex = 0; pageIndex < packing.pages.Count; pageIndex++)
        {
            SpriteAtlasPackPage2D packedPage = packing.pages[pageIndex];
            int width = Math.Max(1, packedPage.occupiedWidth);
            int height = Math.Max(1, packedPage.occupiedHeight);
            pageRasters[pageIndex] = new AtlasRaster2D(width, height);
            if (pageNormalRasters is not null)
            {
                pageNormalRasters[pageIndex] = new AtlasRaster2D(width, height);
                pageNormalRasters[pageIndex].Fill(128, 128, 255, 255);
            }
            if (pageEmissionRasters is not null)
            {
                pageEmissionRasters[pageIndex] = new AtlasRaster2D(width, height);
                pageEmissionRasters[pageIndex].Fill(0, 0, 0, 255);
            }
            pageMetadata[pageIndex] = new SpriteAtlasPage2D
            {
                id = $"page-{pageIndex:D3}",
                width = width,
                height = height,
                hasNormalMap = hasNormalMaps,
                hasEmissionMap = hasEmissionMaps
            };
        }

        var regions = new SpriteRegion2D[trimmed.Length];
        for (int index = 0; index < trimmed.Length; index++)
        {
            TrimmedSlice value = trimmed[index];
            SpriteAtlasPlacement2D placement = placementByID[value.slice.id.value];
            AtlasRaster2D page = pageRasters[placement.pageIndex];
            CopyWithExtrusion(rasters[value.slice.sourceIndex], value, page, placement, atlas.packing.extrude);
            if (pageNormalRasters is not null && normalRasters is not null)
            {
                CopyWithExtrusion(
                    normalRasters[value.slice.sourceIndex],
                    value,
                    pageNormalRasters[placement.pageIndex],
                    placement,
                    atlas.packing.extrude
                );
            }
            if (pageEmissionRasters is not null && emissionRasters is not null)
            {
                CopyWithExtrusion(
                    emissionRasters[value.slice.sourceIndex],
                    value,
                    pageEmissionRasters[placement.pageIndex],
                    placement,
                    atlas.packing.extrude
                );
            }
            regions[index] = new SpriteRegion2D
            {
                id = value.slice.id,
                name = value.slice.name,
                pageIndex = placement.pageIndex,
                uvRect = new Rect(
                    placement.pixelRect.x / page.width,
                    placement.pixelRect.y / page.height,
                    placement.pixelRect.width / page.width,
                    placement.pixelRect.height / page.height
                ),
                sourceSizePixels = new Vector2(value.sourceWidth, value.sourceHeight),
                trimmedSizePixels = new Vector2(value.width, value.height),
                trimOffsetPixels = new Vector2(value.trimX, value.sourceHeight - value.trimY - value.height),
                pivot = value.slice.pivot,
                borderPixels = value.slice.borderPixels,
                rotatedClockwise = placement.rotatedClockwise,
                outline = value.slice.outline is { Length: > 0 }
                          ? value.slice.outline.ToArray()
                          : SpriteContour2D.Trace(
                              rasters[value.slice.sourceIndex],
                              value.sourceX,
                              value.sourceY,
                              value.sourceWidth,
                              value.sourceHeight
                          )
            };
        }

        var pages = new SpriteAtlasComposedPage2D[pageRasters.Length];
        for (int pageIndex = 0; pageIndex < pageRasters.Length; pageIndex++)
        {
            pages[pageIndex] = new SpriteAtlasComposedPage2D(
                pageMetadata[pageIndex],
                AtlasImageCodec2D.EncodePng(pageRasters[pageIndex]),
                pageNormalRasters is null ? null : AtlasImageCodec2D.EncodePng(pageNormalRasters[pageIndex]),
                pageEmissionRasters is null ? null : AtlasImageCodec2D.EncodePng(pageEmissionRasters[pageIndex])
            );
        }
        return new SpriteAtlasCompositionResult2D(
            pages,
            regions.OrderBy(static region => region.id.value, StringComparer.Ordinal).ToArray()
        );
    }

    private static AtlasRaster2D DecodeCompanion(
        TextureAsset? companion,
        TextureAsset color,
        Func<TextureAsset, ReadOnlyMemory<byte>> readSource,
        byte red,
        byte green,
        byte blue,
        string role
    ) {
        if (companion is null)
        {
            var fallback = new AtlasRaster2D(color.width, color.height);
            fallback.Fill(red, green, blue, 255);
            return fallback;
        }
        AtlasRaster2D raster = AtlasImageCodec2D.Decode(readSource(companion).Span, companion.sourceFormat);
        if (raster.width != color.width || raster.height != color.height)
        {
            throw new InvalidDataException(
                $"Atlas {role} source '{companion.assetPath}' dimensions must match color source '{color.assetPath}'."
            );
        }
        return raster;
    }

    private static SpriteAtlasSlice2D[] CreateWholeSourceSlices(
        SpriteAtlasSource2D[] sources,
        AtlasRaster2D[] rasters
    ) {
        var result = new SpriteAtlasSlice2D[sources.Length];
        for (int index = 0; index < sources.Length; index++)
        {
            TextureAsset texture = sources[index].texture!;
            string label = string.IsNullOrWhiteSpace(sources[index].name)
                           ? Path.GetFileNameWithoutExtension(texture.assetPath.localPath)
                           : sources[index].name.Trim();
            result[index] = new SpriteAtlasSlice2D
            {
                id = new SpriteRegionId($"source-{index:D4}-{texture.identity.persistentID:N}"),
                name = label,
                sourceIndex = index,
                pixelRect = new Rect(0f, 0f, rasters[index].width, rasters[index].height),
                pivot = new Vector2(0.5f, 0.5f),
                outline = []
            };
        }
        return result;
    }

    private static void ValidateSlices(
        SpriteAtlasSlice2D[] slices,
        AtlasRaster2D[] rasters
    ) {
        if (slices.Select(static slice => slice.id).Distinct().Count() != slices.Length)
        {
            throw new InvalidDataException("Atlas slice identities must be unique.");
        }
        foreach (SpriteAtlasSlice2D slice in slices)
        {
            if (!slice.id.isValid || string.IsNullOrWhiteSpace(slice.name)
                || slice.sourceIndex < 0 || slice.sourceIndex >= rasters.Length
            ) {
                throw new InvalidDataException("Atlas slices require stable IDs, names, and valid source indices.");
            }
            if (!IsInteger(slice.pixelRect.x)
                || !IsInteger(slice.pixelRect.y)
                || !IsInteger(slice.pixelRect.width)
                || !IsInteger(slice.pixelRect.height)
            ) {
                throw new InvalidDataException($"Atlas slice '{slice.name}' must use integer pixel coordinates.");
            }
            AtlasRaster2D source = rasters[slice.sourceIndex];
            if (slice.pixelRect.x < 0f || slice.pixelRect.y < 0f
                || slice.pixelRect.width <= 0f || slice.pixelRect.height <= 0f
                || slice.pixelRect.right > source.width || slice.pixelRect.bottom > source.height
            ) {
                throw new InvalidDataException($"Atlas slice '{slice.name}' is outside its decoded source.");
            }
        }
    }

    private static bool IsInteger(float value) => float.IsFinite(value) && value == MathF.Truncate(value);

    private static TrimmedSlice Trim(
        SpriteAtlasSlice2D slice,
        AtlasRaster2D source,
        bool trimTransparent
    ) {
        int sourceX = checked((int)slice.pixelRect.x);
        int sourceY = checked((int)slice.pixelRect.y);
        int sourceWidth = checked((int)slice.pixelRect.width);
        int sourceHeight = checked((int)slice.pixelRect.height);
        if (!trimTransparent)
        {
            return new TrimmedSlice(slice, sourceX, sourceY, sourceWidth, sourceHeight, 0, 0, sourceWidth, sourceHeight);
        }

        int minimumX = sourceWidth;
        int minimumY = sourceHeight;
        int maximumX = -1;
        int maximumY = -1;
        for (int y = 0; y < sourceHeight; y++)
        {
            for (int x = 0; x < sourceWidth; x++)
            {
                if (source.GetAlpha(sourceX + x, sourceY + y) == 0)
                {
                    continue;
                }
                minimumX = Math.Min(minimumX, x);
                minimumY = Math.Min(minimumY, y);
                maximumX = Math.Max(maximumX, x);
                maximumY = Math.Max(maximumY, y);
            }
        }
        if (maximumX < minimumX || maximumY < minimumY)
        {
            return new TrimmedSlice(slice, sourceX, sourceY, sourceWidth, sourceHeight, 0, 0, 1, 1);
        }
        return new TrimmedSlice(
            slice,
            sourceX,
            sourceY,
            sourceWidth,
            sourceHeight,
            minimumX,
            minimumY,
            maximumX - minimumX + 1,
            maximumY - minimumY + 1
        );
    }

    private static void CopyWithExtrusion(
        AtlasRaster2D source,
        TrimmedSlice slice,
        AtlasRaster2D destination,
        SpriteAtlasPlacement2D placement,
        int extrude
    ) {
        int targetX = checked((int)placement.pixelRect.x);
        int targetY = checked((int)placement.pixelRect.y);
        int packedWidth = checked((int)placement.pixelRect.width);
        int packedHeight = checked((int)placement.pixelRect.height);
        for (int y = -extrude; y < packedHeight + extrude; y++)
        {
            for (int x = -extrude; x < packedWidth + extrude; x++)
            {
                int packedX = Math.Clamp(x, 0, packedWidth - 1);
                int packedY = Math.Clamp(y, 0, packedHeight - 1);
                int sourceLocalX;
                int sourceLocalY;
                if (placement.rotatedClockwise)
                {
                    sourceLocalX = packedY;
                    sourceLocalY = slice.height - 1 - packedX;
                }
                else
                {
                    sourceLocalX = packedX;
                    sourceLocalY = packedY;
                }
                destination.SetPixel(
                    targetX + x,
                    targetY + y,
                    source,
                    slice.sourceX + slice.trimX + sourceLocalX,
                    slice.sourceY + slice.trimY + sourceLocalY
                );
            }
        }
    }

    private sealed record TrimmedSlice(
        SpriteAtlasSlice2D slice,
        int sourceX,
        int sourceY,
        int sourceWidth,
        int sourceHeight,
        int trimX,
        int trimY,
        int width,
        int height
    );
}

/// <summary>
/// Contains one composed atlas page and its portable color and optional lighting-map artifacts.
/// </summary>
public sealed record SpriteAtlasComposedPage2D(
    SpriteAtlasPage2D page,
    byte[] colorPngBytes,
    byte[]? normalPngBytes,
    byte[]? emissionPngBytes
);

/// <summary>
/// Contains generated pages and stable runtime regions for one deterministic atlas import.
/// </summary>
public sealed record SpriteAtlasCompositionResult2D(
    IReadOnlyList<SpriteAtlasComposedPage2D> pages,
    IReadOnlyList<SpriteRegion2D> regions
);
