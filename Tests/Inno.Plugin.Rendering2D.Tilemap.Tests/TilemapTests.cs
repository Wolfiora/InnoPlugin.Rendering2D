using System;
using System.Linq;
using Inno.Core.Mathematics;
using Inno.Plugin.Rendering2D.Sprites;
using Xunit;

namespace Inno.Plugin.Rendering2D.Tilemap.Tests;

public sealed class TilemapTests
{
    [Theory]
    [InlineData(GridLayout.Rectangle)]
    [InlineData(GridLayout.Hexagon)]
    [InlineData(GridLayout.Isometric)]
    [InlineData(GridLayout.IsometricZAsY)]
    public void GridPicksNegativeCoordinatesAtTheirProjectedOrigin(GridLayout layout)
    {
        var grid = new Grid2D { layout = layout, cellSize = new(2, 4, 1) };
        GridCell address = new(-9, -3, 2);
        Assert.Equal(address, grid.LocalToCell(grid.CellToLocal(address), address.z));
    }

    [Fact]
    public void PaintCommitsOneSparseResultAndCancelLeavesTheMapUntouched()
    {
        var map = new Tilemap2D();
        var tile = new TileAsset();
        GridCell existing = new(int.MaxValue, int.MinValue, 1);
        map.cells = [new() { x = existing.x, y = existing.y, z = existing.z, tile = tile }];

        var cancelled = new TileBrushStroke(map);
        cancelled.Line(new(-5, -7), new(-2, -7), new TilemapCell { tile = tile });
        cancelled.Cancel();
        Assert.Single(map.cells);
        Assert.Throws<ObjectDisposedException>(() => cancelled.Finish());

        var brush = new TileBrushStroke(map);
        brush.Line(new(-5, -7), new(-2, -7), new TilemapCell { tile = tile, flipX = true });
        brush.Line(new(-2, -7), new(0, -7), new TilemapCell { tile = tile, flipX = true });
        Assert.Single(map.cells);
        TilemapCell[] cells = Assert.IsType<TilemapCell[]>(brush.Finish());
        Assert.Equal(7, cells.Length);
        map.cells = cells;
        Assert.Equal(Enumerable.Range(-5, 6), map.cells.Where(static cell => cell.z == 0).Select(static cell => cell.x));
        Assert.True(map.TryGetCell(new(-3, -7), out TilemapCell painted));
        Assert.True(painted.flipX);
        Assert.Same(tile, map.GetTile(existing));
    }

    [Fact]
    public void MovingOverlappingCellsCopiesTheOriginalValuesBeforeApplying()
    {
        var map = new Tilemap2D();
        var tile = new TileAsset();
        map.cells = [
            new() { x = -2, tile = tile, color = Color.WHITE, quarterTurns = 1 },
            new() { x = -1, tile = tile, color = Color.WHITE, quarterTurns = 2 }
        ];

        var brush = new TileBrushStroke(map);
        brush.Move(new(-2, 0), new(-1, 0), new(-1, 0));
        map.cells = Assert.IsType<TilemapCell[]>(brush.Finish());
        Assert.False(map.TryGetCell(new(-2, 0), out _));
        Assert.Collection(map.cells,
            first => Assert.Equal((-1, 1), (first.x, first.quarterTurns)),
            second => Assert.Equal((0, 2), (second.x, second.quarterTurns)));
    }

    [Fact]
    public void RuleFindsRotatedNeighborBeforeFallbackAndRandomIgnoresAnimationClock()
    {
        var a = new SpriteAsset();
        var b = new SpriteAsset();
        var fallback = new SpriteAsset();
        var preferred = new TileRule
        {
            transform = TileRuleTransform.Rotated,
            output = TileRuleOutput.Random,
            sprites = [a, b]
        };
        preferred.neighbors[1] = TileNeighbor.Same;
        var tile = new RuleTileAsset
        {
            rules = [preferred, new TileRule { sprites = [fallback] }]
        };
        GridCell origin = new(-9, -3);
        TileAsset? Read(GridCell cell) => cell == new GridCell(-8, -3) ? tile : null;

        TileVisual output = TileRuleResolver.Resolve(tile, origin, Read, 0);
        Assert.Equal(1, output.quarterTurns);
        Assert.Contains(output.sprite, new[] { a, b });
        Assert.Equal(output, TileRuleResolver.Resolve(tile, origin, Read, ulong.MaxValue));
        Assert.Same(fallback, TileRuleResolver.Resolve(tile, origin, _ => null, 0).sprite);
    }
}
