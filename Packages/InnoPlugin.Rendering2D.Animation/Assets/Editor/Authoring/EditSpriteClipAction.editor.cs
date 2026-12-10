using System;
using System.Linq;
using InnoEditor.Interactions;
using InnoEngine.Assets;
using Inno.Plugin.Rendering2D.Sprites;

namespace Inno.Plugin.Rendering2D.Animation;

[EditorAction(
    EditSpriteClipAction.ID,
    transactional = true,
    description = "Edits an open sprite animation clip without saving the source."
)]
public sealed class EditSpriteClipAction(IEditorDocumentService documents) : EditorArgumentAction<SpriteClipEdit>
{
    public const string ID = "rendering2d.animation/edit-clip";

    protected override EditorActionResult Execute(EditorActionArgumentContext<SpriteClipEdit> action)
    {
        SpriteClipEdit edit = action.argument;
        EditorDocumentContext? document = edit.clipID == Guid.Empty
                                          ? AnimationDocuments.Find(documents, edit.documentID, ".ispriteclip2d")
                                          : AnimationDocuments.Find(documents, edit.documentID, AnimationDocuments.EXTENSION);
        if (document is null)
        {
            return Invalid("Open an Animation Clip before editing it.");
        }

        SpriteAnimatorController2D? animation = edit.clipID == Guid.Empty
                                                ? null
                                                : AnimationDocuments.Read<SpriteAnimatorController2D>(document);
        SpriteAnimationClip2D? embedded = null;
        if (animation is not null && !animation.TryGetClip(edit.clipID, out embedded))
        {
            return Invalid("Choose an existing clip in this Animation.");
        }
        SpriteClip2D clip = embedded?.ToPreviewClip() ?? AnimationDocuments.Read<SpriteClip2D>(document);
        string name;
        switch (edit.kind)
        {
            case SpriteClipEditKind.Settings:
                if (edit.sampleRate is < 1 or > 240 || edit.frameCount < 1
                    || clip.keys.Any(key => key.frame >= edit.frameCount)
                ) {
                    return Invalid("Choose 1–240 samples per second and a length that includes every key.");
                }
                clip.sampleRate = edit.sampleRate;
                clip.frameCount = edit.frameCount;
                clip.loop = edit.loop;
                name = "Edit Clip Settings";
                break;

            case SpriteClipEditKind.SetKey:
                if (edit.frame < 0 || edit.frame >= clip.frameCount
                    || !Assets.TryLoad(edit.spriteID, out SpriteAsset? sprite) || sprite is not { isMissing: false }
                ) {
                    return Invalid("Choose a Sprite and a frame within the clip.");
                }
                SpriteKey2D key = clip.keys.FirstOrDefault(key => key.frame == edit.frame);
                if (key.id == Guid.Empty)
                {
                    key = new SpriteKey2D();
                }
                ReplaceKey(clip, key with { frame = edit.frame, sprite = sprite });
                name = "Set Sprite Key";
                break;

            case SpriteClipEditKind.MoveKey:
                SpriteKey2D moving = clip.keys.FirstOrDefault(key => key.id == edit.keyID);
                if (moving.id == Guid.Empty || edit.frame < 0 || edit.frame >= clip.frameCount)
                {
                    return Invalid("Choose an existing key and a destination frame within the clip.");
                }
                ReplaceKey(clip, moving with { frame = edit.frame });
                name = "Move Sprite Key";
                break;

            case SpriteClipEditKind.DeleteKey:
                if (edit.keyID == Guid.Empty || !clip.keys.Any(key => key.id == edit.keyID))
                {
                    return Invalid("Choose an existing key to delete.");
                }
                clip.keys = clip.keys.Where(key => key.id != edit.keyID).ToArray();
                name = "Delete Sprite Key";
                break;

            default:
                return Invalid("The clip edit kind is not supported.");
        }
        action.cancellationToken.ThrowIfCancellationRequested();
        if (embedded is not null)
        {
            embedded.sampleRate = clip.sampleRate;
            embedded.frameCount = clip.frameCount;
            embedded.loop = clip.loop;
            embedded.keys = clip.keys;
        }
        AnimationDocuments.Record(documents, action.history, document, name, (AssetObject?)animation ?? clip);
        return EditorActionResult.Success();
    }

    private static void ReplaceKey(
        SpriteClip2D clip,
        SpriteKey2D key
    ) => clip.keys = clip.keys.Where(old => old.frame != key.frame && old.id != key.id)
        .Append(key)
        .OrderBy(old => old.frame)
        .ToArray();

    private static EditorActionResult Invalid(string message)
        => EditorActionResult.Failure(EditorActionStatus.InvalidArguments, message);
}
