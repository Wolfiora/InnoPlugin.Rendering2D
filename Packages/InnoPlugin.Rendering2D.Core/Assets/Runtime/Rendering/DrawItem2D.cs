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
    Action<RenderCommandEncoder> encode
);
