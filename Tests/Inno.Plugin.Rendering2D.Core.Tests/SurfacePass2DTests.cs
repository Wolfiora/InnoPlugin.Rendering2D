using System;
using Inno.Plugin.Rendering2D.Core;
using Inno.Rendering;
using Xunit;

namespace Inno.Plugin.Rendering2D.Core.Tests;

public sealed class SurfacePass2DTests
{
    [Fact]
    public void EmptyTargetListAppliesToEverySortingLayer()
    {
        SurfacePass2D pass = Create([]);

        Assert.True(pass.Targets(Guid.NewGuid()));
        Assert.True(pass.Targets(Guid.Empty));
    }

    [Fact]
    public void TargetListMatchesOnlyConfiguredSortingLayers()
    {
        Guid selected = Guid.NewGuid();
        Guid other = Guid.NewGuid();
        SurfacePass2D pass = Create([selected]);

        Assert.True(pass.Targets(selected));
        Assert.False(pass.Targets(other));
    }

    [Fact]
    public void SurfaceChannelRejectsUnsupportedIndexes()
    {
        Assert.Equal("s_lightColor0", SurfacePass2D.ColorChannel(0).value);
        Assert.Equal("s_lightColor3", SurfacePass2D.ColorChannel(3).value);
        Assert.Throws<ArgumentOutOfRangeException>(() => SurfacePass2D.ColorChannel(-1));
        Assert.Throws<ArgumentOutOfRangeException>(() => SurfacePass2D.ColorChannel(4));
    }

    private static SurfacePass2D Create(Guid[] layers) => new(
        new RenderBindingID("test.surface"),
        layers,
        static _ => null
    );
}
