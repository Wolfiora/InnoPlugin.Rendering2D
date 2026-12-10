using System;
using InnoEngine.Serialization;

namespace Inno.Plugin.Rendering2D.Animation;

/// <summary>
/// Moves one state to a position in the Animation graph.
/// </summary>
public record struct SpriteAnimatorStatePositionEdit
{
    [SerializableProperty]
    public Guid stateID { get; set; }

    [SerializableProperty]
    public float x { get; set; }

    [SerializableProperty]
    public float y { get; set; }
}
