using System;
using System.Collections.Generic;
using System.Linq;
using InnoEngine.Mathematics;
using InnoEngine.Reflection;
using InnoEngine.Scene;
using InnoEngine.Serialization;

namespace Inno.Plugin.Rendering2D.Tilemap;

/// <summary>
/// Stores occupied Tilemap cells directly in the owning scene or prefab.
/// </summary>
[StableTypeID("47694eb2-7d9f-4c69-a877-b29f143a11df")]
public sealed class Tilemap2D : GameBehavior
{
    private readonly Dictionary<GridCell, TilemapCell> m_cells = [];

    /// <summary>
    /// Gets or sets the frame rate used by animated Rule Tiles.
    /// </summary>
    [SerializableProperty]
    public float animationFrameRate { get; set; } = 1f;

    /// <summary>
    /// Gets or sets the tint multiplied over all cells.
    /// </summary>
    [SerializableProperty]
    public Color color { get; set; } = Color.WHITE;

    /// <summary>
    /// Gets or sets the placement offset within each cell.
    /// </summary>
    [SerializableProperty]
    public Vector3 tileAnchor { get; set; } = new(0.5f, 0.5f, 0f);

    /// <summary>
    /// Gets or sets the occupied cells in depth, row and column order.
    /// </summary>
    [SerializableProperty]
    public TilemapCell[] cells
    {
        get => m_cells.Values.OrderBy(static value => value.z)
            .ThenBy(static value => value.y).ThenBy(static value => value.x).ToArray();
        set
        {
            ArgumentNullException.ThrowIfNull(value);
            m_cells.Clear();
            foreach (TilemapCell cell in value)
            {
                if (cell.tile is not null)
                {
                    m_cells[cell.address] = cell;
                }
            }
        }
    }

    /// <summary>
    /// Gets the count of occupied cells.
    /// </summary>
    public int cellCount => m_cells.Count;

    /// <summary>
    /// Finds the nearest Grid on this object or an ancestor.
    /// </summary>
    /// <returns>
    /// The owning Grid, or null if no Grid contains this Tilemap.
    /// </returns>
    public Grid2D? FindGrid()
    {
        for (Transform? owner = gameObject.transform; owner is not null; owner = owner.parent)
        {
            if (owner.gameObject.TryGetComponent(out Grid2D? grid))
            {
                return grid;
            }
        }
        return null;
    }

    /// <summary>
    /// Looks up one occupied cell without allocating or expanding unoccupied coordinates.
    /// </summary>
    /// <param name="address">
    /// The signed cell address.
    /// </param>
    /// <param name="cell">
    /// The stored value when the cell is occupied.
    /// </param>
    /// <returns>
    /// True when an occupied cell exists at the address.
    /// </returns>
    public bool TryGetCell(
        GridCell address,
        out TilemapCell cell
    ) => m_cells.TryGetValue(address, out cell);

    /// <summary>
    /// Gets the Tile assigned to an address.
    /// </summary>
    /// <param name="address">
    /// The signed cell address.
    /// </param>
    /// <returns>
    /// The assigned Tile, or null if the cell is empty.
    /// </returns>
    public TileAsset? GetTile(GridCell address) => m_cells.TryGetValue(address, out TilemapCell cell) ? cell.tile : null;

    internal IEnumerable<TilemapCell> OccupiedCells() => m_cells.Values;
}
