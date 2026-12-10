using System;
using System.Diagnostics.CodeAnalysis;
using InnoEngine.Serialization;

namespace Inno.Plugin.Rendering2D.Sprites;

/// <summary>
/// References a source sprite independently of its display name or atlas placement.
/// </summary>
public struct SpriteReference
{
    /// <summary>
    /// Gets or sets the companion sheet that owns the region.
    /// </summary>
    [SerializableProperty]
    public SpriteSheetAsset? sheet { get; set; }

    /// <summary>
    /// Gets or sets the persistent region identity within the sheet.
    /// </summary>
    [SerializableProperty]
    public Guid regionID { get; set; }

    /// <summary>
    /// Resolves the current region in the referenced sheet.
    /// </summary>
    /// <param name="region">
    /// The region if the sheet and the selected identity still exist.
    /// </param>
    /// <returns>
    /// True when the reference points to a current region.
    /// </returns>
    public readonly bool TryResolve([NotNullWhen(true)] out SpriteRegion? region)
    {
        region = null;
        return sheet is { } source && source.TryGetRegion(
            regionID,
            out region
        );
    }
}
