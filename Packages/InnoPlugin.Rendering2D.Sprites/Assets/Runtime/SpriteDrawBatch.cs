using System;
using System.Collections.Generic;
using System.Linq;
using Inno.Plugin.Rendering2D.Core;
using InnoEngine.Assets;
using InnoEngine.Mathematics;
using InnoEngine.Rendering;
using InnoEngine.Scene;

namespace Inno.Plugin.Rendering2D.Sprites;

/// <summary>
/// Collects frame-local Sprite quads from draw sources such as a Tilemap.
/// </summary>
public sealed class SpriteDrawBatch
{
    private static readonly RenderBindingID[] SURFACE_CHANNELS =
    [
        SurfacePass2D.ColorChannel(0),
        SurfacePass2D.ColorChannel(1),
        SurfacePass2D.ColorChannel(2),
        SurfacePass2D.ColorChannel(3)
    ];

    private readonly List<SpriteDraw> m_sprites = [];

    /// <summary>
    /// Gets whether the batch contains any drawable quads.
    /// </summary>
    public bool hasDraws => m_sprites.Count != 0;

    /// <summary>
    /// Appends a world-space quad sampling the Sprite's source rectangle.
    /// </summary>
    /// <param name="sprite">
    /// The source Sprite asset.
    /// </param>
    /// <param name="origin">
    /// The bottom-left vertex before any mirroring or rotation.
    /// </param>
    /// <param name="right">
    /// The bottom-right vertex before any mirroring or rotation.
    /// </param>
    /// <param name="top">
    /// The top-left vertex before any mirroring or rotation.
    /// </param>
    /// <param name="tint">
    /// The color multiplied with sampled pixels.
    /// </param>
    /// <param name="material">
    /// An optional Sprite-compatible material.
    /// </param>
    public void Add(
        SpriteAsset sprite,
        Vector3 origin,
        Vector3 right,
        Vector3 top,
        Color tint,
        MaterialAsset? material
    ) {
        if (sprite.isMissing || !Assets.TryLoad(sprite.textureID, out TextureAsset? texture)
            || texture is null or { isMissing: true } || texture.width <= 0 || texture.height <= 0)
        {
            return;
        }
        Vector4 uv = new(
            (float)sprite.rect.left / texture.width,
            (float)sprite.rect.bottom / texture.height,
            (float)sprite.rect.right / texture.width,
            (float)sprite.rect.top / texture.height
        );
        m_sprites.Add(new SpriteDraw(origin, right, top, uv, tint, texture.GetTextureArtifactReference(), material));
    }

    /// <summary>
    /// Captures the batch, applicable masks and lighting inputs as one Core draw item.
    /// </summary>
    /// <param name="scene">
    /// The source scene that owns applicable masks.
    /// </param>
    /// <param name="id">
    /// The stable draw identity.
    /// </param>
    /// <param name="layer">
    /// The stable sorting layer identity.
    /// </param>
    /// <param name="order">
    /// The relative order in that sorting layer.
    /// </param>
    /// <param name="sortPoint">
    /// The world-space point used to sort the batch.
    /// </param>
    /// <param name="interaction">
    /// The required mask coverage, if any.
    /// </param>
    /// <returns>
    /// A frame-local draw, or null if the batch is empty or has no required mask coverage.
    /// </returns>
    public DrawItem2D? Capture(
        GameScene scene,
        Guid id,
        Guid layer,
        int order,
        Vector3 sortPoint,
        SpriteMaskInteraction interaction
    ) => Capture(m_sprites, scene, id, layer, order, sortPoint, interaction);

    internal static DrawItem2D? Capture(
        List<SpriteDraw> sprites,
        GameScene scene,
        Guid id,
        Guid layer,
        int order,
        Vector3 sortPoint,
        SpriteMaskInteraction interaction
    ) {
        if (sprites.Count == 0)
        {
            return null;
        }
        SpriteDraw[] masks = interaction == SpriteMaskInteraction.None ? [] : SpriteMask2D.Collect(scene, layer, order);
        if (interaction == SpriteMaskInteraction.VisibleInside && masks.Length == 0)
        {
            return null;
        }
        SpriteDraw[] captured = sprites.ToArray();
        SpriteMaskInteraction coverage = masks.Length == 0 ? SpriteMaskInteraction.None : interaction;
        return new DrawItem2D(id, layer, order, sortPoint, null)
        {
            requiresStencil = coverage != SpriteMaskInteraction.None,
            surfaceInputs = captured.Any(static sprite => sprite.material is null) ? SURFACE_CHANNELS : null,
            prepare = (
                context,
                inputs
            ) => SpriteMask2D.Prepare(context, captured, masks, coverage, GetSurfaceChannels(inputs))
        };
    }

    private static RenderTextureHandle[] GetSurfaceChannels(
        IReadOnlyDictionary<RenderBindingID, RenderTextureHandle> inputs
    ) {
        if (inputs.Count == 0)
        {
            return [];
        }

        var result = new RenderTextureHandle[SURFACE_CHANNELS.Length];
        for (int channel = 0; channel < result.Length; channel++)
        {
            inputs.TryGetValue(SURFACE_CHANNELS[channel], out result[channel]);
        }
        return result;
    }
}
