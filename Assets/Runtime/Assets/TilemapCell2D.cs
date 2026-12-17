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
/// Stores one sparse tilemap cell with transform flags and tint.
/// </summary>
public struct TilemapCell2D
{
    /// <summary>
    /// Gets or sets integer horizontal cell position.
    /// </summary>
    public int x { get; set; }

    /// <summary>
    /// Gets or sets integer vertical cell position.
    /// </summary>
    public int y { get; set; }

    /// <summary>
    /// Gets or sets the stable TileSet identity.
    /// </summary>
    [SuppressMessage("InnoStyle", "NM-13", Justification = "Existing tilemap assets serialize this property name.")]
    public int tileId { get; set; }

    /// <summary>
    /// Gets or sets cell tint multiplied with TileSet and renderer tints.
    /// </summary>
    public Color color { get; set; }

    /// <summary>
    /// Gets or sets horizontal mirroring.
    /// </summary>
    public bool flipX { get; set; }

    /// <summary>
    /// Gets or sets vertical mirroring.
    /// </summary>
    public bool flipY { get; set; }

    /// <summary>
    /// Gets or sets clockwise quarter turns in the range zero through three.
    /// </summary>
    public int quarterTurns { get; set; }
}
