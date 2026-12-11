using System;
using Avalonia.Controls;
using Avalonia.Markup.Xaml.MarkupExtensions;
using InnoEditor.Animation;
using InnoEditor.Interactions;
using InnoEngine.Animation;
using InnoEngine.Assets;

namespace Inno.Plugin.Rendering2D.Sprites;

/// <summary>
/// Registers the Sprite key picker and preview with the engine's Animation editor.
/// </summary>
[EditorModule("rendering2d.sprites.animation", order: 171)]
public sealed class SpriteAnimationTrackModule : EditorModule
{
    private IDisposable? m_registration;

    /// <inheritdoc/>
    protected override void OnStart(EditorContext context)
        => m_registration = context.modules.Get<AnimationDocuments>().RegisterTrackEditor(new SpriteTrackEditor());

    /// <inheritdoc/>
    protected override void OnStop(EditorContext context)
    {
        m_registration?.Dispose();
        m_registration = null;
    }

    private sealed class SpriteTrackEditor : AnimationTrackEditor
    {
        public override string bindingID => SpriteAnimationValue.BINDING_ID;

        public override string label => "Sprite Renderer / Sprite";

        public override void BuildKeyPicker(
            EditorPanelContent content,
            Action<AnimationExtensionValue?> setValue
        ) => content.AddAssetReference<SpriteAsset>(
            "Sprite",
            null,
            token =>
            {
                if (token is null)
                {
                    setValue(null);
                }
                else if (token.Split('/') is ["asset", var identity, _] && Guid.TryParse(identity, out Guid id)
                         && Assets.TryLoad(id, out SpriteAsset? asset) && asset is { isMissing: false }
                ) {
                    setValue(SpriteAnimationKeys.Capture(asset));
                }
            }
        );

        public override void BuildPreview(
            EditorPanelContent content,
            AnimationAsset? owner,
            Func<AnimationExtensionKey?> readKey
        ) {
            if (owner is null)
            {
                return;
            }
            content.AddView<Control>(submit =>
            {
                var preview = new SpriteAnimationPreview(owner, readKey, submit) { Height = 160 };
                var surface = new Border { Child = preview, ClipToBounds = true };
                surface[!Border.BackgroundProperty] = new DynamicResourceExtension("EditorCanvasBrush");
                return surface;
            });
        }
    }
}
