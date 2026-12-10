using System;
using InnoEngine.Reflection;
using InnoEngine.Serialization;

namespace Inno.Plugin.Rendering2D.Animation;

/// <summary>
/// Places a clip on the float parameter axis of a Blend Tree.
/// </summary>
[StableTypeID("8c91f4fd-2504-4eaa-b1dc-a330d4783163")]
public record struct SpriteBlendChild2D
{
    [SerializableProperty]
    public Guid clipID { get; set; }

    [SerializableProperty]
    public float threshold { get; set; }
}
