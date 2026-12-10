using System;
using System.Collections.Generic;
using System.Linq;

namespace Inno.Plugin.Rendering2D.Tilemap;

internal sealed class TileBrushStroke(Tilemap2D target)
{
    // Bound pointer-driven edits before iterating or allocating the affected cells.
    private const int MAX_CELLS = 65_536;
    private readonly Dictionary<GridCell, TilemapCell?> m_pending = [];
    private bool m_closed;

    internal Tilemap2D target { get; } = target;

    internal void Set(
        GridCell address,
        TilemapCell? value
    ) {
        ObjectDisposedException.ThrowIf(m_closed, this);
        TilemapCell? before = target.TryGetCell(address, out TilemapCell current) ? current : null;
        TilemapCell? after = value is { tile: not null } cell
            ? cell with { x = address.x, y = address.y, z = address.z }
            : null;
        if (before == after)
        {
            m_pending.Remove(address);
        }
        else if (m_pending.Count < MAX_CELLS || m_pending.ContainsKey(address))
        {
            m_pending[address] = after;
        }
        else
        {
            throw new InvalidOperationException("This stroke exceeds the maximum number of edited cells.");
        }
    }

    internal void Line(
        GridCell from,
        GridCell to,
        TilemapCell? value
    ) {
        long dx = Math.Abs((long)to.x - from.x);
        long dy = Math.Abs((long)to.y - from.y);
        if (from.z != to.z || Math.Max(dx, dy) >= MAX_CELLS)
        {
            throw new InvalidOperationException("This stroke exceeds the editable grid plane or range.");
        }
        int x = from.x;
        int y = from.y;
        int sx = Math.Sign((long)to.x - from.x);
        int sy = Math.Sign((long)to.y - from.y);
        long error = dx - dy;
        while (true)
        {
            Set(new GridCell(x, y, from.z), value);
            if (x == to.x && y == to.y)
            {
                break;
            }
            long doubled = 2 * error;
            if (doubled > -dy)
            {
                error -= dy;
                x += sx;
            }
            if (doubled < dx)
            {
                error += dx;
                y += sy;
            }
        }
    }

    internal void Box(
        GridCell from,
        GridCell to,
        TilemapCell? value
    ) {
        long width = Math.Abs((long)to.x - from.x) + 1;
        long height = Math.Abs((long)to.y - from.y) + 1;
        if (from.z != to.z || width > MAX_CELLS || height > MAX_CELLS / width)
        {
            throw new InvalidOperationException("This box exceeds the editable grid plane or range.");
        }
        int left = Math.Min(from.x, to.x);
        int bottom = Math.Min(from.y, to.y);
        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++)
            {
                Set(new GridCell(left + x, bottom + y, from.z), value);
            }
        }
    }

    internal void Flood(
        GridCell start,
        TilemapCell value
    ) {
        TileAsset? replaced = target.GetTile(start);
        if (ReferenceEquals(replaced, value.tile))
        {
            return;
        }
        TilemapCell[] plane = replaced is null ? target.cells.Where(cell => cell.z == start.z).ToArray() : [];
        int left = plane.Length == 0 ? start.x : Math.Min(start.x, plane.Min(static cell => cell.x));
        int right = plane.Length == 0 ? start.x : Math.Max(start.x, plane.Max(static cell => cell.x));
        int bottom = plane.Length == 0 ? start.y : Math.Min(start.y, plane.Min(static cell => cell.y));
        int top = plane.Length == 0 ? start.y : Math.Max(start.y, plane.Max(static cell => cell.y));
        HashSet<GridCell> visited = [start];
        Queue<GridCell> queue = new([start]);
        while (queue.TryDequeue(out GridCell address))
        {
            if (!ReferenceEquals(replaced, target.GetTile(address)))
            {
                continue;
            }
            Set(address, value);
            Visit((long)address.x - 1, address.y);
            Visit((long)address.x + 1, address.y);
            Visit(address.x, (long)address.y - 1);
            Visit(address.x, (long)address.y + 1);
        }

        void Visit(
            long x,
            long y
        ) {
            if (x is < int.MinValue or > int.MaxValue || y is < int.MinValue or > int.MaxValue
                || (replaced is null && (x < left || x > right || y < bottom || y > top)))
            {
                return;
            }
            var address = new GridCell((int)x, (int)y, start.z);
            if (visited.Add(address))
            {
                queue.Enqueue(address);
            }
        }
    }

    internal void Move(
        GridCell from,
        GridCell to,
        GridCell destination
    ) {
        int left = Math.Min(from.x, to.x);
        int bottom = Math.Min(from.y, to.y);
        int right = Math.Max(from.x, to.x);
        int top = Math.Max(from.y, to.y);
        if (from.z != to.z || from.z != destination.z
            || (long)destination.x + right - left > int.MaxValue
            || (long)destination.y + top - bottom > int.MaxValue)
        {
            throw new InvalidOperationException("This move exceeds the editable grid plane or range.");
        }
        TilemapCell[] selected = target.cells.Where(cell => cell.z == from.z
            && cell.x >= left && cell.x <= right && cell.y >= bottom && cell.y <= top).ToArray();
        foreach (TilemapCell cell in selected)
        {
            Set(cell.address, null);
        }
        foreach (TilemapCell cell in selected)
        {
            var address = new GridCell((int)((long)destination.x + cell.x - left),
                (int)((long)destination.y + cell.y - bottom), destination.z);
            Set(address, cell);
        }
    }

    internal TilemapCell[]? Finish()
    {
        ObjectDisposedException.ThrowIf(m_closed, this);
        m_closed = true;
        if (m_pending.Count == 0)
        {
            return null;
        }
        var cells = target.cells.Where(cell => !m_pending.ContainsKey(cell.address)).ToList();
        foreach (TilemapCell? value in m_pending.Values)
        {
            if (value is { } present)
            {
                cells.Add(present);
            }
        }
        m_pending.Clear();
        return cells.OrderBy(static cell => cell.z).ThenBy(static cell => cell.y).ThenBy(static cell => cell.x).ToArray();
    }

    internal void Cancel()
    {
        m_closed = true;
        m_pending.Clear();
    }
}
