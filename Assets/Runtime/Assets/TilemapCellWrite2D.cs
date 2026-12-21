using System;
using System.Collections.Generic;
using System.Linq;
using InnoEngine.Assets;
using InnoEngine.Mathematics;
using InnoEngine.Reflection;
using InnoEngine.Serialization;

namespace Inno.Plugin.Rendering2D;

/// <summary>
/// Describes one batched sparse-cell write without using sentinel tile identifiers.
/// </summary>
public readonly record struct TilemapCellWrite2D
{
    private TilemapCellWrite2D(
        int layerID,
        int x,
        int y,
        bool hasValue,
        TilemapCell2D value
    ) {
        this.layerID = layerID;
        this.x = x;
        this.y = y;
        this.hasValue = hasValue;
        this.value = value;
    }

    /// <summary>
    /// Gets the stable destination layer identity.
    /// </summary>
    public int layerID { get; }

    /// <summary>
    /// Gets the horizontal destination coordinate.
    /// </summary>
    public int x { get; }

    /// <summary>
    /// Gets the vertical destination coordinate.
    /// </summary>
    public int y { get; }

    /// <summary>
    /// Gets whether this write stores a cell instead of removing it.
    /// </summary>
    public bool hasValue { get; }

    /// <summary>
    /// Gets the value stored when <see cref="hasValue"/> is true.
    /// </summary>
    public TilemapCell2D value { get; }

    /// <summary>
    /// Creates a write that stores a cell at its own coordinates.
    /// </summary>
    /// <param name="layerID">
    /// Stable destination layer identity.
    /// </param>
    /// <param name="value">
    /// Complete cell value.
    /// </param>
    /// <returns>
    /// A store operation.
    /// </returns>
    public static TilemapCellWrite2D Set(
        int layerID,
        TilemapCell2D value
    ) => new(layerID, value.x, value.y, true, value);

    /// <summary>
    /// Creates a write that removes a cell when present.
    /// </summary>
    /// <param name="layerID">
    /// Stable destination layer identity.
    /// </param>
    /// <param name="x">
    /// Horizontal cell coordinate.
    /// </param>
    /// <param name="y">
    /// Vertical cell coordinate.
    /// </param>
    /// <returns>
    /// A remove operation.
    /// </returns>
    public static TilemapCellWrite2D Remove(
        int layerID,
        int x,
        int y
    ) => new(layerID, x, y, false, default);
}
