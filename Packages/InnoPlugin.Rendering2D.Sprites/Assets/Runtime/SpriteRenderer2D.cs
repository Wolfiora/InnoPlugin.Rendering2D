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
using InnoEngine.Settings;

namespace Inno.Plugin.Rendering2D.Sprites;

/// <summary>
/// Submits a textured Sprite to the active 2D output.
/// </summary>
[StableTypeID("dae08172-e35d-4728-8d13-3f73902d1e19")]
public sealed class SpriteRenderer2D : GameBehavior, IDrawSource2D
{
    /// <summary>
    /// Gets or sets the imported Sprite child.
    /// </summary>
    [SerializableProperty]
    public SpriteAsset? sprite { get; set; }

    /// <summary>
    /// Gets or sets the tint applied to the sampled texture.
    /// </summary>
    [SerializableProperty]
    public Color color { get; set; } = Color.WHITE;

    /// <summary>
    /// Gets or sets whether the geometry is mirrored horizontally about its pivot.
    /// </summary>
    [SerializableProperty]
    [InspectorName("Flip X")]
    public bool flipX { get; set; }

    /// <summary>
    /// Gets or sets whether the geometry is mirrored vertically about its pivot.
    /// </summary>
    [SerializableProperty]
    [InspectorName("Flip Y")]
    public bool flipY { get; set; }

    /// <summary>
    /// Gets or sets how the Sprite is resized.
    /// </summary>
    [SerializableProperty]
    public SpriteDrawMode drawMode { get; set; }

    /// <summary>
    /// Gets or sets the local size in Sliced and Tiled modes.
    /// </summary>
    [SerializableProperty]
    [HideIf(nameof(drawMode), SpriteDrawMode.Simple)]
    public Vector2 size { get; set; } = new(1, 1);

    /// <summary>
    /// Gets or sets an optional Sprite-compatible material override.
    /// </summary>
    [SerializableProperty]
    public MaterialAsset? material { get; set; }

    /// <summary>Gets or sets an optional packed texture source for the same Sprite identity.</summary>
    [SerializableProperty]
    public SpriteAtlasAsset? atlas { get; set; }

    /// <summary>
    /// Gets or sets the stable sorting layer identity.
    /// </summary>
    [SerializableProperty]
    public Guid sortingLayer { get; set; }

    /// <summary>
    /// Gets or sets the relative order within the sorting layer.
    /// </summary>
    [SerializableProperty]
    public int orderInLayer { get; set; }

    /// <summary>
    /// Gets or sets whether sorting uses the rectangle center instead of its pivot.
    /// </summary>
    [SerializableProperty]
    [InspectorName("Sort at Center")]
    public bool sortAtCenter { get; set; } = true;

    /// <summary>
    /// Gets or sets how visible pixels are clipped by applicable Sprite Masks.
    /// </summary>
    [SerializableProperty]
    public SpriteMaskInteraction maskInteraction { get; set; }

