namespace Inno.Plugin.Rendering2D;

/// <summary>
/// Describes additional orientations allowed when testing neighbors.
/// </summary>
public enum TileRuleTransform
{
    /// <summary>
    /// Uses the authored orientation only.
    /// </summary>
    Fixed,
    /// <summary>
    /// Tests all four quarter turns starting at the authored orientation.
    /// </summary>
    Rotated,
    /// <summary>
    /// Tests the authored orientation and its horizontal mirror.
    /// </summary>
    MirrorX,
    /// <summary>
    /// Tests the authored orientation and its vertical mirror.
    /// </summary>
    MirrorY
}

/// <summary>
/// Describes how a matching rule chooses its Sprite.
/// </summary>
public enum TileRuleOutput
{
    /// <summary>
    /// Uses the first Sprite in the list.
    /// </summary>
    Fixed,
    /// <summary>
    /// Uses a deterministic, cell-specific Sprite.
    /// </summary>
    Random,
    /// <summary>
    /// Loops the Sprite list at the Tilemap's animation frame rate.
    /// </summary>
    Animation
}
