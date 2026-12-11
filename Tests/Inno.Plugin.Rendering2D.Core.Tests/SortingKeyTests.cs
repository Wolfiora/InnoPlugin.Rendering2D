using System;
using Inno.Plugin.Rendering2D.Core;
using Xunit;

namespace Inno.Plugin.Rendering2D.Core.Tests;

public sealed class SortingKeyTests
{
    [Fact]
    public void GroupPathKeepsMembersTogetherAcrossTheirOwnLayers()
    {
        var group = new SortingKey(0, 1, 0f, Guid.NewGuid());
        var nestedGroup = new SortingKey(0, 0, 0f, Guid.NewGuid());
        var memberFront = new SortingKey(10, 0, 0f, Guid.NewGuid());
        var memberBack = new SortingKey(-10, 0, 0f, Guid.NewGuid());
        var outsider = new SortingKey(0, 2, 0f, Guid.NewGuid());

        Assert.True(SortingResolver.ComparePaths([group, nestedGroup, memberFront], [outsider]) < 0);
        Assert.True(SortingResolver.ComparePaths([group, memberBack], [outsider]) < 0);
        Assert.True(SortingResolver.ComparePaths([group, memberBack], [group, nestedGroup, memberFront]) < 0);
    }

    [Fact]
    public void DrawOrderUsesLayerThenOrderThenDescendingDistanceThenIdentity()
    {
        var first = new SortingKey(
            0,
            5,
            1f,
            Guid.Empty
        );
        SortingKey byLayer = first with { layerRank = 1, orderInLayer = -5 };
        SortingKey byOrder = first with { orderInLayer = 6, distance = 3f };
        SortingKey behind = first with { distance = 2f };
        SortingKey byIdentity = first with { stableID = Guid.Parse("00000000-0000-0000-0000-000000000001") };
        SortingKey[] items = [byLayer, byIdentity, byOrder, first, behind];

        Array.Sort(items);

        Assert.Equal(
            new[] { behind, first, byIdentity, byOrder, byLayer },
            items
        );
    }
}
