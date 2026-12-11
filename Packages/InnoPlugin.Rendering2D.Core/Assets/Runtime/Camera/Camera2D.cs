using System;
using InnoEditor.Annotations;
using InnoEngine.Mathematics;
using InnoEngine.Reflection;
using InnoEngine.Scene;
using InnoEngine.Serialization;

namespace Inno.Plugin.Rendering2D.Core;

/// <summary>
/// Defines an orthographic camera for a named 2D output.
/// </summary>
[StableTypeID("0248cf8c-5a8e-4557-9fcf-80c8c60d22ba")]
public sealed class Camera2D : GameBehavior
{
    private float m_size = 5f;
    private string m_output = "primary";

    /// <summary>
    /// Gets or sets the vertical half-size in world units.
    /// </summary>
    [SerializableProperty]
    [InspectorName("Orthographic Size")]
    public float orthographicSize
    {
        get => m_size;
        set => m_size = float.IsFinite(value) && value > 0f
            ? value
            : throw new ArgumentOutOfRangeException(nameof(value));
    }

    /// <summary>
    /// Gets or sets the identifier of the output displayed by this camera.
    /// </summary>
    [SerializableProperty]
    [InspectorName("Output")]
    public string output
    {
        get => m_output;
        set => m_output = !string.IsNullOrWhiteSpace(value)
            ? value.Trim()
            : throw new ArgumentException("An output name is required.", nameof(value));
    }

    /// <summary>
    /// Gets or sets the camera priority when multiple cameras use the same output.
    /// </summary>
    [SerializableProperty]
    [InspectorName("Priority")]
    public int priority { get; set; }

    /// <summary>
    /// Gets or sets the color behind the scene.
    /// </summary>
    [SerializableProperty]
    [InspectorName("Background")]
    public Color background { get; set; } = new(0.08f, 0.09f, 0.11f, 1f);
}
