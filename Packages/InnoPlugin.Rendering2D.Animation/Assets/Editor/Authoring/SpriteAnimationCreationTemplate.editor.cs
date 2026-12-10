using InnoEditor.Assets;

namespace Inno.Plugin.Rendering2D.Animation;

[AssetCreationMenu(
    "rendering2d.animation.create",
    "Rendering 2D/Animation",
    AnimationDocuments.EXTENSION,
    "New Animation"
)]
public sealed class SpriteAnimationCreationTemplate : AssetCreationTemplate<SpriteAnimatorController2D>
{
    protected override SpriteAnimatorController2D CreateAsset()
    {
        var clip = new SpriteAnimationClip2D { name = "Default", frameCount = 24 };
        var state = new SpriteAnimatorState2D { name = "Default", motionID = clip.id };
        return new SpriteAnimatorController2D
        {
            defaultState = state.id,
            clips = [clip],
            states = [state]
        };
    }
}
