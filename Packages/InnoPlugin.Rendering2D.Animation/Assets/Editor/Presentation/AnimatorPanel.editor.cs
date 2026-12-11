using Avalonia.Controls;
using InnoEditor.Annotations;
using InnoEditor.Interactions;

namespace Inno.Plugin.Rendering2D.Animation;

/// <summary>
/// Displays the Sprite Animator controller authoring workspace.
/// </summary>
[EditorPanel("rendering2d.animation.controller", "Animator", order: 321, defaultOpen: false, menuPath: "Authoring")]
[Icon(IconIDs.ANIMATION)]
public sealed class AnimatorPanel : EditorContentPanel
{
    /// <inheritdoc/>
    protected override void BuildContent(
        EditorPanelContent content,
        EditorContext context
    ) {
        SpriteClip2D? motion = null;
        content.AddAssetReference<SpriteClip2D>(
            "Motion for selected state",
            null,
            token => motion = AnimationWorkspace.Resolve<SpriteClip2D>(token)
        );
        content.AddView<Control>(submit => new AnimationWorkspace(context, submit, null, () => motion));
    }
}
