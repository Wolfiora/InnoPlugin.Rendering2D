using System;
using System.Collections.Generic;
using System.Linq;
using InnoEngine.Assets;
using InnoEngine.Mathematics;
using InnoEngine.Reflection;
using InnoEngine.Serialization;

namespace Inno.Plugin.Rendering2D;

/// <summary>
/// Defines one frame in an animated tile visual.
/// </summary>
public struct TileAnimationFrame2D
{
    /// <summary>
    /// Gets or sets the frame sprite.
    /// </summary>
    public SpriteReference2D sprite { get; set; }

    /// <summary>
    /// Gets or sets positive frame duration in seconds.
    /// </summary>
    public float duration { get; set; }
}
