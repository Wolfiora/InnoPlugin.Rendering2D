using InnoEngine.Mathematics;
using InnoEngine.Reflection;
using InnoEngine.Scene;
using InnoEngine.Serialization;

namespace Inno.Plugin.Rendering2D.Lighting;

/// <summary>
/// Provides a local-space polygon that point and spot lights can use to cast shadows.
/// </summary>
[StableTypeID("287692c9-9112-4906-a6e7-16580a6b8a8c")]
public sealed class ShadowCaster2D : GameBehavior
{
    /// <summary>
    /// Gets or sets whether this caster blocks eligible 2D lights.
    /// </summary>
    [SerializableProperty]
    public bool castsShadows { get; set; } = true;

    /// <summary>
    /// Gets or sets the closed shadow shape in local coordinates.
    /// </summary>
    [SerializableProperty]
    public Vector2[] shape { get; set; } =
    [
        new(-0.5f, -0.5f),
        new(0.5f, -0.5f),
        new(0.5f, 0.5f),
        new(-0.5f, 0.5f)
    ];
}
