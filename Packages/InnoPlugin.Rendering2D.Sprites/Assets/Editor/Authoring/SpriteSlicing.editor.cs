using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using InnoEngine.Mathematics;

namespace Inno.Plugin.Rendering2D.Sprites;

/// <summary>
/// Builds region layouts without changing the identities of matching regions.
/// </summary>
public static class SpriteSlicing
{
    private static readonly (int x, int y)[] OUTLINE_STEPS = [(1, 0), (0, -1), (-1, 0), (0, 1)];

    /// <summary>
    /// Traces closed contours around nontransparent pixels as bottom-left, region-local vertices.
    /// </summary>
    public static SpriteOutline[] GenerateOutlines(
        ReadOnlySpan<byte> png,
        RectInt region
    ) {
        SpriteRaster raster = SpritePng.DecodePng(png);
        if (region.x < 0 || region.y < 0 || region.width <= 0 || region.height <= 0
            || region.x > raster.width - region.width || region.y > raster.height - region.height)
        {
            throw new InvalidDataException("The Sprite region lies outside the source texture.");
        }

        var edges = new List<(int x, int y, int direction)>();
        for (int y = 0; y < region.height; y++)
        {
            for (int x = 0; x < region.width; x++)
            {
                if (!Opaque(x, y)) continue;
                if (!Opaque(x, y + 1)) edges.Add((x, y + 1, 0));
                if (!Opaque(x + 1, y)) edges.Add((x + 1, y + 1, 1));
                if (!Opaque(x, y - 1)) edges.Add((x + 1, y, 2));
                if (!Opaque(x - 1, y)) edges.Add((x, y, 3));
            }
        }

        var remaining = edges.ToHashSet();
        var outlines = new List<SpriteOutline>();
        foreach (var start in edges)
        {
            if (!remaining.Contains(start)) continue;
            var vertices = new List<Vector2>();
            var edge = start;
            do
            {
                remaining.Remove(edge);
                (int dx, int dy) = OUTLINE_STEPS[edge.direction];
                int x = edge.x + dx;
                int y = edge.y + dy;
                int direction = (edge.direction + 1) & 3;
                var next = (x, y, direction);
                while (next != start && !remaining.Contains(next))
                {
                    direction = (direction + 3) & 3;
                    next = (x, y, direction);
                }
                if (direction != edge.direction)
                {
                    vertices.Add(new Vector2(x, y));
                }
                edge = next;
            } while (edge != start);
            outlines.Add(new SpriteOutline { vertices = SimplifyOutline(vertices) });
        }
        return outlines.ToArray();

        bool Opaque(
            int x,
            int y
        ) => x >= 0 && x < region.width && y >= 0 && y < region.height
             && raster.GetAlpha(region.x + x, region.bottom - 1 - y) != 0;
    }

    private static Vector2[] SimplifyOutline(List<Vector2> vertices)
    {
        if (vertices.Count <= 4) return vertices.ToArray();

        Vector2 start = vertices[0];
        int split = 1;
        float farthest = 0;
        for (int i = 1; i < vertices.Count; i++)
        {
            Vector2 delta = vertices[i] - start;
            float distance = delta.x * delta.x + delta.y * delta.y;
            if (distance > farthest)
            {
                farthest = distance;
                split = i;
            }
        }

        bool[] keep = new bool[vertices.Count];
        keep[0] = keep[split] = true;
        var segments = new Stack<(int from, int to)>();
        segments.Push((0, split));
        segments.Push((split, vertices.Count));
        while (segments.TryPop(out var segment))
        {
            Vector2 a = vertices[segment.from];
            Vector2 delta = vertices[segment.to % vertices.Count] - a;
            float lengthSquared = delta.x * delta.x + delta.y * delta.y;
            float bestSquared = 1;
            int pivot = -1;
            for (int i = segment.from + 1; i < segment.to; i++)
            {
                Vector2 offset = vertices[i] - a;
                float t = lengthSquared == 0 ? 0 : Math.Clamp(
                    (delta.x * offset.x + delta.y * offset.y) / lengthSquared, 0, 1
                );
                Vector2 error = offset - delta * t;
                float distanceSquared = error.x * error.x + error.y * error.y;
                if (distanceSquared > bestSquared)
                {
                    bestSquared = distanceSquared;
                    pivot = i;
                }
            }
            if (pivot < 0) continue;
            keep[pivot] = true;
            segments.Push((segment.from, pivot));
            segments.Push((pivot, segment.to));
        }

        Vector2[] simplified = vertices.Where((_, index) => keep[index]).ToArray();
        return simplified.Length >= 3 ? simplified : vertices.ToArray();
    }