    /// <inheritdoc/>
    public void CollectDraws(
        View2D view,
        ICollection<DrawItem2D> draws
    ) {
        if (sprite is not { isMissing: false } region
            || !Assets.TryLoad(region.textureID, out TextureAsset? texture)
            || texture is null or { isMissing: true }
            || region.rect.width <= 0 || region.rect.height <= 0 || region.pixelsPerUnit <= 0)
        {
            return;
        }

        var naturalSize = new Vector2(region.rect.width / region.pixelsPerUnit, region.rect.height / region.pixelsPerUnit);
        Vector2 dimensions = drawMode == SpriteDrawMode.Simple ? naturalSize : size;
        if (!float.IsFinite(dimensions.x) || !float.IsFinite(dimensions.y) || dimensions.x <= 0 || dimensions.y <= 0)
        {
            return;
        }
        float left = -dimensions.x * region.pivot.x;
        float bottom = -dimensions.y * region.pivot.y;
        float xSign = flipX ? -1f : 1f;
        float ySign = flipY ? -1f : 1f;
        Transform transform = gameObject.transform;
        Vector3 sortPoint = sortAtCenter
            ? Position(left + dimensions.x * 0.5f, bottom + dimensions.y * 0.5f)
            : transform.worldPosition;
        var uv = new Vector4(
            (float)region.rect.left / texture.width,
            (float)region.rect.bottom / texture.height,
            (float)region.rect.right / texture.width,
            (float)region.rect.top / texture.height
        );
        RenderTextureArtifactReference sampling = texture.GetTextureArtifactReference();
        if (atlas is { } packed && packed.TryResolve(region.identity.persistentID, out var packedTexture, out var packedUv))
        {
            sampling = packedTexture;
            uv = packedUv;
        }
        bool tiled = drawMode == SpriteDrawMode.Tiled;
        Vector4 border = drawMode == SpriteDrawMode.Simple ? default : region.border / region.pixelsPerUnit;
        List<SpriteAxisSegment> columns = SliceAxis(dimensions.x, naturalSize.x, border.x, border.z, tiled);
        List<SpriteAxisSegment> rows = SliceAxis(dimensions.y, naturalSize.y, border.y, border.w, tiled);
        var instances = new List<SpriteDraw>(columns.Count * rows.Count);
        foreach (SpriteAxisSegment y in rows)
        {
            foreach (SpriteAxisSegment x in columns)
            {
                instances.Add(new SpriteDraw(
                    Position(left + x.start, bottom + y.start),
                    Position(left + x.end, bottom + y.start),
                    Position(left + x.start, bottom + y.end),
                    new Vector4(
                        Lerp(uv.x, uv.z, x.uvStart),
                        Lerp(uv.y, uv.w, y.uvStart),
                        Lerp(uv.x, uv.z, x.uvEnd),
                        Lerp(uv.y, uv.w, y.uvEnd)
                    ),
                    color,
                    sampling,
                    material
                ));
            }
        }
        bool masked = maskInteraction != SpriteMaskInteraction.None;
        SpriteMaskInteraction interaction = maskInteraction;
        SpriteDraw[] masks = masked ? CollectMasks() : [];
        if (masked && masks.Length == 0)
        {
            if (interaction == SpriteMaskInteraction.VisibleInside)
            {
                return;
            }
            masked = false;
            interaction = SpriteMaskInteraction.None;
        }
        draws.Add(new DrawItem2D(identity.persistentID, sortingLayer, orderInLayer, sortPoint, null)
        {
            requiresStencil = masked,
            prepare = context => SpriteMask2D.Prepare(context, instances, masks, interaction)
        });

        Vector3 Position(
            float x,
            float y
        ) => transform.TransformPoint(new Vector3(x * xSign, y * ySign, 0));

        static float Lerp(
            float start,
            float end,
            float t
        ) => start + (end - start) * t;
    }

    private static List<SpriteAxisSegment> SliceAxis(
        float target,
        float source,
        float near,
        float far,
        bool tiled
    ) {
        near = Math.Clamp(near, 0, source);
        far = Math.Clamp(far, 0, source - near);
        float borderScale = near + far > target ? target / (near + far) : 1;
        float start = near * borderScale;
        float end = Math.Max(start, target - far * borderScale);
        float uvStart = near / source;
        float uvEnd = 1 - far / source;
        var result = new List<SpriteAxisSegment>();
        Add(0, start, 0, uvStart);
        if (tiled && source - near - far > 0 && end > start)
        {
            float step = Math.Max(source - near - far, (end - start) / 32);
            for (int i = 0; i < 32; i++)
            {
                float offset = start + i * step;
                if (offset >= end)
                {
                    break;
                }
                float next = Math.Min(end, start + (i + 1) * step);
                Add(offset, next, uvStart, uvStart + (uvEnd - uvStart) * (next - offset) / step);
            }
        }
        else
        {
            Add(start, end, uvStart, uvEnd);
        }
        Add(end, target, uvEnd, 1);
        return result;

        void Add(
            float from,
            float to,
            float u0,
            float u1
        ) {
            if (to > from)
            {
                result.Add(new SpriteAxisSegment(from, to, u0, u1));
            }
        }
    }

    private SpriteDraw[] CollectMasks()
    {
        SortingLayerSettings layers = Settings.Get<SortingLayerSettings>(SortingLayerSettings.id);
        var masks = new List<SpriteDraw>();
        foreach (GameObject owner in gameObject.scene.GetObjects())
        {
            foreach (SpriteMask2D mask in owner.GetComponents<SpriteMask2D>())
            {
                if (mask.isActiveAndEnabled && mask.Includes(layers, sortingLayer, orderInLayer)
                    && mask.TryCollect(out SpriteDraw draw))
                {
                    masks.Add(draw);
                }
            }
        }
        return masks.ToArray();
    }

    private readonly record struct SpriteAxisSegment(
        float start,
        float end,
        float uvStart,
        float uvEnd
    );
}
