using System;
using Inno.Core.Mathematics;
using Inno.Plugin.Rendering2D.Sprites;
using Xunit;

namespace Inno.Plugin.Rendering2D.Sprites.Tests;

public sealed class SpriteAtlasAssetTests
{
    [Fact]
    public void RepackingUpdatesPageAndCoordinatesWithoutChangingSpriteReference()
    {
        Guid spriteID = Guid.NewGuid();
        var placement = new SpriteAtlasPlacement { spriteID = spriteID, rect = new RectInt(16, 0, 16, 16) };
        var atlas = new SpriteAtlasAsset
        {
            placements = [placement],
            pages = [new Vector2Int(64, 32), new Vector2Int(64, 32)]
        };

        Assert.True(atlas.TryResolve(spriteID, out var first, out var firstUV));
        Assert.Equal(new Vector4(0.25f, 0.5f, 0.5f, 0), firstUV);

        placement.page = 1;
        placement.rect = new RectInt(0, 8, 16, 16);
        Assert.True(atlas.TryResolve(spriteID, out var second, out var secondUV));
        Assert.Equal(new Vector4(0, 0.75f, 0.25f, 0.25f), secondUV);
        Assert.NotEqual(first, second);
        Assert.NotEqual(atlas.textureArtifacts[0], atlas.textureArtifacts[1]);
        Assert.False(atlas.TryResolve(Guid.NewGuid(), out _, out _));
        atlas.includeInBuild = false;
        Assert.False(atlas.TryResolve(spriteID, out _, out _));
    }
}
