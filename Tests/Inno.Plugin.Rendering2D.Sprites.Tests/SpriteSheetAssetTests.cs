using System;
using Inno.Plugin.Rendering2D.Sprites;
using Xunit;

namespace Inno.Plugin.Rendering2D.Sprites.Tests;

public sealed class SpriteSheetAssetTests
{
    [Fact]
    public void RegionLookupSurvivesRenameAndReorder()
    {
        var region = new SpriteRegion { id = Guid.NewGuid(), name = "Left" };
        var neighbor = new SpriteRegion { id = Guid.NewGuid(), name = "Right" };
        var sheet = new SpriteSheetAsset { regions = [region, neighbor] };

        region.name = "Renamed";
        sheet.regions = [neighbor, region];

        Assert.True(sheet.TryGetRegion(region.id, out SpriteRegion? resolved));
        Assert.Same(region, resolved);
        Assert.False(sheet.TryGetRegion(Guid.Empty, out _));
        Assert.False(sheet.TryGetRegion(Guid.NewGuid(), out _));
    }

    [Fact]
    public void SpriteReferenceDoesNotFallBackToAnotherRegionAfterRemoval()
    {
        var region = new SpriteRegion { id = Guid.NewGuid(), name = "Sprite" };
        var sheet = new SpriteSheetAsset { regions = [region] };
        var sprite = new SpriteReference { sheet = sheet, regionID = region.id };

        Assert.True(sprite.TryResolve(out SpriteRegion? resolved));
        Assert.Same(region, resolved);

        sheet.regions = [new SpriteRegion { id = Guid.NewGuid(), name = region.name }];

        Assert.False(sprite.TryResolve(out resolved));
        Assert.Null(resolved);
        Assert.False(default(SpriteReference).TryResolve(out _));
    }
}
