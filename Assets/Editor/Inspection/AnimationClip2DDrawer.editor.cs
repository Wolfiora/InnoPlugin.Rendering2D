using System;
using System.Linq;
using InnoEditor.Assets;
using InnoEditor.Interactions;

namespace Inno.Plugin.Rendering2D;

/// <summary>
/// Selects a named clip from the assigned library and stores its stable identifier.
/// </summary>
[EditorPropertyDrawer(typeof(SpriteAnimator2D), nameof(SpriteAnimator2D.clipId))]
public sealed class AnimationClip2DDrawer : EditorPropertyDrawer
{
    /// <inheritdoc/>
    public override void Draw(
        InspectorContext ui,
        InspectorProperty property
    ) {
        InspectorProperty library = ui.Property(nameof(SpriteAnimator2D.animation));
        if (!library.canRead || library.Get<SpriteAnimation2DAsset>() is not { isMissing: false } animation)
        {
            ui.Label("Assign an animation library to select a clip.");
            return;
        }
        SpriteAnimationClip2D[] clips = animation.clips;
        if (clips.Length == 0)
        {
            ui.Label("The animation library is empty. Open it to create a clip.");
            return;
        }

        string current = property.Get<string>();
        int index = Array.FindIndex(clips, clip => clip.id == current);
        string[] names = clips.Select(clip => string.IsNullOrWhiteSpace(clip.name) ? "Unnamed clip" : clip.name).ToArray();
        if (ui.Choice(property.label, ref index, names))
        {
            property.Set(clips[index].id);
        }
    }
}
