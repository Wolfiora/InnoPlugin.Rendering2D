namespace Inno.Plugin.Rendering2D;

/// <summary>
/// Reorders logical axes before applying a Grid layout.
/// </summary>
public enum GridSwizzle
{
    /// <summary>
    /// Projects X, Y, Z.
    /// </summary>
    XYZ,
    /// <summary>
    /// Projects X, Z, Y.
    /// </summary>
    XZY,
    /// <summary>
    /// Projects Y, X, Z.
    /// </summary>
    YXZ,
    /// <summary>
    /// Projects Y, Z, X.
    /// </summary>
    YZX,
    /// <summary>
    /// Projects Z, X, Y.
    /// </summary>
    ZXY,
    /// <summary>
    /// Projects Z, Y, X.
    /// </summary>
    ZYX
}
