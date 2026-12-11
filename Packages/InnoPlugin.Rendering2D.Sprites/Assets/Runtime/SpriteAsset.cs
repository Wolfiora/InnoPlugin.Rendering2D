using System;
using InnoEngine.Assets;
using InnoEngine.Mathematics;
using InnoEngine.Reflection;
using InnoEngine.Serialization;

namespace Inno.Plugin.Rendering2D.Sprites;

/// <summary>
/// Describes one independently addressable region of a stock texture.
/// </summary>
[StableTypeID("fbe16474-dd72-4cae-a65e-f0433a0779bd")]
public sealed class SpriteAsset : AssetObject
{
    /// <summary>
    /// Gets or sets the persistent identity of the parent texture.
    /// </summary>
    [SerializableProperty]
    public Guid textureID { get; set; }

    /// <summary>
    /// Gets or sets the top-left pixel rectangle in the original texture.
    /// </summary>
    [SerializableProperty]
    public RectInt rect { get; set; }

    /// <summary>
    /// Gets or sets the bottom-left normalized pivot.
    /// </summary>
    [SerializableProperty]
    public Vector2 pivot { get; set; }

    /// <summary>
    /// Gets or sets the left, bottom, right and top borders in pixels.
    /// </summary>
    [SerializableProperty]
    public Vector4 border { get; set; }

    /// <summary>
    /// Gets or sets the authored region-local outlines.
    /// </summary>
    [SerializableProperty]
    public SpriteOutline[] outlines { get; set; } = [];

    /// <summary>
    /// Gets or sets the source pixels per world unit.
    /// </summary>
    [SerializableProperty]
    public float pixelsPerUnit { get; set; } = 100f;
}
