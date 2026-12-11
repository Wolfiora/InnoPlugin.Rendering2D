using System;
using InnoEngine.Serialization;

namespace Inno.Plugin.Rendering2D.Core;

/// <summary>
/// Stores a sorting-layer identity and its editable display name.
/// </summary>
public struct SortingLayer
{
    /// <summary>
    /// Gets or sets the identity used in scene and prefab references.
    /// </summary>
    [SerializableProperty]
    public Guid id { get; set; }

    /// <summary>
    /// Gets or sets the display name.
    /// </summary>
    [SerializableProperty]
    public string name { get; set; }
}