    /// <summary>
    /// Finds the pixel bounds of each four-connected nontransparent part of a PNG.
    /// </summary>
    public static RectInt[] Automatic(ReadOnlySpan<byte> png)
    {
        SpriteRaster raster = SpritePng.DecodePng(png);
        int width = raster.width;
        int height = raster.height;
        var seen = new bool[checked(width * height)];
        var pending = new Queue<int>();
        var rectangles = new List<RectInt>();
        for (int i = 0; i < seen.Length; i++)
        {
            if (!Enqueue(i % width, i / width))
            {
                continue;
            }
            int left = i % width;
            int right = left;
            int top = i / width;
            int bottom = top;
            while (pending.TryDequeue(out int pixel))
            {
                int x = pixel % width;
                int y = pixel / width;
                left = Math.Min(left, x);
                right = Math.Max(right, x);
                top = Math.Min(top, y);
                bottom = Math.Max(bottom, y);
                Enqueue(x - 1, y);
                Enqueue(x + 1, y);
                Enqueue(x, y - 1);
                Enqueue(x, y + 1);
            }
            rectangles.Add(new RectInt(left, top, right - left + 1, bottom - top + 1));
            ValidateCount(rectangles.Count, 1);
        }
        return rectangles.ToArray();

        bool Enqueue(
            int x,
            int y
        ) {
            if (x < 0 || x >= width || y < 0 || y >= height)
            {
                return false;
            }
            int index = y * width + x;
            if (seen[index] || raster.GetAlpha(x, y) == 0)
            {
                return false;
            }
            seen[index] = true;
            pending.Enqueue(index);
            return true;
        }
    }

    /// <summary>
    /// Creates a grid in top-left pixel coordinates, retaining partial edge cells.
    /// </summary>
    public static IEnumerable<RectInt> GridBySize(
        int width,
        int height,
        int cellWidth,
        int cellHeight
    ) {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(cellWidth);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(cellHeight);
        int columns = 1 + (width - 1) / cellWidth;
        int rows = 1 + (height - 1) / cellHeight;
        ValidateCount(columns, rows);
        for (int row = 0; row < rows; row++)
        {
            for (int column = 0; column < columns; column++)
            {
                int x = column * cellWidth;
                int y = row * cellHeight;
                yield return new RectInt(x, y, Math.Min(cellWidth, width - x), Math.Min(cellHeight, height - y));
            }
        }
    }

    /// <summary>
    /// Divides the whole source into the requested columns and rows.
    /// </summary>
    public static IEnumerable<RectInt> GridByCount(
        int width,
        int height,
        int columns,
        int rows
    ) {
        ValidateCount(columns, rows);
        if (columns > width || rows > height)
        {
            throw new InvalidDataException("The grid cannot contain cells smaller than one pixel.");
        }
        for (int row = 0; row < rows; row++)
        {
            for (int column = 0; column < columns; column++)
            {
                int x = (int)((long)column * width / columns);
                int y = (int)((long)row * height / rows);
                int right = (int)((long)(column + 1) * width / columns);
                int bottom = (int)((long)(row + 1) * height / rows);
                yield return new RectInt(x, y, right - x, bottom - y);
            }
        }
    }

    /// <summary>
    /// Reuses exact matching regions and creates local IDs only for newly detected regions.
    /// </summary>
    public static SpriteRegion[] Reconcile(
        IEnumerable<RectInt> rectangles,
        IReadOnlyList<SpriteRegion> previous,
        string sourceName,
        Vector2 pivot
    ) {
        Dictionary<RectInt, Queue<SpriteRegion>> matches = previous
            .GroupBy(region => region.rect)
            .ToDictionary(group => group.Key, group => new Queue<SpriteRegion>(group));
        var usedNames = previous.Select(region => region.name).ToHashSet(StringComparer.Ordinal);
        var result = new List<SpriteRegion>();
        int suffix = 1;
        foreach (RectInt rectangle in rectangles)
        {
            if (matches.TryGetValue(rectangle, out Queue<SpriteRegion>? candidates) && candidates.TryDequeue(out SpriteRegion? reused))
            {
                result.Add(reused);
                continue;
            }
            string name;
            do
            {
                name = $"{sourceName}_{suffix++}";
            } while (!usedNames.Add(name));
            result.Add(new SpriteRegion { id = Guid.NewGuid(), name = name, rect = rectangle, pivot = pivot });
        }
        return result.ToArray();
    }

    private static void ValidateCount(
        int columns,
        int rows
    ) {
        if (columns <= 0 || rows <= 0 || (long)columns * rows > 16384)
        {
            throw new InvalidDataException("The grid must contain between 1 and 16,384 cells.");
        }
    }
}
