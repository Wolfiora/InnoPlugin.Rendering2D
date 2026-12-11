using System;
using System.Collections.Generic;
using InnoEngine.Reflection;
using InnoEngine.Serialization;
using InnoEngine.Settings;

namespace Inno.Plugin.Rendering2D.Core;

/// <summary>
/// Defines project-wide sorting layers in back-to-front order.
/// </summary>
[StableTypeID("e0155f3d-985c-4e2a-8fe5-b28758b00fd0")]
[ProjectSettingDefinition("rendering2d.core.sorting-layers", allowPluginContributions: false)]
public sealed class SortingLayerSettings : ISerializable
{
    private SortingLayer[] m_layers = [new SortingLayer { id = Guid.Empty, name = "Default" }];

    /// <summary>Gets the persistent project setting identifier.</summary>
    public static ProjectSettingID id => new("rendering2d.core.sorting-layers");

    /// <summary>
    /// Gets a copy of the ordered layers or replaces them, retaining the built-in Default.
    /// </summary>
    [SerializableProperty]
    public SortingLayer[] layers
    {
        get => (SortingLayer[])m_layers.Clone();
        set
        {
            ArgumentNullException.ThrowIfNull(value);
            var identities = new HashSet<Guid>();
            var names = new HashSet<string>(StringComparer.Ordinal);
            foreach (SortingLayer layer in value)
            {
                if (layer.id == Guid.Empty && layer.name != "Default")
                {
                    throw new ArgumentException("The Default sorting layer cannot be renamed.", nameof(value));
                }
                if (string.IsNullOrWhiteSpace(layer.name) || !identities.Add(layer.id) || !names.Add(layer.name))
                {
                    throw new ArgumentException("Sorting layers require distinct identities and non-empty, distinct names.", nameof(value));
                }
            }
            if (!identities.Contains(Guid.Empty))
            {
                throw new ArgumentException("The Default sorting layer cannot be removed.", nameof(value));
            }
            m_layers = (SortingLayer[])value.Clone();
        }
    }

    /// <summary>
    /// Looks up the current ordering rank of a persisted layer identity.
    /// </summary>
    /// <param name="id">
    /// The identity stored by a sort group or drawable.
    /// </param>
    /// <param name="rank">
    /// The zero-based rank, or minus one for a missing layer.
    /// </param>
    /// <returns>
    /// True when the configured layers contain the identity.
    /// </returns>
    public bool TryGetRank(
        Guid id,
        out int rank
    ) {
        rank = Array.FindIndex(m_layers, layer => layer.id == id);
        return rank >= 0;
    }
}
