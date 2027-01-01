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
        SpriteAnimationClip2D[] clips = library.canRead && library.Get<SpriteAnimation2DAsset>() is { isMissing: false } animation
                                         ? animation.clips
                                         : [];
        string current = property.Get<string>();
        int index = string.IsNullOrEmpty(current) ? 0 : Array.FindIndex(clips, clip => clip.id == current) + 1;
        if (index == 0 && !string.IsNullOrEmpty(current))
        {
            ui.Label("Missing clip · " + current);
            index = -1;
        }
        else if (clips.Length == 0)
        {
            ui.Label("Assign an animation library with at least one clip to select it.");
        }

        string[] names = clips.Select(clip => string.IsNullOrWhiteSpace(clip.name) ? "Unnamed clip" : clip.name)
            .Prepend("None")
            .ToArray();
        if (ui.Choice(property.label, ref index, names))
        {
            property.Set(index == 0 ? string.Empty : clips[index - 1].id);
        }
    }
}
