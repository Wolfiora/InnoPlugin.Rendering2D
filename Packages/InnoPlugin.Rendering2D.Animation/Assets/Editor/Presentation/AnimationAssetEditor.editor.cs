using System;
using System.IO;
using InnoEditor.Assets;
using InnoEditor.Interactions;
using InnoEngine.Assets;

namespace Inno.Plugin.Rendering2D.Animation;

[AssetEditor(typeof(SpriteAnimatorController2D))]
internal sealed class AnimationAssetEditor : AssetEditor
{
    public override bool CanOpen(AssetEditorContext context)
        => !context.isDirectory && context.info is { } info && info.persistentID != Guid.Empty
           && IsUnifiedProjectSource(AssetPath.Parse(context.relativePath));

    public override void Open(AssetEditorContext context)
    {
        if (context.info?.persistentID is not Guid id
            || !Assets.TryLoad(id, out SpriteAnimatorController2D? asset)
            || asset is not { isMissing: false }
        ) {
            throw new InvalidOperationException("The Animation asset is unavailable.");
        }

        EditorContext editor = context.editorContext;
        editor.documents.Open(context.relativePath, id);

        var select = new EditorActionRequest("editor/select", [EditorObjectReference.Capture(asset)]);
        Execute(editor.actions, select);

        EditorActionRequest show = editor.actions.CreateRequest("editor/open-panel", "rendering2d.animation.timeline");
        Execute(editor.actions, show);
    }

    private static bool IsUnifiedProjectSource(AssetPath path)
        => path.source == AssetSourceID.project && Path.GetExtension(path.localPath)
            .Equals(AnimationDocuments.EXTENSION, StringComparison.OrdinalIgnoreCase);

    private static void Execute(
        IEditorActions actions,
        EditorActionRequest request
    ) {
        EditorActionResult result = actions.Execute(request);
        if (!result.succeeded)
        {
            throw new InvalidOperationException(result.message);
        }
    }
}
