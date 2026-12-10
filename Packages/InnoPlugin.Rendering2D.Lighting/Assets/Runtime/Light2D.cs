using System;
using System.Collections.Generic;
using Inno.Plugin.Rendering2D.Core;
using InnoEditor.Annotations;
using InnoEngine.Assets;
using InnoEngine.Mathematics;
using InnoEngine.Reflection;
using InnoEngine.Rendering;
using InnoEngine.Scene;
using InnoEngine.Serialization;

namespace Inno.Plugin.Rendering2D.Lighting;

/// <summary>
/// Selects one of four independently accumulated color channels.
/// </summary>
public enum LightBlendStyle2D
{
    /// <summary>First color channel.</summary>
    Style0,
    /// <summary>Second color channel.</summary>
    Style1,
    /// <summary>Third color channel.</summary>
    Style2,
    /// <summary>Fourth color channel.</summary>
    Style3
}

/// <summary>
/// Contributes linear illumination to selected 2D sorting layers.
/// </summary>
[StableTypeID("afc1dd5b-d65e-4b62-b47c-96968e951e43")]
public sealed class Light2D : GameBehavior, ISurfacePassSource2D
{
    /// <summary>Gets or sets the light shape.</summary>
    [SerializableProperty]
    public LightType2D lightType { get; set; } = LightType2D.Spot;

    private bool supportsFalloff => LightType2DInspectorConditions.SupportsFalloff(lightType);

    private bool supportsShadows => LightType2DInspectorConditions.SupportsShadows(lightType);

    /// <summary>Gets or sets the linear light color.</summary>
    [SerializableProperty]
    public Color color { get; set; } = Color.WHITE;

    /// <summary>Gets or sets the nonnegative light multiplier.</summary>
    [SerializableProperty]
    [Range(0, 100)]
    public float intensity { get; set; } = 1;

    /// <summary>Gets or sets the surface channel this light contributes to.</summary>
    [SerializableProperty]
    public LightBlendStyle2D blendStyle { get; set; }

    /// <summary>Gets or sets the sorting layers affected by the light. Empty targets all layers.</summary>
    [SerializableProperty]
    public Guid[] targetSortingLayers { get; set; } = [];

    /// <summary>Gets or sets the distance at which a point, spot, or sprite light ends.</summary>
    [SerializableProperty]
    [HideIf(nameof(lightType), LightType2D.Global)]
    [HideIf(nameof(lightType), LightType2D.Freeform)]
    public float radius { get; set; } = 5;

    /// <summary>Gets or sets how strongly light intensity fades toward its radius.</summary>
    [SerializableProperty]
    [ShowIf(nameof(supportsFalloff), true)]
    public float falloff { get; set; } = 2;

    /// <summary>Gets or sets the full spot angle in degrees. 360 produces a radial light.</summary>
    [SerializableProperty]
    [ShowIf(nameof(lightType), LightType2D.Spot)]
    [Range(1, 360)]
    public float angle { get; set; } = 360;

    /// <summary>
    /// Gets or sets whether point and spot lights are occluded by shadow casters.
    /// </summary>
    [SerializableProperty]
    [ShowIf(nameof(supportsShadows), true)]
    public bool castShadows { get; set; }

    /// <summary>Gets or sets the texture modulating light color and opacity.</summary>
    [SerializableProperty]
    public TextureAsset? cookie { get; set; }

    /// <summary>Gets or sets the local vertices of a closed freeform light shape.</summary>
    [SerializableProperty]
    [ShowIf(nameof(lightType), LightType2D.Freeform)]
    public Vector2[] shape { get; set; } = [new(-1, -1), new(1, -1), new(1, 1), new(-1, 1)];

    /// <summary>Gets or sets the texture used for a Sprite light's color and alpha.</summary>
    [SerializableProperty]
    [ShowIf(nameof(lightType), LightType2D.Sprite)]
    public TextureAsset? spriteTexture { get; set; }

