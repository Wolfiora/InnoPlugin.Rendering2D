using Avalonia.Controls;
using InnoEditor.Annotations;
using InnoEditor.Interactions;
using Inno.Plugin.Rendering2D.Sprites;

namespace Inno.Plugin.Rendering2D.Animation;

/// <summary>
/// Displays unified Sprite animations, including their state machine, clips, and preview.
/// </summary>
[EditorPanel("rendering2d.animation.timeline", "Animation", order: 320, defaultOpen: false, menuPath: "Authoring")]
[Icon(IconIDs.ANIMATION)]
public sealed class AnimationPanel : EditorContentPanel
{
    /// <inheritdoc/>
    public override bool fillsPanel => true;

    /// <inheritdoc/>
    public override bool opensInDocumentArea => true;

    /// <inheritdoc/>
    protected override void BuildContent(
        EditorPanelContent content,
        EditorContext context
    ) {
        SpriteAsset? sprite = null;
        content.AddAssetReference<SpriteAsset>(
            "Sprite for new keys",
            null,
            token => sprite = AnimationWorkspace.Resolve<SpriteAsset>(token)
        );
        content.AddView<Control>(submit => new AnimationWorkspace(context, submit, () => sprite, null));
    }
}
