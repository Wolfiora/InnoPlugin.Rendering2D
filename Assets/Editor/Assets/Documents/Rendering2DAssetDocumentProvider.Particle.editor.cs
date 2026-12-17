using System;
using InnoEditor.Assets;
using InnoEngine.Assets;

namespace Inno.Plugin.Rendering2D;

public sealed partial class Rendering2DAssetDocumentProvider
{
    private sealed class ParticleDraft : Draft
    {
        protected override AssetObject Build(AssetObject source)
        {
            ParticleEffect2DAsset asset = (ParticleEffect2DAsset)source;
            form.Heading("Rendering");
            form.Hint("Sprite, flipbook, Material, blending, and sampling define particle appearance.");
            form.Property("Sprite", asset.sprite, value => asset.sprite = value);
            form.Property("Flipbook Frames", asset.flipbookFrames, value => asset.flipbookFrames = value ?? []);
            form.Property("Flipbook FPS", asset.flipbookFramesPerSecond, value => asset.flipbookFramesPerSecond = value, minimum: 0);
            form.Property("Material", asset.material, value => asset.material = value);
            form.Property("Blend Mode", asset.blendMode, value => asset.blendMode = value);
            form.Property("Sampling", asset.sampling, value => asset.sampling = value);

            form.Heading("Emitter");
            form.Hint("Emitter shape, capacity, rate, and simulation space define where particles begin.");
            form.Property("Shape", asset.shape, value => asset.shape = value);
            form.Property("Simulation Space", asset.simulationSpace, value => asset.simulationSpace = value);
            form.Property("Maximum Particles", asset.maximumParticles, value => asset.maximumParticles = value, minimum: 1);
            form.Property("Emission Rate", asset.emissionRate, value => asset.emissionRate = value, minimum: 0);
            form.Property("Shape Size", asset.shapeSize, value => asset.shapeSize = value);
            form.Property("Cone Angle", asset.coneAngle, value => asset.coneAngle = value, minimum: 0, maximum: 360);

            form.Heading("Lifetime and Motion");
            form.Hint("Lifetime, speed, gravity, and noise define deterministic particle movement.");
            form.Property("Minimum Lifetime", asset.minimumLifetime, value => asset.minimumLifetime = value, minimum: 0.0001);
            form.Property("Maximum Lifetime", asset.maximumLifetime, value => asset.maximumLifetime = value, minimum: 0.0001);
            form.Property("Minimum Speed", asset.minimumSpeed, value => asset.minimumSpeed = value);
            form.Property("Maximum Speed", asset.maximumSpeed, value => asset.maximumSpeed = value);
            form.Property("Gravity", asset.gravity, value => asset.gravity = value);
            form.Property("Noise Strength", asset.noiseStrength, value => asset.noiseStrength = value);

            form.Heading("Over Lifetime");
            form.Hint("Curves and gradients evolve particle size and color over normalized lifetime.");
            form.Property("Size", asset.sizeOverLifetime, value => asset.sizeOverLifetime = value);
            form.Property("Color", asset.colorOverLifetime, value => asset.colorOverLifetime = value);

            if (form.changed)
            {
                asset.maximumLifetime = MathF.Max(asset.minimumLifetime, asset.maximumLifetime);
                asset.maximumSpeed = MathF.Max(asset.minimumSpeed, asset.maximumSpeed);
            }

            return asset;
        }
    }
}
