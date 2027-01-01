using System;
using InnoEditor.Assets;
using InnoEngine.Assets;
using InnoEngine.Mathematics;
using InnoEngine.Rendering;

namespace Inno.Plugin.Rendering2D;

public sealed partial class Rendering2DAssetDocumentProvider
{
    private sealed class ParticleDraft : Draft
    {
        private readonly Flipbook2DDrawer m_flipbook = new();
        private readonly ParticleKeys2DDrawer m_keys = new();

        private void EditVector(InspectorProperty property)
        {
            Vector2 vector = property.Get<Vector2>();
            if (ui.Float(property.label + " X", ref vector.x) | ui.Float(property.label + " Y", ref vector.y))
            {
                property.Set(vector);
            }
        }

        protected override AssetObject Build(AssetObject source)
        {
            ParticleEffect2DAsset asset = (ParticleEffect2DAsset)source;
            ui.Heading("Rendering");
            ui.Label("Sprite, flipbook, Material, blending, and sampling define particle appearance.");
            m_sprites.Draw(ui, ui.Property(nameof(asset.sprite), "Sprite"));
            m_flipbook.Draw(ui, ui.Property(nameof(asset.flipbookFrames), "Flipbook Frames"));
            ui.Edit(ui.Property(nameof(asset.flipbookFramesPerSecond), "Flipbook FPS"), minimum: 0);
            InspectorProperty material = ui.Property(nameof(asset.material), "Material");
            MaterialAsset? selected = material.Get<MaterialAsset?>();
            if (ui.Asset(material.label, ref selected)) material.Set(selected);
            ui.Edit(ui.Property(nameof(asset.blendMode), "Blend Mode"));
            ui.Edit(ui.Property(nameof(asset.sampling), "Sampling"));

            ui.Heading("Emitter");
            ui.Label("Emitter shape, capacity, rate, and simulation space define where particles begin.");
            ui.Edit(ui.Property(nameof(asset.shape), "Shape"));
            ui.Edit(ui.Property(nameof(asset.simulationSpace), "Simulation Space"));
            ui.Edit(ui.Property(nameof(asset.maximumParticles), "Maximum Particles"), minimum: 1);
            ui.Edit(ui.Property(nameof(asset.emissionRate), "Emission Rate"), minimum: 0);
            EditVector(ui.Property(nameof(asset.shapeSize), "Shape Size"));
            ui.Edit(ui.Property(nameof(asset.coneAngle), "Cone Angle"), minimum: 0, maximum: 360);

            ui.Heading("Lifetime and Motion");
            ui.Label("Lifetime, speed, gravity, and noise define deterministic particle movement.");
            ui.Edit(ui.Property(nameof(asset.minimumLifetime), "Minimum Lifetime"), minimum: 0.0001);
            ui.Edit(ui.Property(nameof(asset.maximumLifetime), "Maximum Lifetime"), minimum: 0.0001);
            ui.Edit(ui.Property(nameof(asset.minimumSpeed), "Minimum Speed"));
            ui.Edit(ui.Property(nameof(asset.maximumSpeed), "Maximum Speed"));
            EditVector(ui.Property(nameof(asset.gravity), "Gravity"));
            ui.Edit(ui.Property(nameof(asset.noiseStrength), "Noise Strength"));

            ui.Heading("Over Lifetime");
            ui.Label("Curves and gradients evolve particle size and color over normalized lifetime.");
            m_keys.Draw(ui, ui.Property(nameof(asset.sizeOverLifetime), "Size"));
            m_keys.Draw(ui, ui.Property(nameof(asset.colorOverLifetime), "Color"));

            if (ui.changed)
            {
                asset.maximumLifetime = MathF.Max(asset.minimumLifetime, asset.maximumLifetime);
                asset.maximumSpeed = MathF.Max(asset.minimumSpeed, asset.maximumSpeed);
            }

            return asset;
        }
    }
}
