using System;
using System.Collections.Generic;
using System.Linq;
using InnoEngine.Assets;
using InnoEngine.Mathematics;
using InnoEngine.Reflection;
using InnoEngine.Serialization;

namespace Inno.Plugin.Rendering2D;

/// <summary>
/// Defines one relative condition in a deterministic rule-tile pattern.
/// </summary>
public struct TileNeighborCondition2D
{
    /// <summary>
    /// Gets or sets the horizontal cell offset.
    /// </summary>
    public int x { get; set; }

    /// <summary>
    /// Gets or sets the vertical cell offset.
    /// </summary>
    public int y { get; set; }

    /// <summary>
    /// Gets or sets the required neighbor relationship.
    /// </summary>
    public TileNeighborRule2D rule { get; set; }
}
