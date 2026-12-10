using System;
using Inno.Plugin.Rendering2D.Lighting;
using Xunit;

namespace Inno.Plugin.Rendering2D.Lighting.Tests;

public sealed class LightVisibility2DTests
{
    [Fact]
    public void PointLightStopsAtNearestCasterAndLeavesOtherRaysUnblocked()
    {
        LightPoint2D[][] casters =
        [
            [new(1, -0.5f), new(2, -0.5f), new(2, 0.5f), new(1, 0.5f)],
            [new(3, -0.5f), new(4, -0.5f), new(4, 0.5f), new(3, 0.5f)]
        ];
        LightPoint2D[] points = LightVisibility2D.Create(new(0, 0), new(1, 0), 5, 360, casters);
        LightPoint2D axial = default;
        bool foundAxial = false;
        bool foundClear = false;

        foreach (LightPoint2D point in points)
        {
            if (MathF.Abs(point.y) < 0.0001f && point.x > 0)
            {
                axial = point;
                foundAxial = true;
            }
            if (MathF.Abs(point.x) < 0.0001f && point.y > 4.9f)
            {
                foundClear = true;
            }
        }

        Assert.True(foundAxial);
        Assert.InRange(axial.x, 0.999f, 1.001f);
        Assert.True(foundClear);
    }

    [Fact]
    public void CasterOutsideLightRangeDoesNotChangeTheUnoccludedShape()
    {
        LightPoint2D[][] casters =
        [
            [new(6, -0.5f), new(7, -0.5f), new(7, 0.5f), new(6, 0.5f)]
        ];

        Assert.Empty(LightVisibility2D.Create(new(0, 0), new(1, 0), 5, 360, casters));
    }

    [Fact]
    public void SpotVisibilityRemainsInsideItsCone()
    {
        LightPoint2D[][] casters =
        [
            [new(1, -0.5f), new(2, -0.5f), new(2, 0.5f), new(1, 0.5f)]
        ];
        LightPoint2D[] points = LightVisibility2D.Create(new(0, 0), new(1, 0), 5, 90, casters);

        Assert.NotEmpty(points);
        foreach (LightPoint2D point in points)
        {
            float angle = MathF.Atan2(point.y, point.x);
            Assert.InRange(angle, -MathF.PI / 4 - 0.001f, MathF.PI / 4 + 0.001f);
        }
    }
}
