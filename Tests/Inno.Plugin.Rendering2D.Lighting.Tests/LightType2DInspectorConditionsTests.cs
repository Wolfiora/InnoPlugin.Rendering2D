using Inno.Plugin.Rendering2D.Lighting;
using Xunit;

namespace Inno.Plugin.Rendering2D.Lighting.Tests;

public sealed class LightType2DInspectorConditionsTests
{
    [Theory]
    [InlineData(LightType2D.Global, false)]
    [InlineData(LightType2D.Point, false)]
    [InlineData(LightType2D.Spot, true)]
    [InlineData(LightType2D.Freeform, false)]
    [InlineData(LightType2D.Sprite, true)]
    public void FalloffIsVisibleOnlyForSpotAndSprite(
        LightType2D lightType,
        bool expected
    ) {
        Assert.Equal(expected, LightType2DInspectorConditions.SupportsFalloff(lightType));
    }

    [Theory]
    [InlineData(LightType2D.Global, false)]
    [InlineData(LightType2D.Point, true)]
    [InlineData(LightType2D.Spot, true)]
    [InlineData(LightType2D.Freeform, false)]
    [InlineData(LightType2D.Sprite, false)]
    public void ShadowToggleIsVisibleOnlyForPointAndSpot(
        LightType2D lightType,
        bool expected
    ) {
        Assert.Equal(expected, LightType2DInspectorConditions.SupportsShadows(lightType));
    }
}
