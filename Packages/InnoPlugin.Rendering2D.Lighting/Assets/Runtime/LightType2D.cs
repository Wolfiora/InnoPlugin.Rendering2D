namespace Inno.Plugin.Rendering2D.Lighting;

/// <summary>
/// Selects the geometric source of a 2D light.
/// </summary>
public enum LightType2D
{
    /// <summary>Uniform illumination across the viewport.</summary>
    Global,
    /// <summary>Omnidirectional radial illumination.</summary>
    Point,
    /// <summary>Radial illumination with optional angular falloff.</summary>
    Spot,
    /// <summary>Illumination within a locally authored polygon.</summary>
    Freeform,
    /// <summary>Illumination shaped by a sampled texture.</summary>
    Sprite
}

internal static class LightType2DInspectorConditions
{
    internal static bool SupportsFalloff(LightType2D lightType)
        => lightType is LightType2D.Spot or LightType2D.Sprite;

    internal static bool SupportsShadows(LightType2D lightType)
        => lightType is LightType2D.Point or LightType2D.Spot;
}
