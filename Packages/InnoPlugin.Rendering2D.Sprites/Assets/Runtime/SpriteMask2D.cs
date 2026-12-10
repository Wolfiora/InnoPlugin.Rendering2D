using System;
using System.Collections.Generic;
using Inno.Plugin.Rendering2D.Core;
using InnoEngine.Assets;
using InnoEngine.Mathematics;
using InnoEngine.Reflection;
using InnoEngine.Rendering;
using InnoEngine.Scene;
using InnoEngine.Serialization;
using InnoEngine.Settings;

namespace Inno.Plugin.Rendering2D.Sprites;

/// <summary>
/// Selects the coverage of applicable Sprite Masks to render.
/// </summary>
public enum SpriteMaskInteraction
{
    /// <summary>Ignores all Sprite Masks.</summary>
    None,

    /// <summary>Draws only where at least one applicable mask has coverage.</summary>
    VisibleInside,

    /// <summary>Draws only where no applicable mask has coverage.</summary>
    VisibleOutside
}

/// <summary>
/// Defines alpha coverage and an optional inclusive sorting range for nearby Sprites.
/// </summary>
[StableTypeID("b419ed35-8924-4eb6-8a56-e22bde11c733")]
public sealed class SpriteMask2D : GameBehavior
{
    private static readonly RenderRasterState COVERAGE = new(
        RenderCullMode.None,
        RenderFrontFace.CounterClockwise,
        RenderDepthCompare.Always,
        depthWrite: false,
        RenderBlendState.opaque,
        colorWriteMask: 0,
        multisampling: true,
        RenderPrimitiveTopology.TriangleList
    );
    private static readonly RenderStencilState WRITE = State(1, RenderStencilCompare.Always, RenderStencilOperation.Replace);
    private static readonly RenderStencilState INSIDE = State(0, RenderStencilCompare.NotEqual, RenderStencilOperation.Keep);
    private static readonly RenderStencilState OUTSIDE = State(0, RenderStencilCompare.Equal, RenderStencilOperation.Keep);

    /// <summary>Gets or sets the Sprite whose alpha supplies stencil coverage.</summary>
    [SerializableProperty]
    public SpriteAsset? sprite { get; set; }

    /// <summary>Gets or sets the minimum alpha required to populate the stencil.</summary>
    [SerializableProperty]
    public float alphaCutoff { get; set; } = 0.5f;

    /// <summary>Gets or sets whether to restrict the mask to an inclusive sorting range.</summary>
    [SerializableProperty]
    public bool customRange { get; set; }

    /// <summary>Gets or sets the earliest affected sorting layer.</summary>
    [SerializableProperty]
    public Guid backLayer { get; set; }

    /// <summary>Gets or sets the earliest affected order on the back layer.</summary>
    [SerializableProperty]
    public int backOrder { get; set; }

    /// <summary>Gets or sets the latest affected sorting layer.</summary>
    [SerializableProperty]
    public Guid frontLayer { get; set; }

    /// <summary>Gets or sets the latest affected order on the front layer.</summary>
    [SerializableProperty]
    public int frontOrder { get; set; }

    /// <summary>
    /// Checks membership against the configured layer ordering, not the layer identities.
    /// </summary>
    public bool Includes(
        SortingLayerSettings layers,
        Guid layer,
        int order
    ) {
        if (!customRange)
        {
            return true;
        }
        (int, int) key = (Rank(layer), order);
        return key.CompareTo((Rank(backLayer), backOrder)) >= 0
               && key.CompareTo((Rank(frontLayer), frontOrder)) <= 0;

        int Rank(Guid id)
        {
            return layers.TryGetRank(id, out int rank) || layers.TryGetRank(Guid.Empty, out rank) ? rank : -1;
        }
    }

    internal bool TryCollect(out SpriteDraw draw)
    {
        draw = default;
        if (sprite is not { isMissing: false } region
            || !Assets.TryLoad(region.textureID, out TextureAsset? texture)
            || texture is null or { isMissing: true } || region.pixelsPerUnit <= 0)
        {
            return false;
        }
        float width = region.rect.width / region.pixelsPerUnit;
        float height = region.rect.height / region.pixelsPerUnit;
        float left = -width * region.pivot.x;
        float bottom = -height * region.pivot.y;
        Transform transform = gameObject.transform;
        draw = new SpriteDraw(
            transform.TransformPoint(new Vector3(left, bottom, 0)),
            transform.TransformPoint(new Vector3(left + width, bottom, 0)),
            transform.TransformPoint(new Vector3(left, bottom + height, 0)),
            new Vector4(
                (float)region.rect.left / texture.width,
                (float)region.rect.bottom / texture.height,
                (float)region.rect.right / texture.width,
                (float)region.rect.top / texture.height
            ),
            Color.WHITE,
            texture.GetTextureArtifactReference(),
            null,
            Math.Clamp(alphaCutoff, 0, 1)
        );
        return true;
    }

    internal static SpriteDraw[] Collect(
        GameScene scene,
        Guid sortingLayer,
        int orderInLayer
    ) {
        SortingLayerSettings layers = Settings.Get<SortingLayerSettings>(SortingLayerSettings.id);
        var masks = new List<SpriteDraw>();
        foreach (GameObject owner in scene.GetObjects())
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

    internal static Action<RenderCommandEncoder>? Prepare(
        RenderPipelineContext context,
        IReadOnlyList<SpriteDraw> sprites,
        SpriteDraw[] masks,
        SpriteMaskInteraction interaction,
        RenderTextureHandle[] light
    ) {
        if (interaction != SpriteMaskInteraction.None
            && !context.capabilities.SupportsRenderTarget(RenderTextureFormat.Depth24Stencil8))
        {
            return null;
        }
        var coverage = new List<Action<RenderCommandEncoder>>(masks.Length);
        foreach (SpriteDraw mask in masks)
        {
            if (mask.Prepare(context, WRITE, COVERAGE) is not { } draw)
            {
                return null;
            }
            coverage.Add(draw);
        }
        RenderStencilState? test = interaction switch
        {
            SpriteMaskInteraction.VisibleInside => INSIDE,
            SpriteMaskInteraction.VisibleOutside => OUTSIDE,
            _ => null
        };
        var visible = new List<Action<RenderCommandEncoder>>(sprites.Count);
        foreach (SpriteDraw sprite in sprites)
        {
            if (sprite.Prepare(context, test, illumination: light) is not { } draw)
            {
                return null;
            }
            visible.Add(draw);
        }
        return commands =>
        {
            foreach (Action<RenderCommandEncoder> draw in coverage)
            {
                draw(commands);
            }
            foreach (Action<RenderCommandEncoder> draw in visible)
            {
                draw(commands);
            }
        };
    }

    private static RenderStencilState State(
        byte reference,
        RenderStencilCompare compare,
        RenderStencilOperation pass
    ) {
        var face = new RenderStencilFaceState(compare, RenderStencilOperation.Keep, RenderStencilOperation.Keep, pass);
        return new RenderStencilState(true, reference, byte.MaxValue, byte.MaxValue, face, face);
    }
}
