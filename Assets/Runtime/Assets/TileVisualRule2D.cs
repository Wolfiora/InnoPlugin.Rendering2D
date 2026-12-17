using System;
using System.Collections.Generic;
using System.Linq;
using InnoEngine.Assets;
using InnoEngine.Mathematics;
using InnoEngine.Reflection;
using InnoEngine.Serialization;

namespace Inno.Plugin.Rendering2D;

/// <summary>
/// Defines a rule-tile visual selected from neighboring cell occupancy.
/// </summary>
public struct TileVisualRule2D
{
    /// <summary>
    /// Gets or sets descending selection priority.
    /// </summary>
    public int priority { get; set; }

    /// <summary>
    /// Gets or sets the additional orientations to consider.
    /// </summary>
    public TileRuleTransform transform { get; set; }

    /// <summary>
    /// Gets or sets how to select an image from the matching rule.
    /// </summary>
    public TileRuleOutput output { get; set; }

    /// <summary>
    /// Gets or sets additional images after the first rule sprite.
    /// </summary>
    public SpriteReference2D[] variants { get; set; }

    /// <summary>
    /// Gets or sets the number of animated images per second.
    /// </summary>
    public float framesPerSecond { get; set; }

    /// <summary>
    /// Gets or sets the visual used when every condition matches.
    /// </summary>
    public SpriteReference2D sprite { get; set; }

    /// <summary>
    /// Gets or sets all relative neighbor conditions.
    /// </summary>
    public TileNeighborCondition2D[] conditions { get; set; }
}
