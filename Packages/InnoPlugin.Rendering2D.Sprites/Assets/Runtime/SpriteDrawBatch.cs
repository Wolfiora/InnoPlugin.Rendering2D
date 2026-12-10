using System;
using System.Collections.Generic;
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
    /// Captures the batch and applicable masks as one Core draw preparation step.
    /// </summary>
    /// <param name="scene">
    /// The source scene that owns applicable masks.
    /// </param>
    /// <param name="layer">
    /// The stable sorting layer identity.
    /// </param>
    /// <param name="order">
    /// The relative order in that sorting layer.
    /// </param>
    /// <param name="interaction">
    /// The required mask coverage, if any.
    /// </param>
    /// <returns>
    /// A frame-local preparer, or null if mask coverage excludes the batch.
    /// </returns>
    public Func<RenderPipelineContext, Action<RenderCommandEncoder>?>? Capture(
        GameScene scene,
        Guid layer,
        int order,
        SpriteMaskInteraction interaction
    ) {
        if (m_sprites.Count == 0)
        {
            return null;
        }
        SpriteDraw[] masks = interaction == SpriteMaskInteraction.None ? [] : SpriteMask2D.Collect(scene, layer, order);
        if (interaction == SpriteMaskInteraction.VisibleInside && masks.Length == 0)
        {
            return null;
        }
        SpriteDraw[] sprites = m_sprites.ToArray();
        SpriteMaskInteraction coverage = masks.Length == 0 ? SpriteMaskInteraction.None : interaction;
        return context => SpriteMask2D.Prepare(context, sprites, masks, coverage);
    }
}
