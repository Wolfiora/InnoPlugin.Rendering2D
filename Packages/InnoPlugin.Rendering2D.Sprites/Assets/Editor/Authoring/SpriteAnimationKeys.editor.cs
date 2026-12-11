using InnoEditor.Assets;
using InnoEngine.Animation;

namespace Inno.Plugin.Rendering2D.Sprites;

/// <summary>
/// Captures Sprite key payloads for the engine's Animation editing actions.
/// </summary>
public static class SpriteAnimationKeys
{
    /// <summary>
    /// Captures the exact Sprite reference and its dependency, or an explicit clear.
    /// </summary>
    /// <param name="sprite">
    /// The selected Sprite asset, or null to clear the Sprite at this key.
    /// </param>
    /// <returns>
    /// An extension key value suitable for the Animation draft.
    /// </returns>
    public static AnimationExtensionValue? Capture(SpriteAsset? sprite)
        => sprite is null ? null : new AnimationExtensionValue(
            EditorAssets.CaptureProperties(new SpriteAnimationValue { sprite = sprite })
        );
}
