namespace Inno.Plugin.Rendering2D.Sprites;

/// <summary>
/// Controls the mapping between a source Sprite and the rendered rectangle.
/// </summary>
public enum SpriteDrawMode
{
    /// <summary>
    /// Retains the Sprite's source size.
    /// </summary>
    Simple,

    /// <summary>
    /// Preserves the borders and stretches the center.
    /// </summary>
    Sliced,

    /// <summary>
    /// Preserves the borders and repeats the center.
    /// </summary>
    Tiled
}
