using Inno.Core.Mathematics;
using Inno.Plugin.Rendering2D.Core;
using Xunit;

namespace Inno.Plugin.Rendering2D.Core.Tests;

public sealed class OutputRouting2DTests
{
    [Theory]
    [InlineData(-1f, false)]
    [InlineData(0f, true)]
    [InlineData(1f, true)]
    [InlineData(10001f, false)]
    public void OrthographicDepthIncludesCameraPlaneButNotPointsBehindCamera(
        float depth,
        bool visible
    ) {
        View2D view = OutputRouting2D.CreateView(default, Quaternion.identity, 5f, 1f);
        Vector4 clip = Vector4.Transform(new Vector4(0f, 0f, depth, 1f), view.projection * view.view);

        Assert.Equal(visible, clip.z >= 0f && clip.z <= clip.w);
    }
}
