using System;
using InnoEngine.Reflection;
using InnoEngine.Serialization;

namespace Inno.Plugin.Rendering2D.Animation;

/// <summary>
/// Defines a one-dimensional blend over the clips in the same Animation asset.
/// </summary>
[GenerateSerializationConverter]
[StableTypeID("c1bcef5e-612f-4613-bf09-c8387aa0023b")]
public sealed class SpriteBlendTree2D : ISerializable
{
    [SerializableProperty]
    public Guid id { get; set; } = Guid.NewGuid();

    [SerializableProperty]
    public string name { get; set; } = "Blend Tree";

    /// <summary>
    /// Gets or sets the ID of the float parameter that controls the blend.
    /// </summary>
    [SerializableProperty]
    public Guid parameterID { get; set; }

    [SerializableProperty]
    public SpriteBlendChild2D[] children
    {
        get;
        set => field = value ?? [];
    } = [];
}
