using System;
using System.Collections.Generic;
using System.Linq;
using InnoEngine.Assets;
using InnoEngine.Rendering;

namespace Inno.Plugin.Rendering2D;

internal sealed partial class Rendering2DForm
{
    internal Dictionary<string, string> choices { get; init; } = new(StringComparer.Ordinal);

    internal bool Sprite(
        string label,
        ref SpriteReference2D value
    ) {
        string key = Identify(label + " source");
        int mode = value.atlas is not null || value.regionId.isValid
                   || value.texture is null && choices.GetValueOrDefault(key) == "atlas" ? 1 : 0;
        if (Index(label + " Source", ref mode, ["Texture", "Atlas region"]))
        {
            choices[key] = mode == 1 ? "atlas" : "texture";
            choices.Remove(key + "/search");
            value = default;
            return true;
        }
        if (mode == 0)
        {
            TextureAsset? texture = value.texture;
            if (Asset(label + " Texture", ref texture))
            {
                value = new SpriteReference2D { texture = texture };
                return true;
            }
        }
        else
        {
            SpriteAtlas2DAsset? atlas = value.atlas;
            if (Asset(label + " Atlas", ref atlas))
            {
                value = new SpriteReference2D { atlas = atlas };
                choices.Remove(key + "/search");
                return true;
            }
            if (atlas is { isMissing: false })
            {
                string search = choices.GetValueOrDefault(key + "/search", string.Empty);
                if (Text(label + " Search", ref search))
                {
                    choices[key + "/search"] = search;
                }
                SpriteRegionId selected = value.regionId;
                SpriteRegion2D[] regions = atlas.regions.Where(
                    region =>
                        RegionName(region).Contains(search, StringComparison.OrdinalIgnoreCase)
                ).ToArray();
                int index = selected.isValid ? Array.FindIndex(regions, region => region.id == selected) + 1 : 0;
                if (selected.isValid && index == 0)
                {
                    index = -1;
                }
                if (Index(label + " Region", ref index, ["None", .. regions.Select(RegionName)]))
                {
                    value = new SpriteReference2D { atlas = atlas, regionId = index == 0 ? default : regions[index - 1].id };
                    return true;
                }
                if (atlas.regions.Length == 0)
                {
                    Hint("Open the atlas, add slices and save to publish its sprites.");
                }
                else if (selected.isValid && !atlas.TryGetRegion(selected, out _))
                {
                    Hint("Missing region. Restore it in the atlas or choose a replacement.");
                }
            }
        }
        if ((value.isAssigned || value.atlas is not null || value.regionId.isValid) && Button("Clear " + label))
        {
            value = default;
            return true;
        }
        if (value.atlas is { isMissing: true } || value.texture is { isMissing: true })
        {
            Hint("The sprite source is missing. Its reference is preserved until replaced or cleared.");
        }
        else if (!value.isAssigned)
        {
            Hint("Choose a source or use a procedural shape on a sprite renderer.");
        }
        return false;
    }

    private static string RegionName(SpriteRegion2D region)
        => string.IsNullOrWhiteSpace(region.name) ? "Unnamed sprite" : region.name;
}
