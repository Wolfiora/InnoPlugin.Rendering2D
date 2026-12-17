using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using InnoEngine.Assets;
using InnoEngine.Mathematics;
using InnoEngine.Reflection;
using InnoEngine.Serialization;

namespace Inno.Plugin.Rendering2D;

/// <summary>
/// Stores one deterministic sparse chunk of tile cells.
/// </summary>
public struct TilemapChunk2D
{
    /// <summary>
    /// Gets or sets the owning layer identity.
    /// </summary>
    [SuppressMessage("InnoStyle", "NM-13", Justification = "Existing tilemap assets serialize this property name.")]
    public int layerId { get; set; }

    /// <summary>
    /// Gets or sets the horizontal chunk coordinate.
    /// </summary>
    public int x { get; set; }

    /// <summary>
    /// Gets or sets the vertical chunk coordinate.
    /// </summary>
    public int y { get; set; }

    /// <summary>
    /// Gets or sets cells in deterministic Y then X order.
    /// </summary>
    public TilemapCell2D[] cells { get; set; }
}
