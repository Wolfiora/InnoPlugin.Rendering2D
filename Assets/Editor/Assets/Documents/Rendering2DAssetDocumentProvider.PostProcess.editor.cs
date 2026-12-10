using System;
using InnoEditor.Assets;
using InnoEngine.Assets;

namespace Inno.Plugin.Rendering2D;
internal sealed partial class Rendering2DAssetDocumentProvider
{
    private sealed class PostProcessDraft(PostProcessProfile2DAsset asset) : Draft
    {
        private float m_exposure = asset.exposure;
        private float m_contrast = asset.contrast;
        private float m_saturation = asset.saturation;
        private bool m_toneMapping = asset.toneMapping;
        private float m_bloomIntensity = asset.bloomIntensity;
        private float m_bloomThreshold = asset.bloomThreshold;
        private int m_bloomLevels = asset.bloomLevels;
        private float m_bloomScatter = asset.bloomScatter;
        private float m_vignette = asset.vignette;
        private int m_pixelation = asset.pixelation;
        internal override byte[] Capture() => EditorAssets.EncodeNative(CreateAsset(normalize: false));
        internal override void Restore(byte[] bytes)
        {
            PostProcessProfile2DAsset restored = EditorAssets.DecodeNative<PostProcessProfile2DAsset>(bytes);
            m_exposure = restored.exposure;
            m_contrast = restored.contrast;
            m_saturation = restored.saturation;
            m_toneMapping = restored.toneMapping;
            m_bloomIntensity = restored.bloomIntensity;
            m_bloomThreshold = restored.bloomThreshold;
            m_bloomLevels = restored.bloomLevels;
            m_bloomScatter = restored.bloomScatter;
            m_vignette = restored.vignette;
            m_pixelation = restored.pixelation;
        }

        internal override bool Save(AssetPath path)
        {
            if (!float.IsFinite(m_exposure) || !float.IsFinite(m_contrast) || !float.IsFinite(m_saturation) || !float.IsFinite(m_bloomIntensity) || !float.IsFinite(m_bloomThreshold) || !float.IsFinite(m_bloomScatter) || !float.IsFinite(m_vignette))
                throw new ArgumentException("Post-processing values must be finite.", nameof(path));
            return Rendering2DAssets.SavePostProcess(path, CreateAsset(normalize: true));
        }

        private PostProcessProfile2DAsset CreateAsset(bool normalize) => new()
        {
            exposure = m_exposure,
            contrast = normalize ? MathF.Max(0.0001f, m_contrast) : m_contrast,
            saturation = normalize ? MathF.Max(0f, m_saturation) : m_saturation,
            toneMapping = m_toneMapping,
            bloomIntensity = normalize ? MathF.Max(0f, m_bloomIntensity) : m_bloomIntensity,
            bloomThreshold = normalize ? MathF.Max(0f, m_bloomThreshold) : m_bloomThreshold,
            bloomLevels = normalize ? Math.Clamp(m_bloomLevels, 1, 8) : m_bloomLevels,
            bloomScatter = normalize ? Math.Clamp(m_bloomScatter, 0f, 1f) : m_bloomScatter,
            vignette = normalize ? Math.Clamp(m_vignette, 0f, 1f) : m_vignette,
            pixelation = normalize ? Math.Max(1, m_pixelation) : m_pixelation
        };
    }
}
