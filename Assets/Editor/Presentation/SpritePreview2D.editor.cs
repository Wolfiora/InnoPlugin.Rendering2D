using System;
using System.Linq;
using InnoEditor.Assets;
using InnoEngine.Assets;
using InnoEngine.Mathematics;
using InnoEngine.Rendering;

namespace Inno.Plugin.Rendering2D;

internal static class SpritePreview2D
{
    internal static void Draw(
        InspectorContext ui,
        SpriteReference2D sprite,
        float size
    ) {
        if (!sprite.isAssigned)
        {
            return;
        }
        size = Math.Min(ui.width, size);
        ui.Add(new AssetEditorItem(ui.NextID("canvas"), "canvas", string.Empty, bounds: [ui.width, size]));
        Draw(ui, sprite, (ui.width - size) / 2, 0, size);
        ui.Add(new AssetEditorItem(ui.NextID("end"), "end", string.Empty));
    }

    internal static void Draw(
        InspectorContext ui,
        SpriteReference2D sprite,
        float x,
        float y,
        float size
    ) {
        TextureAsset? source = sprite.texture;
        Rect crop = default;
        if (sprite.atlas is { isMissing: false } atlas && sprite.regionId.isValid)
        {
            SpriteAtlasSlice2D slice = atlas.slices.FirstOrDefault(candidate => candidate.id == sprite.regionId);
            if (!slice.id.isValid || (uint)slice.sourceIndex >= (uint)atlas.sources.Length)
            {
                return;
            }
            source = atlas.sources[slice.sourceIndex].texture;
            crop = slice.pixelRect;
        }
        if (source is null || source.isMissing || size <= 0)
        {
            return;
        }
        float w = crop.width > 0 ? crop.width : Math.Max(1, source.width);
        float h = crop.height > 0 ? crop.height : Math.Max(1, source.height);
        float scale = size / Math.Max(w, h);
        float left = x + (size - w * scale) / 2;
        float top = y + (size - h * scale) / 2;
        float[] bounds = crop.width > 0 && crop.height > 0
                         ? [left, top, w * scale, h * scale, crop.x, crop.y, crop.width, crop.height]
                         : [left, top, w * scale, h * scale];
        ui.Add(new AssetEditorItem(ui.NextID("preview"), "image", string.Empty, bounds: bounds, assetID: source.identity.persistentID));
    }
}
