using System;
using System.Collections.Generic;
using System.Linq;
using InnoEngine.Assets;
using InnoEngine.Mathematics;
using InnoEngine.Reflection;
using InnoEngine.Serialization;

namespace Inno.Plugin.Rendering2D;

/// <summary>
/// Selects how one neighboring cell participates in a rule-tile match.
/// </summary>
public enum TileNeighborRule2D
{
    /// <summary>
    /// The neighbor is ignored.
    /// </summary>
    Any,
    /// <summary>
    /// The neighbor must contain the same tile identity.
    /// </summary>
    Same,
    /// <summary>
    /// The neighbor must contain another tile identity or be empty.
    /// </summary>
    Different,
    /// <summary>
    /// The neighbor must be empty.
    /// </summary>
    Empty,
    /// <summary>
    /// The neighbor must contain any tile.
    /// </summary>
    Occupied,
    /// <summary>
    /// The neighbor must contain a different tile.
    /// </summary>
    Other
}
