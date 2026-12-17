using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using InnoEngine.Mathematics;

namespace Inno.Plugin.Rendering2D;

internal static class SpriteContour2D
{
    // A region exposes one editable path. Select the dominant island without bridging transparent gaps.
    internal static Vector2[] Trace(
        AtlasRaster2D raster,
        int sourceX,
        int sourceY,
        int width,
        int height
    ) {
        List<(int x, int y, int direction)> edges = [];
        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++)
            {
                if (!Opaque(x, y))
                {
                    continue;
                }
                if (!Opaque(x, y + 1))
                {
                    edges.Add((x, y + 1, 0));
                }
                if (!Opaque(x + 1, y))
                {
                    edges.Add((x + 1, y + 1, 1));
                }
                if (!Opaque(x, y - 1))
                {
                    edges.Add((x + 1, y, 2));
                }
                if (!Opaque(x - 1, y))
                {
                    edges.Add((x, y, 3));
                }
            }
        }

        HashSet<(int x, int y, int direction)> remaining = edges.ToHashSet();
        List<Vector2[]> outlines = [];
        foreach (var start in edges)
        {
            if (!remaining.Contains(start))
            {
                continue;
            }
            List<Vector2> vertices = [];
            (int x, int y, int direction) edge = start;
            do
            {
                remaining.Remove(edge);
                (int dx, int dy) = edge.direction switch
                {
                    0 => (1, 0),
                    1 => (0, -1),
                    2 => (-1, 0),
                    _ => (0, 1)
                };
                int x = edge.x + dx;
                int y = edge.y + dy;
                int direction = (edge.direction + 1) & 3;
                (int x, int y, int direction) next = (x, y, direction);
                int attempts = 0;
                while (next != start && !remaining.Contains(next))
                {
                    if (++attempts == 4)
                    {
                        throw new InvalidDataException("Open alpha contour.");
                    }
                    direction = (direction + 3) & 3;
                    next = (x, y, direction);
                }
                if (direction != edge.direction)
                {
                    vertices.Add(new Vector2(x, y));
                }
                edge = next;
            }
            while (edge != start);
            outlines.Add(SimplifyOutline(vertices));
        }
        if (outlines.Count == 0)
        {
            return [Vector2.ZERO, new Vector2(1, 0), Vector2.ONE, new Vector2(0, 1)];
        }
        Vector2[] largest = outlines.MaxBy(Area)!;
        for (int index = 0; index < largest.Length; index++)
        {
            Vector2 point = largest[index];
            largest[index] = new Vector2(point.x / width, point.y / height);
        }
        return largest;

        bool Opaque(
            int x,
            int y
        ) => x >= 0 && x < width && y >= 0 && y < height
             && raster.GetAlpha(sourceX + x, sourceY + height - 1 - y) != 0;
    }

    private static Vector2[] SimplifyOutline(List<Vector2> vertices)
    {
        if (vertices.Count <= 4)
        {
            return vertices.ToArray();
        }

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

        var keep = new bool[vertices.Count];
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
                    (delta.x * offset.x + delta.y * offset.y) / lengthSquared,
                    0,
                    1
                );
                Vector2 error = offset - delta * t;
                float distanceSquared = error.x * error.x + error.y * error.y;
                if (distanceSquared > bestSquared)
                {
                    bestSquared = distanceSquared;
                    pivot = i;
                }
            }
            if (pivot < 0)
            {
                continue;
            }
            keep[pivot] = true;
            segments.Push((segment.from, pivot));
            segments.Push((pivot, segment.to));
        }

        Vector2[] simplified = vertices.Where((
            _,
            index
        ) => keep[index]).ToArray();
        return simplified.Length >= 3 ? simplified : vertices.ToArray();
    }

    private static double Area(Vector2[] vertices)
    {
        double total = 0;
        Vector2 previous = vertices[^1];
        foreach (Vector2 point in vertices)
        {
            total += (double)previous.x * point.y - (double)previous.y * point.x;
            previous = point;
        }
        return Math.Abs(total);
    }
}
