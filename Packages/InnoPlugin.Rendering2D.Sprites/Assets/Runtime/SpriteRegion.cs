using System;
using InnoEngine.Mathematics;
using InnoEngine.Serialization;

namespace Inno.Plugin.Rendering2D.Sprites;

/// <summary>
/// Defines the editable part of a source texture addressed by a sprite reference.
/// </summary>
[GenerateSerializationConverter]
public sealed class SpriteRegion : ISerializable
{
    /// <summary>
    /// Gets or sets the region identity, independent of its name and rectangle.
    /// </summary>
    [SerializableProperty]
    public Guid id { get; set; }

    /// <summary>
    /// Gets or sets the region's display name.
    /// </summary>
    [SerializableProperty]
    public string name { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the source rectangle in top-left pixel coordinates.
    /// </summary>
    [SerializableProperty]
    public RectInt rect { get; set; }

    /// <summary>
    /// Gets or sets the pivot in normalized bottom-left coordinates.
    /// </summary>
    [SerializableProperty]
    public Vector2 pivot { get; set; } = new(
        0.5f,
        0.5f
    );

    /// <summary>
    /// Gets or sets the left, bottom, right and top border in pixels.
    /// </summary>
    [SerializableProperty]
    public Vector4 border { get; set; }

    /// <summary>
    /// Gets or sets the custom render outlines in region-local pixels, measured from the bottom left.
    /// </summary>
    [SerializableProperty]
    public SpriteOutline[] outlines { get; set; } = [];
}
