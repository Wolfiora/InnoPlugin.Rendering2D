using System;
using InnoEngine.Animation;
using InnoEngine.Reflection;
using InnoEngine.Serialization;

namespace Inno.Plugin.Rendering2D.Sprites;

/// <summary>
/// Stores the typed asset reference for a Sprite key in an engine Animation.
/// </summary>
[GenerateSerializationConverter]
[StableTypeID("85e2bb56-97eb-4b35-b685-8bd837d29757")]
public sealed class SpriteAnimationValue : ISerializable
{
    /// <summary>
    /// The binding that changes the Sprite Renderer's Sprite reference.
    /// </summary>
    public const string BINDING_ID = "rendering2d.sprite.renderer.sprite";

    /// <summary>
    /// Gets or sets the exact Sprite asset, including a texture's cropped child asset.
    /// </summary>
    [SerializableProperty]
    public SpriteAsset? sprite { get; set; }

    /// <summary>
    /// Resolves one key value using its owning animation's asset references.
    /// </summary>
    /// <param name="owner">
    /// The imported animation that owns the key.
    /// </param>
    /// <param name="value">
    /// The Sprite key payload, or null for an explicit clear.
    /// </param>
    /// <param name="sprite">
    /// The resolved Sprite, or null for an explicit clear.
    /// </param>
    /// <returns>
    /// True if the key can be applied.
    /// </returns>
    public static bool TryResolve(
        AnimationAsset owner,
        AnimationExtensionValue? value,
        out SpriteAsset? sprite
    ) {
        sprite = null;
        if (value is null)
        {
            return true;
        }

        var decoded = new SpriteAnimationValue();
        try
        {
            value.Restore(owner, decoded);
        }
        catch (InvalidOperationException)
        {
            return false;
        }
        if (decoded.sprite is not { isMissing: false } resolved)
        {
            return false;
        }
        sprite = resolved;
        return true;
    }
}
