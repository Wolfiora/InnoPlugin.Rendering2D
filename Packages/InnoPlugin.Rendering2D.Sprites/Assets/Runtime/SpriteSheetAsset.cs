using System;
using System.Diagnostics.CodeAnalysis;
using InnoEngine.Assets;
using InnoEngine.Reflection;
using InnoEngine.Rendering;
using InnoEngine.Serialization;

namespace Inno.Plugin.Rendering2D.Sprites;

/// <summary>
/// Stores sprite regions without replacing the host's texture importer.
/// </summary>
[StableTypeID("5738778e-6bdb-4cd5-b18d-16eb31a667f8")]
public sealed class SpriteSheetAsset : AssetObject
{
    /// <summary>
    /// Gets or sets the source texture.
    /// </summary>
    [SerializableProperty]
    public TextureAsset? texture { get; set; }

    /// <summary>
    /// Gets or sets the number of source pixels in one world unit.
    /// </summary>
    [SerializableProperty]
    public float pixelsPerUnit { get; set; } = 100f;

    /// <summary>
    /// Gets or sets the ordered source regions.
    /// </summary>
    [SerializableProperty]
    public SpriteRegion[] regions { get; set; } = [];

    /// <summary>
    /// Resolves a region without relying on its name or position in the sheet.
    /// </summary>
    /// <param name="id">
    /// The persistent region identity.
    /// </param>
    /// <param name="region">
    /// The selected region, if present.
    /// </param>
    /// <returns>
    /// True when the non-empty identity matches a region.
    /// </returns>
    public bool TryGetRegion(
        Guid id,
        [NotNullWhen(true)] out SpriteRegion? region
    ) {
        region = id == Guid.Empty ? null : Array.Find(regions, candidate => candidate.id == id);
        return region is not null;
    }
}
