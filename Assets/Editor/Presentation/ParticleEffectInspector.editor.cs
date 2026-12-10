using System;
using Avalonia.Controls;
using InnoEditor.Aavalonia;
using InnoEditor.Interactions;
using InnoEditor.Rendering;
using InnoEngine.Mathematics;
using InnoEngine.Rendering;

namespace Inno.Plugin.Rendering2D;

/// <summary>
/// Presents emitter, rendering, and lifetime settings for native particle effects.
/// </summary>
/// <param name="previews">
/// Editor-owned offscreen rendering service.
/// </param>
/// <param name="controls">
/// Factory for the current presentation's preview surfaces.
/// </param>
[EditorInspector(typeof(ParticleEffect2DAsset))]
public sealed class ParticleEffectInspector(
    IEditorPreviewService previews,
    AvaloniaPreviewControls controls
) : Rendering2DDocumentInspector<ParticleEffect2DAsset>
{
    /// <inheritdoc/>
    protected override void AddReferences(
        EditorPanelContent content,
        Rendering2DDocumentView<ParticleEffect2DAsset> document,
        ParticleEffect2DAsset value
    ) {
        document.Reference(content, "Material", value.material, (asset, next) => asset.material = next);
        document.Reference(content, "Texture", value.sprite.texture, (asset, next) =>
            asset.sprite = next is null ? default : new SpriteReference2D { texture = next });
        document.Reference(content, "Atlas", value.sprite.atlas, (asset, next) =>
            asset.sprite = next is null ? default : new SpriteReference2D { atlas = next, regionId = next.regions.Length == 0 ? default : next.regions[0].id });
        for (int i = 0; i < value.flipbookFrames.Length; i++)
        {
            int index = i;
            document.Reference(content, $"Flipbook Frame {i + 1}", value.flipbookFrames[i].texture, (asset, next) =>
            {
                if (index < asset.flipbookFrames.Length)
                    asset.flipbookFrames[index] = next is null ? default : new SpriteReference2D { texture = next };
            });
        }
    }

    /// <inheritdoc/>
    protected override Control CreateView(
        Rendering2DDocumentView<ParticleEffect2DAsset> document,
        ParticleEffect2DAsset value,
        Action<Action> submit
    ) {
        var view = new Rendering2DDocumentFields<ParticleEffect2DAsset>(document, submit);
        view.Section("Rendering");
        if (document.context.modules.TryGet(out Rendering2DSpritePreviewModule? thumbnails))
            view.fields.Children.Add(thumbnails.CreateThumbnail(previews, controls, () => value.sprite, 96));
        if (value.sprite.atlas is { } atlas && atlas.regions.Length > 0)
        {
            var regions = new ComboBox { IsEnabled = !document.isReadOnly };
            regions.ItemsSource = Array.ConvertAll(atlas.regions, region => region.name);
            regions.SelectedIndex = Array.FindIndex(atlas.regions, region => region.id == value.sprite.regionId);
            regions.SelectionChanged += (_, _) =>
            {
                int index = regions.SelectedIndex;
                if (index >= 0 && index < atlas.regions.Length)
                    view.Edit("Region", asset => asset.sprite = asset.sprite with { regionId = atlas.regions[index].id });
            };
            view.Row("Region", regions);
        }
        view.Float("Flipbook FPS", value.flipbookFramesPerSecond, (asset, next) => asset.flipbookFramesPerSecond = next, 0);
        view.Button("Add Flipbook Frame", () => view.Edit("Flipbook Frames", asset => asset.flipbookFrames = [..asset.flipbookFrames, asset.sprite]));
        view.Button("Remove Last Flipbook Frame", () => view.Edit("Flipbook Frames", asset =>
        {
            if (asset.flipbookFrames.Length > 0)
                asset.flipbookFrames = asset.flipbookFrames[..^1];
        }));
        view.Choice("Blend Mode", value.blendMode, (asset, next) => asset.blendMode = next);
        view.Choice("Sampling", value.sampling, (asset, next) => asset.sampling = next);
        view.Section("Emitter");
        view.Choice("Shape", value.shape, (asset, next) => asset.shape = next);
        view.Choice("Simulation Space", value.simulationSpace, (asset, next) => asset.simulationSpace = next);
        view.Integer("Maximum Particles", value.maximumParticles, (asset, next) => asset.maximumParticles = next, 1);
        view.Float("Emission Rate", value.emissionRate, (asset, next) => asset.emissionRate = next, 0);
        view.Float("Shape Width", value.shapeSize.x, (asset, next) => asset.shapeSize = new Vector2(next, asset.shapeSize.y));
        view.Float("Shape Height", value.shapeSize.y, (asset, next) => asset.shapeSize = new Vector2(asset.shapeSize.x, next));
        view.Float("Cone Angle", value.coneAngle, (asset, next) => asset.coneAngle = next, 0, 360);
        view.Section("Lifetime and Motion");
        view.Float("Minimum Lifetime", value.minimumLifetime, (asset, next) => asset.minimumLifetime = next, 0.0001m);
        view.Float("Maximum Lifetime", value.maximumLifetime, (asset, next) => asset.maximumLifetime = next, 0.0001m);
        view.Float("Minimum Speed", value.minimumSpeed, (asset, next) => asset.minimumSpeed = next);
        view.Float("Maximum Speed", value.maximumSpeed, (asset, next) => asset.maximumSpeed = next);
        view.Float("Gravity X", value.gravity.x, (asset, next) => asset.gravity = new Vector2(next, asset.gravity.y));
        view.Float("Gravity Y", value.gravity.y, (asset, next) => asset.gravity = new Vector2(asset.gravity.x, next));
        view.Float("Noise Strength", value.noiseStrength, (asset, next) => asset.noiseStrength = next);
        ParticleLifetimeFields.Curve(view, value.sizeOverLifetime);
        ParticleLifetimeFields.Gradient(view, value.colorOverLifetime);
        return view.fields;
    }
}
