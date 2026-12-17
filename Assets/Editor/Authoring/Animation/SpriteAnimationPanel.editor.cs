using System;
using InnoEditor.Authoring;

namespace Inno.Plugin.Rendering2D;

/// <summary>
/// Shares the selected animation's native draft, timeline and undo history with the Inspector.
/// </summary>
public sealed class SpriteAnimationPanel : IAuthoringPanel
{
    /// <inheritdoc/>
    public AuthoringPanel panel { get; } = new(
        "rendering2d.animation",
        "Sprite Animation",
        false,
        ["Select a Sprite Animation asset or an object with a Sprite Animator."],
        assetEditorTypeID: new Guid("62cce935-3618-46b9-bfc3-795caafad26b")
    );
}
