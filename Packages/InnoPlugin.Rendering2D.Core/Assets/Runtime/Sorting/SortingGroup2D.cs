using System;
using InnoEditor.Annotations;
using InnoEngine.Reflection;
using InnoEngine.Scene;
using InnoEngine.Serialization;

namespace Inno.Plugin.Rendering2D.Core;

/// <summary>
/// Keeps descendant draws together when ordering them against external draws.
/// </summary>
[StableTypeID("fcfefa9e-9229-491f-8ef7-711dcb77568c")]
public sealed class SortingGroup2D : GameBehavior
{
    /// <summary>
    /// Gets or sets the persistent sorting layer identity.
    /// </summary>
    [SerializableProperty]
    [InspectorName("Sorting Layer")]
    public Guid sortingLayer { get; set; }

    /// <summary>
    /// Gets or sets the group's order within the sorting layer.
    /// </summary>
    [SerializableProperty]
    [InspectorName("Order in Layer")]
    public int orderInLayer { get; set; }

    /// <summary>
    /// Gets or sets whether the group sorts independently of its ancestor groups.
    /// </summary>
    [SerializableProperty]
    [InspectorName("Sort At Root")]
    public bool sortAtRoot { get; set; }
}
