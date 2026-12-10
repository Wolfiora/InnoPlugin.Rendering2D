namespace Inno.Plugin.Rendering2D.Tilemap;

/// <summary>
/// Selects the projection of logical Grid cells.
/// </summary>
public enum GridLayout
{
    /// <summary>
    /// Projects cells onto an axis-aligned rectangle.
    /// </summary>
    Rectangle,

    /// <summary>
    /// Projects axial coordinates onto point-up hexagonal cells.
    /// </summary>
    Hexagon,

    /// <summary>
    /// Projects horizontal coordinates onto a diamond.
    /// </summary>
    Isometric,

    /// <summary>
    /// Projects a diamond and adds projected depth to vertical elevation.
    /// </summary>
    IsometricZAsY
}
