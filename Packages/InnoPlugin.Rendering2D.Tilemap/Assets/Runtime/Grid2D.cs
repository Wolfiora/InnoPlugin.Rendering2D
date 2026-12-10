using System;
using InnoEngine.Mathematics;
using InnoEngine.Reflection;
using InnoEngine.Scene;
using InnoEngine.Serialization;

namespace Inno.Plugin.Rendering2D.Tilemap;

/// <summary>
/// Maps signed logical cell addresses into the local coordinate system of a scene object.
/// </summary>
[StableTypeID("643e02e8-ec85-4a36-b664-368d787fd87f")]
public sealed class Grid2D : GameBehavior
{
    /// <summary>
    /// Gets or sets the positive dimensions of one cell before adding the gap.
    /// </summary>
    [SerializableProperty]
    public Vector3 cellSize { get; set; } = new(1, 1, 1);

    /// <summary>
    /// Gets or sets the spacing added between cells.
    /// </summary>
    [SerializableProperty]
    public Vector3 cellGap { get; set; }

    /// <summary>
    /// Gets or sets how the cell coordinates project onto the grid plane.
    /// </summary>
    [SerializableProperty]
    public GridLayout layout { get; set; }

    /// <summary>
    /// Gets or sets the permutation applied to logical coordinates before projection.
    /// </summary>
    [SerializableProperty]
    public GridSwizzle swizzle { get; set; }

    /// <summary>
    /// Gets the local origin of the supplied cell with an optional within-cell offset.
    /// </summary>
    /// <param name="cell">
    /// The logical cell address.
    /// </param>
    /// <param name="anchor">
    /// A local offset expressed as fractions of the cell step.
    /// </param>
    /// <returns>
    /// The projected local position.
    /// </returns>
    public Vector3 CellToLocal(
        GridCell cell,
        Vector3 anchor = default
    ) {
        Vector3 index = Swizzle(new Vector3(cell.x + anchor.x, cell.y + anchor.y, cell.z + anchor.z), swizzle);
        Vector3 step = Step();
        Vector3 projected = layout switch
        {
            GridLayout.Hexagon => new Vector3(index.x + 0.5f * index.y, 0.75f * index.y, index.z),
            GridLayout.Isometric => new Vector3(0.5f * (index.x - index.y), 0.5f * (index.x + index.y), index.z),
            GridLayout.IsometricZAsY => new Vector3(
                0.5f * (index.x - index.y),
                0.5f * (index.x + index.y) + index.z,
                index.z
            ),
            _ => index
        };
        return new Vector3(projected.x * step.x, projected.y * step.y, projected.z * step.z);
    }

    /// <summary>
    /// Picks the logical cell at a projected local position on the specified depth plane.
    /// </summary>
    /// <param name="point">
    /// A local position on the grid.
    /// </param>
    /// <param name="plane">
    /// The projected cell depth for a two-dimensional pick.
    /// </param>
    /// <returns>
    /// The cell containing the point.
    /// </returns>
    public GridCell LocalToCell(
        Vector3 point,
        int plane = 0
    ) {
        Vector3 step = Step();
        float x = point.x / step.x;
        float y = point.y / step.y - (layout == GridLayout.IsometricZAsY ? plane : 0);
        (int column, int row) = layout switch
        {
            GridLayout.Hexagon => RoundHex(x - y / 1.5f, y / 0.75f),
            GridLayout.Isometric or GridLayout.IsometricZAsY => (Floor(y + x), Floor(y - x)),
            _ => (Floor(x), Floor(y))
        };
        return swizzle switch
        {
            GridSwizzle.XZY => new GridCell(column, plane, row),
            GridSwizzle.YXZ => new GridCell(row, column, plane),
            GridSwizzle.YZX => new GridCell(plane, column, row),
            GridSwizzle.ZXY => new GridCell(row, plane, column),
            GridSwizzle.ZYX => new GridCell(plane, row, column),
            _ => new GridCell(column, row, plane)
        };
    }

    private Vector3 Step() => new(Length(cellSize.x, cellGap.x), Length(cellSize.y, cellGap.y), Length(cellSize.z, cellGap.z));

    private static float Length(
        float size,
        float gap
    ) {
        float step = size + gap;
        return float.IsFinite(step) && step > 0f ? step : 1f;
    }

    private static (int, int) RoundHex(
        float x,
        float y
    ) {
        float z = -x - y;
        float q = MathF.Round(x);
        float r = MathF.Round(y);
        float s = MathF.Round(z);
        float dx = MathF.Abs(q - x);
        float dy = MathF.Abs(r - y);
        float dz = MathF.Abs(s - z);
        if (dx > dy && dx > dz)
        {
            q = -r - s;
        }
        else if (dy > dz)
        {
            r = -q - s;
        }
        return (Floor(q), Floor(r));
    }

    private static int Floor(float value) => (int)Math.Clamp(Math.Floor(value), int.MinValue, int.MaxValue);

    private static Vector3 Swizzle(
        Vector3 value,
        GridSwizzle order
    ) => order switch
    {
        GridSwizzle.XZY => new Vector3(value.x, value.z, value.y),
        GridSwizzle.YXZ => new Vector3(value.y, value.x, value.z),
        GridSwizzle.YZX => new Vector3(value.y, value.z, value.x),
        GridSwizzle.ZXY => new Vector3(value.z, value.x, value.y),
        GridSwizzle.ZYX => new Vector3(value.z, value.y, value.x),
        _ => value
    };
}
