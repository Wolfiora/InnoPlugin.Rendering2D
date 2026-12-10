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
