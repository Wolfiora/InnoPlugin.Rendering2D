using InnoEngine.Mathematics;
using InnoEngine.Serialization;

namespace Inno.Plugin.Rendering2D.Sprites;

/// <summary>
/// Stores one closed polygon of a custom sprite render outline.
/// </summary>
[GenerateSerializationConverter]
public sealed class SpriteOutline : ISerializable
{
    /// <summary>
    /// Gets or sets the polygon vertices, without repeating the first vertex at the end.
    /// </summary>
    [SerializableProperty]
    public Vector2[] vertices { get; set; } = [];
}
