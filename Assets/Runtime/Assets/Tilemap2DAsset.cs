using System;
using System.Collections.Generic;
using System.Linq;
using InnoEngine.Assets;
using InnoEngine.Mathematics;
using InnoEngine.Reflection;
using InnoEngine.Serialization;

namespace Inno.Plugin.Rendering2D;

/// <summary>
/// Stores a sparse, layered, chunked tilemap without expanding empty cells.
/// </summary>
[StableTypeID("8bb5f309-b750-4555-b26d-63ca793e5ae6")]
public sealed class Tilemap2DAsset : AssetObject
{
    private readonly Dictionary<ChunkKey, ulong> m_chunkRevisions = [];
    private TilemapLayer2D[] m_layers = [TilemapLayer2D.CreateDefault()];
    private TilemapChunk2D[] m_chunks = [];
    private GridLayout m_layout;
    private Vector2 m_cellGap;
    private Vector2 m_cellSize = Vector2.ONE;
    private int m_chunkSize = 32;
    private ulong m_revision = 1;

    /// <summary>
    /// Gets or sets the TileSet used to resolve cell visuals and metadata.
    /// </summary>
    [SerializableProperty]
    public TileSet2DAsset? tileSet
    {
        get;
        set
        {
            if (ReferenceEquals(field, value))
            {
                return;
            }
            field = value;
            InvalidateAllChunks();
        }
    }

    /// <summary>
    /// Gets or sets the cell projection shared by painting, culling and rendering.
    /// </summary>
    [SerializableProperty]
    public GridLayout layout
    {
        get => m_layout;
        set
        {
            if (m_layout != value)
            {
                m_layout = value;
                InvalidateAllChunks();
            }
        }
    }

    /// <summary>
    /// Gets or sets spacing in local units. A negative gap permits overlapping tiles.
    /// </summary>
    [SerializableProperty]
    public Vector2 cellGap
    {
        get => m_cellGap;
        set
        {
            if (!m_cellGap.Equals(value))
            {
                m_cellGap = value;
                InvalidateAllChunks();
            }
        }
    }

    /// <summary>
    /// Gets the local grid for this map. The layer ID is the depth in Isometric Z as Y.
    /// </summary>
    public Grid2D grid
        => new(
            new Vector3(MathF.Max(0.0001f, cellSize.x), MathF.Max(0.0001f, cellSize.y), 1f),
            new Vector3(cellGap.x, cellGap.y, 0f),
            layout
        );

    /// <summary>
    /// Gets or sets world dimensions of one cell.
    /// </summary>
    [SerializableProperty]
    public Vector2 cellSize
    {
        get => m_cellSize;
        set
        {
            if (m_cellSize.Equals(value))
            {
                return;
            }
            m_cellSize = value;
            InvalidateAllChunks();
        }
    }

