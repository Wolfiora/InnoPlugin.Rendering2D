namespace Inno.Plugin.Rendering2D.Tilemap;

/// <summary>
/// Identifies one signed cell in a Grid, including cells outside its populated bounds.
/// </summary>
/// <param name="x">
/// The first grid coordinate.
/// </param>
/// <param name="y">
/// The second grid coordinate.
/// </param>
/// <param name="z">
/// The grid depth coordinate.
/// </param>
public readonly record struct GridCell(
    int x,
    int y,
    int z = 0
);
