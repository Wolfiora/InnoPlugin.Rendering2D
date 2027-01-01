using System;
using System.Collections.Generic;
using System.Linq;
using InnoEngine.Assets;
using InnoEngine.Rendering;
using InnoEditor.Assets;
using InnoEditor.Interactions;

namespace Inno.Plugin.Rendering2D;

/// <summary>
/// Edits SpriteReference2D fields through the active Inspector sample.
/// </summary>
[EditorPropertyDrawer(typeof(SpriteRenderer2D), nameof(SpriteRenderer2D.sprite))]
[EditorPropertyDrawer(typeof(SpriteMask2D), nameof(SpriteMask2D.sprite))]
[EditorPropertyDrawer(typeof(ParticleEffect2DAsset), nameof(ParticleEffect2DAsset.sprite))]
public sealed class SpriteReference2DDrawer : EditorPropertyDrawer
{
    private readonly Dictionary<string, string> m_choices = new(StringComparer.Ordinal);
    private Guid m_owner;

    /// <inheritdoc/>
    public override void Draw(
        InspectorContext ui,
        InspectorProperty property
    ) {
        SpriteReference2D value = property.Get<SpriteReference2D>();
        if (Edit(ui, property.label, ref value))
        {
            property.Set(value);
        }
    }

    internal bool Edit(
        InspectorContext ui,
        string label,
        ref SpriteReference2D value
    ) {
        if (m_owner != ui.frame.assetID)
        {
            m_owner = ui.frame.assetID;
            m_choices.Clear();
        }
        string key = ui.NextID(label + " source");
        int mode = value.atlas is not null || value.regionId.isValid
                   || value.texture is null && m_choices.GetValueOrDefault(key) == "atlas" ? 1 : 0;
        if (ui.Choice(label + " Source", ref mode, ["Texture", "Atlas region"]))
        {
            m_choices[key] = mode == 1 ? "atlas" : "texture";
            m_choices.Remove(key + "/search");
            value = default;
            return true;
        }
        if (mode == 0)
        {
            TextureAsset? texture = value.texture;
            if (ui.Asset(label + " Texture", ref texture))
            {
                value = new SpriteReference2D { texture = texture };
                return true;
            }
        }
        else
        {
            SpriteAtlas2DAsset? atlas = value.atlas;
            if (ui.Asset(label + " Atlas", ref atlas))
            {
                value = new SpriteReference2D { atlas = atlas };
                m_choices.Remove(key + "/search");
                return true;
            }
            if (atlas is { isMissing: false })
            {
                string search = m_choices.GetValueOrDefault(key + "/search", string.Empty);
                if (ui.Text(label + " Search", ref search))
                {
                    m_choices[key + "/search"] = search;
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
                if (ui.Choice(label + " Region", ref index, ["None", .. regions.Select(RegionName)]))
                {
                    value = new SpriteReference2D { atlas = atlas, regionId = index == 0 ? default : regions[index - 1].id };
                    return true;
                }
                if (atlas.regions.Length == 0)
                {
                    ui.Label("Open the atlas, add slices and save to publish its sprites.");
                }
                else if (selected.isValid && !atlas.TryGetRegion(selected, out _))
                {
                    ui.Label("Missing region. Restore it in the atlas or choose a replacement.");
                }
            }
        }
        if (value.atlas is { isMissing: true } || value.texture is { isMissing: true })
        {
            ui.Label("The sprite source is missing. Its reference is preserved until replaced or cleared.");
        }
        else if (!value.isAssigned)
        {
            ui.Label("Choose a source or use a procedural shape on a sprite renderer.");
        }
        return false;
    }

    private static string RegionName(SpriteRegion2D region)
        => string.IsNullOrWhiteSpace(region.name) ? "Unnamed sprite" : region.name;
}