    /// <inheritdoc/>
    public void CollectSurfacePasses(
        View2D view,
        ICollection<SurfacePass2D> passes
    ) {
        if (!float.IsFinite(intensity) || intensity <= 0)
        {
            return;
        }
        if (!Enum.IsDefined(lightType))
        {
            return;
        }
        var transform = gameObject.transform;
        Vector3 center = transform.worldPosition;
        Vector3 direction = transform.TransformPoint(Vector3.UP) - center;
        float length = MathF.Sqrt(direction.x * direction.x + direction.y * direction.y);
        Vector2 axis = length > 0 ? new Vector2(direction.x / length, direction.y / length) : new Vector2(0, 1);
        Vector3[] polygon = lightType == LightType2D.Freeform
            ? Array.ConvertAll(shape, point => transform.TransformPoint(new Vector3(point.x, point.y, 0)))
            : [];
        if (lightType == LightType2D.Freeform && polygon.Length < 3
            || lightType == LightType2D.Sprite && spriteTexture is not { isMissing: false })
        {
            return;
        }
        float lightRadius = Finite(radius, 5, 0.0001f, float.MaxValue);
        float lightAngle = Finite(angle, 360, 1, 360);
        float shadowAngle = lightType == LightType2D.Spot ? lightAngle : 360;
        Vector3[] visiblePolygon = [];
        if (castShadows && (lightType is LightType2D.Point or LightType2D.Spot))
        {
            LightPoint2D[] visibility = LightVisibility2D.Create(
                new LightPoint2D(center.x, center.y),
                new LightPoint2D(axis.x, axis.y),
                lightRadius,
                shadowAngle,
                CollectShadowShapes(gameObject.scene)
            );
            visiblePolygon = Array.ConvertAll(
                visibility,
                point => new Vector3(point.x, point.y, center.z)
            );
        }
        LightDraw2D draw = new(
            lightType,
            center,
            axis,
            color,
            intensity,
            lightRadius,
            lightAngle,
            Finite(falloff, 2, 0.01f, float.MaxValue),
            polygon,
            visiblePolygon,
            (lightType == LightType2D.Sprite ? spriteTexture : cookie)?.GetTextureArtifactReference()
        );
        int channel = Enum.IsDefined(blendStyle) ? (int)blendStyle : 0;
        passes.Add(new SurfacePass2D(
            SurfacePass2D.ColorChannel(channel),
            (Guid[])(targetSortingLayers ?? []).Clone(),
            draw.Prepare
        ));
    }

    private static LightPoint2D[][] CollectShadowShapes(GameScene scene)
    {
        var shapes = new List<LightPoint2D[]>();
        foreach (GameObject owner in scene.GetObjects())
        {
            if (!owner.activeInHierarchy)
            {
                continue;
            }
            foreach (GameComponent component in owner.GetComponents())
            {
                if (component is not ShadowCaster2D caster
                    || !caster.isActiveAndEnabled
                    || !caster.castsShadows
                ) {
                    continue;
                }
                Vector2[] local = caster.shape ?? [];
                if (local.Length < 3)
                {
                    continue;
                }
                var world = new LightPoint2D[local.Length];
                bool valid = true;
                for (int i = 0; i < local.Length; i++)
                {
                    Vector2 point = local[i];
                    Vector3 transformed = owner.transform.TransformPoint(new Vector3(point.x, point.y, 0));
                    if (!float.IsFinite(transformed.x) || !float.IsFinite(transformed.y))
                    {
                        valid = false;
                        break;
                    }
                    world[i] = new LightPoint2D(transformed.x, transformed.y);
                }
                if (valid)
                {
                    shapes.Add(world);
                }
            }
        }
        return shapes.ToArray();
    }

    private static float Finite(
        float value,
        float fallback,
        float minimum,
        float maximum
    ) => float.IsFinite(value) ? Math.Clamp(value, minimum, maximum) : fallback;
}
