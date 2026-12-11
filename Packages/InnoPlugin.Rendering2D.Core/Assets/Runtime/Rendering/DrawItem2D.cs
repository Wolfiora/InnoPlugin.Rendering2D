using System;
using System.Collections.Generic;
using InnoEngine.Mathematics;
using InnoEngine.Rendering;

namespace Inno.Plugin.Rendering2D.Core;

/// <summary>
/// Provides projected draw parameters for one 2D output.
/// </summary>
public readonly record struct View2D(
    Vector3 position,
    Matrix view,
    Matrix projection
);

/// <summary>
/// Emits draw items from a scene component without depending on sibling packages.
/// </summary>
public interface IDrawSource2D
{
    /// <summary>
    /// Appends frame-local draws for the requested view.
    /// </summary>
    void CollectDraws(
        View2D view,
        ICollection<DrawItem2D> draws
    );
}

/// <summary>
/// Describes a draw and its sort point independently of its shader and geometry.
/// </summary>
public readonly record struct DrawItem2D(
    Guid id,
    Guid layer,
    int orderInLayer,
    Vector3 sortPoint,
    Action<RenderCommandEncoder>? encode
) {
    /// <summary>
    /// Gets or initializes the optional frame preparation step for resource-backed draws.
    /// </summary>
    public Func<RenderPipelineContext, IReadOnlyDictionary<RenderBindingID, RenderTextureHandle>, Action<RenderCommandEncoder>?>? prepare { get; init; }

    /// <summary>
    /// Gets or initializes the surface inputs this draw samples when available.
    /// </summary>
    public IReadOnlyList<RenderBindingID>? surfaceInputs { get; init; }

    /// <summary>
    /// Gets or initializes whether this item needs a fresh stencil attachment.
    /// </summary>
    public bool requiresStencil { get; init; }

    internal IViewPointerTarget? pointerTarget { get; init; }
}
