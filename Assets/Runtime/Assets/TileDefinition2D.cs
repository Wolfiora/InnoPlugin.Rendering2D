using System;
using System.Collections.Generic;
using System.Linq;
using InnoEngine.Assets;
using InnoEngine.Mathematics;
using InnoEngine.Reflection;
using InnoEngine.Serialization;

namespace Inno.Plugin.Rendering2D;

/// <summary>
/// Maps one stable tile identity to visuals and open gameplay metadata.
/// </summary>
public struct TileDefinition2D
{
    /// <summary>
    /// Gets or sets the author-facing tile name independently of its stable cell identity.
    /// </summary>
    public string name { get; set; }

    /// <summary>
    /// Gets or sets the non-negative tile identity.
    /// </summary>
    public int id { get; set; }

    /// <summary>
    /// Gets or sets the default stable sprite reference.
    /// </summary>
    public SpriteReference2D sprite { get; set; }

    /// <summary>
    /// Gets or sets ordered animated visual frames.
    /// </summary>
    public TileAnimationFrame2D[] animation { get; set; }

    /// <summary>
    /// Gets or sets deterministic rule-tile visuals.
    /// </summary>
    public TileVisualRule2D[] rules { get; set; }

    /// <summary>
    /// Gets or sets a linear per-tile tint.
    /// </summary>
    public Color color { get; set; }

    /// <summary>
    /// Gets or sets open gameplay metadata without engine interpretation.
    /// </summary>
    public string metadata { get; set; }
}
