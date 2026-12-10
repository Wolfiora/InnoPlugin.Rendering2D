using InnoEngine.Mathematics;
using InnoEngine.Reflection;
using InnoEngine.Serialization;

namespace Inno.Plugin.Rendering2D.Sprites;

/// <summary>
/// Stores the Sprite producer's private source metadata independently of the stock texture importer.
/// </summary>
[StableTypeID("13905a95-440f-4852-b38e-38857ff5b2d6")]
public sealed class SpriteTextureSettings : ISerializable
{
    /// <summary>
    /// Gets or sets whether the source publishes no Sprites, one Sprite, or the authored regions.
    /// </summary>
    [SerializableProperty]
    public SpriteImportMode mode { get; set; }

    /// <summary>
    /// Gets or sets the number of source pixels per world unit.
    /// </summary>
    [SerializableProperty]
    public float pixelsPerUnit { get; set; } = 100f;

    /// <summary>
    /// Gets or sets the default pivot for a whole-image Sprite.
    /// </summary>
    [SerializableProperty]
    public Vector2 pivot { get; set; } = new(0.5f, 0.5f);

    /// <summary>
    /// Gets or sets the custom outlines for the whole-image Sprite in Single mode.
    /// </summary>
    [SerializableProperty]
    public SpriteOutline[] singleOutlines { get; set; } = [];

    /// <summary>
    /// Gets or sets the regions published in Multiple mode.
    /// </summary>
    [SerializableProperty]
    public SpriteRegion[] regions { get; set; } = [];
}

/// <summary>
/// Controls how the source texture contributes Sprites.
/// </summary>
public enum SpriteImportMode
{
    /// <summary>
    /// Publishes only the stock texture.
    /// </summary>
    None,

    /// <summary>
    /// Publishes a Sprite covering the entire texture.
    /// </summary>
    Single,

    /// <summary>
    /// Publishes one Sprite for each authored region.
    /// </summary>
    Multiple
}
