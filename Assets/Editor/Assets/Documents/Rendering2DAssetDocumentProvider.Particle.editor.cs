using System;
using System.Linq;
using InnoEditor.Assets;
using InnoEngine.Assets;
using InnoEngine.Rendering;

namespace Inno.Plugin.Rendering2D;
internal sealed partial class Rendering2DAssetDocumentProvider
{
    private sealed class ParticleDraft(ParticleEffect2DAsset asset) : Draft
    {
        private SpriteReference2D m_sprite = asset.sprite;
        private SpriteReference2D[] m_flipbookFrames = asset.flipbookFrames.ToArray();
        private float m_flipbookFramesPerSecond = asset.flipbookFramesPerSecond;
        private MaterialAsset? m_material = asset.material;
        private SpriteBlendMode2D m_blendMode = asset.blendMode;
        private SpriteSamplingMode2D m_sampling = asset.sampling;
        private ParticleEmitterShape2D m_shape = asset.shape;
        private ParticleSimulationSpace2D m_simulationSpace = asset.simulationSpace;
        private int m_maximumParticles = asset.maximumParticles;
        private float m_emissionRate = asset.emissionRate;
        private float m_minimumLifetime = asset.minimumLifetime;
        private float m_maximumLifetime = asset.maximumLifetime;
        private float m_minimumSpeed = asset.minimumSpeed;
        private float m_maximumSpeed = asset.maximumSpeed;
        private InnoEngine.Mathematics.Vector2 m_shapeSize = asset.shapeSize;
        private float m_coneAngle = asset.coneAngle;
        private InnoEngine.Mathematics.Vector2 m_gravity = asset.gravity;
        private float m_noiseStrength = asset.noiseStrength;
        private ParticleCurve2D m_sizeOverLifetime = Clone(asset.sizeOverLifetime);
        private ParticleGradient2D m_colorOverLifetime = Clone(asset.colorOverLifetime);
        internal override byte[] Capture() => EditorAssets.EncodeNative(CreateAsset(normalize: false));
        internal override void Restore(byte[] bytes)
        {
            ParticleEffect2DAsset restored = EditorAssets.DecodeNative<ParticleEffect2DAsset>(bytes);
            m_sprite = restored.sprite;
            m_flipbookFrames = restored.flipbookFrames.ToArray();
            m_flipbookFramesPerSecond = restored.flipbookFramesPerSecond;
            m_material = restored.material;
            m_blendMode = restored.blendMode;
            m_sampling = restored.sampling;
            m_shape = restored.shape;
            m_simulationSpace = restored.simulationSpace;
            m_maximumParticles = restored.maximumParticles;
            m_emissionRate = restored.emissionRate;
            m_minimumLifetime = restored.minimumLifetime;
            m_maximumLifetime = restored.maximumLifetime;
            m_minimumSpeed = restored.minimumSpeed;
            m_maximumSpeed = restored.maximumSpeed;
            m_shapeSize = restored.shapeSize;
            m_coneAngle = restored.coneAngle;
            m_gravity = restored.gravity;
            m_noiseStrength = restored.noiseStrength;
            m_sizeOverLifetime = Clone(restored.sizeOverLifetime);
            m_colorOverLifetime = Clone(restored.colorOverLifetime);
        }

        internal override bool Save(AssetPath path)
        {
            ParticleEffect2DAsset value = CreateAsset(normalize: true);
            try
            {
                value.Validate();
            }
            catch (InvalidOperationException error)
            {
                throw new ArgumentException(error.Message, nameof(path), error);
            }

            return Rendering2DAssets.SaveParticleEffect(path, value);
        }

        private ParticleEffect2DAsset CreateAsset(bool normalize)
        {
            float minimumLifetime = normalize ? MathF.Max(0.0001f, m_minimumLifetime) : m_minimumLifetime;
            float minimumSpeed = m_minimumSpeed;
            return new ParticleEffect2DAsset
            {
                sprite = m_sprite,
                flipbookFrames = m_flipbookFrames.ToArray(),
                flipbookFramesPerSecond = normalize ? MathF.Max(0f, m_flipbookFramesPerSecond) : m_flipbookFramesPerSecond,
                material = m_material,
                blendMode = m_blendMode,
                sampling = m_sampling,
                shape = m_shape,
                simulationSpace = m_simulationSpace,
                maximumParticles = normalize ? Math.Max(1, m_maximumParticles) : m_maximumParticles,
                emissionRate = normalize ? MathF.Max(0f, m_emissionRate) : m_emissionRate,
                minimumLifetime = minimumLifetime,
                maximumLifetime = normalize ? MathF.Max(minimumLifetime, m_maximumLifetime) : m_maximumLifetime,
                minimumSpeed = minimumSpeed,
                maximumSpeed = normalize ? MathF.Max(minimumSpeed, m_maximumSpeed) : m_maximumSpeed,
                shapeSize = m_shapeSize,
                coneAngle = normalize ? Math.Clamp(m_coneAngle, 0f, 360f) : m_coneAngle,
                gravity = m_gravity,
                noiseStrength = m_noiseStrength,
                sizeOverLifetime = Clone(m_sizeOverLifetime),
                colorOverLifetime = Clone(m_colorOverLifetime)
            };
        }

        private static ParticleCurve2D Clone(ParticleCurve2D value)
        {
            value.keys = value.keys?.ToArray() ?? [];
            return value;
        }

        private static ParticleGradient2D Clone(ParticleGradient2D value)
        {
            value.keys = value.keys?.ToArray() ?? [];
            return value;
        }
    }
}
