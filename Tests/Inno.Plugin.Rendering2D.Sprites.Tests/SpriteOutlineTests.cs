using System;
using System.IO;
using Inno.Core.Mathematics;
using Inno.Plugin.Rendering2D.Sprites;
using Xunit;

namespace Inno.Plugin.Rendering2D.Sprites.Tests;

public sealed class SpriteOutlineTests
{
    private static readonly byte[] SOURCE = Convert.FromBase64String(
        "iVBORw0KGgoAAAANSUhEUgAAAAYAAAAGCAYAAADgzO9IAAAAIElEQVR4nGP4//8/AzYMYyADDAkGXBJYdSDj/7gkwBgAl9x0jLhArJ4AAAAASUVORK5CYII="
    );

    [Fact]
    public void GenerateRetainsHolesAndSeparatesDiagonallyAdjacentParts()
    {
        SpriteOutline[] outlines = SpriteSlicing.GenerateOutlines(SOURCE, new RectInt(1, 1, 4, 4));

        Assert.Equal(3, outlines.Length);
        Assert.All(outlines, outline => Assert.Equal(4, outline.vertices.Length));
        Assert.Contains(outlines, outline => (
            Array.Exists(outline.vertices, point => point.x == 0 && point.y == 4)
            && Array.Exists(outline.vertices, point => point.x == 3 && point.y == 1)
        ));
        Assert.Contains(outlines, outline => (
            Array.Exists(outline.vertices, point => point.x == 1 && point.y == 2)
            && Array.Exists(outline.vertices, point => point.x == 2 && point.y == 3)
        ));
        Assert.Contains(outlines, outline => (
            Array.Exists(outline.vertices, point => point.x == 3 && point.y == 0)
            && Array.Exists(outline.vertices, point => point.x == 4 && point.y == 1)
        ));
    }

    [Fact]
    public void GenerateRespectsCropAndRejectsOutOfBoundsRegions()
    {
        Assert.Empty(SpriteSlicing.GenerateOutlines(SOURCE, new RectInt(0, 0, 6, 1)));
        Assert.Throws<InvalidDataException>(() => SpriteSlicing.GenerateOutlines(SOURCE, new RectInt(5, 5, 2, 2)));
    }
}
