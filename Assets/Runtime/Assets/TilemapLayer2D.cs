using System;
using System.Collections.Generic;
using System.Linq;
using InnoEngine.Assets;
using InnoEngine.Mathematics;
using InnoEngine.Reflection;
using InnoEngine.Serialization;

namespace Inno.Plugin.Rendering2D;

/// <summary>
/// Describes one independently ordered tilemap layer.
/// </summary>
public struct TilemapLayer2D
{
    /// <summary>
    /// Gets or sets the stable non-negative layer identity.
    /// </summary>
    public int id { get; set; }

    /// <summary>
    /// Gets or sets the author-facing layer name.
    /// </summary>
    public string name { get; set; }

    /// <summary>
    /// Gets or sets whether the layer contributes visible cells.
    /// </summary>
    public bool visible { get; set; }

    /// <summary>
    /// Gets or sets the layer tint.
    /// </summary>
    public Color color { get; set; }

    /// <summary>
    /// Gets or sets relative painter order.
    /// </summary>
    public int order { get; set; }

    /// <summary>
    /// Creates the default visible tilemap layer.
    /// </summary>
    /// <returns>
    /// A white layer with stable identity zero.
    /// </returns>
    public static TilemapLayer2D CreateDefault()
        => new()
    {
        id = 0,
        name = "Ground",
        visible = true,
        color = Color.WHITE,
        order = 0
    };
}
