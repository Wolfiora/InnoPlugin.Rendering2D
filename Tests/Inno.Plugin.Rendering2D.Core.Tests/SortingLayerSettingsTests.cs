using System;
using Inno.Plugin.Rendering2D.Core;
using Xunit;

namespace Inno.Plugin.Rendering2D.Core.Tests;

public sealed class SortingLayerSettingsTests
{
    [Fact]
    public void LayerReferenceSurvivesReorderAndRename()
    {
        var settings = new SortingLayerSettings();
        var foreground = new SortingLayer { id = Guid.NewGuid(), name = "Foreground" };
        SortingLayer defaultLayer = Assert.Single(settings.layers);
        settings.layers = [defaultLayer, foreground];

        Assert.True(settings.TryGetRank(foreground.id, out int initialRank));
        Assert.Equal(1, initialRank);

        foreground.name = "Actors";
        settings.layers = [foreground, defaultLayer];

        Assert.True(settings.TryGetRank(foreground.id, out int newRank));
        Assert.Equal(0, newRank);
        Assert.False(settings.TryGetRank(Guid.NewGuid(), out _));
    }

    [Fact]
    public void CannotRemoveDefaultOrDuplicateALayerIdentity()
    {
        var settings = new SortingLayerSettings();
        SortingLayer defaultLayer = Assert.Single(settings.layers);
        Assert.Throws<ArgumentException>(() => settings.layers = []);
        Assert.Throws<ArgumentException>(() => settings.layers = [defaultLayer, defaultLayer]);
        Assert.Throws<ArgumentException>(() => settings.layers = [new SortingLayer { id = Guid.Empty, name = "Retired" }]);
        Assert.Equal(defaultLayer, Assert.Single(settings.layers));
    }
}
