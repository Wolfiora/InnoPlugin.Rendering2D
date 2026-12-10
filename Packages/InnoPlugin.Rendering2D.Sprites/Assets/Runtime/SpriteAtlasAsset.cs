using System;
using System.Collections.Generic;
using InnoEngine.Assets;
using InnoEngine.Mathematics;
using InnoEngine.Reflection;
using InnoEngine.Rendering;
using InnoEngine.Serialization;

namespace Inno.Plugin.Rendering2D.Sprites;

/// <summary>
/// Maps persistent Sprite identities to packed texture pages.
/// </summary>
[StableTypeID("541f953c-f2d3-4b14-a86f-87178571b259")]
public sealed class SpriteAtlasAsset : AssetObject, IRenderTextureArtifactSource
{
    /// <summary>Gets or sets the source Sprites included in a master atlas.</summary>
    [SerializableProperty]
    public SpriteAsset[] objects { get; set; } = [];

    /// <summary>Gets or sets the atlas supplying objects in variant mode.</summary>
    [SerializableProperty]
    public SpriteAtlasAsset? master { get; set; }

    /// <summary>Gets or sets the scale of a variant relative to its master.</summary>
    [SerializableProperty]
    public float scale { get; set; } = 0.5f;

    /// <summary>Gets or sets whether packed pages are available to the runtime.</summary>
    [SerializableProperty]
    public bool includeInBuild { get; set; } = true;

    /// <summary>Gets or sets the maximum page dimension in pixels.</summary>
    [SerializableProperty]
    public int pageSize { get; set; } = 1024;

    /// <summary>Gets or sets the extrusion padding around each region.</summary>
    [SerializableProperty]
    public int padding { get; set; } = 2;

    /// <summary>Gets or sets the generated page sizes.</summary>
    [SerializableProperty]
    public Vector2Int[] pages { get; set; } = [];

    /// <summary>Gets or sets the generated region placements.</summary>
    [SerializableProperty]
    public SpriteAtlasPlacement[] placements { get; set; } = [];

    /// <inheritdoc/>
    public IReadOnlyList<RenderTextureArtifactSlot> textureArtifacts
    {
        get
        {
            var slots = new RenderTextureArtifactSlot[pages.Length];
            for (int i = 0; i < slots.Length; i++)
            {
                slots[i] = GetSlot(i);
            }
            return slots;
        }
    }

    /// <summary>Gets the stable artifact slot for a page.</summary>
    public static RenderTextureArtifactSlot GetSlot(int index)
    {
        string identifier = $"page-{index:D3}";
        return new RenderTextureArtifactSlot(identifier, identifier, TextureColorSpace.Srgb);
    }

    /// <summary>Resolves packed UVs without changing the Sprite reference.</summary>
    public bool TryResolve(
        Guid sprite,
        out RenderTextureArtifactReference texture,
        out Vector4 uv
    ) {
        texture = default;
        uv = default;
        if (!includeInBuild || isMissing || sprite == Guid.Empty
            || Array.Find(placements, entry => entry.spriteID == sprite) is not { } placement
            || placement.page < 0 || placement.page >= pages.Length)
        {
            return false;
        }
        Vector2Int size = pages[placement.page];
        RectInt rect = placement.rect;
        texture = new RenderTextureArtifactReference(identity.persistentID, contentVersion, GetSlot(placement.page));
        uv = new Vector4((float)rect.left / size.x, (float)rect.bottom / size.y, (float)rect.right / size.x, (float)rect.top / size.y);
        return true;
    }

}

/// <summary>
/// Stores one generated placement, keyed by its source Sprite's persistent identity.
/// </summary>
[StableTypeID("51ba8fee-3404-4624-9ca1-957d87ae537c")]
[GenerateSerializationConverter]
public sealed class SpriteAtlasPlacement : ISerializable
{
    /// <summary>Gets or sets the identity of the source Sprite child.</summary>
    [SerializableProperty]
    public Guid spriteID { get; set; }

    /// <summary>Gets or sets the generated page index.</summary>
    [SerializableProperty]
    public int page { get; set; }

    /// <summary>Gets or sets the generated top-left pixel rectangle.</summary>
    [SerializableProperty]
    public RectInt rect { get; set; }
}
