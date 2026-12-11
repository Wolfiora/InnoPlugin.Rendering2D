using System;
using System.Collections.Generic;
using InnoEngine.Rendering;

namespace Inno.Plugin.Rendering2D.Core;

/// <summary>
/// Captures a component's frame-local surface passes while scene content is readable.
/// </summary>
public interface ISurfacePassSource2D
{
    /// <summary>
    /// Appends passes for the current view. Deferred callbacks must not retain scene objects.
    /// </summary>
    void CollectSurfacePasses(
        View2D view,
        ICollection<SurfacePass2D> passes
    );
}

/// <summary>
/// Describes one contribution to a sorting layer's sampled surface input.
/// </summary>
public readonly record struct SurfacePass2D(
    RenderBindingID binding,
    IReadOnlyList<Guid> layers,
    Func<RenderPipelineContext, Action<RenderCommandEncoder>?> prepare
) {
    /// <summary>
    /// Creates a stable color-input binding for a numbered 2D surface channel.
    /// </summary>
    /// <param name="channel">
    /// Zero-based surface channel from zero through three.
    /// </param>
    /// <returns>
    /// Shader input identity for the requested surface channel.
    /// </returns>
    public static RenderBindingID ColorChannel(int channel)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(channel);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(channel, 3);
        return new RenderBindingID($"s_lightColor{channel}");
    }

    /// <summary>
    /// Checks whether this pass targets the supplied layer. An empty list targets every layer.
    /// </summary>
    public bool Targets(Guid layer)
    {
        if (layers is null || layers.Count == 0)
        {
            return true;
        }
        for (int i = 0; i < layers.Count; i++)
        {
            if (layers[i] == layer)
            {
                return true;
            }
        }
        return false;
    }
}