    /// <summary>
    /// Gets or sets the positive square chunk dimension in cells.
    /// </summary>
    [SerializableProperty]
    public int chunkSize
    {
        get => m_chunkSize;
        set
        {
            if (value <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(value), "Tilemap chunk size must be positive.");
            }
            if (m_chunkSize == value)
            {
                return;
            }
            m_chunkSize = value;
            RepartitionChunks();
        }
    }

    /// <summary>
    /// Gets or sets ordered authoring layers.
    /// </summary>
    [SerializableProperty]
    public TilemapLayer2D[] layers
    {
        get => m_layers;
        set
        {
            m_layers = value?.OrderBy(static layer => layer.order).ThenBy(static layer => layer.id).ToArray() ?? [];
            InvalidateAllChunks();
        }
    }

    /// <summary>
    /// Gets or sets sparse chunks in deterministic layer, Y, X order.
    /// </summary>
    [SerializableProperty]
    public TilemapChunk2D[] chunks
    {
        get => m_chunks;
        set
        {
            m_chunks = SortChunks(value ?? []);
            InvalidateAllChunks();
        }
    }

    /// <summary>
    /// Gets the monotonic runtime revision of all tilemap content and layout.
    /// </summary>
    public ulong revision => m_revision;

    /// <summary>
    /// Gets the last runtime revision that changed one sparse chunk.
    /// </summary>
    /// <param name="layerID">
    /// Stable layer identity.
    /// </param>
    /// <param name="chunkX">
    /// Horizontal chunk coordinate.
    /// </param>
    /// <param name="chunkY">
    /// Vertical chunk coordinate.
    /// </param>
    /// <returns>
    /// The non-zero revision, or zero when the chunk has never existed in this generation.
    /// </returns>
    public ulong GetChunkRevision(
        int layerID,
        int chunkX,
        int chunkY
    ) => m_chunkRevisions.TryGetValue(new ChunkKey(layerID, chunkX, chunkY), out ulong value)
         ? value
         : 0;

    /// <summary>
    /// Replaces all layers after validating stable identities.
    /// </summary>
    /// <param name="layers">
    /// Complete layer set.
    /// </param>
    /// <exception cref="ArgumentException">
    /// Thrown when layer IDs or names are invalid.
    /// </exception>
    public void SetLayers(IEnumerable<TilemapLayer2D> layers)
    {
        ArgumentNullException.ThrowIfNull(layers);
        TilemapLayer2D[] values = layers.ToArray();
        if (values.Length == 0 || values.Any(static layer => layer.id < 0 || string.IsNullOrWhiteSpace(layer.name)))
        {
            throw new ArgumentException("A tilemap requires at least one named layer with a non-negative ID.", nameof(layers));
        }
        if (values.Select(static layer => layer.id).Distinct().Count() != values.Length)
        {
            throw new ArgumentException("Tilemap layer IDs must be unique.", nameof(layers));
        }
        this.layers = values;
    }

    /// <summary>
    /// Creates or replaces one sparse cell.
    /// </summary>
    /// <param name="layerID">
    /// Stable destination layer identity.
    /// </param>
    /// <param name="cell">
    /// Cell value to store.
    /// </param>
    /// <exception cref="InvalidOperationException">
    /// Thrown when the layer is undefined.
    /// </exception>
    public void SetCell(
        int layerID,
        TilemapCell2D cell
    ) => _ = ApplyCells([TilemapCellWrite2D.Set(layerID, cell)]);

    /// <summary>
    /// Removes one sparse cell and its chunk when the chunk becomes empty.
    /// </summary>
    /// <param name="x">
    /// Horizontal cell coordinate.
    /// </param>
    /// <param name="y">
    /// Vertical cell coordinate.
    /// </param>
    /// <param name="layerID">
    /// Stable layer identity.
    /// </param>
    /// <returns>
    /// <see langword="true"/> when a cell was removed.
    /// </returns>
    public bool RemoveCell(
        int x,
        int y,
        int layerID = 0
    ) => ApplyCells([TilemapCellWrite2D.Remove(layerID, x, y)]) != 0;

    /// <summary>
    /// Applies a batch of sparse writes while rebuilding each affected chunk at most once.
    /// </summary>
    /// <param name="writes">
    /// Writes whose last value wins for duplicate coordinates.
    /// </param>
    /// <returns>
    /// The number of cells whose stored value or occupancy changed.
    /// </returns>
    /// <exception cref="InvalidOperationException">
    /// Thrown when a destination layer is undefined.
    /// </exception>
    public int ApplyCells(IEnumerable<TilemapCellWrite2D> writes)
    {
        ArgumentNullException.ThrowIfNull(writes);
        ValidateChunkSize();
        var grouped = new Dictionary<ChunkKey, Dictionary<CellKey, TilemapCellWrite2D>>();
        foreach (TilemapCellWrite2D write in writes)
        {
            if (!m_layers.Any(layer => layer.id == write.layerID))
            {
                throw new InvalidOperationException($"Tilemap layer '{write.layerID}' is not defined.");
            }
            (int chunkX, int chunkY) = GetChunkCoordinates(write.x, write.y);
            var chunkKey = new ChunkKey(write.layerID, chunkX, chunkY);
            if (!grouped.TryGetValue(chunkKey, out Dictionary<CellKey, TilemapCellWrite2D>? chunkWrites))
            {
                grouped.Add(chunkKey, chunkWrites = []);
            }
            chunkWrites[new CellKey(write.x, write.y)] = write;
        }

        int changed = 0;
        foreach ((ChunkKey key, Dictionary<CellKey, TilemapCellWrite2D> chunkWrites) in grouped)
        {
            int chunkIndex = FindChunk(key);
            TilemapChunk2D existing = chunkIndex >= 0
                                      ? m_chunks[chunkIndex]
                                      : new TilemapChunk2D { layerId = key.layerID, x = key.x, y = key.y, cells = [] };
            var cells = new Dictionary<CellKey, TilemapCell2D>();
            foreach (TilemapCell2D cell in existing.cells ?? [])
            {
                cells[new CellKey(cell.x, cell.y)] = cell;
            }

            int chunkChanges = 0;
            foreach ((CellKey cellKey, TilemapCellWrite2D write) in chunkWrites)
            {
                if (!write.hasValue)
                {
                    if (cells.Remove(cellKey))
                    {
                        chunkChanges++;
                    }
                    continue;
                }
                TilemapCell2D normalized = write.value;
                normalized.x = write.x;
                normalized.y = write.y;
                normalized.quarterTurns = ((normalized.quarterTurns % 4) + 4) % 4;
                if (cells.TryGetValue(cellKey, out TilemapCell2D current)
                    && EqualityComparer<TilemapCell2D>.Default.Equals(current, normalized)
                ) {
                    continue;
                }
                cells[cellKey] = normalized;
                chunkChanges++;
            }
            if (chunkChanges == 0)
            {
                continue;
            }

            changed += chunkChanges;
            if (cells.Count == 0)
            {
                if (chunkIndex >= 0)
                {
                    m_chunks = m_chunks.Where((
                        _,
                        index
                    ) => index != chunkIndex).ToArray();
                }
            }
            else
            {
                existing.cells = SortCells(cells.Values);
                if (chunkIndex >= 0)
                {
                    m_chunks[chunkIndex] = existing;
                }
                else
                {
                    Array.Resize(ref m_chunks, m_chunks.Length + 1);
                    m_chunks[^1] = existing;
                    m_chunks = SortChunks(m_chunks);
                }
            }
            MarkChunkChanged(key);
        }
        return changed;
    }

    /// <summary>
    /// Tries to resolve one sparse cell.
    /// </summary>
    /// <param name="x">
    /// Horizontal cell coordinate.
    /// </param>
    /// <param name="y">
    /// Vertical cell coordinate.
    /// </param>
    /// <param name="layerID">
    /// Stable layer identity.
    /// </param>
    /// <param name="cell">
    /// Receives the matching cell.
    /// </param>
    /// <returns>
    /// <see langword="true"/> when a cell exists.
    /// </returns>
    public bool TryGetCell(
        int x,
        int y,
        int layerID,
        out TilemapCell2D cell
    ) {
        ValidateChunkSize();
        (int chunkX, int chunkY) = GetChunkCoordinates(x, y);
        int chunkIndex = Array.FindIndex(m_chunks, candidate => (
            candidate.layerId == layerID && candidate.x == chunkX && candidate.y == chunkY
        ));
        if (chunkIndex >= 0)
        {
            TilemapCell2D[] cells = m_chunks[chunkIndex].cells ?? [];
            int cellIndex = Array.FindIndex(cells, candidate => candidate.x == x && candidate.y == y);
            if (cellIndex >= 0)
            {
                cell = cells[cellIndex];
                return true;
            }
        }
        cell = default;
        return false;
    }

    /// <summary>
    /// Gets the layer descriptor for a stable identity.
    /// </summary>
    /// <param name="layerID">
    /// Stable layer identity.
    /// </param>
    /// <param name="layer">
    /// Receives the matching layer.
    /// </param>
    /// <returns>
    /// <see langword="true"/> when the layer exists.
    /// </returns>
    public bool TryGetLayer(
        int layerID,
        out TilemapLayer2D layer
    ) {
        int index = Array.FindIndex(m_layers, candidate => candidate.id == layerID);
        layer = index >= 0 ? m_layers[index] : default;
        return index >= 0;
    }

    private void ValidateChunkSize()
    {
        if (chunkSize <= 0)
        {
            throw new InvalidOperationException("Tilemap chunk size must be positive.");
        }
    }

    private (int x, int y) GetChunkCoordinates(
        int x,
        int y
    ) => (FloorDivide(x, chunkSize), FloorDivide(y, chunkSize));

    private int FindChunk(ChunkKey key)
        => Array.FindIndex(m_chunks, candidate => (
            candidate.layerId == key.layerID && candidate.x == key.x && candidate.y == key.y
        ));

    private void RepartitionChunks()
    {
        TilemapCellWrite2D[] writes = m_chunks
            .SelectMany(static chunk => (chunk.cells ?? []).Select(cell => TilemapCellWrite2D.Set(chunk.layerId, cell)))
            .ToArray();
        m_chunks = [];
        m_chunkRevisions.Clear();
        if (writes.Length == 0)
        {
            BumpRevision();
            return;
        }
        _ = ApplyCells(writes);
    }

    private void InvalidateAllChunks()
    {
        ulong value = BumpRevision();
        m_chunkRevisions.Clear();
        for (int index = 0; index < m_chunks.Length; index++)
        {
            TilemapChunk2D chunk = m_chunks[index];
            m_chunkRevisions[new ChunkKey(chunk.layerId, chunk.x, chunk.y)] = value;
        }
    }

    private void MarkChunkChanged(ChunkKey key) => m_chunkRevisions[key] = BumpRevision();

    private ulong BumpRevision()
    {
        m_revision++;
        if (m_revision == 0)
        {
            m_revision = 1;
        }
        return m_revision;
    }

    private static int FloorDivide(
        int value,
        int divisor
    ) {
        int quotient = value / divisor;
        int remainder = value % divisor;
        return remainder < 0 ? quotient - 1 : quotient;
    }

    private static TilemapCell2D[] SortCells(IEnumerable<TilemapCell2D> cells)
        => cells.OrderBy(static cell => cell.y).ThenBy(static cell => cell.x).ToArray();

    private static TilemapChunk2D[] SortChunks(IEnumerable<TilemapChunk2D> chunks)
        => chunks.OrderBy(static chunk => chunk.layerId)
            .ThenBy(static chunk => chunk.y)
            .ThenBy(static chunk => chunk.x)
            .ToArray();

    private readonly record struct ChunkKey(
        int layerID,
        int x,
        int y
    );

    private readonly record struct CellKey(
        int x,
        int y
    );
}
