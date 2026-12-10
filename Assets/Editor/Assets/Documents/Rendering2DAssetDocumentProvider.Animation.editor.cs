using System.Linq;
using InnoEditor.Assets;
using InnoEngine.Assets;

namespace Inno.Plugin.Rendering2D;
internal sealed partial class Rendering2DAssetDocumentProvider
{
    private sealed class AnimationDraft(SpriteAnimation2DAsset asset) : Draft
    {
        private SpriteAnimationClip2D[] m_clips = CloneClips(asset.clips);
        internal override byte[] Capture() => EditorAssets.EncodeNative(new SpriteAnimation2DAsset { clips = CloneClips(m_clips) });
        internal override void Restore(byte[] bytes)
        {
            m_clips = CloneClips(EditorAssets.DecodeNative<SpriteAnimation2DAsset>(bytes).clips);
        }

        internal override bool Save(AssetPath path)
        {
            var value = new SpriteAnimation2DAsset();
            value.SetClips(CloneClips(m_clips));
            return Rendering2DAssets.SaveAnimation(path, value);
        }
        private static SpriteAnimationClip2D[] CloneClips(SpriteAnimationClip2D[] source) => source.Select(clip => clip with { frames = clip.frames?.ToArray() ?? [] }).ToArray();
    }
}
